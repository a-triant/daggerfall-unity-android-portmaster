using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Exact per-cell source pins for texture-preserving Universal RMB MID
    /// candidates. Resource paths are generic for accepted Hybrid cells;
    /// missing or mismatched pins keep the runtime on its fail-closed path.
    /// </summary>
    public sealed class PortableRuntimeV2UniversalRmbMidLodCatalog : ScriptableObject
    {
        // Schema 1 is the first CUSTAA04 experiment and remains readable. Schema
        // 2 stores the same exact pins but is addressable for any accepted RMB
        // source cell through the stable per-cell Resources path below.
        public const int CurrentSchemaVersion = 2;
        public const int LegacySchemaVersion = 1;
        public const string ResourceRoot = "PortableRuntimeV2/UniversalRmbMid/";
        public const string AssetRoot = "Assets/Resources/PortableRuntimeV2/UniversalRmbMid/";
        public const string ExpectedResourcePath =
            "PortableRuntimeV2/UniversalRmbMid/CUSTAA04_Temperate_Winter_MidCatalog";
        public const string ExpectedBlock = "CUSTAA04.RMB";
        public const string ExpectedArchive = "BLOCKS.BSA";
        public const string ExpectedSourceMeshGuid = "13aae8f2cd979f848af2a26eae1b2c9f";
        public const string ExpectedSourceMeshSha256 =
            "f81d66ab6b76c4a6bc48dfd4f0b99c4b8b2e22e7a9bdf7bba18838b4433fc20f";
        public const string ExpectedSourceDependencyHash = "26b3c8cb1c1a2af35408b3097a104487";
        public const string ExpectedHybridMeshPath =
            "Assets/Editor/PortableRuntimeV2/Experiments/UniversalRmbGlobalTextureDedup/Prepared_20261016_AcceptedPass_v19/CUSTAA04_Temperate_Winter_GlobalRemap.asset";
        public const string ExpectedHybridMeshGuid = "5beb997ca5d70b846a93b7ddd309b166";
        public const string ExpectedHybridMeshDependencyHash = "d4c31b7f9ee1a12a2c7462d98b627f75";

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private string sourceArchive;
        [SerializeField] private string sourceBlock;
        [SerializeField] private int sourceRecord;
        [SerializeField] private long sourcePosition;
        [SerializeField] private string sourceMeshGuid;
        [SerializeField] private string sourceMeshSha256;
        [SerializeField] private string sourceDependencyHash;
        [SerializeField] private string climate;
        [SerializeField] private string season;
        [SerializeField] private string hybridMeshPath;
        [SerializeField] private string hybridMeshGuid;
        [SerializeField] private string hybridMeshDependencyHash;
        [SerializeField] private Mesh midMesh;
        [SerializeField] private string midMeshGuid;
        [SerializeField] private string midMeshDependencyHash;
        [SerializeField] private int sourceTriangles;
        [SerializeField] private int midTriangles;
        [SerializeField] private int sourceVertices;
        [SerializeField] private int midVertices;
        [SerializeField] private float targetTriangleRatio;
        [SerializeField] private string generatorVersion;

        public Mesh MidMesh { get { return midMesh; } }
        public int SourceTriangles { get { return sourceTriangles; } }
        public int MidTriangles { get { return midTriangles; } }
        public int SourceVertices { get { return sourceVertices; } }
        public int MidVertices { get { return midVertices; } }
        public float TriangleRatio { get { return sourceTriangles <= 0 ? 0f : (float)midTriangles / sourceTriangles; } }

        /// <summary>
        /// Returns deterministic asset/resource paths for one exact accepted
        /// Hybrid cell. Invalid source identity never produces a load path.
        /// </summary>
        public static bool TryGetCandidatePaths(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            out string midMeshAssetPath,
            out string midCatalogAssetPath,
            out string midCatalogResourcePath)
        {
            midMeshAssetPath = null;
            midCatalogAssetPath = null;
            midCatalogResourcePath = null;
            if (entry == null || !entry.IsAcceptedHybrid || entry.FallbackRequired ||
                !string.Equals(entry.SourceArchive, ExpectedArchive, StringComparison.Ordinal) ||
                !IsSafeToken(entry.Block) || !entry.Block.EndsWith(".RMB", StringComparison.Ordinal) ||
                !IsSafeToken(entry.Climate) || !IsSafeToken(entry.Season))
                return false;

            string blockStem = entry.Block.Substring(0, entry.Block.Length - 4);
            string cellStem = blockStem + "_" + entry.Climate + "_" + entry.Season;
            midMeshAssetPath = AssetRoot + cellStem + "_HybridMid.asset";
            midCatalogAssetPath = AssetRoot + cellStem + "_MidCatalog.asset";
            midCatalogResourcePath = ResourceRoot + cellStem + "_MidCatalog";
            return true;
        }

#if UNITY_EDITOR
        public void InitializeForEditor(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            Mesh source,
            Mesh mid,
            string assetGuid,
            string dependencyHash,
            float targetRatio,
            string generator)
        {
            schemaVersion = CurrentSchemaVersion;
            sourceArchive = entry.SourceArchive;
            sourceBlock = entry.Block;
            sourceRecord = entry.Record;
            sourcePosition = entry.Position;
            sourceMeshGuid = entry.SourceMeshGuid;
            sourceMeshSha256 = entry.SourceMeshSha256;
            sourceDependencyHash = entry.SourceDependencyHash;
            climate = entry.Climate;
            season = entry.Season;
            hybridMeshPath = entry.StaticMesh.Path;
            hybridMeshGuid = entry.StaticMesh.Guid;
            hybridMeshDependencyHash = entry.StaticMesh.DependencyHash;
            midMesh = mid;
            midMeshGuid = assetGuid;
            midMeshDependencyHash = dependencyHash;
            sourceTriangles = CountTriangles(source);
            midTriangles = CountTriangles(mid);
            sourceVertices = source.vertexCount;
            midVertices = mid.vertexCount;
            targetTriangleRatio = targetRatio;
            generatorVersion = generator;
        }
#endif

        public bool TryGetMidMesh(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            Mesh acceptedHybridMesh,
            out Mesh candidate,
            out string reason)
        {
            candidate = null;
            reason = null;
            if (!Validate(out reason))
                return false;
            if (entry == null || acceptedHybridMesh == null ||
                !entry.IsAcceptedHybrid || entry.FallbackRequired ||
                !string.Equals(entry.SourceArchive, sourceArchive, StringComparison.Ordinal) ||
                !string.Equals(entry.Block, sourceBlock, StringComparison.Ordinal) ||
                entry.Record != sourceRecord || entry.Position != sourcePosition ||
                !string.Equals(entry.SourceMeshGuid, sourceMeshGuid, StringComparison.Ordinal) ||
                !string.Equals(entry.SourceMeshSha256, sourceMeshSha256, StringComparison.Ordinal) ||
                !string.Equals(entry.SourceDependencyHash, sourceDependencyHash, StringComparison.Ordinal) ||
                !string.Equals(entry.Climate, climate, StringComparison.Ordinal) ||
                !string.Equals(entry.Season, season, StringComparison.Ordinal) ||
                entry.StaticMesh == null ||
                !string.Equals(entry.StaticMesh.Path, hybridMeshPath, StringComparison.Ordinal) ||
                !string.Equals(entry.StaticMesh.Guid, hybridMeshGuid, StringComparison.Ordinal) ||
                !string.Equals(entry.StaticMesh.DependencyHash, hybridMeshDependencyHash, StringComparison.Ordinal))
            {
                reason = "accepted-hybrid-identity-does-not-match-mid-catalog";
                return false;
            }

            if (acceptedHybridMesh.subMeshCount != 1 || CountTriangles(acceptedHybridMesh) != sourceTriangles ||
                acceptedHybridMesh.vertexCount != sourceVertices || midMesh == null ||
                midMesh.vertexCount != midVertices || CountTriangles(midMesh) != midTriangles ||
                midMesh.subMeshCount != 1 || midMesh.GetTopology(0) != MeshTopology.Triangles ||
                midTriangles <= 0 || midTriangles >= sourceTriangles || midVertices <= 0 ||
                TriangleRatio < 0.45f || TriangleRatio > 0.90f ||
                !HasRequiredVertexStreams(acceptedHybridMesh) || !HasRequiredVertexStreams(midMesh) ||
                !BoundsMatch(acceptedHybridMesh.bounds, midMesh.bounds))
            {
                reason = "mid-mesh-topology-streams-or-bounds-do-not-match-the-pinned-source";
                return false;
            }

            candidate = midMesh;
            return true;
        }

        private bool Validate(out string error)
        {
            error = null;
            bool commonPinsValid =
                string.Equals(sourceArchive, ExpectedArchive, StringComparison.Ordinal) &&
                IsSafeToken(sourceBlock) && sourceBlock.EndsWith(".RMB", StringComparison.Ordinal) &&
                sourceRecord >= 0 && sourcePosition >= 0 &&
                IsHex(sourceMeshGuid, 32) && IsHex(sourceMeshSha256, 64) &&
                IsHex(sourceDependencyHash, 32) && IsSafeToken(climate) && IsSafeToken(season) &&
                !string.IsNullOrEmpty(hybridMeshPath) && hybridMeshPath.StartsWith("Assets/", StringComparison.Ordinal) &&
                IsHex(hybridMeshGuid, 32) && IsHex(hybridMeshDependencyHash, 32) &&
                midMesh != null && IsHex(midMeshGuid, 32) && IsHex(midMeshDependencyHash, 32) &&
                sourceTriangles > 0 && midTriangles > 0 && sourceVertices > 0 && midVertices > 0 &&
                !string.IsNullOrEmpty(generatorVersion);
            bool legacyPinsValid =
                string.Equals(sourceBlock, ExpectedBlock, StringComparison.Ordinal) &&
                sourceRecord == 740 && sourcePosition == 19748300L &&
                string.Equals(sourceMeshGuid, ExpectedSourceMeshGuid, StringComparison.Ordinal) &&
                string.Equals(sourceMeshSha256, ExpectedSourceMeshSha256, StringComparison.Ordinal) &&
                string.Equals(sourceDependencyHash, ExpectedSourceDependencyHash, StringComparison.Ordinal) &&
                string.Equals(climate, "Temperate", StringComparison.Ordinal) &&
                string.Equals(season, "Winter", StringComparison.Ordinal) &&
                string.Equals(hybridMeshPath, ExpectedHybridMeshPath, StringComparison.Ordinal) &&
                string.Equals(hybridMeshGuid, ExpectedHybridMeshGuid, StringComparison.Ordinal) &&
                string.Equals(hybridMeshDependencyHash, ExpectedHybridMeshDependencyHash, StringComparison.Ordinal);
            if ((schemaVersion != LegacySchemaVersion && schemaVersion != CurrentSchemaVersion) ||
                !commonPinsValid || (schemaVersion == LegacySchemaVersion && !legacyPinsValid))
            {
                error = "mid-catalog-source-pin-or-asset-metadata-is-invalid";
                return false;
            }

            int actualSourceTriangles = CountTriangles(midMesh);
            if (midMesh.subMeshCount != 1 || midMesh.GetTopology(0) != MeshTopology.Triangles ||
                actualSourceTriangles != midTriangles || midMesh.vertexCount != midVertices ||
                midTriangles >= sourceTriangles || midVertices <= 0 ||
                targetTriangleRatio <= 0f || targetTriangleRatio >= 1f ||
                !HasRequiredVertexStreams(midMesh))
            {
                error = "mid-catalog-mesh-payload-is-invalid";
                return false;
            }

            return true;
        }

        private static bool IsSafeToken(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                    (c >= '0' && c <= '9') || c == '_' || c == '.'))
                    return false;
            }
            return true;
        }

        private static bool IsHex(string value, int expectedLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length != expectedLength)
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') ||
                    (c >= 'A' && c <= 'F')))
                    return false;
            }
            return true;
        }

        private static bool HasRequiredVertexStreams(Mesh mesh)
        {
            return mesh != null &&
                mesh.HasVertexAttribute(VertexAttribute.Position) &&
                mesh.HasVertexAttribute(VertexAttribute.Normal) &&
                mesh.HasVertexAttribute(VertexAttribute.Color) &&
                mesh.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                mesh.HasVertexAttribute(VertexAttribute.TexCoord3);
        }

        private static int CountTriangles(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            long total = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                total += (long)mesh.GetIndexCount(i) / 3L;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        private static bool BoundsMatch(Bounds first, Bounds second)
        {
            const float epsilon = 0.0001f;
            return (first.center - second.center).sqrMagnitude <= epsilon * epsilon &&
                (first.size - second.size).sqrMagnitude <= epsilon * epsilon;
        }
    }
}
