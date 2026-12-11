using System;
using System.Collections.Generic;
using DaggerfallConnect.Arena2;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Conservative Stage B limits. These are representation-proof limits,
    /// not runtime tuning knobs or user settings.
    /// </summary>
    public static class PortableRuntimeV2StageBLimits
    {
        public const int InitialVertexTarget = 16384;
        public const int HardVertexCeiling = 32768;
        public const int InitialIndexTarget = 49152;
        public const int HardIndexCeiling = 98304;
    }

    public enum PortableRuntimeV2RecordClassification : byte
    {
        Unclassified = 0,
        PageCandidate = 1,
        LegacyFallback = 2,
        Rejected = 3,
    }

    public enum PortableRuntimeV2WindingResult : byte
    {
        NotEvaluated = 0,
        Valid = 1,
        Degenerate = 2,
        Mismatch = 3,
    }

    [Serializable]
    public struct PortableRuntimeV2Bounds
    {
        public Vector3 Min;
        public Vector3 Max;

        public bool IsValid
        {
            get
            {
                return IsFinite(Min) && IsFinite(Max) &&
                    Min.x <= Max.x && Min.y <= Max.y && Min.z <= Max.z;
            }
        }

        public Bounds ToUnityBounds()
        {
            if (!IsValid)
                throw new InvalidOperationException("Cannot create Unity bounds from invalid V2 bounds.");
            Bounds bounds = new Bounds((Min + Max) * 0.5f, Max - Min);
            return bounds;
        }

        public bool Contains(Vector3 point, float tolerance)
        {
            if (!IsValid || !IsFinite(point))
                return false;
            return point.x >= Min.x - tolerance && point.x <= Max.x + tolerance &&
                point.y >= Min.y - tolerance && point.y <= Max.y + tolerance &&
                point.z >= Min.z - tolerance && point.z <= Max.z + tolerance;
        }

        public static PortableRuntimeV2Bounds Invalid
        {
            get
            {
                return new PortableRuntimeV2Bounds
                {
                    Min = new Vector3(float.NaN, float.NaN, float.NaN),
                    Max = new Vector3(float.NaN, float.NaN, float.NaN),
                };
            }
        }

        public static PortableRuntimeV2Bounds FromPoints(IList<Vector3> points)
        {
            if (points == null || points.Count == 0)
                return Invalid;

            Vector3 min = points[0];
            Vector3 max = points[0];
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 point = points[i];
                if (!IsFinite(point))
                    return Invalid;
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }

            return new PortableRuntimeV2Bounds { Min = min, Max = max };
        }

        public static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        public static bool IsFinite(Vector2 value)
        {
            return IsFinite(value.x) && IsFinite(value.y);
        }

        public static bool IsFinite(Matrix4x4 value)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    if (!IsFinite(value[row, column]))
                        return false;
            return true;
        }

        public static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    [Serializable]
    public struct PortableRuntimeV2MaterialIdentity : IEquatable<PortableRuntimeV2MaterialIdentity>
    {
        public int SubmeshIndex;
        public int TextureArchive;
        public int TextureRecord;
        public int Frame;

        public bool IsValid
        {
            get { return SubmeshIndex >= 0 && TextureArchive >= 0 && TextureRecord >= 0 && Frame >= 0; }
        }

        public bool Equals(PortableRuntimeV2MaterialIdentity other)
        {
            return SubmeshIndex == other.SubmeshIndex &&
                TextureArchive == other.TextureArchive &&
                TextureRecord == other.TextureRecord &&
                Frame == other.Frame;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2MaterialIdentity && Equals((PortableRuntimeV2MaterialIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = SubmeshIndex;
                hash = (hash * 397) ^ TextureArchive;
                hash = (hash * 397) ^ TextureRecord;
                hash = (hash * 397) ^ Frame;
                return hash;
            }
        }

        public static bool operator ==(PortableRuntimeV2MaterialIdentity left, PortableRuntimeV2MaterialIdentity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(PortableRuntimeV2MaterialIdentity left, PortableRuntimeV2MaterialIdentity right)
        {
            return !left.Equals(right);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2SourceRecordManifest
    {
        public PortableRuntimeV2RecordId RecordId;
        public ulong CanonicalSourceHash;
        public PortableRuntimeV2RecordClassification Classification;
        public string ClassificationReason;
        public uint SourceModelId;
        public int SourcePlacementIndex;
        public Matrix4x4 AuthoritativeTransform;
        public bool HasNegativeDeterminant;
        public PortableRuntimeV2WindingResult Winding;
        public int SourceTriangleCount;
        public int OutputTriangleCount;
        public int LegacyExpandedVertexCount;
        public int OutputUniqueVertexCount;
        public PortableRuntimeV2Bounds SourceLocalBounds;
        public PortableRuntimeV2Bounds SourceWorldBounds;
        public PortableRuntimeV2Bounds OutputLocalBounds;
        public PortableRuntimeV2Bounds OutputWorldBounds;
        public PortableRuntimeV2MaterialIdentity[] SourceMaterials;
        public int OutputIndexStart;
        public int OutputIndexCount;
    }

    [Serializable]
    public struct PortableRuntimeV2TriangleCoverage
    {
        public PortableRuntimeV2RecordId RecordId;
        public int SourceTriangleOrdinal;
        public int SourceSubmeshIndex;
        public int OutputIndexStart;
        public int OutputIndexCount;
        public PortableRuntimeV2MaterialIdentity Material;

        public bool IsValid
        {
            get
            {
                return RecordId.IsValid && SourceTriangleOrdinal >= 0 &&
                    SourceSubmeshIndex >= 0 && OutputIndexStart >= 0 && OutputIndexCount == 3 && Material.IsValid;
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2PageManifest
    {
        public string TargetIdentity;
        public string LocationRegion;
        public string LocationName;
        public string RmbBlockName;
        public int BlockIndex;
        public int PageIndex;
        public string SplitRule;
        public PortableRuntimeV2GenerationToken GenerationToken;
        public ulong CanonicalPageHash;
        public PortableRuntimeV2Bounds PageLocalBounds;
        public PortableRuntimeV2Bounds PageWorldBounds;
        public PortableRuntimeV2SourceRecordManifest[] Records;
        public PortableRuntimeV2TriangleCoverage[] TriangleCoverage;
        public int CandidateRecordCount;
        public int FallbackRecordCount;
        public int RejectedRecordCount;
        public int SourceTriangleCount;
        public int OutputTriangleCount;
        public int LegacyExpandedVertexCount;
        public int OutputUniqueVertexCount;
        public int IndexCount;
        public float VertexReductionRatio;
        public int VertexLimit;
        public int IndexLimit;
        public int InitialVertexLimit;
        public int InitialIndexLimit;
        public bool UsesUInt16Indices;
        public string CollisionAuthority;
        public int OwnershipBytes;
        public string RejectionReason;
    }

    public sealed class PortableRuntimeV2IndexedGeometry
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Vector2[] UVs;
        public int[] Indices;

        public int VertexCount
        {
            get { return Vertices == null ? 0 : Vertices.Length; }
        }

        public int IndexCount
        {
            get { return Indices == null ? 0 : Indices.Length; }
        }
    }

    public sealed class PortableRuntimeV2PageValidationInput
    {
        public PortableRuntimeV2PageManifest Manifest;
        public PortableRuntimeV2IndexedGeometry Geometry;
        public PortableRuntimeV2Bounds PageLocalBounds;
        public PortableRuntimeV2Bounds PageWorldBounds;
        public PortableRuntimeV2SourceRecordManifest[] Records;
        public PortableRuntimeV2TriangleCoverage[] TriangleCoverage;
        public int HardVertexCeiling = PortableRuntimeV2StageBLimits.HardVertexCeiling;
        public int HardIndexCeiling = PortableRuntimeV2StageBLimits.HardIndexCeiling;
        public int InitialVertexTarget = PortableRuntimeV2StageBLimits.InitialVertexTarget;
        public int InitialIndexTarget = PortableRuntimeV2StageBLimits.InitialIndexTarget;
        public bool RequireUInt16Indices = true;
        public ulong ExpectedCanonicalPageHash;
        public PortableRuntimeV2GenerationToken ExpectedGenerationToken;
    }

    public static class PortableRuntimeV2PageValidator
    {
        public const float BoundsTolerance = 0.0001f;

        public static bool Validate(PortableRuntimeV2PageValidationInput input, out string error)
        {
            error = null;
            if (input == null || input.Geometry == null)
                return Fail("Missing indexed geometry.", out error);
            if (input.Manifest == null)
                return Fail("Missing page manifest.", out error);
            if (!input.ExpectedGenerationToken.IsValid || input.Manifest.GenerationToken != input.ExpectedGenerationToken)
                return Fail("Page generation token does not match the build snapshot.", out error);
            if (input.InitialVertexTarget <= 0 || input.InitialIndexTarget <= 0 ||
                input.HardVertexCeiling <= 0 || input.HardIndexCeiling <= 0 ||
                input.InitialVertexTarget > input.HardVertexCeiling ||
                input.InitialIndexTarget > input.HardIndexCeiling)
                return Fail("Initial or hard page capacity policy is invalid.", out error);

            PortableRuntimeV2IndexedGeometry geometry = input.Geometry;
            if (geometry.Vertices == null || geometry.Normals == null || geometry.UVs == null || geometry.Indices == null)
                return Fail("Indexed geometry arrays are incomplete.", out error);
            if (geometry.Vertices.Length != geometry.Normals.Length || geometry.Vertices.Length != geometry.UVs.Length)
                return Fail("Vertex, normal, and UV arrays are not aligned.", out error);
            if (geometry.Vertices.Length == 0 || geometry.Indices.Length == 0)
                return Fail("Indexed geometry is empty.", out error);
            if (geometry.Vertices.Length > input.InitialVertexTarget || geometry.Indices.Length > input.InitialIndexTarget)
                return Fail("Initial page capacity target exceeded.", out error);
            if (geometry.Vertices.Length > input.HardVertexCeiling)
                return Fail("Hard vertex ceiling exceeded.", out error);
            if (geometry.Indices.Length > input.HardIndexCeiling || geometry.Indices.Length % 3 != 0)
                return Fail("Hard index ceiling or triangle alignment failed.", out error);
            if (input.RequireUInt16Indices && geometry.Vertices.Length > ushort.MaxValue)
                return Fail("UInt16 vertex/index constraint failed.", out error);
            if (!input.PageLocalBounds.IsValid || !input.PageWorldBounds.IsValid ||
                !input.Manifest.PageLocalBounds.IsValid || !input.Manifest.PageWorldBounds.IsValid)
                return Fail("Page bounds are invalid.", out error);
            if (input.Manifest.CollisionAuthority != "Legacy")
                return Fail("Collision authority is not Legacy.", out error);
            if (input.Manifest.UsesUInt16Indices != input.RequireUInt16Indices)
                return Fail("Manifest index-format contract does not match the page validator.", out error);
            if (input.Manifest.InitialVertexLimit != input.InitialVertexTarget ||
                input.Manifest.InitialIndexLimit != input.InitialIndexTarget ||
                input.Manifest.VertexLimit != input.HardVertexCeiling ||
                input.Manifest.IndexLimit != input.HardIndexCeiling)
                return Fail("Manifest capacity policy does not match the validator.", out error);
            if (input.Manifest.PageLocalBounds.Min != input.PageLocalBounds.Min ||
                input.Manifest.PageLocalBounds.Max != input.PageLocalBounds.Max ||
                input.Manifest.PageWorldBounds.Min != input.PageWorldBounds.Min ||
                input.Manifest.PageWorldBounds.Max != input.PageWorldBounds.Max)
                return Fail("Manifest page bounds do not match the built page bounds.", out error);
            if (!object.ReferenceEquals(input.Manifest.Records, input.Records) ||
                !object.ReferenceEquals(input.Manifest.TriangleCoverage, input.TriangleCoverage))
                return Fail("Manifest arrays do not match the validated page arrays.", out error);

            for (int i = 0; i < geometry.Vertices.Length; i++)
            {
                if (!PortableRuntimeV2Bounds.IsFinite(geometry.Vertices[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(geometry.Normals[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(geometry.UVs[i]))
                    return Fail("Geometry contains a non-finite vertex attribute.", out error);
                if (!input.PageLocalBounds.Contains(geometry.Vertices[i], BoundsTolerance))
                    return Fail("Page-local bounds do not enclose all vertices.", out error);
            }

            for (int i = 0; i < geometry.Indices.Length; i++)
            {
                if (geometry.Indices[i] < 0 || geometry.Indices[i] >= geometry.Vertices.Length)
                    return Fail("Indexed geometry contains an out-of-range index.", out error);
            }

            if (input.Records == null || input.TriangleCoverage == null || input.Records.Length == 0)
                return Fail("Manifest or triangle coverage is missing.", out error);

            HashSet<PortableRuntimeV2RecordId> recordIds = new HashSet<PortableRuntimeV2RecordId>();
            Dictionary<PortableRuntimeV2RecordId, PortableRuntimeV2SourceRecordManifest> recordsById =
                new Dictionary<PortableRuntimeV2RecordId, PortableRuntimeV2SourceRecordManifest>();
            List<PortableRuntimeV2SourceRecordManifest> candidateRecords =
                new List<PortableRuntimeV2SourceRecordManifest>();
            int expectedCoverage = 0;
            int candidateCount = 0;
            int fallbackCount = 0;
            int rejectedCount = 0;
            int expectedSourceTriangles = 0;
            int expectedOutputTriangles = 0;
            int expectedExpandedVertices = 0;
            int expectedOutputUniqueVertices = 0;
            for (int i = 0; i < input.Records.Length; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = input.Records[i];
                if (record == null || record.Classification == PortableRuntimeV2RecordClassification.Unclassified)
                    return Fail("At least one source record is unclassified.", out error);
                if (!record.RecordId.IsValid || !recordIds.Add(record.RecordId))
                    return Fail("Source record identity is invalid or duplicated.", out error);
                if (string.IsNullOrEmpty(record.ClassificationReason))
                    return Fail("A source record has no explicit classification reason.", out error);
                if (record.CanonicalSourceHash == 0)
                    return Fail("A source record has no canonical source identity/hash.", out error);
                if (!PortableRuntimeV2Bounds.IsFinite(record.AuthoritativeTransform))
                    return Fail("A source record has a non-finite authoritative transform.", out error);
                recordsById.Add(record.RecordId, record);

                if (record.Classification == PortableRuntimeV2RecordClassification.PageCandidate)
                {
                    candidateCount++;
                    candidateRecords.Add(record);
                    if (record.SourceTriangleCount <= 0 || record.OutputTriangleCount != record.SourceTriangleCount)
                        return Fail("PageCandidate triangle coverage count is incomplete.", out error);
                    if (record.LegacyExpandedVertexCount != checked(record.SourceTriangleCount * 3))
                        return Fail("PageCandidate source triangle/expanded-vertex counts are inconsistent.", out error);
                    expectedCoverage = checked(expectedCoverage + record.SourceTriangleCount);
                    expectedSourceTriangles = checked(expectedSourceTriangles + record.SourceTriangleCount);
                    expectedOutputTriangles = checked(expectedOutputTriangles + record.OutputTriangleCount);
                    expectedExpandedVertices = checked(expectedExpandedVertices + record.LegacyExpandedVertexCount);
                    expectedOutputUniqueVertices = checked(expectedOutputUniqueVertices + record.OutputUniqueVertexCount);
                    if (record.OutputIndexCount != record.OutputTriangleCount * 3)
                        return Fail("PageCandidate output index range is incomplete.", out error);
                    if (record.OutputIndexStart < 0 || record.OutputIndexStart > geometry.Indices.Length ||
                        record.OutputIndexCount < 0 || record.OutputIndexCount > geometry.Indices.Length - record.OutputIndexStart)
                        return Fail("PageCandidate output index range is outside indexed geometry.", out error);
                    if (record.SourceMaterials == null || record.SourceMaterials.Length == 0)
                        return Fail("PageCandidate has no required source material identity.", out error);
                    for (int materialIndex = 0; materialIndex < record.SourceMaterials.Length; materialIndex++)
                    {
                        PortableRuntimeV2MaterialIdentity material = record.SourceMaterials[materialIndex];
                        if (!material.IsValid || material.SubmeshIndex != materialIndex)
                            return Fail("PageCandidate has an invalid source material identity.", out error);
                    }
                    if (record.Winding != PortableRuntimeV2WindingResult.Valid || record.HasNegativeDeterminant)
                        return Fail("PageCandidate winding/parity classification is not valid.", out error);
                    if (!record.SourceLocalBounds.IsValid || !record.SourceWorldBounds.IsValid ||
                        !record.OutputLocalBounds.IsValid || !record.OutputWorldBounds.IsValid)
                        return Fail("PageCandidate source or output bounds are invalid.", out error);
                }
                else if (record.Classification == PortableRuntimeV2RecordClassification.LegacyFallback ||
                    record.Classification == PortableRuntimeV2RecordClassification.Rejected)
                {
                    if (record.Classification == PortableRuntimeV2RecordClassification.LegacyFallback)
                        fallbackCount++;
                    else
                        rejectedCount++;
                    if (record.OutputTriangleCount != 0 || record.OutputIndexCount != 0 || record.OutputIndexStart != 0)
                        return Fail("Fallback/rejected record unexpectedly owns page geometry.", out error);
                }
                else
                {
                    return Fail("Unsupported source record classification.", out error);
                }
            }

            if (rejectedCount != 0)
                return Fail("Rejected source records prevent page commit.", out error);
            if (candidateCount == 0)
                return Fail("The proof page has no PageCandidate records.", out error);
            if (input.TriangleCoverage.Length != expectedCoverage)
                return Fail("Triangle coverage count does not match PageCandidate source coverage.", out error);
            if (input.Manifest.CandidateRecordCount != candidateCount ||
                input.Manifest.FallbackRecordCount != fallbackCount ||
                input.Manifest.RejectedRecordCount != rejectedCount ||
                input.Manifest.SourceTriangleCount != expectedSourceTriangles ||
                input.Manifest.OutputTriangleCount != expectedOutputTriangles ||
                input.Manifest.LegacyExpandedVertexCount != expectedExpandedVertices ||
                input.Manifest.OutputUniqueVertexCount != geometry.VertexCount ||
                input.Manifest.IndexCount != geometry.IndexCount)
                return Fail("Manifest counts do not match classified source/output coverage.", out error);
            if (expectedOutputTriangles != geometry.Indices.Length / 3 || expectedOutputUniqueVertices != geometry.VertexCount)
                return Fail("Output triangle or unique-vertex count does not match indexed geometry.", out error);

            List<PortableRuntimeV2SourceRecordManifest> ranges =
                new List<PortableRuntimeV2SourceRecordManifest>(candidateRecords);
            ranges.Sort(delegate (PortableRuntimeV2SourceRecordManifest left, PortableRuntimeV2SourceRecordManifest right)
            {
                return left.OutputIndexStart.CompareTo(right.OutputIndexStart);
            });
            int previousOutputEnd = 0;
            for (int i = 0; i < ranges.Count; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = ranges[i];
                if (i > 0 && record.OutputIndexStart < previousOutputEnd)
                    return Fail("PageCandidate output coverage ranges overlap.", out error);
                previousOutputEnd = checked(record.OutputIndexStart + record.OutputIndexCount);
            }
            if (previousOutputEnd != geometry.Indices.Length)
                return Fail("PageCandidate output coverage does not cover the indexed page exactly.", out error);
            if (input.ExpectedCanonicalPageHash == 0 || input.Manifest.CanonicalPageHash == 0 ||
                input.Manifest.CanonicalPageHash != input.ExpectedCanonicalPageHash)
                return Fail("Canonical page identity/hash does not match the build snapshot.", out error);
            if (input.Manifest.CanonicalPageHash != PortableRuntimeV2CanonicalHash.ComputePageHash(input.Manifest))
                return Fail("Canonical page identity/hash does not match the manifest source set.", out error);

            HashSet<string> coveredTriangles = new HashSet<string>();
            HashSet<int> coveredOutputRanges = new HashSet<int>();
            Dictionary<PortableRuntimeV2RecordId, int> coverageCounts =
                new Dictionary<PortableRuntimeV2RecordId, int>();
            for (int i = 0; i < input.TriangleCoverage.Length; i++)
            {
                PortableRuntimeV2TriangleCoverage coverage = input.TriangleCoverage[i];
                PortableRuntimeV2SourceRecordManifest sourceRecord;
                if (!coverage.IsValid || !recordsById.TryGetValue(coverage.RecordId, out sourceRecord) ||
                    sourceRecord.Classification != PortableRuntimeV2RecordClassification.PageCandidate)
                    return Fail("Triangle coverage contains invalid source identity or material metadata.", out error);
                if (coverage.SourceTriangleOrdinal >= sourceRecord.SourceTriangleCount)
                    return Fail("Triangle coverage points outside the source record triangle range.", out error);
                if (sourceRecord.SourceMaterials == null || coverage.SourceSubmeshIndex >= sourceRecord.SourceMaterials.Length ||
                    coverage.Material != sourceRecord.SourceMaterials[coverage.SourceSubmeshIndex])
                    return Fail("Triangle coverage material identity does not match the source record.", out error);
                string coverageKey = coverage.RecordId.ToString() + ":" + coverage.SourceTriangleOrdinal.ToString();
                if (!coveredTriangles.Add(coverageKey))
                    return Fail("Triangle coverage duplicates a source triangle.", out error);
                if (coverage.OutputIndexStart < 0 || coverage.OutputIndexStart > geometry.Indices.Length ||
                    coverage.OutputIndexCount != 3 || coverage.OutputIndexCount > geometry.Indices.Length - coverage.OutputIndexStart)
                    return Fail("Triangle coverage points outside the output index range.", out error);
                int sourceRecordEnd = checked(sourceRecord.OutputIndexStart + sourceRecord.OutputIndexCount);
                int expectedOutputStart = checked(sourceRecord.OutputIndexStart + coverage.SourceTriangleOrdinal * 3);
                if (coverage.OutputIndexStart != expectedOutputStart ||
                    coverage.OutputIndexStart < sourceRecord.OutputIndexStart ||
                    coverage.OutputIndexStart > sourceRecordEnd - coverage.OutputIndexCount ||
                    coverage.OutputIndexStart % 3 != 0 || !coveredOutputRanges.Add(coverage.OutputIndexStart))
                    return Fail("Triangle coverage does not map to a unique PageCandidate output triangle.", out error);
                int recordCoverageCount;
                coverageCounts.TryGetValue(coverage.RecordId, out recordCoverageCount);
                coverageCounts[coverage.RecordId] = recordCoverageCount + 1;
            }

            for (int i = 0; i < input.Records.Length; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = input.Records[i];
                if (record.Classification != PortableRuntimeV2RecordClassification.PageCandidate)
                    continue;
                int actualCoverageCount;
                coverageCounts.TryGetValue(record.RecordId, out actualCoverageCount);
                if (actualCoverageCount != record.SourceTriangleCount)
                    return Fail("A PageCandidate source record does not have exact triangle coverage.", out error);
            }
            if (coveredOutputRanges.Count != geometry.Indices.Length / 3)
                return Fail("Output triangle coverage is incomplete.", out error);

            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    /// <summary>
    /// Stable hash helpers for the direct-source Stage B/C boundary. These
    /// hashes contain only canonical source/page data and never contain
    /// generation, visibility, Unity instance IDs, or process-dependent hash
    /// codes.
    /// </summary>
    public static class PortableRuntimeV2CanonicalHash
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong ComputeSourceHash(
            PortableRuntimeV2SourceRecordManifest manifest,
            ModelData modelData)
        {
            if (manifest == null)
                return 0;

            ulong hash = OffsetBasis;
            Add(ref hash, manifest.RecordId);
            Add(ref hash, manifest.SourceModelId);
            Add(ref hash, manifest.SourcePlacementIndex);
            Add(ref hash, manifest.AuthoritativeTransform);
            Add(ref hash, modelData.DFMesh.ObjectId);
            Add(ref hash, modelData.Vertices);
            Add(ref hash, modelData.Normals);
            Add(ref hash, modelData.UVs);
            Add(ref hash, modelData.Indices);
            if (modelData.SubMeshes == null)
            {
                Add(ref hash, -1);
            }
            else
            {
                Add(ref hash, modelData.SubMeshes.Length);
                for (int i = 0; i < modelData.SubMeshes.Length; i++)
                {
                    ModelData.SubMeshData submesh = modelData.SubMeshes[i];
                    Add(ref hash, submesh.StartIndex);
                    Add(ref hash, submesh.PrimitiveCount);
                    Add(ref hash, submesh.TextureArchive);
                    Add(ref hash, submesh.TextureRecord);
                }
            }
            return Finish(hash);
        }

        public static ulong ComputePageHash(PortableRuntimeV2PageManifest manifest)
        {
            if (manifest == null || string.IsNullOrEmpty(manifest.TargetIdentity) ||
                manifest.Records == null || manifest.Records.Length == 0)
                return 0;

            ulong hash = OffsetBasis;
            Add(ref hash, manifest.TargetIdentity);
            Add(ref hash, manifest.RmbBlockName);
            Add(ref hash, manifest.BlockIndex);
            Add(ref hash, manifest.PageIndex);
            Add(ref hash, manifest.Records.Length);
            for (int i = 0; i < manifest.Records.Length; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = manifest.Records[i];
                if (record == null)
                    return 0;
                Add(ref hash, record.RecordId);
                Add(ref hash, record.CanonicalSourceHash);
                Add(ref hash, (int)record.Classification);
                Add(ref hash, record.SourceTriangleCount);
            }
            return Finish(hash);
        }

        private static ulong Finish(ulong hash)
        {
            return hash == 0 ? 1UL : hash;
        }

        private static void Add(ref ulong hash, string value)
        {
            if (value == null)
            {
                Add(ref hash, -1);
                return;
            }
            Add(ref hash, value.Length);
            for (int i = 0; i < value.Length; i++)
                Add(ref hash, value[i]);
        }

        private static void Add(ref ulong hash, PortableRuntimeV2RecordId value)
        {
            Add(ref hash, (int)value.Domain);
            Add(ref hash, value.WorldContextKey);
            Add(ref hash, value.RegionIndex);
            Add(ref hash, value.LocationIndex);
            Add(ref hash, value.BlockIndex);
            Add(ref hash, value.SourceRecordIndex);
            Add(ref hash, value.ModelId);
            Add(ref hash, value.TemplateId);
            Add(ref hash, value.SourcePlacementIndex);
        }

        private static void Add(ref ulong hash, Matrix4x4 value)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    Add(ref hash, value[row, column]);
        }

        private static void Add(ref ulong hash, Vector3[] values)
        {
            Add(ref hash, values == null ? -1 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
            {
                Add(ref hash, values[i].x);
                Add(ref hash, values[i].y);
                Add(ref hash, values[i].z);
            }
        }

        private static void Add(ref ulong hash, Vector2[] values)
        {
            Add(ref hash, values == null ? -1 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
            {
                Add(ref hash, values[i].x);
                Add(ref hash, values[i].y);
            }
        }

        private static void Add(ref ulong hash, int[] values)
        {
            Add(ref hash, values == null ? -1 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                Add(ref hash, values[i]);
        }

        private static void Add(ref ulong hash, float value)
        {
            Add(ref hash, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        private static void Add(ref ulong hash, long value)
        {
            unchecked
            {
                ulong bits = (ulong)value;
                for (int i = 0; i < 8; i++)
                {
                    hash ^= (byte)(bits & 0xffUL);
                    hash *= Prime;
                    bits >>= 8;
                }
            }
        }

        private static void Add(ref ulong hash, ulong value)
        {
            Add(ref hash, unchecked((long)value));
        }

        private static void Add(ref ulong hash, int value)
        {
            Add(ref hash, (long)value);
        }

        private static void Add(ref ulong hash, char value)
        {
            Add(ref hash, (int)value);
        }
    }

    public sealed class PortableRuntimeV2PageBuildResult
    {
        public bool Succeeded;
        public string FailureReason;
        public PortableRuntimeV2RejectionReason RejectionReason;
        public PortableRuntimeV2PageManifest Manifest;
        public PortableRuntimeV2Page Page;
    }
}
