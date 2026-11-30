#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2StageDRepeatProofContractTests
    {
        [Test]
        public void RepeatMathUsesFloorBasedNegativeAndIntegerSemantics()
        {
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(-0.25f), Is.EqualTo(0.75f).Within(0.000001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(-1.0f), Is.EqualTo(0f).Within(0.000001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(-1.0001f), Is.EqualTo(0.9999f).Within(0.00001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(-0.9999f), Is.EqualTo(0.0001f).Within(0.00001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(0f), Is.EqualTo(0f).Within(0.000001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(1f), Is.EqualTo(0f).Within(0.000001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(0.9999f), Is.EqualTo(0.9999f).Within(0.00001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(1.0001f), Is.EqualTo(0.0001f).Within(0.00001f));
            Assert.That(PortableRuntimeV2StageDRepeatMath.Repeat(2f), Is.EqualTo(0f).Within(0.000001f));
        }

        [Test]
        public void RepeatAndClampRemainDistinct()
        {
            Vector2 raw = new Vector2(-0.25f, 1.25f);
            Vector2 repeat = PortableRuntimeV2StageDRepeatMath.Apply(raw, TextureWrapMode.Repeat);
            Vector2 clamp = PortableRuntimeV2StageDRepeatMath.Apply(raw, TextureWrapMode.Clamp);

            Assert.That(repeat.x, Is.EqualTo(0.75f).Within(0.000001f));
            Assert.That(repeat.y, Is.EqualTo(0.25f).Within(0.000001f));
            Assert.That(clamp.x, Is.EqualTo(0f).Within(0.000001f));
            Assert.That(clamp.y, Is.EqualTo(1f).Within(0.000001f));
        }

        [Test]
        public void RepeatRepresentationPreservesRawUvAndEntryMetadata()
        {
            PortableRuntimeV2IndexedGeometry source = MakeTriangleGeometry(
                new Vector2(-2.25f, -1.125f),
                new Vector2(2.25f, -1.125f),
                new Vector2(0.5f, 0f));
            Rect rect = new Rect(0.125f, 0.25f, 0.0625f, 0.125f);
            PortableRuntimeV2StageDRepeatVertexData result;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                source,
                new[] { 0 },
                new[] { rect },
                new[] { TextureWrapMode.Repeat },
                out result,
                out error), error);

            Assert.AreEqual(source.UVs.Length, result.RawUVs.Length);
            CollectionAssert.AreEqual(source.UVs, result.RawUVs);
            Assert.AreEqual(rect.x, result.AtlasRects[0].x, 0.000001f);
            Assert.AreEqual(rect.y, result.AtlasRects[0].y, 0.000001f);
            Assert.AreEqual(1f, result.WrapModes[0].x, 0.000001f);
            Assert.AreEqual(
                PortableRuntimeV2StageDRepeatMath.MapToAtlas(source.UVs[0], rect, TextureWrapMode.Repeat),
                new Vector2(
                    rect.x + PortableRuntimeV2StageDRepeatMath.Repeat(source.UVs[0].x) * rect.width,
                    rect.y + PortableRuntimeV2StageDRepeatMath.Repeat(source.UVs[0].y) * rect.height));
        }

        [Test]
        public void RepeatRepresentationSplitsSharedVerticesByAtlasEntry()
        {
            PortableRuntimeV2IndexedGeometry source = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    Vector3.zero, Vector3.right, Vector3.up, new Vector3(1f, 1f, 0f),
                },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[]
                {
                    Vector2.zero, Vector2.right, Vector2.up, Vector2.one,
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
                    new Rect(0f, 0f, 0.25f, 0.25f),
                    new Rect(0.5f, 0.5f, 0.25f, 0.25f),
                },
                new[] { TextureWrapMode.Repeat, TextureWrapMode.Repeat },
                out result,
                out error), error);

            Assert.AreEqual(source.Indices.Length, result.Indices.Length);
            Assert.Greater(result.Vertices.Length, source.Vertices.Length);
            Assert.AreEqual(result.Vertices.Length, result.SourceVertexIndices.Length);
            Assert.AreEqual(result.Vertices.Length, result.AtlasEntryIndices.Length);
            bool foundSharedSplit = false;
            for (int i = 0; i < result.Vertices.Length; i++)
            {
                for (int j = i + 1; j < result.Vertices.Length; j++)
                {
                    if (result.SourceVertexIndices[i] == result.SourceVertexIndices[j] &&
                        result.AtlasEntryIndices[i] != result.AtlasEntryIndices[j])
                        foundSharedSplit = true;
                }
            }
            Assert.IsTrue(foundSharedSplit);
        }

        [Test]
        public void RepeatRepresentationPreservesPlacementNormalsAndTriangleCoverage()
        {
            PortableRuntimeV2IndexedGeometry source = MakeTriangleGeometry(
                new Vector2(-1f, -2f),
                new Vector2(0f, 0f),
                new Vector2(1f, 2f));
            source.Vertices[0] = new Vector3(2f, 3f, 4f);
            source.Normals[1] = new Vector3(0.2f, 0.3f, 0.9f).normalized;
            PortableRuntimeV2StageDRepeatVertexData result;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                source,
                new[] { 0 },
                new[] { new Rect(0.25f, 0.25f, 0.125f, 0.25f) },
                new[] { TextureWrapMode.Repeat },
                out result,
                out error), error);

            Assert.AreEqual(source.Indices.Length, result.Indices.Length);
            for (int i = 0; i < result.Indices.Length; i++)
            {
                int outputIndex = result.Indices[i];
                int sourceIndex = source.Indices[i];
                Assert.AreEqual(source.Vertices[sourceIndex], result.Vertices[outputIndex]);
                Assert.AreEqual(source.Normals[sourceIndex], result.Normals[outputIndex]);
                Assert.AreEqual(source.UVs[sourceIndex], result.RawUVs[outputIndex]);
            }
        }

        [Test]
        public void AtlasGradientScalesRawUnwrappedGradientByContentRect()
        {
            Rect rect = new Rect(0.25f, 0.5f, 0.125f, 0.0625f);
            Vector2 raw = new Vector2(-3.5f, 2.25f);
            Vector2 scaled = PortableRuntimeV2StageDRepeatMath.ScaleGradient(raw, rect);
            Assert.AreEqual(-0.4375f, scaled.x, 0.000001f);
            Assert.AreEqual(0.140625f, scaled.y, 0.000001f);
            Assert.AreEqual(0.5f, PortableRuntimeV2StageDRepeatMath.Repeat(raw.x), 0.000001f);
            Assert.AreEqual(0.25f, PortableRuntimeV2StageDRepeatMath.Repeat(raw.y), 0.000001f);
        }

        [Test]
        public void AtlasProofKeepsAtlasClampAndBaseRectsDisjoint()
        {
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels>
                {
                    MakeSource(70, 2, 8, 8, new Color32(220, 40, 30, 255), TextureWrapMode.Repeat),
                    MakeSource(71, 3, 16, 4, new Color32(30, 80, 220, 255), TextureWrapMode.Repeat),
                },
                64,
                4);

            Assert.AreEqual(TextureWrapMode.Clamp, build.Manifest.WrapMode);
            Assert.AreEqual(2, build.Manifest.Entries.Length);
            for (int i = 0; i < build.Manifest.Entries.Length; i++)
            {
                Assert.IsTrue(build.Manifest.Entries[i].IsValid(build.Manifest.Width, build.Manifest.Height));
                for (int j = i + 1; j < build.Manifest.Entries.Length; j++)
                    Assert.IsFalse(Overlaps(build.Manifest.Entries[i], build.Manifest.Entries[j]));
            }
        }

