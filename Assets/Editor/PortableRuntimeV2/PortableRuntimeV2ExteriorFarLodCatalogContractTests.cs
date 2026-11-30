#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop
{
    public sealed class PortableRuntimeV2ExteriorFarLodCatalogContractTests
    {
        private const int ExpectedFarCatalogEntryCount = 117;
        private const string CatalogAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarLodCatalog.asset";
        private const string RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL27_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Custa05RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CUSTAA05_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam11RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM11_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal00RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal02RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL02_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal03RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL03_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal04RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa26RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA26_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa24RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas04RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa19RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CASTAA19_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa00RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa25RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa15RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CASTAA15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas25RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas20RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS20_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas22RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS22_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa32RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CASTAA32_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas21RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS21_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas31RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS31_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas37RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS37_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas07RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS07_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas32RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS32_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas23RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS23_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas26RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS26_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas12RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS12_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas42RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS42_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas24RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas17RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS17_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas16RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS16_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa24RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CASTAA24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas08RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS08_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas39RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS39_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas28RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS28_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas13RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS13_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas03RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS03_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas30RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS30_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Castaa13RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/CASTAA13_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas18RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas11RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS11_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas10RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS10_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas06RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS06_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas15RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas14RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS14_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas35RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS35_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas29RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS29_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam06RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM06_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas38RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS38_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas02RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS02_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas01RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS01_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas00RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS00_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal15RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL15_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal18RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas36RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS36_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas33RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS33_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas34RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS34_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal14RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL14_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal36RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL36_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal25RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL25_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas27RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS27_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam19RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM19_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveal24RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam17RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM17_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas40RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS40_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_101523/GRVEAL27_CombinedModels_Stock.asset";
        private const string Custa05SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261012_111532/CUSTAA05_CombinedModels_Stock.asset";
        private const string Grveam11SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_000039/GRVEAM11_CombinedModels_Stock.asset";
        private const string Grveal00SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012104/GRVEAL00_CombinedModels_Stock.asset";
        private const string Grveal02SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_012552/GRVEAL02_CombinedModels_Stock.asset";
        private const string Grveal03SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_013058/GRVEAL03_CombinedModels_Stock.asset";
        private const string Grveal04SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_025050/GRVEAL04_CombinedModels_Stock.asset";
        private const string Ruinaa26SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_133806/RUINAA26_CombinedModels_Stock.asset";
        private const string Ruinaa24SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_134638/RUINAA24_CombinedModels_Stock.asset";
        private const string Grveas04SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_135943/GRVEAS04_CombinedModels_Stock.asset";
        private const string Castaa19SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_143031/CASTAA19_CombinedModels_Stock.asset";
        private const string Ruinaa00SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144048/RUINAA00_CombinedModels_Stock.asset";
        private const string Ruinaa25SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_144501/RUINAA25_CombinedModels_Stock.asset";
        private const string Castaa15SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_150418/CASTAA15_CombinedModels_Stock.asset";
        private const string Grveas25SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151135/GRVEAS25_CombinedModels_Stock.asset";
        private const string Grveas20SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151557/GRVEAS20_CombinedModels_Stock.asset";
        private const string Grveas22SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_151952/GRVEAS22_CombinedModels_Stock.asset";
        private const string Castaa32SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152337/CASTAA32_CombinedModels_Stock.asset";
        private const string Grveas21SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_152841/GRVEAS21_CombinedModels_Stock.asset";
        private const string Grveas31SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153232/GRVEAS31_CombinedModels_Stock.asset";
        private const string Grveas37SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_153633/GRVEAS37_CombinedModels_Stock.asset";
        private const string Grveas07SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154021/GRVEAS07_CombinedModels_Stock.asset";
        private const string Grveas32SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154420/GRVEAS32_CombinedModels_Stock.asset";
        private const string Grveas23SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_154818/GRVEAS23_CombinedModels_Stock.asset";
        private const string Grveas26SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_155220/GRVEAS26_CombinedModels_Stock.asset";
        private const string Grveas12SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_163456/GRVEAS12_CombinedModels_Stock.asset";
        private const string Grveas42SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_164335/GRVEAS42_CombinedModels_Stock.asset";
        private const string Grveas24SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165029/GRVEAS24_CombinedModels_Stock.asset";
        private const string Grveas17SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_165616/GRVEAS17_CombinedModels_Stock.asset";
        private const string Grveas16SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170242/GRVEAS16_CombinedModels_Stock.asset";
        private const string Castaa24SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_170948/CASTAA24_CombinedModels_Stock.asset";
        private const string Grveas08SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_171549/GRVEAS08_CombinedModels_Stock.asset";
        private const string Grveas39SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_172559/GRVEAS39_CombinedModels_Stock.asset";
        private const string Grveas28SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_173245/GRVEAS28_CombinedModels_Stock.asset";
        private const string Grveas13SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174000/GRVEAS13_CombinedModels_Stock.asset";
        private const string Grveas03SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_174455/GRVEAS03_CombinedModels_Stock.asset";
        private const string Grveas30SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_175434/GRVEAS30_CombinedModels_Stock.asset";
        private const string Castaa13SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_180915/CASTAA13_CombinedModels_Stock.asset";
        private const string Grveas18SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_181248/GRVEAS18_CombinedModels_Stock.asset";
        private const string Grveas11SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182118/GRVEAS11_CombinedModels_Stock.asset";
        private const string Grveas10SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_182703/GRVEAS10_CombinedModels_Stock.asset";
        private const string Grveas06SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_183535/GRVEAS06_CombinedModels_Stock.asset";
        private const string Grveas15SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_184713/GRVEAS15_CombinedModels_Stock.asset";
        private const string Grveas14SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_185419/GRVEAS14_CombinedModels_Stock.asset";
        private const string Grveas35SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_190111/GRVEAS35_CombinedModels_Stock.asset";
        private const string Grveas29SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_191100/GRVEAS29_CombinedModels_Stock.asset";
        private const string Grveam06SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_192502/GRVEAM06_CombinedModels_Stock.asset";
        private const string Grveas38SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193048/GRVEAS38_CombinedModels_Stock.asset";
        private const string Grveas02SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_193553/GRVEAS02_CombinedModels_Stock.asset";
        private const string Grveas01SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194131/GRVEAS01_CombinedModels_Stock.asset";
        private const string Grveas00SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_194737/GRVEAS00_CombinedModels_Stock.asset";
        private const string Grveal15SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_195554/GRVEAL15_CombinedModels_Stock.asset";
        private const string Grveal18SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_201607/GRVEAL18_CombinedModels_Stock.asset";
        private const string Grveas36SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_202234/GRVEAS36_CombinedModels_Stock.asset";
        private const string Grveas33SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_203535/GRVEAS33_CombinedModels_Stock.asset";
        private const string Grveas34SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204116/GRVEAS34_CombinedModels_Stock.asset";
        private const string Grveal14SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_204919/GRVEAL14_CombinedModels_Stock.asset";
        private const string Grveal36SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_205912/GRVEAL36_CombinedModels_Stock.asset";
        private const string Grveal25SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_214428/GRVEAL25_CombinedModels_Stock.asset";
        private const string Grveas27SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215657/GRVEAS27_CombinedModels_Stock.asset";
        private const string Grveam19SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215759/GRVEAM19_CombinedModels_Stock.asset";
        private const string Grveal24SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215809/GRVEAL24_CombinedModels_Stock.asset";
        private const string Grveam17SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215821/GRVEAM17_CombinedModels_Stock.asset";
        private const string Grveas40SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261018_215835/GRVEAS40_CombinedModels_Stock.asset";
        private const string Grveam04RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM04_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam04SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_020254/GRVEAM04_CombinedModels_Stock.asset";
        private const string Grveam31RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM31_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam31SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_021846/GRVEAM31_CombinedModels_Stock.asset";
        private const string Grveam34RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM34_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam34SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_023315/GRVEAM34_CombinedModels_Stock.asset";
        private const string Grveam22RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM22_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam22SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_024117/GRVEAM22_CombinedModels_Stock.asset";
        private const string Ruinaa10RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA10_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa10SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_033935/RUINAA10_CombinedModels_Stock.asset";
        private const string Ruinaa18RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa18SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_034423/RUINAA18_CombinedModels_Stock.asset";
        private const string Ruinaa02RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/RUINAA02_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Ruinaa02SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_034548/RUINAA02_CombinedModels_Stock.asset";
        private const string Grveam38RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM38_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam38SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_034631/GRVEAM38_CombinedModels_Stock.asset";
        private const string Grveam39RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM39_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam39SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_040343/GRVEAM39_CombinedModels_Stock.asset";
        private const string Grveam18RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM18_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam18SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_040428/GRVEAM18_CombinedModels_Stock.asset";
        private const string Grveas19RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAS19_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveas19SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_040500/GRVEAS19_CombinedModels_Stock.asset";
        private const string Grveam21RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM21_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam21SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_041450/GRVEAM21_CombinedModels_Stock.asset";
        private const string Grveam24RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM24_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam24SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_041950/GRVEAM24_CombinedModels_Stock.asset";
        private const string Grveam33RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM33_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam33SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_042242/GRVEAM33_CombinedModels_Stock.asset";
        private const string Grveam30RuntimeMeshAssetPath =
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM30_Temperate_Summer_Day_OfflineFarLod.asset";
        private const string Grveam30SourceMeshAssetPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_043311/GRVEAM30_CombinedModels_Stock.asset";
        private const string TargetSourcePath =
            "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs";

        [Test]
        public void ReconstructedGRVEAL27CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            string summary = PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            StringAssert.Contains("validated", summary);

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.CatalogId,
                Is.EqualTo(PortableRuntimeV2ExteriorFarLodCatalog.ExpectedCatalogId));
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL27.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry custaEntry = FindEntry(catalog, "CUSTAA05.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveamEntry = FindEntry(catalog, "GRVEAM11.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveal00Entry = FindEntry(catalog, "GRVEAL00.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveal02Entry = FindEntry(catalog, "GRVEAL02.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveal03Entry = FindEntry(catalog, "GRVEAL03.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveal04Entry = FindEntry(catalog, "GRVEAL04.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry ruinaa26Entry = FindEntry(catalog, "RUINAA26.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry ruinaa24Entry = FindEntry(catalog, "RUINAA24.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas04Entry = FindEntry(catalog, "GRVEAS04.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry castaa19Entry = FindEntry(catalog, "CASTAA19.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry ruinaa00Entry = FindEntry(catalog, "RUINAA00.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry ruinaa25Entry = FindEntry(catalog, "RUINAA25.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry castaa15Entry = FindEntry(catalog, "CASTAA15.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas25Entry = FindEntry(catalog, "GRVEAS25.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas20Entry = FindEntry(catalog, "GRVEAS20.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas22Entry = FindEntry(catalog, "GRVEAS22.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry castaa32Entry = FindEntry(catalog, "CASTAA32.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas21Entry = FindEntry(catalog, "GRVEAS21.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas31Entry = FindEntry(catalog, "GRVEAS31.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas37Entry = FindEntry(catalog, "GRVEAS37.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas07Entry = FindEntry(catalog, "GRVEAS07.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas32Entry = FindEntry(catalog, "GRVEAS32.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas23Entry = FindEntry(catalog, "GRVEAS23.RMB");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry grveas26Entry = FindEntry(catalog, "GRVEAS26.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(RuntimeMeshAssetPath);
            Mesh custaSource = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05SourceMeshAssetPath);
            Mesh custaLod = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05RuntimeMeshAssetPath);
            Mesh grveamSource = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11SourceMeshAssetPath);
            Mesh grveamLod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11RuntimeMeshAssetPath);
            Mesh grveal00Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal00SourceMeshAssetPath);
            Mesh grveal00Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal00RuntimeMeshAssetPath);
            Mesh grveal02Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal02SourceMeshAssetPath);
            Mesh grveal02Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal02RuntimeMeshAssetPath);
            Mesh grveal03Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal03SourceMeshAssetPath);
            Mesh grveal03Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal03RuntimeMeshAssetPath);
            Mesh grveal04Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal04SourceMeshAssetPath);
            Mesh grveal04Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal04RuntimeMeshAssetPath);
            Mesh ruinaa26Source = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa26SourceMeshAssetPath);
            Mesh ruinaa26Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa26RuntimeMeshAssetPath);
            Mesh ruinaa24Source = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa24SourceMeshAssetPath);
            Mesh ruinaa24Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa24RuntimeMeshAssetPath);
            Mesh grveas04Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas04SourceMeshAssetPath);
            Mesh grveas04Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas04RuntimeMeshAssetPath);
            Mesh castaa19Source = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa19SourceMeshAssetPath);
            Mesh castaa19Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa19RuntimeMeshAssetPath);
            Mesh ruinaa00Source = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa00SourceMeshAssetPath);
            Mesh ruinaa00Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa00RuntimeMeshAssetPath);
            Mesh ruinaa25Source = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa25SourceMeshAssetPath);
            Mesh ruinaa25Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Ruinaa25RuntimeMeshAssetPath);
            Mesh castaa15Source = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa15SourceMeshAssetPath);
            Mesh castaa15Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa15RuntimeMeshAssetPath);
            Mesh grveas25Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas25SourceMeshAssetPath);
            Mesh grveas25Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas25RuntimeMeshAssetPath);
            Mesh grveas20Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas20SourceMeshAssetPath);
            Mesh grveas20Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas20RuntimeMeshAssetPath);
            Mesh grveas22Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas22SourceMeshAssetPath);
            Mesh grveas22Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas22RuntimeMeshAssetPath);
            Mesh castaa32Source = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa32SourceMeshAssetPath);
            Mesh castaa32Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa32RuntimeMeshAssetPath);
            Mesh grveas21Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas21SourceMeshAssetPath);
            Mesh grveas21Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas21RuntimeMeshAssetPath);
            Mesh grveas31Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas31SourceMeshAssetPath);
            Mesh grveas31Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas31RuntimeMeshAssetPath);
            Mesh grveas37Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas37SourceMeshAssetPath);
            Mesh grveas37Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas37RuntimeMeshAssetPath);
            Mesh grveas07Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas07SourceMeshAssetPath);
            Mesh grveas07Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas07RuntimeMeshAssetPath);
            Mesh grveas32Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas32SourceMeshAssetPath);
            Mesh grveas32Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas32RuntimeMeshAssetPath);
            Mesh grveas23Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas23SourceMeshAssetPath);
            Mesh grveas23Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas23RuntimeMeshAssetPath);
            Mesh grveas26Source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas26SourceMeshAssetPath);
            Mesh grveas26Lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas26RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(custaSource, Is.Not.Null);
            Assert.That(custaLod, Is.Not.Null);
            Assert.That(grveamSource, Is.Not.Null);
            Assert.That(grveamLod, Is.Not.Null);
            Assert.That(grveal00Source, Is.Not.Null);
            Assert.That(grveal00Lod, Is.Not.Null);
            Assert.That(grveal02Source, Is.Not.Null);
            Assert.That(grveal02Lod, Is.Not.Null);
            Assert.That(grveal03Source, Is.Not.Null);
            Assert.That(grveal03Lod, Is.Not.Null);
            Assert.That(grveal04Source, Is.Not.Null);
            Assert.That(grveal04Lod, Is.Not.Null);
            Assert.That(ruinaa26Source, Is.Not.Null);
            Assert.That(ruinaa26Lod, Is.Not.Null);
            Assert.That(ruinaa24Source, Is.Not.Null);
            Assert.That(ruinaa24Lod, Is.Not.Null);
            Assert.That(entry.BlockName, Is.EqualTo("GRVEAL27.RMB"));
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(625));
            Assert.That(entry.BlockPosition, Is.EqualTo(16748083L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(3048));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1016));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(11));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(1827));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(609));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodTriangleCount, Is.LessThan(entry.SourceTriangleCount));
            Assert.That(entry.FarLodSubmeshCount, Is.LessThan(entry.SourceSubmeshCount));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(Resources.Load<PortableRuntimeV2ExteriorFarLodCatalog>(
                PortableRuntimeV2ExteriorFarLodCatalog.ResourcesPath), Is.SameAs(catalog));
            Assert.That(AssetDatabase.AssetPathToGUID(RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(custaEntry.BlockRecordIndex, Is.EqualTo(60));
            Assert.That(custaEntry.BlockPosition, Is.EqualTo(1759801L));
            Assert.That(custaEntry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(custaEntry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(custaEntry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(custaEntry.SourceVertexCount, Is.EqualTo(10545));
            Assert.That(custaEntry.SourceTriangleCount, Is.EqualTo(3515));
            Assert.That(custaEntry.SourceSubmeshCount, Is.EqualTo(10));
            Assert.That(custaEntry.FarLodVertexCount, Is.EqualTo(6540));
            Assert.That(custaEntry.FarLodTriangleCount, Is.EqualTo(2180));
            Assert.That(custaEntry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(custaEntry.FarLodMesh, Is.SameAs(custaLod));
            Assert.That(custaLod.bounds, Is.EqualTo(custaSource.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Custa05RuntimeMeshAssetPath), Is.EqualTo(custaEntry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Custa05RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(custaEntry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Custa05RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveamEntry.BlockRecordIndex, Is.EqualTo(9));
            Assert.That(grveamEntry.BlockPosition, Is.EqualTo(96432L));
            Assert.That(grveamEntry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveamEntry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveamEntry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveamEntry.SourceVertexCount, Is.EqualTo(4614));
            Assert.That(grveamEntry.SourceTriangleCount, Is.EqualTo(1538));
            Assert.That(grveamEntry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(grveamEntry.FarLodVertexCount, Is.EqualTo(2862));
            Assert.That(grveamEntry.FarLodTriangleCount, Is.EqualTo(954));
            Assert.That(grveamEntry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveamEntry.FarLodTriangleCount, Is.LessThan(grveamEntry.SourceTriangleCount));
            Assert.That(grveamEntry.FarLodSubmeshCount, Is.LessThan(grveamEntry.SourceSubmeshCount));
            Assert.That(grveamEntry.FarLodMesh, Is.SameAs(grveamLod));
            Assert.That(grveamLod.bounds, Is.EqualTo(grveamSource.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveam11RuntimeMeshAssetPath), Is.EqualTo(grveamEntry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveam11RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveamEntry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveam11RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveal00Entry.BlockRecordIndex, Is.EqualTo(21));
            Assert.That(grveal00Entry.BlockPosition, Is.EqualTo(405689L));
            Assert.That(grveal00Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveal00Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveal00Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveal00Entry.SourceVertexCount, Is.EqualTo(7128));
            Assert.That(grveal00Entry.SourceTriangleCount, Is.EqualTo(2376));
            Assert.That(grveal00Entry.SourceSubmeshCount, Is.EqualTo(16));
            Assert.That(grveal00Entry.FarLodVertexCount, Is.EqualTo(4422));
            Assert.That(grveal00Entry.FarLodTriangleCount, Is.EqualTo(1474));
            Assert.That(grveal00Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveal00Entry.FarLodTriangleCount, Is.LessThan(grveal00Entry.SourceTriangleCount));
            Assert.That(grveal00Entry.FarLodSubmeshCount, Is.LessThan(grveal00Entry.SourceSubmeshCount));
            Assert.That(grveal00Entry.FarLodMesh, Is.SameAs(grveal00Lod));
            Assert.That(grveal00Lod.bounds, Is.EqualTo(grveal00Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal00RuntimeMeshAssetPath), Is.EqualTo(grveal00Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal00RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveal00Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal00RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveal02Entry.BlockRecordIndex, Is.EqualTo(23));
            Assert.That(grveal02Entry.BlockPosition, Is.EqualTo(432726L));
            Assert.That(grveal02Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveal02Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveal02Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveal02Entry.SourceVertexCount, Is.EqualTo(6807));
            Assert.That(grveal02Entry.SourceTriangleCount, Is.EqualTo(2269));
            Assert.That(grveal02Entry.SourceSubmeshCount, Is.EqualTo(14));
            Assert.That(grveal02Entry.FarLodVertexCount, Is.EqualTo(4221));
            Assert.That(grveal02Entry.FarLodTriangleCount, Is.EqualTo(1407));
            Assert.That(grveal02Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveal02Entry.FarLodTriangleCount, Is.LessThan(grveal02Entry.SourceTriangleCount));
            Assert.That(grveal02Entry.FarLodSubmeshCount, Is.LessThan(grveal02Entry.SourceSubmeshCount));
            Assert.That(grveal02Entry.FarLodMesh, Is.SameAs(grveal02Lod));
            Assert.That(grveal02Lod.bounds, Is.EqualTo(grveal02Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal02RuntimeMeshAssetPath), Is.EqualTo(grveal02Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal02RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveal02Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal02RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveal03Entry.BlockRecordIndex, Is.EqualTo(24));
            Assert.That(grveal03Entry.BlockPosition, Is.EqualTo(444724L));
            Assert.That(grveal03Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveal03Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveal03Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveal03Entry.SourceVertexCount, Is.EqualTo(5268));
            Assert.That(grveal03Entry.SourceTriangleCount, Is.EqualTo(1756));
            Assert.That(grveal03Entry.SourceSubmeshCount, Is.EqualTo(14));
            Assert.That(grveal03Entry.FarLodVertexCount, Is.EqualTo(3267));
            Assert.That(grveal03Entry.FarLodTriangleCount, Is.EqualTo(1089));
            Assert.That(grveal03Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveal03Entry.FarLodTriangleCount, Is.LessThan(grveal03Entry.SourceTriangleCount));
            Assert.That(grveal03Entry.FarLodSubmeshCount, Is.LessThan(grveal03Entry.SourceSubmeshCount));
            Assert.That(grveal03Entry.FarLodMesh, Is.SameAs(grveal03Lod));
            Assert.That(grveal03Lod.bounds, Is.EqualTo(grveal03Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal03RuntimeMeshAssetPath), Is.EqualTo(grveal03Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal03RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveal03Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal03RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveal04Entry.BlockRecordIndex, Is.EqualTo(27));
            Assert.That(grveal04Entry.BlockPosition, Is.EqualTo(478789L));
            Assert.That(grveal04Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveal04Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveal04Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveal04Entry.SourceVertexCount, Is.EqualTo(5400));
            Assert.That(grveal04Entry.SourceTriangleCount, Is.EqualTo(1800));
            Assert.That(grveal04Entry.SourceSubmeshCount, Is.EqualTo(12));
            Assert.That(grveal04Entry.FarLodVertexCount, Is.EqualTo(3345));
            Assert.That(grveal04Entry.FarLodTriangleCount, Is.EqualTo(1115));
            Assert.That(grveal04Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveal04Entry.FarLodTriangleCount, Is.LessThan(grveal04Entry.SourceTriangleCount));
            Assert.That(grveal04Entry.FarLodSubmeshCount, Is.LessThan(grveal04Entry.SourceSubmeshCount));
            Assert.That(grveal04Entry.FarLodMesh, Is.SameAs(grveal04Lod));
            Assert.That(grveal04Lod.bounds, Is.EqualTo(grveal04Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal04RuntimeMeshAssetPath), Is.EqualTo(grveal04Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal04RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveal04Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal04RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(ruinaa26Entry.BlockRecordIndex, Is.EqualTo(875));
            Assert.That(ruinaa26Entry.BlockPosition, Is.EqualTo(24376546L));
            Assert.That(ruinaa26Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(ruinaa26Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(ruinaa26Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(ruinaa26Entry.SourceVertexCount, Is.EqualTo(1656));
            Assert.That(ruinaa26Entry.SourceTriangleCount, Is.EqualTo(552));
            Assert.That(ruinaa26Entry.SourceSubmeshCount, Is.EqualTo(7));
            Assert.That(ruinaa26Entry.FarLodVertexCount, Is.EqualTo(1029));
            Assert.That(ruinaa26Entry.FarLodTriangleCount, Is.EqualTo(343));
            Assert.That(ruinaa26Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(ruinaa26Entry.FarLodTriangleCount, Is.LessThan(ruinaa26Entry.SourceTriangleCount));
            Assert.That(ruinaa26Entry.FarLodSubmeshCount, Is.LessThan(ruinaa26Entry.SourceSubmeshCount));
            Assert.That(ruinaa26Entry.FarLodMesh, Is.SameAs(ruinaa26Lod));
            Assert.That(ruinaa26Lod.bounds, Is.EqualTo(ruinaa26Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Ruinaa26RuntimeMeshAssetPath), Is.EqualTo(ruinaa26Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Ruinaa26RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(ruinaa26Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Ruinaa26RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(ruinaa24Entry.BlockRecordIndex, Is.EqualTo(896));
            Assert.That(ruinaa24Entry.BlockPosition, Is.EqualTo(24860039L));
            Assert.That(ruinaa24Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(ruinaa24Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(ruinaa24Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(ruinaa24Entry.SourceVertexCount, Is.EqualTo(2955));
            Assert.That(ruinaa24Entry.SourceTriangleCount, Is.EqualTo(985));
            Assert.That(ruinaa24Entry.SourceSubmeshCount, Is.EqualTo(7));
            Assert.That(ruinaa24Entry.FarLodVertexCount, Is.EqualTo(1833));
            Assert.That(ruinaa24Entry.FarLodTriangleCount, Is.EqualTo(611));
            Assert.That(ruinaa24Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(ruinaa24Entry.FarLodTriangleCount, Is.LessThan(ruinaa24Entry.SourceTriangleCount));
            Assert.That(ruinaa24Entry.FarLodSubmeshCount, Is.LessThan(ruinaa24Entry.SourceSubmeshCount));
            Assert.That(ruinaa24Entry.FarLodMesh, Is.SameAs(ruinaa24Lod));
            Assert.That(ruinaa24Lod.bounds, Is.EqualTo(ruinaa24Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Ruinaa24RuntimeMeshAssetPath), Is.EqualTo(ruinaa24Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Ruinaa24RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(ruinaa24Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Ruinaa24RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas04Source, Is.Not.Null);
            Assert.That(grveas04Lod, Is.Not.Null);
            Assert.That(grveas04Entry.BlockRecordIndex, Is.EqualTo(756));
            Assert.That(grveas04Entry.BlockPosition, Is.EqualTo(20135612L));
            Assert.That(grveas04Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas04Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas04Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas04Entry.SourceVertexCount, Is.EqualTo(5061));
            Assert.That(grveas04Entry.SourceTriangleCount, Is.EqualTo(1687));
            Assert.That(grveas04Entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(grveas04Entry.FarLodVertexCount, Is.EqualTo(3135));
            Assert.That(grveas04Entry.FarLodTriangleCount, Is.EqualTo(1045));
            Assert.That(grveas04Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas04Entry.FarLodTriangleCount, Is.LessThan(grveas04Entry.SourceTriangleCount));
            Assert.That(grveas04Entry.FarLodSubmeshCount, Is.LessThan(grveas04Entry.SourceSubmeshCount));
            Assert.That(grveas04Entry.FarLodMesh, Is.SameAs(grveas04Lod));
            Assert.That(grveas04Lod.bounds, Is.EqualTo(grveas04Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas04RuntimeMeshAssetPath), Is.EqualTo(grveas04Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas04RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas04Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas04RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(castaa19Source, Is.Not.Null);
            Assert.That(castaa19Lod, Is.Not.Null);
            Assert.That(castaa19Entry.BlockRecordIndex, Is.EqualTo(322));
            Assert.That(castaa19Entry.BlockPosition, Is.EqualTo(7143898L));
            Assert.That(castaa19Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(castaa19Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(castaa19Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(castaa19Entry.SourceVertexCount, Is.EqualTo(1749));
            Assert.That(castaa19Entry.SourceTriangleCount, Is.EqualTo(583));
            Assert.That(castaa19Entry.SourceSubmeshCount, Is.EqualTo(7));
            Assert.That(castaa19Entry.FarLodVertexCount, Is.EqualTo(1398));
            Assert.That(castaa19Entry.FarLodTriangleCount, Is.EqualTo(466));
            Assert.That(castaa19Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(castaa19Entry.FarLodTriangleCount, Is.LessThan(castaa19Entry.SourceTriangleCount));
            Assert.That(castaa19Entry.FarLodSubmeshCount, Is.LessThan(castaa19Entry.SourceSubmeshCount));
            Assert.That(castaa19Entry.FarLodMesh, Is.SameAs(castaa19Lod));
            Assert.That(castaa19Lod.bounds, Is.EqualTo(castaa19Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Castaa19RuntimeMeshAssetPath), Is.EqualTo(castaa19Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Castaa19RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(castaa19Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Castaa19RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(ruinaa00Source, Is.Not.Null);
            Assert.That(ruinaa00Lod, Is.Not.Null);
            Assert.That(ruinaa00Entry.BlockRecordIndex, Is.EqualTo(544));
            Assert.That(ruinaa00Entry.BlockPosition, Is.EqualTo(14413064L));
            Assert.That(ruinaa00Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(ruinaa00Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(ruinaa00Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(ruinaa00Entry.SourceVertexCount, Is.EqualTo(2151));
            Assert.That(ruinaa00Entry.SourceTriangleCount, Is.EqualTo(717));
            Assert.That(ruinaa00Entry.SourceSubmeshCount, Is.EqualTo(10));
            Assert.That(ruinaa00Entry.FarLodVertexCount, Is.EqualTo(1719));
            Assert.That(ruinaa00Entry.FarLodTriangleCount, Is.EqualTo(573));
            Assert.That(ruinaa00Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(ruinaa00Entry.FarLodTriangleCount, Is.LessThan(ruinaa00Entry.SourceTriangleCount));
            Assert.That(ruinaa00Entry.FarLodSubmeshCount, Is.LessThan(ruinaa00Entry.SourceSubmeshCount));
            Assert.That(ruinaa00Entry.FarLodMesh, Is.SameAs(ruinaa00Lod));
            Assert.That(ruinaa00Lod.bounds, Is.EqualTo(ruinaa00Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Ruinaa00RuntimeMeshAssetPath), Is.EqualTo(ruinaa00Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Ruinaa00RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(ruinaa00Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Ruinaa00RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(ruinaa25Source, Is.Not.Null);
            Assert.That(ruinaa25Lod, Is.Not.Null);
            Assert.That(ruinaa25Entry.BlockRecordIndex, Is.EqualTo(898));
            Assert.That(ruinaa25Entry.BlockPosition, Is.EqualTo(24939636L));
            Assert.That(ruinaa25Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(ruinaa25Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(ruinaa25Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(ruinaa25Entry.SourceVertexCount, Is.EqualTo(2214));
            Assert.That(ruinaa25Entry.SourceTriangleCount, Is.EqualTo(738));
            Assert.That(ruinaa25Entry.SourceSubmeshCount, Is.EqualTo(6));
            Assert.That(ruinaa25Entry.FarLodVertexCount, Is.EqualTo(1551));
            Assert.That(ruinaa25Entry.FarLodTriangleCount, Is.EqualTo(517));
            Assert.That(ruinaa25Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(ruinaa25Entry.FarLodTriangleCount, Is.LessThan(ruinaa25Entry.SourceTriangleCount));
            Assert.That(ruinaa25Entry.FarLodSubmeshCount, Is.LessThan(ruinaa25Entry.SourceSubmeshCount));
            Assert.That(ruinaa25Entry.FarLodMesh, Is.SameAs(ruinaa25Lod));
            Assert.That(ruinaa25Lod.bounds, Is.EqualTo(ruinaa25Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Ruinaa25RuntimeMeshAssetPath), Is.EqualTo(ruinaa25Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Ruinaa25RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(ruinaa25Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Ruinaa25RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(castaa15Source, Is.Not.Null);
            Assert.That(castaa15Lod, Is.Not.Null);
            Assert.That(castaa15Entry.BlockRecordIndex, Is.EqualTo(318));
            Assert.That(castaa15Entry.BlockPosition, Is.EqualTo(7111671L));
            Assert.That(castaa15Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(castaa15Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(castaa15Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(castaa15Entry.SourceVertexCount, Is.EqualTo(2145));
            Assert.That(castaa15Entry.SourceTriangleCount, Is.EqualTo(715));
            Assert.That(castaa15Entry.SourceSubmeshCount, Is.EqualTo(8));
            Assert.That(castaa15Entry.FarLodVertexCount, Is.EqualTo(1713));
            Assert.That(castaa15Entry.FarLodTriangleCount, Is.EqualTo(571));
            Assert.That(castaa15Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(castaa15Entry.FarLodTriangleCount, Is.LessThan(castaa15Entry.SourceTriangleCount));
            Assert.That(castaa15Entry.FarLodSubmeshCount, Is.LessThan(castaa15Entry.SourceSubmeshCount));
            Assert.That(castaa15Entry.FarLodMesh, Is.SameAs(castaa15Lod));
            Assert.That(castaa15Lod.bounds, Is.EqualTo(castaa15Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Castaa15RuntimeMeshAssetPath), Is.EqualTo(castaa15Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Castaa15RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(castaa15Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Castaa15RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas25Source, Is.Not.Null);
            Assert.That(grveas25Lod, Is.Not.Null);
            Assert.That(grveas25Entry.BlockRecordIndex, Is.EqualTo(1257));
            Assert.That(grveas25Entry.BlockPosition, Is.EqualTo(32036778L));
            Assert.That(grveas25Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas25Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas25Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas25Entry.SourceVertexCount, Is.EqualTo(4623));
            Assert.That(grveas25Entry.SourceTriangleCount, Is.EqualTo(1541));
            Assert.That(grveas25Entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(grveas25Entry.FarLodVertexCount, Is.EqualTo(2868));
            Assert.That(grveas25Entry.FarLodTriangleCount, Is.EqualTo(956));
            Assert.That(grveas25Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas25Entry.FarLodTriangleCount, Is.LessThan(grveas25Entry.SourceTriangleCount));
            Assert.That(grveas25Entry.FarLodSubmeshCount, Is.LessThan(grveas25Entry.SourceSubmeshCount));
            Assert.That(grveas25Entry.FarLodMesh, Is.SameAs(grveas25Lod));
            Assert.That(grveas25Lod.bounds, Is.EqualTo(grveas25Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas25RuntimeMeshAssetPath), Is.EqualTo(grveas25Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas25RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas25Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas25RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas20Source, Is.Not.Null);
            Assert.That(grveas20Lod, Is.Not.Null);
            Assert.That(grveas20Entry.BlockRecordIndex, Is.EqualTo(1252));
            Assert.That(grveas20Entry.BlockPosition, Is.EqualTo(31988965L));
            Assert.That(grveas20Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas20Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas20Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas20Entry.SourceVertexCount, Is.EqualTo(3966));
            Assert.That(grveas20Entry.SourceTriangleCount, Is.EqualTo(1322));
            Assert.That(grveas20Entry.SourceSubmeshCount, Is.EqualTo(19));
            Assert.That(grveas20Entry.FarLodVertexCount, Is.EqualTo(3171));
            Assert.That(grveas20Entry.FarLodTriangleCount, Is.EqualTo(1057));
            Assert.That(grveas20Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas20Entry.FarLodTriangleCount, Is.LessThan(grveas20Entry.SourceTriangleCount));
            Assert.That(grveas20Entry.FarLodSubmeshCount, Is.LessThan(grveas20Entry.SourceSubmeshCount));
            Assert.That(grveas20Entry.FarLodMesh, Is.SameAs(grveas20Lod));
            Assert.That(grveas20Lod.bounds, Is.EqualTo(grveas20Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas20RuntimeMeshAssetPath), Is.EqualTo(grveas20Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas20RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas20Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas20RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas22Source, Is.Not.Null);
            Assert.That(grveas22Lod, Is.Not.Null);
            Assert.That(grveas22Entry.BlockRecordIndex, Is.EqualTo(1254));
            Assert.That(grveas22Entry.BlockPosition, Is.EqualTo(32008838L));
            Assert.That(grveas22Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas22Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas22Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas22Entry.SourceVertexCount, Is.EqualTo(2082));
            Assert.That(grveas22Entry.SourceTriangleCount, Is.EqualTo(694));
            Assert.That(grveas22Entry.SourceSubmeshCount, Is.EqualTo(8));
            Assert.That(grveas22Entry.FarLodVertexCount, Is.EqualTo(1668));
            Assert.That(grveas22Entry.FarLodTriangleCount, Is.EqualTo(556));
            Assert.That(grveas22Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas22Entry.FarLodTriangleCount, Is.LessThan(grveas22Entry.SourceTriangleCount));
            Assert.That(grveas22Entry.FarLodSubmeshCount, Is.LessThan(grveas22Entry.SourceSubmeshCount));
            Assert.That(grveas22Entry.FarLodMesh, Is.SameAs(grveas22Lod));
            Assert.That(grveas22Lod.bounds, Is.EqualTo(grveas22Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas22RuntimeMeshAssetPath), Is.EqualTo(grveas22Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas22RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas22Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas22RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(castaa32Source, Is.Not.Null);
            Assert.That(castaa32Lod, Is.Not.Null);
            Assert.That(castaa32Entry.BlockRecordIndex, Is.EqualTo(262));
            Assert.That(castaa32Entry.BlockPosition, Is.EqualTo(5614104L));
            Assert.That(castaa32Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(castaa32Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(castaa32Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(castaa32Entry.SourceVertexCount, Is.EqualTo(1683));
            Assert.That(castaa32Entry.SourceTriangleCount, Is.EqualTo(561));
            Assert.That(castaa32Entry.SourceSubmeshCount, Is.EqualTo(8));
            Assert.That(castaa32Entry.FarLodVertexCount, Is.EqualTo(1041));
            Assert.That(castaa32Entry.FarLodTriangleCount, Is.EqualTo(347));
            Assert.That(castaa32Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(castaa32Entry.FarLodTriangleCount, Is.LessThan(castaa32Entry.SourceTriangleCount));
            Assert.That(castaa32Entry.FarLodSubmeshCount, Is.LessThan(castaa32Entry.SourceSubmeshCount));
            Assert.That(castaa32Entry.FarLodMesh, Is.SameAs(castaa32Lod));
            Assert.That(castaa32Lod.bounds, Is.EqualTo(castaa32Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Castaa32RuntimeMeshAssetPath), Is.EqualTo(castaa32Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Castaa32RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(castaa32Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Castaa32RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas21Source, Is.Not.Null);
            Assert.That(grveas21Lod, Is.Not.Null);
            Assert.That(grveas21Entry.BlockRecordIndex, Is.EqualTo(1253));
            Assert.That(grveas21Entry.BlockPosition, Is.EqualTo(31998179L));
            Assert.That(grveas21Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas21Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas21Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas21Entry.SourceVertexCount, Is.EqualTo(4041));
            Assert.That(grveas21Entry.SourceTriangleCount, Is.EqualTo(1347));
            Assert.That(grveas21Entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(grveas21Entry.FarLodVertexCount, Is.EqualTo(2508));
            Assert.That(grveas21Entry.FarLodTriangleCount, Is.EqualTo(836));
            Assert.That(grveas21Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas21Entry.FarLodTriangleCount, Is.LessThan(grveas21Entry.SourceTriangleCount));
            Assert.That(grveas21Entry.FarLodSubmeshCount, Is.LessThan(grveas21Entry.SourceSubmeshCount));
            Assert.That(grveas21Entry.FarLodMesh, Is.SameAs(grveas21Lod));
            Assert.That(grveas21Lod.bounds, Is.EqualTo(grveas21Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas21RuntimeMeshAssetPath), Is.EqualTo(grveas21Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas21RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas21Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas21RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas31Source, Is.Not.Null);
            Assert.That(grveas31Lod, Is.Not.Null);
            Assert.That(grveas31Entry.BlockRecordIndex, Is.EqualTo(1263));
            Assert.That(grveas31Entry.BlockPosition, Is.EqualTo(32096228L));
            Assert.That(grveas31Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas31Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas31Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas31Entry.SourceVertexCount, Is.EqualTo(3390));
            Assert.That(grveas31Entry.SourceTriangleCount, Is.EqualTo(1130));
            Assert.That(grveas31Entry.SourceSubmeshCount, Is.EqualTo(11));
            Assert.That(grveas31Entry.FarLodVertexCount, Is.EqualTo(2373));
            Assert.That(grveas31Entry.FarLodTriangleCount, Is.EqualTo(791));
            Assert.That(grveas31Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas31Entry.FarLodTriangleCount, Is.LessThan(grveas31Entry.SourceTriangleCount));
            Assert.That(grveas31Entry.FarLodSubmeshCount, Is.LessThan(grveas31Entry.SourceSubmeshCount));
            Assert.That(grveas31Entry.FarLodMesh, Is.SameAs(grveas31Lod));
            Assert.That(grveas31Lod.bounds, Is.EqualTo(grveas31Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas31RuntimeMeshAssetPath), Is.EqualTo(grveas31Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas31RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas31Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas31RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas37Source, Is.Not.Null);
            Assert.That(grveas37Lod, Is.Not.Null);
            Assert.That(grveas37Entry.BlockRecordIndex, Is.EqualTo(1268));
            Assert.That(grveas37Entry.BlockPosition, Is.EqualTo(32145184L));
            Assert.That(grveas37Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas37Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas37Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas37Entry.SourceVertexCount, Is.EqualTo(2772));
            Assert.That(grveas37Entry.SourceTriangleCount, Is.EqualTo(924));
            Assert.That(grveas37Entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(grveas37Entry.FarLodVertexCount, Is.EqualTo(1938));
            Assert.That(grveas37Entry.FarLodTriangleCount, Is.EqualTo(646));
            Assert.That(grveas37Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas37Entry.FarLodTriangleCount, Is.LessThan(grveas37Entry.SourceTriangleCount));
            Assert.That(grveas37Entry.FarLodSubmeshCount, Is.LessThan(grveas37Entry.SourceSubmeshCount));
            Assert.That(grveas37Entry.FarLodMesh, Is.SameAs(grveas37Lod));
            Assert.That(grveas37Lod.bounds, Is.EqualTo(grveas37Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas37RuntimeMeshAssetPath), Is.EqualTo(grveas37Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas37RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas37Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas37RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas07Source, Is.Not.Null);
            Assert.That(grveas07Lod, Is.Not.Null);
            Assert.That(grveas07Entry.BlockRecordIndex, Is.EqualTo(1171));
            Assert.That(grveas07Entry.BlockPosition, Is.EqualTo(29595637L));
            Assert.That(grveas07Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas07Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas07Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas07Entry.SourceVertexCount, Is.EqualTo(5580));
            Assert.That(grveas07Entry.SourceTriangleCount, Is.EqualTo(1860));
            Assert.That(grveas07Entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(grveas07Entry.FarLodVertexCount, Is.EqualTo(3462));
            Assert.That(grveas07Entry.FarLodTriangleCount, Is.EqualTo(1154));
            Assert.That(grveas07Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas07Entry.FarLodTriangleCount, Is.LessThan(grveas07Entry.SourceTriangleCount));
            Assert.That(grveas07Entry.FarLodSubmeshCount, Is.LessThan(grveas07Entry.SourceSubmeshCount));
            Assert.That(grveas07Entry.FarLodMesh, Is.SameAs(grveas07Lod));
            Assert.That(grveas07Lod.bounds, Is.EqualTo(grveas07Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas07RuntimeMeshAssetPath), Is.EqualTo(grveas07Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas07RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas07Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas07RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas32Source, Is.Not.Null);
            Assert.That(grveas32Lod, Is.Not.Null);
            Assert.That(grveas32Entry.BlockRecordIndex, Is.EqualTo(1264));
            Assert.That(grveas32Entry.BlockPosition, Is.EqualTo(32105299L));
            Assert.That(grveas32Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas32Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas32Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas32Entry.SourceVertexCount, Is.EqualTo(5412));
            Assert.That(grveas32Entry.SourceTriangleCount, Is.EqualTo(1804));
            Assert.That(grveas32Entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(grveas32Entry.FarLodVertexCount, Is.EqualTo(3357));
            Assert.That(grveas32Entry.FarLodTriangleCount, Is.EqualTo(1119));
            Assert.That(grveas32Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas32Entry.FarLodTriangleCount, Is.LessThan(grveas32Entry.SourceTriangleCount));
            Assert.That(grveas32Entry.FarLodSubmeshCount, Is.LessThan(grveas32Entry.SourceSubmeshCount));
            Assert.That(grveas32Entry.FarLodMesh, Is.SameAs(grveas32Lod));
            Assert.That(grveas32Lod.bounds, Is.EqualTo(grveas32Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas32RuntimeMeshAssetPath), Is.EqualTo(grveas32Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas32RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas32Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas32RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas23Source, Is.Not.Null);
            Assert.That(grveas23Lod, Is.Not.Null);
            Assert.That(grveas23Entry.BlockRecordIndex, Is.EqualTo(1255));
            Assert.That(grveas23Entry.BlockPosition, Is.EqualTo(32017358L));
            Assert.That(grveas23Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas23Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas23Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas23Entry.SourceVertexCount, Is.EqualTo(4854));
            Assert.That(grveas23Entry.SourceTriangleCount, Is.EqualTo(1618));
            Assert.That(grveas23Entry.SourceSubmeshCount, Is.EqualTo(19));
            Assert.That(grveas23Entry.FarLodVertexCount, Is.EqualTo(3012));
            Assert.That(grveas23Entry.FarLodTriangleCount, Is.EqualTo(1004));
            Assert.That(grveas23Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas23Entry.FarLodTriangleCount, Is.LessThan(grveas23Entry.SourceTriangleCount));
            Assert.That(grveas23Entry.FarLodSubmeshCount, Is.LessThan(grveas23Entry.SourceSubmeshCount));
            Assert.That(grveas23Entry.FarLodMesh, Is.SameAs(grveas23Lod));
            Assert.That(grveas23Lod.bounds, Is.EqualTo(grveas23Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas23RuntimeMeshAssetPath), Is.EqualTo(grveas23Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas23RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas23Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas23RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
            Assert.That(grveas26Source, Is.Not.Null);
            Assert.That(grveas26Lod, Is.Not.Null);
            Assert.That(grveas26Entry.BlockRecordIndex, Is.EqualTo(1258));
            Assert.That(grveas26Entry.BlockPosition, Is.EqualTo(32046719L));
            Assert.That(grveas26Entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(grveas26Entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(grveas26Entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(grveas26Entry.SourceVertexCount, Is.EqualTo(3339));
            Assert.That(grveas26Entry.SourceTriangleCount, Is.EqualTo(1113));
            Assert.That(grveas26Entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(grveas26Entry.FarLodVertexCount, Is.EqualTo(2340));
            Assert.That(grveas26Entry.FarLodTriangleCount, Is.EqualTo(780));
            Assert.That(grveas26Entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(grveas26Entry.FarLodTriangleCount, Is.LessThan(grveas26Entry.SourceTriangleCount));
            Assert.That(grveas26Entry.FarLodSubmeshCount, Is.LessThan(grveas26Entry.SourceSubmeshCount));
            Assert.That(grveas26Entry.FarLodMesh, Is.SameAs(grveas26Lod));
            Assert.That(grveas26Lod.bounds, Is.EqualTo(grveas26Source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas26RuntimeMeshAssetPath), Is.EqualTo(grveas26Entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas26RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(grveas26Entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas26RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));

            string targetSourceText = File.ReadAllText(TargetSourcePath);
            int farBuildStart = targetSourceText.IndexOf("private void TryBuildFarProxy()", System.StringComparison.Ordinal);
            int offlineLookup = targetSourceText.IndexOf("if (TryBuildOfflineFarLodProxy())", farBuildStart);
            int runtimeBuild = targetSourceText.IndexOf("long estimate = EstimateProxyBytes(sourceMesh)", farBuildStart);
            Assert.That(farBuildStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(offlineLookup, Is.GreaterThan(farBuildStart));
            Assert.That(runtimeBuild, Is.GreaterThan(offlineLookup),
                "The offline exact-source candidate must be checked before runtime full-triangle construction.");
            StringAssert.Contains("if (farProxyMeshOwned && ownedMesh != null)", targetSourceText);
        }

        [Test]
        public void GRVEAS12CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS12.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas12SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas12RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1244));
            Assert.That(entry.BlockPosition, Is.EqualTo(31827377L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5400));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1800));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4317));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1439));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas12RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas12RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas12RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS42CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS42.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas42SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas42RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(605));
            Assert.That(entry.BlockPosition, Is.EqualTo(16519926L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6336));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2112));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3930));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1310));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas42RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas42RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas42RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS24CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS24.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas24SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas24RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1256));
            Assert.That(entry.BlockPosition, Is.EqualTo(32027124L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4143));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1381));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(23));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3312));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1104));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas24RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas24RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas24RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS17CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS17.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas17SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas17RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1249));
            Assert.That(entry.BlockPosition, Is.EqualTo(31956994L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5760));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1920));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3573));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1191));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas17RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas17RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas17RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS16CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS16.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas16SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas16RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1248));
            Assert.That(entry.BlockPosition, Is.EqualTo(31946998L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4737));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1579));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(23));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3792));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1264));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas16RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas16RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas16RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void CASTAA24CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "CASTAA24.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa24SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa24RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(253));
            Assert.That(entry.BlockPosition, Is.EqualTo(5550023L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4005));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1335));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3201));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1067));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Castaa24RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Castaa24RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Castaa24RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS08CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS08.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas08SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas08RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1240));
            Assert.That(entry.BlockPosition, Is.EqualTo(31778387L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(8964));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2988));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(5559));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1853));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas08RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas08RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas08RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS39CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS39.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas39SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas39RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(753));
            Assert.That(entry.BlockPosition, Is.EqualTo(20077376L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6288));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2096));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(12));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3897));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1299));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas39RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas39RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas39RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS28CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS28.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas28SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas28RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1260));
            Assert.That(entry.BlockPosition, Is.EqualTo(32065423L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5829));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1943));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3612));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1204));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas28RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas28RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas28RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS13CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS13.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas13SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas13RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1210));
            Assert.That(entry.BlockPosition, Is.EqualTo(30948412L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5232));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1744));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3246));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1082));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas13RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas13RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas13RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS03CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS03.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas03SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas03RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1179));
            Assert.That(entry.BlockPosition, Is.EqualTo(29950918L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4971));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1657));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3084));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1028));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas03RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas03RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas03RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS30CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS30.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas30SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas30RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1262));
            Assert.That(entry.BlockPosition, Is.EqualTo(32087215L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(3420));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1140));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2121));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(707));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas30RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas30RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas30RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void CASTAA13CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "CASTAA13.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa13SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Castaa13RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(316));
            Assert.That(entry.BlockPosition, Is.EqualTo(7095524L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(1887));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(629));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(8));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(1512));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(504));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Castaa13RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Castaa13RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Castaa13RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS18CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS18.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas18SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas18RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1250));
            Assert.That(entry.BlockPosition, Is.EqualTo(31968612L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5229));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1743));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3243));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1081));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas18RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas18RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas18RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS11CandidateBuildsExactPinnedOneSubmeshResourcesLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS11.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas11SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas11RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1216));
            Assert.That(entry.BlockPosition, Is.EqualTo(31090735L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4533));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1511));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(20));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2811));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(937));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas11RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas11RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas11RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS10CandidateUsesOnlyTheValidatedAggressiveOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS10.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas10SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas10RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1242));
            Assert.That(entry.BlockPosition, Is.EqualTo(31799172L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(9504));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(3168));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4752));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1584));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas10RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas10RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas10RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS06CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.GreaterThanOrEqualTo(57));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS06.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas06SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas06RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(57));
            Assert.That(entry.BlockPosition, Is.EqualTo(1664666L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(7158));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2386));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(21));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4440));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1480));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas06RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas06RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas06RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS15CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS15.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas15SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas15RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1223));
            Assert.That(entry.BlockPosition, Is.EqualTo(31426666L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6048));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2016));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(11));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3747));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1249));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas15RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas15RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas15RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS14CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS14.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas14SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas14RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1246));
            Assert.That(entry.BlockPosition, Is.EqualTo(31929672L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5193));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1731));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3222));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1074));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas14RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas14RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas14RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS35CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS35.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas35SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas35RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1267));
            Assert.That(entry.BlockPosition, Is.EqualTo(32134220L));
            Assert.That(entry.Climate, Is.EqualTo(ClimateBases.Temperate));
            Assert.That(entry.Season, Is.EqualTo(ClimateSeason.Summer));
            Assert.That(entry.WindowStyle, Is.EqualTo(WindowStyle.Day));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4596));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1532));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(16));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2850));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(950));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas35RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas35RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas35RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS29CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS29.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas29SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas29RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4167));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1389));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3336));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1112));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas29RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas29RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas29RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAM06CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAM06.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam06SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam06RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(7158));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2386));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(20));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4440));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1480));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveam06RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveam06RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveam06RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS38CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS38.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas38SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas38RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6642));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2214));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(16));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4116));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1372));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas38RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas38RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas38RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS02CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS02.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas02SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas02RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6468));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2156));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4008));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1336));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas02RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas02RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas02RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS01CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS01.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas01SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas01RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(11199));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(3733));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(6945));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(2315));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas01RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas01RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas01RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS00CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS00.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas00SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas00RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6789));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2263));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(17));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4212));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1404));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas00RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas00RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas00RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAL15CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL15.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal15SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal15RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(612));
            Assert.That(entry.BlockPosition, Is.EqualTo(16628794L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(6048));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(2016));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(9));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3747));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1249));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal15RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal15RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal15RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAL18CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL18.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal18SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal18RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(615));
            Assert.That(entry.BlockPosition, Is.EqualTo(16661179L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5229));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1743));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3240));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1080));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal18RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal18RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal18RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS36CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS36.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas36SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas36RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(59));
            Assert.That(entry.BlockPosition, Is.EqualTo(1749732L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(4575));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1525));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2835));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(945));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas36RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas36RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas36RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS33CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS33.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas33SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas33RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1265));
            Assert.That(entry.BlockPosition, Is.EqualTo(32115973L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(3804));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1268));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(21));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2358));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(786));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas33RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas33RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas33RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAS34CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAS34.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas34SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveas34RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(1266));
            Assert.That(entry.BlockPosition, Is.EqualTo(32125339L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(2961));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(987));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(14));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2367));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(789));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveas34RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveas34RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveas34RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAL14CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL14.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal14SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal14RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(611));
            Assert.That(entry.BlockPosition, Is.EqualTo(16618279L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5757));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1919));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(15));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(4029));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1343));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal14RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal14RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal14RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAL36CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL36.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal36SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal36RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(634));
            Assert.That(entry.BlockPosition, Is.EqualTo(16833193L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(5295));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1765));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(13));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(3285));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(1095));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal36RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal36RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal36RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void GRVEAL25CandidateUsesTheValidatedOneSubmeshLod()
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL25.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal25SourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveal25RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(623));
            Assert.That(entry.BlockPosition, Is.EqualTo(16728746L));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(3945));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(1315));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(12));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(2448));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(816));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(Grveal25RuntimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(Grveal25RuntimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(Grveal25RuntimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [TestCase("GRVEAS27.RMB", Grveas27SourceMeshAssetPath, Grveas27RuntimeMeshAssetPath, 1259, 32056313L, 3612, 1204, 12, 2241, 747)]
        [TestCase("GRVEAM19.RMB", Grveam19SourceMeshAssetPath, Grveam19RuntimeMeshAssetPath, 398, 9084719L, 4626, 1542, 11, 2871, 957)]
        [TestCase("GRVEAL24.RMB", Grveal24SourceMeshAssetPath, Grveal24RuntimeMeshAssetPath, 621, 16718580L, 4143, 1381, 23, 3315, 1105)]
        [TestCase("GRVEAM17.RMB", Grveam17SourceMeshAssetPath, Grveam17RuntimeMeshAssetPath, 244, 5468899L, 6099, 2033, 15, 3780, 1260)]
        [TestCase("GRVEAS40.RMB", Grveas40SourceMeshAssetPath, Grveas40RuntimeMeshAssetPath, 603, 16499410L, 5529, 1843, 15, 3429, 1143)]
        [TestCase("GRVEAM04.RMB", Grveam04SourceMeshAssetPath, Grveam04RuntimeMeshAssetPath, 49, 1361521L, 5400, 1800, 12, 3345, 1115)]
        [TestCase("GRVEAM31.RMB", Grveam31SourceMeshAssetPath, Grveam31RuntimeMeshAssetPath, 240, 5458292L, 3390, 1130, 10, 2373, 791)]
        [TestCase("GRVEAM34.RMB", Grveam34SourceMeshAssetPath, Grveam34RuntimeMeshAssetPath, 246, 5490233L, 3210, 1070, 13, 1992, 664)]
        [TestCase("GRVEAM22.RMB", Grveam22SourceMeshAssetPath, Grveam22RuntimeMeshAssetPath, 327, 7194873L, 2646, 882, 9, 2118, 706)]
        [TestCase("RUINAA10.RMB", Ruinaa10SourceMeshAssetPath, Ruinaa10RuntimeMeshAssetPath, 1226, 31454144L, 1296, 432, 12, 1038, 346)]
        [TestCase("RUINAA18.RMB", Ruinaa18SourceMeshAssetPath, Ruinaa18RuntimeMeshAssetPath, 889, 24799905L, 1197, 399, 9, 957, 319)]
        [TestCase("RUINAA02.RMB", Ruinaa02SourceMeshAssetPath, Ruinaa02RuntimeMeshAssetPath, 1293, 32845059L, 1206, 402, 9, 963, 321)]
        [TestCase("GRVEAM38.RMB", Grveam38SourceMeshAssetPath, Grveam38RuntimeMeshAssetPath, 251, 5538479L, 6078, 2026, 15, 3768, 1256)]
        [TestCase("GRVEAM39.RMB", Grveam39SourceMeshAssetPath, Grveam39RuntimeMeshAssetPath, 231, 5367832L, 5880, 1960, 11, 3648, 1216)]
        [TestCase("GRVEAM18.RMB", Grveam18SourceMeshAssetPath, Grveam18RuntimeMeshAssetPath, 394, 9010251L, 5229, 1743, 13, 3240, 1080)]
        [TestCase("GRVEAS19.RMB", Grveas19SourceMeshAssetPath, Grveas19RuntimeMeshAssetPath, 1251, 31979289L, 4626, 1542, 12, 2871, 957)]
        [TestCase("GRVEAM21.RMB", Grveam21SourceMeshAssetPath, Grveam21RuntimeMeshAssetPath, 399, 9094395L, 4380, 1460, 13, 2718, 906)]
        [TestCase("GRVEAM24.RMB", Grveam24SourceMeshAssetPath, Grveam24RuntimeMeshAssetPath, 400, 9105054L, 4143, 1381, 23, 3315, 1105)]
        [TestCase("GRVEAM33.RMB", Grveam33SourceMeshAssetPath, Grveam33RuntimeMeshAssetPath, 247, 5499246L, 3579, 1193, 18, 2862, 954)]
        [TestCase("GRVEAM30.RMB", Grveam30SourceMeshAssetPath, Grveam30RuntimeMeshAssetPath, 328, 7203459L, 3420, 1140, 12, 2121, 707)]
        [TestCase("GRVEAL11.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073211/GRVEAL11_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL11_Temperate_Summer_Day_OfflineFarLod.asset", 608, 16586975L, 4614, 1538, 17, 2862, 954)]
        [TestCase("GRVEAL16.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073204/GRVEAL16_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL16_Temperate_Summer_Day_OfflineFarLod.asset", 613, 16639565L, 4737, 1579, 21, 2937, 979)]
        [TestCase("GRVEAL17.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073320/GRVEAL17_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL17_Temperate_Summer_Day_OfflineFarLod.asset", 614, 16649561L, 6099, 2033, 15, 3780, 1260)]
        [TestCase("GRVEAL20.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073236/GRVEAL20_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL20_Temperate_Summer_Day_OfflineFarLod.asset", 1183, 30114387L, 3402, 1134, 18, 2724, 908)]
        [TestCase("GRVEAL26.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073317/GRVEAL26_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL26_Temperate_Summer_Day_OfflineFarLod.asset", 624, 16738555L, 3114, 1038, 14, 2181, 727)]
        [TestCase("GRVEAL28.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073132/GRVEAL28_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL28_Temperate_Summer_Day_OfflineFarLod.asset", 626, 16757127L, 5829, 1943, 14, 3612, 1204)]
        [TestCase("GRVEAL29.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073216/GRVEAL29_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL29_Temperate_Summer_Day_OfflineFarLod.asset", 627, 16769001L, 4242, 1414, 16, 3393, 1131)]
        [TestCase("GRVEAL30.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073232/GRVEAL30_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL30_Temperate_Summer_Day_OfflineFarLod.asset", 628, 16778717L, 3420, 1140, 12, 2121, 707)]
        [TestCase("GRVEAL31.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073241/GRVEAL31_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL31_Temperate_Summer_Day_OfflineFarLod.asset", 629, 16787730L, 3390, 1130, 10, 2373, 791)]
        [TestCase("GRVEAL40.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073149/GRVEAL40_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL40_Temperate_Summer_Day_OfflineFarLod.asset", 886, 24773614L, 5529, 1843, 15, 3429, 1143)]
        [TestCase("GRVEAL41.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073222/GRVEAL41_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL41_Temperate_Summer_Day_OfflineFarLod.asset", 711, 18811339L, 4086, 1362, 19, 3270, 1090)]
        [TestCase("GRVEAL42.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073300/GRVEAL42_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL42_Temperate_Summer_Day_OfflineFarLod.asset", 1279, 32431340L, 5772, 1924, 12, 3579, 1193)]
        [TestCase("GRVEAM14.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073141/GRVEAM14_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM14_Temperate_Summer_Day_OfflineFarLod.asset", 236, 5426498L, 5757, 1919, 15, 4029, 1343)]
        [TestCase("GRVEAM15.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073329/GRVEAM15_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM15_Temperate_Summer_Day_OfflineFarLod.asset", 238, 5437525L, 6048, 2016, 9, 3747, 1249)]
        [TestCase("GRVEAM27.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073245/GRVEAM27_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM27_Temperate_Summer_Day_OfflineFarLod.asset", 408, 9177967L, 3048, 1016, 11, 1887, 629)]
        [TestCase("GRVEAM28.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073251/GRVEAM28_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM28_Temperate_Summer_Day_OfflineFarLod.asset", 330, 7223142L, 5829, 1943, 14, 3612, 1204)]
        [TestCase("GRVEAM36.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073157/GRVEAM36_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM36_Temperate_Summer_Day_OfflineFarLod.asset", 250, 5527940L, 5295, 1765, 13, 3285, 1095)]
        [TestCase("GRVEAM37.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073248/GRVEAM37_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM37_Temperate_Summer_Day_OfflineFarLod.asset", 143, 4202489L, 2547, 849, 11, 1581, 527)]
        [TestCase("GRVEAM40.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073309/GRVEAM40_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM40_Temperate_Summer_Day_OfflineFarLod.asset", 145, 4220709L, 5529, 1843, 15, 3429, 1143)]
        [TestCase("GRVEAM41.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073227/GRVEAM41_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM41_Temperate_Summer_Day_OfflineFarLod.asset", 144, 4211195L, 4086, 1362, 19, 3270, 1090)]
        [TestCase("GRVEAL13.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073740/GRVEAL13_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL13_Temperate_Summer_Day_OfflineFarLod.asset", 610, 16606864L, 5232, 1744, 12, 4188, 1396)]
        [TestCase("GRVEAL19.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073754/GRVEAL19_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL19_Temperate_Summer_Day_OfflineFarLod.asset", 616, 16671856L, 4626, 1542, 11, 2871, 957)]
        [TestCase("GRVEAL35.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073759/GRVEAL35_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL35_Temperate_Summer_Day_OfflineFarLod.asset", 633, 16822295L, 4371, 1457, 13, 2712, 904)]
        [TestCase("GRVEAL37.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073809/GRVEAL37_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL37_Temperate_Summer_Day_OfflineFarLod.asset", 707, 18747990L, 2547, 849, 11, 1581, 527)]
        [TestCase("GRVEAM03.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073733/GRVEAM03_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM03_Temperate_Summer_Day_OfflineFarLod.asset", 329, 7212472L, 5268, 1756, 14, 3267, 1089)]
        [TestCase("GRVEAM16.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073748/GRVEAM16_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM16_Temperate_Summer_Day_OfflineFarLod.asset", 239, 5448296L, 4737, 1579, 21, 2937, 979)]
        [TestCase("GRVEAM20.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073804/GRVEAM20_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM20_Temperate_Summer_Day_OfflineFarLod.asset", 402, 9125382L, 3402, 1134, 18, 2724, 908)]
        public void GlobalOrdinaryOnlyCandidateUsesExactValidatedOneSubmeshLod(
            string blockName,
            string sourceMeshAssetPath,
            string runtimeMeshAssetPath,
            int recordIndex,
            long position,
            int sourceVertices,
            int sourceTriangles,
            int sourceSubmeshes,
            int lodVertices,
            int lodTriangles)
        {
            StringAssert.Contains("validated", PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate());

            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Validate(out string error), Is.True, error);
            Assert.That(catalog.Entries.Length, Is.EqualTo(ExpectedFarCatalogEntryCount));

            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, blockName);
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(sourceMeshAssetPath);
            Mesh lod = AssetDatabase.LoadAssetAtPath<Mesh>(runtimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(lod, Is.Not.Null);
            Assert.That(entry.BlockRecordIndex, Is.EqualTo(recordIndex));
            Assert.That(entry.BlockPosition, Is.EqualTo(position));
            Assert.That(entry.SourceVertexCount, Is.EqualTo(sourceVertices));
            Assert.That(entry.SourceTriangleCount, Is.EqualTo(sourceTriangles));
            Assert.That(entry.SourceSubmeshCount, Is.EqualTo(sourceSubmeshes));
            Assert.That(entry.FarLodVertexCount, Is.EqualTo(lodVertices));
            Assert.That(entry.FarLodTriangleCount, Is.EqualTo(lodTriangles));
            Assert.That(entry.FarLodSubmeshCount, Is.EqualTo(1));
            Assert.That(entry.FarLodMesh, Is.SameAs(lod));
            Assert.That(lod.bounds, Is.EqualTo(source.bounds));
            Assert.That(AssetDatabase.AssetPathToGUID(runtimeMeshAssetPath), Is.EqualTo(entry.FarLodMeshGuid));
            Assert.That(AssetDatabase.GetAssetDependencyHash(runtimeMeshAssetPath).ToString(),
                Is.EqualTo(entry.FarLodMeshDependencyHash));
            Assert.That(new FileInfo(Path.GetFullPath(runtimeMeshAssetPath)).Length, Is.GreaterThan(0));
        }

        [Test]
        public void CatalogRequiresExactBlockConditionGeometryMaterialsAndColorSpace()
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null, "Run the offline FAR catalog build contract first.");
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAL27.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(SourceMeshAssetPath);
            Assert.That(source, Is.Not.Null);

            GameObject owner = new GameObject("FAR catalog contract source");
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            Mesh mutatedSource = null;
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);

                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }

                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, true, "exact candidate key");
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong block name", blockName: "CASTAA01.RMB");
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong source record", recordIndex: entry.BlockRecordIndex + 1);
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong source position", position: entry.BlockPosition + 1);

                identity.Climate = ClimateBases.Desert;
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong climate");
                identity.Climate = entry.Climate;
                identity.Season = ClimateSeason.Winter;
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong season");
                identity.Season = entry.Season;
                identity.WindowStyle = WindowStyle.Night;
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong window state");
                identity.WindowStyle = entry.WindowStyle;

                ColorSpace otherColorSpace = entry.ColorSpace == ColorSpace.Gamma
                    ? ColorSpace.Linear : ColorSpace.Gamma;
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    otherColorSpace, false, "wrong color space");

                int[] changedTextureKeys = (int[])entry.SourceDefaultTextureKeys.Clone();
                changedTextureKeys[0]++;
                AssertResolve(catalog, identity, source, materials, changedTextureKeys,
                    entry.ColorSpace, false, "wrong source texture key");

                string originalName = materials[0].name;
                materials[0].name = originalName + " altered";
                AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong source material identity");
                materials[0].name = originalName;

                if (materials[0].HasProperty("_Color"))
                {
                    Color originalColor = materials[0].GetColor("_Color");
                    materials[0].SetColor("_Color", originalColor * 0.5f);
                    AssertResolve(catalog, identity, source, materials, entry.SourceDefaultTextureKeys,
                        entry.ColorSpace, false, "wrong source material tint");
                    materials[0].SetColor("_Color", originalColor);
                }

                mutatedSource = UnityEngine.Object.Instantiate(source);
                Vector3[] vertices = mutatedSource.vertices;
                vertices[0] += Vector3.right * 0.001f;
                mutatedSource.vertices = vertices;
                AssertResolve(catalog, identity, mutatedSource, materials, entry.SourceDefaultTextureKeys,
                    entry.ColorSpace, false, "wrong source geometry fingerprint");
            }
            finally
            {
                if (mutatedSource != null)
                    UnityEngine.Object.DestroyImmediate(mutatedSource);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CUSTAA05CandidateResolvesFromItsExactResourceMeshAndSourceIdentity()
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "CUSTAA05.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05SourceMeshAssetPath);
            Assert.That(source, Is.Not.Null);

            GameObject owner = new GameObject("CUSTAA05 FAR catalog contract source");
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }

                bool resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out PortableRuntimeV2ExteriorFarLodCatalog.Entry resolvedEntry, out string reason);
                Assert.That(resolved, Is.True, reason);
                Assert.That(resolvedEntry, Is.SameAs(entry));
                Assert.That(resolvedEntry.FarLodMesh, Is.SameAs(
                    AssetDatabase.LoadAssetAtPath<Mesh>(Custa05RuntimeMeshAssetPath)));

                resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex + 1, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out resolvedEntry, out reason);
                Assert.That(resolved, Is.False, "A different BLOCKS.BSA record must use fallback.");
            }
            finally
            {
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void GRVEAM11CandidateResolvesFromItsExactResourceMeshAndSourceIdentity()
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAM11.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11SourceMeshAssetPath);
            Assert.That(source, Is.Not.Null);

            GameObject owner = new GameObject("GRVEAM11 FAR catalog contract source");
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }

                bool resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out PortableRuntimeV2ExteriorFarLodCatalog.Entry resolvedEntry, out string reason);
                Assert.That(resolved, Is.True, reason);
                Assert.That(resolvedEntry, Is.SameAs(entry));
                Assert.That(resolvedEntry.FarLodMesh, Is.SameAs(
                    AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11RuntimeMeshAssetPath)));

                resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex + 1, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out resolvedEntry, out reason);
                Assert.That(resolved, Is.False, "A different BLOCKS.BSA record must use fallback.");

                identity.WindowStyle = WindowStyle.Night;
                resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out resolvedEntry, out reason);
                Assert.That(resolved, Is.False, "A day-only source candidate must use fallback for night windows.");
            }
            finally
            {
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [TestCase("GRVEAL00.RMB", Grveal00SourceMeshAssetPath, Grveal00RuntimeMeshAssetPath)]
        [TestCase("GRVEAL02.RMB", Grveal02SourceMeshAssetPath, Grveal02RuntimeMeshAssetPath)]
        [TestCase("GRVEAL03.RMB", Grveal03SourceMeshAssetPath, Grveal03RuntimeMeshAssetPath)]
        [TestCase("GRVEAL04.RMB", Grveal04SourceMeshAssetPath, Grveal04RuntimeMeshAssetPath)]
        [TestCase("RUINAA26.RMB", Ruinaa26SourceMeshAssetPath, Ruinaa26RuntimeMeshAssetPath)]
        [TestCase("RUINAA24.RMB", Ruinaa24SourceMeshAssetPath, Ruinaa24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS04.RMB", Grveas04SourceMeshAssetPath, Grveas04RuntimeMeshAssetPath)]
        [TestCase("CASTAA19.RMB", Castaa19SourceMeshAssetPath, Castaa19RuntimeMeshAssetPath)]
        [TestCase("RUINAA00.RMB", Ruinaa00SourceMeshAssetPath, Ruinaa00RuntimeMeshAssetPath)]
        [TestCase("RUINAA25.RMB", Ruinaa25SourceMeshAssetPath, Ruinaa25RuntimeMeshAssetPath)]
        [TestCase("CASTAA15.RMB", Castaa15SourceMeshAssetPath, Castaa15RuntimeMeshAssetPath)]
        [TestCase("GRVEAS25.RMB", Grveas25SourceMeshAssetPath, Grveas25RuntimeMeshAssetPath)]
        [TestCase("GRVEAS20.RMB", Grveas20SourceMeshAssetPath, Grveas20RuntimeMeshAssetPath)]
        [TestCase("GRVEAS22.RMB", Grveas22SourceMeshAssetPath, Grveas22RuntimeMeshAssetPath)]
        [TestCase("CASTAA32.RMB", Castaa32SourceMeshAssetPath, Castaa32RuntimeMeshAssetPath)]
        [TestCase("GRVEAS21.RMB", Grveas21SourceMeshAssetPath, Grveas21RuntimeMeshAssetPath)]
        [TestCase("GRVEAS31.RMB", Grveas31SourceMeshAssetPath, Grveas31RuntimeMeshAssetPath)]
        [TestCase("GRVEAS37.RMB", Grveas37SourceMeshAssetPath, Grveas37RuntimeMeshAssetPath)]
        [TestCase("GRVEAS07.RMB", Grveas07SourceMeshAssetPath, Grveas07RuntimeMeshAssetPath)]
        [TestCase("GRVEAS32.RMB", Grveas32SourceMeshAssetPath, Grveas32RuntimeMeshAssetPath)]
        [TestCase("GRVEAS23.RMB", Grveas23SourceMeshAssetPath, Grveas23RuntimeMeshAssetPath)]
        [TestCase("GRVEAS26.RMB", Grveas26SourceMeshAssetPath, Grveas26RuntimeMeshAssetPath)]
        [TestCase("GRVEAS12.RMB", Grveas12SourceMeshAssetPath, Grveas12RuntimeMeshAssetPath)]
        [TestCase("GRVEAS42.RMB", Grveas42SourceMeshAssetPath, Grveas42RuntimeMeshAssetPath)]
        [TestCase("GRVEAS24.RMB", Grveas24SourceMeshAssetPath, Grveas24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS17.RMB", Grveas17SourceMeshAssetPath, Grveas17RuntimeMeshAssetPath)]
        [TestCase("GRVEAS16.RMB", Grveas16SourceMeshAssetPath, Grveas16RuntimeMeshAssetPath)]
        [TestCase("CASTAA24.RMB", Castaa24SourceMeshAssetPath, Castaa24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS08.RMB", Grveas08SourceMeshAssetPath, Grveas08RuntimeMeshAssetPath)]
        [TestCase("GRVEAS39.RMB", Grveas39SourceMeshAssetPath, Grveas39RuntimeMeshAssetPath)]
        [TestCase("GRVEAS28.RMB", Grveas28SourceMeshAssetPath, Grveas28RuntimeMeshAssetPath)]
        [TestCase("GRVEAS13.RMB", Grveas13SourceMeshAssetPath, Grveas13RuntimeMeshAssetPath)]
        [TestCase("GRVEAS03.RMB", Grveas03SourceMeshAssetPath, Grveas03RuntimeMeshAssetPath)]
        [TestCase("GRVEAS30.RMB", Grveas30SourceMeshAssetPath, Grveas30RuntimeMeshAssetPath)]
        [TestCase("CASTAA13.RMB", Castaa13SourceMeshAssetPath, Castaa13RuntimeMeshAssetPath)]
        [TestCase("GRVEAS18.RMB", Grveas18SourceMeshAssetPath, Grveas18RuntimeMeshAssetPath)]
        [TestCase("GRVEAS11.RMB", Grveas11SourceMeshAssetPath, Grveas11RuntimeMeshAssetPath)]
        [TestCase("GRVEAS10.RMB", Grveas10SourceMeshAssetPath, Grveas10RuntimeMeshAssetPath)]
        [TestCase("GRVEAS06.RMB", Grveas06SourceMeshAssetPath, Grveas06RuntimeMeshAssetPath)]
        [TestCase("GRVEAS15.RMB", Grveas15SourceMeshAssetPath, Grveas15RuntimeMeshAssetPath)]
        [TestCase("GRVEAS14.RMB", Grveas14SourceMeshAssetPath, Grveas14RuntimeMeshAssetPath)]
        [TestCase("GRVEAS35.RMB", Grveas35SourceMeshAssetPath, Grveas35RuntimeMeshAssetPath)]
        [TestCase("GRVEAS29.RMB", Grveas29SourceMeshAssetPath, Grveas29RuntimeMeshAssetPath)]
        [TestCase("GRVEAM06.RMB", Grveam06SourceMeshAssetPath, Grveam06RuntimeMeshAssetPath)]
        [TestCase("GRVEAS38.RMB", Grveas38SourceMeshAssetPath, Grveas38RuntimeMeshAssetPath)]
        [TestCase("GRVEAS02.RMB", Grveas02SourceMeshAssetPath, Grveas02RuntimeMeshAssetPath)]
        [TestCase("GRVEAS01.RMB", Grveas01SourceMeshAssetPath, Grveas01RuntimeMeshAssetPath)]
        [TestCase("GRVEAS00.RMB", Grveas00SourceMeshAssetPath, Grveas00RuntimeMeshAssetPath)]
        [TestCase("GRVEAL15.RMB", Grveal15SourceMeshAssetPath, Grveal15RuntimeMeshAssetPath)]
        [TestCase("GRVEAL18.RMB", Grveal18SourceMeshAssetPath, Grveal18RuntimeMeshAssetPath)]
        [TestCase("GRVEAS36.RMB", Grveas36SourceMeshAssetPath, Grveas36RuntimeMeshAssetPath)]
        [TestCase("GRVEAS33.RMB", Grveas33SourceMeshAssetPath, Grveas33RuntimeMeshAssetPath)]
        [TestCase("GRVEAS34.RMB", Grveas34SourceMeshAssetPath, Grveas34RuntimeMeshAssetPath)]
        [TestCase("GRVEAL14.RMB", Grveal14SourceMeshAssetPath, Grveal14RuntimeMeshAssetPath)]
        [TestCase("GRVEAL36.RMB", Grveal36SourceMeshAssetPath, Grveal36RuntimeMeshAssetPath)]
        public void OfflineCandidateResolvesFromItsExactResourceMeshAndSourceIdentity(
            string blockName,
            string sourceMeshAssetPath,
            string runtimeMeshAssetPath)
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            Assert.That(catalog, Is.Not.Null);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, blockName);
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(sourceMeshAssetPath);
            Assert.That(source, Is.Not.Null);

            GameObject owner = new GameObject(blockName + " FAR catalog contract source");
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }

                bool resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out PortableRuntimeV2ExteriorFarLodCatalog.Entry resolvedEntry, out string reason);
                Assert.That(resolved, Is.True, reason);
                Assert.That(resolvedEntry, Is.SameAs(entry));
                Assert.That(resolvedEntry.FarLodMesh, Is.SameAs(
                    AssetDatabase.LoadAssetAtPath<Mesh>(runtimeMeshAssetPath)));

                resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex + 1, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out resolvedEntry, out reason);
                Assert.That(resolved, Is.False, "A different BLOCKS.BSA record must use fallback.");

                identity.WindowStyle = WindowStyle.Night;
                resolved = catalog.TryResolve(
                    entry.BlockName, entry.BlockRecordIndex, entry.BlockPosition, identity, source, materials,
                    entry.SourceDefaultTextureKeys, entry.ColorSpace,
                    out resolvedEntry, out reason);
                Assert.That(resolved, Is.False, "A day-only source candidate must use fallback for night windows.");
            }
            finally
            {
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void CUSTAA05TargetUsesOfflineFarMeshAndRestoresStockRendererAndCollider()
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "CUSTAA05.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05SourceMeshAssetPath);
            Mesh offlineLod = AssetDatabase.LoadAssetAtPath<Mesh>(Custa05RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(offlineLod, Is.Not.Null);

            GameObject blockRoot = new GameObject("DaggerfallBlock [CUSTAA05.RMB]");
            GameObject owner = new GameObject("CombinedModels");
            owner.transform.SetParent(blockRoot.transform, false);
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            PortableRuntimeV2StockCombinedModelsTierTarget target = null;
            MeshCollider collider = null;
            List<Material> materialScratch = null;
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                MeshRenderer sourceRenderer = owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                collider = owner.AddComponent<MeshCollider>();
                collider.sharedMesh = source;
                collider.enabled = true;

                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }
                sourceRenderer.sharedMaterials = materials.ToArray();

                target = owner.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                SetPrivateField(target, "sourceRenderer", sourceRenderer);
                SetPrivateField(target, "sourceFilter", owner.GetComponent<MeshFilter>());
                SetPrivateField(target, "sourceMesh", source);
                SetPrivateField(target, "daggerfallMesh", identity);
                SetPrivateField(target, "originalMaterials", materials.ToArray());
                SetPrivateField(target, "hasOwnership", true);
                SetPrivateField(target, "requestedTier", PortableRuntimeV2ScreenSpaceTier.Near);
                SetPrivateField(target, "expectedSourceEnabled", true);
                SetPrivateField(target, "expectedFarEnabled", false);

                FieldInfo scratchField = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                    "MaterialScratch", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(scratchField, Is.Not.Null);
                materialScratch = (List<Material>)scratchField.GetValue(null);
                materialScratch.Clear();
                materialScratch.AddRange(materials);

                MethodInfo buildOfflineFar = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                    "TryBuildOfflineFarLodProxy", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(buildOfflineFar, Is.Not.Null);

                identity.WindowStyle = WindowStyle.Night;
                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.False,
                    "The day-only asset must fail closed when the source selects night windows.");
                Assert.That(sourceRenderer.enabled, Is.True);
                identity.WindowStyle = entry.WindowStyle;

                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.True);
                Transform proxyTransform = target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                Assert.That(proxyTransform, Is.Not.Null);
                MeshRenderer proxyRenderer = proxyTransform.GetComponent<MeshRenderer>();
                Assert.That(proxyRenderer, Is.Not.Null);
                Assert.That(proxyRenderer, Is.Not.SameAs(sourceRenderer));
                Assert.That(proxyRenderer.sharedMaterial, Is.Not.Null);
                Assert.That(proxyTransform.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(offlineLod));
                Assert.That(proxyRenderer.enabled, Is.False,
                    "The proxy must remain disabled until the tier handoff publishes it.");
                Assert.That(sourceRenderer.enabled, Is.True);

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far), Is.True);
                Assert.That(sourceRenderer.enabled, Is.False);
                Assert.That(proxyRenderer.enabled, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer.enabled, Is.False);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryRestoreTierOwnership(), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer == null, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));
                Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(Custa05RuntimeMeshAssetPath), Is.SameAs(offlineLod),
                    "Restoring Stock must not destroy the shared Resources mesh.");
            }
            finally
            {
                if (target != null)
                    target.TryRestoreTierOwnership();
                if (materialScratch != null)
                    materialScratch.Clear();
                if (blockRoot != null)
                    UnityEngine.Object.DestroyImmediate(blockRoot);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
            }
        }

        [Test]
        public void GRVEAM11TargetUsesOfflineFarMeshAndRestoresStockRendererAndCollider()
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, "GRVEAM11.RMB");
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11SourceMeshAssetPath);
            Mesh offlineLod = AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11RuntimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(offlineLod, Is.Not.Null);

            GameObject blockRoot = new GameObject("DaggerfallBlock [GRVEAM11.RMB]");
            GameObject owner = new GameObject("CombinedModels");
            owner.transform.SetParent(blockRoot.transform, false);
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            PortableRuntimeV2StockCombinedModelsTierTarget target = null;
            MeshCollider collider = null;
            List<Material> materialScratch = null;
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                MeshRenderer sourceRenderer = owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                collider = owner.AddComponent<MeshCollider>();
                collider.sharedMesh = source;
                collider.enabled = true;

                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }
                sourceRenderer.sharedMaterials = materials.ToArray();

                target = owner.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                SetPrivateField(target, "sourceRenderer", sourceRenderer);
                SetPrivateField(target, "sourceFilter", owner.GetComponent<MeshFilter>());
                SetPrivateField(target, "sourceMesh", source);
                SetPrivateField(target, "daggerfallMesh", identity);
                SetPrivateField(target, "originalMaterials", materials.ToArray());
                SetPrivateField(target, "hasOwnership", true);
                SetPrivateField(target, "requestedTier", PortableRuntimeV2ScreenSpaceTier.Near);
                SetPrivateField(target, "expectedSourceEnabled", true);
                SetPrivateField(target, "expectedFarEnabled", false);

                FieldInfo scratchField = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                    "MaterialScratch", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(scratchField, Is.Not.Null);
                materialScratch = (List<Material>)scratchField.GetValue(null);
                materialScratch.Clear();
                materialScratch.AddRange(materials);

                MethodInfo buildOfflineFar = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                    "TryBuildOfflineFarLodProxy", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(buildOfflineFar, Is.Not.Null);

                identity.WindowStyle = WindowStyle.Night;
                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.False,
                    "The day-only asset must fail closed when the source selects night windows.");
                Assert.That(sourceRenderer.enabled, Is.True);
                identity.WindowStyle = entry.WindowStyle;

                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.True);
                Transform proxyTransform = target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                Assert.That(proxyTransform, Is.Not.Null);
                MeshRenderer proxyRenderer = proxyTransform.GetComponent<MeshRenderer>();
                Assert.That(proxyRenderer, Is.Not.Null);
                Assert.That(proxyRenderer, Is.Not.SameAs(sourceRenderer));
                Assert.That(proxyRenderer.sharedMaterial, Is.Not.Null);
                Assert.That(proxyTransform.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(offlineLod));
                Assert.That(proxyRenderer.enabled, Is.False,
                    "The proxy must remain disabled until the tier handoff publishes it.");
                Assert.That(sourceRenderer.enabled, Is.True);

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far), Is.True);
                Assert.That(sourceRenderer.enabled, Is.False);
                Assert.That(proxyRenderer.enabled, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer.enabled, Is.False);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryRestoreTierOwnership(), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer == null, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));
                Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(Grveam11RuntimeMeshAssetPath), Is.SameAs(offlineLod),
                    "Restoring Stock must not destroy the shared Resources mesh.");
            }
            finally
            {
                if (target != null)
                    target.TryRestoreTierOwnership();
                if (materialScratch != null)
                    materialScratch.Clear();
                if (blockRoot != null)
                    UnityEngine.Object.DestroyImmediate(blockRoot);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
            }
        }

        [TestCase("GRVEAL00.RMB", Grveal00SourceMeshAssetPath, Grveal00RuntimeMeshAssetPath)]
        [TestCase("GRVEAL02.RMB", Grveal02SourceMeshAssetPath, Grveal02RuntimeMeshAssetPath)]
        [TestCase("GRVEAL03.RMB", Grveal03SourceMeshAssetPath, Grveal03RuntimeMeshAssetPath)]
        [TestCase("GRVEAL04.RMB", Grveal04SourceMeshAssetPath, Grveal04RuntimeMeshAssetPath)]
        [TestCase("RUINAA26.RMB", Ruinaa26SourceMeshAssetPath, Ruinaa26RuntimeMeshAssetPath)]
        [TestCase("RUINAA24.RMB", Ruinaa24SourceMeshAssetPath, Ruinaa24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS04.RMB", Grveas04SourceMeshAssetPath, Grveas04RuntimeMeshAssetPath)]
        [TestCase("CASTAA19.RMB", Castaa19SourceMeshAssetPath, Castaa19RuntimeMeshAssetPath)]
        [TestCase("RUINAA00.RMB", Ruinaa00SourceMeshAssetPath, Ruinaa00RuntimeMeshAssetPath)]
        [TestCase("RUINAA25.RMB", Ruinaa25SourceMeshAssetPath, Ruinaa25RuntimeMeshAssetPath)]
        [TestCase("CASTAA15.RMB", Castaa15SourceMeshAssetPath, Castaa15RuntimeMeshAssetPath)]
        [TestCase("GRVEAS25.RMB", Grveas25SourceMeshAssetPath, Grveas25RuntimeMeshAssetPath)]
        [TestCase("GRVEAS20.RMB", Grveas20SourceMeshAssetPath, Grveas20RuntimeMeshAssetPath)]
        [TestCase("GRVEAS22.RMB", Grveas22SourceMeshAssetPath, Grveas22RuntimeMeshAssetPath)]
        [TestCase("CASTAA32.RMB", Castaa32SourceMeshAssetPath, Castaa32RuntimeMeshAssetPath)]
        [TestCase("GRVEAS21.RMB", Grveas21SourceMeshAssetPath, Grveas21RuntimeMeshAssetPath)]
        [TestCase("GRVEAS31.RMB", Grveas31SourceMeshAssetPath, Grveas31RuntimeMeshAssetPath)]
        [TestCase("GRVEAS37.RMB", Grveas37SourceMeshAssetPath, Grveas37RuntimeMeshAssetPath)]
        [TestCase("GRVEAS07.RMB", Grveas07SourceMeshAssetPath, Grveas07RuntimeMeshAssetPath)]
        [TestCase("GRVEAS32.RMB", Grveas32SourceMeshAssetPath, Grveas32RuntimeMeshAssetPath)]
        [TestCase("GRVEAS23.RMB", Grveas23SourceMeshAssetPath, Grveas23RuntimeMeshAssetPath)]
        [TestCase("GRVEAS26.RMB", Grveas26SourceMeshAssetPath, Grveas26RuntimeMeshAssetPath)]
        [TestCase("GRVEAS12.RMB", Grveas12SourceMeshAssetPath, Grveas12RuntimeMeshAssetPath)]
        [TestCase("GRVEAS42.RMB", Grveas42SourceMeshAssetPath, Grveas42RuntimeMeshAssetPath)]
        [TestCase("GRVEAS24.RMB", Grveas24SourceMeshAssetPath, Grveas24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS17.RMB", Grveas17SourceMeshAssetPath, Grveas17RuntimeMeshAssetPath)]
        [TestCase("GRVEAS16.RMB", Grveas16SourceMeshAssetPath, Grveas16RuntimeMeshAssetPath)]
        [TestCase("CASTAA24.RMB", Castaa24SourceMeshAssetPath, Castaa24RuntimeMeshAssetPath)]
        [TestCase("GRVEAS08.RMB", Grveas08SourceMeshAssetPath, Grveas08RuntimeMeshAssetPath)]
        [TestCase("GRVEAS39.RMB", Grveas39SourceMeshAssetPath, Grveas39RuntimeMeshAssetPath)]
        [TestCase("GRVEAS28.RMB", Grveas28SourceMeshAssetPath, Grveas28RuntimeMeshAssetPath)]
        [TestCase("GRVEAS13.RMB", Grveas13SourceMeshAssetPath, Grveas13RuntimeMeshAssetPath)]
        [TestCase("GRVEAS03.RMB", Grveas03SourceMeshAssetPath, Grveas03RuntimeMeshAssetPath)]
        [TestCase("GRVEAS30.RMB", Grveas30SourceMeshAssetPath, Grveas30RuntimeMeshAssetPath)]
        [TestCase("CASTAA13.RMB", Castaa13SourceMeshAssetPath, Castaa13RuntimeMeshAssetPath)]
        [TestCase("GRVEAS18.RMB", Grveas18SourceMeshAssetPath, Grveas18RuntimeMeshAssetPath)]
        [TestCase("GRVEAS11.RMB", Grveas11SourceMeshAssetPath, Grveas11RuntimeMeshAssetPath)]
        [TestCase("GRVEAS10.RMB", Grveas10SourceMeshAssetPath, Grveas10RuntimeMeshAssetPath)]
        [TestCase("GRVEAS06.RMB", Grveas06SourceMeshAssetPath, Grveas06RuntimeMeshAssetPath)]
        [TestCase("GRVEAS15.RMB", Grveas15SourceMeshAssetPath, Grveas15RuntimeMeshAssetPath)]
        [TestCase("GRVEAS14.RMB", Grveas14SourceMeshAssetPath, Grveas14RuntimeMeshAssetPath)]
        [TestCase("GRVEAS35.RMB", Grveas35SourceMeshAssetPath, Grveas35RuntimeMeshAssetPath)]
        [TestCase("GRVEAS29.RMB", Grveas29SourceMeshAssetPath, Grveas29RuntimeMeshAssetPath)]
        [TestCase("GRVEAM06.RMB", Grveam06SourceMeshAssetPath, Grveam06RuntimeMeshAssetPath)]
        [TestCase("GRVEAS38.RMB", Grveas38SourceMeshAssetPath, Grveas38RuntimeMeshAssetPath)]
        [TestCase("GRVEAS02.RMB", Grveas02SourceMeshAssetPath, Grveas02RuntimeMeshAssetPath)]
        [TestCase("GRVEAS01.RMB", Grveas01SourceMeshAssetPath, Grveas01RuntimeMeshAssetPath)]
        [TestCase("GRVEAS00.RMB", Grveas00SourceMeshAssetPath, Grveas00RuntimeMeshAssetPath)]
        [TestCase("GRVEAL15.RMB", Grveal15SourceMeshAssetPath, Grveal15RuntimeMeshAssetPath)]
        [TestCase("GRVEAL18.RMB", Grveal18SourceMeshAssetPath, Grveal18RuntimeMeshAssetPath)]
        [TestCase("GRVEAS36.RMB", Grveas36SourceMeshAssetPath, Grveas36RuntimeMeshAssetPath)]
        [TestCase("GRVEAS33.RMB", Grveas33SourceMeshAssetPath, Grveas33RuntimeMeshAssetPath)]
        [TestCase("GRVEAS34.RMB", Grveas34SourceMeshAssetPath, Grveas34RuntimeMeshAssetPath)]
        [TestCase("GRVEAL14.RMB", Grveal14SourceMeshAssetPath, Grveal14RuntimeMeshAssetPath)]
        [TestCase("GRVEAL36.RMB", Grveal36SourceMeshAssetPath, Grveal36RuntimeMeshAssetPath)]
        [TestCase("GRVEAL25.RMB", Grveal25SourceMeshAssetPath, Grveal25RuntimeMeshAssetPath)]
        [TestCase("GRVEAS27.RMB", Grveas27SourceMeshAssetPath, Grveas27RuntimeMeshAssetPath)]
        [TestCase("GRVEAM19.RMB", Grveam19SourceMeshAssetPath, Grveam19RuntimeMeshAssetPath)]
        [TestCase("GRVEAL24.RMB", Grveal24SourceMeshAssetPath, Grveal24RuntimeMeshAssetPath)]
        [TestCase("GRVEAM17.RMB", Grveam17SourceMeshAssetPath, Grveam17RuntimeMeshAssetPath)]
        [TestCase("GRVEAS40.RMB", Grveas40SourceMeshAssetPath, Grveas40RuntimeMeshAssetPath)]
        [TestCase("GRVEAM31.RMB", Grveam31SourceMeshAssetPath, Grveam31RuntimeMeshAssetPath)]
        [TestCase("GRVEAM34.RMB", Grveam34SourceMeshAssetPath, Grveam34RuntimeMeshAssetPath)]
        [TestCase("GRVEAM22.RMB", Grveam22SourceMeshAssetPath, Grveam22RuntimeMeshAssetPath)]
        [TestCase("RUINAA10.RMB", Ruinaa10SourceMeshAssetPath, Ruinaa10RuntimeMeshAssetPath)]
        [TestCase("RUINAA18.RMB", Ruinaa18SourceMeshAssetPath, Ruinaa18RuntimeMeshAssetPath)]
        [TestCase("RUINAA02.RMB", Ruinaa02SourceMeshAssetPath, Ruinaa02RuntimeMeshAssetPath)]
        [TestCase("GRVEAM38.RMB", Grveam38SourceMeshAssetPath, Grveam38RuntimeMeshAssetPath)]
        [TestCase("GRVEAM39.RMB", Grveam39SourceMeshAssetPath, Grveam39RuntimeMeshAssetPath)]
        [TestCase("GRVEAM18.RMB", Grveam18SourceMeshAssetPath, Grveam18RuntimeMeshAssetPath)]
        [TestCase("GRVEAS19.RMB", Grveas19SourceMeshAssetPath, Grveas19RuntimeMeshAssetPath)]
        [TestCase("GRVEAM21.RMB", Grveam21SourceMeshAssetPath, Grveam21RuntimeMeshAssetPath)]
        [TestCase("GRVEAM24.RMB", Grveam24SourceMeshAssetPath, Grveam24RuntimeMeshAssetPath)]
        [TestCase("GRVEAM33.RMB", Grveam33SourceMeshAssetPath, Grveam33RuntimeMeshAssetPath)]
        [TestCase("GRVEAM30.RMB", Grveam30SourceMeshAssetPath, Grveam30RuntimeMeshAssetPath)]
        [TestCase("GRVEAL08.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_070724/GRVEAL08_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL08_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM42.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_070745/GRVEAM42_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM42_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM07.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_070753/GRVEAM07_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM07_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM32.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_070802/GRVEAM32_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM32_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM13.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_070808/GRVEAM13_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM13_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM23.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_071152/GRVEAM23_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM23_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL21.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_071157/GRVEAL21_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL21_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM29.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_071202/GRVEAM29_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM29_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL33.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_071208/GRVEAL33_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL33_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM08.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_071212/GRVEAM08_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM08_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL11.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073211/GRVEAL11_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL11_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL16.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073204/GRVEAL16_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL16_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL17.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073320/GRVEAL17_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL17_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL20.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073236/GRVEAL20_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL20_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL26.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073317/GRVEAL26_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL26_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL28.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073132/GRVEAL28_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL28_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL29.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073216/GRVEAL29_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL29_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL30.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073232/GRVEAL30_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL30_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL31.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073241/GRVEAL31_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL31_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL40.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073149/GRVEAL40_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL40_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL41.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073222/GRVEAL41_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL41_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL42.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073300/GRVEAL42_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL42_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM14.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073141/GRVEAM14_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM14_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM15.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073329/GRVEAM15_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM15_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM27.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073245/GRVEAM27_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM27_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM28.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073251/GRVEAM28_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM28_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM36.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073157/GRVEAM36_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM36_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM37.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073248/GRVEAM37_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM37_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM40.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073309/GRVEAM40_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM40_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM41.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073227/GRVEAM41_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM41_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL13.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073740/GRVEAL13_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL13_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL19.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073754/GRVEAL19_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL19_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL35.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073759/GRVEAL35_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL35_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAL37.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073809/GRVEAL37_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAL37_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM03.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073733/GRVEAM03_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM03_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM16.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073748/GRVEAM16_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM16_Temperate_Summer_Day_OfflineFarLod.asset")]
        [TestCase("GRVEAM20.RMB", "Assets/Editor/PortableRuntimeV2/Experiments/OfflineRmbLodPrototype/Output/20261019_073804/GRVEAM20_CombinedModels_Stock.asset", "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/GRVEAM20_Temperate_Summer_Day_OfflineFarLod.asset")]
        public void OfflineTargetUsesFarMeshAndRestoresStockRendererAndCollider(
            string blockName,
            string sourceMeshAssetPath,
            string runtimeMeshAssetPath)
        {
            PortableRuntimeV2ExteriorFarLodCatalogBuilder.BuildOrValidate();
            PortableRuntimeV2ExteriorFarLodCatalog catalog =
                AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(CatalogAssetPath);
            PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = FindEntry(catalog, blockName);
            Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(sourceMeshAssetPath);
            Mesh offlineLod = AssetDatabase.LoadAssetAtPath<Mesh>(runtimeMeshAssetPath);
            Assert.That(source, Is.Not.Null);
            Assert.That(offlineLod, Is.Not.Null);

            GameObject blockRoot = new GameObject("DaggerfallBlock [" + blockName + "]");
            GameObject owner = new GameObject("CombinedModels");
            owner.transform.SetParent(blockRoot.transform, false);
            List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
            PortableRuntimeV2StockCombinedModelsTierTarget target = null;
            MeshCollider collider = null;
            List<Material> materialScratch = null;
            try
            {
                owner.AddComponent<MeshFilter>().sharedMesh = source;
                MeshRenderer sourceRenderer = owner.AddComponent<MeshRenderer>();
                DaggerfallMesh identity = owner.AddComponent<DaggerfallMesh>();
                identity.Climate = entry.Climate;
                identity.Season = entry.Season;
                identity.WindowStyle = entry.WindowStyle;
                identity.SetDefaultTextures(entry.SourceDefaultTextureKeys);
                collider = owner.AddComponent<MeshCollider>();
                collider.sharedMesh = source;
                collider.enabled = true;

                Shader shader = Shader.Find(PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName);
                Assert.That(shader, Is.Not.Null);
                for (int i = 0; i < entry.SourceSubmeshCount; i++)
                {
                    Material material = new Material(shader);
                    material.name = entry.SourceMaterialNames[i];
                    if (entry.SourceMaterialHasColor[i])
                        material.SetColor("_Color", entry.SourceMaterialColors[i]);
                    materials.Add(material);
                }
                sourceRenderer.sharedMaterials = materials.ToArray();

                target = owner.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                SetPrivateField(target, "sourceRenderer", sourceRenderer);
                SetPrivateField(target, "sourceFilter", owner.GetComponent<MeshFilter>());
                SetPrivateField(target, "sourceMesh", source);
                SetPrivateField(target, "daggerfallMesh", identity);
                SetPrivateField(target, "originalMaterials", materials.ToArray());
                SetPrivateField(target, "hasOwnership", true);
                SetPrivateField(target, "requestedTier", PortableRuntimeV2ScreenSpaceTier.Near);
                SetPrivateField(target, "expectedSourceEnabled", true);
                SetPrivateField(target, "expectedFarEnabled", false);

                FieldInfo scratchField = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                    "MaterialScratch", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(scratchField, Is.Not.Null);
                materialScratch = (List<Material>)scratchField.GetValue(null);
                materialScratch.Clear();
                materialScratch.AddRange(materials);

                MethodInfo buildOfflineFar = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                    "TryBuildOfflineFarLodProxy", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(buildOfflineFar, Is.Not.Null);

                identity.WindowStyle = WindowStyle.Night;
                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.False,
                    "The day-only asset must fail closed when the source selects night.");
                Assert.That(sourceRenderer.enabled, Is.True);
                identity.WindowStyle = entry.WindowStyle;

                Assert.That((bool)buildOfflineFar.Invoke(target, null), Is.True);
                Transform proxyTransform = target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                Assert.That(proxyTransform, Is.Not.Null);
                MeshRenderer proxyRenderer = proxyTransform.GetComponent<MeshRenderer>();
                Assert.That(proxyRenderer, Is.Not.Null);
                Assert.That(proxyRenderer, Is.Not.SameAs(sourceRenderer));
                Assert.That(proxyRenderer.sharedMaterial, Is.Not.Null);
                Assert.That(proxyTransform.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(offlineLod));
                Assert.That(proxyRenderer.enabled, Is.False,
                    "The proxy must remain disabled until the tier handoff publishes it.");
                Assert.That(sourceRenderer.enabled, Is.True);

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far), Is.True);
                Assert.That(sourceRenderer.enabled, Is.False);
                Assert.That(proxyRenderer.enabled, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer.enabled, Is.False);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));

                Assert.That(target.TryRestoreTierOwnership(), Is.True);
                Assert.That(sourceRenderer.enabled, Is.True);
                Assert.That(proxyRenderer == null, Is.True);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.sharedMesh, Is.SameAs(source));
                Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(runtimeMeshAssetPath), Is.SameAs(offlineLod),
                    "Restoring Stock must not destroy the shared Resources mesh.");
            }
            finally
            {
                if (target != null)
                    target.TryRestoreTierOwnership();
                if (materialScratch != null)
                    materialScratch.Clear();
                if (blockRoot != null)
                    UnityEngine.Object.DestroyImmediate(blockRoot);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] != null)
                        UnityEngine.Object.DestroyImmediate(materials[i]);
                }
            }
        }

        private static void AssertResolve(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            DaggerfallMesh identity,
            Mesh source,
            IList<Material> materials,
            int[] textureKeys,
            ColorSpace colorSpace,
            bool expected,
            string label,
            string blockName = "GRVEAL27.RMB",
            int recordIndex = 625,
            long position = 16748083L)
        {
            bool resolved = catalog.TryResolve(
                blockName,
                recordIndex,
                position,
                identity,
                source,
                materials,
                textureKeys,
                colorSpace,
                out PortableRuntimeV2ExteriorFarLodCatalog.Entry entry,
                out string reason);
            Assert.That(resolved, Is.EqualTo(expected), label + " / " + reason);
            if (expected)
                Assert.That(entry.FarLodMesh, Is.Not.Null, label);
        }

        private static PortableRuntimeV2ExteriorFarLodCatalog.Entry FindEntry(
            PortableRuntimeV2ExteriorFarLodCatalog catalog,
            string blockName)
        {
            if (catalog != null && catalog.Entries != null)
            {
                for (int i = 0; i < catalog.Entries.Length; i++)
                {
                    PortableRuntimeV2ExteriorFarLodCatalog.Entry entry = catalog.Entries[i];
                    if (entry != null && entry.BlockName == blockName)
                        return entry;
                }
            }
            Assert.Fail("Missing FAR catalog entry for " + blockName);
            return null;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "Missing field " + fieldName);
            field.SetValue(target, value);
        }
    }
}
#endif
