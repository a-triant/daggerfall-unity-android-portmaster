using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Runtime package root for the one qualified ARMRAL00 hybrid. This asset
    /// lives under Resources so a future owner can load it on demand without
    /// AssetDatabase. Nothing loads it during startup or scene construction.
    /// </summary>
    [CreateAssetMenu(menuName = "Daggerfall Tools/Portable Runtime V2/ARMRAL00 Runtime Hybrid Catalog")]
    public sealed class ARMRAL00RuntimeHybridCatalog : ScriptableObject
    {
        public const string ResourcePath = "PortableRuntimeV2/ARMRAL00RuntimeHybridCatalog";
        public const string ExpectedCatalogId = "armral00-offline-hybrid-v1-20261013";

        [SerializeField] private string catalogId = ExpectedCatalogId;
        [SerializeField] private GameObject hybridPrefab;
        [SerializeField] private TextAsset manifest;

        public string CatalogId { get { return catalogId; } }
        public GameObject HybridPrefab { get { return hybridPrefab; } }
        public TextAsset Manifest { get { return manifest; } }
    }
}
