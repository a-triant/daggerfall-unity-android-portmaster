#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR4ARasterComparison
    {
        public int DifferentPixels;
        public int MaximumChannelError;
        public int NonClearPixels;

        public bool Exact
        {
            get { return DifferentPixels == 0 && MaximumChannelError == 0; }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR4AResult
    {
        public bool Executed;
        public bool Passed;
        public bool PlayModeOff;
        public bool SourceContractPassed;
        public bool T2RepresentationPassed;
        public bool StockShaderFound;
        public bool CandidateShaderFound;
        public bool D3D11StockNoErrors;
        public bool D3D11CandidateNoErrors;
        public bool GLES3StockNoErrors;
        public bool GLES3CandidateNoErrors;
        public bool FixtureRasterExact;
        public bool FullPopulationRasterExact;
        public bool FogRasterExact;
        public bool CullRasterExact;
        public bool DepthRasterExact;
        public bool StockFingerprintHelperPassed;
        public int SummerIdentityCount;
        public int WinterIdentityCount;
        public int SummerAtlasIdentityCount;
        public int WinterAtlasIdentityCount;
        public int SummerNativeIdentityCount;
        public int WinterNativeIdentityCount;
        public int FullRmbCount;
        public int FullBindingCount;
        public int FullPayloadsRendered;
        public int FullBindingUsesRendered;
        public int FullIdentityRasterCases;
        public int FullManifestIdentityCount;
        public int FullPopulationNonClearCases;
        public int FixtureRasterCases;
        public int FixtureDifferentPixels;
        public int FullDifferentPixels;
        public int MaximumChannelError;
        public int D3D11StockErrors;
        public int D3D11StockWarnings;
        public int D3D11CandidateErrors;
        public int D3D11CandidateWarnings;
        public int GLES3StockErrors;
        public int GLES3StockWarnings;
        public int GLES3CandidateErrors;
        public int GLES3CandidateWarnings;
        public int CandidatePassCount;
        public int StockPassCount;
        public string StockShaderName;
        public string CandidateShaderName;
        public string StockFingerprint;
        public string Failure;
        public List<string> Failures = new List<string>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R4A executed={0} passed={1} stopped={2} source={3} T2={4} identities={5}/{6} atlas={7}/{8} native={9}/{10} Full={11} bindings={12} payloads={13} identityCases={14}/{15} renderedBindings={16} fixtureCases={17} fullNonClear={18} rasterExact={19}/{20}/{21} D3D11={22}/{23} GLES3={24}/{25} fingerprint={26} failure={27}",
                Executed,
                Passed,
                PlayModeOff,
                SourceContractPassed,
                T2RepresentationPassed,
                SummerIdentityCount,
                WinterIdentityCount,
                SummerAtlasIdentityCount,
                WinterAtlasIdentityCount,
                SummerNativeIdentityCount,
                WinterNativeIdentityCount,
                FullRmbCount,
                FullBindingCount,
                FullPayloadsRendered,
                FullIdentityRasterCases,
                FullManifestIdentityCount,
                FullBindingUsesRendered,
                FixtureRasterCases,
                FullPopulationNonClearCases,
                FixtureRasterExact,
                FullPopulationRasterExact,
                FogRasterExact,
                D3D11StockNoErrors && D3D11CandidateNoErrors,
                D3D11StockErrors + D3D11CandidateErrors,
                GLES3StockNoErrors && GLES3CandidateNoErrors,
                GLES3StockErrors + GLES3CandidateErrors,
                StockFingerprintHelperPassed,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// D-R4A source contract and isolated raster proof. This class is
    /// Editor-only and creates only transient offscreen objects; it never
    /// binds a V2 renderer, changes a stock renderer, or enters Play Mode.
    /// </summary>
    public static class PortableRuntimeV2StageDR4AEquivalence
    {
        private const string ResultSessionStateKey = "PortableRuntimeV2.StageDR4A.EquivalenceResult";
        private const string StockShaderName = "Daggerfall/Default";
        private const string CandidateShaderName = "PortableRuntimeV2/ExteriorOpaque";
        private const int ProofWidth = 128;
        private const int ProofHeight = 128;

        private sealed class PixelCapture
        {
            public Color32[] Pixels;
            public int NonClearPixels;
        }

        private sealed class RenderStateScope : IDisposable
        {
            private readonly AmbientMode ambientMode;
            private readonly Color ambientLight;
            private readonly float ambientIntensity;
            private readonly float reflectionIntensity;
            private readonly bool fog;
            private readonly Color fogColor;
            private readonly FogMode fogMode;
            private readonly float fogDensity;
            private readonly float fogStart;
            private readonly float fogEnd;

            public RenderStateScope()
            {
                ambientMode = RenderSettings.ambientMode;
                ambientLight = RenderSettings.ambientLight;
                ambientIntensity = RenderSettings.ambientIntensity;
                reflectionIntensity = RenderSettings.reflectionIntensity;
                fog = RenderSettings.fog;
                fogColor = RenderSettings.fogColor;
                fogMode = RenderSettings.fogMode;
                fogDensity = RenderSettings.fogDensity;
                fogStart = RenderSettings.fogStartDistance;
                fogEnd = RenderSettings.fogEndDistance;

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white;
                RenderSettings.ambientIntensity = 0.35f;
                RenderSettings.reflectionIntensity = 0f;
                RenderSettings.fog = false;
            }

            public void Dispose()
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.reflectionIntensity = reflectionIntensity;
                RenderSettings.fog = fog;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogDensity = fogDensity;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }

            public void SetFog()
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = new Color(0.15f, 0.20f, 0.28f, 1f);
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 0f;
                RenderSettings.fogEndDistance = 900f;
            }

            public void ClearFog()
            {
                RenderSettings.fog = false;
            }
        }

        public static PortableRuntimeV2StageDR4AResult LastResult
        {
            get
            {
                string json = SessionState.GetString(ResultSessionStateKey, string.Empty);
                if (string.IsNullOrEmpty(json))
                    return null;
                try
                {
                    return JsonUtility.FromJson<PortableRuntimeV2StageDR4AResult>(json);
                }
                catch
                {
                    return null;
                }
            }
        }

        [MenuItem("Portable Runtime V2/Stage D-R4A/Run Stock Ordinary-Opaque Equivalence Proof")]
        public static void RunCanonicalProof()
        {
            PortableRuntimeV2StageDR4AResult result = ExecuteCanonicalProof();
            SessionState.SetString(ResultSessionStateKey, JsonUtility.ToJson(result));
            if (result.Passed)
                Debug.Log(result.FormatSummary());
            else
                Debug.LogError(result.FormatSummary() + " details=" + string.Join(" | ", result.Failures.ToArray()));
        }

        public static PortableRuntimeV2StageDR4AResult ExecuteCanonicalProof()
        {
            PortableRuntimeV2StageDR4AResult result = new PortableRuntimeV2StageDR4AResult
            {
                Executed = true,
                PlayModeOff = !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode,
                FixtureRasterExact = true,
                FullPopulationRasterExact = true,
                FogRasterExact = true,
                CullRasterExact = true,
                DepthRasterExact = true,
                StockShaderName = StockShaderName,
                CandidateShaderName = CandidateShaderName,
            };
            if (!result.PlayModeOff)
            {
                AddFailure(result, "D-R4A refused to run because Play Mode is active or pending.");
                return result;
            }

            try
            {
                Shader stockShader = Shader.Find(StockShaderName);
                Shader candidateShader = Shader.Find(CandidateShaderName);
                result.StockShaderFound = stockShader != null;
                result.CandidateShaderFound = candidateShader != null;
                if (!result.StockShaderFound || !result.CandidateShaderFound)
                {
                    AddFailure(result, "Stock or D-R4A candidate shader could not be found after import.");
                    return result;
                }
                result.StockPassCount = stockShader.passCount;
                result.CandidatePassCount = candidateShader.passCount;
                AuditShader(stockShader, true, result);
                AuditShader(candidateShader, false, result);
                AuditMaterialContract(result);
                if (!result.SourceContractPassed)
                    return result;

                using (RenderStateScope renderState = new RenderStateScope())
                {
                    RunFixtureProof(stockShader, candidateShader, result, renderState);
                    renderState.ClearFog();
                    RunFullPopulationProof(stockShader, candidateShader, result);
                }

                result.StockFingerprintHelperPassed = RunFingerprintSelfCheck(result);
                result.Passed = result.SourceContractPassed &&
                    result.T2RepresentationPassed && result.StockShaderFound &&
                    result.CandidateShaderFound && result.D3D11StockNoErrors &&
                    result.D3D11CandidateNoErrors && result.GLES3StockNoErrors &&
                    result.GLES3CandidateNoErrors && result.FixtureRasterExact &&
                    result.FullPopulationRasterExact && result.FogRasterExact &&
                    result.CullRasterExact && result.DepthRasterExact &&
                    result.StockFingerprintHelperPassed && result.Failures.Count == 0;
            }
            catch (Exception exception)
            {
                AddFailure(result, exception.GetType().Name + ": " + exception.Message);
            }
            return result;
        }

        private static void AuditMaterialContract(PortableRuntimeV2StageDR4AResult result)
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.MaterialReader == null)
            {
                AddFailure(result, "D-R4A could not access the initialized stock MaterialReader.");
                return;
            }

            bool passed = true;
            int fullRmbCount = 0;
            int fullBindingCount = 0;
            PortableRuntimeV2ExteriorSeason[] seasons =
            {
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeason.Winter,
            };
            for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
            {
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
                string error;
                if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(seasons[seasonIndex], out manifest, out error))
                {
                    AddFailure(result, error);
                    passed = false;
                    continue;
                }
                if (seasonIndex == 0)
                    result.SummerIdentityCount = manifest.Identities.Count;
                else
                    result.WinterIdentityCount = manifest.Identities.Count;
                if (seasonIndex == 0)
                    result.SummerAtlasIdentityCount = manifest.Identities.Count(row => row != null && row.FixedRectExact);
                else
                    result.WinterAtlasIdentityCount = manifest.Identities.Count(row => row != null && row.FixedRectExact);
                if (seasonIndex == 0)
                    result.SummerNativeIdentityCount = manifest.Identities.Count(row => row != null && !row.FixedRectExact);
                else
                    result.WinterNativeIdentityCount = manifest.Identities.Count(row => row != null && !row.FixedRectExact);
                fullRmbCount = Math.Max(fullRmbCount, manifest.FullRmbCount);
                fullBindingCount = Math.Max(fullBindingCount, manifest.FullBindingCount);

                if (manifest.Identities.Count != 29 || manifest.FullRmbCount != 30 || manifest.FullBindingCount != 123)
                {
                    AddFailure(result, "D-R4A Full30 manifest counts do not match the completed D-R3H contract.");
                    passed = false;
                }
                for (int i = 0; i < manifest.Identities.Count; i++)
                {
                    PortableRuntimeV2StageDR2CIdentity row = manifest.Identities[i];
                    if (row == null)
                    {
                        AddFailure(result, "D-R4A manifest contains a null identity row.");
                        passed = false;
                        continue;
                    }
                    CachedMaterial cached;
                    if (!dfUnity.MaterialReader.GetCachedMaterial(row.TextureArchive, row.TextureRecord, row.Frame, out cached) ||
                        cached.material == null || cached.albedoMap == null)
                    {
                        AddFailure(result, "D-R4A could not load stock material " + row.Key + ".");
                        passed = false;
                        continue;
                    }
                    Material material = cached.material;
                    Texture2D albedo = cached.albedoMap;
                    bool rowPassed = material.shader != null &&
                        string.Equals(material.shader.name, StockShaderName, StringComparison.Ordinal) &&
                        string.Equals(material.GetTag("RenderType", false, string.Empty), "Opaque", StringComparison.Ordinal) &&
                        material.renderQueue == 2000 &&
                        (material.shaderKeywords == null || material.shaderKeywords.Length == 0) &&
                        !cached.isWindow && cached.singleFrameCount == 1 &&
                        cached.normalMap == null && cached.emissionMap == null &&
                        albedo.wrapMode == TextureWrapMode.Repeat &&
                        albedo.filterMode == FilterMode.Point &&
                        material.HasProperty("_Color") && material.GetColor("_Color") == Color.white &&
                        material.HasProperty("_MainTex") && material.GetTextureScale("_MainTex") == Vector2.one;
                    if (!rowPassed)
                    {
                        AddFailure(result, "D-R4A ordinary-opaque contract rejected " + row.Key + ".");
                        passed = false;
                    }
                }
            }
            result.FullRmbCount = fullRmbCount;
            result.FullBindingCount = fullBindingCount;
            result.T2RepresentationPassed = result.SummerAtlasIdentityCount == 28 &&
                result.WinterAtlasIdentityCount == 28 &&
                result.SummerNativeIdentityCount == 1 && result.WinterNativeIdentityCount == 1;
            if (!result.T2RepresentationPassed)
            {
                AddFailure(result, "D-R4A T2 representation census did not reconcile to 28 atlas plus 1 native identity per season.");
                passed = false;
            }
            result.SourceContractPassed = passed;
        }

        private static void AuditShader(Shader shader, bool stock, PortableRuntimeV2StageDR4AResult result)
        {
            Material material = null;
            try
            {
                material = new Material(shader);
                ShaderUtil.CompilePass(material, 0, true);
                ShaderMessage[] d3dMessages = ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.D3D);
                ShaderMessage[] glesMessages = ShaderUtil.GetShaderMessages(shader, ShaderCompilerPlatform.GLES3x);
                int d3dErrors;
                int d3dWarnings;
                int glesErrors;
                int glesWarnings;
                CountShaderMessages(d3dMessages, out d3dErrors, out d3dWarnings);
                CountShaderMessages(glesMessages, out glesErrors, out glesWarnings);
                if (stock)
                {
                    result.D3D11StockErrors = d3dErrors;
                    result.D3D11StockWarnings = d3dWarnings;
                    result.GLES3StockErrors = glesErrors;
                    result.GLES3StockWarnings = glesWarnings;
                    result.D3D11StockNoErrors = d3dErrors == 0;
                    result.GLES3StockNoErrors = glesErrors == 0;
                }
                else
                {
                    result.D3D11CandidateErrors = d3dErrors;
                    result.D3D11CandidateWarnings = d3dWarnings;
                    result.GLES3CandidateErrors = glesErrors;
                    result.GLES3CandidateWarnings = glesWarnings;
                    result.D3D11CandidateNoErrors = d3dErrors == 0;
                    result.GLES3CandidateNoErrors = glesErrors == 0;
                }
                if (d3dErrors != 0 || glesErrors != 0)
                    AddFailure(result, (stock ? "Stock" : "Candidate") + " shader has compiler errors.");
            }
            catch (Exception exception)
            {
                if (stock)
                {
                    result.D3D11StockNoErrors = false;
                    result.GLES3StockNoErrors = false;
                }
                else
                {
                    result.D3D11CandidateNoErrors = false;
                    result.GLES3CandidateNoErrors = false;
                }
                AddFailure(result, (stock ? "Stock" : "Candidate") + " shader diagnostic failed: " + exception.Message);
            }
            finally
            {
                DestroyTransient(material);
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

        private static void RunFixtureProof(
            Shader stockShader,
            Shader candidateShader,
            PortableRuntimeV2StageDR4AResult result,
            RenderStateScope renderState)
        {
            GameObject root = null;
            GameObject meshObject = null;
            GameObject cameraObject = null;
            Camera camera = null;
            Light light = null;
            RenderTexture target = null;
            Texture2D fixtureTexture = null;
            Mesh fixtureMesh = null;
            Mesh depthMesh = null;
            Material[] stockMaterials = null;
            Material[] candidateMaterials = null;
            Material[] depthStock = null;
            Material[] depthCandidate = null;
            Texture2D depthTextureA = null;
            Texture2D depthTextureB = null;
            try
            {
                root = CreateTransientObject("D-R4A-FixtureRoot");
                cameraObject = CreateTransientObject("D-R4A-FixtureCamera");
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.orthographicSize = 2.4f;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.transform.position = new Vector3(0f, 0f, 4f);
                camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                camera.cullingMask = 1 << 31;

                GameObject lightObject = CreateTransientObject("D-R4A-FixtureLight");
                light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = Color.white;
                light.intensity = 1f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(25f, -35f, 0f);

                target = new RenderTexture(ProofWidth, ProofHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "D-R4A-OffscreenTarget",
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                };
                target.Create();
                camera.targetTexture = target;

                fixtureTexture = CreateFixtureTexture();
                fixtureMesh = CreateQuadMesh(false);
                meshObject = CreateTransientObject("D-R4A-FixtureMesh");
                MeshFilter filter = meshObject.AddComponent<MeshFilter>();
                MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = fixtureMesh;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                stockMaterials = new[] { CreateMaterial(stockShader, fixtureTexture) };
                candidateMaterials = new[] { CreateMaterial(candidateShader, fixtureTexture) };
                renderer.sharedMaterials = stockMaterials;
                PixelCapture stockFrontPixels = CaptureRenderer(camera, target);
                renderer.sharedMaterials = candidateMaterials;
                PixelCapture candidateFrontPixels = CaptureRenderer(camera, target);
                PortableRuntimeV2StageDR4ARasterComparison front = CompareCaptures(stockFrontPixels, candidateFrontPixels);
                result.FixtureRasterCases++;
                result.FixtureDifferentPixels += front.DifferentPixels;
                result.MaximumChannelError = Mathf.Max(result.MaximumChannelError, front.MaximumChannelError);
                result.FixtureRasterExact &= front.Exact;
                result.CullRasterExact = front.Exact;

                fixtureMesh = ReplaceQuadWinding(fixtureMesh);
                filter.sharedMesh = fixtureMesh;
                renderer.sharedMaterials = stockMaterials;
                PixelCapture reverseStockPixels = CaptureRenderer(camera, target);
                renderer.sharedMaterials = candidateMaterials;
                PixelCapture reverseCandidatePixels = CaptureRenderer(camera, target);
                PortableRuntimeV2StageDR4ARasterComparison reverse = CompareCaptures(reverseStockPixels, reverseCandidatePixels);
                result.FixtureRasterCases++;
                result.FixtureRasterExact &= reverse.Exact;
                result.CullRasterExact &= reverse.Exact;

                depthMesh = CreateDepthMesh();
                filter.sharedMesh = depthMesh;
                depthTextureA = CreateSolidTexture(new Color32(220, 50, 50, 255));
                depthTextureB = CreateSolidTexture(new Color32(40, 90, 220, 255));
                depthStock = new[]
                {
                    CreateMaterial(stockShader, depthTextureA),
                    CreateMaterial(stockShader, depthTextureB),
                };
                renderer.sharedMaterials = depthStock;
                PixelCapture depthStockPixels = CaptureRenderer(camera, target);
                depthCandidate = new[]
                {
                    CreateMaterial(candidateShader, depthTextureA),
                    CreateMaterial(candidateShader, depthTextureB),
                };
                renderer.sharedMaterials = depthCandidate;
                PixelCapture depthCandidatePixels = CaptureRenderer(camera, target);
                PortableRuntimeV2StageDR4ARasterComparison depth = CompareCaptures(depthStockPixels, depthCandidatePixels);
                result.FixtureRasterCases++;
                result.FixtureRasterExact &= depth.Exact;
                result.DepthRasterExact = depth.Exact;

                renderState.SetFog();
                renderer.sharedMaterials = stockMaterials;
                PixelCapture fogStockPixels = CaptureRenderer(camera, target);
                renderer.sharedMaterials = candidateMaterials;
                PixelCapture fogCandidatePixels = CaptureRenderer(camera, target);
                PortableRuntimeV2StageDR4ARasterComparison fog = CompareCaptures(fogStockPixels, fogCandidatePixels);
                result.FixtureRasterCases++;
                result.FixtureRasterExact &= fog.Exact;
                result.FogRasterExact = fog.Exact;
            }
            finally
            {
                DestroyTransient(stockMaterials);
                DestroyTransient(candidateMaterials);
                DestroyTransient(depthStock);
                DestroyTransient(depthCandidate);
                DestroyTransient(fixtureTexture);
                DestroyTransient(depthTextureA);
                DestroyTransient(depthTextureB);
                if (target != null)
                {
                    target.Release();
                    DestroyTransient(target);
                }
                DestroyTransient(fixtureMesh);
                DestroyTransient(depthMesh);
                DestroyTransient(light == null ? null : light.gameObject);
                DestroyTransient(cameraObject);
                DestroyTransient(meshObject);
                DestroyTransient(root);
            }
        }

        private static void RunFullPopulationProof(
            Shader stockShader,
            Shader candidateShader,
            PortableRuntimeV2StageDR4AResult result)
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null)
            {
                AddFailure(result, "D-R4A full population proof has no DaggerfallUnity instance.");
                return;
            }
            HashSet<string> allIdentities = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> renderedIdentityUnion = new HashSet<string>(StringComparer.Ordinal);
            PortableRuntimeV2ExteriorSeason[] seasons =
            {
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                PortableRuntimeV2ExteriorSeason.Winter,
            };
            for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
            {
                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
                string error;
                if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(seasons[seasonIndex], out manifest, out error))
                {
                    AddFailure(result, error);
                    continue;
                }
                for (int i = 0; i < manifest.Identities.Count; i++)
                    allIdentities.Add(manifest.Identities[i].Key);

                PortableRuntimeV2ExteriorVisualContentTracker tracker =
                    new PortableRuntimeV2ExteriorVisualContentTracker();
                tracker.ObserveEffectiveSeason(seasons[seasonIndex]);
                PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
                PortableRuntimeV2StageDR3AEditorAdapter adapter =
                    PortableRuntimeV2StageDR3AEditorAdapter.BuildCanonicalFullShadow(token);
                try
                {
                    if (adapter == null || adapter.LastResult == null || !adapter.LastResult.Passed)
                    {
                        string adapterFailure = adapter == null || adapter.LastResult == null
                            ? "no adapter result"
                            : adapter.LastResult.Failure;
                        AddFailure(result, "D-R4A could not build the stopped-mode T2 Full payloads for " +
                            seasons[seasonIndex] + ": " + adapterFailure);
                        continue;
                    }
                    result.FullPayloadsRendered += adapter.PreparedPayloads.Count;
                    HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
                    List<PortableRuntimeV2ExteriorH1PreparedPayload> payloads =
                        adapter.PreparedPayloads.Where(payload => payload != null).OrderBy(payload => payload.RmbIdentity, StringComparer.Ordinal).ToList();
                    for (int p = 0; p < payloads.Count; p++)
                    {
                        PortableRuntimeV2ExteriorH1PreparedPayload payload = payloads[p];
                        for (int b = 0; b < payload.Bindings.Count; b++)
                            used.Add(payload.Bindings[b].SourceMaterialIdentity);
                        PortableRuntimeV2StageDR4ARasterComparison comparison =
                            RenderPreparedPayloadPair(payload, adapter.PreparedTextures, stockShader, candidateShader, result);
                        result.FullDifferentPixels += comparison.DifferentPixels;
                        result.MaximumChannelError = Mathf.Max(result.MaximumChannelError, comparison.MaximumChannelError);
                        result.FullPopulationNonClearCases += comparison.NonClearPixels > 0 ? 1 : 0;
                        result.FullPopulationRasterExact &= comparison.Exact;
                    }
                    foreach (string identity in used)
                    {
                        renderedIdentityUnion.Add(identity);
                        if (!allIdentities.Contains(identity))
                            AddFailure(result, "D-R4A payload references identity outside the manifest union: " + identity);
                    }
                }
                finally
                {
                    if (adapter != null)
                        adapter.Dispose();
                }
            }
            if (result.FullPayloadsRendered != result.FullRmbCount * 2)
                AddFailure(result, "D-R4A did not render both seasonal Full30 payload populations.");
            result.FullBindingUsesRendered = renderedIdentityUnion.Count;
            // The canonical adapter is the stopped-mode geometry proof. Its
            // historical canonical source set is intentionally separate from
            // the corrected D-R3H seasonal manifest union. The exact
            // manifest population is reconciled by the identity proof below.
            RunManifestIdentityProof(stockShader, candidateShader, result);
        }

        private static void RunManifestIdentityProof(
            Shader stockShader,
            Shader candidateShader,
            PortableRuntimeV2StageDR4AResult result)
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || dfUnity.MaterialReader == null)
            {
                AddFailure(result, "D-R4A manifest identity proof has no stock MaterialReader.");
                result.FullPopulationRasterExact = false;
                return;
            }

            GameObject meshObject = null;
            GameObject cameraObject = null;
            GameObject lightObject = null;
            RenderTexture target = null;
            MeshFilter filter = null;
            MeshRenderer renderer = null;
            Camera camera = null;
            Light light = null;
            HashSet<string> manifestIdentities = new HashSet<string>(StringComparer.Ordinal);
            int expectedCases = 0;
            int identityNonClearCases = 0;
            try
            {
                meshObject = CreateTransientObject("D-R4A-ManifestIdentityMesh");
                filter = meshObject.AddComponent<MeshFilter>();
                renderer = meshObject.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                cameraObject = CreateTransientObject("D-R4A-ManifestIdentityCamera");
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.orthographicSize = 2.4f;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.transform.position = new Vector3(0f, 0f, 4f);
                camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                camera.cullingMask = 1 << 31;

                lightObject = CreateTransientObject("D-R4A-ManifestIdentityLight");
                light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = Color.white;
                light.intensity = 1f;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(25f, -35f, 0f);

                target = new RenderTexture(ProofWidth, ProofHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "D-R4A-ManifestIdentityTarget",
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                };
                target.Create();
                camera.targetTexture = target;

                PortableRuntimeV2ExteriorSeason[] seasons =
                {
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    PortableRuntimeV2ExteriorSeason.Winter,
                };
                for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
                {
                    PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
                    string error;
                    if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(seasons[seasonIndex], out manifest, out error))
                    {
                        AddFailure(result, error);
                        result.FullPopulationRasterExact = false;
                        continue;
                    }
                    for (int i = 0; i < manifest.Identities.Count; i++)
                    {
                        PortableRuntimeV2StageDR2CIdentity row = manifest.Identities[i];
                        if (row == null || string.IsNullOrEmpty(row.Key))
                        {
                            AddFailure(result, "D-R4A manifest identity proof found a null or empty row.");
                            result.FullPopulationRasterExact = false;
                            continue;
                        }
                        manifestIdentities.Add(row.Key);
                        expectedCases++;
                        CachedMaterial cached;
                        if (!dfUnity.MaterialReader.GetCachedMaterial(row.TextureArchive, row.TextureRecord, row.Frame, out cached) ||
                            cached.albedoMap == null)
                        {
                            AddFailure(result, "D-R4A manifest identity proof could not load " + row.Key + ".");
                            result.FullPopulationRasterExact = false;
                            continue;
                        }

                        UnityEngine.Texture representedTexture = cached.albedoMap;
                        Texture2D atlasTexture = null;
                        Rect uvRect = new Rect(0f, 0f, 1f, 1f);
                        if (row.FixedRectExact)
                        {
                            PortableRuntimeV2StageDR2DPhysicalPage page;
                            PortableRuntimeV2StageDR2DPhysicalEntry entry;
                            if (!TryFindPhysicalEntry(manifest, row.Key, out page, out entry))
                            {
                                AddFailure(result, "D-R4A manifest identity proof could not find atlas entry " + row.Key + ".");
                                result.FullPopulationRasterExact = false;
                                continue;
                            }
                            atlasTexture = BuildSingleIdentityAtlasTexture(cached.albedoMap, page, entry);
                            representedTexture = atlasTexture;
                            uvRect = new Rect(
                                entry.ContentX / (float)page.Dimension,
                                entry.ContentY / (float)page.Dimension,
                                row.Width / (float)page.Dimension,
                                row.Height / (float)page.Dimension);
                        }

                        Mesh mesh = null;
                        Material stockMaterial = null;
                        Material candidateMaterial = null;
                        try
                        {
                            mesh = CreateQuadMesh(uvRect, false);
                            filter.sharedMesh = mesh;
                            stockMaterial = CreateMaterial(stockShader, representedTexture);
                            candidateMaterial = CreateMaterial(candidateShader, representedTexture);
                            renderer.sharedMaterials = new[] { stockMaterial };
                            PixelCapture stockPixels = CaptureRenderer(camera, target);
                            renderer.sharedMaterials = new[] { candidateMaterial };
                            PixelCapture candidatePixels = CaptureRenderer(camera, target);
                            PortableRuntimeV2StageDR4ARasterComparison comparison = CompareCaptures(stockPixels, candidatePixels);
                            result.FullIdentityRasterCases++;
                            result.FullDifferentPixels += comparison.DifferentPixels;
                            result.MaximumChannelError = Mathf.Max(result.MaximumChannelError, comparison.MaximumChannelError);
                            if (comparison.NonClearPixels > 0)
                            {
                                result.FullPopulationNonClearCases++;
                                identityNonClearCases++;
                            }
                            result.FullPopulationRasterExact &= comparison.Exact;
                        }
                        finally
                        {
                            DestroyTransient(stockMaterial);
                            DestroyTransient(candidateMaterial);
                            DestroyTransient(mesh);
                            DestroyTransient(atlasTexture);
                        }
                    }
                }
            }
            finally
            {
                result.FullManifestIdentityCount = manifestIdentities.Count;
                result.FullBindingUsesRendered = manifestIdentities.Count;
                if (expectedCases != result.FullIdentityRasterCases)
                {
                    AddFailure(result, string.Format(
                        CultureInfo.InvariantCulture,
                        "D-R4A manifest identity proof rendered {0} of {1} seasonal identity cases.",
                        result.FullIdentityRasterCases,
                        expectedCases));
                    result.FullPopulationRasterExact = false;
                }
                if (identityNonClearCases == 0)
                {
                    AddFailure(result, "D-R4A manifest identity proof produced no visible pixels.");
                    result.FullPopulationRasterExact = false;
                }
                if (manifestIdentities.Count == 0)
                {
                    AddFailure(result, "D-R4A manifest identity proof found no seasonal identities.");
                    result.FullPopulationRasterExact = false;
                }
                if (target != null)
                    target.Release();
                DestroyTransient(target);
                DestroyTransient(lightObject);
                DestroyTransient(cameraObject);
                DestroyTransient(meshObject);
            }
        }

        private static bool TryFindPhysicalEntry(
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            string identityKey,
            out PortableRuntimeV2StageDR2DPhysicalPage pageOut,
            out PortableRuntimeV2StageDR2DPhysicalEntry entryOut)
        {
            pageOut = null;
            entryOut = null;
            for (int p = 0; p < manifest.PhysicalPages.Count; p++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = manifest.PhysicalPages[p];
                if (page == null || page.Entries == null)
                    continue;
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[e];
                    if (entry != null && string.Equals(entry.IdentityKey, identityKey, StringComparison.Ordinal))
                    {
                        pageOut = page;
                        entryOut = entry;
                        return true;
                    }
                }
            }
            return false;
        }

        private static Texture2D BuildSingleIdentityAtlasTexture(
            Texture2D source,
            PortableRuntimeV2StageDR2DPhysicalPage page,
            PortableRuntimeV2StageDR2DPhysicalEntry entry)
        {
            if (source == null || page == null || entry == null)
                throw new InvalidOperationException("D-R4A atlas identity proof received incomplete source data.");
            Texture2D sourceCopy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, false);
            Texture2D pageTexture = new Texture2D(
                page.Dimension,
                page.Dimension,
                TextureFormat.RGBA32,
                page.PhysicalMipmapCount,
                false);
            try
            {
                Graphics.CopyTexture(source, sourceCopy);
                for (int mip = 0; mip < page.PhysicalMipmapCount; mip++)
                {
                    int pageWidth = Mathf.Max(1, page.Dimension >> mip);
                    int pageHeight = Mathf.Max(1, page.Dimension >> mip);
                    Color32[] pagePixels = new Color32[pageWidth * pageHeight];
                    int sourceMip = Mathf.Min(mip, sourceCopy.mipmapCount - 1);
                    int sourceWidth = Mathf.Max(1, source.width >> sourceMip);
                    int sourceHeight = Mathf.Max(1, source.height >> sourceMip);
                    Color32[] sourcePixels = sourceCopy.GetPixels32(sourceMip);
                    int contentX = entry.ContentX >> mip;
                    int contentY = entry.ContentY >> mip;
                    int copyWidth = Mathf.Min(sourceWidth, pageWidth - contentX);
                    int copyHeight = Mathf.Min(sourceHeight, pageHeight - contentY);
                    for (int y = 0; y < copyHeight; y++)
                        for (int x = 0; x < copyWidth; x++)
                            pagePixels[(contentY + y) * pageWidth + contentX + x] = sourcePixels[y * sourceWidth + x];
                    pageTexture.SetPixels32(pagePixels, mip);
                }
                pageTexture.wrapMode = TextureWrapMode.Clamp;
                pageTexture.filterMode = FilterMode.Point;
                pageTexture.anisoLevel = 1;
                pageTexture.Apply(false, false);
                return pageTexture;
            }
            catch
            {
                DestroyTransient(pageTexture);
                throw;
            }
            finally
            {
                DestroyTransient(sourceCopy);
            }
        }

        private static PortableRuntimeV2StageDR4ARasterComparison RenderPreparedPayloadPair(
            PortableRuntimeV2ExteriorH1PreparedPayload payload,
            IReadOnlyList<PortableRuntimeV2H1PreparedTexture> preparedTextures,
            Shader stockShader,
            Shader candidateShader,
            PortableRuntimeV2StageDR4AResult result)
        {
            if (payload == null || payload.Geometry == null || payload.Bindings == null)
                throw new InvalidOperationException("D-R4A received an incomplete Full payload.");
            GameObject root = null;
            RenderTexture target = null;
            Mesh mesh = null;
            Material[] stockMaterials = null;
            Material[] candidateMaterials = null;
            try
            {
                root = CreateTransientObject("D-R4A-FullPayload");
                MeshFilter filter = root.AddComponent<MeshFilter>();
                MeshRenderer renderer = root.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                mesh = CreatePreparedMesh(payload);
                filter.sharedMesh = mesh;
                stockMaterials = new Material[payload.Bindings.Count];
                candidateMaterials = new Material[payload.Bindings.Count];
                for (int i = 0; i < payload.Bindings.Count; i++)
                {
                    PortableRuntimeV2H1BindingDescriptor binding = payload.Bindings[i];
                    PortableRuntimeV2H1PreparedTexture texture = preparedTextures.FirstOrDefault(
                        prepared => prepared != null && prepared.Identity.StableIdentity == binding.TextureStableIdentity);
                    if (texture == null || texture.Texture == null)
                        throw new InvalidOperationException("D-R4A missing prepared texture " + binding.TextureStableIdentity + ".");
                    stockMaterials[i] = CreateMaterial(stockShader, texture.Texture);
                    candidateMaterials[i] = CreateMaterial(candidateShader, texture.Texture);
                }
                renderer.sharedMaterials = stockMaterials;

                Camera camera = root.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.aspect = 1f;
                camera.orthographicSize = 2600f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 10000f;
                Bounds bounds = mesh.bounds;
                Vector3 direction = new Vector3(0.32f, 0.24f, 0.92f).normalized;
                camera.transform.position = bounds.center - direction * 5000f;
                camera.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                target = new RenderTexture(ProofWidth, ProofHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "D-R4A-FullPayloadTarget",
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                };
                target.Create();
                camera.targetTexture = target;
                PixelCapture stockPixels = CaptureRenderer(camera, target);
                renderer.sharedMaterials = candidateMaterials;
                PixelCapture candidatePixels = CaptureRenderer(camera, target);
                return CompareCaptures(stockPixels, candidatePixels);
            }
            finally
            {
                DestroyTransient(stockMaterials);
                DestroyTransient(candidateMaterials);
                if (target != null)
                {
                    target.Release();
                    DestroyTransient(target);
                }
                DestroyTransient(mesh);
                DestroyTransient(root);
            }
        }

        private static Mesh CreatePreparedMesh(PortableRuntimeV2ExteriorH1PreparedPayload payload)
        {
            PortableRuntimeV2H1PreparedGeometry geometry = payload.Geometry;
            Mesh mesh = new Mesh { name = "D-R4A-PreparedGeometry" };
            if (geometry.VertexCount > 65535)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = geometry.Vertices;
            mesh.normals = geometry.Normals;
            mesh.uv = geometry.UVs;
            if (geometry.HasAtlasAddressingMetadata)
            {
                List<Vector4> packedAtlasRects = new List<Vector4>(geometry.VertexCount);
                for (int i = 0; i < geometry.VertexCount; i++)
                    packedAtlasRects.Add(
                        PortableRuntimeV2H1PreparedGeometry.PackAtlasRectAndWrapMode(
                            geometry.AtlasRects[i],
                            geometry.WrapModes[i]));
                mesh.SetUVs(1, packedAtlasRects);
            }
            mesh.subMeshCount = payload.Bindings.Count;
            for (int i = 0; i < payload.Bindings.Count; i++)
            {
                PortableRuntimeV2H1BindingDescriptor binding = payload.Bindings[i];
                int[] indices = new int[binding.IndexCount];
                Array.Copy(geometry.Indices, binding.IndexStart, indices, 0, binding.IndexCount);
                mesh.SetTriangles(indices, i, false);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static PixelCapture CaptureRenderer(Camera camera, RenderTexture target)
        {
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D readback = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, false);
            readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            readback.Apply(false, false);
            Color32[] pixels = readback.GetPixels32();
            Color32 clear = new Color32(0, 0, 0, 255);
            int nonClear = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].r != clear.r || pixels[i].g != clear.g || pixels[i].b != clear.b || pixels[i].a != clear.a)
                    nonClear++;
            }
            RenderTexture.active = previous;
            DestroyTransient(readback);
            return new PixelCapture
            {
                Pixels = pixels,
                NonClearPixels = nonClear,
            };
        }

        private static PortableRuntimeV2StageDR4ARasterComparison CompareCaptures(
            PixelCapture left,
            PixelCapture right)
        {
            int different = 0;
            int maximum = 0;
            int count = Mathf.Min(left.Pixels.Length, right.Pixels.Length);
            for (int i = 0; i < count; i++)
            {
                int error = MaxChannelError(left.Pixels[i], right.Pixels[i]);
                if (error != 0)
                    different++;
                maximum = Mathf.Max(maximum, error);
            }
            if (left.Pixels.Length != right.Pixels.Length)
                different++;
            return new PortableRuntimeV2StageDR4ARasterComparison
            {
                DifferentPixels = different,
                MaximumChannelError = maximum,
                NonClearPixels = Mathf.Max(left.NonClearPixels, right.NonClearPixels),
            };
        }

        private static int MaxChannelError(Color32 left, Color32 right)
        {
            return Mathf.Max(
                Mathf.Max(Mathf.Abs(left.r - right.r), Mathf.Abs(left.g - right.g)),
                Mathf.Max(Mathf.Abs(left.b - right.b), Mathf.Abs(left.a - right.a)));
        }

        private static Material CreateMaterial(Shader shader, Texture texture)
        {
            Material material = new Material(shader)
            {
                name = "D-R4A-TransientMaterial",
                mainTexture = texture,
                color = Color.white,
            };
            return material;
        }

        private static Texture2D CreateFixtureTexture()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, true, false)
            {
                name = "D-R4A-FixtureTexture",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
                anisoLevel = 1,
            };
            Color32[] pixels = new Color32[16];
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    pixels[y * 4 + x] = new Color32((byte)(40 + x * 50), (byte)(60 + y * 40), (byte)(90 + (x + y) * 20), 255);
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static Texture2D CreateSolidTexture(Color32 color)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
            {
                name = "D-R4A-SolidTexture",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                anisoLevel = 1,
            };
            texture.SetPixels32(new[] { color, color, color, color });
            texture.Apply(true, false);
            return texture;
        }

        private static Mesh CreateQuadMesh(bool reverseWinding)
        {
            return CreateQuadMesh(new Rect(0f, 0f, 1f, 1f), reverseWinding);
        }

        private static Mesh CreateQuadMesh(Rect uvRect, bool reverseWinding)
        {
            Mesh mesh = new Mesh { name = "D-R4A-FixtureQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
                new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(uvRect.xMin, uvRect.yMin),
                new Vector2(uvRect.xMax, uvRect.yMin),
                new Vector2(uvRect.xMax, uvRect.yMax),
                new Vector2(uvRect.xMin, uvRect.yMax),
            };
            mesh.triangles = reverseWinding
                ? new[] { 0, 2, 1, 0, 3, 2 }
                : new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh ReplaceQuadWinding(Mesh previous)
        {
            DestroyTransient(previous);
            return CreateQuadMesh(true);
        }

        private static Mesh CreateDepthMesh()
        {
            Mesh mesh = new Mesh { name = "D-R4A-DepthFixture" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0.0f), new Vector3(1f, -1f, 0.0f), new Vector3(1f, 1f, 0.0f), new Vector3(-1f, 1f, 0.0f),
                new Vector3(-0.45f, -0.45f, 0.25f), new Vector3(0.45f, -0.45f, 0.25f), new Vector3(0.45f, 0.45f, 0.25f), new Vector3(-0.45f, 0.45f, 0.25f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            mesh.normals = Enumerable.Repeat(Vector3.forward, 8).ToArray();
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.SetTriangles(new[] { 4, 5, 6, 4, 6, 7 }, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject CreateTransientObject(string name)
        {
            GameObject gameObject = new GameObject(name)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            gameObject.layer = 31;
            return gameObject;
        }

        private static bool RunFingerprintSelfCheck(PortableRuntimeV2StageDR4AResult result)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> records = new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>
            {
                MakeFingerprintRecord("b", "enabled=true", "mesh-b", "mat-b", "collider-b", "transform-b", "semantic-b"),
                MakeFingerprintRecord("a", "enabled=true", "mesh-a", "mat-a", "collider-a", "transform-a", "semantic-a"),
            };
            string first = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            records.Reverse();
            string orderIndependent = PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
            result.StockFingerprint = first;
            if (!string.Equals(first, orderIndependent, StringComparison.Ordinal))
            {
                AddFailure(result, "D-R4A stock fingerprint changed with enumeration order.");
                return false;
            }
            PortableRuntimeV2StageDR4AStockFingerprintRecord mutation = records[0];
            mutation.RendererState = "enabled=false";
            if (string.Equals(first, PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records), StringComparison.Ordinal))
            {
                AddFailure(result, "D-R4A stock fingerprint did not respond to renderer-state mutation.");
                return false;
            }
            return true;
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord MakeFingerprintRecord(
            string identity,
            string renderer,
            string mesh,
            string material,
            string collider,
            string transform,
            string semantic)
        {
            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = identity,
                RendererState = renderer,
                MeshIdentity = mesh,
                MaterialBindingIdentity = material,
                ColliderState = collider,
                TransformSignature = transform,
                SemanticMarkers = semantic,
            };
        }

        private static void AddFailure(PortableRuntimeV2StageDR4AResult result, string failure)
        {
            if (result.Failures == null)
                result.Failures = new List<string>();
            result.Failures.Add(failure);
            if (string.IsNullOrEmpty(result.Failure))
                result.Failure = failure;
        }

        private static void DestroyTransient(UnityEngine.Object value)
        {
            if (value != null)
                UnityEngine.Object.DestroyImmediate(value);
        }

        private static void DestroyTransient(UnityEngine.Object[] values)
        {
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                DestroyTransient(values[i]);
        }
    }
}
#endif
