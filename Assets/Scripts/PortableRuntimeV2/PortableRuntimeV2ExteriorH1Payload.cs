using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Source-side facts carried forward from the completed D-R2 proof. These
    /// values are reconciliation gates for D-R3A; they are not a planner and
    /// do not cause runtime enumeration of the global content population.
    /// </summary>
    public static class PortableRuntimeV2ExteriorH1Contract
    {
        public const int PageCap = 512;
        public const int FullRmbCount = 30;
        public const int PartialRmbCount = 34;
        public const int FullStockCandidateBucketCount = 169;
        public const int FullBindingCount = 123;
        public const long AtlasEntryMetadataBytes = 92L;
        public const long PageMetadataBytes = 256L;
        public const long BindingMetadataBytes = 256L;
    }

    public enum PortableRuntimeV2H1BindingRepresentation : byte
    {
        AtlasPage = 0,
        NativeNpot = 1,
    }

    [Serializable]
    public struct PortableRuntimeV2H1TextureIdentity : IEquatable<PortableRuntimeV2H1TextureIdentity>
    {
        public string StableIdentity;
        public PortableRuntimeV2H1BindingRepresentation Representation;
        public int Width;
        public int Height;
        public int MipmapCount;
        public TextureWrapMode WrapMode;
        public FilterMode FilterMode;
        public bool IsSrgb;
        public ulong ContentHash;

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(StableIdentity) &&
                    Width > 0 && Height > 0 && MipmapCount > 0 && ContentHash != 0;
            }
        }

        public PortableRuntimeV2ResourceKey ResourceKey
        {
            get { return PortableRuntimeV2ResourceKey.FromStableString(StableIdentity); }
        }

        public bool Equals(PortableRuntimeV2H1TextureIdentity other)
        {
            return string.Equals(StableIdentity, other.StableIdentity, StringComparison.Ordinal) &&
                Representation == other.Representation && Width == other.Width && Height == other.Height &&
                MipmapCount == other.MipmapCount && WrapMode == other.WrapMode &&
                FilterMode == other.FilterMode && IsSrgb == other.IsSrgb && ContentHash == other.ContentHash;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2H1TextureIdentity &&
                Equals((PortableRuntimeV2H1TextureIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StableIdentity == null ? 0 : StableIdentity.GetHashCode();
                hash = (hash * 397) ^ (int)Representation;
                hash = (hash * 397) ^ Width;
                hash = (hash * 397) ^ Height;
                hash = (hash * 397) ^ MipmapCount;
                hash = (hash * 397) ^ (int)WrapMode;
                hash = (hash * 397) ^ (int)FilterMode;
                hash = (hash * 397) ^ (IsSrgb ? 1 : 0);
                return (hash * 397) ^ unchecked((int)(ContentHash ^ (ContentHash >> 32)));
            }
        }
    }

    /// <summary>
    /// A prepared immutable texture transferred across the offline/runtime
    /// boundary. The runtime never decodes or repacks its source population.
    /// </summary>
    public sealed class PortableRuntimeV2H1PreparedTexture
    {
        public PortableRuntimeV2H1TextureIdentity Identity;
        public Texture2D Texture;
        public long AccountedBytes;
        public long MetadataBytes;
        public long StagingBytes;

        public bool IsValid
        {
            get
            {
                return Identity.IsValid && Texture != null && AccountedBytes >= 0 &&
                    MetadataBytes >= 0 && StagingBytes >= 0 &&
                    Texture.width == Identity.Width && Texture.height == Identity.Height &&
                    Texture.mipmapCount == Identity.MipmapCount &&
                    Texture.wrapMode == Identity.WrapMode && Texture.filterMode == Identity.FilterMode;
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2H1BindingDescriptor
    {
        public string StableIdentity;
        public PortableRuntimeV2H1BindingRepresentation Representation;
        public string TextureStableIdentity;
        public int IndexStart;
        public int IndexCount;
        public int SourceTriangleCount;
        public string SourceMaterialIdentity;
        public Rect[] AtlasRects = new Rect[0];

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(StableIdentity) &&
                    !string.IsNullOrEmpty(TextureStableIdentity) &&
                    IndexStart >= 0 && IndexCount > 0 && IndexCount % 3 == 0 &&
                    SourceTriangleCount == IndexCount / 3;
            }
        }
    }

    [Serializable]
    public struct PortableRuntimeV2H1TriangleCoverage : IEquatable<PortableRuntimeV2H1TriangleCoverage>
    {
        public string SourceTriangleIdentity;
        public string SourceVisualUnitId;
        public int SourceSubmeshIndex;
        public int SourceTriangleOrdinal;
        public string BindingStableIdentity;
        public bool ParentRecordHasDoorSemantics;

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(SourceTriangleIdentity) &&
                    !string.IsNullOrEmpty(SourceVisualUnitId) && SourceSubmeshIndex >= 0 &&
                    SourceTriangleOrdinal >= 0 && !string.IsNullOrEmpty(BindingStableIdentity);
            }
        }

        public bool Equals(PortableRuntimeV2H1TriangleCoverage other)
        {
            return string.Equals(SourceTriangleIdentity, other.SourceTriangleIdentity, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2H1TriangleCoverage &&
                Equals((PortableRuntimeV2H1TriangleCoverage)obj);
        }

        public override int GetHashCode()
        {
            return SourceTriangleIdentity == null ? 0 : SourceTriangleIdentity.GetHashCode();
        }
    }

    public sealed class PortableRuntimeV2H1PreparedGeometry
    {
        public const int BaseVertexBytes = 32;
        public const int AtlasAddressingVertexBytes = 16;

        public Vector3[] Vertices = new Vector3[0];
        public Vector3[] Normals = new Vector3[0];
        // UV0 remains the authoritative source UV.  For production H1
        // payloads the arrays carry validated per-vertex atlas rectangle and
        // source wrap metadata.  The production shader packs the Repeat bit
        // into the sign of the UV1 rect width so its surface ForwardBase pass
        // stays within Unity's interpolator limit.  The arrays remain optional
        // for older geometry-only fixtures that use the historical raw UV0
        // contract.
        public Vector2[] UVs = new Vector2[0];
        public Vector4[] AtlasRects = new Vector4[0];
        public Vector4[] WrapModes = new Vector4[0];
        public int[] Indices = new int[0];
        public PortableRuntimeV2H1TriangleCoverage[] TriangleCoverage =
            new PortableRuntimeV2H1TriangleCoverage[0];
        public PortableRuntimeV2Bounds LocalBounds;
        public string GeometryIdentity;

        public int VertexCount
        {
            get { return Vertices == null ? 0 : Vertices.Length; }
        }

        public int IndexCount
        {
            get { return Indices == null ? 0 : Indices.Length; }
        }

        public bool HasAtlasAddressingMetadata
        {
            get
            {
                return AtlasRects != null && WrapModes != null &&
                    AtlasRects.Length == VertexCount && WrapModes.Length == VertexCount;
            }
        }

        public static Vector4 PackAtlasRectAndWrapMode(Vector4 rect, Vector4 wrapMode)
        {
            rect.z = Mathf.Abs(rect.z);
            rect.w = Mathf.Abs(rect.w);
            if (wrapMode.x > 0.5f)
                rect.z = -rect.z;
            return rect;
        }

        public long VertexBytes
        {
            get
            {
                return checked((long)VertexCount *
                    (HasAtlasAddressingMetadata
                        ? BaseVertexBytes + AtlasAddressingVertexBytes
                        : BaseVertexBytes));
            }
        }

        public long GeometryBytes
        {
            get { return checked(VertexBytes + IndexCount * 2L); }
        }

        public bool IsValid
        {
            get
            {
                if (!string.IsNullOrEmpty(GeometryIdentity) &&
                    Vertices != null && Normals != null && UVs != null && Indices != null &&
                    TriangleCoverage != null && Vertices.Length == Normals.Length &&
                    Vertices.Length == UVs.Length && Indices.Length > 0 &&
                    Indices.Length % 3 == 0 && TriangleCoverage.Length == Indices.Length / 3 &&
                    LocalBounds.IsValid)
                {
                    bool metadataAbsent =
                        (AtlasRects == null || AtlasRects.Length == 0) &&
                        (WrapModes == null || WrapModes.Length == 0);
                    if (!metadataAbsent && !HasAtlasAddressingMetadata)
                        return false;
                    if (HasAtlasAddressingMetadata)
                    {
                        for (int i = 0; i < VertexCount; i++)
                        {
                            Vector4 rect = AtlasRects[i];
                            Vector4 wrap = WrapModes[i];
                            if (!IsFinite(rect) || !IsFinite(wrap) ||
                                rect.z <= 0f || rect.w <= 0f || rect.x < 0f || rect.y < 0f ||
                                rect.x + rect.z > 1f || rect.y + rect.w > 1f ||
                                (wrap.x != 0f && wrap.x != 1f))
                                return false;
                        }
                    }
                    return true;
                }
                return false;
            }
        }

        private static bool IsFinite(Vector4 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z) &&
                !float.IsNaN(value.w) && !float.IsInfinity(value.w);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2H1CoverageManifest
    {
        public const string Policy2Name = "Policy2_RepeatConditionallyProven";

        public string PolicyName = Policy2Name;
        public int PageCap = 512;
        public bool OwnershipExact;
        public int StockCandidateBucketCount;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public string SemanticAuthority = "Legacy";
        public string CollisionAuthority = "Legacy";
        public bool IncludesMisc3dObjectRecords;
        public bool IncludesDoorParentOrdinaryUnits;
        public bool ExcludesStandaloneCityGates;
        public bool ExcludesStandaloneBulletinBoards;
        public bool ExcludesCustomReplacementSpecials;
        public int PartialSuppressionCredit;

        public bool IsValidFullManifest
        {
            get
            {
                return string.Equals(PolicyName, Policy2Name, StringComparison.Ordinal) &&
                    PageCap == 512 && OwnershipExact && StockCandidateBucketCount > 0 &&
                    CandidateUnitCount > 0 && CandidateTriangleCount > 0 &&
                    string.Equals(SemanticAuthority, "Legacy", StringComparison.Ordinal) &&
                    string.Equals(CollisionAuthority, "Legacy", StringComparison.Ordinal) &&
                    IncludesMisc3dObjectRecords && IncludesDoorParentOrdinaryUnits &&
                    ExcludesStandaloneCityGates && ExcludesStandaloneBulletinBoards &&
                    ExcludesCustomReplacementSpecials && PartialSuppressionCredit == 0;
            }
        }
    }

    /// <summary>
    /// Full-RMB shadow payload. This is a source-side prepared object, not a
    /// renderer and not a cooked pack. Stock objects are never referenced here.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorH1PreparedPayload
    {
        public string RmbIdentity;
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public Matrix4x4 RmbLocalToLocationMatrix;
        public PortableRuntimeV2ExteriorVisualContentToken Token;
        public PortableRuntimeV2H1PreparedGeometry Geometry;
        public List<PortableRuntimeV2H1BindingDescriptor> Bindings =
            new List<PortableRuntimeV2H1BindingDescriptor>();
        public List<PortableRuntimeV2H1PreparedTexture> Textures =
            new List<PortableRuntimeV2H1PreparedTexture>();
        public PortableRuntimeV2H1CoverageManifest Coverage =
            new PortableRuntimeV2H1CoverageManifest();
        public long BindingMetadataBytes;
        public long StagingPeakBytes;
        public bool ActiveDemandOnly = true;
        public bool IsCompleteGlobalPool;

        public bool IsValid
        {
            get
            {
                bool hasAtlasBinding = false;
                if (Bindings != null)
                {
                    for (int i = 0; i < Bindings.Count; i++)
                    {
                        if (Bindings[i] != null &&
                            Bindings[i].Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                        {
                            hasAtlasBinding = true;
                            break;
                        }
                    }
                }

                return !string.IsNullOrEmpty(RmbIdentity) && !string.IsNullOrEmpty(BlockName) &&
                    Token.IsValid && Geometry != null && Geometry.IsValid &&
                    (!hasAtlasBinding || Geometry.HasAtlasAddressingMetadata) &&
                    Bindings != null && Bindings.Count > 0 && Textures != null &&
                    Textures.Count > 0 && Coverage != null && Coverage.IsValidFullManifest &&
                    ActiveDemandOnly && !IsCompleteGlobalPool && BindingMetadataBytes >= 0 &&
                    StagingPeakBytes >= 0;
            }
        }
    }

    public struct PortableRuntimeV2ExteriorH1PreparedPayloadRequest
    {
        public string RmbIdentity;
        public PortableRuntimeV2ExteriorVisualContentToken Token;
        public bool RequireExactVisibilityRevision;

        public bool IsValid
        {
            get { return !string.IsNullOrEmpty(RmbIdentity) && Token.IsValid; }
        }
    }

    /// <summary>
    /// Runtime responsibility starts at this boundary. Implementations may
    /// load an already prepared payload, but may not enumerate or repack the
    /// global texture population.
    /// </summary>
    public interface IPortableRuntimeV2ExteriorH1PreparedPayloadProvider
    {
        bool TryGetPreparedPayload(
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
            out PortableRuntimeV2ExteriorH1PreparedPayload payload,
            out string error);
    }

    public struct PortableRuntimeV2ExteriorShadowMemorySnapshot
    {
        public int ActiveFullRmbCount;
        public int UniqueAtlasPageCount;
        public int UniqueNativeTextureCount;
        public long AtlasBytes;
        public long NativeBytes;
        public long TextureBytes;
        public long MeshVertexBytes;
        public long MeshIndexBytes;
        public long MeshUnityEstimatedBytes;
        public long MetadataBytes;
        public long StagingPeakBytes;
        public long TotalAccountedBytes;

        public bool IsZero
        {
            get { return ActiveFullRmbCount == 0 && TotalAccountedBytes == 0; }
        }
    }
}
