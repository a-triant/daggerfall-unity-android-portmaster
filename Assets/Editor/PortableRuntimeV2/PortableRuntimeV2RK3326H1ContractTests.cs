#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2RK3326H1ContractTests
    {
        private const string ShaderAssetPath =
            "Assets/Shaders/PortableRuntimeV2RK3326ExteriorH1Opaque.shader";

        [Test]
        public void RK3326H1ShaderKeepsForwardBaseLightingFogAndH1AtlasContract()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAssetPath);
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            Assert.AreEqual(PortableRuntimeV2RK3326Profile.ExteriorH1ShaderName, shader.name);

            string source = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                ShaderAssetPath));
            StringAssert.Contains("LightMode\" = \"ForwardBase", source);
            StringAssert.Contains("atlasRect : TEXCOORD1", source);
            StringAssert.Contains("rawUV - floor(rawUV)", source);
            StringAssert.Contains("localUV = saturate(rawUV)", source);
            StringAssert.Contains("tex2Dgrad", source);
            StringAssert.Contains("ShadeSH9", source);
            StringAssert.Contains("Shade4PointLights", source);
            StringAssert.Contains("UNITY_TRANSFER_FOG", source);
            StringAssert.Contains("UNITY_APPLY_FOG", source);
            StringAssert.DoesNotContain("ShadowCaster", source);
            StringAssert.DoesNotContain("_Emission", source);
            StringAssert.DoesNotContain("#pragma surface", source);
        }

        [Test]
        public void H1IdentityAndCacheSelectRKShaderOnlyForTheExplicitRKProfile()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
            PortableRuntimeV2ExteriorOpaqueMaterialCache cache =
                new PortableRuntimeV2ExteriorOpaqueMaterialCache();
            PortableRuntimeV2ExteriorOpaqueMaterialLease ordinaryLease = null;
            PortableRuntimeV2ExteriorOpaqueMaterialLease rkLease = null;
            try
            {
                PortableRuntimeV2ExteriorVisualContentToken token = new PortableRuntimeV2ExteriorVisualContentToken(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)),
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    new PortableRuntimeV2ExteriorVisualContentRevision(1));
                PortableRuntimeV2H1TextureIdentity textureIdentity = new PortableRuntimeV2H1TextureIdentity
                {
                    StableIdentity = "test/rk-h1-atlas",
                    Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                    Width = texture.width,
                    Height = texture.height,
                    MipmapCount = texture.mipmapCount,
                    WrapMode = texture.wrapMode,
                    FilterMode = texture.filterMode,
                    IsSrgb = true,
                    ContentHash = 1,
                };

                PortableRuntimeV2ExteriorOpaqueMaterialIdentity ordinaryIdentity =
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, textureIdentity, false);
                PortableRuntimeV2ExteriorOpaqueMaterialIdentity profileDefaultIdentity =
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, textureIdentity);
                PortableRuntimeV2ExteriorOpaqueMaterialIdentity rkIdentity =
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, textureIdentity, true);
                Assert.AreEqual(
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName,
                    ordinaryIdentity.ShaderName);
                Assert.AreEqual(
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderSemanticVersion,
                    ordinaryIdentity.ShaderSemanticVersion);
                Assert.AreEqual(PortableRuntimeV2RK3326Profile.ExteriorH1ShaderName, rkIdentity.ShaderName);
                Assert.AreEqual(
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.RK3326ShaderSemanticVersion,
                    rkIdentity.ShaderSemanticVersion);
                Assert.AreEqual(PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName, profileDefaultIdentity.ShaderName);
                Assert.AreNotEqual(ordinaryIdentity.StableIdentity, rkIdentity.StableIdentity);

                ordinaryLease = cache.Acquire(ordinaryIdentity, texture);
                rkLease = cache.Acquire(rkIdentity, texture);
                Assert.AreEqual(ordinaryIdentity.ShaderName, ordinaryLease.Material.shader.name);
                Assert.AreEqual(rkIdentity.ShaderName, rkLease.Material.shader.name);
                Assert.AreEqual(2, cache.MaterialCount);
            }
            finally
            {
                if (rkLease != null) rkLease.Dispose();
                if (ordinaryLease != null) ordinaryLease.Dispose();
                cache.Dispose();
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void AtlasPayloadRequiresUV1MetadataWhileNativePayloadCanUseDirectUV0()
        {
            Texture2D atlasTexture = MakeTexture();
            Texture2D nativeTexture = MakeTexture();
            try
            {
                PortableRuntimeV2ExteriorH1PreparedPayload atlasWithMetadata =
                    MakePayload(PortableRuntimeV2H1BindingRepresentation.AtlasPage, atlasTexture, true);
                PortableRuntimeV2ExteriorH1PreparedPayload atlasWithoutMetadata =
                    MakePayload(PortableRuntimeV2H1BindingRepresentation.AtlasPage, atlasTexture, false);
                PortableRuntimeV2ExteriorH1PreparedPayload nativeWithoutMetadata =
                    MakePayload(PortableRuntimeV2H1BindingRepresentation.NativeNpot, nativeTexture, false);

                Assert.IsTrue(atlasWithMetadata.IsValid);
                Assert.IsFalse(atlasWithoutMetadata.IsValid);
                Assert.IsTrue(nativeWithoutMetadata.IsValid);
            }
            finally
            {
                Object.DestroyImmediate(atlasTexture);
                Object.DestroyImmediate(nativeTexture);
            }
        }

        private static Texture2D MakeTexture()
        {
            return new Texture2D(4, 4, TextureFormat.RGBA32, false, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
        }

        private static PortableRuntimeV2ExteriorH1PreparedPayload MakePayload(
            PortableRuntimeV2H1BindingRepresentation representation,
            Texture2D texture,
            bool includeAtlasMetadata)
        {
            Vector3[] vertices = { Vector3.zero, Vector3.right, Vector3.up };
            PortableRuntimeV2H1PreparedGeometry geometry = new PortableRuntimeV2H1PreparedGeometry
            {
                Vertices = vertices,
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[] { Vector2.zero, Vector2.right, Vector2.up },
                Indices = new[] { 0, 1, 2 },
                TriangleCoverage = new[]
                {
                    new PortableRuntimeV2H1TriangleCoverage
                    {
                        SourceTriangleIdentity = "triangle",
                        SourceVisualUnitId = "unit",
                        SourceSubmeshIndex = 0,
                        SourceTriangleOrdinal = 0,
                        BindingStableIdentity = "binding",
                    },
                },
                LocalBounds = PortableRuntimeV2Bounds.FromPoints(vertices),
                GeometryIdentity = "test-geometry",
            };
            if (includeAtlasMetadata)
            {
                geometry.AtlasRects = new[]
                {
                    new Vector4(0f, 0f, 1f, 1f),
                    new Vector4(0f, 0f, 1f, 1f),
                    new Vector4(0f, 0f, 1f, 1f),
                };
                geometry.WrapModes = new[] { Vector4.zero, Vector4.zero, Vector4.zero };
            }

            PortableRuntimeV2H1TextureIdentity textureIdentity = new PortableRuntimeV2H1TextureIdentity
            {
                StableIdentity = "test/texture",
                Representation = representation,
                Width = texture.width,
                Height = texture.height,
                MipmapCount = texture.mipmapCount,
                WrapMode = texture.wrapMode,
                FilterMode = texture.filterMode,
                IsSrgb = true,
                ContentHash = 1,
            };
            return new PortableRuntimeV2ExteriorH1PreparedPayload
            {
                RmbIdentity = "test-rmb",
                BlockName = "TEST.BLOCK",
                Token = new PortableRuntimeV2ExteriorVisualContentToken(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)),
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    new PortableRuntimeV2ExteriorVisualContentRevision(1)),
                Geometry = geometry,
                Bindings = new List<PortableRuntimeV2H1BindingDescriptor>
                {
                    new PortableRuntimeV2H1BindingDescriptor
                    {
                        StableIdentity = "binding",
                        Representation = representation,
                        TextureStableIdentity = textureIdentity.StableIdentity,
                        IndexStart = 0,
                        IndexCount = 3,
                        SourceTriangleCount = 1,
                        SourceMaterialIdentity = "source-material",
                    },
                },
                Textures = new List<PortableRuntimeV2H1PreparedTexture>
                {
                    new PortableRuntimeV2H1PreparedTexture
                    {
                        Identity = textureIdentity,
                        Texture = texture,
                    },
                },
                Coverage = new PortableRuntimeV2H1CoverageManifest
                {
                    OwnershipExact = true,
                    StockCandidateBucketCount = 1,
                    CandidateUnitCount = 1,
                    CandidateTriangleCount = 1,
                    IncludesMisc3dObjectRecords = true,
                    IncludesDoorParentOrdinaryUnits = true,
                    ExcludesStandaloneCityGates = true,
                    ExcludesStandaloneBulletinBoards = true,
                    ExcludesCustomReplacementSpecials = true,
                },
            };
        }
    }
}
#endif
