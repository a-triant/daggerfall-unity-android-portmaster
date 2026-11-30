#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallWorkshop;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CNativeIdentityProof
    {
        public string IdentityKey;
        public string ClassKey;
        public int Width;
        public int Height;
        public int SourceMipCount;
        public int NativeMipCount;
        public long ComparedPixels;
        public long DifferentPixels;
        public int MaximumChannelDifference;
        public long MipTexelsCompared;
        public long MipDifferentTexels;
        public int MipMaximumChannelDifference;
        public long SeamPixelsCompared;
        public long SeamDifferentPixels;
        public long TerminalPixelsCompared;
        public long TerminalDifferentPixels;
        public long GradientPixelsCompared;
        public long GradientDifferentPixels;
        public bool Exact;
        public List<string> MipSummaries = new List<string>();
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR2CNativeProofResult
    {
        public bool Executed;
        public bool Passed;
        public bool CleanupCompleted;
        public string GraphicsDevice;
        public string NpotSupport;
        public bool NpotCapabilitySufficient;
        public bool D3D11PassCompiled;
        public int D3D11Errors;
        public int D3D11Warnings;
        public int GLES3Errors;
        public int GLES3Warnings;
        public string GLES3Diagnostic;
        public long ComparedPixels;
        public long DifferentPixels;
        public int MaximumChannelDifference;
        public long MipTexelsCompared;
        public long MipDifferentTexels;
        public int MipMaximumChannelDifference;
        public long SeamPixelsCompared;
        public long SeamDifferentPixels;
        public long TerminalPixelsCompared;
        public long TerminalDifferentPixels;
        public long GradientPixelsCompared;
        public long GradientDifferentPixels;
        public bool FixedRectRegressionExecuted;
        public bool FixedRectRegressionPass;
        public string FixedRectRegressionSummary;
        public string Failure;
        public List<string> IdentitySummaries = new List<string>();
        public List<PortableRuntimeV2StageDR2CNativeIdentityProof> Identities =
            new List<PortableRuntimeV2StageDR2CNativeIdentityProof>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Stage D-R2C native NPOT proof: executed={0} passed={1} cleanup={2} support={3} device={4} pixels={5}/{6} max={7} mipTexels={8}/{9} seam={10}/{11} terminal={12}/{13} gradients={14}/{15} D3D11={16}/{17}/{18} GLES3={19}/{20} fixedRectRegression={21} failure={22}",
                Executed,
                Passed,
                CleanupCompleted,
                NpotSupport,
                GraphicsDevice,
                ComparedPixels,
                DifferentPixels,
                MaximumChannelDifference,
                MipTexelsCompared,
                MipDifferentTexels,
                SeamPixelsCompared,
                SeamDifferentPixels,
                TerminalPixelsCompared,
                TerminalDifferentPixels,
                GradientPixelsCompared,
                GradientDifferentPixels,
                D3D11PassCompiled,
                D3D11Errors,
                D3D11Warnings,
                GLES3Errors,
                GLES3Warnings,
                FixedRectRegressionPass,
                string.IsNullOrEmpty(Failure) ? "none" : Failure);
        }
    }

    public static class PortableRuntimeV2StageDR2CNativeProof
    {
        private const string ProofShaderName = "Hidden/PortableRuntimeV2/StageDR2CNativeProof";
        private const int RasterWidth = 128;
        private const int RasterHeight = 128;
        private const string PowerOfTwoControl = "33:0:0";

        private static readonly string[] NativeIdentityKeys =
        {
            "88:0:0",
            "121:1:0",
            "88:3:0",
            "88:1:0",
            "88:2:0",
        };

        private static readonly string[] GlobalNativeIdentityKeys =
        {
            "50:2:0",
            "56:6:0",
            "88:0:0",
            "88:1:0",
            "88:2:0",
            "88:3:0",
            "121:1:0",
            "167:1:0",
            "167:2:0",
        };

        private struct UvCase
        {
            public string Name;
            public Vector2 Scale;
            public Vector2 Offset;
            public bool Seam;
            public bool Gradient;
        }

        private static readonly UvCase[] ExplicitUvCases =
        {
            new UvCase { Name = "inRange", Scale = new Vector2(1f, 1f), Offset = Vector2.zero },
            new UvCase { Name = "negativeAndPositive", Scale = new Vector2(2.75f, 1.5f), Offset = new Vector2(-0.001f, -0.25f) },
            new UvCase { Name = "independentScale", Scale = new Vector2(7f, -3f), Offset = new Vector2(-0.37f, 0.11f) },
            new UvCase { Name = "largeRepeat", Scale = new Vector2(257.25f, -129.5f), Offset = new Vector2(-1024.125f, 2048.75f) },
            new UvCase { Name = "positiveIntegerSeam", Scale = Vector2.zero, Offset = new Vector2(1f, 1f), Seam = true },
            new UvCase { Name = "negativeIntegerSeam", Scale = Vector2.zero, Offset = new Vector2(-1f, -1f), Seam = true },
            new UvCase { Name = "seamBelow", Scale = Vector2.zero, Offset = new Vector2(1f - 0.0001f, -1f - 0.0001f), Seam = true },
            new UvCase { Name = "seamAbove", Scale = Vector2.zero, Offset = new Vector2(1f + 0.0001f, -1f + 0.0001f), Seam = true },
        };

        private static readonly UvCase[] GradientUvCases =
        {
            new UvCase { Name = "gradientHigh", Scale = new Vector2(31.75f, 17.5f), Offset = new Vector2(-3.125f, 5.75f), Gradient = true },
            new UvCase { Name = "gradientVeryHigh", Scale = new Vector2(511.25f, -257.5f), Offset = new Vector2(11.125f, -17.75f), Gradient = true },
        };

        [MenuItem("Portable Runtime V2/Stage D-R2C/Run Native NPOT Raster Proof")]
        public static void RunFromMenu()
        {
            Debug.Log(RunCanonicalProof().FormatSummary());
        }

        public static PortableRuntimeV2StageDR2CNativeProofResult RunCanonicalProof()
        {
            return RunCanonicalProof(NativeIdentityKeys);
        }

        [MenuItem("Portable Runtime V2/Stage D-R2D/Run Global Native NPOT Raster Closure")]
        public static void RunGlobalFromMenu()
        {
            Debug.Log(RunGlobalCanonicalProof().FormatSummary());
        }

        public static PortableRuntimeV2StageDR2CNativeProofResult RunGlobalCanonicalProof()
        {
            return RunCanonicalProof(GlobalNativeIdentityKeys);
        }

        /// <summary>
        /// Editor-only exact native proof for an explicit effective-key set.
        /// D-R2F uses this to prove any compatible identity promoted to a
        /// stable native seasonal slot. The historical fixed-rect regression
        /// is intentionally not rerun for this generic set.
        /// </summary>
        public static PortableRuntimeV2StageDR2CNativeProofResult
            RunNativeProofForIdentityKeys(IList<string> identityKeys)
        {
            if (identityKeys == null || identityKeys.Count == 0)
                throw new InvalidOperationException("Generic native proof identity set is empty.");
            return RunCanonicalProof(identityKeys, false);
        }

        private static PortableRuntimeV2StageDR2CNativeProofResult RunCanonicalProof(
            IList<string> nativeIdentityKeys)
        {
            return RunCanonicalProof(nativeIdentityKeys, true);
        }

        private static PortableRuntimeV2StageDR2CNativeProofResult RunCanonicalProof(
            IList<string> nativeIdentityKeys,
            bool runFixedRectRegression)
        {
            PortableRuntimeV2StageDR2CNativeProofResult result =
                new PortableRuntimeV2StageDR2CNativeProofResult
                {
                    GraphicsDevice = SystemInfo.graphicsDeviceType.ToString(),
                    NpotSupport = SystemInfo.npotSupport.ToString(),
                    NpotCapabilitySufficient = PortableRuntimeV2StageDR2CRules.IsNpotCapabilitySufficient(
                        SystemInfo.npotSupport.ToString()),
                };
            List<Texture2D> textures = new List<Texture2D>();
            List<Material> materials = new List<Material>();
            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Native proof requires Play Mode to remain stopped.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("Native proof requires AssetInjection=false.");
                if (!result.NpotCapabilitySufficient)
                    throw new InvalidOperationException(
                        "Unity did not report Full NPOT support; native exception must fail closed to legacy rendering.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady)
                    throw new InvalidOperationException("DaggerfallUnity is not ready for native proof.");
                Shader shader = Shader.Find(ProofShaderName);
                if (shader == null)
                    throw new InvalidOperationException("D-R2C native proof shader could not be resolved.");
                Material compileMaterial = new Material(shader)
                {
                    name = "PortableRuntimeV2.StageDR2C.Native.CompileOnly",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                materials.Add(compileMaterial);
                AuditShader(shader, compileMaterial, result);

                if (runFixedRectRegression)
                {
                    result.FixedRectRegressionExecuted = true;
                    PortableRuntimeV2StageDR2BRasterProofResult regression =
                        PortableRuntimeV2StageDR2BRasterProof.RunCanonicalProof();
                    result.FixedRectRegressionPass = regression.Executed &&
                        regression.IdentitiesWithRasterMismatch == NativeIdentityKeys.Length &&
                        regression.DifferentPixels > 0 &&
                        regression.ControlDifferentPixels == 0;
                    result.FixedRectRegressionSummary = regression.FormatSummary();
                }
                else
                {
                    result.FixedRectRegressionExecuted = false;
                    result.FixedRectRegressionPass = true;
                    result.FixedRectRegressionSummary = "not run for generic D-R2F identity set";
                }

                List<string> keys = new List<string>(nativeIdentityKeys);
                keys.Add(PowerOfTwoControl);
                for (int i = 0; i < keys.Count; i++)
                {
                    bool control = string.Equals(keys[i], PowerOfTwoControl, StringComparison.Ordinal);
                    PortableRuntimeV2StageDSourcePixels source;
                    if (!TryLoadSource(dfUnity, keys[i], out source))
                        throw new InvalidOperationException("Native proof source failed: " + keys[i]);
                    if (!PortableRuntimeV2StageDR2CRules.IsNativeSubmissionExactContract(
                        source.Width,
                        source.Height,
                        source.SourceMipCount,
                        source.SourceWrapMode,
                        source.SourceFilterMode,
                        source.IsSrgb,
                        "Opaque"))
                        throw new InvalidOperationException("Native proof source contract failed: " + keys[i]);

                    Texture2D authoritative = CreateAuthoritativeSourceTexture(source, keys[i]);
                    Texture2D native = CreateNativeTextureCopy(source, authoritative, keys[i]);
                    textures.Add(authoritative);
                    textures.Add(native);
                    if (authoritative.mipmapCount != source.SourceMipCount ||
                        native.mipmapCount != source.SourceMipCount)
                        throw new InvalidOperationException("Native physical mip count differs from stock: " + keys[i]);
                    PortableRuntimeV2StageDR2CNativeIdentityProof identity =
                        new PortableRuntimeV2StageDR2CNativeIdentityProof
                        {
                            IdentityKey = keys[i],
                            ClassKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildSourceClassKey(source),
                            Width = source.Width,
                            Height = source.Height,
                            SourceMipCount = source.SourceMipCount,
                            NativeMipCount = native.mipmapCount,
                        };
                    CompareMipContent(authoritative, native, source.SourceMipCount, identity);
                    Material reference = CreateMaterial(shader, authoritative, false);
                    Material candidate = CreateMaterial(shader, native, true);
                    materials.Add(reference);
                    materials.Add(candidate);
                    for (int mip = 0; mip < source.SourceMipCount; mip++)
                    {
                        reference.SetFloat("_Lod", mip);
                        candidate.SetFloat("_Lod", mip);
                        for (int c = 0; c < ExplicitUvCases.Length; c++)
                        {
                            CompareCase(
                                reference,
                                candidate,
                                ExplicitUvCases[c],
                                true,
                                ref identity.ComparedPixels,
                                ref identity.DifferentPixels,
                                ref identity.MaximumChannelDifference,
                                ref identity.SeamPixelsCompared,
                                ref identity.SeamDifferentPixels,
                                ref identity.TerminalPixelsCompared,
                                ref identity.TerminalDifferentPixels,
                                ref identity.GradientPixelsCompared,
                                ref identity.GradientDifferentPixels,
                                result);
                        }
                        identity.MipSummaries.Add(
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "mip={0}:explicitCases={1}",
                                mip,
                                ExplicitUvCases.Length));
                    }
                    int terminalStart = source.SourceMipCount;
                    for (int extra = 0; extra < 4; extra++)
                    {
                        reference.SetFloat("_Lod", terminalStart + extra);
                        candidate.SetFloat("_Lod", terminalStart + extra);
                        CompareCase(
                            reference,
                            candidate,
                            ExplicitUvCases[1],
                            true,
                            ref identity.ComparedPixels,
                            ref identity.DifferentPixels,
                            ref identity.MaximumChannelDifference,
                            ref identity.SeamPixelsCompared,
                            ref identity.SeamDifferentPixels,
                            ref identity.TerminalPixelsCompared,
                            ref identity.TerminalDifferentPixels,
                            ref identity.GradientPixelsCompared,
                            ref identity.GradientDifferentPixels,
                            result,
                            true);
                    }
                    reference.SetFloat("_UseExplicitLod", 0f);
                    candidate.SetFloat("_UseExplicitLod", 0f);
                    for (int c = 0; c < GradientUvCases.Length; c++)
                    {
                        CompareCase(
                            reference,
                            candidate,
                            GradientUvCases[c],
                            false,
                            ref identity.ComparedPixels,
                            ref identity.DifferentPixels,
                            ref identity.MaximumChannelDifference,
                            ref identity.SeamPixelsCompared,
                            ref identity.SeamDifferentPixels,
                            ref identity.TerminalPixelsCompared,
                            ref identity.TerminalDifferentPixels,
                            ref identity.GradientPixelsCompared,
                            ref identity.GradientDifferentPixels,
                            result);
                    }
                    reference.SetFloat("_UseExplicitLod", 1f);
                    candidate.SetFloat("_UseExplicitLod", 1f);
                    identity.Exact = identity.DifferentPixels == 0 &&
                        identity.MipDifferentTexels == 0 &&
                        identity.TerminalDifferentPixels == 0 &&
                        identity.GradientDifferentPixels == 0;
                    result.MipTexelsCompared += identity.MipTexelsCompared;
                    result.MipDifferentTexels += identity.MipDifferentTexels;
                    result.MipMaximumChannelDifference = Math.Max(
                        result.MipMaximumChannelDifference,
                        identity.MipMaximumChannelDifference);
                    result.Identities.Add(identity);
                    result.IdentitySummaries.Add(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0}:kind={1}:class={2}:dims={3}x{4}:mips={5}/{6}:pixels={7}/{8}:max={9}:mipContent={10}/{11}:seam={12}/{13}:terminal={14}/{15}:gradient={16}/{17}",
                            keys[i],
                            control ? "powerOfTwoAtlasControl" : "nativeNpot",
                            identity.ClassKey,
                            identity.Width,
                            identity.Height,
                            identity.SourceMipCount,
                            identity.NativeMipCount,
                            identity.ComparedPixels,
                            identity.DifferentPixels,
                            identity.MaximumChannelDifference,
                            identity.MipTexelsCompared,
                            identity.MipDifferentTexels,
                            identity.SeamPixelsCompared,
                            identity.SeamDifferentPixels,
                            identity.TerminalPixelsCompared,
                            identity.TerminalDifferentPixels,
                            identity.GradientPixelsCompared,
                            identity.GradientDifferentPixels));
                }
                result.Executed = true;
                result.Passed = (!runFixedRectRegression || result.FixedRectRegressionPass) &&
                    result.D3D11PassCompiled &&
                    result.D3D11Errors == 0 &&
                    result.D3D11Warnings == 0 &&
                    result.GLES3Errors == 0 &&
                    result.GLES3Warnings == 0 &&
                    result.MipDifferentTexels == 0 &&
                    result.DifferentPixels == 0;
                return result;
            }
            catch (Exception exception)
            {
                result.Failure = exception.GetType().Name + ": " + exception.Message;
                result.Passed = false;
                return result;
            }
            finally
            {
                for (int i = materials.Count - 1; i >= 0; i--)
                    DestroyTransient(materials[i]);
                for (int i = textures.Count - 1; i >= 0; i--)
                    DestroyTransient(textures[i]);
                result.CleanupCompleted = true;
            }
        }

        private static bool TryLoadSource(
            DaggerfallUnity dfUnity,
            string key,
            out PortableRuntimeV2StageDSourcePixels source)
        {
            source = null;
            string[] parts = key.Split(':');
            if (parts.Length != 3)
                return false;
            int archive;
            int record;
            int frame;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame))
                return false;
            string reason;
            return PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                dfUnity,
                archive,
                record,
                frame,
                out source,
                out reason);
        }

        private static Texture2D CreateAuthoritativeSourceTexture(
            PortableRuntimeV2StageDSourcePixels source,
            string key)
        {
            Texture2D texture = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                true,
                !source.IsSrgb)
            {
                name = "PortableRuntimeV2.StageDR2C.Source." + key.Replace(':', '_'),
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(source.Pixels);
            texture.Apply(true, false);
            texture.wrapMode = source.SourceWrapMode;
            texture.filterMode = source.SourceFilterMode;
            texture.anisoLevel = 0;
            return texture;
        }

        private static Texture2D CreateNativeTextureCopy(
            PortableRuntimeV2StageDSourcePixels source,
            Texture2D authoritative,
            string key)
        {
            Texture2D texture = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                source.SourceMipCount,
                !source.IsSrgb)
            {
                name = "PortableRuntimeV2.StageDR2C.Native." + key.Replace(':', '_'),
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int mip = 0; mip < source.SourceMipCount; mip++)
                texture.SetPixels32(authoritative.GetPixels32(mip), mip);
            texture.Apply(false, false);
            texture.wrapMode = source.SourceWrapMode;
            texture.filterMode = source.SourceFilterMode;
            texture.anisoLevel = 0;
            return texture;
        }

        private static Material CreateMaterial(
            Shader shader,
            Texture2D texture,
            bool candidate)
        {
            Material material = new Material(shader)
            {
                name = candidate
                    ? "PortableRuntimeV2.StageDR2C.NativeCandidate"
                    : "PortableRuntimeV2.StageDR2C.Reference",
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetTexture("_ReferenceTex", candidate ? null : texture);
            material.SetTexture("_CandidateTex", candidate ? texture : null);
            material.SetFloat("_UseCandidate", candidate ? 1f : 0f);
            material.SetFloat("_UseExplicitLod", 1f);
            return material;
        }

        private static void CompareCase(
            Material reference,
            Material candidate,
            UvCase uvCase,
            bool explicitLod,
            ref long compared,
            ref long different,
            ref int maximum,
            ref long seamCompared,
            ref long seamDifferent,
            ref long terminalCompared,
            ref long terminalDifferent,
            ref long gradientCompared,
            ref long gradientDifferent,
            PortableRuntimeV2StageDR2CNativeProofResult total,
            bool terminal = false)
        {
            reference.SetVector("_RawScale", new Vector4(uvCase.Scale.x, uvCase.Scale.y, 0f, 0f));
            reference.SetVector("_RawOffset", new Vector4(uvCase.Offset.x, uvCase.Offset.y, 0f, 0f));
            candidate.SetVector("_RawScale", new Vector4(uvCase.Scale.x, uvCase.Scale.y, 0f, 0f));
            candidate.SetVector("_RawOffset", new Vector4(uvCase.Offset.x, uvCase.Offset.y, 0f, 0f));
            Color32[] expected = Render(reference);
            Color32[] actual = Render(candidate);
            long caseCompared;
            long caseDifferent;
            int caseMaximum;
            ComparePixels(expected, actual, out caseCompared, out caseDifferent, out caseMaximum);
            compared += caseCompared;
            different += caseDifferent;
            maximum = Math.Max(maximum, caseMaximum);
            total.ComparedPixels += caseCompared;
            total.DifferentPixels += caseDifferent;
            total.MaximumChannelDifference = Math.Max(total.MaximumChannelDifference, caseMaximum);
            if (uvCase.Seam)
            {
                seamCompared += caseCompared;
                seamDifferent += caseDifferent;
                total.SeamPixelsCompared += caseCompared;
                total.SeamDifferentPixels += caseDifferent;
            }
            if (terminal)
            {
                terminalCompared += caseCompared;
                terminalDifferent += caseDifferent;
                total.TerminalPixelsCompared += caseCompared;
                total.TerminalDifferentPixels += caseDifferent;
            }
            if (uvCase.Gradient || !explicitLod)
            {
                gradientCompared += caseCompared;
                gradientDifferent += caseDifferent;
                total.GradientPixelsCompared += caseCompared;
                total.GradientDifferentPixels += caseDifferent;
            }
        }

        private static void ComparePixels(
            Color32[] expected,
            Color32[] actual,
            out long compared,
            out long different,
            out int maximum)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
                throw new InvalidOperationException("Native proof raster dimensions differ.");
            compared = expected.Length;
            different = 0;
            maximum = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                int error = Math.Max(
                    Math.Max(Math.Abs(expected[i].r - actual[i].r), Math.Abs(expected[i].g - actual[i].g)),
                    Math.Max(Math.Abs(expected[i].b - actual[i].b), Math.Abs(expected[i].a - actual[i].a)));
                if (error != 0) different++;
                maximum = Math.Max(maximum, error);
            }
        }

        private static void CompareMipContent(
            Texture2D authoritative,
            Texture2D native,
            int mipCount,
            PortableRuntimeV2StageDR2CNativeIdentityProof identity)
        {
            for (int mip = 0; mip < mipCount; mip++)
            {
                Color32[] expected = authoritative.GetPixels32(mip);
                Color32[] actual = native.GetPixels32(mip);
                if (expected.Length != actual.Length)
                    throw new InvalidOperationException("Native proof mip dimensions differ.");
                identity.MipTexelsCompared += expected.Length;
                for (int i = 0; i < expected.Length; i++)
                {
                    int error = Math.Max(
                        Math.Max(Math.Abs(expected[i].r - actual[i].r), Math.Abs(expected[i].g - actual[i].g)),
                        Math.Max(Math.Abs(expected[i].b - actual[i].b), Math.Abs(expected[i].a - actual[i].a)));
                    if (error != 0) identity.MipDifferentTexels++;
                    identity.MipMaximumChannelDifference = Math.Max(identity.MipMaximumChannelDifference, error);
                }
            }
        }

        private static Color32[] Render(Material material)
        {
            RenderTexture target = RenderTexture.GetTemporary(
                RasterWidth,
                RasterHeight,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D readback = new Texture2D(
                RasterWidth,
                RasterHeight,
                TextureFormat.RGBA32,
                false,
                true)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            try
            {
                Graphics.Blit(Texture2D.blackTexture, target, material, 0);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, RasterWidth, RasterHeight), 0, 0, false);
                readback.Apply(false, false);
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyTransient(readback);
            }
        }

        private static void AuditShader(
            Shader shader,
            Material material,
            PortableRuntimeV2StageDR2CNativeProofResult result)
        {
            try
            {
                ShaderUtil.CompilePass(material, 0, true);
                result.D3D11PassCompiled = ShaderUtil.IsPassCompiled(material, 0);
                CountShaderMessages(
                    ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.D3D),
                    out result.D3D11Errors,
                    out result.D3D11Warnings);
            }
            catch (Exception exception)
            {
                result.D3D11PassCompiled = false;
                result.D3D11Errors++;
                result.Failure = "D3D11 compile: " + exception.GetType().Name + ": " + exception.Message;
            }
            try
            {
                int errors;
                int warnings;
                CountShaderMessages(
                    ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.GLES3x),
                    out errors,
                    out warnings);
                result.GLES3Errors = errors;
                result.GLES3Warnings = warnings;
                result.GLES3Diagnostic = "ShaderUtil GLES3x diagnostics only; no physical-device raster claim.";
            }
            catch (Exception exception)
            {
                result.GLES3Errors++;
                result.GLES3Diagnostic = exception.GetType().Name + ": " + exception.Message;
            }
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

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value != null)
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
#endif
