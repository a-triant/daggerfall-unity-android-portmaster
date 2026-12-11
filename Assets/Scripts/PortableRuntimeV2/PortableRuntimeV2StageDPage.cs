using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class PortableRuntimeV2StageDPageBuildOptions
    {
        public PortableRuntimeV2StageDAtlasSettings AtlasSettings =
            new PortableRuntimeV2StageDAtlasSettings();
        public bool CreateReferenceRepresentation = true;
        public string ShaderName = PortableRuntimeV2StageDPageManifest.ShaderName;
        public string ShaderSemanticVersion = PortableRuntimeV2StageDPageManifest.ShaderSemanticVersion;
        // Optional caller-owned creation policy. The builder still validates
        // the selected shader identity and configures the shared atlas input.
        public Func<Shader, Material> MaterialFactory;

        public static PortableRuntimeV2StageDPageBuildOptions CreateForRK3326()
        {
            return new PortableRuntimeV2StageDPageBuildOptions
            {
                ShaderName = PortableRuntimeV2StageDPageManifest.RK3326ShaderName,
                ShaderSemanticVersion = PortableRuntimeV2StageDPageManifest.RK3326ShaderSemanticVersion,
            };
        }

        public static PortableRuntimeV2StageDPageBuildOptions CreateForCurrentProfile()
        {
            return PortableRuntimeV2RK3326Profile.IsActive
                ? CreateForRK3326()
                : new PortableRuntimeV2StageDPageBuildOptions();
        }
    }

    public sealed class PortableRuntimeV2StageDPageBuildResult
    {
        public bool Succeeded;
        public string FailureReason;
        public PortableRuntimeV2StageDPage Page;
        public PortableRuntimeV2StageDPageManifest Manifest;
    }

    internal sealed class PortableRuntimeV2StageDLeaseRecord
    {
        public PortableRuntimeV2ResourceLease Lease;
        public PortableRuntimeV2DiagnosticResourceCategory DiagnosticCategory;
        public int ResourceCount;
        public long Bytes;
    }

    /// <summary>
    /// A transient, isolated Stage D proof page. It owns only the atlas,
    /// ordinary V2 material, reference A/B resources, and remapped proof
    /// meshes. It never owns or disables stock scene objects.
    /// </summary>
    public sealed class PortableRuntimeV2StageDPage : IDisposable
    {
        private readonly PortableRuntimeV2StageDPageManifest manifest;
        private readonly PortableRuntimeV2StageDIndexedGeometry geometry;
        private readonly Mesh unityMesh;
        private readonly Mesh referenceMesh;
        private readonly Texture2D atlasTexture;
        private readonly Material material;
        private readonly Texture2D[] referenceTextures;
        private readonly Material[] referenceMaterials;
        private readonly List<PortableRuntimeV2StageDLeaseRecord> leases;
        private readonly PortableRuntimeV2DiagnosticsStore diagnostics;
        private bool disposed;
        private bool commitPending = true;
        private bool committed;

        internal PortableRuntimeV2StageDPage(
            PortableRuntimeV2StageDPageManifest manifest,
            PortableRuntimeV2StageDIndexedGeometry geometry,
            Mesh unityMesh,
            Mesh referenceMesh,
            Texture2D atlasTexture,
            Material material,
            Texture2D[] referenceTextures,
            Material[] referenceMaterials,
            List<PortableRuntimeV2StageDLeaseRecord> leases,
            PortableRuntimeV2DiagnosticsStore diagnostics)
        {
            this.manifest = manifest;
            this.geometry = geometry;
            this.unityMesh = unityMesh;
            this.referenceMesh = referenceMesh;
            this.atlasTexture = atlasTexture;
            this.material = material;
            this.referenceTextures = referenceTextures;
            this.referenceMaterials = referenceMaterials;
            this.leases = leases;
            this.diagnostics = diagnostics;
        }

        public PortableRuntimeV2StageDPageManifest Manifest
        {
            get { return manifest; }
        }

        public PortableRuntimeV2StageDIndexedGeometry Geometry
        {
            get { return geometry; }
        }

        public Mesh UnityMesh
        {
            get { return unityMesh; }
        }

        public Mesh ReferenceMesh
        {
            get { return referenceMesh; }
        }

        public Texture2D AtlasTexture
        {
            get { return atlasTexture; }
        }

        public Material Material
        {
            get { return material; }
        }

        public Texture2D[] ReferenceTextures
        {
            get { return referenceTextures; }
        }

        public Material[] ReferenceMaterials
        {
            get { return referenceMaterials; }
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public bool IsCommitPending
        {
            get { return commitPending && !disposed && !committed; }
        }

        public bool IsCommitted
        {
            get { return committed && !disposed; }
        }

        internal void Commit()
        {
            if (disposed)
                throw new InvalidOperationException("Cannot commit a disposed Stage D proof page.");
            if (!commitPending)
                throw new InvalidOperationException("Stage D proof page is not pending commit.");
            commitPending = false;
            committed = true;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;

            if (diagnostics != null && manifest != null)
            {
                try
                {
                    for (int i = 0; i < leases.Count; i++)
                    {
                        PortableRuntimeV2StageDLeaseRecord record = leases[i];
                        if (record.Lease.IsValid)
                        {
                            diagnostics.AdjustResource(
                                manifestSourceGeneration,
                                record.DiagnosticCategory,
                                -record.ResourceCount,
                                -record.Bytes);
                        }
                    }
                }
                catch
                {
                    PortableRuntimeV2Diagnostics.RecordObserverError();
                }
            }

            for (int i = leases.Count - 1; i >= 0; i--)
                PortableRuntimeV2Ownership.Release(leases[i].Lease);

            DestroyTransient(material);
            if (referenceMaterials != null)
            {
                for (int i = 0; i < referenceMaterials.Length; i++)
                    DestroyTransient(referenceMaterials[i]);
            }
            DestroyTransient(unityMesh);
            DestroyTransient(referenceMesh);
            DestroyTransient(atlasTexture);
            if (referenceTextures != null)
            {
                for (int i = 0; i < referenceTextures.Length; i++)
                    DestroyTransient(referenceTextures[i]);
            }
        }

        private WorldGenerationId manifestSourceGeneration
        {
            get { return sourceGeneration; }
        }

        private WorldGenerationId sourceGeneration = WorldGenerationId.Invalid;

        internal void SetSourceGeneration(WorldGenerationId generation)
        {
            sourceGeneration = generation;
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }

    public static class PortableRuntimeV2StageDPageBuilder
    {
        private struct MaterialKey : IEquatable<MaterialKey>
        {
            public int Archive;
            public int Record;
            public int Frame;

            public bool Equals(MaterialKey other)
            {
                return Archive == other.Archive && Record == other.Record && Frame == other.Frame;
            }

            public override bool Equals(object obj)
            {
                return obj is MaterialKey && Equals((MaterialKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Archive;
                    hash = (hash * 397) ^ Record;
                    hash = (hash * 397) ^ Frame;
                    return hash;
                }
            }
        }

        private sealed class MaterialSource
        {
            public MaterialKey Key;
            public PortableRuntimeV2StageDSourcePixels Pixels;
        }

        public static PortableRuntimeV2StageDPageBuildResult Build(
            PortableRuntimeV2Page sourcePage,
            PortableRuntimeV2GenerationToken generationToken,
            PortableRuntimeV2StageDPageBuildOptions options = null)
        {
            PortableRuntimeV2StageDPageBuildResult result = new PortableRuntimeV2StageDPageBuildResult
            {
                Succeeded = false,
            };
            options = options ?? PortableRuntimeV2StageDPageBuildOptions.CreateForCurrentProfile();
            if (sourcePage == null || sourcePage.Manifest == null || sourcePage.Geometry == null ||
                !sourcePage.IsCommitted)
                return Fail(result, "Stage D requires a committed Stage C page.");
            if (!generationToken.IsValid || sourcePage.Manifest.GenerationToken != generationToken ||
                !PortableRuntimeV2Generation.IsCurrent(generationToken, true))
                return Fail(result, "Stage D source page generation/revision is stale.");
            if (options.AtlasSettings == null)
                return Fail(result, "Stage D atlas settings are missing.");
            if (!PortableRuntimeV2StageDMaterialIdentityContract.IsSupportedShaderSelection(
                options.ShaderName,
                options.ShaderSemanticVersion))
                return Fail(result, "Stage D material shader selection is unsupported or has a mismatched semantic version.");
            string settingsError;
            if (!options.AtlasSettings.IsValid(out settingsError))
                return Fail(result, settingsError);

            Dictionary<MaterialKey, MaterialSource> materialSources =
                new Dictionary<MaterialKey, MaterialSource>();
            PortableRuntimeV2TriangleCoverage[] sourceCoverage = sourcePage.Manifest.TriangleCoverage;
            if (sourceCoverage == null || sourceCoverage.Length == 0)
                return Fail(result, "Stage D source page has no candidate triangle coverage.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            for (int i = 0; i < sourceCoverage.Length; i++)
            {
                PortableRuntimeV2MaterialIdentity material = sourceCoverage[i].Material;
                if (!material.IsValid)
                    return Fail(result, "Stage D source coverage contains an invalid material identity.");
                MaterialKey key = new MaterialKey
                {
                    Archive = material.TextureArchive,
                    Record = material.TextureRecord,
                    Frame = material.Frame,
                };
                if (materialSources.ContainsKey(key))
                    continue;

                PortableRuntimeV2StageDSourcePixels source;
                string sourceError;
                if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    key.Archive,
                    key.Record,
                    key.Frame,
                    out source,
                    out sourceError))
                    return Fail(result, string.Format(
                        "Stage D source texture TEXTURE.{0:000} record {1} frame {2} fell back: {3}",
                        key.Archive,
                        key.Record,
                        key.Frame,
                        sourceError));
                materialSources.Add(key, new MaterialSource { Key = key, Pixels = source });
            }

            List<MaterialSource> orderedSources = new List<MaterialSource>(materialSources.Values);
            orderedSources.Sort(CompareMaterialSources);
            PortableRuntimeV2StageDAtlasSettings atlasSettings = new PortableRuntimeV2StageDAtlasSettings
            {
                MaxAtlasDimension = options.AtlasSettings.MaxAtlasDimension,
                Gutter = options.AtlasSettings.Gutter,
                FilterMode = orderedSources[0].Pixels.SourceFilterMode,
                IsSrgb = options.AtlasSettings.IsSrgb,
            };
            for (int i = 0; i < orderedSources.Count; i++)
            {
                if (orderedSources[i].Pixels.SourceFilterMode != atlasSettings.FilterMode)
                    return Fail(result, "Stage D source textures have incompatible filtering semantics for one material.");
                if (orderedSources[i].Pixels.IsSrgb != atlasSettings.IsSrgb)
                    return Fail(result, "Stage D source textures have incompatible color-space semantics.");
                if (orderedSources[i].Pixels.SourceWrapMode != orderedSources[0].Pixels.SourceWrapMode)
                    return Fail(result, "Stage D source textures have incompatible wrap semantics.");
            }

            List<PortableRuntimeV2StageDSourcePixels> sourcePixels = new List<PortableRuntimeV2StageDSourcePixels>();
            for (int i = 0; i < orderedSources.Count; i++)
                sourcePixels.Add(orderedSources[i].Pixels);

            PortableRuntimeV2StageDAtlasBuildData atlasBuild;
            string atlasError;
            if (!PortableRuntimeV2StageDAtlasPacker.TryBuild(
                sourcePixels,
                atlasSettings,
                out atlasBuild,
                out atlasError))
                return Fail(result, "Stage D atlas build rejected: " + atlasError);

            PortableRuntimeV2StageDIndexedGeometry remappedGeometry;
            PortableRuntimeV2StageDTriangleMapping[] mappings;
            string remapError;
            if (!PortableRuntimeV2StageDRemapper.TryRemap(
                sourcePage.Geometry,
                sourceCoverage,
                atlasBuild.Manifest,
                orderedSources[0].Pixels.SourceWrapMode,
                out remappedGeometry,
                out mappings,
                out remapError))
                return Fail(result, "Stage D UV remap rejected: " + remapError);

            PortableRuntimeV2StageDPageManifest stageDManifest = new PortableRuntimeV2StageDPageManifest
            {
                SourcePageHash = sourcePage.Manifest.CanonicalPageHash,
                CanonicalAtlasHash = atlasBuild.Manifest.CanonicalAtlasHash,
                AtlasIdentity = atlasBuild.Manifest.AtlasIdentity,
                Atlas = atlasBuild.Manifest,
                TriangleMappings = mappings,
                MaterialShaderName = options.ShaderName,
                MaterialShaderSemanticVersion = options.ShaderSemanticVersion,
                MaterialIdentity = PortableRuntimeV2StageDMaterialIdentityContract.CreateStableIdentity(
                    options.ShaderName,
                    options.ShaderSemanticVersion,
                    atlasBuild.Manifest.CanonicalAtlasHash),
                SourceCandidateRecordCount = sourcePage.Manifest.CandidateRecordCount,
                SourceFallbackRecordCount = sourcePage.Manifest.FallbackRecordCount,
                SourceRejectedRecordCount = sourcePage.Manifest.RejectedRecordCount,
                SourceTriangleCount = sourcePage.Manifest.SourceTriangleCount,
                OutputTriangleCount = remappedGeometry.IndexCount / 3,
                SourceVertexCount = sourcePage.Geometry.VertexCount,
                OutputVertexCount = remappedGeometry.VertexCount,
                IndexCount = remappedGeometry.IndexCount,
                VertexSplitCount = remappedGeometry.VertexCount - sourcePage.Geometry.VertexCount,
                AtlasTextureCount = 1,
                MaterialCount = 1,
                SubmeshCount = 1,
                ReferenceTextureCount = options.CreateReferenceRepresentation ? sourcePixels.Count : 0,
                ReferenceMaterialCount = options.CreateReferenceRepresentation ? sourcePixels.Count : 0,
                ReferenceSubmeshCount = options.CreateReferenceRepresentation ? sourcePixels.Count : 0,
                UsesUInt16Indices = true,
                IsOrdinaryOpaque = true,
                UsesSourceMaterialReader = false,
                UsesSrgbAlbedo = atlasBuild.Manifest.IsSrgb,
                SourceFilterMode = atlasBuild.Manifest.FilterMode,
                SourceWrapMode = orderedSources[0].Pixels.SourceWrapMode,
                LightingPolicy = string.Equals(
                        options.ShaderName,
                        PortableRuntimeV2StageDPageManifest.RK3326ShaderName,
                        StringComparison.Ordinal)
                    ? "Remapped atlas UV0 with RK3326 ForwardBase SH, vertex Lambert/point lighting, and fog; stock lighting equivalence is not claimed."
                    : "Albedo/UV/geometry equivalent proof with fixed ambient+directional V2 shader term; stock lighting equivalence is not claimed.",
            };

            string validationError;
            if (!PortableRuntimeV2StageDPageValidator.Validate(
                sourcePage.Manifest,
                sourcePage.Geometry,
                sourceCoverage,
                stageDManifest,
                remappedGeometry,
                out validationError))
                return Fail(result, "Stage D fail-closed validation rejected the page: " + validationError);

            Texture2D atlasTexture = null;
            Material v2Material = null;
            Mesh unityMesh = null;
            Mesh referenceMesh = null;
            Texture2D[] referenceTextures = null;
            Material[] referenceMaterials = null;
            List<PortableRuntimeV2StageDLeaseRecord> leases = new List<PortableRuntimeV2StageDLeaseRecord>();
            PortableRuntimeV2DiagnosticsStore diagnostics = PortableRuntimeV2Config.InstrumentationEnabled
                ? PortableRuntimeV2Diagnostics.StoreForDevelopment
                : null;
            try
            {
                Shader shader = Shader.Find(stageDManifest.MaterialShaderName);
                if (shader == null || !shader.isSupported)
                    return Fail(result, "Selected Stage D opaque atlas shader could not be resolved or is unsupported.");

                atlasTexture = atlasBuild.CreateTexture(
                    "PortableRuntimeV2.StageD.Atlas." + atlasBuild.Manifest.CanonicalAtlasHash.ToString("X16"));
                v2Material = options.MaterialFactory == null
                    ? new Material(shader)
                    : options.MaterialFactory(shader);
                if (v2Material == null || v2Material.shader != shader)
                    throw new InvalidOperationException("The Stage D material factory did not return a material using the selected shader.");
                v2Material.name = "PortableRuntimeV2.StageD." + stageDManifest.MaterialShaderSemanticVersion + "." +
                    stageDManifest.CanonicalAtlasHash.ToString("X16");
                v2Material.hideFlags = HideFlags.HideAndDontSave;
                if (!v2Material.HasProperty("_AtlasTex"))
                    throw new InvalidOperationException("The selected Stage D material shader is missing _AtlasTex.");
                v2Material.SetTexture("_AtlasTex", atlasTexture);
                if (v2Material.HasProperty("_Tint")) v2Material.SetColor("_Tint", Color.white);
                if (v2Material.HasProperty("_Ambient")) v2Material.SetFloat("_Ambient", 0.72f);
                if (v2Material.HasProperty("_Directional")) v2Material.SetFloat("_Directional", 0.28f);
                if (v2Material.GetTexture("_AtlasTex") != atlasTexture || v2Material.shader.name != stageDManifest.MaterialShaderName)
                    throw new InvalidOperationException("The Stage D material did not retain its selected shader/atlas binding.");

                unityMesh = CreateMesh(
                    "PortableRuntimeV2.StageD.OpaqueMesh",
                    remappedGeometry,
                    sourcePage.Manifest.PageLocalBounds.ToUnityBounds());

                if (options.CreateReferenceRepresentation)
                {
                    referenceTextures = new Texture2D[sourcePixels.Count];
                    referenceMaterials = new Material[sourcePixels.Count];
                    for (int i = 0; i < sourcePixels.Count; i++)
                    {
                        referenceTextures[i] = CreateSourceTexture(sourcePixels[i]);
                        referenceMaterials[i] = MaterialReader.CreateDefaultMaterial();
                        if (referenceMaterials[i] == null)
                            throw new InvalidOperationException("Stock reference material could not be created.");
                        referenceMaterials[i].name = "PortableRuntimeV2.StageD.ReferenceMaterial." + i.ToString();
                        referenceMaterials[i].hideFlags = HideFlags.HideAndDontSave;
                        referenceMaterials[i].mainTexture = referenceTextures[i];
                        referenceTextures[i].filterMode = sourcePixels[i].SourceFilterMode;
                        referenceTextures[i].wrapMode = sourcePixels[i].SourceWrapMode;
                    }
                    referenceMesh = CreateReferenceMesh(
                        "PortableRuntimeV2.StageD.ReferenceMesh",
                        sourcePage.Geometry,
                        sourceCoverage,
                        mappings,
                        sourcePage.Manifest.PageLocalBounds.ToUnityBounds(),
                        sourcePixels.Count);
                }

                long atlasBytes = CountAtlasBytes(atlasBuild);
                long v2MeshBytes = CountGeometryBytes(remappedGeometry);
                long v2MaterialBytes = 256;
                stageDManifest.OwnershipBytes = checked((int)Math.Min(
                    int.MaxValue,
                    atlasBytes + v2MeshBytes + v2MaterialBytes));
                PortableRuntimeV2ResourceOwner owner = PortableRuntimeV2ResourceOwner.ForGeneration(
                    generationToken.WorldGenerationId);
                AcquireLease(
                    leases,
                    diagnostics,
                    generationToken.WorldGenerationId,
                    "StageD/Atlas/" + atlasBuild.Manifest.CanonicalAtlasHash.ToString("X16"),
                    PortableRuntimeV2ResourceCategory.Texture,
                    PortableRuntimeV2DiagnosticResourceCategory.Texture,
                    atlasBytes,
                    owner);
                AcquireLease(
                    leases,
                    diagnostics,
                    generationToken.WorldGenerationId,
                    "StageD/Material/" + stageDManifest.MaterialIdentity,
                    PortableRuntimeV2ResourceCategory.Material,
                    PortableRuntimeV2DiagnosticResourceCategory.Material,
                    v2MaterialBytes,
                    owner);
                AcquireLease(
                    leases,
                    diagnostics,
                    generationToken.WorldGenerationId,
                    "StageD/V2Mesh/" + sourcePage.Manifest.CanonicalPageHash.ToString("X16") + "/" + atlasBuild.Manifest.CanonicalAtlasHash.ToString("X16"),
                    PortableRuntimeV2ResourceCategory.Mesh,
                    PortableRuntimeV2DiagnosticResourceCategory.Mesh,
                    v2MeshBytes,
                    owner);

                if (options.CreateReferenceRepresentation)
                {
                    long referenceTextureBytes = 0;
                    long referenceMaterialBytes = 0;
                    for (int i = 0; i < sourcePixels.Count; i++)
                    {
                        referenceTextureBytes = checked(referenceTextureBytes +
                            (long)sourcePixels[i].Width * sourcePixels[i].Height * 4);
                        referenceMaterialBytes = checked(referenceMaterialBytes + 256L);
                        AcquireLease(
                            leases,
                            diagnostics,
                            generationToken.WorldGenerationId,
                            "StageD/ReferenceTexture/" + sourcePixels[i].Identity.EffectiveVariantHash.ToString("X16"),
                            PortableRuntimeV2ResourceCategory.Texture,
                            PortableRuntimeV2DiagnosticResourceCategory.Texture,
                            (long)sourcePixels[i].Width * sourcePixels[i].Height * 4,
                            owner);
                        AcquireLease(
                            leases,
                            diagnostics,
                            generationToken.WorldGenerationId,
                            "StageD/ReferenceMaterial/" + i.ToString(),
                            PortableRuntimeV2ResourceCategory.Material,
                            PortableRuntimeV2DiagnosticResourceCategory.Material,
                            256,
                            owner);
                    }
                    AcquireLease(
                        leases,
                        diagnostics,
                        generationToken.WorldGenerationId,
                        "StageD/ReferenceMesh/" + sourcePage.Manifest.CanonicalPageHash.ToString("X16"),
                        PortableRuntimeV2ResourceCategory.Mesh,
                        PortableRuntimeV2DiagnosticResourceCategory.Mesh,
                        CountGeometryBytes(sourcePage.Geometry),
                        owner);
                    stageDManifest.OwnershipBytes = checked((int)Math.Min(
                        int.MaxValue,
                        stageDManifest.OwnershipBytes + referenceTextureBytes + referenceMaterialBytes + CountGeometryBytes(sourcePage.Geometry)));
                }

                PortableRuntimeV2StageDPage page = new PortableRuntimeV2StageDPage(
                    stageDManifest,
                    remappedGeometry,
                    unityMesh,
                    referenceMesh,
                    atlasTexture,
                    v2Material,
                    referenceTextures,
                    referenceMaterials,
                    leases,
                    diagnostics);
                page.SetSourceGeneration(generationToken.WorldGenerationId);
                result.Succeeded = true;
                result.Manifest = stageDManifest;
                result.Page = page;
                return result;
            }
            catch (Exception exception)
            {
                ReleaseLeases(leases, diagnostics, generationToken.WorldGenerationId);
                DestroyTransient(v2Material);
                if (referenceMaterials != null)
                    for (int i = 0; i < referenceMaterials.Length; i++) DestroyTransient(referenceMaterials[i]);
                DestroyTransient(unityMesh);
                DestroyTransient(referenceMesh);
                DestroyTransient(atlasTexture);
                if (referenceTextures != null)
                    for (int i = 0; i < referenceTextures.Length; i++) DestroyTransient(referenceTextures[i]);
                return Fail(result, "Stage D resource creation failed before atomic commit: " + exception.Message);
            }
        }

        private static int CompareMaterialSources(MaterialSource left, MaterialSource right)
        {
            int result = left.Key.Archive.CompareTo(right.Key.Archive);
            if (result != 0) return result;
            result = left.Key.Record.CompareTo(right.Key.Record);
            if (result != 0) return result;
            return left.Key.Frame.CompareTo(right.Key.Frame);
        }

        private static Mesh CreateMesh(
            string name,
            PortableRuntimeV2StageDIndexedGeometry geometry,
            Bounds bounds)
        {
            Mesh mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = IndexFormat.UInt16,
                vertices = geometry.Vertices,
                normals = geometry.Normals,
                uv = geometry.UVs,
                bounds = bounds,
            };
            mesh.subMeshCount = 1;
            mesh.SetIndices(geometry.Indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }

        private static Mesh CreateReferenceMesh(
            string name,
            PortableRuntimeV2IndexedGeometry geometry,
            PortableRuntimeV2TriangleCoverage[] coverage,
            PortableRuntimeV2StageDTriangleMapping[] mappings,
            Bounds bounds,
            int submeshCount)
        {
            List<int>[] indices = new List<int>[submeshCount];
            for (int i = 0; i < indices.Length; i++) indices[i] = new List<int>();
            for (int i = 0; i < coverage.Length; i++)
            {
                int entryIndex = mappings[i].AtlasEntryIndex;
                if (entryIndex < 0 || entryIndex >= indices.Length)
                    throw new InvalidOperationException("Reference A/B mapping has an invalid submesh index.");
                for (int corner = 0; corner < 3; corner++)
                    indices[entryIndex].Add(geometry.Indices[coverage[i].OutputIndexStart + corner]);
            }

            Mesh mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                indexFormat = IndexFormat.UInt16,
                vertices = geometry.Vertices,
                normals = geometry.Normals,
                uv = geometry.UVs,
                bounds = bounds,
            };
            mesh.subMeshCount = submeshCount;
            for (int i = 0; i < indices.Length; i++)
                mesh.SetIndices(indices[i].ToArray(), MeshTopology.Triangles, i, false);
            mesh.bounds = bounds;
            return mesh;
        }

        private static Texture2D CreateSourceTexture(PortableRuntimeV2StageDSourcePixels source)
        {
            Texture2D texture = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                true,
                !source.IsSrgb);
            texture.name = string.Format(
                "PortableRuntimeV2.StageD.ReferenceTexture.{0:000}.{1}",
                source.Identity.TextureArchive,
                source.Identity.TextureRecord);
            texture.SetPixels32(source.Pixels);
            texture.Apply(true, false);
            texture.filterMode = source.SourceFilterMode;
            texture.wrapMode = source.SourceWrapMode;
            texture.anisoLevel = 0;
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static long CountAtlasBytes(PortableRuntimeV2StageDAtlasBuildData build)
        {
            long bytes = 0;
            for (int i = 0; i < build.MipPixels.Length; i++)
                bytes = checked(bytes + (long)build.MipPixels[i].Length * 4);
            return bytes;
        }

        private static long CountGeometryBytes(PortableRuntimeV2IndexedGeometry geometry)
        {
            return checked((long)geometry.Vertices.Length * 12 +
                (long)geometry.Normals.Length * 12 +
                (long)geometry.UVs.Length * 8 +
                (long)geometry.Indices.Length * 2);
        }

        private static long CountGeometryBytes(PortableRuntimeV2StageDIndexedGeometry geometry)
        {
            return checked((long)geometry.Vertices.Length * 12 +
                (long)geometry.Normals.Length * 12 +
                (long)geometry.UVs.Length * 8 +
                (long)geometry.Indices.Length * 2);
        }

        private static void AcquireLease(
            List<PortableRuntimeV2StageDLeaseRecord> leases,
            PortableRuntimeV2DiagnosticsStore diagnostics,
            WorldGenerationId generation,
            string stableKey,
            PortableRuntimeV2ResourceCategory resourceCategory,
            PortableRuntimeV2DiagnosticResourceCategory diagnosticCategory,
            long bytes,
            PortableRuntimeV2ResourceOwner owner)
        {
            PortableRuntimeV2ResourceLease lease = PortableRuntimeV2Ownership.Acquire(
                PortableRuntimeV2ResourceKey.FromStableString(stableKey),
                resourceCategory,
                owner,
                bytes);
            PortableRuntimeV2StageDLeaseRecord record = new PortableRuntimeV2StageDLeaseRecord
            {
                Lease = lease,
                DiagnosticCategory = diagnosticCategory,
                ResourceCount = 1,
                Bytes = bytes,
            };
            leases.Add(record);
            if (diagnostics != null)
                diagnostics.AdjustResource(generation, diagnosticCategory, 1, bytes);
        }

        private static void ReleaseLeases(
            List<PortableRuntimeV2StageDLeaseRecord> leases,
            PortableRuntimeV2DiagnosticsStore diagnostics,
            WorldGenerationId generation)
        {
            if (diagnostics != null)
            {
                try
                {
                    for (int i = 0; i < leases.Count; i++)
                    {
                        if (leases[i].Lease.IsValid)
                            diagnostics.AdjustResource(
                                generation,
                                leases[i].DiagnosticCategory,
                                -leases[i].ResourceCount,
                                -leases[i].Bytes);
                    }
                }
                catch
                {
                    PortableRuntimeV2Diagnostics.RecordObserverError();
                }
            }
            for (int i = leases.Count - 1; i >= 0; i--)
                PortableRuntimeV2Ownership.Release(leases[i].Lease);
            leases.Clear();
        }

        private static PortableRuntimeV2StageDPageBuildResult Fail(
            PortableRuntimeV2StageDPageBuildResult result,
            string error)
        {
            result.Succeeded = false;
            result.FailureReason = error;
            result.Page = null;
            return result;
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }

    public sealed class PortableRuntimeV2StageDProofRegistry : IDisposable
    {
        private PortableRuntimeV2StageDPage current;

        public PortableRuntimeV2StageDPage CurrentPage
        {
            get { return current; }
        }

        public PortableRuntimeV2StageDPageBuildResult Build(
            PortableRuntimeV2Page sourcePage,
            PortableRuntimeV2GenerationToken generationToken,
            PortableRuntimeV2StageDPageBuildOptions options = null)
        {
            PortableRuntimeV2StageDPageBuildResult result =
                PortableRuntimeV2StageDPageBuilder.Build(sourcePage, generationToken, options);
            if (!result.Succeeded || result.Page == null)
                return result;

            PortableRuntimeV2StageDPage candidate = result.Page;
            if (!PortableRuntimeV2Generation.IsCurrent(generationToken, true))
            {
                candidate.Dispose();
                return Fail(result, "Stage D generation/revision changed before atomic proof-page publish.");
            }

            PortableRuntimeV2StageDPage previous = current;
            try
            {
                candidate.Commit();
                current = candidate;
            }
            catch (Exception exception)
            {
                candidate.Dispose();
                return Fail(result, "Stage D atomic proof-page publish failed: " + exception.Message);
            }
            if (previous != null)
                previous.Dispose();
            return result;
        }

        public void Clear()
        {
            PortableRuntimeV2StageDPage page = current;
            current = null;
            if (page != null)
                page.Dispose();
        }

        public void Dispose()
        {
            Clear();
        }

        private static PortableRuntimeV2StageDPageBuildResult Fail(
            PortableRuntimeV2StageDPageBuildResult result,
            string error)
        {
            result.Succeeded = false;
            result.FailureReason = error;
            result.Page = null;
            return result;
        }
    }
}
