using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2StageDContractTests
    {
        [Test]
        public void AtlasPackingIsDeterministicAndBounded()
        {
            List<PortableRuntimeV2StageDSourcePixels> sources = new List<PortableRuntimeV2StageDSourcePixels>
            {
                MakeSource(10, 3, 4, 4, new Color32(220, 40, 30, 255)),
                MakeSource(11, 7, 4, 4, new Color32(30, 80, 220, 255)),
            };
            PortableRuntimeV2StageDAtlasSettings settings = MakeSettings(64, 2);

            PortableRuntimeV2StageDAtlasBuildData first = BuildAtlas(sources, settings);
            PortableRuntimeV2StageDAtlasBuildData second = BuildAtlas(sources, settings);

            Assert.AreEqual(first.Manifest.CanonicalAtlasHash, second.Manifest.CanonicalAtlasHash);
            Assert.AreEqual(first.Manifest.AtlasIdentity, second.Manifest.AtlasIdentity);
            Assert.AreEqual(first.Manifest.Width, second.Manifest.Width);
            Assert.LessOrEqual(first.Manifest.Width, settings.MaxAtlasDimension);
            Assert.AreEqual(first.Manifest.Entries.Length, 2);
            Assert.AreEqual(first.Manifest.SourceTextureCount, first.Manifest.Entries.Length);
            Assert.AreEqual(first.Manifest.MipCount, first.MipPixels.Length);
            CollectionAssert.AreEqual(first.MipWidths, second.MipWidths);
            CollectionAssert.AreEqual(first.MipHeights, second.MipHeights);
            CollectionAssert.AreEqual(first.MipPixels[0], second.MipPixels[0]);

            for (int i = 0; i < first.Manifest.Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry entry = first.Manifest.Entries[i];
                Assert.IsTrue(entry.IsValid(first.Manifest.Width, first.Manifest.Height));
                for (int j = i + 1; j < first.Manifest.Entries.Length; j++)
                {
                    PortableRuntimeV2StageDAtlasEntry other = first.Manifest.Entries[j];
                    Assert.IsFalse(Overlaps(entry, other));
                }
            }

            string error;
            Assert.IsTrue(PortableRuntimeV2StageDAtlasPacker.Validate(
                first.Manifest,
                first.MipPixels,
                first.MipWidths,
                first.MipHeights,
                out error), error);
        }

        [Test]
        public void AtlasDeduplicatesIdenticalEffectiveSourceIdentity()
        {
            PortableRuntimeV2StageDSourcePixels source = MakeSource(
                20,
                4,
                4,
                4,
                new Color32(90, 120, 160, 255));
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source, source },
                MakeSettings(32, 2));

            Assert.AreEqual(1, build.Sources.Count);
            Assert.AreEqual(1, build.Manifest.Entries.Length);
            Assert.AreEqual(source.Identity, build.Manifest.Entries[0].Source);
        }

        [Test]
        public void AtlasDilationCopiesDistinctContentEdgesIntoGutters()
        {
            PortableRuntimeV2StageDSourcePixels source = MakeSource(
                30,
                5,
                2,
                2,
                new[]
                {
                    new Color32(255, 0, 0, 255), new Color32(0, 255, 0, 255),
                    new Color32(0, 0, 255, 255), new Color32(255, 255, 255, 255),
                });
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2StageDAtlasEntry entry = build.Manifest.Entries[0];
            Color32[] pixels = build.MipPixels[0];
            int dimension = build.MipWidths[0];

            AssertColor(new Color32(255, 0, 0, 255), pixels[entry.PaddedY * dimension + entry.PaddedX]);
            AssertColor(
                new Color32(0, 255, 0, 255),
                pixels[entry.PaddedY * dimension + entry.PaddedX + entry.PaddedWidth - 1]);
            AssertColor(
                new Color32(0, 0, 255, 255),
                pixels[(entry.PaddedY + entry.PaddedHeight - 1) * dimension + entry.PaddedX]);
            AssertColor(
                new Color32(255, 255, 255, 255),
                pixels[(entry.PaddedY + entry.PaddedHeight - 1) * dimension + entry.PaddedX + entry.PaddedWidth - 1]);
        }

        [Test]
        public void AtlasMipRedilationPreservesDistinctSourceEdges()
        {
            Color32 red = new Color32(255, 0, 0, 255);
            Color32 blue = new Color32(0, 0, 255, 255);
            Color32[] pixels = new Color32[16];
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                    pixels[y * 4 + x] = x < 2 ? red : blue;
            }
            PortableRuntimeV2StageDSourcePixels source = MakeSource(31, 5, 4, 4, pixels);
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2StageDAtlasEntry entry = build.Manifest.Entries[0];
            int mip = 1;
            int dimension = build.MipWidths[mip];
            int leftGutterX = entry.PaddedX >> mip;
            int rightGutterX = (entry.PaddedX + entry.PaddedWidth - 1) >> mip;
            int sampleY = entry.PaddedY >> mip;

            AssertColor(red, build.MipPixels[mip][sampleY * dimension + leftGutterX]);
            AssertColor(blue, build.MipPixels[mip][sampleY * dimension + rightGutterX]);
        }

        [Test]
        public void AtlasRepeatDilationWrapsBaseAndMipGutters()
        {
            Color32[] pixels = new Color32[16];
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                    pixels[y * 4 + x] = new Color32(
                        (byte)(10 + x * 40),
                        (byte)(20 + y * 40),
                        0,
                        255);
            }

            PortableRuntimeV2StageDSourcePixels source = MakeSource(32, 5, 4, 4, pixels);
            source.SourceWrapMode = TextureWrapMode.Repeat;
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2StageDAtlasEntry entry = build.Manifest.Entries[0];

            int baseDimension = build.MipWidths[0];
            int baseRow = entry.ContentY + 1;
            Color32[] basePixels = build.MipPixels[0];
            AssertColor(
                pixels[1 * source.Width + source.Width - 1],
                basePixels[baseRow * baseDimension + entry.ContentX - 1]);
            AssertColor(
                pixels[1 * source.Width],
                basePixels[baseRow * baseDimension + entry.ContentX + entry.ContentWidth]);
            int baseColumn = entry.ContentX + 1;
            AssertColor(
                pixels[(source.Height - 1) * source.Width + 1],
                basePixels[(entry.ContentY - 1) * baseDimension + baseColumn]);
            AssertColor(
                pixels[1],
                basePixels[(entry.ContentY + entry.ContentHeight) * baseDimension + baseColumn]);
            AssertColor(
                pixels[(source.Height - 1) * source.Width + source.Width - 1],
                basePixels[(entry.ContentY - 1) * baseDimension + entry.ContentX - 1]);

            Assert.Greater(build.Manifest.MipCount, 1);
            int mip = 1;
            int mipDimension = build.MipWidths[mip];
            int contentX = entry.ContentX >> mip;
            int contentY = entry.ContentY >> mip;
            int contentWidth = Math.Max(1, entry.ContentWidth >> mip);
            int contentHeight = Math.Max(1, entry.ContentHeight >> mip);
            Color32[] mipPixels = build.MipPixels[mip];
            AssertColor(
                mipPixels[contentY * mipDimension + contentX + contentWidth - 1],
                mipPixels[contentY * mipDimension + contentX - 1]);
            AssertColor(
                mipPixels[contentY * mipDimension + contentX],
                mipPixels[contentY * mipDimension + contentX + contentWidth]);
            AssertColor(
                mipPixels[(contentY + contentHeight - 1) * mipDimension + contentX],
                mipPixels[(contentY - 1) * mipDimension + contentX]);
            AssertColor(
                mipPixels[contentY * mipDimension + contentX],
                mipPixels[(contentY + contentHeight) * mipDimension + contentX]);

            ulong repeatIdentity = build.Manifest.CanonicalAtlasHash;
            build.Manifest.Entries[0].SourceWrapMode = TextureWrapMode.Clamp;
            Assert.AreNotEqual(
                repeatIdentity,
                PortableRuntimeV2StageDHash.ComputeAtlasHash(build.Manifest));
        }

        [Test]
        public void AtlasValidationRejectsOverlappingPaddedRectangles()
        {
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels>
                {
                    MakeSource(40, 1, 4, 4, new Color32(220, 40, 30, 255)),
                    MakeSource(41, 1, 4, 4, new Color32(30, 80, 220, 255)),
                },
                MakeSettings(64, 2));
            build.Manifest.Entries[1].PaddedX = build.Manifest.Entries[0].PaddedX;

            string error;
            Assert.IsFalse(PortableRuntimeV2StageDAtlasPacker.Validate(
                build.Manifest,
                build.MipPixels,
                build.MipWidths,
                build.MipHeights,
                out error));
            StringAssert.Contains("overlap", error);
        }

        [Test]
        public void AtlasValidationRejectsOutOfRangeEntry()
        {
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels>
                {
                    MakeSource(42, 1, 4, 4, new Color32(220, 40, 30, 255)),
                },
                MakeSettings(32, 2));
            build.Manifest.Entries[0].PaddedX = build.Manifest.Width;

            string error;
            Assert.IsFalse(PortableRuntimeV2StageDAtlasPacker.Validate(
                build.Manifest,
                build.MipPixels,
                build.MipWidths,
                build.MipHeights,
                out error));
            StringAssert.Contains("out-of-range", error);
        }

        [Test]
        public void AtlasValidationRejectsInvalidMipMetadata()
        {
            PortableRuntimeV2StageDAtlasBuildData build = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels>
                {
                    MakeSource(43, 1, 4, 4, new Color32(220, 40, 30, 255)),
                },
                MakeSettings(32, 2));
            build.MipWidths[0] = build.MipWidths[0] - 1;

            string error;
            Assert.IsFalse(PortableRuntimeV2StageDAtlasPacker.Validate(
                build.Manifest,
                build.MipPixels,
                build.MipWidths,
                build.MipHeights,
                out error));
            StringAssert.Contains("mip", error);
        }

        [Test]
        public void OpaqueSourceClassificationRejectsUnsupportedClasses()
        {
            Color32[] opaque =
            {
                new Color32(10, 20, 30, 255),
                new Color32(40, 50, 60, 255),
                new Color32(70, 80, 90, 255),
                new Color32(100, 110, 120, 255),
            };
            string reason;
            Assert.IsTrue(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 1, false, false, false, false, 3, out reason), reason);

            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                new[] { new Color32(10, 20, 30, 254) }, 1, 1, 1, false, false, false, false, 1, out reason));
            StringAssert.Contains("alpha", reason);
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 2, false, false, false, false, 3, out reason));
            StringAssert.Contains("Animated", reason);
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 1, true, false, false, false, 3, out reason));
            StringAssert.Contains("Window", reason);
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 1, false, true, false, false, 3, out reason));
            StringAssert.Contains("Spectral", reason);
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 1, false, false, false, true, 3, out reason));
            StringAssert.Contains("Custom", reason);

            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                null, 2, 2, 1, false, false, false, false, 3, out reason));
            StringAssert.Contains("missing", reason);
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.TryClassifyOpaque(
                opaque, 2, 2, 1, false, false, false, false, 0, out reason));
            StringAssert.Contains("mip", reason);
        }

        [Test]
        public void V2ShaderBindsExactlyOneAtlasTexture()
        {
            Shader shader = Shader.Find(PortableRuntimeV2StageDPageManifest.ShaderName);
            Assert.IsNotNull(shader, "Stage D V2 opaque atlas shader must resolve.");

            Material material = null;
            Texture2D texture = null;
            try
            {
                material = new Material(shader);
                texture = new Texture2D(2, 2, TextureFormat.ARGB32, false, false);
                material.SetTexture("_AtlasTex", texture);
                Assert.AreSame(texture, material.GetTexture("_AtlasTex"));
                Assert.AreEqual("PortableRuntimeV2/OpaqueAtlas", material.shader.name);
            }
            finally
            {
                if (material != null) UnityEngine.Object.DestroyImmediate(material);
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void UVRemapSplitsSharedVerticesAcrossAtlasEntries()
        {
            PortableRuntimeV2StageDSourcePixels firstSource = MakeSource(
                50, 1, 4, 4, new Color32(220, 40, 30, 255));
            PortableRuntimeV2StageDSourcePixels secondSource = MakeSource(
                51, 1, 4, 4, new Color32(30, 80, 220, 255));
            PortableRuntimeV2StageDAtlasBuildData atlas = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { firstSource, secondSource },
                MakeSettings(64, 2));

            PortableRuntimeV2MaterialIdentity firstMaterial = MakeMaterial(0, firstSource);
            PortableRuntimeV2MaterialIdentity secondMaterial = MakeMaterial(1, secondSource);
            PortableRuntimeV2IndexedGeometry geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f),
                    new Vector3(1f, 1f, 0f), new Vector3(0f, 1f, 0f),
                },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[]
                {
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 1f), new Vector2(0f, 1f),
                },
                Indices = new[] { 0, 1, 2, 0, 2, 3 },
            };
            PortableRuntimeV2TriangleCoverage[] coverage = new[]
            {
                new PortableRuntimeV2TriangleCoverage
                {
                    SourceTriangleOrdinal = 0,
                    SourceSubmeshIndex = 0,
                    OutputIndexStart = 0,
                    OutputIndexCount = 3,
                    Material = firstMaterial,
                },
                new PortableRuntimeV2TriangleCoverage
                {
                    SourceTriangleOrdinal = 1,
                    SourceSubmeshIndex = 1,
                    OutputIndexStart = 3,
                    OutputIndexCount = 3,
                    Material = secondMaterial,
                },
            };

            PortableRuntimeV2StageDIndexedGeometry remapped;
            PortableRuntimeV2StageDTriangleMapping[] mappings;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDRemapper.TryRemap(
                geometry,
                coverage,
                atlas.Manifest,
                out remapped,
                out mappings,
                out error), error);
            Assert.AreEqual(geometry.Indices.Length, remapped.Indices.Length);
            Assert.Greater(remapped.Vertices.Length, geometry.Vertices.Length);
            Assert.AreEqual(2, mappings.Length);
            Assert.AreNotEqual(mappings[0].AtlasEntryIndex, mappings[1].AtlasEntryIndex);
            for (int i = 0; i < remapped.UVs.Length; i++)
            {
                Assert.GreaterOrEqual(remapped.UVs[i].x, 0f);
                Assert.LessOrEqual(remapped.UVs[i].x, 1f);
                Assert.GreaterOrEqual(remapped.UVs[i].y, 0f);
                Assert.LessOrEqual(remapped.UVs[i].y, 1f);
            }
        }

        [Test]
        public void UVRemapRejectsRepeatOutsideUnitRange()
        {
            PortableRuntimeV2StageDSourcePixels source = MakeSource(
                60, 1, 4, 4, new Color32(220, 40, 30, 255));
            PortableRuntimeV2StageDAtlasBuildData atlas = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2IndexedGeometry geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    Vector3.zero, Vector3.right, Vector3.up,
                },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[]
                {
                    new Vector2(0f, 0f), new Vector2(1.2f, 0f), new Vector2(0f, 1f),
                },
                Indices = new[] { 0, 1, 2 },
            };
            PortableRuntimeV2TriangleCoverage[] coverage = new[]
            {
                new PortableRuntimeV2TriangleCoverage
                {
                    SourceTriangleOrdinal = 0,
                    SourceSubmeshIndex = 0,
                    OutputIndexStart = 0,
                    OutputIndexCount = 3,
                    Material = MakeMaterial(0, source),
                },
            };

            PortableRuntimeV2StageDIndexedGeometry remapped;
            PortableRuntimeV2StageDTriangleMapping[] mappings;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDRemapper.TryRemap(
                geometry,
                coverage,
                atlas.Manifest,
                out remapped,
                out mappings,
                out error));
            StringAssert.Contains("repeat/wrap", error);
        }

        [Test]
        public void UVRemapRejectsMissingAtlasEntry()
        {
            PortableRuntimeV2StageDSourcePixels source = MakeSource(
                61, 1, 4, 4, new Color32(220, 40, 30, 255));
            PortableRuntimeV2StageDAtlasBuildData atlas = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2IndexedGeometry geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[] { Vector2.zero, Vector2.right, Vector2.up },
                Indices = new[] { 0, 1, 2 },
            };
            PortableRuntimeV2TriangleCoverage[] coverage = new[]
            {
                new PortableRuntimeV2TriangleCoverage
                {
                    SourceTriangleOrdinal = 0,
                    SourceSubmeshIndex = 0,
                    OutputIndexStart = 0,
                    OutputIndexCount = 3,
                    Material = new PortableRuntimeV2MaterialIdentity
                    {
                        SubmeshIndex = 0,
                        TextureArchive = source.Identity.TextureArchive + 1,
                        TextureRecord = source.Identity.TextureRecord,
                        Frame = source.Identity.Frame,
                    },
                },
            };

            PortableRuntimeV2StageDIndexedGeometry remapped;
            PortableRuntimeV2StageDTriangleMapping[] mappings;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDRemapper.TryRemap(
                geometry,
                coverage,
                atlas.Manifest,
                out remapped,
                out mappings,
                out error));
            StringAssert.Contains("no atlas entry", error);
        }

        [Test]
        public void UVRemapPreservesRepeatAtUnitBoundary()
        {
            PortableRuntimeV2StageDSourcePixels source = MakeSource(
                62, 1, 4, 4, new Color32(220, 40, 30, 255));
            PortableRuntimeV2StageDAtlasBuildData atlas = BuildAtlas(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                MakeSettings(32, 2));
            PortableRuntimeV2IndexedGeometry geometry = new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[] { new Vector2(1f, 0f), Vector2.right, Vector2.up },
                Indices = new[] { 0, 1, 2 },
            };
            PortableRuntimeV2TriangleCoverage[] coverage = new[]
            {
                new PortableRuntimeV2TriangleCoverage
                {
                    SourceTriangleOrdinal = 0,
                    SourceSubmeshIndex = 0,
                    OutputIndexStart = 0,
                    OutputIndexCount = 3,
                    Material = MakeMaterial(0, source),
                },
            };

            PortableRuntimeV2StageDIndexedGeometry remapped;
            PortableRuntimeV2StageDTriangleMapping[] mappings;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDRemapper.TryRemap(
                geometry,
                coverage,
                atlas.Manifest,
                TextureWrapMode.Repeat,
                out remapped,
                out mappings,
                out error), error);
            PortableRuntimeV2StageDAtlasEntry entry = atlas.Manifest.Entries[0];
            Assert.AreEqual(entry.NormalizedSamplingRect.x, remapped.UVs[0].x, 0.000001f);
            Assert.AreEqual(entry.NormalizedSamplingRect.y, remapped.UVs[0].y, 0.000001f);
        }

        [Test]
        public void UnitRangeCheckRejectsNonFiniteAndRepeatUVs()
        {
            Assert.IsTrue(PortableRuntimeV2StageDSourceClassification.IsUnitRange(Vector2.zero));
            Assert.IsTrue(PortableRuntimeV2StageDSourceClassification.IsUnitRange(Vector2.one));
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.IsUnitRange(new Vector2(1.01f, 0f)));
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.IsUnitRange(new Vector2(float.NaN, 0f)));
            Assert.IsFalse(PortableRuntimeV2StageDSourceClassification.IsUnitRange(new Vector2(float.PositiveInfinity, 0f)));
        }

        private static PortableRuntimeV2StageDAtlasBuildData BuildAtlas(
            IList<PortableRuntimeV2StageDSourcePixels> sources,
            PortableRuntimeV2StageDAtlasSettings settings)
        {
            PortableRuntimeV2StageDAtlasBuildData build;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDAtlasPacker.TryBuild(sources, settings, out build, out error), error);
            Assert.IsNotNull(build);
            return build;
        }

        private static PortableRuntimeV2StageDAtlasSettings MakeSettings(int maxDimension, int gutter)
        {
            return new PortableRuntimeV2StageDAtlasSettings
            {
                MaxAtlasDimension = maxDimension,
                Gutter = gutter,
                FilterMode = FilterMode.Point,
                IsSrgb = true,
            };
        }

        private static PortableRuntimeV2StageDSourcePixels MakeSource(
            int archive,
            int record,
            int width,
            int height,
            Color32 color)
        {
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            return MakeSource(archive, record, width, height, pixels);
        }

        private static PortableRuntimeV2StageDSourcePixels MakeSource(
            int archive,
            int record,
            int width,
            int height,
            Color32[] pixels)
        {
            return new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = archive,
                    TextureRecord = record,
                    Frame = 0,
                    EffectiveVariantHash = (ulong)(archive * 1000 + record + 1),
                },
                Width = width,
                Height = height,
                Pixels = pixels,
                SourceFilterMode = FilterMode.Point,
                SourceWrapMode = TextureWrapMode.Clamp,
                SourceMipCount = MipCount(width, height),
                IsSrgb = true,
                VariantDescription = "contract-test",
            };
        }

        private static int MipCount(int width, int height)
        {
            int count = 1;
            int dimension = Math.Max(width, height);
            while (dimension > 1)
            {
                dimension = Math.Max(1, dimension / 2);
                count++;
            }
            return count;
        }

        private static PortableRuntimeV2MaterialIdentity MakeMaterial(
            int submesh,
            PortableRuntimeV2StageDSourcePixels source)
        {
            return new PortableRuntimeV2MaterialIdentity
            {
                SubmeshIndex = submesh,
                TextureArchive = source.Identity.TextureArchive,
                TextureRecord = source.Identity.TextureRecord,
                Frame = source.Identity.Frame,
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

        private static void AssertColor(Color32 expected, Color32 actual)
        {
            Assert.AreEqual(expected.r, actual.r);
            Assert.AreEqual(expected.g, actual.g);
            Assert.AreEqual(expected.b, actual.b);
            Assert.AreEqual(expected.a, actual.a);
        }
    }
}