[Test]
        public void AtlasMipDataExistsForEveryGeneratedLevel()
        {
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels>
                {
                    MakeSource(72, 4, 8, 8, new Color32(100, 120, 160, 255), TextureWrapMode.Repeat),
                },
                64,
                4);

            Assert.AreEqual(4, build.Manifest.MipCount, "The page mip chain must stop at the source mip limit.");
            Assert.GreaterOrEqual(build.Manifest.GutterSafeMipCount, build.Manifest.MipCount);
            Assert.AreEqual(build.Manifest.MipCount, build.MipPixels.Length);
            for (int mip = 0; mip < build.Manifest.MipCount; mip++)
            {
                Assert.IsNotNull(build.MipPixels[mip]);
                Assert.AreEqual(build.MipWidths[mip] * build.MipHeights[mip], build.MipPixels[mip].Length);
            }
        }

        [Test]
        public void RepeatRepresentationRejectsUnsupportedWrapAndInvalidRect()
        {
            PortableRuntimeV2IndexedGeometry source = MakeTriangleGeometry(Vector2.zero, Vector2.one, Vector2.up);
            PortableRuntimeV2StageDRepeatVertexData result;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                source,
                new[] { 0 },
                new[] { new Rect(0f, 0f, 1f, 1f) },
                new[] { TextureWrapMode.Mirror },
                out result,
                out error));
            StringAssert.Contains("unsupported wrap", error);

            Assert.IsFalse(PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                source,
                new[] { 0 },
                new[] { new Rect(-0.1f, 0f, 1f, 1f) },
                new[] { TextureWrapMode.Repeat },
                out result,
                out error));
            StringAssert.Contains("invalid atlas rect", error);
        }

        [Test]
        public void ShaderSourceUsesRawDerivativesBeforeLocalPeriodicMapping()
        {
            string shaderPath = Path.Combine(Application.dataPath, "Shaders/PortableRuntimeV2OpaqueAtlas.shader");
            Assert.IsTrue(File.Exists(shaderPath), "Stage D proof shader source is missing.");
            string source = File.ReadAllText(shaderPath);
            int dx = source.IndexOf("ddx(input.rawUV)");
            int dy = source.IndexOf("ddy(input.rawUV)");
            int floor = source.IndexOf("floor(input.rawUV)");
            int gradSample = source.IndexOf("tex2Dgrad");
            Assert.GreaterOrEqual(dx, 0);
            Assert.GreaterOrEqual(dy, 0);
            Assert.Greater(floor, Math.Min(dx, dy));
            Assert.Greater(gradSample, floor);
            StringAssert.Contains("#pragma target 3.5", source);
            StringAssert.Contains("#pragma only_renderers d3d11 gles3", source);
        }

        private static PortableRuntimeV2StageDAtlasBuildData BuildAtlas(
            List<PortableRuntimeV2StageDSourcePixels> sources,
            int dimension,
            int gutter)
        {
            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDAtlasPacker.TryBuild(
                sources,
                new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = dimension,
                    Gutter = gutter,
                    FilterMode = FilterMode.Point,
                    IsSrgb = true,
                },
                out build,
                out error), error);
            return build;
        }

        private static PortableRuntimeV2StageDSourcePixels MakeSource(
            int archive,
            int record,
            int width,
            int height,
            Color32 color,
            TextureWrapMode wrapMode)
        {
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            return new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = archive,
                    TextureRecord = record,
                    Frame = 0,
                    EffectiveVariantHash = (ulong)(archive * 397 + record + 1),
                },
                Width = width,
                Height = height,
                Pixels = pixels,
                SourceFilterMode = FilterMode.Point,
                SourceWrapMode = wrapMode,
                SourceMipCount = 4,
                IsSrgb = true,
                VariantDescription = "test source",
            };
        }

        private static PortableRuntimeV2IndexedGeometry MakeTriangleGeometry(
            Vector2 uv0,
            Vector2 uv1,
            Vector2 uv2)
        {
            return new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[] { uv0, uv1, uv2 },
                Indices = new[] { 0, 1, 2 },
            };
        }

        private static bool Overlaps(
            PortableRuntimeV2StageDAtlasEntry left,
            PortableRuntimeV2StageDAtlasEntry right)
        {
            return left.PaddedX < right.PaddedX + right.PaddedWidth &&
                left.PaddedX + left.PaddedWidth > right.PaddedX &&
                left.PaddedY < right.PaddedY + right.PaddedHeight &&
                left.PaddedY + left.PaddedHeight > right.PaddedY;
        }
    }
}
#endif
