#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4CAtlasUvContractTests
    {
        [Test]
        public void AdapterCarriesRawUvAndExplicitAtlasAddressingMetadata()
        {
            string source = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3AEditorAdapter.cs");
            StringAssert.Contains("List<Vector4> atlasRects", source);
            StringAssert.Contains("List<Vector4> wrapModes", source);
            StringAssert.Contains("uvs.Add(uv)", source);
            StringAssert.Contains("AtlasRects = atlasRects.ToArray()", source);
            StringAssert.Contains("WrapModes = wrapModes.ToArray()", source);
            StringAssert.DoesNotContain(
                "atlasRect.x + uv.x * atlasRect.width",
                source);
        }

        [Test]
        public void ProductionShaderUsesFloorRepeatAndAtlasGradientMetadata()
        {
            string source = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorOpaque.shader");
            StringAssert.Contains("_UseAtlasAddressing", source);
            StringAssert.Contains("atlasRect : TEXCOORD1", source);
            StringAssert.Contains("rawUV - floor(rawUV)", source);
            StringAssert.Contains("abs(IN.atlasRect.zw)", source);
            StringAssert.Contains("tex2Dgrad", source);
        }

        [Test]
        public void RepeatMappingStaysInsideEachAtlasContentRect()
        {
            Rect rect = new Rect(0.375f, 0.125f, 0.0625f, 0.125f);
            Vector2[] raw =
            {
                new Vector2(-4.25f, -1.5f),
                new Vector2(-1f, 0f),
                new Vector2(0.9999f, 1.9999f),
                new Vector2(2.75f, 5.5f),
            };
            for (int i = 0; i < raw.Length; i++)
            {
                Vector2 mapped = PortableRuntimeV2StageDRepeatMath.MapToAtlas(
                    raw[i],
                    rect,
                    TextureWrapMode.Repeat);
                Assert.GreaterOrEqual(mapped.x, rect.xMin);
                Assert.LessOrEqual(mapped.x, rect.xMax);
                Assert.GreaterOrEqual(mapped.y, rect.yMin);
                Assert.LessOrEqual(mapped.y, rect.yMax);
            }
        }

        [Test]
        public void ExactIntegerRepeatBoundariesUseTheDeterministicFloorContract()
        {
            float[] values = { -3f, -2f, -1f, 0f, 1f, 2f, 3f };
            for (int i = 0; i < values.Length; i++)
                Assert.AreEqual(
                    0f,
                    PortableRuntimeV2StageDRepeatMath.Repeat(values[i]),
                    0.000001f,
                    "integer boundary " + values[i]);
            Assert.AreEqual(0.9999f, PortableRuntimeV2StageDRepeatMath.Repeat(-0.0001f), 0.00001f);
            Assert.AreEqual(0.0001f, PortableRuntimeV2StageDRepeatMath.Repeat(2.0001f), 0.00001f);
        }

        [Test]
        public void NativeBindingsKeepRawUvAndUseTheFullRectOnlyAsMetadata()
        {
            Vector2 raw = new Vector2(-2.25f, 3.5f);
            PortableRuntimeV2H1PreparedGeometry geometry = MakeSingleTriangleGeometry(
                new[] { raw, new Vector2(1.25f, -0.5f), new Vector2(0.25f, 2.75f) },
                new[] { new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, 0f, 1f, 1f) },
                new[] { RepeatMode(), RepeatMode(), RepeatMode() });

            Assert.IsTrue(geometry.HasAtlasAddressingMetadata);
            Assert.AreEqual(raw, geometry.UVs[0]);
            Assert.AreEqual(1f, geometry.WrapModes[0].x, 0.000001f);
            Assert.AreEqual(1f, geometry.AtlasRects[0].z, 0.000001f);
            Assert.AreEqual(1f, geometry.AtlasRects[0].w, 0.000001f);
        }

        [Test]
        public void SharedIndexedSourceVerticesSplitWhenAtlasRectIdentityDiffers()
        {
            PortableRuntimeV2IndexedGeometry source = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    Vector3.zero,
                    Vector3.right,
                    Vector3.up,
                    new Vector3(1f, 1f, 0f),
                },
                Normals = new[]
                {
                    Vector3.forward,
                    Vector3.forward,
                    Vector3.forward,
                    Vector3.forward,
                },
                UVs = new[]
                {
                    new Vector2(-1.25f, 0.25f),
                    new Vector2(2.25f, 0.25f),
                    new Vector2(0.25f, 2.25f),
                    new Vector2(1.25f, 1.25f),
                },
                Indices = new[] { 0, 1, 2, 0, 3, 1 },
            };
            PortableRuntimeV2StageDRepeatVertexData result;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                source,
                new[] { 0, 1 },
                new[]
                {
                    new Rect(0.125f, 0.125f, 0.125f, 0.125f),
                    new Rect(0.625f, 0.625f, 0.125f, 0.125f),
                },
                new[] { TextureWrapMode.Repeat, TextureWrapMode.Repeat },
                out result,
                out error), error);

            Assert.AreEqual(source.Indices.Length, result.Indices.Length);
            Assert.Greater(result.Vertices.Length, source.Vertices.Length);
            bool foundSplit = false;
            for (int i = 0; i < result.SourceVertexIndices.Length; i++)
                for (int j = i + 1; j < result.SourceVertexIndices.Length; j++)
                    if (result.SourceVertexIndices[i] == result.SourceVertexIndices[j] &&
                        result.AtlasEntryIndices[i] != result.AtlasEntryIndices[j])
                        foundSplit = true;
            Assert.IsTrue(foundSplit);
        }

        [Test]
        public void Wallaa02LikeMultiBindingMetadataNeverEscapesItsAssignedRect()
        {
            Rect[] rects =
            {
                new Rect(0.875f, 0.75f, 0.0625f, 0.125f),
                new Rect(0.25f, 0f, 0.5f, 0.25f),
                new Rect(0.125f, 0.5f, 0.75f, 0.125f),
                new Rect(0.125f, 0.625f, 0.25f, 0.25f),
            };
            Vector2[] raw =
            {
                new Vector2(-4.019531f, 5f),
                new Vector2(2.25f, -3.5f),
                new Vector2(0.875f, 1.125f),
                new Vector2(5f, -4.515625f),
            };
            for (int i = 0; i < rects.Length; i++)
            {
                Vector2 mapped = PortableRuntimeV2StageDRepeatMath.MapToAtlas(
                    raw[i], rects[i], TextureWrapMode.Repeat);
                Assert.GreaterOrEqual(mapped.x, rects[i].xMin);
                Assert.LessOrEqual(mapped.x, rects[i].xMax);
                Assert.GreaterOrEqual(mapped.y, rects[i].yMin);
                Assert.LessOrEqual(mapped.y, rects[i].yMax);
            }
        }

        [Test]
        public void MixedAtlasNativeFixturePreservesRepresentationPerBinding()
        {
            PortableRuntimeV2H1PreparedGeometry geometry = MakeSingleTriangleGeometry(
                new[] { new Vector2(-1.5f, 2.25f), new Vector2(0.25f, 0.75f), new Vector2(1.25f, -0.25f) },
                new[]
                {
                    new Vector4(0.5f, 0.5f, 0.125f, 0.125f),
                    new Vector4(0.5f, 0.5f, 0.125f, 0.125f),
                    new Vector4(0f, 0f, 1f, 1f),
                },
                new[] { RepeatMode(), RepeatMode(), RepeatMode() });
            Assert.AreEqual(geometry.UVs[0], new Vector2(-1.5f, 2.25f));
            Assert.AreEqual(0.125f, geometry.AtlasRects[0].z, 0.000001f);
            Assert.AreEqual(1f, geometry.AtlasRects[2].z, 0.000001f);
            Assert.AreEqual(geometry.Indices.Length, 3);
            Assert.AreEqual(1, geometry.TriangleCoverage.Length);
        }

        [Test]
        public void BoundsIndicesTrianglesAndCoverageRemainInvariant()
        {
            PortableRuntimeV2H1PreparedGeometry geometry = MakeSingleTriangleGeometry(
                new[] { new Vector2(-2f, -1f), new Vector2(3f, 2f), new Vector2(0f, 4f) },
                new[] { new Vector4(0.125f, 0.25f, 0.25f, 0.5f), new Vector4(0.125f, 0.25f, 0.25f, 0.5f), new Vector4(0.125f, 0.25f, 0.25f, 0.5f) },
                new[] { RepeatMode(), RepeatMode(), RepeatMode() });
            Assert.IsTrue(geometry.IsValid);
            Assert.AreEqual(3, geometry.VertexCount);
            Assert.AreEqual(3, geometry.IndexCount);
            Assert.AreEqual(1, geometry.IndexCount / 3);
            Assert.AreEqual(1, geometry.TriangleCoverage.Length);
            Assert.IsTrue(geometry.LocalBounds.Contains(Vector3.zero, 5f));
        }

        [Test]
        public void IncompleteOrInvalidAtlasMetadataFailsClosed()
        {
            PortableRuntimeV2H1PreparedGeometry geometry = MakeSingleTriangleGeometry(
                new[] { Vector2.zero, Vector2.right, Vector2.up },
                new[] { new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, 0f, 1f, 1f), new Vector4(0f, 0f, 1f, 1f) },
                new[] { RepeatMode(), RepeatMode(), RepeatMode() });
            geometry.WrapModes = new Vector4[0];
            Assert.IsFalse(geometry.IsValid);

            geometry.WrapModes = new[] { RepeatMode(), RepeatMode(), RepeatMode() };
            geometry.AtlasRects[0] = new Vector4(-0.01f, 0f, 1f, 1f);
            Assert.IsFalse(geometry.IsValid);
        }

        [Test]
        public void M1MaterialEnablesTheCorrectedProductionAddressingPath()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
            PortableRuntimeV2ExteriorOpaqueMaterialCache cache =
                new PortableRuntimeV2ExteriorOpaqueMaterialCache();
            PortableRuntimeV2ExteriorOpaqueMaterialLease lease = null;
            try
            {
                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(
                    new PortableRuntimeV2GenerationToken(
                        new WorldGenerationId(1),
                        new VisibilityRevision(1)));
                PortableRuntimeV2H1TextureIdentity identity = new PortableRuntimeV2H1TextureIdentity
                {
                    StableIdentity = "test/atlas",
                    Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                    Width = texture.width,
                    Height = texture.height,
                    MipmapCount = texture.mipmapCount,
                    WrapMode = texture.wrapMode,
                    FilterMode = texture.filterMode,
                    IsSrgb = true,
                    ContentHash = 1,
                };
                lease = cache.Acquire(
                    PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(token, identity),
                    texture);
                Assert.AreEqual(1f, lease.Material.GetFloat("_UseAtlasAddressing"), 0.000001f);
            }
            finally
            {
                if (lease != null)
                    lease.Dispose();
                cache.Dispose();
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void ProductionShaderRendersARepeatAtlasFixtureWithoutPageBackground()
        {
            Shader shader = Shader.Find(PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName);
            Assert.IsNotNull(shader, "The production H1 shader must be imported before this test.");
            Texture2D atlas = new Texture2D(32, 32, TextureFormat.RGBA32, false, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
            Material material = new Material(shader);
            Mesh mesh = new Mesh();
            try
            {
                Color32[] pixels = new Color32[32 * 32];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(0, 0, 0, 255);
                for (int y = 8; y < 16; y++)
                    for (int x = 8; x < 16; x++)
                        pixels[y * 32 + x] = new Color32(230, 40, 30, 255);
                atlas.SetPixels32(pixels);
                atlas.Apply(false, false);

                mesh.vertices = new[]
                {
                    new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
                    new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f),
                };
                mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
                mesh.uv = new[]
                {
                    new Vector2(0f, 0f), new Vector2(2f, 0f),
                    new Vector2(2f, 2f), new Vector2(0f, 2f),
                };
                List<Vector4> rects = new List<Vector4>
                {
                    new Vector4(0.25f, 0.25f, 0.25f, 0.25f),
                    new Vector4(0.25f, 0.25f, 0.25f, 0.25f),
                    new Vector4(0.25f, 0.25f, 0.25f, 0.25f),
                    new Vector4(0.25f, 0.25f, 0.25f, 0.25f),
                };
                List<Vector4> wraps = new List<Vector4>
                {
                    RepeatMode(), RepeatMode(), RepeatMode(), RepeatMode(),
                };
                List<Vector4> packedRects = new List<Vector4>(rects.Count);
                for (int i = 0; i < rects.Count; i++)
                    packedRects.Add(
                        PortableRuntimeV2H1PreparedGeometry.PackAtlasRectAndWrapMode(
                            rects[i],
                            wraps[i]));
                mesh.SetUVs(1, packedRects);
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();

                material.mainTexture = atlas;
                material.SetTexture("_MainTex", atlas);
                material.color = Color.white;
                material.SetColor("_SpecColor", Color.black);
                material.SetFloat("_UseAtlasAddressing", 1f);

                Color32[] pixelsOut = RenderFixture(mesh, material);
                int colored = 0;
                int nonBlack = 0;
                byte maxR = 0;
                byte maxG = 0;
                byte maxB = 0;
                for (int i = 0; i < pixelsOut.Length; i++)
                {
                    if (pixelsOut[i].r != 0 || pixelsOut[i].g != 0 || pixelsOut[i].b != 0)
                        nonBlack++;
                    maxR = Math.Max(maxR, pixelsOut[i].r);
                    maxG = Math.Max(maxG, pixelsOut[i].g);
                    maxB = Math.Max(maxB, pixelsOut[i].b);
                    if (pixelsOut[i].r > 100 && pixelsOut[i].r > pixelsOut[i].g * 2)
                        colored++;
                }
                Color32 center = pixelsOut[32 * 64 + 32];
                Color32 left = pixelsOut[32 * 64 + 20];
                Color32 right = pixelsOut[32 * 64 + 44];
                Assert.Greater(
                    colored,
                    0,
                    string.Format(
                        "Corrected production addressing rendered only the black page background. nonBlack={0}, max={1}/{2}/{3}, center={4}/{5}/{6}, left={7}/{8}/{9}, right={10}/{11}/{12}, shader={13}, supported={14}, passCount={15}, useAtlas={16}",
                        nonBlack,
                        maxR,
                        maxG,
                        maxB,
                        center.r,
                        center.g,
                        center.b,
                        left.r,
                        left.g,
                        left.b,
                        right.r,
                        right.g,
                        right.b,
                        material.shader == null ? "<null>" : material.shader.name,
                        material.shader != null && material.shader.isSupported,
                        material.passCount,
                        material.GetFloat("_UseAtlasAddressing")));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(atlas);
            }
        }

        private static PortableRuntimeV2H1PreparedGeometry MakeSingleTriangleGeometry(
            Vector2[] uvs,
            Vector4[] rects,
            Vector4[] wraps)
        {
            Vector3[] vertices = { Vector3.zero, Vector3.right, Vector3.up };
            return new PortableRuntimeV2H1PreparedGeometry
            {
                Vertices = vertices,
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = uvs,
                AtlasRects = rects,
                WrapModes = wraps,
                Indices = new[] { 0, 1, 2 },
                TriangleCoverage = new[]
                {
                    new PortableRuntimeV2H1TriangleCoverage
                    {
                        SourceTriangleIdentity = "test-triangle",
                        SourceVisualUnitId = "test-unit",
                        SourceSubmeshIndex = 0,
                        SourceTriangleOrdinal = 0,
                        BindingStableIdentity = "test-binding",
                    },
                },
                LocalBounds = PortableRuntimeV2Bounds.FromPoints(vertices),
                GeometryIdentity = "test-geometry",
            };
        }

        private static Vector4 RepeatMode()
        {
            return new Vector4(1f, 0f, 0f, 0f);
        }

        private static Color32[] RenderFixture(Mesh mesh, Material material)
        {
            GameObject cameraObject = new GameObject("DR4C-AtlasUv-Camera")
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            GameObject lightObject = new GameObject("DR4C-AtlasUv-Light")
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            GameObject meshObject = new GameObject("DR4C-AtlasUv-Mesh")
            {
                hideFlags = HideFlags.HideAndDontSave,
                layer = 31,
            };
            Camera camera = cameraObject.AddComponent<Camera>();
            Light light = lightObject.AddComponent<Light>();
            MeshFilter filter = meshObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
            RenderTexture target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32)
            {
                hideFlags = HideFlags.HideAndDontSave,
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };
            Texture2D output = new Texture2D(64, 64, TextureFormat.RGBA32, false, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.orthographicSize = 2.2f;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.transform.position = new Vector3(0f, 0f, 4f);
                camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                camera.cullingMask = 1 << 31;
                camera.targetTexture = target;
                light.type = LightType.Directional;
                light.color = Color.white;
                light.intensity = 1f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(25f, -35f, 0f);
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                UnityEngine.Rendering.AmbientMode ambientMode = RenderSettings.ambientMode;
                Color ambientLight = RenderSettings.ambientLight;
                float ambientIntensity = RenderSettings.ambientIntensity;
                bool fog = RenderSettings.fog;
                try
                {
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = Color.white;
                    RenderSettings.ambientIntensity = 0.35f;
                    RenderSettings.fog = false;
                    camera.Render();
                    RenderTexture previous = RenderTexture.active;
                    RenderTexture.active = target;
                    output.ReadPixels(new Rect(0f, 0f, 64f, 64f), 0, 0, false);
                    output.Apply(false, false);
                    RenderTexture.active = previous;
                    return output.GetPixels32();
                }
                finally
                {
                    RenderSettings.ambientMode = ambientMode;
                    RenderSettings.ambientLight = ambientLight;
                    RenderSettings.ambientIntensity = ambientIntensity;
                    RenderSettings.fog = fog;
                }
            }
            finally
            {
                camera.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(output);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(meshObject);
                UnityEngine.Object.DestroyImmediate(lightObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static string ReadSource(string relativePath)
        {
            return File.ReadAllText(Path.Combine(Application.dataPath, "..", relativePath));
        }
    }
}
#endif
