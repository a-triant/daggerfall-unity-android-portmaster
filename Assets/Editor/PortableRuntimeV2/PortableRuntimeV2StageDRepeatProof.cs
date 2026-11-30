#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Editor-proof math for the proposed local Repeat representation. This is
    /// intentionally separate from the live Stage D remapper, which continues
    /// to reject out-of-range UVs until this proof is accepted.
    /// </summary>
    public static class PortableRuntimeV2StageDRepeatMath
    {
        public static float Repeat(float value)
        {
            return value - Mathf.Floor(value);
        }

        public static Vector2 Repeat(Vector2 value)
        {
            return new Vector2(Repeat(value.x), Repeat(value.y));
        }

        public static Vector2 Apply(Vector2 value, TextureWrapMode wrapMode)
        {
            if (wrapMode == TextureWrapMode.Repeat)
                return Repeat(value);
            if (wrapMode == TextureWrapMode.Clamp)
                return new Vector2(Mathf.Clamp01(value.x), Mathf.Clamp01(value.y));
            throw new ArgumentException("Only Clamp and Repeat are proven for the Stage D proof.", "wrapMode");
        }

        public static Vector2 MapToAtlas(Vector2 value, Rect contentRect, TextureWrapMode wrapMode)
        {
            Vector2 local = Apply(value, wrapMode);
            return new Vector2(
                contentRect.x + local.x * contentRect.width,
                contentRect.y + local.y * contentRect.height);
        }

        public static Vector2 ScaleGradient(Vector2 rawGradient, Rect contentRect)
        {
            return new Vector2(
                rawGradient.x * contentRect.width,
                rawGradient.y * contentRect.height);
        }
    }

    public struct PortableRuntimeV2StageDRepeatVertexKey : IEquatable<PortableRuntimeV2StageDRepeatVertexKey>
    {
        public int SourceVertexIndex;
        public int AtlasEntryIndex;

        public bool Equals(PortableRuntimeV2StageDRepeatVertexKey other)
        {
            return SourceVertexIndex == other.SourceVertexIndex &&
                AtlasEntryIndex == other.AtlasEntryIndex;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2StageDRepeatVertexKey &&
                Equals((PortableRuntimeV2StageDRepeatVertexKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (SourceVertexIndex * 397) ^ AtlasEntryIndex;
            }
        }
    }

    public sealed class PortableRuntimeV2StageDRepeatVertexData
    {
        public Vector3[] Vertices;
        public Vector3[] Normals;
        public Vector2[] RawUVs;
        public Vector4[] AtlasRects;
        public Vector4[] WrapModes;
        public int[] Indices;
        public int[] SourceVertexIndices;
        public int[] AtlasEntryIndices;
    }

    /// <summary>
    /// Builds the proof representation without remapping raw UV values. The
    /// only permitted vertex duplication is the source-vertex plus atlas-entry
    /// identity split required to carry interpolated entry metadata safely.
    /// </summary>
    public static class PortableRuntimeV2StageDRepeatRepresentation
    {
        public static bool TryBuild(
            PortableRuntimeV2IndexedGeometry source,
            int[] atlasEntryPerTriangle,
            Rect[] entryRects,
            TextureWrapMode[] entryWrapModes,
            out PortableRuntimeV2StageDRepeatVertexData result,
            out string error)
        {
            result = null;
            error = null;
            if (source == null || source.Vertices == null || source.Normals == null ||
                source.UVs == null || source.Indices == null)
                return Fail("Repeat proof source geometry is incomplete.", out error);
            if (source.Vertices.Length != source.Normals.Length ||
                source.Vertices.Length != source.UVs.Length)
                return Fail("Repeat proof source vertex arrays are not aligned.", out error);
            if (source.Indices.Length == 0 || source.Indices.Length % 3 != 0)
                return Fail("Repeat proof source indices are not a triangle list.", out error);
            if (atlasEntryPerTriangle == null ||
                atlasEntryPerTriangle.Length != source.Indices.Length / 3)
                return Fail("Repeat proof triangle entry identity is incomplete.", out error);
            if (entryRects == null || entryWrapModes == null ||
                entryRects.Length != entryWrapModes.Length || entryRects.Length == 0)
                return Fail("Repeat proof atlas-entry metadata is incomplete.", out error);

            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> rawUvs = new List<Vector2>();
            List<Vector4> atlasRects = new List<Vector4>();
            List<Vector4> wrapModes = new List<Vector4>();
            List<int> indices = new List<int>(source.Indices.Length);
            List<int> sourceVertexIndices = new List<int>();
            List<int> atlasEntryIndices = new List<int>();
            Dictionary<PortableRuntimeV2StageDRepeatVertexKey, int> lookup =
                new Dictionary<PortableRuntimeV2StageDRepeatVertexKey, int>();

            for (int triangle = 0; triangle < source.Indices.Length / 3; triangle++)
            {
                int entryIndex = atlasEntryPerTriangle[triangle];
                if (entryIndex < 0 || entryIndex >= entryRects.Length)
                    return Fail("Repeat proof triangle references an invalid atlas entry.", out error);
                TextureWrapMode wrapMode = entryWrapModes[entryIndex];
                if (wrapMode != TextureWrapMode.Clamp && wrapMode != TextureWrapMode.Repeat)
                    return Fail("Repeat proof contains an unsupported wrap mode.", out error);
                Rect rect = entryRects[entryIndex];
                if (rect.width <= 0f || rect.height <= 0f || rect.xMin < 0f || rect.yMin < 0f ||
                    rect.xMax > 1f || rect.yMax > 1f)
                    return Fail("Repeat proof contains an invalid atlas rect.", out error);

                for (int corner = 0; corner < 3; corner++)
                {
                    int sourceIndex = source.Indices[triangle * 3 + corner];
                    if (sourceIndex < 0 || sourceIndex >= source.Vertices.Length)
                        return Fail("Repeat proof triangle references an invalid source vertex.", out error);

                    PortableRuntimeV2StageDRepeatVertexKey key = new PortableRuntimeV2StageDRepeatVertexKey
                    {
                        SourceVertexIndex = sourceIndex,
                        AtlasEntryIndex = entryIndex,
                    };
                    int outputIndex;
                    if (!lookup.TryGetValue(key, out outputIndex))
                    {
                        outputIndex = vertices.Count;
                        lookup.Add(key, outputIndex);
                        vertices.Add(source.Vertices[sourceIndex]);
                        normals.Add(source.Normals[sourceIndex]);
                        rawUvs.Add(source.UVs[sourceIndex]);
                        atlasRects.Add(new Vector4(rect.x, rect.y, rect.width, rect.height));
                        wrapModes.Add(new Vector4(wrapMode == TextureWrapMode.Repeat ? 1f : 0f, 0f, 0f, 0f));
                        sourceVertexIndices.Add(sourceIndex);
                        atlasEntryIndices.Add(entryIndex);
                    }
                    indices.Add(outputIndex);
                }
            }

            result = new PortableRuntimeV2StageDRepeatVertexData
            {
                Vertices = vertices.ToArray(),
                Normals = normals.ToArray(),
                RawUVs = rawUvs.ToArray(),
                AtlasRects = atlasRects.ToArray(),
                WrapModes = wrapModes.ToArray(),
                Indices = indices.ToArray(),
                SourceVertexIndices = sourceVertexIndices.ToArray(),
                AtlasEntryIndices = atlasEntryIndices.ToArray(),
            };
            return true;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2StageDRepeatProofResult
    {
        public bool Passed;
        public string Summary;
    }

    /// <summary>
    /// Deterministic, editor-only raster proof for shader-side local Repeat.
    /// It owns only temporary PreviewRenderUtility/Texture2D/Material/Mesh
    /// resources and never creates or changes scene objects.
    /// </summary>
    public static class PortableRuntimeV2StageDRepeatProof
    {
        private const int RasterWidth = 96;
        private const int RasterHeight = 96;
        private const float SeamEpsilon = 0.0001f;

        private struct TextureSpec
        {
            public int Archive;
            public int Record;
            public int Frame;

            public TextureSpec(int archive, int record, int frame)
            {
                Archive = archive;
                Record = record;
                Frame = frame;
            }

            public override string ToString()
            {
                return string.Format("{0}:{1}:{2}", Archive, Record, Frame);
            }
        }

        private struct UvEnvelope
        {
            public string Name;
            public float MinU;
            public float MaxU;
            public float MinV;
            public float MaxV;

            public UvEnvelope(string name, float minU, float maxU, float minV, float maxV)
            {
                Name = name;
                MinU = minU;
                MaxU = maxU;
                MinV = minV;
                MaxV = maxV;
            }
        }

        private struct SampleCase
        {
            public string Name;
            public Vector2 Min;
            public Vector2 Max;
            public bool IntegerBoundary;

            public SampleCase(string name, Vector2 min, Vector2 max, bool integerBoundary)
            {
                Name = name;
                Min = min;
                Max = max;
                IntegerBoundary = integerBoundary;
            }
        }

        private sealed class ImageMetrics
        {
            public long ComparedPixels;
            public long DifferentPixels;
            public long TotalChannelError;
            public int MaximumChannelError;

            public void Add(Color32[] reference, Color32[] candidate)
            {
                if (reference == null || candidate == null || reference.Length != candidate.Length)
                    throw new InvalidOperationException("Repeat proof raster dimensions differ.");
                ComparedPixels += reference.Length;
                for (int i = 0; i < reference.Length; i++)
                {
                    int red = Mathf.Abs(reference[i].r - candidate[i].r);
                    int green = Mathf.Abs(reference[i].g - candidate[i].g);
                    int blue = Mathf.Abs(reference[i].b - candidate[i].b);
                    int alpha = Mathf.Abs(reference[i].a - candidate[i].a);
                    int error = Mathf.Max(Mathf.Max(red, green), Mathf.Max(blue, alpha));
                    if (error != 0)
                        DifferentPixels++;
                    MaximumChannelError = Mathf.Max(MaximumChannelError, error);
                    TotalChannelError += red + green + blue + alpha;
                }
            }

            public void AddSelected(
                Color32[] reference,
                Color32[] candidate,
                SampleCase sample,
                float coverage,
                bool seamOnly,
                int width,
                int height)
            {
                if (reference == null || candidate == null || reference.Length != candidate.Length)
                    throw new InvalidOperationException("Repeat proof selected raster dimensions differ.");
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (!IsSelectedPixel(sample, coverage, x, y, width, height, seamOnly))
                            continue;
                        int index = y * width + x;
                        ComparedPixels++;
                        int red = Mathf.Abs(reference[index].r - candidate[index].r);
                        int green = Mathf.Abs(reference[index].g - candidate[index].g);
                        int blue = Mathf.Abs(reference[index].b - candidate[index].b);
                        int alpha = Mathf.Abs(reference[index].a - candidate[index].a);
                        int error = Mathf.Max(Mathf.Max(red, green), Mathf.Max(blue, alpha));
                        if (error != 0)
                            DifferentPixels++;
                        MaximumChannelError = Mathf.Max(MaximumChannelError, error);
                        TotalChannelError += red + green + blue + alpha;
                    }
                }
            }

            public string Format()
            {
                double mean = ComparedPixels == 0
                    ? 0.0
                    : TotalChannelError / (double)(ComparedPixels * 4L);
                return string.Format(
                    "pixels={0},different={1},maxChannelError={2},meanChannelAbsError={3:0.######}",
                    ComparedPixels,
                    DifferentPixels,
                    MaximumChannelError,
                    mean);
            }
        }

        private sealed class MipAudit
        {
            public int ComparedLevels;
            public long ComparedPixels;
            public long DifferentPixels;
            public int MaximumChannelError;
            public long ContentDifferentPixels;
            public int ContentMaximumChannelError;
            public long GutterDifferentPixels;
            public int GutterMaximumChannelError;
            public int FirstOverlapMip = -1;
            public int FirstMismatchMip = -1;
            public List<string> FailureDetails = new List<string>();

            public string Format()
            {
                return string.Format(
                    "levels={0},pixels={1},different={2},maxChannelError={3},contentDifferent={4},contentMaxChannelError={5},gutterDifferent={6},gutterMaxChannelError={7},firstOverlapMip={8},firstMismatchMip={9}",
                    ComparedLevels,
                    ComparedPixels,
                    DifferentPixels,
                    MaximumChannelError,
                    ContentDifferentPixels,
                    ContentMaximumChannelError,
                    GutterDifferentPixels,
                    GutterMaximumChannelError,
                    FirstOverlapMip,
                    FirstMismatchMip);
            }
        }

        private sealed class ShaderAudit
        {
            public bool D3D11PassCompiled;
            public bool D3D11NoErrors;
            public bool GLES3NoErrors;
            public int D3D11Warnings;
            public int D3D11Errors;
            public int GLES3Warnings;
            public int GLES3Errors;
            public string D3D11Exception;
            public string GLES3Exception;
        }

        private static readonly TextureSpec[] RealTextureSpecs =
        {
            new TextureSpec(85, 6, 0),
            new TextureSpec(85, 7, 0),
            new TextureSpec(67, 8, 0),
            new TextureSpec(29, 4, 0),
            new TextureSpec(33, 0, 0),
        };

        private static readonly UvEnvelope[] RealUvEnvelopes =
        {
            new UvEnvelope("U[0,1]_V[-2,0]", 0f, 1f, -2f, 0f),
            new UvEnvelope("U[0,2]_V[-2.125,0]", 0f, 2f, -2.125f, 0f),
            new UvEnvelope("U[-5.131,5.99]_V[-.979,0]", -5.131f, 5.99f, -0.979f, 0f),
            new UvEnvelope("U[-1.779,2.019]_V[-1,0]", -1.779f, 2.019f, -1f, 0f),
            new UvEnvelope("U[-2.25,2.25]_V[-.979,0]", -2.25f, 2.25f, -0.979f, 0f),
            new UvEnvelope("U[-6.25,6.25]_V[-.97,0]", -6.25f, 6.25f, -0.97f, 0f),
        };

        private static readonly float[] FootprintCoverages = { 1f, 0.25f, 0.0625f, 0.015625f };

        private static readonly SampleCase[] SeamCases =
        {
            new SampleCase("negative_integer_-1", new Vector2(-1f - SeamEpsilon, -0.35f), new Vector2(-1f + SeamEpsilon, 0.35f), true),
            new SampleCase("zero_integer_0", new Vector2(-SeamEpsilon, -0.35f), new Vector2(SeamEpsilon, 0.35f), true),
            new SampleCase("positive_integer_1", new Vector2(1f - SeamEpsilon, -0.35f), new Vector2(1f + SeamEpsilon, 0.35f), true),
        };

        [MenuItem("Portable Runtime V2/Stage D/Run Isolated Repeat Equivalence Proof")]
        public static void RunFromMenu()
        {
            Debug.Log(RunProof().Summary);
        }

        public static PortableRuntimeV2StageDRepeatProofResult RunProof()
        {
            PortableRuntimeV2StageDRepeatProofResult result = new PortableRuntimeV2StageDRepeatProofResult();
            List<PortableRuntimeV2StageDSourcePixels> sources = null;
            PortableRuntimeV2StageDAtlasBuildData atlasBuild = null;
            Texture2D atlasTexture = null;
            Texture2D[] sourceTextures = null;
            Material v2Material = null;
            Material[] referenceMaterials = null;
            Mesh mesh = null;
            PreviewRenderUtility preview = null;
            ShaderAudit shaderAudit = null;
            MipAudit mipAudit = new MipAudit();
            ImageMetrics imageMetrics = new ImageMetrics();
            ImageMetrics seamMetrics = new ImageMetrics();
            ImageMetrics integerMetrics = new ImageMetrics();
            ImageMetrics mipImageMetrics = new ImageMetrics();
            int regularCases = 0;
            int seamCases = 0;
            int clampCases = 0;
            int atlasOverlapCount = 0;
            string failure = null;

            try
            {
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady)
                    throw new InvalidOperationException("DaggerfallUnity is not ready for the real source audit.");

                sources = LoadRealSources(dfUnity);
                PortableRuntimeV2StageDAtlasSettings settings = new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = 1024,
                    Gutter = 4,
                    FilterMode = FilterMode.Point,
                    IsSrgb = true,
                };
                string atlasError;
                if (!PortableRuntimeV2StageDAtlasPacker.TryBuild(sources, settings, out atlasBuild, out atlasError))
                    throw new InvalidOperationException("Real Repeat atlas build failed: " + atlasError);
                if (atlasBuild.Manifest.WrapMode != TextureWrapMode.Clamp)
                    throw new InvalidOperationException("Proof atlas is not Clamp-wrapped.");
                atlasOverlapCount = CountRectOverlapsAtMip(atlasBuild, 0);

                atlasTexture = atlasBuild.CreateTexture("PortableRuntimeV2.StageD.RepeatProof.Atlas");
                sourceTextures = new Texture2D[sources.Count];
                referenceMaterials = new Material[sources.Count];
                for (int i = 0; i < sources.Count; i++)
                {
                    sourceTextures[i] = CreateTexture(sources[i], "PortableRuntimeV2.StageD.RepeatProof.Source." + sources[i].Identity.TextureArchive + "." + sources[i].Identity.TextureRecord);
                    referenceMaterials[i] = CreateProofMaterial(sourceTextures[i], false);
                }

                Shader shader = Shader.Find(PortableRuntimeV2StageDPageManifest.ShaderName);
                if (shader == null)
                    throw new InvalidOperationException("The Stage D proof shader could not be resolved.");
                v2Material = CreateProofMaterial(atlasTexture, true);
                shaderAudit = AuditShader(shader, v2Material);
                mipAudit = AuditAtlasMips(atlasBuild, sources, sourceTextures);

                mesh = new Mesh
                {
                    name = "PortableRuntimeV2.StageD.RepeatProof.Mesh",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                preview = CreatePreview();

                for (int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
                {
                    PortableRuntimeV2StageDAtlasEntry entry;
                    int entryIndex;
                    if (!atlasBuild.Manifest.TryGetEntry(
                        sources[sourceIndex].Identity.TextureArchive,
                        sources[sourceIndex].Identity.TextureRecord,
                        sources[sourceIndex].Identity.Frame,
                        out entry,
                        out entryIndex))
                        throw new InvalidOperationException("Atlas entry is missing for real source " + sources[sourceIndex].Identity.TextureArchive + ":" + sources[sourceIndex].Identity.TextureRecord + ".");

                    for (int envelopeIndex = 0; envelopeIndex < RealUvEnvelopes.Length; envelopeIndex++)
                    {
                        UvEnvelope envelope = RealUvEnvelopes[envelopeIndex];
                        for (int footprintIndex = 0; footprintIndex < FootprintCoverages.Length; footprintIndex++)
                        {
                            float coverage = FootprintCoverages[footprintIndex];
                            SampleCase sample = new SampleCase(
                                envelope.Name,
                                new Vector2(envelope.MinU, envelope.MinV),
                                new Vector2(envelope.MaxU, envelope.MaxV),
                                false);
                            RenderAndCompare(
                                mesh,
                                preview,
                                sourceTextures[sourceIndex],
                                referenceMaterials[sourceIndex],
                                v2Material,
                                sample,
                                coverage,
                                entry.NormalizedSamplingRect,
                                TextureWrapMode.Repeat,
                                imageMetrics,
                                seamMetrics,
                                integerMetrics,
                                mipImageMetrics,
                                RasterWidth,
                                RasterHeight);
                            regularCases++;
                        }
                    }

                    for (int seamIndex = 0; seamIndex < SeamCases.Length; seamIndex++)
                    {
                        for (int footprintIndex = 0; footprintIndex < 2; footprintIndex++)
                        {
                            float coverage = footprintIndex == 0 ? 1f : 0.25f;
                            RenderAndCompare(
                                mesh,
                                preview,
                                sourceTextures[sourceIndex],
                                referenceMaterials[sourceIndex],
                                v2Material,
                                SeamCases[seamIndex],
                                coverage,
                                entry.NormalizedSamplingRect,
                                TextureWrapMode.Repeat,
                                imageMetrics,
                                seamMetrics,
                                integerMetrics,
                                mipImageMetrics,
                                RasterWidth,
                                RasterHeight);
                            seamCases++;
                        }
                    }
                }

                RunClampControl(
                    mesh,
                    preview,
                    imageMetrics,
                    seamMetrics,
                    integerMetrics,
                    mipImageMetrics,
                    ref clampCases);

                bool metadataPass = atlasBuild.Manifest.SourceTextureCount == 5 &&
                    atlasBuild.Manifest.Gutter == 4 &&
                    atlasBuild.Manifest.FilterMode == FilterMode.Point &&
                    atlasBuild.Manifest.WrapMode == TextureWrapMode.Clamp &&
                    atlasBuild.Manifest.Entries != null &&
                    atlasBuild.Manifest.Entries.Length == 5 &&
                    atlasOverlapCount == 0;
                bool shaderPass = shaderAudit.D3D11PassCompiled && shaderAudit.D3D11NoErrors && shaderAudit.GLES3NoErrors;
                bool mipPass = mipAudit.DifferentPixels == 0 && mipAudit.FirstOverlapMip < 0;
                bool imagePass = imageMetrics.DifferentPixels == 0 &&
                    seamMetrics.DifferentPixels == 0 &&
                    integerMetrics.DifferentPixels == 0 &&
                    mipImageMetrics.DifferentPixels == 0;
                bool sourcePass = sources.Count == 5 &&
                    AllSourcesMatchContract(sources) &&
                    regularCases == 120 && seamCases == 30;
                result.Passed = metadataPass && shaderPass && mipPass && imagePass && sourcePass && clampCases == 2;

                StringBuilder summary = new StringBuilder();
                summary.AppendLine("Portable Runtime V2 Stage D isolated Repeat equivalence proof");
                summary.AppendLine("decision=" + (result.Passed ? "PASS" : "FAIL"));
                summary.AppendLine(string.Format(
                    "sources={0}/5,realUvEnvelopeGroups=6/6,regularCases={1},seamCases={2},clampCases={3},raster={4}x{5}",
                    sources.Count,
                    regularCases,
                    seamCases,
                    clampCases,
                    RasterWidth,
                    RasterHeight));
                summary.AppendLine(string.Format(
                    "atlas={0}x{1},entries={2},atlasWrap={3},filter={4},gutter={5},atlasMips={6},gutterSafeMips={7},mipRectOverlaps={8}",
                    atlasBuild.Manifest.Width,
                    atlasBuild.Manifest.Height,
                    atlasBuild.Manifest.Entries.Length,
                    atlasBuild.Manifest.WrapMode,
                    atlasBuild.Manifest.FilterMode,
                    atlasBuild.Manifest.Gutter,
                    atlasBuild.Manifest.MipCount,
                    atlasBuild.Manifest.GutterSafeMipCount,
                    atlasOverlapCount));
                summary.AppendLine("image=" + imageMetrics.Format());
                summary.AppendLine("seamRegion=" + seamMetrics.Format());
                summary.AppendLine("integerBoundary=" + integerMetrics.Format());
                summary.AppendLine("mipScale=" + mipImageMetrics.Format());
                summary.AppendLine("mipContent=" + mipAudit.Format());
                for (int i = 0; i < mipAudit.FailureDetails.Count; i++)
                    summary.AppendLine("mipDetail=" + mipAudit.FailureDetails[i]);
                summary.AppendLine("gutterSweep=" + string.Join(";", AnalyzeGutterSafety(sources).ToArray()));
                summary.AppendLine(string.Format(
                    "shader=d3d11PassCompiled={0},d3d11Errors={1},d3d11Warnings={2},gles3Errors={3},gles3Warnings={4},d3d11Exception={5},gles3Exception={6}",
                    shaderAudit.D3D11PassCompiled,
                    shaderAudit.D3D11Errors,
                    shaderAudit.D3D11Warnings,
                    shaderAudit.GLES3Errors,
                    shaderAudit.GLES3Warnings,
                    string.IsNullOrEmpty(shaderAudit.D3D11Exception) ? "none" : shaderAudit.D3D11Exception,
                    string.IsNullOrEmpty(shaderAudit.GLES3Exception) ? "none" : shaderAudit.GLES3Exception));
                summary.AppendLine("sourceContract=" + (sourcePass ? "PASS" : "FAIL"));
                summary.AppendLine("metadata=" + (metadataPass ? "PASS" : "FAIL"));
                summary.AppendLine("shaderContract=" + (shaderPass ? "PASS" : "FAIL"));
                summary.AppendLine("mipContract=" + (mipPass ? "PASS" : "FAIL"));
                summary.AppendLine("imageContract=" + (imagePass ? "PASS" : "FAIL"));
                summary.AppendLine("Mali-G31=NOT_PROVEN_BY_EDITOR_PROOF");
                result.Summary = summary.ToString();
                return result;
            }
            catch (Exception exception)
            {
                failure = exception.GetType().Name + ": " + exception.Message;
                result.Passed = false;
                result.Summary = "Portable Runtime V2 Stage D isolated Repeat equivalence proof\ndecision=FAIL\nexception=" + failure;
                return result;
            }
            finally
            {
                if (preview != null)
                    preview.Cleanup();
                DestroyTransient(mesh);
                DestroyTransient(v2Material);
                if (referenceMaterials != null)
                {
                    for (int i = 0; i < referenceMaterials.Length; i++)
                        DestroyTransient(referenceMaterials[i]);
                }
                DestroyTransient(atlasTexture);
                if (sourceTextures != null)
                {
                    for (int i = 0; i < sourceTextures.Length; i++)
                        DestroyTransient(sourceTextures[i]);
                }
            }
        }

        private static List<PortableRuntimeV2StageDSourcePixels> LoadRealSources(DaggerfallUnity dfUnity)
        {
            List<PortableRuntimeV2StageDSourcePixels> sources = new List<PortableRuntimeV2StageDSourcePixels>();
            for (int i = 0; i < RealTextureSpecs.Length; i++)
            {
                TextureSpec spec = RealTextureSpecs[i];
                PortableRuntimeV2StageDSourcePixels source;
                string error;
                if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    dfUnity,
                    spec.Archive,
                    spec.Record,
                    spec.Frame,
                    out source,
                    out error))
                    throw new InvalidOperationException("Real source " + spec + " failed the opaque audit: " + error);
                sources.Add(source);
            }
            return sources;
        }

        private static bool AllSourcesMatchContract(List<PortableRuntimeV2StageDSourcePixels> sources)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                PortableRuntimeV2StageDSourcePixels source = sources[i];
                if (!source.IsValid || source.SourceFilterMode != FilterMode.Point ||
                    source.SourceWrapMode != TextureWrapMode.Repeat ||
                    source.SourceMipCount != 7 || !source.IsSrgb)
                    return false;
            }
            return true;
        }

        private static Texture2D CreateTexture(PortableRuntimeV2StageDSourcePixels source, string name)
        {
            Texture2D texture = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                true,
                !source.IsSrgb);
            texture.name = name;
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixels32(source.Pixels);
            texture.Apply(true, false);
            texture.filterMode = source.SourceFilterMode;
            texture.wrapMode = source.SourceWrapMode;
            texture.anisoLevel = 0;
            return texture;
        }

        private static Material CreateProofMaterial(Texture2D texture, bool localRepeat)
        {
            Shader shader = Shader.Find(PortableRuntimeV2StageDPageManifest.ShaderName);
            if (shader == null)
                throw new InvalidOperationException("Proof shader is missing while creating a material.");
            Material material = new Material(shader)
            {
                name = localRepeat
                    ? "PortableRuntimeV2.StageD.RepeatProof.V2Material"
                    : "PortableRuntimeV2.StageD.RepeatProof.ReferenceMaterial",
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetTexture("_AtlasTex", texture);
            material.SetFloat("_UseLocalRepeat", localRepeat ? 1f : 0f);
            material.SetFloat("_NeutralProof", 1f);
            material.SetColor("_Tint", Color.white);
            return material;
        }

        private static PreviewRenderUtility CreatePreview()
        {
            PreviewRenderUtility preview = new PreviewRenderUtility();
            preview.ambientColor = Color.black;
            preview.cameraFieldOfView = 30f;
            Camera camera = preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.orthographicSize = 1.1f;
            camera.aspect = 1f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;
            camera.transform.position = new Vector3(0f, 0f, -5f);
            camera.transform.rotation = Quaternion.identity;
            if (preview.lights != null)
            {
                for (int i = 0; i < preview.lights.Length; i++)
                {
                    if (preview.lights[i] != null)
                        preview.lights[i].intensity = 0f;
                }
            }
            return preview;
        }

        private static void RenderAndCompare(
            Mesh mesh,
            PreviewRenderUtility preview,
            Texture2D referenceTexture,
            Material referenceMaterial,
            Material v2Material,
            SampleCase sample,
            float coverage,
            Rect atlasRect,
            TextureWrapMode wrapMode,
            ImageMetrics allMetrics,
            ImageMetrics seamMetrics,
            ImageMetrics integerMetrics,
            ImageMetrics mipMetrics,
            int width,
            int height)
        {
            PortableRuntimeV2IndexedGeometry sourceGeometry = MakeQuadGeometry(sample, coverage);
            Rect[] rects = { atlasRect };
            TextureWrapMode[] wrapModes = { wrapMode };
            PortableRuntimeV2StageDRepeatVertexData representation;
            string error;
            if (!PortableRuntimeV2StageDRepeatRepresentation.TryBuild(
                sourceGeometry,
                new[] { 0, 0 },
                rects,
                wrapModes,
                out representation,
                out error))
                throw new InvalidOperationException(error);
            AssignMesh(mesh, representation);

            SetMeshMetadata(mesh, representation.RawUVs.Length, new Rect(0f, 0f, 1f, 1f), wrapMode);
            Color32[] reference = Render(mesh, preview, referenceMaterial, width, height);

            SetMeshMetadata(mesh, representation.RawUVs.Length, atlasRect, wrapMode);
            Color32[] v2 = Render(mesh, preview, v2Material, width, height);
            allMetrics.Add(reference, v2);
            seamMetrics.AddSelected(reference, v2, sample, coverage, false, width, height);
            if (sample.IntegerBoundary)
                integerMetrics.AddSelected(reference, v2, sample, coverage, true, width, height);
            if (coverage < 0.999f)
                mipMetrics.Add(reference, v2);
        }

        private static void RunClampControl(
            Mesh mesh,
            PreviewRenderUtility preview,
            ImageMetrics allMetrics,
            ImageMetrics seamMetrics,
            ImageMetrics integerMetrics,
            ImageMetrics mipMetrics,
            ref int clampCases)
        {
            Color32[] pixels =
            {
                new Color32(255, 0, 0, 255), new Color32(0, 255, 0, 255),
                new Color32(0, 0, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 0, 255), new Color32(0, 255, 255, 255),
                new Color32(255, 0, 255, 255), new Color32(0, 0, 0, 255),
                new Color32(60, 20, 180, 255), new Color32(180, 20, 60, 255),
                new Color32(20, 180, 60, 255), new Color32(60, 180, 20, 255),
                new Color32(180, 60, 20, 255), new Color32(20, 60, 180, 255),
                new Color32(120, 120, 30, 255), new Color32(30, 120, 120, 255),
            };
            PortableRuntimeV2StageDSourcePixels source = new PortableRuntimeV2StageDSourcePixels
            {
                Identity = new PortableRuntimeV2StageDSourceIdentity
                {
                    TextureArchive = 1000,
                    TextureRecord = 1,
                    Frame = 0,
                    EffectiveVariantHash = 0xC1A0F00DUL,
                },
                Width = 4,
                Height = 4,
                Pixels = pixels,
                SourceFilterMode = FilterMode.Point,
                SourceWrapMode = TextureWrapMode.Clamp,
                SourceMipCount = 3,
                IsSrgb = true,
                VariantDescription = "editor-only Clamp control fixture",
            };
            PortableRuntimeV2StageDAtlasBuildData atlas;
            string error;
            if (!PortableRuntimeV2StageDAtlasPacker.TryBuild(
                new List<PortableRuntimeV2StageDSourcePixels> { source },
                new PortableRuntimeV2StageDAtlasSettings
                {
                    MaxAtlasDimension = 32,
                    Gutter = 4,
                    FilterMode = FilterMode.Point,
                    IsSrgb = true,
                },
                out atlas,
                out error))
                throw new InvalidOperationException("Clamp control atlas failed: " + error);

            Texture2D sourceTexture = null;
            Texture2D atlasTexture = null;
            Material referenceMaterial = null;
            Material v2Material = null;
            try
            {
                PortableRuntimeV2StageDAtlasEntry entry;
                int entryIndex;
                if (!atlas.Manifest.TryGetEntry(1000, 1, 0, out entry, out entryIndex))
                    throw new InvalidOperationException("Clamp control atlas entry is missing.");
                sourceTexture = CreateTexture(source, "PortableRuntimeV2.StageD.RepeatProof.ClampSource");
                atlasTexture = atlas.CreateTexture("PortableRuntimeV2.StageD.RepeatProof.ClampAtlas");
                referenceMaterial = CreateProofMaterial(sourceTexture, false);
                v2Material = CreateProofMaterial(atlasTexture, true);
                SampleCase[] cases =
                {
                    new SampleCase("clamp_outside", new Vector2(-0.25f, -0.25f), new Vector2(1.25f, 1.25f), false),
                    new SampleCase("clamp_inside", new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f), false),
                };
                for (int i = 0; i < cases.Length; i++)
                {
                    RenderAndCompare(
                        mesh,
                        preview,
                        sourceTexture,
                        referenceMaterial,
                        v2Material,
                        cases[i],
                        i == 0 ? 1f : 0.25f,
                        entry.NormalizedSamplingRect,
                        TextureWrapMode.Clamp,
                        allMetrics,
                        seamMetrics,
                        integerMetrics,
                        mipMetrics,
                        RasterWidth,
                        RasterHeight);
                    clampCases++;
                }
            }
            finally
            {
                DestroyTransient(referenceMaterial);
                DestroyTransient(v2Material);
                DestroyTransient(sourceTexture);
                DestroyTransient(atlasTexture);
            }
        }

        private static PortableRuntimeV2IndexedGeometry MakeQuadGeometry(SampleCase sample, float coverage)
        {
            return new PortableRuntimeV2IndexedGeometry
            {
                Vertices = new[]
                {
                    new Vector3(-coverage, -coverage, 0f),
                    new Vector3(coverage, -coverage, 0f),
                    new Vector3(coverage, coverage, 0f),
                    new Vector3(-coverage, coverage, 0f),
                },
                Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                UVs = new[]
                {
                    new Vector2(sample.Min.x, sample.Min.y),
                    new Vector2(sample.Max.x, sample.Min.y),
                    new Vector2(sample.Max.x, sample.Max.y),
                    new Vector2(sample.Min.x, sample.Max.y),
                },
                Indices = new[] { 0, 1, 2, 0, 2, 3 },
            };
        }

        private static void AssignMesh(Mesh mesh, PortableRuntimeV2StageDRepeatVertexData data)
        {
            mesh.Clear();
            mesh.vertices = data.Vertices;
            mesh.normals = data.Normals;
            mesh.uv = data.RawUVs;
            mesh.SetUVs(1, new List<Vector4>(data.AtlasRects));
            mesh.SetUVs(2, new List<Vector4>(data.WrapModes));
            mesh.subMeshCount = 1;
            mesh.SetIndices(data.Indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2.2f, 2.2f, 0.2f));
        }

        private static void SetMeshMetadata(Mesh mesh, int vertexCount, Rect rect, TextureWrapMode wrapMode)
        {
            List<Vector4> rects = new List<Vector4>(vertexCount);
            List<Vector4> wraps = new List<Vector4>(vertexCount);
            Vector4 rectData = new Vector4(rect.x, rect.y, rect.width, rect.height);
            Vector4 wrapData = new Vector4(wrapMode == TextureWrapMode.Repeat ? 1f : 0f, 0f, 0f, 0f);
            for (int i = 0; i < vertexCount; i++)
            {
                rects.Add(rectData);
                wraps.Add(wrapData);
            }
            mesh.SetUVs(1, rects);
            mesh.SetUVs(2, wraps);
        }

        private static Color32[] Render(Mesh mesh, PreviewRenderUtility preview, Material material, int width, int height)
        {
            preview.BeginPreview(new Rect(0f, 0f, width, height), GUIStyle.none);
            preview.DrawMesh(mesh, Matrix4x4.identity, material, 0);
            preview.Render(false, true);
            Texture source = preview.EndPreview();
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(
                width,
                height,
                24,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                result.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                result.Apply(false, false);
                return result.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyTransient(result);
            }
        }

        private static bool IsSelectedPixel(
            SampleCase sample,
            float coverage,
            int x,
            int y,
            int width,
            int height,
            bool seamOnly)
        {
            float normalizedX = ((x + 0.5f) / width) * 2f - 1f;
            float normalizedY = ((y + 0.5f) / height) * 2f - 1f;
            if (Mathf.Abs(normalizedX) > coverage || Mathf.Abs(normalizedY) > coverage)
                return false;
            if (!seamOnly && sample.IntegerBoundary)
                return true;
            if (seamOnly && sample.IntegerBoundary)
                return true;

            float tx = (normalizedX / coverage + 1f) * 0.5f;
            float ty = (normalizedY / coverage + 1f) * 0.5f;
            float rawU = Mathf.Lerp(sample.Min.x, sample.Max.x, tx);
            float rawV = Mathf.Lerp(sample.Min.y, sample.Max.y, ty);
            float distanceU = Mathf.Abs(rawU - Mathf.Round(rawU));
            float distanceV = Mathf.Abs(rawV - Mathf.Round(rawV));
            return distanceU <= 0.04f || distanceV <= 0.04f;
        }

        private static int CountRectOverlapsAtMip(PortableRuntimeV2StageDAtlasBuildData build, int mip)
        {
            int overlaps = 0;
            int scale = 1 << mip;
            for (int i = 0; i < build.Manifest.Entries.Length; i++)
            {
                PortableRuntimeV2StageDAtlasEntry a = build.Manifest.Entries[i];
                int ax = a.PaddedX / scale;
                int ay = a.PaddedY / scale;
                int aw = (a.PaddedX + a.PaddedWidth + scale - 1) / scale - ax;
                int ah = (a.PaddedY + a.PaddedHeight + scale - 1) / scale - ay;
                for (int j = i + 1; j < build.Manifest.Entries.Length; j++)
                {
                    PortableRuntimeV2StageDAtlasEntry b = build.Manifest.Entries[j];
                    int bx = b.PaddedX / scale;
                    int by = b.PaddedY / scale;
                    int bw = (b.PaddedX + b.PaddedWidth + scale - 1) / scale - bx;
                    int bh = (b.PaddedY + b.PaddedHeight + scale - 1) / scale - by;
                    if (ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by)
                        overlaps++;
                }
            }
            return overlaps;
        }

        private static MipAudit AuditAtlasMips(
            PortableRuntimeV2StageDAtlasBuildData build,
            List<PortableRuntimeV2StageDSourcePixels> sources,
            Texture2D[] sourceTextures)
        {
            MipAudit audit = new MipAudit();
            for (int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
            {
                PortableRuntimeV2StageDAtlasEntry entry;
                int entryIndex;
                PortableRuntimeV2StageDSourcePixels source = sources[sourceIndex];
                if (!build.Manifest.TryGetEntry(
                    source.Identity.TextureArchive,
                    source.Identity.TextureRecord,
                    source.Identity.Frame,
                    out entry,
                    out entryIndex))
                    throw new InvalidOperationException("Mip audit atlas entry is missing.");

                int mipCount = Mathf.Min(sourceTextures[sourceIndex].mipmapCount, build.Manifest.MipCount);
                for (int mip = 0; mip < mipCount; mip++)
                {
                    if (audit.FirstOverlapMip < 0 && CountRectOverlapsAtMip(build, mip) > 0)
                        audit.FirstOverlapMip = mip;
                    audit.ComparedLevels++;
                    long contentDifferentBefore = audit.ContentDifferentPixels;
                    long gutterDifferentBefore = audit.GutterDifferentPixels;
                    int contentMaximumThis = 0;
                    int gutterMaximumThis = 0;
                    Color32[] sourcePixels = sourceTextures[sourceIndex].GetPixels32(mip);
                    int sourceWidth = Mathf.Max(1, source.Width >> mip);
                    int sourceHeight = Mathf.Max(1, source.Height >> mip);
                    int atlasWidth = build.MipWidths[mip];
                    int atlasHeight = build.MipHeights[mip];
                    int contentX = entry.ContentX >> mip;
                    int contentY = entry.ContentY >> mip;
                    for (int y = 0; y < sourceHeight; y++)
                    {
                        for (int x = 0; x < sourceWidth; x++)
                        {
                            audit.ComparedPixels++;
                            Color32 expected = sourcePixels[y * sourceWidth + x];
                            Color32 actual = build.MipPixels[mip][(contentY + y) * atlasWidth + contentX + x];
                            int error = MaxChannelError(expected, actual);
                            if (error != 0)
                            {
                                audit.DifferentPixels++;
                                audit.ContentDifferentPixels++;
                                if (audit.FirstMismatchMip < 0)
                                    audit.FirstMismatchMip = mip;
                            }
                            audit.MaximumChannelError = Mathf.Max(audit.MaximumChannelError, error);
                            audit.ContentMaximumChannelError = Mathf.Max(audit.ContentMaximumChannelError, error);
                            contentMaximumThis = Mathf.Max(contentMaximumThis, error);
                        }
                    }

                    int scale = 1 << mip;
                    int paddedX = entry.PaddedX / scale;
                    int paddedY = entry.PaddedY / scale;
                    int paddedEndX = (entry.PaddedX + entry.PaddedWidth + scale - 1) / scale;
                    int paddedEndY = (entry.PaddedY + entry.PaddedHeight + scale - 1) / scale;
                    int contentEndX = (entry.ContentX + entry.SourceWidth + scale - 1) / scale;
                    int contentEndY = (entry.ContentY + entry.SourceHeight + scale - 1) / scale;
                    int contentWidth = Mathf.Max(1, contentEndX - contentX);
                    int contentHeight = Mathf.Max(1, contentEndY - contentY);
                    for (int y = paddedY; y < paddedEndY && y < atlasHeight; y++)
                    {
                        for (int x = paddedX; x < paddedEndX && x < atlasWidth; x++)
                        {
                            bool inside = x >= contentX && x < contentEndX && y >= contentY && y < contentEndY;
                            if (inside)
                                continue;
                            int sourceX = Mathf.FloorToInt((x - contentX) * sourceWidth / (float)contentWidth);
                            int sourceY = Mathf.FloorToInt((y - contentY) * sourceHeight / (float)contentHeight);
                            if (source.SourceWrapMode == TextureWrapMode.Repeat)
                            {
                                sourceX %= sourceWidth;
                                sourceY %= sourceHeight;
                                if (sourceX < 0) sourceX += sourceWidth;
                                if (sourceY < 0) sourceY += sourceHeight;
                            }
                            else
                            {
                                sourceX = Mathf.Clamp(sourceX, 0, sourceWidth - 1);
                                sourceY = Mathf.Clamp(sourceY, 0, sourceHeight - 1);
                            }
                            Color32 expected = sourcePixels[sourceY * sourceWidth + sourceX];
                            Color32 actual = build.MipPixels[mip][y * atlasWidth + x];
                            int error = MaxChannelError(expected, actual);
                            if (error != 0)
                            {
                                audit.DifferentPixels++;
                                audit.GutterDifferentPixels++;
                                if (audit.FirstMismatchMip < 0)
                                    audit.FirstMismatchMip = mip;
                            }
                            audit.MaximumChannelError = Mathf.Max(audit.MaximumChannelError, error);
                            audit.GutterMaximumChannelError = Mathf.Max(audit.GutterMaximumChannelError, error);
                            gutterMaximumThis = Mathf.Max(gutterMaximumThis, error);
                        }
                    }
                    if (audit.ContentDifferentPixels != contentDifferentBefore ||
                        audit.GutterDifferentPixels != gutterDifferentBefore)
                    {
                        audit.FailureDetails.Add(string.Format(
                            "{0}:{1}:{2} mip={3} contentDifferent={4} contentMax={5} gutterDifferent={6} gutterMax={7}",
                            source.Identity.TextureArchive,
                            source.Identity.TextureRecord,
                            source.Identity.Frame,
                            mip,
                            audit.ContentDifferentPixels - contentDifferentBefore,
                            contentMaximumThis,
                            audit.GutterDifferentPixels - gutterDifferentBefore,
                            gutterMaximumThis));
                    }
                }
            }
            return audit;
        }

        private static List<string> AnalyzeGutterSafety(List<PortableRuntimeV2StageDSourcePixels> sources)
        {
            List<string> result = new List<string>();
            int[] gutters = { 4, 8, 12, 16, 24, 32 };
            for (int i = 0; i < gutters.Length; i++)
            {
                PortableRuntimeV2StageDAtlasBuildData build;
                string error;
                if (!PortableRuntimeV2StageDAtlasPacker.TryBuild(
                    sources,
                    new PortableRuntimeV2StageDAtlasSettings
                    {
                        MaxAtlasDimension = 1024,
                        Gutter = gutters[i],
                        FilterMode = FilterMode.Point,
                        IsSrgb = true,
                    },
                    out build,
                    out error))
                {
                    result.Add(string.Format("g{0}=build-failed:{1}", gutters[i], error));
                    continue;
                }
                int firstOverlap = -1;
                int sourceMipLimit = 7;
                int mipLimit = Mathf.Min(sourceMipLimit, build.Manifest.MipCount);
                for (int mip = 0; mip < mipLimit; mip++)
                {
                    if (CountRectOverlapsAtMip(build, mip) > 0)
                    {
                        firstOverlap = mip;
                        break;
                    }
                }
                result.Add(string.Format(
                    "g{0}=atlas{1}x{1},safeMips={2},firstOverlapThroughSourceMip6={3}",
                    gutters[i],
                    build.Manifest.Width,
                    build.Manifest.GutterSafeMipCount,
                    firstOverlap < 0 ? "none" : firstOverlap.ToString()));
            }
            return result;
        }

        private static ShaderAudit AuditShader(Shader shader, Material material)
        {
            ShaderAudit audit = new ShaderAudit();
            try
            {
                ShaderUtil.CompilePass(material, 0, true);
                audit.D3D11PassCompiled = ShaderUtil.IsPassCompiled(material, 0);
                ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.D3D);
                CountShaderMessages(messages, out audit.D3D11Errors, out audit.D3D11Warnings);
                audit.D3D11NoErrors = audit.D3D11Errors == 0;
            }
            catch (Exception exception)
            {
                audit.D3D11Exception = exception.GetType().Name + ": " + exception.Message;
                audit.D3D11NoErrors = false;
            }

            try
            {
                ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.GLES3x);
                CountShaderMessages(messages, out audit.GLES3Errors, out audit.GLES3Warnings);
                audit.GLES3NoErrors = audit.GLES3Errors == 0;
            }
            catch (Exception exception)
            {
                audit.GLES3Exception = exception.GetType().Name + ": " + exception.Message;
                audit.GLES3NoErrors = false;
            }
            return audit;
        }

        private static void CountShaderMessages(
            ShaderMessage[] messages,
            out int errors,
            out int warnings)
        {
            errors = 0;
            warnings = 0;
            if (messages == null)
                return;
            for (int i = 0; i < messages.Length; i++)
            {
                string severity = messages[i].severity.ToString();
                if (severity.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    errors++;
                else if (severity.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0)
                    warnings++;
            }
        }

        private static int MaxChannelError(Color32 expected, Color32 actual)
        {
            return Mathf.Max(
                Mathf.Max(Mathf.Abs(expected.r - actual.r), Mathf.Abs(expected.g - actual.g)),
                Mathf.Max(Mathf.Abs(expected.b - actual.b), Mathf.Abs(expected.a - actual.a)));
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value != null)
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
#endif
