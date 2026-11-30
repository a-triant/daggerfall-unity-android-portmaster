#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Builds two real-data locations through the stock editor location-layout path.
    /// The disposable Preview Scene is deliberately isolated from StreamingWorld:
    /// this command is a source-data/layout qualification aid, not streamed-lifecycle
    /// or visual-equivalence evidence.
    /// </summary>
    public static class PortableRuntimeV2RealDataLocationQualificationHarness
    {
        private const int CanonicalDaggerfallMapId = 1291010263;
        private const int MaxRegions = 100;
        private const int MaxCandidateLocationProbes = 128;
        private const int MaxLocationCells = 128;
        private const int MaxSourceModelUnitsPerLocation = 30000;
        private const long MaxSourceVertexVisitsPerLocation = 8000000;
        private const int MaxFarProxyQualificationTargets = 64;
        private const int MaxCombinedModelScanCount = 512;
        private const int QualificationCaptureWidth = 640;
        private const int QualificationCaptureHeight = 480;
        private static DFLocation farQualificationLocationOverride;
        private static string farQualificationLocationLabelOverride;
        private static bool farQualificationHasLocationOverride;

        private sealed class FarProxyCandidate
        {
            public string Name;
            public string RmbIdentity;
            public Transform Transform;
            public MeshRenderer SourceRenderer;
            public MeshFilter SourceFilter;
            public PortableRuntimeV2StockCombinedModelsTierTarget Target;
            public bool AddedTarget;
            public bool OwnershipCaptured;
            public bool MaterialsInstalled;
            public bool OriginalRendererEnabled;
            public Material[] OriginalMaterials;
            public Material[] QualificationMaterials;
            public int SourceVertices;
            public long SourceTriangles;
            public int SourceSubmeshes;
            public int SourceMaterialSlots;
            public int SourceTextureArchives;
            public int ProxyVertices;
            public long ProxyTriangles;
            public long ProxyEstimatedBytes;
            public int ProxyColorClasses;
            public PortableRuntimeV2StockCombinedModelsFarFailureReport FarFailure;
            public bool NearFirstApplied;
            public bool MidFirstApplied;
            public bool FarApplied;
            public bool MidSecondApplied;
            public bool NearSecondApplied;
            public bool FarProxyVisible;
            public bool FarProxyBuilt;
            public int FarProxySubmeshes;
            public string CityProjectionTier;
            public bool CityProjectionApplied;
            public string FailureReason;
            public string VisibilityTrace;
        }

        private sealed class LocationCandidate
        {
            public DFLocation Location;
            public string Signature;
            public int DistinctRmbNames;
        }

        private sealed class SourceMetrics
        {
            public int RmbCells;
            public int Subrecords;
            public long Exterior3dUnits;
            public long Interior3dUnits;
            public long Misc3dUnits;
            public int C1SubrecordGroups;
            public Vector3 MaximumC1GroupExtent;
            public bool HasC1Bounds;
            public Bounds C1SourceBounds;
            public long ModelDataFailures;
            public long SourceVertexVisits;
        }

        private sealed class StockMetrics
        {
            public int RmbBlockRoots;
            public int CombinedModels;
            public long CombinedVertices;
            public long CombinedTriangles;
            public long CombinedMaterialSlots;
            public long CombinedSubmeshes;
            public bool HasCombinedBounds;
            public Bounds CombinedBounds;
        }

        private sealed class DistantCityProjectionMetrics
        {
            public int FrustumCombinedModels;
            public long StockSourceSubmissions;
            public long StockSourceMaterialSlots;
            public long StockSourceVertices;
            public long StockSourceTriangles;
            public int ProjectedNearTargets;
            public int ProjectedMidTargets;
            public int ProjectedFarTargets;
            public int SampleTargetsPassingFrustum;
            public int SampleFarProxiesPassingFrustum;
            public int StockUniqueMaterials;
            public int TierPathUniqueMaterials;
            public int TierPathStockRenderers;
            public int TierPathFarProxies;
            public long TierPathSubmissions;
            public long TierPathMaterialSlots;
            public long TierPathVertices;
            public long TierPathTriangles;
            public float LargestVisibleAreaFraction;
            public float SmallestVisibleAreaFraction = 1f;
            public Vector3 CameraPosition;
            public Vector3 CameraRotationEuler;
            public float CameraFieldOfView;
            public readonly Dictionary<string, int> StockVertexAttributeLayouts = new Dictionary<string, int>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> TierPathVertexAttributeLayouts = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        private struct SharedSilhouetteColorMetrics
        {
            public int PixelCount;
            public double NearMeanR;
            public double NearMeanG;
            public double NearMeanB;
            public double FarMeanR;
            public double FarMeanG;
            public double FarMeanB;
            public double NearMeanLinearLuminance;
            public double FarMeanLinearLuminance;
            public double NearMedianLinearLuminance;
            public double FarMedianLinearLuminance;
        }

        [MenuItem("Portable Runtime V2/Real-Data/Build Disposable Location Comparison")]
        public static void BuildDisposableLocationComparison()
        {
            DaggerfallUnity dfUnity;
            ContentReader reader;
            MeshReader meshReader;
            string failure;
            if (!TryGetReadyEditorContext(out dfUnity, out reader, out meshReader, out failure))
            {
                Debug.LogError("Real-data location harness: FAIL CLOSED before creating temporary objects. " + failure);
                return;
            }

            DFLocation canonical;
            try
            {
                if (!reader.GetLocation("Daggerfall", "Daggerfall", out canonical))
                {
                    Debug.LogError("Real-data location harness: FAIL CLOSED. Canonical MAPS.BSA location Daggerfall/Daggerfall could not be read.");
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data location harness: FAIL CLOSED while reading Daggerfall/Daggerfall: " + ex.Message);
                return;
            }

            if (canonical.MapTableData.MapId != CanonicalDaggerfallMapId)
            {
                Debug.LogError(string.Format(
                    CultureInfo.InvariantCulture,
                    "Real-data location harness: FAIL CLOSED. Daggerfall/Daggerfall map ID was {0}; expected canonical ID {1}.",
                    canonical.MapTableData.MapId,
                    CanonicalDaggerfallMapId));
                return;
            }

            string canonicalSignature;
            int canonicalDistinctNames;
            try
            {
                if (!TryBuildRmbSignature(canonical, reader, out canonicalSignature, out canonicalDistinctNames, out failure))
                {
                    Debug.LogError("Real-data location harness: FAIL CLOSED. Canonical RMB signature could not be resolved: " + failure);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data location harness: FAIL CLOSED while building canonical RMB signature: " + ex.Message);
                return;
            }

            LocationCandidate second;
            int candidateProbes;
            if (!TrySelectDifferentSettlement(reader, canonical.MapTableData.MapId, canonicalSignature,
                out second, out candidateProbes, out failure))
            {
                Debug.LogError(string.Format(
                    CultureInfo.InvariantCulture,
                    "Real-data location harness: FAIL CLOSED. No second real settlement with a different resolved RMB signature was found within {0} probes. {1}",
                    candidateProbes,
                    failure));
                return;
            }

            SourceMetrics canonicalSource;
            try
            {
                if (!TryCollectSourceMetrics(canonical, reader, meshReader, out canonicalSource, out failure))
                {
                    Debug.LogError("Real-data location harness: FAIL CLOSED before layout for Daggerfall/Daggerfall. " + failure);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data location harness: FAIL CLOSED before layout for Daggerfall/Daggerfall. " + ex.Message);
                return;
            }

            SourceMetrics secondSource;
            try
            {
                if (!TryCollectSourceMetrics(second.Location, reader, meshReader, out secondSource, out failure))
                {
                    Debug.LogError("Real-data location harness: FAIL CLOSED before layout for the selected second location. " + failure);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data location harness: FAIL CLOSED before layout for the selected second location. " + ex.Message);
                return;
            }

            Scene originalActiveScene = SceneManager.GetActiveScene();
            Scene previewScene = default(Scene);
            GameObject disposableRoot = null;
            StockMetrics canonicalStock = null;
            StockMetrics secondStock = null;
            bool previewSceneCreated = false;
            bool passed = false;
            string runFailure = null;

            try
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                previewSceneCreated = previewScene.IsValid() && previewScene.isLoaded;
                if (!previewSceneCreated)
                    throw new InvalidOperationException("Unity did not create a valid disposable Preview Scene.");

                // Preview Scenes cannot be active scenes. Each disposable root
                // is moved into this scene explicitly before stock layout runs.
                disposableRoot = new GameObject("Portable Runtime V2 Real-Data Qualification (DISPOSABLE)");
                SceneManager.MoveGameObjectToScene(disposableRoot, previewScene);

                canonicalStock = BuildAndMeasureLocation(
                    canonical,
                    "Canonical Daggerfall/Daggerfall",
                    disposableRoot.transform,
                    previewScene,
                    canonical.RmbBlockCount(),
                    out failure);
                if (canonicalStock == null)
                    throw new InvalidOperationException("Canonical isolated layout failed: " + failure);

                secondStock = BuildAndMeasureLocation(
                    second.Location,
                    "Dynamic second settlement",
                    disposableRoot.transform,
                    previewScene,
                    second.Location.RmbBlockCount(),
                    out failure);
                if (secondStock == null)
                    throw new InvalidOperationException("Second isolated layout failed: " + failure);

                passed = true;
            }
            catch (Exception ex)
            {
                runFailure = ex.ToString();
            }
            finally
            {
                try
                {
                    if (disposableRoot != null)
                        UnityEngine.Object.DestroyImmediate(disposableRoot);
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Temporary hierarchy cleanup failed: " + ex.Message);
                    passed = false;
                }

                try
                {
                    if (originalActiveScene.IsValid() && originalActiveScene.isLoaded &&
                        SceneManager.GetActiveScene() != originalActiveScene)
                    {
                        if (!SceneManager.SetActiveScene(originalActiveScene))
                        {
                            runFailure = AppendFailure(runFailure, "Could not restore the previously active scene.");
                            passed = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Active-scene restoration failed: " + ex.Message);
                    passed = false;
                }

                try
                {
                    if (previewSceneCreated && previewScene.IsValid() && previewScene.isLoaded &&
                        !EditorSceneManager.ClosePreviewScene(previewScene))
                    {
                        runFailure = AppendFailure(runFailure, "Unity did not close the disposable Preview Scene.");
                        passed = false;
                    }
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Preview Scene cleanup failed: " + ex.Message);
                    passed = false;
                }
            }

            LogLocationEvidence(
                "Daggerfall/Daggerfall",
                canonical,
                canonicalSignature,
                canonicalDistinctNames,
                canonicalSource,
                canonicalStock);
            LogLocationEvidence(
                second.Location.RegionName + "/" + second.Location.Name,
                second.Location,
                second.Signature,
                second.DistinctRmbNames,
                secondSource,
                secondStock);

            if (passed)
            {
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "Real-data location harness: PASS; evidence=isolated Editor location layouts; dynamicCandidateProbes={0}; signaturesDifferent={1}; activeSceneRestored={2}; previewSceneClosed={3}; StreamingWorldLifecycle=NOT_EXERCISED; visualEquivalence=NOT_EXERCISED; sceneOrAssetSaved=false.",
                    candidateProbes,
                    !string.Equals(canonicalSignature, second.Signature, StringComparison.Ordinal),
                    originalActiveScene.IsValid() && SceneManager.GetActiveScene() == originalActiveScene,
                    !previewScene.IsValid() || !previewScene.isLoaded));
            }
            else
            {
                Debug.LogError("Real-data location harness: FAIL; isolated Editor layout evidence is incomplete. " +
                    (runFailure ?? "Unknown failure."));
            }
        }

        [MenuItem("Portable Runtime V2/Real-Data/Qualify Second Settlement FAR Proxies (Disposable)")]
        public static void QualifySecondSettlementStockFarProxies()
        {
            DaggerfallUnity dfUnity;
            ContentReader reader;
            MeshReader meshReader;
            string failure;
            if (!TryGetReadyEditorContext(out dfUnity, out reader, out meshReader, out failure))
            {
                Debug.LogError("Real-data second-settlement FAR harness: FAIL CLOSED before creating temporary objects. " + failure);
                return;
            }

            DFLocation canonical;
            if (!reader.GetLocation("Daggerfall", "Daggerfall", out canonical) ||
                canonical.MapTableData.MapId != CanonicalDaggerfallMapId)
            {
                Debug.LogError("Real-data second-settlement FAR harness: canonical Daggerfall/Daggerfall identity could not be verified.");
                return;
            }

            string canonicalSignature;
            int canonicalDistinctNames;
            if (!TryBuildRmbSignature(canonical, reader, out canonicalSignature, out canonicalDistinctNames, out failure))
            {
                Debug.LogError("Real-data second-settlement FAR harness: canonical source signature failed: " + failure);
                return;
            }

            LocationCandidate second;
            int candidateProbes;
            if (!TrySelectDifferentSettlement(reader, canonical.MapTableData.MapId, canonicalSignature,
                out second, out candidateProbes, out failure))
            {
                Debug.LogError(string.Format(CultureInfo.InvariantCulture,
                    "Real-data second-settlement FAR harness: no suitable location within {0} probes. {1}",
                    candidateProbes, failure));
                return;
            }

            farQualificationLocationOverride = second.Location;
            farQualificationLocationLabelOverride = second.Location.RegionName + "/" + second.Location.Name;
            farQualificationHasLocationOverride = true;
            try
            {
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "Real-data second-settlement FAR selection: location={0}; mapId={1}; dynamicCandidateProbes={2}; distinctResolvedRmbNames={3}; differentFromDaggerfallSignature=true.",
                    farQualificationLocationLabelOverride,
                    second.Location.MapTableData.MapId,
                    candidateProbes,
                    second.DistinctRmbNames));
                QualifyStockFarProxies();
            }
            finally
            {
                farQualificationLocationOverride = default(DFLocation);
                farQualificationLocationLabelOverride = null;
                farQualificationHasLocationOverride = false;
            }
        }

        [MenuItem("Portable Runtime V2/Real-Data/Qualify Stock FAR Proxies (Disposable)")]
        public static void QualifyStockFarProxies()
        {
            DaggerfallUnity dfUnity;
            ContentReader reader;
            MeshReader meshReader;
            string failure;
            if (!TryGetReadyEditorContext(out dfUnity, out reader, out meshReader, out failure))
            {
                Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED before creating temporary objects. " + failure);
                return;
            }

            DFLocation canonical = farQualificationLocationOverride;
            string qualificationLocationLabel = string.IsNullOrEmpty(farQualificationLocationLabelOverride)
                ? "Daggerfall/Daggerfall"
                : farQualificationLocationLabelOverride;
            try
            {
                if (!farQualificationHasLocationOverride && !reader.GetLocation("Daggerfall", "Daggerfall", out canonical))
                {
                    Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED. The requested MAPS.BSA location record was unavailable.");
                    return;
                }
                if (!HasBoundedExterior(canonical) ||
                    (!farQualificationHasLocationOverride && canonical.MapTableData.MapId != CanonicalDaggerfallMapId))
                {
                    Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED. The selected MAPS.BSA record was outside the bounded exterior limits or the canonical Daggerfall/Daggerfall map ID changed.");
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED while reading the selected location: " + ex.Message);
                return;
            }

            SourceMetrics canonicalSource;
            try
            {
                if (!TryCollectSourceMetrics(canonical, reader, meshReader, out canonicalSource, out failure))
                {
                    Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED before layout. " + failure);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Real-data FAR proxy harness: FAIL CLOSED during bounded source preflight: " + ex.Message);
                return;
            }

            Scene originalActiveScene = SceneManager.GetActiveScene();
            Scene previewScene = default(Scene);
            GameObject disposableLocation = null;
            bool previewSceneCreated = false;
            bool qualificationGateStarted = false;
            bool passed = false;
            string runFailure = null;
            StockMetrics stock = null;
            List<FarProxyCandidate> candidates = new List<FarProxyCandidate>(MaxFarProxyQualificationTargets);
            int totalStockCombinedModels = 0;
            long sampleStockSubmeshes = 0;
            long sampleStockMaterialSlots = 0;
            int sampleOwnershipCaptures = 0;
            int farProxyOneSubmeshSubmissions = 0;
            int liveProxiesAtFarPeak = 0;
            long estimatedProxyBytesAtFarPeak = 0;
            int successfulBuilds = 0;
            int failedBuilds = 0;
            int deniedBuilds = 0;
            string visualCapturePath = null;
            string visualCaptureSummary = "NOT_CAPTURED";
            string multiProxyCapturePath = null;
            string multiProxyCaptureSummary = "NOT_CAPTURED";
            bool projectionPassed = false;
            bool multiProxyCapturePassed = false;

            try
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                previewSceneCreated = previewScene.IsValid() && previewScene.isLoaded;
                if (!previewSceneCreated)
                    throw new InvalidOperationException("Unity did not create a valid disposable Preview Scene.");

                disposableLocation = new GameObject("Portable Runtime V2 FAR Proxy Qualification (DISPOSABLE)");
                SceneManager.MoveGameObjectToScene(disposableLocation, previewScene);
                DaggerfallLocation locationComponent = disposableLocation.AddComponent<DaggerfallLocation>();
                locationComponent.SetLocation(canonical, true);
                if (locationComponent.Summary.MapID != canonical.MapTableData.MapId ||
                    !locationComponent.Summary.LegacyLocation.Loaded)
                    throw new InvalidOperationException("Stock DaggerfallLocation did not seal " + qualificationLocationLabel + ".");

                stock = MeasureStockLayout(disposableLocation.transform);
                totalStockCombinedModels = stock.CombinedModels;
                List<Transform> allCityCombinedModels = FindAllStockCombinedModels(disposableLocation.transform);
                List<Transform> stockCombinedModels = SelectFarProxyQualificationTargets(allCityCombinedModels);
                int selectedCount = stockCombinedModels.Count;
                for (int i = 0; i < selectedCount; i++)
                {
                    Transform combined = stockCombinedModels[i];
                    FarProxyCandidate candidate = new FarProxyCandidate();
                    candidate.Name = BuildTransformPath(combined);
                    candidate.RmbIdentity = GetCombinedRmbIdentity(combined);
                    candidate.Transform = combined;
                    candidate.SourceRenderer = combined.GetComponent<MeshRenderer>();
                    candidate.SourceFilter = combined.GetComponent<MeshFilter>();
                    candidate.OriginalRendererEnabled = candidate.SourceRenderer != null && candidate.SourceRenderer.enabled;
                    Mesh sourceMesh = candidate.SourceFilter == null ? null : candidate.SourceFilter.sharedMesh;
                    candidate.SourceVertices = sourceMesh == null ? 0 : sourceMesh.vertexCount;
                    candidate.SourceTriangles = CountMeshTriangles(sourceMesh);
                    candidate.SourceSubmeshes = sourceMesh == null ? 0 : sourceMesh.subMeshCount;
                    candidate.OriginalMaterials = candidate.SourceRenderer == null
                        ? null
                        : candidate.SourceRenderer.sharedMaterials;
                    candidate.SourceMaterialSlots = candidate.OriginalMaterials == null
                        ? 0
                        : candidate.OriginalMaterials.Length;
                    candidate.SourceTextureArchives = CountEffectiveTextureArchives(combined);
                    sampleStockSubmeshes += candidate.SourceSubmeshes;
                    sampleStockMaterialSlots += candidate.SourceMaterialSlots;
                    candidates.Add(candidate);
                }

                int pendingBuildsAtStart = PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount;
                if (pendingBuildsAtStart != 0)
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "The target FAR build queue was not empty at harness start ({0} pending); refusing to drain work outside this disposable sample.",
                        pendingBuildsAtStart));

                int liveProxyBaseline = PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount;
                long proxyBytesBaseline = PortableRuntimeV2StockCombinedModelsTierTarget.ReservedFarProxyBytes;
                int successfulBuildBaseline = PortableRuntimeV2StockCombinedModelsTierTarget.SuccessfulFarProxyBuilds;
                int failedBuildBaseline = PortableRuntimeV2StockCombinedModelsTierTarget.FailedFarProxyBuilds;
                int deniedBuildBaseline = PortableRuntimeV2StockCombinedModelsTierTarget.DeniedFarProxyBuilds;
                Shader rkStaticShader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);

                for (int i = 0; i < candidates.Count; i++)
                {
                    FarProxyCandidate candidate = candidates[i];
                    if (candidate.SourceRenderer == null || candidate.SourceFilter == null ||
                        candidate.SourceFilter.sharedMesh == null ||
                        combinedDaggerfallMesh(candidate.Transform) == null)
                    {
                        SetCandidateFailure(candidate, "Stock CombinedModels lacked an active MeshRenderer, readable source Mesh, or DaggerfallMesh component.");
                        continue;
                    }
                    if (rkStaticShader == null || !rkStaticShader.isSupported)
                    {
                        SetCandidateFailure(candidate, "RK3326 static shader is missing or unsupported in this Editor graphics configuration.");
                        continue;
                    }
                    if (!TryInstallQualificationMaterials(candidate, rkStaticShader, out failure))
                    {
                        SetCandidateFailure(candidate, failure);
                        continue;
                    }

                    candidate.Target = candidate.Transform.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                    if (candidate.Target == null)
                    {
                        candidate.Target = candidate.Transform.gameObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                        candidate.AddedTarget = true;
                    }
                }

                // Add qualification components while their gate is closed so
                // their normal lifecycle callback cannot register disposable
                // PreviewScene objects with the production profile owner.
                PortableRuntimeV2StockCombinedModelsTierTarget.BeginEditorQualification();
                qualificationGateStarted = true;

                for (int i = 0; i < candidates.Count; i++)
                {
                    FarProxyCandidate candidate = candidates[i];
                    if (candidate.Target == null || !candidate.MaterialsInstalled)
                        continue;
                    Bounds capturedBounds;
                    if (!candidate.Target.TryBeginTierOwnershipForDiagnostics(
                        out capturedBounds, out candidate.FarFailure))
                    {
                        SetCandidateFailure(candidate,
                            "Target rejected ownership: " + FormatFarFailure(candidate.FarFailure));
                        continue;
                    }
                    candidate.OwnershipCaptured = true;
                    sampleOwnershipCaptures++;
                }

                ApplyTierToCapturedCandidates(candidates, PortableRuntimeV2ScreenSpaceTier.Near,
                    "Near-1", delegate(FarProxyCandidate candidate, bool applied) { candidate.NearFirstApplied = applied; });
                ApplyTierToCapturedCandidates(candidates, PortableRuntimeV2ScreenSpaceTier.Mid,
                    "Mid-1", delegate(FarProxyCandidate candidate, bool applied) { candidate.MidFirstApplied = applied; });
                ApplyTierToCapturedCandidates(candidates, PortableRuntimeV2ScreenSpaceTier.Far,
                    "Far", delegate(FarProxyCandidate candidate, bool applied) { candidate.FarApplied = applied; });

                int buildDrainLimit = candidates.Count;
                int drainedBuilds = 0;
                while (PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount > 0 &&
                    drainedBuilds < buildDrainLimit)
                {
                    PortableRuntimeV2StockCombinedModelsTierTarget.ProcessOnePendingFarBuild();
                    drainedBuilds++;
                }
                if (PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount != 0)
                    throw new InvalidOperationException("FAR build queue did not drain within the selected target bound.");

                successfulBuilds = Math.Max(0,
                    PortableRuntimeV2StockCombinedModelsTierTarget.SuccessfulFarProxyBuilds - successfulBuildBaseline);
                failedBuilds = Math.Max(0,
                    PortableRuntimeV2StockCombinedModelsTierTarget.FailedFarProxyBuilds - failedBuildBaseline);
                deniedBuilds = Math.Max(0,
                    PortableRuntimeV2StockCombinedModelsTierTarget.DeniedFarProxyBuilds - deniedBuildBaseline);

                for (int i = 0; i < candidates.Count; i++)
                {
                    FarProxyCandidate candidate = candidates[i];
                    if (!candidate.OwnershipCaptured)
                        continue;

                    candidate.FarProxyVisible = TryReadFarProxyState(
                        candidate.Target,
                        out candidate.FarProxySubmeshes);
                    candidate.FarProxyBuilt = TryReadFarProxyMesh(candidate.Target, out int builtSubmeshes);
                    if (candidate.FarProxyBuilt && builtSubmeshes == 1)
                    {
                        candidate.FarProxySubmeshes = builtSubmeshes;
                        farProxyOneSubmeshSubmissions++;
                        RecordProxyMetrics(candidate);
                    }
                    else if (candidate.FarProxyBuilt)
                        SetCandidateFailure(candidate, "A FAR renderer was published, but its generated mesh did not have exactly one submesh.");
                    else
                    {
                        candidate.FarFailure = candidate.Target.LastFarFailure;
                        string aggregateReason = "Exact target result: " + FormatFarFailure(candidate.FarFailure);
                        SetCandidateFailure(candidate,
                            "FAR request completed without proxy publication; stock renderer stayed visible. " + aggregateReason);
                    }
                    AppendVisibilityState(candidate, "Far", candidate.FarProxyVisible);
                }
                liveProxiesAtFarPeak = Math.Max(0,
                    PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount - liveProxyBaseline);
                estimatedProxyBytesAtFarPeak = Math.Max(0L,
                    PortableRuntimeV2StockCombinedModelsTierTarget.ReservedFarProxyBytes - proxyBytesBaseline);

                FarProxyCandidate visualCandidate = FindVisualCaptureCandidate(candidates);
                if (visualCandidate != null)
                {
                    if (TryCaptureNearMidFarComparison(
                        disposableLocation.transform,
                        visualCandidate,
                        out visualCapturePath,
                        out visualCaptureSummary,
                        out failure))
                    {
                        Debug.Log("Real-data FAR proxy visual capture: " + visualCaptureSummary + "; image=" + visualCapturePath + ".");
                    }
                    else
                    {
                        visualCaptureSummary = "FAILED: " + failure;
                        SetCandidateFailure(visualCandidate, "Near/Mid/Far camera capture failed: " + failure);
                    }
                }
                else
                {
                    visualCaptureSummary = "FAILED: no captured one-submesh FAR candidate was available.";
                }

                if (TryCaptureMultipleFarProxies(candidates,
                    out multiProxyCapturePath, out multiProxyCaptureSummary, out failure))
                {
                    multiProxyCapturePassed = true;
                    Debug.Log("Real-data multi-proxy FAR visual capture: " + multiProxyCaptureSummary + "; image=" + multiProxyCapturePath + ".");
                }
                else
                {
                    multiProxyCaptureSummary = "FAILED: " + failure;
                    runFailure = AppendFailure(runFailure, "Multi-proxy FAR visual capture failed: " + failure);
                    passed = false;
                }

                DistantCityProjectionMetrics distantCityProjection;
                if (TryMeasureDistantCityProjection(
                    disposableLocation.transform,
                    allCityCombinedModels,
                    candidates,
                    out distantCityProjection,
                    out failure))
                {
                    projectionPassed = true;
                    Debug.Log(FormatDistantCityProjection(distantCityProjection, allCityCombinedModels.Count));
                }
                else
                {
                    runFailure = AppendFailure(runFailure, "Distant-city structural projection failed: " + failure);
                    passed = false;
                }

                ApplyTierToCapturedCandidates(candidates, PortableRuntimeV2ScreenSpaceTier.Mid,
                    "Mid-2", delegate(FarProxyCandidate candidate, bool applied) { candidate.MidSecondApplied = applied; });
                ApplyTierToCapturedCandidates(candidates, PortableRuntimeV2ScreenSpaceTier.Near,
                    "Near-2", delegate(FarProxyCandidate candidate, bool applied) { candidate.NearSecondApplied = applied; });

                passed = projectionPassed && multiProxyCapturePassed && sampleOwnershipCaptures > 0 && farProxyOneSubmeshSubmissions > 0 &&
                    !string.IsNullOrEmpty(visualCapturePath) && !string.IsNullOrEmpty(multiProxyCapturePath);
                if (!passed)
                {
                    if (string.IsNullOrEmpty(runFailure))
                        runFailure = "No complete stock target produced a visible one-submesh FAR proxy, a Near/Mid/Far camera capture, and a valid distant-city projection; see per-target results below.";
                }
            }
            catch (Exception ex)
            {
                runFailure = ex.ToString();
                passed = false;
            }
            finally
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    FarProxyCandidate candidate = candidates[i];
                    try
                    {
                        CleanupFarProxyCandidate(candidate);
                    }
                    catch (Exception ex)
                    {
                        runFailure = AppendFailure(runFailure,
                            "Candidate cleanup failed for " + CandidateName(candidate) + ": " + ex.Message);
                        passed = false;
                    }
                }

                if (qualificationGateStarted)
                {
                    try
                    {
                        PortableRuntimeV2StockCombinedModelsTierTarget.EndEditorQualification();
                    }
                    catch (Exception ex)
                    {
                        runFailure = AppendFailure(runFailure, "Editor qualification gate cleanup failed: " + ex.Message);
                        passed = false;
                    }
                }

                try
                {
                    if (disposableLocation != null)
                        UnityEngine.Object.DestroyImmediate(disposableLocation);
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Temporary stock location cleanup failed: " + ex.Message);
                    passed = false;
                }

                try
                {
                    if (originalActiveScene.IsValid() && originalActiveScene.isLoaded &&
                        SceneManager.GetActiveScene() != originalActiveScene &&
                        !SceneManager.SetActiveScene(originalActiveScene))
                    {
                        runFailure = AppendFailure(runFailure, "Could not restore the previously active scene.");
                        passed = false;
                    }
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Active-scene restoration failed: " + ex.Message);
                    passed = false;
                }

                try
                {
                    if (previewSceneCreated && previewScene.IsValid() && previewScene.isLoaded &&
                        !EditorSceneManager.ClosePreviewScene(previewScene))
                    {
                        runFailure = AppendFailure(runFailure, "Unity did not close the disposable Preview Scene.");
                        passed = false;
                    }
                }
                catch (Exception ex)
                {
                    runFailure = AppendFailure(runFailure, "Preview Scene cleanup failed: " + ex.Message);
                    passed = false;
                }
            }

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Real-data FAR proxy qualification [{0}]: {1}; actualStockCombinedModels={2}; fullLocationTargets={3}/{4}; sampleSelection=all-stock-CombinedModels; sampleSourceSubmeshes={5}; sampleSourceMaterialSlots={6}; ownershipCaptured={7}; successfulFarBuilds={8}; failedFarBuilds={9}; deniedFarBuilds={10}; visibleFarProxyObjectsAtPeak={11}; visibleFarOneSubmeshSubmissions={12}; estimatedProxyBytesReservedAtPeak={13}; nearMidFarCameraCapture={14}; captureImage={15}; multiProxyCityCapture={16}; multiProxyImage={17}; pendingBuildsAfterCleanup={18}; liveProxyObjectsAfterCleanup={19}; reservedProxyBytesAfterCleanup={20}; sceneOrAssetSaved=false; StreamingWorldLifecycle=NOT_EXERCISED.",
                passed ? "PASS" : "INCOMPLETE",
                qualificationLocationLabel,
                totalStockCombinedModels,
                candidates.Count,
                MaxFarProxyQualificationTargets,
                sampleStockSubmeshes,
                sampleStockMaterialSlots,
                sampleOwnershipCaptures,
                successfulBuilds,
                failedBuilds,
                deniedBuilds,
                liveProxiesAtFarPeak,
                farProxyOneSubmeshSubmissions,
                estimatedProxyBytesAtFarPeak,
                visualCaptureSummary,
                string.IsNullOrEmpty(visualCapturePath) ? "none" : visualCapturePath,
                multiProxyCaptureSummary,
                string.IsNullOrEmpty(multiProxyCapturePath) ? "none" : multiProxyCapturePath,
                PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount,
                PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount,
                PortableRuntimeV2StockCombinedModelsTierTarget.ReservedFarProxyBytes));

            if (stock != null)
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "Real-data FAR proxy stock source [{0}]: RMBRoots={1}; CombinedModels={2}; vertices={3}; triangles={4}; sourceSubmeshes={5}; sourceMaterialSlots={6}; CombinedBounds={7}.",
                    qualificationLocationLabel,
                    stock.RmbBlockRoots,
                    stock.CombinedModels,
                    stock.CombinedVertices,
                    stock.CombinedTriangles,
                    stock.CombinedSubmeshes,
                    stock.CombinedMaterialSlots,
                    FormatBounds(stock.CombinedBounds, stock.HasCombinedBounds)));

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Real-data FAR proxy source preflight: RMBCells={0}; exteriorModelUnits={1}; miscModelUnits={2}; sourceVertexVisits={3}; sourceWorkLimits={4} model units/{5} vertex visits; C1 bounds are source census only.",
                canonicalSource.RmbCells,
                canonicalSource.Exterior3dUnits,
                canonicalSource.Misc3dUnits,
                canonicalSource.SourceVertexVisits,
                MaxSourceModelUnitsPerLocation,
                MaxSourceVertexVisitsPerLocation));

            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "Real-data FAR proxy sample [{0}]: rmbIdentity={1}; sourceVertices={2}; sourceTriangles={3}; sourceSubmeshes={4}; sourceMaterialSlots={5}; effectiveTextureArchives={6}; eligibilityPrimary={7}; eligibilitySecondary={8}; eligibilitySlot={9}; builderFailure={10}; ownershipCaptured={11}; Near-1={12}; Mid-1={13}; FarRequest={14}; FarVisible={15}; FarProxySubmeshes={16}; proxyVertices={17}; proxyTriangles={18}; proxyDuplicatedVertices={19}; proxyEstimatedBytes={20}; proxyColorClasses={21}; Mid-2={22}; Near-2={23}; cityProjectionTier={24}; cityProjectionApplied={25}; visibilityTrace={26}; failureReason={27}.",
                    CandidateName(candidate),
                    string.IsNullOrEmpty(candidate.RmbIdentity) ? "unavailable" : candidate.RmbIdentity,
                    candidate.SourceVertices,
                    candidate.SourceTriangles,
                    candidate.SourceSubmeshes,
                    candidate.SourceMaterialSlots,
                    candidate.SourceTextureArchives,
                    candidate.FarFailure.Primary,
                    FormatFarSecondaryReasons(candidate.FarFailure),
                    candidate.FarFailure.SlotIndex,
                    candidate.FarFailure.MeshFailure,
                    candidate.OwnershipCaptured,
                    candidate.NearFirstApplied,
                    candidate.MidFirstApplied,
                    candidate.FarApplied,
                    candidate.FarProxyVisible,
                    candidate.FarProxySubmeshes,
                    candidate.ProxyVertices,
                    candidate.ProxyTriangles,
                    Math.Max(0, candidate.ProxyVertices - candidate.SourceVertices),
                    candidate.ProxyEstimatedBytes,
                    candidate.ProxyColorClasses,
                    candidate.MidSecondApplied,
                    candidate.NearSecondApplied,
                    string.IsNullOrEmpty(candidate.CityProjectionTier) ? "outside-frustum-or-uncaptured" : candidate.CityProjectionTier,
                    candidate.CityProjectionApplied,
                    string.IsNullOrEmpty(candidate.VisibilityTrace) ? "unavailable" : candidate.VisibilityTrace,
                string.IsNullOrEmpty(candidate.FailureReason) ? "none" : candidate.FailureReason));
            }

            LogWholeLocationFarCensus(candidates, stock);

            if (!passed)
                Debug.LogError("Real-data FAR proxy qualification: INCOMPLETE; " + (runFailure ?? "No successful FAR proxy submission."));
        }

        private static void LogWholeLocationFarCensus(
            List<FarProxyCandidate> candidates,
            StockMetrics stock)
        {
            if (candidates == null || stock == null)
                return;

            int eligibleTargets = 0;
            int successfulTargets = 0;
            long eligibleSubmeshes = 0;
            long eligibleTriangles = 0;
            long successfulSubmeshes = 0;
            long successfulTriangles = 0;
            long proxyBytes = 0;
            long proxySourceVertices = 0;
            long proxyVertices = 0;
            long fullEligibleProjection = 0;
            long successfullyBuiltProjection = 0;
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> reasonTargets =
                new Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int>();
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, long> reasonSubmeshes =
                new Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, long>();
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> secondaryTargets =
                new Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int>();

            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (candidate.OwnershipCaptured)
                {
                    eligibleTargets++;
                    eligibleSubmeshes += candidate.SourceSubmeshes;
                    eligibleTriangles += candidate.SourceTriangles;
                    fullEligibleProjection += 1;
                }
                else
                {
                    fullEligibleProjection += candidate.SourceSubmeshes;
                    RecordCensusReason(candidate.FarFailure.Primary, candidate.SourceSubmeshes,
                        reasonTargets, reasonSubmeshes);
                }

                Array reasonValues = Enum.GetValues(typeof(PortableRuntimeV2StockCombinedModelsFarFailureReason));
                for (int reasonIndex = 0; reasonIndex < reasonValues.Length; reasonIndex++)
                {
                    PortableRuntimeV2StockCombinedModelsFarFailureReason reason =
                        (PortableRuntimeV2StockCombinedModelsFarFailureReason)reasonValues.GetValue(reasonIndex);
                    if (reason == candidate.FarFailure.Primary || !candidate.FarFailure.HasReason(reason))
                        continue;
                    int oldCount;
                    secondaryTargets.TryGetValue(reason, out oldCount);
                    secondaryTargets[reason] = oldCount + 1;
                }

                if (candidate.FarProxyBuilt)
                {
                    successfulTargets++;
                    successfulSubmeshes += candidate.SourceSubmeshes;
                    successfulTriangles += candidate.SourceTriangles;
                    proxyBytes += candidate.ProxyEstimatedBytes;
                    proxySourceVertices += candidate.SourceVertices;
                    proxyVertices += candidate.ProxyVertices;
                    successfullyBuiltProjection += 1;
                }
                else
                {
                    successfullyBuiltProjection += candidate.SourceSubmeshes;
                    if (candidate.OwnershipCaptured)
                        RecordCensusReason(candidate.FarFailure.Primary, candidate.SourceSubmeshes,
                            reasonTargets, reasonSubmeshes);
                }
            }

            long fullProjectedSaved = stock.CombinedSubmeshes - fullEligibleProjection;
            double fullProjectedReduction = stock.CombinedSubmeshes <= 0
                ? 0.0
                : 100.0 * fullProjectedSaved / stock.CombinedSubmeshes;
            long successfulSaved = stock.CombinedSubmeshes - successfullyBuiltProjection;
            double successfulReduction = stock.CombinedSubmeshes <= 0
                ? 0.0
                : 100.0 * successfulSaved / stock.CombinedSubmeshes;
            double rendererCoverage = candidates.Count == 0 ? 0.0 : 100.0 * eligibleTargets / candidates.Count;
            double submeshCoverage = stock.CombinedSubmeshes == 0 ? 0.0 : 100.0 * eligibleSubmeshes / stock.CombinedSubmeshes;
            double triangleCoverage = stock.CombinedTriangles == 0 ? 0.0 : 100.0 * eligibleTriangles / stock.CombinedTriangles;
            long vertexGrowth = proxyVertices - proxySourceVertices;
            string rejectionHistogram = FormatCensusHistogram(reasonTargets, reasonSubmeshes);
            string secondaryHistogram = FormatCensusCounts(secondaryTargets);

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Real-data full-location FAR census [STRUCTURAL; no draw/FPS measurement]: stockCombinedModels={0}; ownerEligibleTargets={1}; ownerIneligibleTargets={2}; ownerEligibilityCoverageRenderers={3:F1}%; sourceSubmeshesEligible={4}/{5}; sourceSubmeshCoverage={6:F1}%; sourceTrianglesEligible={7}/{8}; triangleCoverage={9:F1}%; hypotheticalAllEligibleFarProjections={10}; hypotheticalRemainingStockSubmissions={11}; hypotheticalResultSubmissions={12}; hypotheticalReduction={13} ({14:F2}%); actuallyBuiltFarTargets={15}; actuallyBuiltFarSourceSubmeshes={16}; actualResultSubmissionsAfterBuildFailures={17}; actualReduction={18} ({19:F2}%); proxyEstimatedBytes={20}; proxySourceVertices={21}; proxyOutputVertices={22}; proxyDuplicationVertices={23}; proxyBytesPerSavedSubmission={24:F1}; primaryRejectionHistogram={25}; secondaryRejectionCounts={26}.",
                candidates.Count,
                eligibleTargets,
                candidates.Count - eligibleTargets,
                rendererCoverage,
                eligibleSubmeshes,
                stock.CombinedSubmeshes,
                submeshCoverage,
                eligibleTriangles,
                stock.CombinedTriangles,
                triangleCoverage,
                eligibleTargets,
                stock.CombinedSubmeshes - eligibleSubmeshes,
                fullEligibleProjection,
                fullProjectedSaved,
                fullProjectedReduction,
                successfulTargets,
                successfulSubmeshes,
                successfullyBuiltProjection,
                successfulSaved,
                successfulReduction,
                proxyBytes,
                proxySourceVertices,
                proxyVertices,
                vertexGrowth,
                successfulSaved <= 0 ? 0.0 : (double)proxyBytes / successfulSaved / 1024.0,
                rejectionHistogram,
                secondaryHistogram));
        }

        private static void RecordCensusReason(
            PortableRuntimeV2StockCombinedModelsFarFailureReason reason,
            long sourceSubmeshes,
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> targets,
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, long> submeshes)
        {
            if (reason == PortableRuntimeV2StockCombinedModelsFarFailureReason.None)
                return;
            int targetCount;
            long submeshCount;
            targets.TryGetValue(reason, out targetCount);
            submeshes.TryGetValue(reason, out submeshCount);
            targets[reason] = targetCount + 1;
            submeshes[reason] = submeshCount + sourceSubmeshes;
        }

        private static string FormatCensusHistogram(
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> targets,
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, long> submeshes)
        {
            StringBuilder result = new StringBuilder();
            foreach (KeyValuePair<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> pair in targets)
            {
                if (result.Length > 0)
                    result.Append('|');
                long affectedSubmeshes;
                submeshes.TryGetValue(pair.Key, out affectedSubmeshes);
                result.Append(pair.Key).Append(':').Append(pair.Value)
                    .Append(" targets/").Append(affectedSubmeshes).Append(" submeshes");
            }
            return result.Length == 0 ? "none" : result.ToString();
        }

        private static string FormatCensusCounts(
            Dictionary<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> counts)
        {
            StringBuilder result = new StringBuilder();
            foreach (KeyValuePair<PortableRuntimeV2StockCombinedModelsFarFailureReason, int> pair in counts)
            {
                if (result.Length > 0)
                    result.Append('|');
                result.Append(pair.Key).Append(':').Append(pair.Value);
            }
            return result.Length == 0 ? "none" : result.ToString();
        }

        private static DaggerfallMesh combinedDaggerfallMesh(Transform combined)
        {
            return combined == null ? null : combined.GetComponent<DaggerfallMesh>();
        }

        private static List<Transform> FindAllStockCombinedModels(Transform locationRoot)
        {
            List<Transform> combinedModels = new List<Transform>(MaxCombinedModelScanCount);
            Transform[] allTransforms = locationRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                if (combinedModels.Count >= MaxCombinedModelScanCount)
                    break;
                Transform blockRoot = allTransforms[i];
                if (!IsStockRmbRoot(blockRoot.name))
                    continue;
                Transform models = FindDirectChild(blockRoot, "Models");
                if (models == null)
                    continue;
                for (int childIndex = 0; childIndex < models.childCount; childIndex++)
                {
                    Transform combined = models.GetChild(childIndex);
                    if (combined != null && string.Equals(combined.name, "CombinedModels", StringComparison.Ordinal))
                        combinedModels.Add(combined);
                    if (combinedModels.Count >= MaxCombinedModelScanCount)
                        break;
                }
            }
            return combinedModels;
        }

        private static List<Transform> SelectFarProxyQualificationTargets(List<Transform> allCombinedModels)
        {
            if (allCombinedModels == null)
                return new List<Transform>();
            int count = Mathf.Min(allCombinedModels.Count, MaxFarProxyQualificationTargets);
            List<Transform> fullLocation = new List<Transform>(count);
            for (int i = 0; i < count; i++)
                fullLocation.Add(allCombinedModels[i]);
            return fullLocation;
        }

        private static long CountMeshTriangles(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            long triangles = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                triangles += (long)mesh.GetIndexCount(i) / 3L;
            return triangles;
        }

        /// <summary>
        /// Measures a reproducible outside-city view against the real stock
        /// CombinedModels bounds. This is deliberately a frustum/AABB structural
        /// projection: it does not render the scene and does not model occlusion.
        /// </summary>
        private static bool TryMeasureDistantCityProjection(
            Transform locationRoot,
            List<Transform> allCityCombinedModels,
            List<FarProxyCandidate> candidates,
            out DistantCityProjectionMetrics metrics,
            out string failure)
        {
            metrics = null;
            failure = null;
            if (locationRoot == null || allCityCombinedModels == null || allCityCombinedModels.Count == 0)
                return Fail("The disposable location had no stock CombinedModels for the distant-city projection.", out failure);

            Bounds cityBounds = default(Bounds);
            bool hasCityBounds = false;
            for (int i = 0; i < allCityCombinedModels.Count; i++)
            {
                Transform combined = allCityCombinedModels[i];
                MeshRenderer renderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                MeshFilter filter = combined == null ? null : combined.GetComponent<MeshFilter>();
                if (renderer == null || filter == null || filter.sharedMesh == null ||
                    !combined.gameObject.activeInHierarchy || !IsFiniteBounds(renderer.bounds))
                    continue;

                if (!hasCityBounds)
                {
                    cityBounds = renderer.bounds;
                    hasCityBounds = true;
                }
                else
                {
                    cityBounds.Encapsulate(renderer.bounds);
                }
            }
            if (!hasCityBounds || cityBounds.extents.sqrMagnitude <= 0.0001f)
                return Fail("The real city CombinedModels did not provide finite non-zero renderer bounds.", out failure);

            GameObject cameraObject = null;
            try
            {
                cameraObject = new GameObject("Portable Runtime V2 Distant City Projection Camera (DISPOSABLE)");
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(cameraObject, locationRoot.gameObject.scene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = Mathf.Max(5000f, cityBounds.size.magnitude * 4f);
                camera.aspect = (float)QualificationCaptureWidth / QualificationCaptureHeight;
                camera.pixelRect = new Rect(0f, 0f, QualificationCaptureWidth, QualificationCaptureHeight);

                Plane[] planes = new Plane[6];
                int bestPriority = int.MaxValue;
                int bestScore = int.MaxValue;
                int bestVisibleCount = 0;
                int bestFarProxyCount = 0;
                float bestFov = 0f;
                Vector3 bestPosition = Vector3.zero;
                Vector3 bestLookAt = Vector3.zero;
                bool exactSection37Pose = false;
                float[] fovCandidates = { 4f, 6f, 8f, 10f, 12f, 16f, 20f, 24f };
                Vector3 min = cityBounds.min;
                Vector3 max = cityBounds.max;
                Vector3 size = cityBounds.size;
                Vector3 center = cityBounds.center;
                List<Vector3> lookAtPoints = new List<Vector3>(4 + (candidates == null ? 0 : candidates.Count));
                lookAtPoints.Add(new Vector3(min.x + size.x * 0.30f, center.y, min.z + size.z * 0.30f));
                lookAtPoints.Add(new Vector3(max.x - size.x * 0.30f, center.y, min.z + size.z * 0.30f));
                lookAtPoints.Add(new Vector3(max.x - size.x * 0.30f, center.y, max.z - size.z * 0.30f));
                lookAtPoints.Add(new Vector3(min.x + size.x * 0.30f, center.y, max.z - size.z * 0.30f));
                if (candidates != null)
                {
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        FarProxyCandidate candidate = candidates[i];
                        if (candidate != null && candidate.SourceRenderer != null)
                            lookAtPoints.Add(candidate.SourceRenderer.bounds.center);
                    }
                }

                // §37 records this exact Daggerfall camera. Reuse it when the
                // current real location still intersects its frustum so the
                // before/after structural comparison keeps the same view.
                bestPosition = new Vector3(-400.40f, 45.69f, -400.40f);
                Quaternion recordedRotation = Quaternion.Euler(1.96f, 24.76f, 0.00f);
                camera.fieldOfView = 6f;
                camera.transform.SetPositionAndRotation(bestPosition, recordedRotation);
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();
                GeometryUtility.CalculateFrustumPlanes(camera, planes);
                bestVisibleCount = CountCityBoundsPassingFrustum(allCityCombinedModels, planes);
                if (bestVisibleCount > 0)
                {
                    exactSection37Pose = true;
                    bestPriority = -1;
                    bestFov = 6f;
                    bestLookAt = bestPosition + recordedRotation * Vector3.forward;
                    bestFarProxyCount = CountCompletedFarCandidatesPassingFrustum(candidates, planes);
                }

                // Frame from well outside each city corner toward either a
                // reproducible quarter point or a sampled source model. Prefer a
                // small view that actually contains completed FAR proxies; if no
                // such view exists, fall back to the smallest stock-bound sample.
                for (int corner = 0; !exactSection37Pose && corner < 4; corner++)
                {
                    bool east = corner == 1 || corner == 2;
                    bool north = corner >= 2;
                    Vector3 position = new Vector3(
                        east ? max.x + size.x * 0.75f : min.x - size.x * 0.75f,
                        center.y + Mathf.Max(36f, size.y * 2f),
                        north ? max.z + size.z * 0.75f : min.z - size.z * 0.75f);
                    for (int aimIndex = 0; aimIndex < lookAtPoints.Count; aimIndex++)
                    {
                        Vector3 lookAt = lookAtPoints[aimIndex];
                        Vector3 horizontalDelta = new Vector3(lookAt.x - position.x, 0f, lookAt.z - position.z);
                        if (horizontalDelta.magnitude < cityBounds.size.magnitude * 0.65f)
                            continue;

                        Quaternion rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
                        for (int fovIndex = 0; fovIndex < fovCandidates.Length; fovIndex++)
                        {
                            camera.fieldOfView = fovCandidates[fovIndex];
                            camera.transform.SetPositionAndRotation(position, rotation);
                            camera.ResetWorldToCameraMatrix();
                            camera.ResetProjectionMatrix();
                            GeometryUtility.CalculateFrustumPlanes(camera, planes);
                            int visibleCount = CountCityBoundsPassingFrustum(allCityCombinedModels, planes);
                            if (visibleCount == 0)
                                continue;

                            int farProxyCount = CountCompletedFarCandidatesPassingFrustum(candidates, planes);
                            int priority = visibleCount <= 16 && farProxyCount > 0
                                ? 0
                                : visibleCount <= 16 ? 1 : 2;
                            int score = priority == 0
                                ? (MaxFarProxyQualificationTargets - farProxyCount) * 100 + Mathf.Abs(visibleCount - 8)
                                : priority == 1
                                    ? Mathf.Abs(visibleCount - 8)
                                    : visibleCount;
                            if (priority < bestPriority ||
                                (priority == bestPriority && score < bestScore) ||
                                (priority == bestPriority && score == bestScore && farProxyCount > bestFarProxyCount) ||
                                (priority == bestPriority && score == bestScore && farProxyCount == bestFarProxyCount && fovCandidates[fovIndex] > bestFov))
                            {
                                bestPriority = priority;
                                bestScore = score;
                                bestVisibleCount = visibleCount;
                                bestFarProxyCount = farProxyCount;
                                bestFov = fovCandidates[fovIndex];
                                bestPosition = position;
                                bestLookAt = lookAt;
                            }
                        }
                    }
                }

                if (bestVisibleCount <= 0)
                    return Fail("No real city CombinedModels bounds intersected any tested outside-city camera frustum.", out failure);

                camera.fieldOfView = bestFov;
                camera.transform.SetPositionAndRotation(
                    bestPosition,
                    exactSection37Pose
                        ? recordedRotation
                        : Quaternion.LookRotation(bestLookAt - bestPosition, Vector3.up));
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();
                GeometryUtility.CalculateFrustumPlanes(camera, planes);

                DistantCityProjectionMetrics measured = new DistantCityProjectionMetrics();
                measured.CameraPosition = bestPosition;
                measured.CameraRotationEuler = camera.transform.eulerAngles;
                measured.CameraFieldOfView = bestFov;
                HashSet<Material> stockUniqueMaterials = new HashSet<Material>();
                HashSet<Material> tierUniqueMaterials = new HashSet<Material>();
                PortableRuntimeV2ScreenSpaceTierSettings tierSettings = PortableRuntimeV2ScreenSpaceTierSettings.Default;

                for (int i = 0; i < allCityCombinedModels.Count; i++)
                {
                    Transform combined = allCityCombinedModels[i];
                    MeshRenderer sourceRenderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                    MeshFilter sourceFilter = combined == null ? null : combined.GetComponent<MeshFilter>();
                    Mesh sourceMesh = sourceFilter == null ? null : sourceFilter.sharedMesh;
                    if (sourceRenderer == null || sourceMesh == null ||
                        !combined.gameObject.activeInHierarchy ||
                        !GeometryUtility.TestPlanesAABB(planes, sourceRenderer.bounds))
                        continue;

                    float visibleAreaFraction;
                    if (!PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                        camera, sourceRenderer.bounds, out visibleAreaFraction))
                        return Fail("The projected-area metric rejected a frustum-visible stock CombinedModels bound: " + BuildTransformPath(combined), out failure);

                    measured.FrustumCombinedModels++;
                    measured.LargestVisibleAreaFraction = Mathf.Max(measured.LargestVisibleAreaFraction, visibleAreaFraction);
                    measured.SmallestVisibleAreaFraction = Mathf.Min(measured.SmallestVisibleAreaFraction, visibleAreaFraction);
                    PortableRuntimeV2ScreenSpaceTier projectedTier = PortableRuntimeV2ScreenSpaceTierManager.Classify(
                        visibleAreaFraction,
                        PortableRuntimeV2ScreenSpaceTier.Near,
                        tierSettings);
                    switch (projectedTier)
                    {
                        case PortableRuntimeV2ScreenSpaceTier.Near:
                            measured.ProjectedNearTargets++;
                            break;
                        case PortableRuntimeV2ScreenSpaceTier.Mid:
                            measured.ProjectedMidTargets++;
                            break;
                        case PortableRuntimeV2ScreenSpaceTier.Far:
                            measured.ProjectedFarTargets++;
                            break;
                    }

                    FarProxyCandidate candidate = FindCandidateForTransform(candidates, combined);
                    if (candidate != null)
                        measured.SampleTargetsPassingFrustum++;
                    if (candidate != null && candidate.OwnershipCaptured)
                    {
                        // A sampled object without a completed FAR proxy stays on
                        // stock geometry. Never queue a new build during this view
                        // projection, which is evidence gathering, not a runtime tick.
                        bool hasFarProxy = TryReadFarProxyState(candidate.Target, out candidate.FarProxySubmeshes);
                        if (projectedTier != PortableRuntimeV2ScreenSpaceTier.Far || hasFarProxy)
                        {
                            if (!candidate.Target.TryApplyTier(projectedTier))
                                return Fail("A captured sample target rejected its projected " + projectedTier + " tier: " + candidate.Name, out failure);
                            candidate.CityProjectionApplied = true;
                        }
                        candidate.CityProjectionTier = projectedTier.ToString();
                        candidate.FarProxyVisible = TryReadFarProxyState(candidate.Target, out candidate.FarProxySubmeshes);
                        AppendVisibilityState(candidate, "CityProjection-" + projectedTier, candidate.FarProxyVisible);
                    }

                    bool sourceVisible = sourceRenderer.enabled;
                    Transform proxyTransform = candidate == null || candidate.Target == null
                        ? null
                        : candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                    MeshRenderer proxyRenderer = proxyTransform == null ? null : proxyTransform.GetComponent<MeshRenderer>();
                    MeshFilter proxyFilter = proxyTransform == null ? null : proxyTransform.GetComponent<MeshFilter>();
                    Mesh proxyMesh = proxyFilter == null ? null : proxyFilter.sharedMesh;
                    bool proxyVisible = proxyRenderer != null && proxyRenderer.enabled && proxyMesh != null;
                    if (!sourceVisible && !proxyVisible)
                        return Fail("A frustum-visible stock CombinedModels had neither its source renderer nor FAR proxy enabled: " + BuildTransformPath(combined), out failure);

                    Material[] sourceMaterials = candidate != null && candidate.OriginalMaterials != null
                        ? candidate.OriginalMaterials
                        : sourceRenderer.sharedMaterials;
                    AddProjectedGeometryMetrics(
                        sourceMesh,
                        sourceMaterials,
                        measured,
                        true,
                        stockUniqueMaterials);

                    if (sourceVisible)
                    {
                        measured.TierPathStockRenderers++;
                        AddProjectedGeometryMetrics(
                            sourceMesh,
                            sourceMaterials,
                            measured,
                            false,
                            tierUniqueMaterials);
                    }
                    if (proxyVisible)
                    {
                        measured.TierPathFarProxies++;
                        if (candidate != null)
                            measured.SampleFarProxiesPassingFrustum++;
                        AddProjectedGeometryMetrics(
                            proxyMesh,
                            proxyRenderer.sharedMaterials,
                            measured,
                            false,
                            tierUniqueMaterials);
                    }
                }

                if (measured.FrustumCombinedModels == 0)
                    return Fail("The selected outside-city frustum had no CombinedModels bounds after final camera setup.", out failure);

                measured.StockUniqueMaterials = stockUniqueMaterials.Count;
                measured.TierPathUniqueMaterials = tierUniqueMaterials.Count;
                metrics = measured;
                LogSupplementalStructuralViews(
                    locationRoot, allCityCombinedModels, candidates, cityBounds, QualificationCaptureWidth, QualificationCaptureHeight);
                return true;
            }
            catch (Exception ex)
            {
                failure = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                if (cameraObject != null)
                    UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static int CountCityBoundsPassingFrustum(List<Transform> combinedModels, Plane[] planes)
        {
            int count = 0;
            for (int i = 0; i < combinedModels.Count; i++)
            {
                Transform combined = combinedModels[i];
                MeshRenderer renderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                MeshFilter filter = combined == null ? null : combined.GetComponent<MeshFilter>();
                if (renderer != null && filter != null && filter.sharedMesh != null &&
                    combined.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                    count++;
            }
            return count;
        }

        private static void LogSupplementalStructuralViews(
            Transform locationRoot,
            List<Transform> allCityCombinedModels,
            List<FarProxyCandidate> candidates,
            Bounds cityBounds,
            int width,
            int height)
        {
            Transform densest = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < allCityCombinedModels.Count; i++)
            {
                Transform combined = allCityCombinedModels[i];
                MeshRenderer renderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                if (renderer == null)
                    continue;
                float distance = (renderer.bounds.center - cityBounds.center).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    densest = combined;
                }
            }

            if (densest != null)
            {
                MeshRenderer renderer = densest.GetComponent<MeshRenderer>();
                Vector3 target = renderer.bounds.center;
                Vector3 position = target + new Vector3(0f, Mathf.Max(5f, renderer.bounds.extents.y), -Mathf.Max(18f, renderer.bounds.size.x * 2.5f));
                LogSupplementalStructuralView("street-facing/center-building", locationRoot, allCityCombinedModels,
                    candidates, position, Quaternion.LookRotation(target - position, Vector3.up), 42f, width, height);
            }

            Vector3 silhouettePosition = cityBounds.center + new Vector3(
                -Mathf.Max(cityBounds.size.x * 1.25f, 300f),
                Mathf.Max(cityBounds.size.y + 64f, 70f),
                -Mathf.Max(cityBounds.size.z * 1.25f, 300f));
            LogSupplementalStructuralView("broad-distant-silhouette", locationRoot, allCityCombinedModels,
                candidates, silhouettePosition,
                Quaternion.LookRotation(cityBounds.center - silhouettePosition, Vector3.up), 18f, width, height);
        }

        private static void LogSupplementalStructuralView(
            string name,
            Transform locationRoot,
            List<Transform> allCityCombinedModels,
            List<FarProxyCandidate> candidates,
            Vector3 position,
            Quaternion rotation,
            float fov,
            int width,
            int height)
        {
            GameObject cameraObject = null;
            try
            {
                cameraObject = new GameObject("Portable Runtime V2 Supplemental FAR Camera (DISPOSABLE)");
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                SceneManager.MoveGameObjectToScene(cameraObject, locationRoot.gameObject.scene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.fieldOfView = fov;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 5000f;
                camera.aspect = (float)width / height;
                camera.pixelRect = new Rect(0f, 0f, width, height);
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.ResetWorldToCameraMatrix();
                camera.ResetProjectionMatrix();
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
                PortableRuntimeV2ScreenSpaceTierSettings settings = PortableRuntimeV2ScreenSpaceTierSettings.Default;
                long stockSubmissions = 0;
                long projectedSubmissions = 0;
                long stockVertices = 0;
                long projectedVertices = 0;
                long stockTriangles = 0;
                long projectedTriangles = 0;
                int visibleTargets = 0;
                int farEligibleTargets = 0;
                long projectedProxyBytes = 0;

                for (int i = 0; i < allCityCombinedModels.Count; i++)
                {
                    Transform combined = allCityCombinedModels[i];
                    MeshRenderer renderer = combined == null ? null : combined.GetComponent<MeshRenderer>();
                    MeshFilter filter = combined == null ? null : combined.GetComponent<MeshFilter>();
                    Mesh mesh = filter == null ? null : filter.sharedMesh;
                    if (renderer == null || mesh == null || !combined.gameObject.activeInHierarchy ||
                        !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                        continue;

                    visibleTargets++;
                    stockSubmissions += mesh.subMeshCount;
                    stockVertices += mesh.vertexCount;
                    long sourceTriangles = CountMeshTriangles(mesh);
                    stockTriangles += sourceTriangles;

                    float area;
                    PortableRuntimeV2ScreenSpaceTier tier = PortableRuntimeV2ScreenSpaceTier.Near;
                    if (PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(camera, renderer.bounds, out area))
                        tier = PortableRuntimeV2ScreenSpaceTierManager.Classify(area, PortableRuntimeV2ScreenSpaceTier.Near, settings);

                    FarProxyCandidate candidate = FindCandidateForTransform(candidates, combined);
                    bool useFar = tier == PortableRuntimeV2ScreenSpaceTier.Far && candidate != null && candidate.FarProxyBuilt;
                    if (useFar)
                    {
                        farEligibleTargets++;
                        projectedSubmissions++;
                        projectedVertices += candidate.ProxyVertices;
                        projectedTriangles += candidate.ProxyTriangles;
                        projectedProxyBytes += candidate.ProxyEstimatedBytes;
                    }
                    else
                    {
                        projectedSubmissions += mesh.subMeshCount;
                        projectedVertices += mesh.vertexCount;
                        projectedTriangles += sourceTriangles;
                    }
                }

                double reduction = stockSubmissions <= 0 ? 0.0 : 100.0 * (stockSubmissions - projectedSubmissions) / stockSubmissions;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "Real-data supplemental city view [STRUCTURAL; no occlusion/draw/FPS]: name={0}; mapPixel={1}; cameraPosition={2}; cameraEuler={3}; fov={4:F1}; resolution={5}x{6}; frustumTargets={7}; eligibleFarTargets={8}; stockSubmissions={9}; projectedSubmissions={10}; reductionPercent={11:F2}; stockVertices={12}; projectedVertices={13}; stockTriangles={14}; projectedTriangles={15}; projectedFarProxyBytes={16}.",
                    name, "location-local", position, rotation.eulerAngles, fov, width, height,
                    visibleTargets, farEligibleTargets, stockSubmissions, projectedSubmissions, reduction,
                    stockVertices, projectedVertices, stockTriangles, projectedTriangles, projectedProxyBytes));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Real-data supplemental city view could not be measured: " + name + "; " + ex.Message);
            }
            finally
            {
                if (cameraObject != null)
                    UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static int CountCompletedFarCandidatesPassingFrustum(
            List<FarProxyCandidate> candidates,
            Plane[] planes)
        {
            int count = 0;
            if (candidates == null)
                return count;
            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (candidate == null || !candidate.OwnershipCaptured || !candidate.FarProxyVisible ||
                    candidate.SourceRenderer == null || !candidate.Transform.gameObject.activeInHierarchy)
                    continue;
                if (GeometryUtility.TestPlanesAABB(planes, candidate.SourceRenderer.bounds))
                    count++;
            }
            return count;
        }

        private static FarProxyCandidate FindCandidateForTransform(
            List<FarProxyCandidate> candidates,
            Transform combined)
        {
            if (candidates == null || combined == null)
                return null;
            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (candidate != null && candidate.Transform == combined)
                    return candidate;
            }
            return null;
        }

        private static void AddProjectedGeometryMetrics(
            Mesh mesh,
            Material[] materials,
            DistantCityProjectionMetrics metrics,
            bool stockPath,
            HashSet<Material> uniqueMaterials)
        {
            if (mesh == null || metrics == null)
                return;

            if (stockPath)
            {
                metrics.StockSourceSubmissions += mesh.subMeshCount;
                metrics.StockSourceMaterialSlots += materials == null ? 0 : materials.Length;
                metrics.StockSourceVertices += mesh.vertexCount;
                metrics.StockSourceTriangles += CountMeshTriangles(mesh);
                AddVertexAttributeLayout(metrics.StockVertexAttributeLayouts, mesh);
            }
            else
            {
                metrics.TierPathSubmissions += mesh.subMeshCount;
                metrics.TierPathMaterialSlots += materials == null ? 0 : materials.Length;
                metrics.TierPathVertices += mesh.vertexCount;
                metrics.TierPathTriangles += CountMeshTriangles(mesh);
                AddVertexAttributeLayout(metrics.TierPathVertexAttributeLayouts, mesh);
            }

            if (materials == null)
                return;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null)
                    uniqueMaterials.Add(materials[i]);
            }
        }

        private static void AddVertexAttributeLayout(Dictionary<string, int> counts, Mesh mesh)
        {
            if (counts == null || mesh == null)
                return;
            VertexAttributeDescriptor[] attributes = mesh.GetVertexAttributes();
            StringBuilder signature = new StringBuilder(64);
            for (int i = 0; i < attributes.Length; i++)
            {
                if (i > 0)
                    signature.Append(',');
                signature.Append(attributes[i].attribute.ToString().ToUpperInvariant());
                signature.Append(':');
                signature.Append(attributes[i].dimension.ToString(CultureInfo.InvariantCulture));
            }
            string key = signature.Length == 0 ? "NONE" : signature.ToString();
            int existing;
            counts.TryGetValue(key, out existing);
            counts[key] = existing + 1;
        }

        private static string FormatVertexAttributeLayouts(Dictionary<string, int> counts)
        {
            if (counts == null || counts.Count == 0)
                return "none";
            List<string> layouts = new List<string>(counts.Keys);
            layouts.Sort(StringComparer.Ordinal);
            StringBuilder result = new StringBuilder(128);
            for (int i = 0; i < layouts.Count; i++)
            {
                if (i > 0)
                    result.Append('|');
                result.Append(layouts[i]);
                result.Append(" x");
                result.Append(counts[layouts[i]].ToString(CultureInfo.InvariantCulture));
            }
            return result.ToString();
        }

        private static string FormatDistantCityProjection(
            DistantCityProjectionMetrics metrics,
            int totalCityCombinedModels)
        {
            if (metrics == null)
                return "Real-data distant-city projection: unavailable.";
            long submissionReduction = metrics.StockSourceSubmissions - metrics.TierPathSubmissions;
            float submissionReductionPercent = metrics.StockSourceSubmissions <= 0
                ? 0f
                : 100f * submissionReduction / metrics.StockSourceSubmissions;
            return string.Format(
                CultureInfo.InvariantCulture,
                "Real-data distant-city structure [EDITOR frustum-AABB projection; no occlusion/render/perf measurement]: totalCombinedModels={0}; boundsPassingFrustum={1}; sampledTargetsPassingFrustum={2}; sampledFarProxiesPassingFrustum={3}; cameraPosition={4}; cameraEuler={5}; verticalFov={6:0.0}; viewport={7}x{8}; boundsTierClassificationFromNear=near:{9},mid:{10},far:{11}; visibleAreaFractionMinMax={12:0.000000}..{13:0.000000}; stockVisibleRenderers={1}; stockSubmissions={14}; stockMaterialSlots={15}; stockUniqueMaterials={16}; stockVertices={17}; stockTriangles={18}; stockVertexLayouts=[{19}]; tierPathStockRenderers={20}; tierPathFarProxies={21}; tierPathSubmissions={22}; tierPathMaterialSlots={23}; tierPathUniqueMaterials={24}; tierPathVertices={25}; tierPathTriangles={26}; tierPathVertexLayouts=[{27}]; submissionReduction={28} ({29:0.0}%); editorDraws=NOT_MEASURED; SetPass=NOT_MEASURED; acceptedBoundsMayIncludeOccludedGeometry=true.",
                totalCityCombinedModels,
                metrics.FrustumCombinedModels,
                metrics.SampleTargetsPassingFrustum,
                metrics.SampleFarProxiesPassingFrustum,
                metrics.CameraPosition,
                metrics.CameraRotationEuler,
                metrics.CameraFieldOfView,
                QualificationCaptureWidth,
                QualificationCaptureHeight,
                metrics.ProjectedNearTargets,
                metrics.ProjectedMidTargets,
                metrics.ProjectedFarTargets,
                metrics.SmallestVisibleAreaFraction,
                metrics.LargestVisibleAreaFraction,
                metrics.StockSourceSubmissions,
                metrics.StockSourceMaterialSlots,
                metrics.StockUniqueMaterials,
                metrics.StockSourceVertices,
                metrics.StockSourceTriangles,
                FormatVertexAttributeLayouts(metrics.StockVertexAttributeLayouts),
                metrics.TierPathStockRenderers,
                metrics.TierPathFarProxies,
                metrics.TierPathSubmissions,
                metrics.TierPathMaterialSlots,
                metrics.TierPathUniqueMaterials,
                metrics.TierPathVertices,
                metrics.TierPathTriangles,
                FormatVertexAttributeLayouts(metrics.TierPathVertexAttributeLayouts),
                submissionReduction,
                submissionReductionPercent);
        }

        private static string GetCombinedRmbIdentity(Transform combined)
        {
            Transform current = combined;
            while (current != null)
            {
                if (IsStockRmbRoot(current.name))
                    return current.name;
                current = current.parent;
            }
            return null;
        }

        private static int GetSourceSubmeshCount(Transform combined)
        {
            MeshFilter filter = combined == null ? null : combined.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            return mesh == null ? 0 : mesh.subMeshCount;
        }

        private static FarProxyCandidate FindVisualCaptureCandidate(List<FarProxyCandidate> candidates)
        {
            if (candidates == null)
                return null;
            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (candidate != null && candidate.OwnershipCaptured &&
                    candidate.FarProxyVisible && candidate.FarProxySubmeshes == 1)
                    return candidate;
            }
            return null;
        }

        private static bool TryCaptureNearMidFarComparison(
            Transform locationRoot,
            FarProxyCandidate candidate,
            out string imagePath,
            out string summary,
            out string failure)
        {
            imagePath = null;
            summary = null;
            failure = null;
            if (locationRoot == null || candidate == null || candidate.Target == null ||
                candidate.SourceRenderer == null || !candidate.OriginalRendererEnabled)
                return Fail("The selected stock target is unavailable for isolated camera rendering.", out failure);

            Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
            MeshRenderer proxyRenderer = proxy == null ? null : proxy.GetComponent<MeshRenderer>();
            if (proxyRenderer == null)
                return Fail("The selected FAR proxy renderer was not present after its successful build.", out failure);

            Bounds bounds = candidate.SourceRenderer.bounds;
            if (!IsFiniteBounds(bounds) || bounds.extents.sqrMagnitude <= 0.0001f)
                return Fail("The selected CombinedModels world bounds were invalid for camera framing.", out failure);

            Texture2D nearImage = null;
            Texture2D midImage = null;
            Texture2D farImage = null;
            Texture2D nearMaskImage = null;
            Texture2D farMaskImage = null;
            Texture2D stripImage = null;
            Material silhouetteMaterial = null;
            try
            {
                if (!TryCaptureTierImage(candidate, bounds, PortableRuntimeV2ScreenSpaceTier.Near,
                    null, out nearImage, out failure) ||
                    !TryCaptureTierImage(candidate, bounds, PortableRuntimeV2ScreenSpaceTier.Mid,
                    null, out midImage, out failure) ||
                    !TryCaptureTierImage(candidate, bounds, PortableRuntimeV2ScreenSpaceTier.Far,
                    null, out farImage, out failure))
                    return false;

                Shader silhouetteShader = Shader.Find("Unlit/Color");
                if (silhouetteShader == null || !silhouetteShader.isSupported)
                    return Fail("Unity's built-in Unlit/Color shader was unavailable for the matched silhouette pass.", out failure);
                silhouetteMaterial = new Material(silhouetteShader);
                silhouetteMaterial.hideFlags = HideFlags.DontSave;
                silhouetteMaterial.color = Color.white;
                if (!TryCaptureTierImage(candidate, bounds, PortableRuntimeV2ScreenSpaceTier.Near,
                    silhouetteMaterial, out nearMaskImage, out failure) ||
                    !TryCaptureTierImage(candidate, bounds, PortableRuntimeV2ScreenSpaceTier.Far,
                    silhouetteMaterial, out farMaskImage, out failure))
                    return false;

                long nearPixels = CountForegroundPixels(nearImage);
                long midPixels = CountForegroundPixels(midImage);
                long farPixels = CountForegroundPixels(farImage);
                double nearFarOverlap = CalculateForegroundMaskIoU(nearMaskImage, farMaskImage);
                long nearMaskPixels = CountWhiteMaskPixels(nearMaskImage);
                long farMaskPixels = CountWhiteMaskPixels(farMaskImage);
                SharedSilhouetteColorMetrics colorMetrics = MeasureSharedSilhouetteColors(
                    nearImage, farImage, nearMaskImage, farMaskImage);
                stripImage = CreateTierStrip(nearImage, midImage, farImage);
                string fileName = "PortableRuntimeV2_Daggerfall_Daggerfall_Near_Mid_Far_" +
                    DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".png";
                imagePath = Path.Combine(Path.GetTempPath(), fileName);
                File.WriteAllBytes(imagePath, stripImage.EncodeToPNG());
                summary = string.Format(
                    CultureInfo.InvariantCulture,
                    "selected={0}; order=Near|Mid|Far; nonBackgroundRgbPixels={1}/{2}/{3}; sameUnlitMaterialSilhouettePixels={4}/{5}; nearFarSilhouetteIoU={6:0.000}; sharedSilhouetteColorPixels={7}; nearMeanRGB={8:0.000}/{9:0.000}/{10:0.000}; farMeanRGB={11:0.000}/{12:0.000}/{13:0.000}; nearMeanMedianLinearLuminance={14:0.000}/{15:0.000}; farMeanMedianLinearLuminance={16:0.000}/{17:0.000}; farNearMeanLuminanceRatio={18:0.000}; captureSize={19}x{20}; direct isolated Editor mesh draws; tempFileOnly",
                    candidate.Name,
                    nearPixels,
                    midPixels,
                    farPixels,
                    nearMaskPixels,
                    farMaskPixels,
                    nearFarOverlap,
                    colorMetrics.PixelCount,
                    colorMetrics.NearMeanR,
                    colorMetrics.NearMeanG,
                    colorMetrics.NearMeanB,
                    colorMetrics.FarMeanR,
                    colorMetrics.FarMeanG,
                    colorMetrics.FarMeanB,
                    colorMetrics.NearMeanLinearLuminance,
                    colorMetrics.NearMedianLinearLuminance,
                    colorMetrics.FarMeanLinearLuminance,
                    colorMetrics.FarMedianLinearLuminance,
                    colorMetrics.NearMeanLinearLuminance <= 0.000001 ? 0.0 : colorMetrics.FarMeanLinearLuminance / colorMetrics.NearMeanLinearLuminance,
                    QualificationCaptureWidth,
                    QualificationCaptureHeight);
                if (nearPixels <= 0 || midPixels <= 0 || farPixels <= 0 ||
                    nearMaskPixels <= 0 || farMaskPixels <= 0 || nearFarOverlap < 0.95)
                {
                    failure = "At least one color/silhouette capture was empty or the matched Near/Far silhouette IoU fell below 0.95.";
                    imagePath = null;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                failure = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                DestroyTemporaryCapture(nearImage);
                DestroyTemporaryCapture(midImage);
                DestroyTemporaryCapture(farImage);
                DestroyTemporaryCapture(nearMaskImage);
                DestroyTemporaryCapture(farMaskImage);
                DestroyTemporaryCapture(stripImage);
                if (silhouetteMaterial != null)
                    UnityEngine.Object.DestroyImmediate(silhouetteMaterial);
            }
        }

        private static bool TryCaptureMultipleFarProxies(
            List<FarProxyCandidate> candidates,
            out string imagePath,
            out string summary,
            out string failure)
        {
            imagePath = null;
            summary = null;
            failure = null;
            if (candidates == null)
                return Fail("The full-location candidate list was unavailable.", out failure);

            Bounds cityBounds = new Bounds();
            bool hasCityBounds = false;
            List<FarProxyCandidate> eligible = new List<FarProxyCandidate>();
            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (candidate == null || candidate.SourceRenderer == null)
                    continue;
                if (!hasCityBounds)
                {
                    cityBounds = candidate.SourceRenderer.bounds;
                    hasCityBounds = true;
                }
                else
                    cityBounds.Encapsulate(candidate.SourceRenderer.bounds);
                if (candidate.FarProxyBuilt && candidate.Target != null)
                    eligible.Add(candidate);
            }
            if (eligible.Count < 2 || !hasCityBounds)
                return Fail("Fewer than two completed real-location FAR proxies were available for a simultaneous capture.", out failure);

            eligible.Sort(delegate(FarProxyCandidate left, FarProxyCandidate right)
            {
                float a = (left.SourceRenderer.bounds.center - cityBounds.center).sqrMagnitude;
                float b = (right.SourceRenderer.bounds.center - cityBounds.center).sqrMagnitude;
                return a.CompareTo(b);
            });

            int drawCount = Mathf.Min(6, eligible.Count);
            List<FarProxyCandidate> selected = new List<FarProxyCandidate>(drawCount);
            Bounds viewBounds = new Bounds();
            bool hasViewBounds = false;
            HashSet<Material> materials = new HashSet<Material>();
            long triangles = 0;
            for (int i = 0; i < drawCount; i++)
            {
                FarProxyCandidate candidate = eligible[i];
                if (!candidate.Target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far))
                    return Fail("A selected multi-proxy city target rejected FAR: " + candidate.Name, out failure);
                Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                MeshFilter filter = proxy == null ? null : proxy.GetComponent<MeshFilter>();
                MeshRenderer renderer = proxy == null ? null : proxy.GetComponent<MeshRenderer>();
                Mesh mesh = filter == null ? null : filter.sharedMesh;
                if (mesh == null || renderer == null || !renderer.enabled || candidate.SourceRenderer.enabled || mesh.subMeshCount != 1)
                    return Fail("The simultaneous FAR set contained a hidden proxy, an enabled stock source, or a non-one-submesh mesh: " + candidate.Name, out failure);
                if (renderer.sharedMaterial != null)
                    materials.Add(renderer.sharedMaterial);
                triangles += CountMeshTriangles(mesh);
                if (!hasViewBounds)
                {
                    viewBounds = candidate.SourceRenderer.bounds;
                    hasViewBounds = true;
                }
                else
                    viewBounds.Encapsulate(candidate.SourceRenderer.bounds);
                selected.Add(candidate);
            }

            PreviewRenderUtility preview = null;
            Texture2D image = null;
            try
            {
                preview = CreateQualificationPreview(viewBounds);
                Matrix4x4 toPreviewOrigin = Matrix4x4.Translate(-viewBounds.center);
                for (int i = 0; i < selected.Count; i++)
                {
                    FarProxyCandidate candidate = selected[i];
                    Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                    Mesh mesh = proxy.GetComponent<MeshFilter>().sharedMesh;
                    Material material = proxy.GetComponent<MeshRenderer>().sharedMaterial;
                    preview.DrawMesh(mesh, toPreviewOrigin * proxy.localToWorldMatrix, material, 0);
                }

                image = CaptureQualificationPreview(preview, QualificationCaptureWidth, QualificationCaptureHeight);
                long pixels = CountForegroundPixels(image);
                if (pixels <= 0)
                    return Fail("The simultaneous FAR proxy render produced no visible pixels.", out failure);

                string fileName = "PortableRuntimeV2_MultiProxyCity_FAR_" +
                    DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".png";
                imagePath = Path.Combine(Path.GetTempPath(), fileName);
                File.WriteAllBytes(imagePath, image.EncodeToPNG());
                summary = string.Format(CultureInfo.InvariantCulture,
                    "selectedRealProxies={0}; allSourcesDisabled={1}; oneSubmeshPerProxy=true; triangles={2}; sharedFarMaterials={3}; nonBackgroundPixels={4}; captureSize={5}x{6}; direct PreviewRenderUtility draws; fog=disabled/unqualified; tempFileOnly",
                    selected.Count, selected.Count, triangles, materials.Count, pixels,
                    QualificationCaptureWidth, QualificationCaptureHeight);
                return true;
            }
            catch (Exception ex)
            {
                failure = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                DestroyTemporaryCapture(image);
                if (preview != null)
                    preview.Cleanup();
            }
        }

        private static bool TryCaptureTierImage(
            FarProxyCandidate candidate,
            Bounds bounds,
            PortableRuntimeV2ScreenSpaceTier tier,
            Material overrideMaterial,
            out Texture2D capturedImage,
            out string failure)
        {
            capturedImage = null;
            failure = null;
            if (!candidate.Target.TryApplyTier(tier))
                return Fail("The stock CombinedModels tier target rejected " + tier + " before camera rendering.", out failure);

            PreviewRenderUtility preview = null;
            try
            {
                preview = CreateQualificationPreview(bounds);
                Matrix4x4 toPreviewOrigin = Matrix4x4.Translate(-bounds.center);
                Mesh mesh;
                Material material;
                Matrix4x4 localToWorld;
                if (tier == PortableRuntimeV2ScreenSpaceTier.Far)
                {
                    Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                    MeshFilter proxyFilter = proxy == null ? null : proxy.GetComponent<MeshFilter>();
                    MeshRenderer proxyRenderer = proxy == null ? null : proxy.GetComponent<MeshRenderer>();
                    mesh = proxyFilter == null ? null : proxyFilter.sharedMesh;
                    material = overrideMaterial != null
                        ? overrideMaterial
                        : (proxyRenderer == null ? null : proxyRenderer.sharedMaterial);
                    localToWorld = proxy == null ? Matrix4x4.identity : proxy.localToWorldMatrix;
                }
                else
                {
                    mesh = candidate.SourceFilter == null ? null : candidate.SourceFilter.sharedMesh;
                    material = null;
                    localToWorld = candidate.SourceRenderer.transform.localToWorldMatrix;
                }

                if (mesh == null)
                    return Fail("The mesh required for tier " + tier + " was unavailable.", out failure);

                if (tier == PortableRuntimeV2ScreenSpaceTier.Far)
                {
                    if (material == null || mesh.subMeshCount != 1)
                        return Fail("The FAR preview was missing its shared material or one-submesh mesh.", out failure);
                    preview.DrawMesh(mesh, toPreviewOrigin * localToWorld, material, 0);
                }
                else
                {
                    Material[] materials = candidate.QualificationMaterials;
                    if (materials == null || materials.Length != mesh.subMeshCount)
                        return Fail("The stock preview material count did not match its source submesh count.", out failure);
                    for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                        preview.DrawMesh(mesh, toPreviewOrigin * localToWorld,
                            overrideMaterial != null ? overrideMaterial : materials[submesh], submesh);
                }

                capturedImage = CaptureQualificationPreview(preview, QualificationCaptureWidth, QualificationCaptureHeight);
                if (capturedImage == null)
                    return Fail("Unity did not return a readable preview image for tier " + tier + ".", out failure);
                capturedImage.name = "Portable Runtime V2 " + tier + " Capture (DISPOSABLE)";
                return true;
            }
            catch (Exception ex)
            {
                failure = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                if (preview != null)
                    preview.Cleanup();
            }
        }

        private static PreviewRenderUtility CreateQualificationPreview(Bounds bounds)
        {
            PreviewRenderUtility preview = new PreviewRenderUtility();
            preview.cameraFieldOfView = 34.0f;
            preview.ambientColor = new Color(0.18f, 0.18f, 0.18f, 1.0f);
            if (preview.lights != null && preview.lights.Length > 0 && preview.lights[0] != null)
            {
                preview.lights[0].intensity = 1.15f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35.0f, -35.0f, 0.0f);
            }
            if (preview.lights != null && preview.lights.Length > 1 && preview.lights[1] != null)
            {
                preview.lights[1].intensity = 0.55f;
                preview.lights[1].transform.rotation = Quaternion.Euler(20.0f, 145.0f, 0.0f);
            }

            float radius = Mathf.Max(bounds.extents.magnitude, 0.5f);
            float distance = Mathf.Max(8.0f, radius * 2.8f);
            Vector3 direction = Quaternion.Euler(18.0f, 38.0f, 0.0f) * Vector3.back;
            Camera camera = preview.camera;
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1.0f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + radius * 4.0f;
            camera.transform.position = direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
            return preview;
        }

        private static Texture2D CaptureQualificationPreview(PreviewRenderUtility preview, int width, int height)
        {
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture temporaryTarget = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = null;
            try
            {
                preview.BeginPreview(new Rect(0.0f, 0.0f, width, height), GUIStyle.none);
                preview.Render(false, true);
                Texture rendered = preview.EndPreview();
                Graphics.Blit(rendered, temporaryTarget);
                RenderTexture.active = temporaryTarget;
                copy = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                copy.Apply(false, false);
                return copy;
            }
            catch
            {
                if (copy != null)
                    UnityEngine.Object.DestroyImmediate(copy);
                throw;
            }
            finally
            {
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(temporaryTarget);
            }
        }

        private static long CountForegroundPixels(Texture2D image)
        {
            if (image == null)
                return 0;
            Color32[] pixels = image.GetPixels32();
            long visible = 0;
            const int backgroundR = 14;
            const int backgroundG = 17;
            const int backgroundB = 22;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (Math.Abs(pixels[i].r - backgroundR) > 12 ||
                    Math.Abs(pixels[i].g - backgroundG) > 12 ||
                    Math.Abs(pixels[i].b - backgroundB) > 12)
                    visible++;
            }
            return visible;
        }

        private static double CalculateForegroundMaskIoU(Texture2D left, Texture2D right)
        {
            if (left == null || right == null || left.width != right.width || left.height != right.height)
                return 0.0;
            Color32[] leftPixels = left.GetPixels32();
            Color32[] rightPixels = right.GetPixels32();
            long intersection = 0;
            long union = 0;
            for (int i = 0; i < leftPixels.Length; i++)
            {
                bool leftVisible = IsPreviewForeground(leftPixels[i]);
                bool rightVisible = IsPreviewForeground(rightPixels[i]);
                if (leftVisible || rightVisible)
                    union++;
                if (leftVisible && rightVisible)
                    intersection++;
            }
            return union == 0 ? 0.0 : (double)intersection / union;
        }

        private static long CountWhiteMaskPixels(Texture2D image)
        {
            if (image == null)
                return 0;
            Color32[] pixels = image.GetPixels32();
            long white = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].r > 200 && pixels[i].g > 200 && pixels[i].b > 200)
                    white++;
            }
            return white;
        }

        private static SharedSilhouetteColorMetrics MeasureSharedSilhouetteColors(
            Texture2D nearImage,
            Texture2D farImage,
            Texture2D nearMask,
            Texture2D farMask)
        {
            SharedSilhouetteColorMetrics result = new SharedSilhouetteColorMetrics();
            if (nearImage == null || farImage == null || nearMask == null || farMask == null ||
                nearImage.width != farImage.width || nearImage.height != farImage.height ||
                nearImage.width != nearMask.width || nearImage.height != nearMask.height ||
                nearImage.width != farMask.width || nearImage.height != farMask.height)
                return result;

            Color32[] near = nearImage.GetPixels32();
            Color32[] far = farImage.GetPixels32();
            Color32[] nearSilhouette = nearMask.GetPixels32();
            Color32[] farSilhouette = farMask.GetPixels32();
            List<double> nearLuminance = new List<double>();
            List<double> farLuminance = new List<double>();
            double nearR = 0.0, nearG = 0.0, nearB = 0.0;
            double farR = 0.0, farG = 0.0, farB = 0.0;
            double nearY = 0.0, farY = 0.0;
            for (int i = 0; i < near.Length; i++)
            {
                if (!IsWhiteMask(nearSilhouette[i]) || !IsWhiteMask(farSilhouette[i]))
                    continue;

                Color32 a = near[i];
                Color32 b = far[i];
                nearR += a.r;
                nearG += a.g;
                nearB += a.b;
                farR += b.r;
                farG += b.g;
                farB += b.b;

                double ar = Mathf.GammaToLinearSpace(a.r / 255f);
                double ag = Mathf.GammaToLinearSpace(a.g / 255f);
                double ab = Mathf.GammaToLinearSpace(a.b / 255f);
                double br = Mathf.GammaToLinearSpace(b.r / 255f);
                double bg = Mathf.GammaToLinearSpace(b.g / 255f);
                double bb = Mathf.GammaToLinearSpace(b.b / 255f);
                double aY = 0.2126 * ar + 0.7152 * ag + 0.0722 * ab;
                double bY = 0.2126 * br + 0.7152 * bg + 0.0722 * bb;
                nearY += aY;
                farY += bY;
                nearLuminance.Add(aY);
                farLuminance.Add(bY);
                result.PixelCount++;
            }

            if (result.PixelCount <= 0)
                return result;

            double divisor = result.PixelCount;
            result.NearMeanR = nearR / divisor / 255.0;
            result.NearMeanG = nearG / divisor / 255.0;
            result.NearMeanB = nearB / divisor / 255.0;
            result.FarMeanR = farR / divisor / 255.0;
            result.FarMeanG = farG / divisor / 255.0;
            result.FarMeanB = farB / divisor / 255.0;
            result.NearMeanLinearLuminance = nearY / divisor;
            result.FarMeanLinearLuminance = farY / divisor;
            nearLuminance.Sort();
            farLuminance.Sort();
            result.NearMedianLinearLuminance = nearLuminance[nearLuminance.Count / 2];
            result.FarMedianLinearLuminance = farLuminance[farLuminance.Count / 2];
            return result;
        }

        private static bool IsWhiteMask(Color32 color)
        {
            return color.r > 200 && color.g > 200 && color.b > 200;
        }

        private static bool IsPreviewForeground(Color32 color)
        {
            const int backgroundR = 14;
            const int backgroundG = 17;
            const int backgroundB = 22;
            return Math.Abs(color.r - backgroundR) > 12 ||
                Math.Abs(color.g - backgroundG) > 12 ||
                Math.Abs(color.b - backgroundB) > 12;
        }

        private static Texture2D CreateTierStrip(Texture2D nearImage, Texture2D midImage, Texture2D farImage)
        {
            Texture2D strip = new Texture2D(
                QualificationCaptureWidth * 3,
                QualificationCaptureHeight,
                TextureFormat.RGBA32,
                false,
                false);
            strip.name = "Portable Runtime V2 Near-Mid-Far Strip (DISPOSABLE)";
            Color32[] nearPixels = nearImage.GetPixels32();
            Color32[] midPixels = midImage.GetPixels32();
            Color32[] farPixels = farImage.GetPixels32();
            Color32[] stripPixels = new Color32[QualificationCaptureWidth * 3 * QualificationCaptureHeight];
            for (int y = 0; y < QualificationCaptureHeight; y++)
            {
                int sourceOffset = y * QualificationCaptureWidth;
                int destinationOffset = y * QualificationCaptureWidth * 3;
                Array.Copy(nearPixels, sourceOffset, stripPixels, destinationOffset, QualificationCaptureWidth);
                Array.Copy(midPixels, sourceOffset, stripPixels, destinationOffset + QualificationCaptureWidth, QualificationCaptureWidth);
                Array.Copy(farPixels, sourceOffset, stripPixels, destinationOffset + QualificationCaptureWidth * 2, QualificationCaptureWidth);
            }
            strip.SetPixels32(stripPixels);
            strip.Apply(false, false);
            return strip;
        }

        private static bool IsFiniteBounds(Bounds bounds)
        {
            return IsFinite(bounds.center.x) && IsFinite(bounds.center.y) && IsFinite(bounds.center.z) &&
                IsFinite(bounds.extents.x) && IsFinite(bounds.extents.y) && IsFinite(bounds.extents.z);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void DestroyTemporaryCapture(Texture2D image)
        {
            if (image != null)
                UnityEngine.Object.DestroyImmediate(image);
        }

        private static bool TryInstallQualificationMaterials(
            FarProxyCandidate candidate,
            Shader rkStaticShader,
            out string failure)
        {
            failure = null;
            DaggerfallMesh daggerfallMesh = combinedDaggerfallMesh(candidate.Transform);
            if (daggerfallMesh == null || candidate.OriginalMaterials == null || candidate.OriginalMaterials.Length == 0)
                return Fail("Stock DaggerfallMesh or source material slots are unavailable.", out failure);

            int[] textureKeys = daggerfallMesh.GetDefaultTextures();
            if (textureKeys == null || textureKeys.Length != candidate.OriginalMaterials.Length)
                return Fail("Stock DaggerfallMesh texture keys do not match the CombinedModels material slots.", out failure);

            candidate.QualificationMaterials = new Material[candidate.OriginalMaterials.Length];
            for (int i = 0; i < candidate.OriginalMaterials.Length; i++)
            {
                Material source = candidate.OriginalMaterials[i];
                if (source == null)
                {
                    DestroyQualificationMaterials(candidate);
                    return Fail("Source CombinedModels material slot " + i.ToString(CultureInfo.InvariantCulture) + " is null.", out failure);
                }

                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[i], out archive, out record, out frame);
                int effectiveArchive = ClimateSwaps.ApplyClimate(
                    archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);
                Material clone = null;
                try
                {
                    clone = new Material(source);
                    clone.hideFlags = HideFlags.DontSave;
                    clone.shader = rkStaticShader;
                    clone.name = string.Format(
                        CultureInfo.InvariantCulture,
                        "TEXTURE.{0:000} [Index={1}]",
                        effectiveArchive,
                        record);
                    clone.renderQueue = source.renderQueue;
                    clone.shaderKeywords = source.shaderKeywords;
                    if (source.HasProperty("_MainTex") && clone.HasProperty("_MainTex"))
                    {
                        clone.SetTexture("_MainTex", source.GetTexture("_MainTex"));
                        clone.SetTextureScale("_MainTex", source.GetTextureScale("_MainTex"));
                        clone.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));
                    }
                    if (source.HasProperty("_Color") && clone.HasProperty("_Color"))
                        clone.SetColor("_Color", source.GetColor("_Color"));
                    candidate.QualificationMaterials[i] = clone;
                }
                catch (Exception ex)
                {
                    if (clone != null)
                        UnityEngine.Object.DestroyImmediate(clone);
                    DestroyQualificationMaterials(candidate);
                    return Fail("Could not clone source material slot " + i.ToString(CultureInfo.InvariantCulture) +
                        " onto the RK static shader: " + ex.Message, out failure);
                }
            }

            try
            {
                candidate.SourceRenderer.sharedMaterials = candidate.QualificationMaterials;
                candidate.MaterialsInstalled = true;
                return true;
            }
            catch (Exception ex)
            {
                DestroyQualificationMaterials(candidate);
                return Fail("Could not install temporary RK material clones: " + ex.Message, out failure);
            }
        }

        private static void DestroyQualificationMaterials(FarProxyCandidate candidate)
        {
            if (candidate == null || candidate.QualificationMaterials == null)
                return;
            for (int i = 0; i < candidate.QualificationMaterials.Length; i++)
            {
                if (candidate.QualificationMaterials[i] != null)
                    UnityEngine.Object.DestroyImmediate(candidate.QualificationMaterials[i]);
            }
            candidate.QualificationMaterials = null;
        }

        private static void ApplyTierToCapturedCandidates(
            List<FarProxyCandidate> candidates,
            PortableRuntimeV2ScreenSpaceTier tier,
            string stage,
            Action<FarProxyCandidate, bool> recordResult)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                FarProxyCandidate candidate = candidates[i];
                if (!candidate.OwnershipCaptured)
                    continue;
                bool applied = candidate.Target.TryApplyTier(tier);
                recordResult(candidate, applied);
                if (!applied)
                    SetCandidateFailure(candidate, "TryApplyTier(" + tier + ") failed at " + stage + ".");
                AppendVisibilityState(candidate, stage, TryReadFarProxyState(candidate.Target, out candidate.FarProxySubmeshes));
            }
        }

        private static bool TryReadFarProxyState(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            out int submeshCount)
        {
            submeshCount = 0;
            if (target == null)
                return false;
            Transform proxy = target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
            if (proxy == null)
                return false;
            MeshRenderer renderer = proxy.GetComponent<MeshRenderer>();
            MeshFilter filter = proxy.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            submeshCount = mesh == null ? 0 : mesh.subMeshCount;
            return renderer != null && renderer.enabled && mesh != null;
        }

        private static bool TryReadFarProxyMesh(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            out int submeshCount)
        {
            submeshCount = 0;
            if (target == null)
                return false;
            Transform proxy = target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
            if (proxy == null)
                return false;
            MeshFilter filter = proxy.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            submeshCount = mesh == null ? 0 : mesh.subMeshCount;
            return mesh != null;
        }

        private static void RecordProxyMetrics(FarProxyCandidate candidate)
        {
            if (candidate == null || candidate.Target == null)
                return;
            Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
            MeshFilter filter = proxy == null ? null : proxy.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            if (mesh == null)
                return;
            candidate.ProxyVertices = mesh.vertexCount;
            candidate.ProxyTriangles = CountMeshTriangles(mesh);
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                indices += mesh.GetIndexCount(i);
            candidate.ProxyEstimatedBytes = (long)mesh.vertexCount * 28L +
                indices * (mesh.indexFormat == IndexFormat.UInt32 ? 4L : 2L);
            Color32[] colors = mesh.colors32;
            HashSet<Color32> unique = new HashSet<Color32>();
            for (int i = 0; i < colors.Length; i++)
                unique.Add(colors[i]);
            candidate.ProxyColorClasses = unique.Count;
            candidate.FarFailure = candidate.Target.LastFarFailure;
        }

        private static int CountEffectiveTextureArchives(Transform combined)
        {
            DaggerfallMesh daggerfallMesh = combined == null ? null : combined.GetComponent<DaggerfallMesh>();
            int[] keys = daggerfallMesh == null ? null : daggerfallMesh.GetDefaultTextures();
            if (keys == null)
                return 0;
            HashSet<int> archives = new HashSet<int>();
            for (int i = 0; i < keys.Length; i++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(keys[i], out archive, out record, out frame);
                archives.Add(ClimateSwaps.ApplyClimate(
                    archive, record, daggerfallMesh.Climate, daggerfallMesh.Season));
            }
            return archives.Count;
        }

        private static string FormatFarFailure(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            return report.Primary + " (slot=" + report.SlotIndex +
                ", secondary=" + FormatFarSecondaryReasons(report) +
                ", mesh=" + report.MeshFailure + ")";
        }

        private static string FormatFarSecondaryReasons(
            PortableRuntimeV2StockCombinedModelsFarFailureReport report)
        {
            StringBuilder reasons = new StringBuilder();
            Array values = Enum.GetValues(typeof(PortableRuntimeV2StockCombinedModelsFarFailureReason));
            for (int i = 0; i < values.Length; i++)
            {
                PortableRuntimeV2StockCombinedModelsFarFailureReason reason =
                    (PortableRuntimeV2StockCombinedModelsFarFailureReason)values.GetValue(i);
                if (reason == PortableRuntimeV2StockCombinedModelsFarFailureReason.None ||
                    reason == report.Primary || !report.HasReason(reason))
                    continue;
                if (reasons.Length > 0)
                    reasons.Append(',');
                reasons.Append(reason);
            }
            return reasons.Length == 0 ? "none" : reasons.ToString();
        }

        private static void AppendVisibilityState(FarProxyCandidate candidate, string stage, bool proxyVisible)
        {
            if (candidate == null)
                return;
            bool stockVisible = candidate.SourceRenderer != null && candidate.SourceRenderer.enabled;
            string state = stage + "(stock=" + (stockVisible ? "on" : "off") +
                ",proxy=" + (proxyVisible ? "on" : "off") + ")";
            candidate.VisibilityTrace = string.IsNullOrEmpty(candidate.VisibilityTrace)
                ? state
                : candidate.VisibilityTrace + ";" + state;
        }

        private static void CleanupFarProxyCandidate(FarProxyCandidate candidate)
        {
            if (candidate == null)
                return;
            if (candidate.Target != null)
            {
                bool restored = candidate.Target.TryRestoreTierOwnership();
                if (!restored)
                    SetCandidateFailure(candidate, "Tier owner reported an ownership conflict during cleanup; disposable source state was force-restored.");

                Transform proxy = candidate.Target.transform.Find("PortableRuntimeV2 FAR CombinedModels");
                if (proxy != null)
                {
                    MeshFilter filter = proxy.GetComponent<MeshFilter>();
                    Mesh ownedMesh = filter == null ? null : filter.sharedMesh;
                    if (filter != null)
                        filter.sharedMesh = null;
                    if (ownedMesh != null)
                        UnityEngine.Object.DestroyImmediate(ownedMesh);
                    UnityEngine.Object.DestroyImmediate(proxy.gameObject);
                }
            }

            if (candidate.SourceRenderer != null && candidate.OriginalMaterials != null)
            {
                // The hierarchy is disposable, so restoring its captured
                // stock references is safe even when an owner refused due to
                // an unexpected renderer-state mismatch.
                candidate.SourceRenderer.enabled = candidate.OriginalRendererEnabled;
                candidate.SourceRenderer.sharedMaterials = candidate.OriginalMaterials;
            }

            if (candidate.AddedTarget && candidate.Target != null)
                UnityEngine.Object.DestroyImmediate(candidate.Target);
            DestroyQualificationMaterials(candidate);
            candidate.MaterialsInstalled = false;
        }

        private static string CandidateName(FarProxyCandidate candidate)
        {
            if (candidate == null)
                return "missing candidate";
            if (!string.IsNullOrEmpty(candidate.Name))
                return candidate.Name;
            return BuildTransformPath(candidate.Transform);
        }

        private static string BuildTransformPath(Transform transform)
        {
            if (transform == null)
                return "missing candidate";
            StringBuilder path = new StringBuilder(transform.name);
            Transform parent = transform.parent;
            while (parent != null)
            {
                path.Insert(0, parent.name + "/");
                parent = parent.parent;
            }
            return path.ToString();
        }

        private static void SetCandidateFailure(FarProxyCandidate candidate, string reason)
        {
            if (candidate == null || string.IsNullOrEmpty(reason))
                return;
            candidate.FailureReason = string.IsNullOrEmpty(candidate.FailureReason)
                ? reason
                : candidate.FailureReason + " | " + reason;
        }

        private static bool TryGetReadyEditorContext(
            out DaggerfallUnity dfUnity,
            out ContentReader reader,
            out MeshReader meshReader,
            out string failure)
        {
            dfUnity = null;
            reader = null;
            meshReader = null;
            failure = null;

            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
                return Fail("Play Mode is active or about to start; this command is stopped-Editor only.", out failure);

            // Avoid DaggerfallUnity.Instance here because it creates a persistent GameObject when absent.
            dfUnity = UnityEngine.Object.FindObjectOfType<DaggerfallUnity>();
            if (dfUnity == null)
                return Fail("No existing DaggerfallUnity component is available. The harness will not create one.", out failure);
            if (!dfUnity.IsReady || !dfUnity.IsPathValidated)
                return Fail("The existing DaggerfallUnity is not ready with a validated Arena2 path.", out failure);

            reader = dfUnity.ContentReader;
            if (reader == null || !reader.IsReady || reader.MapFileReader == null || reader.BlockFileReader == null)
                return Fail("An already-ready ContentReader with MAPS.BSA and BLOCKS.BSA readers is required.", out failure);

            meshReader = dfUnity.GetComponent<MeshReader>();
            if (meshReader == null || !meshReader.IsReady)
                return Fail("The existing DaggerfallUnity MeshReader is absent or not ready.", out failure);

            if (!dfUnity.Option_CombineRMB)
                return Fail("DaggerfallUnity.Option_CombineRMB is off, so stock CombinedModels evidence would not be representative.", out failure);

            return true;
        }

        private static bool TrySelectDifferentSettlement(
            ContentReader reader,
            int canonicalMapId,
            string canonicalSignature,
            out LocationCandidate selected,
            out int candidateProbes,
            out string failure)
        {
            selected = null;
            candidateProbes = 0;
            failure = null;

            MapsFile maps = reader.MapFileReader;
            int regionCount = Math.Min(maps.RegionCount, MaxRegions);
            DFRegion.LocationTypes[] preferredTypes =
            {
                DFRegion.LocationTypes.TownCity,
                DFRegion.LocationTypes.TownHamlet,
                DFRegion.LocationTypes.TownVillage,
            };

            for (int typeIndex = 0; typeIndex < preferredTypes.Length; typeIndex++)
            {
                for (int regionIndex = 0; regionIndex < regionCount; regionIndex++)
                {
                    DFRegion region = maps.GetRegion(regionIndex);
                    if (region.MapNames == null || region.MapTable == null)
                        continue;

                    int locationsInRegion = Math.Min(
                        (int)region.LocationCount,
                        Math.Min(region.MapNames.Length, region.MapTable.Length));
                    for (int locationIndex = 0; locationIndex < locationsInRegion; locationIndex++)
                    {
                        DFRegion.RegionMapTable mapRecord = region.MapTable[locationIndex];
                        // GetLocation consults QuestMachine for optional dungeons.
                        // Keep this harness independent of the startup scene's
                        // QuestMachine state by selecting only non-dungeon
                        // settlements. The canonical Daggerfall sample is a
                        // fixed main-story map and MapsFile skips that lookup.
                        if (mapRecord.LocationType != preferredTypes[typeIndex] ||
                            mapRecord.MapId == canonicalMapId ||
                            mapRecord.DungeonType != DFRegion.DungeonTypes.NoDungeon)
                            continue;

                        if (candidateProbes >= MaxCandidateLocationProbes)
                            return Fail("The bounded dynamic scan reached its candidate-location limit.", out failure);
                        candidateProbes++;

                        DFLocation location;
                        try
                        {
                            if (!reader.GetLocation(regionIndex, locationIndex, out location) || !location.Loaded)
                                continue;
                        }
                        catch (Exception)
                        {
                            // A damaged/unavailable candidate should not prevent trying later records.
                            continue;
                        }

                        if (location.MapTableData.MapId == canonicalMapId || !HasBoundedExterior(location))
                            continue;

                        string signature;
                        int distinctNames;
                        string signatureFailure;
                        try
                        {
                            if (!TryBuildRmbSignature(location, reader, out signature, out distinctNames, out signatureFailure))
                                continue;
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                        if (string.Equals(signature, canonicalSignature, StringComparison.Ordinal))
                            continue;

                        selected = new LocationCandidate
                        {
                            Location = location,
                            Signature = signature,
                            DistinctRmbNames = distinctNames,
                        };
                        return true;
                    }
                }
            }

            return Fail("No bounded settlement candidate with a different normalized RMB signature was found.", out failure);
        }

        private static bool TryBuildRmbSignature(
            DFLocation location,
            ContentReader reader,
            out string signature,
            out int distinctNames,
            out string failure)
        {
            signature = null;
            distinctNames = 0;
            failure = null;
            if (!HasBoundedExterior(location))
                return Fail("Location is unloaded or outside the harness cell bounds.", out failure);

            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            StringBuilder identity = new StringBuilder(width * height * 20);
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            identity.Append(width.ToString(CultureInfo.InvariantCulture)).Append('x')
                .Append(height.ToString(CultureInfo.InvariantCulture)).Append('|');

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    string rawName = reader.MapFileReader.GetRmbBlockName(location, x, y);
                    string resolvedName = reader.BlockFileReader.CheckName(rawName);
                    if (string.IsNullOrWhiteSpace(resolvedName))
                        return Fail(string.Format(
                            CultureInfo.InvariantCulture,
                            "RMB cell ({0},{1}) could not be normalized by the existing BLOCKS.BSA reader.",
                            x,
                            y), out failure);

                    names.Add(resolvedName);
                    identity.Append(x.ToString(CultureInfo.InvariantCulture)).Append(',')
                        .Append(y.ToString(CultureInfo.InvariantCulture)).Append('=')
                        .Append(resolvedName.ToUpperInvariant()).Append(';');
                }
            }

            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(identity.ToString()));
                StringBuilder hex = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++)
                    hex.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                signature = hex.ToString();
            }
            distinctNames = names.Count;
            return true;
        }

        private static bool TryCollectSourceMetrics(
            DFLocation location,
            ContentReader reader,
            MeshReader meshReader,
            out SourceMetrics metrics,
            out string failure)
        {
            metrics = new SourceMetrics();
            failure = null;
            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            metrics.RmbCells = width * height;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    string blockName = reader.BlockFileReader.CheckName(
                        reader.MapFileReader.GetRmbBlockName(location, x, y));
                    DFBlock block;
                    if (string.IsNullOrWhiteSpace(blockName) || !reader.GetBlock(blockName, out block) ||
                        block.Type != DFBlock.BlockTypes.Rmb)
                        return Fail(string.Format(
                            CultureInfo.InvariantCulture,
                            "Could not read resolved RMB source block at ({0},{1}).",
                            x,
                            y), out failure);

                    DFBlock.RmbSubRecord[] subrecords = block.RmbBlock.SubRecords;
                    if (subrecords != null)
                    {
                        for (int subrecordIndex = 0; subrecordIndex < subrecords.Length; subrecordIndex++)
                        {
                            DFBlock.RmbSubRecord subrecord = subrecords[subrecordIndex];
                            metrics.Subrecords++;
                            DFBlock.RmbBlock3dObjectRecord[] exterior = subrecord.Exterior.Block3dObjectRecords;
                            DFBlock.RmbBlock3dObjectRecord[] interior = subrecord.Interior.Block3dObjectRecords;
                            metrics.Exterior3dUnits += exterior == null ? 0 : exterior.Length;
                            metrics.Interior3dUnits += interior == null ? 0 : interior.Length;

                            if (exterior == null || exterior.Length == 0)
                                continue;

                            Bounds groupBounds = new Bounds();
                            bool groupHasBounds = false;
                            for (int unitIndex = 0; unitIndex < exterior.Length; unitIndex++)
                            {
                                ModelData model;
                                if (!meshReader.GetModelData(exterior[unitIndex].ModelIdNum, out model) ||
                                    model.Vertices == null || model.Vertices.Length == 0)
                                {
                                    metrics.ModelDataFailures++;
                                    continue;
                                }

                                metrics.SourceVertexVisits += model.Vertices.Length;
                                if (metrics.SourceVertexVisits > MaxSourceVertexVisitsPerLocation)
                                    return Fail(string.Format(
                                        CultureInfo.InvariantCulture,
                                        "Source vertex-work bound exceeded ({0}); layout was not started.",
                                        MaxSourceVertexVisitsPerLocation), out failure);

                                Matrix4x4 placement = RMBLayout.GetExteriorModelMatrix(subrecord, exterior[unitIndex]);
                                Vector3 blockOrigin = new Vector3(
                                    x * RMBLayout.RMBSide,
                                    0,
                                    y * RMBLayout.RMBSide);
                                for (int vertexIndex = 0; vertexIndex < model.Vertices.Length; vertexIndex++)
                                {
                                    Vector3 position = placement.MultiplyPoint3x4(model.Vertices[vertexIndex]);
                                    Encapsulate(ref groupBounds, ref groupHasBounds, position);
                                    Encapsulate(
                                        ref metrics.C1SourceBounds,
                                        ref metrics.HasC1Bounds,
                                        position + blockOrigin);
                                }
                            }

                            if (groupHasBounds)
                            {
                                metrics.C1SubrecordGroups++;
                                Vector3 extent = groupBounds.size;
                                metrics.MaximumC1GroupExtent = Vector3.Max(metrics.MaximumC1GroupExtent, extent);
                            }
                        }
                    }

                    DFBlock.RmbBlock3dObjectRecord[] misc = block.RmbBlock.Misc3dObjectRecords;
                    metrics.Misc3dUnits += misc == null ? 0 : misc.Length;
                    if (metrics.Exterior3dUnits + metrics.Misc3dUnits > MaxSourceModelUnitsPerLocation)
                        return Fail(string.Format(
                            CultureInfo.InvariantCulture,
                            "Source model-unit bound exceeded ({0}); layout was not started.",
                            MaxSourceModelUnitsPerLocation), out failure);
                }
            }

            if (metrics.ModelDataFailures > 0)
                return Fail(string.Format(
                    CultureInfo.InvariantCulture,
                    "C1 source bounds were incomplete because {0} exterior source model(s) could not be loaded.",
                    metrics.ModelDataFailures), out failure);

            return true;
        }

        private static StockMetrics BuildAndMeasureLocation(
            DFLocation location,
            string label,
            Transform parent,
            Scene previewScene,
            int expectedRmbCount,
            out string failure)
        {
            failure = null;
            GameObject locationObject = null;

            try
            {
                locationObject = new GameObject(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} [{1}/{2}]",
                    label,
                    location.RegionName,
                    location.Name));
                SceneManager.MoveGameObjectToScene(locationObject, previewScene);
                locationObject.transform.SetParent(parent, false);

                DaggerfallLocation locationComponent = locationObject.AddComponent<DaggerfallLocation>();
                locationComponent.SetLocation(location, true);
                if (locationComponent.Summary.MapID != location.MapTableData.MapId ||
                    !locationComponent.Summary.LegacyLocation.Loaded)
                {
                    Fail("Stock DaggerfallLocation did not seal the requested location.", out failure);
                    return null;
                }

                StockMetrics metrics = MeasureStockLayout(locationObject.transform);
                if (metrics.RmbBlockRoots != expectedRmbCount)
                {
                    Fail(string.Format(
                        CultureInfo.InvariantCulture,
                        "Stock location layout created {0} RMB roots; expected {1}.",
                        metrics.RmbBlockRoots,
                        expectedRmbCount), out failure);
                    return null;
                }

                return metrics;
            }
            catch (Exception ex)
            {
                Fail(ex.GetType().Name + ": " + ex.Message, out failure);
                return null;
            }
            finally
            {
                if (locationObject != null)
                    UnityEngine.Object.DestroyImmediate(locationObject);
            }
        }

        private static StockMetrics MeasureStockLayout(Transform locationRoot)
        {
            StockMetrics metrics = new StockMetrics();
            Transform[] allTransforms = locationRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform blockRoot = allTransforms[i];
                if (!IsStockRmbRoot(blockRoot.name))
                    continue;
                metrics.RmbBlockRoots++;

                Transform models = FindDirectChild(blockRoot, "Models");
                if (models == null)
                    continue;
                for (int childIndex = 0; childIndex < models.childCount; childIndex++)
                {
                    Transform combined = models.GetChild(childIndex);
                    if (!string.Equals(combined.name, "CombinedModels", StringComparison.Ordinal))
                        continue;

                    metrics.CombinedModels++;
                    MeshFilter filter = combined.GetComponent<MeshFilter>();
                    MeshRenderer renderer = combined.GetComponent<MeshRenderer>();
                    Mesh mesh = filter == null ? null : filter.sharedMesh;
                    if (mesh == null)
                        continue;

                    metrics.CombinedVertices += mesh.vertexCount;
                    metrics.CombinedSubmeshes += mesh.subMeshCount;
                    if (renderer != null)
                        metrics.CombinedMaterialSlots += renderer.sharedMaterials.Length;
                    for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                        metrics.CombinedTriangles += (long)mesh.GetIndexCount(submesh) / 3L;

                    Bounds transformedBounds = TransformBounds(
                        mesh.bounds,
                        locationRoot.worldToLocalMatrix * combined.localToWorldMatrix);
                    if (!metrics.HasCombinedBounds)
                    {
                        metrics.CombinedBounds = transformedBounds;
                        metrics.HasCombinedBounds = true;
                    }
                    else
                    {
                        metrics.CombinedBounds.Encapsulate(transformedBounds.min);
                        metrics.CombinedBounds.Encapsulate(transformedBounds.max);
                    }
                }
            }
            return metrics;
        }

        private static void LogLocationEvidence(
            string label,
            DFLocation location,
            string signature,
            int distinctRmbNames,
            SourceMetrics source,
            StockMetrics stock)
        {
            if (source == null || stock == null)
            {
                Debug.LogError("Real-data location harness: no complete measurements for " + label + ".");
                return;
            }

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Real-data location [{0}]: MapID={1}; dimensions={2}x{3}; RMBCells={4}; distinctResolvedRMBNames={5}; orderedRmbSignature={6}; stockLayoutRmbRoots={7}; stockCombinedModels={8}; CombinedVertices={9}; CombinedTriangles={10}; CombinedSubmeshes={11}; CombinedMaterialSlots={12}; CombinedBounds={13}.",
                label,
                location.MapTableData.MapId,
                location.Exterior.ExteriorData.Width,
                location.Exterior.ExteriorData.Height,
                source.RmbCells,
                distinctRmbNames,
                signature,
                stock.RmbBlockRoots,
                stock.CombinedModels,
                stock.CombinedVertices,
                stock.CombinedTriangles,
                stock.CombinedSubmeshes,
                stock.CombinedMaterialSlots,
                FormatBounds(stock.CombinedBounds, stock.HasCombinedBounds)));

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Real-data source structure [{0}]: RMBCells={1}; RMBSubrecords={2}; exteriorSubrecord3dUnits={3}; interiorSubrecord3dUnits={4}; Misc3dUnits={5}; C1SourceGroupsPerExteriorSubrecord={6}; C1MaximumGroupExtent={7}; C1SourceVertexVisits={8}; C1LocationBounds={9}; C1SourceBoundsAreNotRenderedPages=true.",
                label,
                source.RmbCells,
                source.Subrecords,
                source.Exterior3dUnits,
                source.Interior3dUnits,
                source.Misc3dUnits,
                source.C1SubrecordGroups,
                FormatVector(source.MaximumC1GroupExtent),
                source.SourceVertexVisits,
                FormatBounds(source.C1SourceBounds, source.HasC1Bounds)));
        }

        private static bool HasBoundedExterior(DFLocation location)
        {
            if (!location.Loaded || location.Exterior.ExteriorData.BlockNames == null)
                return false;
            int width = location.Exterior.ExteriorData.Width;
            int height = location.Exterior.ExteriorData.Height;
            return width > 0 && height > 0 && width <= MaxLocationCells && height <= MaxLocationCells &&
                width * height <= MaxLocationCells &&
                location.Exterior.ExteriorData.BlockNames.Length >= width * height;
        }

        private static bool IsStockRmbRoot(string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith("DaggerfallBlock [", StringComparison.Ordinal) &&
                name.EndsWith("]", StringComparison.Ordinal);
        }

        private static Transform FindDirectChild(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child != null && string.Equals(child.name, childName, StringComparison.Ordinal))
                    return child;
            }
            return null;
        }

        private static void Encapsulate(ref Bounds bounds, ref bool hasBounds, Vector3 point)
        {
            if (!hasBounds)
            {
                bounds = new Bounds(point, Vector3.zero);
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(point);
            }
        }

        private static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            Bounds transformed = new Bounds(matrix.MultiplyPoint3x4(center), Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        transformed.Encapsulate(matrix.MultiplyPoint3x4(center + Vector3.Scale(extents, new Vector3(x, y, z))));
            return transformed;
        }

        private static string FormatBounds(Bounds bounds, bool available)
        {
            if (!available)
                return "unavailable";
            return string.Format(
                CultureInfo.InvariantCulture,
                "min={0};max={1};size={2}",
                FormatVector(bounds.min),
                FormatVector(bounds.max),
                FormatVector(bounds.size));
        }

        private static string FormatVector(Vector3 value)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "({0:F3},{1:F3},{2:F3})",
                value.x,
                value.y,
                value.z);
        }

        private static string AppendFailure(string current, string next)
        {
            return string.IsNullOrEmpty(current) ? next : current + " | " + next;
        }

        private static bool Fail(string message, out string failure)
        {
            failure = message;
            return false;
        }
    }

    internal static class PortableRuntimeV2RealDataLocationQualificationExtensions
    {
        public static int RmbBlockCount(this DFLocation location)
        {
            if (location.Exterior.ExteriorData.BlockNames == null)
                return 0;
            return location.Exterior.ExteriorData.Width * location.Exterior.ExteriorData.Height;
        }
    }
}
#endif
