#if PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
// Compile this file's existing array-application counters without enabling the
// separate continuously-running framework diagnostics owner in the Player.
#define PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
#endif

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Utility;

using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Applies an editor-cooked array representation to one stock CombinedModels
    /// renderer. Exterior and ordinary-interior renderers keep their stock mesh
    /// and materials as the climate and gameplay authority. Missing or invalid
    /// cooked data leaves the stock renderer in place.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PortableRuntimeV2CombinedModelsAtlasTarget : MonoBehaviour
    {
        public const string CatalogResourcePath =
            "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog";
        public const string PcCookedCatalogResourcePath =
            "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog";
        public const string RdbCatalogResourcePath =
            "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayCatalog";
        public const string RdbManifestResourcePath =
            "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest";

        
        private sealed class SourceTextureContentHash
        {
            public ulong Value;
            public ulong MipChainValue;

            public int TextureArchive;
            public int TextureRecord;
            public int Frame;
            public bool HasArchiveIdentity;
        }

        private static readonly ConditionalWeakTable<Texture2D, SourceTextureContentHash>
            SourceTextureContentHashes =
                new ConditionalWeakTable<Texture2D, SourceTextureContentHash>();
private static readonly List<Material> MaterialScratch = new List<Material>(16);
        private static PortableRuntimeV2CombinedModelsAtlasCatalog sharedCatalog;
        private static bool catalogChecked;
        private static PortableRuntimeV2CombinedModelsAtlasCatalog sharedPcCookedCatalog;
        private static bool pcCookedCatalogChecked;
        private static bool pcCookedCatalogValid;
        private static PortableRuntimeV2RdbArrayResourceManifest sharedRdbManifest;
        private static bool rdbCatalogChecked;
        private static bool rdbCatalogValid;
        #if UNITY_EDITOR
        private static bool suppressAtlasPresentationForPlaySession;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAtlasPresentationSuppressionForPlaySession()
        {
            suppressAtlasPresentationForPlaySession = false;
        }

        public static void SuppressAtlasPresentationForCurrentPlaySession(
            out int targetCount,
            out int restoredCount,
            out int atlasAppliedCount)
        {
            suppressAtlasPresentationForPlaySession = true;
            targetCount = 0;
            restoredCount = 0;
            atlasAppliedCount = 0;

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target == null || !target.IsConfiguredSource)
                    continue;

                targetCount++;
                if (target.atlasApplied && target.RestoreStockPresentation())
                    restoredCount++;
                if (target.atlasApplied)
                    atlasAppliedCount++;
            }
        }
#endif
private static bool catalogValid;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
        private static string catalogValidationError;
        private static string pcCookedCatalogValidationError;
        private static string rdbCatalogValidationError;
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
        private static int diagnosticApplyAttempts;
        private static int diagnosticApplySuccesses;
        private static int diagnosticMeshBuildAttempts;
        private static int diagnosticMeshInputReadyTargets;
        private static int diagnosticCompatibilityRejectSlots;
        private static readonly int[] diagnosticCompatibilityRejectReasons =
            new int[(int)PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.Count];
        private static readonly int[] diagnosticApplyFailureGroups = new int[8];
        private static readonly string[] diagnosticApplyFailureGroupNames =
        {
            "cache", "target", "stock", "mesh", "submesh", "ownership", "rdb", "other",
        };
        private static readonly string[] diagnosticCompatibilityRejectReasonNames =
        {
            "mat", "tex", "asset", "shader0", "shader", "propMain", "propColor",
            "aniso", "bias", "filter", "srgb", "wrapU", "wrapV", "pow2W",
            "pow2H", "mips", "queue", "emission", "texRef", "tintR", "tintG",
            "tintB", "tintA",
        };
        private static int diagnosticCompatibleSlots;
        private static int diagnosticCatalogEntryHits;
        private static int diagnosticCatalogEntryMisses;
        private static int diagnosticPageContractRejects;
        private static int diagnosticSourceHashReady;
        private static int diagnosticSourceHashUnavailable;
        private static int diagnosticSourceHashMismatches;
        private static int diagnosticMappedSlots;
        private static int diagnosticCatalogPageCount = -1;
        private static int diagnosticCatalogEntryCount;
        private static int diagnosticArrayReadyPages;
        private static int diagnosticMaterialReadyPages;
        private static int diagnosticShaderReadyPages;
        private static int diagnosticCapabilityReadyPages;
        private static string diagnosticCatalogState = "unchecked";
        private static string diagnosticCatalogSource = "unchecked";
        private static string diagnosticCatalogError = "unchecked";
        private static string diagnosticFirstFailure = "none";
        private static string diagnosticLastBuildFailure = "none";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetArrayApplyDiagnostics()
        {
            sharedRdbManifest = null;
            rdbCatalogChecked = false;
            rdbCatalogValid = false;
            sharedPcCookedCatalog = null;
            pcCookedCatalogChecked = false;
            pcCookedCatalogValid = false;
            diagnosticApplyAttempts = 0;
            diagnosticApplySuccesses = 0;
            diagnosticMeshBuildAttempts = 0;
            diagnosticMeshInputReadyTargets = 0;
            diagnosticCompatibilityRejectSlots = 0;
            Array.Clear(
                diagnosticCompatibilityRejectReasons,
                0,
                diagnosticCompatibilityRejectReasons.Length);
            Array.Clear(diagnosticApplyFailureGroups, 0, diagnosticApplyFailureGroups.Length);
            diagnosticCompatibleSlots = 0;
            diagnosticCatalogEntryHits = 0;
            diagnosticCatalogEntryMisses = 0;
            diagnosticPageContractRejects = 0;
            diagnosticSourceHashReady = 0;
            diagnosticSourceHashUnavailable = 0;
            diagnosticSourceHashMismatches = 0;
            diagnosticMappedSlots = 0;
            diagnosticCatalogPageCount = -1;
            diagnosticCatalogEntryCount = 0;
            diagnosticArrayReadyPages = 0;
            diagnosticMaterialReadyPages = 0;
            diagnosticShaderReadyPages = 0;
            diagnosticCapabilityReadyPages = 0;
            diagnosticCatalogState = "unchecked";
            diagnosticCatalogSource = "unchecked";
            diagnosticCatalogError = "unchecked";
            diagnosticFirstFailure = "none";
            diagnosticLastBuildFailure = "none";
        }

        public static string GetArrayApplyDiagnosticSummary()
        {
            bool applyCountersAvailable = diagnosticApplyAttempts > 0 || diagnosticMeshBuildAttempts > 0;
            if (!applyCountersAvailable)
            {
                return "ARRAY APPLY mode=" + PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(
                        PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource) +
                    " diagnosticOverride=" + PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive +
                    " state=unobserved cat=UNAVAILABLE source=UNAVAILABLE" +
                    " pages=UNAVAILABLE tex=UNAVAILABLE mat=UNAVAILABLE sh=UNAVAILABLE" +
                    " cap=UNAVAILABLE entries=UNAVAILABLE slots=UNAVAILABLE compat=UNAVAILABLE" +
                    " hit=UNAVAILABLE miss=UNAVAILABLE page=UNAVAILABLE src=UNAVAILABLE" +
                    " no-src=UNAVAILABLE hash=UNAVAILABLE map=UNAVAILABLE" +
                    " mesh=UNAVAILABLE apply=UNAVAILABLE failEvents=UNAVAILABLE why=UNAVAILABLE";
            }

            string error = diagnosticCatalogError;
            if (diagnosticCatalogState == "invalid" && !string.IsNullOrEmpty(error))
                error = " err=" + error.Replace(' ', '_').TrimEnd('.');
            else
                error = string.Empty;

            return "ARRAY APPLY mode=" + PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(
                    PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource) +
                " diagnosticOverride=" + PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive +
                " cat=" + diagnosticCatalogState +
                " source=" + diagnosticCatalogSource + error +
                " pages=" + diagnosticCatalogPageCount +
                " tex=" + diagnosticArrayReadyPages +
                " mat=" + diagnosticMaterialReadyPages +
                " sh=" + diagnosticShaderReadyPages +
                " cap=" + diagnosticCapabilityReadyPages +
                " entries=" + diagnosticCatalogEntryCount + "\n" +
                "slots reject=" + diagnosticCompatibilityRejectSlots +
                FormatDiagnosticCompatibilityRejectReasons() +
                " compat=" + diagnosticCompatibleSlots +
                " hit=" + diagnosticCatalogEntryHits +
                " miss=" + diagnosticCatalogEntryMisses +
                " page=" + diagnosticPageContractRejects +
                " src=" + diagnosticSourceHashReady +
                " no-src=" + diagnosticSourceHashUnavailable +
                " hash=" + diagnosticSourceHashMismatches +
                " map=" + diagnosticMappedSlots +
                " mesh=" + diagnosticMeshInputReadyTargets + "/" + diagnosticMeshBuildAttempts +
                " apply=" + diagnosticApplySuccesses + "/" + diagnosticApplyAttempts +
                " failEvents=" + FormatDiagnosticApplyFailureGroups() +
                " why=" + diagnosticFirstFailure;
        }

        public static string GetFreezeIsolationOverlaySummary()
        {
#if (UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS) && !PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            return string.Format(
                CultureInfo.InvariantCulture,
                "compat={0} | map={1}\nmesh={2}/{3} | apply={4}/{5}\nrshname={6} | why={7}",
                diagnosticCompatibleSlots,
                diagnosticMappedSlots,
                diagnosticMeshInputReadyTargets,
                diagnosticMeshBuildAttempts,
                diagnosticApplySuccesses,
                diagnosticApplyAttempts,
                diagnosticCompatibilityRejectReasons[(int)
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.ShaderNameMismatch],
                diagnosticFirstFailure);
#else
            return "array diagnostics unavailable";
#endif
        }

        public static bool TryGetFreezeIsolationCounterFingerprint(out int fingerprint)
        {
            fingerprint = 0;
            if (diagnosticApplyAttempts <= 0 && diagnosticMeshBuildAttempts <= 0)
                return false;

            unchecked
            {
                int value = 17;
                value = value * 31 + diagnosticApplyAttempts;
                value = value * 31 + diagnosticApplySuccesses;
                value = value * 31 + diagnosticMeshBuildAttempts;
                value = value * 31 + diagnosticMeshInputReadyTargets;
                value = value * 31 + diagnosticCompatibilityRejectSlots;
                value = value * 31 + diagnosticCompatibleSlots;
                value = value * 31 + diagnosticMappedSlots;
                value = value * 31 + diagnosticCatalogPageCount;
                value = value * 31 + diagnosticArrayReadyPages;
                value = value * 31 + diagnosticMaterialReadyPages;
                value = value * 31 + diagnosticShaderReadyPages;
                value = value * 31 + diagnosticCapabilityReadyPages;
                value = value * 31 + diagnosticCompatibilityRejectReasons[(int)
                    PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.ShaderNameMismatch];
                value = value * 31 + (diagnosticCatalogState == null ? 0 : diagnosticCatalogState.GetHashCode());
                value = value * 31 + (diagnosticFirstFailure == null ? 0 : diagnosticFirstFailure.GetHashCode());
                fingerprint = value;
            }

            return true;
        }

        public static string BuildFreezeIsolationSnapshot()
        {
            return BuildFreezeIsolationSnapshot(
                "unspecified",
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                "explicit-call",
                "manual-trigger",
                "unknown",
                "none");
        }

        public static string BuildFreezeIsolationSnapshot(
            string trigger,
            string outcome,
            string counterState,
            string failureState)
        {
            return BuildFreezeIsolationSnapshot(
                "unspecified",
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                trigger,
                outcome,
                counterState,
                failureState);
        }

        internal static string BuildFreezeIsolationSnapshot(
            string phase,
            string sceneName,
            string trigger,
            string outcome,
            string counterState,
            string failureState)
        {
            if (!Application.isPlaying)
                return string.Empty;

            int residentExteriorTargets;
            int arrayAppliedTargets;
            int stockOrFallbackTargets;
            int pcCookedAppliedTargets;
            int deviceCacheAppliedTargets;
            GetCurrentPresentationCountsForScene(
                sceneName,
                out residentExteriorTargets,
                out arrayAppliedTargets,
                out stockOrFallbackTargets,
                out int eligibleExteriorTargets,
                out pcCookedAppliedTargets,
                out deviceCacheAppliedTargets);

            int shaderNameRejects = diagnosticCompatibilityRejectReasons[(int)
                PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason.ShaderNameMismatch];
            bool applyCountersAvailable = diagnosticApplyAttempts > 0 || diagnosticMeshBuildAttempts > 0;
            string unavailable = "UNAVAILABLE";
            string why = applyCountersAvailable
                ? (string.IsNullOrEmpty(diagnosticFirstFailure) ? "none" : diagnosticFirstFailure)
                : unavailable;

            string ownerSummary = string.Format(
                CultureInfo.InvariantCulture,
                "[V2_ARRAY_FREEZE_SNAPSHOT] phase={0} scene={1} trigger={2} outcome={3} counterState={4} failure={5} ownerCensus=scene-exterior-complete counterScope=process-cumulative cacheScope=process-cumulative enabled={6} sourceMode={7} diagnosticOverride={8} resident={9} eligible={10} array-applied={11} pc-cooked={12} device-cache={13} stock/fallback={14} compat={15} map={16} mesh={17} apply={18} rshname={19} why={20} failEvents={21}",
                FormatDiagnosticSnapshotToken(phase),
                FormatDiagnosticSnapshotToken(sceneName),
                string.IsNullOrEmpty(trigger) ? "UNAVAILABLE" : trigger.Replace(' ', '_'),
                string.IsNullOrEmpty(outcome) ? "UNAVAILABLE" : outcome.Replace(' ', '_'),
                string.IsNullOrEmpty(counterState) ? "UNAVAILABLE" : counterState.Replace(' ', '_'),
                string.IsNullOrEmpty(failureState) ? "none" : failureState.Replace(' ', '_'),
                PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled,
                PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(
                    PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource),
                PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive,
                residentExteriorTargets,
                eligibleExteriorTargets,
                arrayAppliedTargets,
                pcCookedAppliedTargets,
                deviceCacheAppliedTargets,
                stockOrFallbackTargets,
                applyCountersAvailable ? diagnosticCompatibleSlots.ToString(CultureInfo.InvariantCulture) : unavailable,
                applyCountersAvailable ? diagnosticMappedSlots.ToString(CultureInfo.InvariantCulture) : unavailable,
                applyCountersAvailable
                    ? diagnosticMeshInputReadyTargets + "/" + diagnosticMeshBuildAttempts
                    : unavailable,
                applyCountersAvailable
                    ? diagnosticApplySuccesses + "/" + diagnosticApplyAttempts
                    : unavailable,
                applyCountersAvailable ? shaderNameRejects.ToString(CultureInfo.InvariantCulture) : unavailable,
                why,
                applyCountersAvailable ? FormatDiagnosticApplyFailureGroups() : unavailable);
            return ownerSummary + "\n" +
                GetArrayApplyDiagnosticSummary() + "\n" +
                PortableRuntimeV2RuntimeCookerPoc.GetArrayRuntimeCacheDiagnosticSummary();
        }

        private static string FormatDiagnosticSnapshotToken(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "UNAVAILABLE";

            return value.Replace(' ', '_').Replace('\r', '_').Replace('\n', '_').Replace('=', '-');
        }

        private static string FormatDiagnosticCompatibilityRejectReasons()
        {
            StringBuilder builder = new StringBuilder(240);
            for (int reason = 1; reason < diagnosticCompatibilityRejectReasons.Length; reason++)
            {
                builder.Append(" r");
                builder.Append(diagnosticCompatibilityRejectReasonNames[reason - 1]);
                builder.Append('=');
                builder.Append(diagnosticCompatibilityRejectReasons[reason]);
            }

            return builder.ToString();
        }

        private static string FormatDiagnosticApplyFailureGroups()
        {
            StringBuilder builder = new StringBuilder(128);
            for (int i = 0; i < diagnosticApplyFailureGroups.Length; i++)
            {
                if (diagnosticApplyFailureGroups[i] <= 0)
                    continue;
                if (builder.Length > 0)
                    builder.Append(',');
                builder.Append(diagnosticApplyFailureGroupNames[i]);
                builder.Append('=');
                builder.Append(diagnosticApplyFailureGroups[i]);
            }
            return builder.Length == 0 ? "none" : builder.ToString();
        }

        private static void RecordArrayApplyFailure(string reason)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            diagnosticApplyFailureGroups[GetDiagnosticApplyFailureGroup(reason)]++;
#endif
            if (diagnosticFirstFailure == "none")
                diagnosticFirstFailure = reason;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
        private static int GetDiagnosticApplyFailureGroup(string reason)
        {
            if (string.IsNullOrEmpty(reason))
                return 7;
            if (reason.StartsWith("device-array-cache", StringComparison.Ordinal))
                return 0;
            if (reason.StartsWith("target-prerequisite", StringComparison.Ordinal))
                return 1;
            if (reason.StartsWith("stock-presentation", StringComparison.Ordinal) ||
                reason.StartsWith("device-array-setting-off", StringComparison.Ordinal))
                return 2;
            if (reason.IndexOf("submesh", StringComparison.OrdinalIgnoreCase) >= 0)
                return 4;
            if (reason.StartsWith("rdb", StringComparison.Ordinal))
                return 6;
            if (reason.IndexOf("mesh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                reason.IndexOf("build", StringComparison.OrdinalIgnoreCase) >= 0)
                return 3;
            if (reason.IndexOf("ownership", StringComparison.OrdinalIgnoreCase) >= 0)
                return 5;
            return 7;
        }
#endif

        private static void SetDiagnosticBuildFailure(string reason)
        {
            if (diagnosticLastBuildFailure == "none")
                diagnosticLastBuildFailure = reason;
        }

        private static void CaptureCatalogDiagnosticState(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog,
            bool isValid,
            string error,
            string source)
        {
            diagnosticCatalogState = catalog == null ? "missing" : isValid ? "valid" : "invalid";
            diagnosticCatalogSource = source;
            diagnosticCatalogError = error ?? "none";
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] pages = GetCatalogPages(catalog);
            diagnosticCatalogPageCount = pages == null ? 0 : pages.Length;
            diagnosticCatalogEntryCount = catalog == null ? 0 : catalog.EntryCount;
            diagnosticArrayReadyPages = 0;
            diagnosticMaterialReadyPages = 0;
            diagnosticShaderReadyPages = 0;
            diagnosticCapabilityReadyPages = 0;
            if (pages == null)
                return;

            for (int i = 0; i < pages.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = pages[i];
                Texture2DArray texture = page.TextureArray;
                if (texture != null && texture.width == page.ArrayWidth &&
                    texture.height == page.ArrayHeight && texture.depth == page.SliceCount &&
                    texture.mipmapCount == page.MipCount)
                    diagnosticArrayReadyPages++;

                Material material = page.Material;
                if (material != null && material.HasProperty("_AtlasArray") &&
                    material.HasProperty("_ArraySize") &&
                    material.HasProperty("_AtlasMipCount") &&
                    material.GetTexture("_AtlasArray") == texture && material.renderQueue == 2000)
                    diagnosticMaterialReadyPages++;

                Shader shader = page.RuntimeArrayShader != null
                    ? page.RuntimeArrayShader
                    : material == null ? null : material.shader;
                if (shader != null && shader.isSupported &&
                    shader.name == PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName)
                    diagnosticShaderReadyPages++;

                if (PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    page.ArrayWidth,
                    page.ArrayHeight,
                    page.SliceCount))
                    diagnosticCapabilityReadyPages++;
            }
        }

        private static void CaptureRdbManifestDiagnosticState(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            bool isValid,
            string error)
        {
            diagnosticCatalogState = manifest == null ? "missing" : isValid ? "valid" : "invalid";
            diagnosticCatalogSource = "rdb-manifest";
            diagnosticCatalogError = error ?? "none";
            diagnosticCatalogPageCount = manifest == null ? 0 : manifest.PageCount;
            diagnosticCatalogEntryCount = manifest == null ? 0 : manifest.EntryCount;
            // Page objects are intentionally not loaded during manifest validation.
            diagnosticArrayReadyPages = 0;
            diagnosticMaterialReadyPages = 0;
            diagnosticShaderReadyPages = 0;
            diagnosticCapabilityReadyPages = 0;
        }
#endif

        [SerializeField] private bool exteriorSource;
        [SerializeField] private bool interiorSource;

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private DaggerfallMesh daggerfallMesh;
        private Mesh stockMesh;
        private Material[] stockMaterials;
        private Mesh atlasMesh;
        private Material[] atlasMaterials;
        private PortableRuntimeV2CombinedModelsArraySource preparedAtlasSource;
        private PortableRuntimeV2CombinedModelsArraySource appliedAtlasSource;
        private bool atlasApplied;
        private bool hybridRuntimePresentationLeaseActive;
        private bool hybridRuntimePresentationWasAtlasApplied;
        private Mesh hybridRuntimeExpectedMesh;
        private Material hybridRuntimeExpectedMaterial;

        public bool IsExteriorSource { get { return exteriorSource; } }
        public bool IsInteriorSource { get { return interiorSource; } }
        public bool IsAtlasApplied { get { return atlasApplied; } }
        public PortableRuntimeV2CombinedModelsArraySource AppliedArraySource
        {
            get { return IsAtlasPresentationActive ? appliedAtlasSource : PortableRuntimeV2CombinedModelsArraySource.Stock; }
        }
        private bool IsConfiguredSource { get { return exteriorSource || interiorSource; } }
        public bool IsAtlasPresentationActive
        {
            get
            {
                Mesh ignoredStockMesh;
                Material[] ignoredStockMaterials;
                return atlasApplied && TryGetStockPresentation(
                    out ignoredStockMesh,
                    out ignoredStockMaterials);
            }
        }
        public Mesh StockMesh { get { return stockMesh; } }
        public Material[] StockMaterials { get { return stockMaterials; } }
        public Mesh AtlasMesh { get { return atlasMesh; } }
        public Material[] AtlasMaterials { get { return atlasMaterials; } }

        /// <summary>
        /// Counts active exterior targets and verifies that array mesh/material
        /// references are still the presentation actually assigned to each renderer.
        /// This is read-only diagnostic state; it does not trigger target refresh.
        /// </summary>
        public static void GetCurrentPresentationCounts(
            out int residentExteriorTargets,
            out int arrayAppliedTargets,
            out int stockOrFallbackTargets)
        {
            GetCurrentPresentationCounts(
                out residentExteriorTargets,
                out arrayAppliedTargets,
                out stockOrFallbackTargets,
                out int ignoredEligibleTargets,
                out int ignoredPcCookedTargets,
                out int ignoredDeviceCacheTargets);
        }

        private static void GetCurrentPresentationCounts(
            out int residentExteriorTargets,
            out int arrayAppliedTargets,
            out int stockOrFallbackTargets,
            out int eligibleExteriorTargets,
            out int pcCookedAppliedTargets,
            out int deviceCacheAppliedTargets)
        {
            GetCurrentPresentationCountsForScene(
                null,
                out residentExteriorTargets,
                out arrayAppliedTargets,
                out stockOrFallbackTargets,
                out eligibleExteriorTargets,
                out pcCookedAppliedTargets,
                out deviceCacheAppliedTargets);
        }

        /// <summary>
        /// Counts live exterior owners by the source actually assigned to their
        /// renderer, after verifying mesh and material ownership.
        /// </summary>
        public static void GetCurrentPresentationCountsBySource(
            out int residentExteriorTargets,
            out int eligibleExteriorTargets,
            out int pcCookedAppliedTargets,
            out int deviceCacheAppliedTargets,
            out int stockOrFallbackTargets)
        {
            GetCurrentPresentationCountsForScene(
                null,
                out residentExteriorTargets,
                out int ignoredAppliedTargets,
                out stockOrFallbackTargets,
                out eligibleExteriorTargets,
                out pcCookedAppliedTargets,
                out deviceCacheAppliedTargets);
        }

        private static void GetCurrentPresentationCountsForScene(
            string sceneName,
            out int residentExteriorTargets,
            out int arrayAppliedTargets,
            out int stockOrFallbackTargets,
            out int eligibleExteriorTargets,
            out int pcCookedAppliedTargets,
            out int deviceCacheAppliedTargets)
        {
            residentExteriorTargets = 0;
            arrayAppliedTargets = 0;
            stockOrFallbackTargets = 0;
            eligibleExteriorTargets = 0;
            pcCookedAppliedTargets = 0;
            deviceCacheAppliedTargets = 0;

            if (!Application.isPlaying)
                return;

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            CountCurrentPresentationTargets(
                targets,
                sceneName,
                out residentExteriorTargets,
                out arrayAppliedTargets,
                out stockOrFallbackTargets,
                out eligibleExteriorTargets,
                out pcCookedAppliedTargets,
                out deviceCacheAppliedTargets);
        }

        private static void CountCurrentPresentationTargets(
            PortableRuntimeV2CombinedModelsAtlasTarget[] targets,
            string sceneName,
            out int residentExteriorTargets,
            out int arrayAppliedTargets,
            out int stockOrFallbackTargets,
            out int eligibleExteriorTargets,
            out int pcCookedAppliedTargets,
            out int deviceCacheAppliedTargets)
        {
            residentExteriorTargets = 0;
            arrayAppliedTargets = 0;
            stockOrFallbackTargets = 0;
            eligibleExteriorTargets = 0;
            pcCookedAppliedTargets = 0;
            deviceCacheAppliedTargets = 0;

            if (targets == null)
                return;

            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target == null || !target.exteriorSource)
                    continue;
                if (!string.IsNullOrEmpty(sceneName) &&
                    !string.Equals(target.gameObject.scene.name, sceneName, StringComparison.Ordinal))
                    continue;

                residentExteriorTargets++;
                if (target.meshFilter != null && target.meshRenderer != null &&
                    target.stockMesh != null && target.stockMaterials != null &&
                    target.stockMaterials.Length > 0)
                    eligibleExteriorTargets++;
                if (target.IsAtlasPresentationActive)
                {
                    arrayAppliedTargets++;
                    if (target.appliedAtlasSource == PortableRuntimeV2CombinedModelsArraySource.PcCooked)
                        pcCookedAppliedTargets++;
                    else if (target.appliedAtlasSource == PortableRuntimeV2CombinedModelsArraySource.DeviceCache)
                        deviceCacheAppliedTargets++;
                }
            }

            stockOrFallbackTargets = residentExteriorTargets - arrayAppliedTargets;
        }

        private void OnEnable()
        {
            if (Application.isPlaying && IsConfiguredSource)
                InitializeConfiguredSource();
        }

        private void OnDestroy()
        {
            RestoreIfStillOwned();
            DestroyAtlasMesh();
        }

        public void ConfigureAsExterior()
        {
            exteriorSource = true;
            interiorSource = false;
            InitializeConfiguredSource();
        }

        public void ConfigureAsInterior()
        {
            exteriorSource = false;
            interiorSource = true;
            InitializeConfiguredSource();
        }

        public static void ReloadCatalogAndRefreshTargets()
        {
            sharedCatalog = null;
            catalogChecked = false;
            catalogValid = false;
            sharedPcCookedCatalog = null;
            pcCookedCatalogChecked = false;
            pcCookedCatalogValid = false;
            sharedRdbManifest = null;
            rdbCatalogChecked = false;
            rdbCatalogValid = false;

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null && targets[i].IsConfiguredSource)
                    targets[i].RefreshFromStockMaterials();
        }

        /// <summary>
        /// Restores active exterior Array presentations before the shared
        /// device-generated page assets are invalidated or rebuilt.
        /// </summary>
        internal static bool RestoreAllForDeviceArrayCacheRefresh()
        {
            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>(true);
            bool restored = true;
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target == null || !target.IsConfiguredSource)
                    continue;

                target.BeforeSourceMaterialsChange();
                bool stillUsesAtlasMesh = target.meshFilter != null &&
                    target.meshFilter.sharedMesh == target.atlasMesh;
                bool stillUsesAtlasMaterials = target.meshRenderer != null &&
                    target.atlasMaterials != null && target.CurrentMaterialsMatch(target.atlasMaterials);
                if (target.hybridRuntimePresentationLeaseActive || target.atlasApplied ||
                    stillUsesAtlasMesh || stillUsesAtlasMaterials)
                {
                    restored = false;
                }
                else
                {
                    target.DestroyAtlasMesh();
                }
            }
            return restored;
        }

        public bool TryGetStockPresentation(out Mesh mesh, out Material[] materials)
        {
            mesh = null;
            materials = null;
            if (!IsConfiguredSource || stockMesh == null || stockMaterials == null ||
                meshFilter == null || meshRenderer == null)
                return false;

            if (hybridRuntimePresentationLeaseActive)
            {
                bool stockPresentationIsCurrent = meshFilter.sharedMesh == stockMesh &&
                    CurrentMaterialsMatch(stockMaterials);
                bool hybridPresentationIsCurrent = hybridRuntimeExpectedMesh != null &&
                    hybridRuntimeExpectedMaterial != null &&
                    meshFilter.sharedMesh == hybridRuntimeExpectedMesh &&
                    CurrentSingleMaterialMatches(hybridRuntimeExpectedMaterial);
                if (!stockPresentationIsCurrent && !hybridPresentationIsCurrent)
                    return false;

                mesh = stockMesh;
                materials = stockMaterials;
                return true;
            }

            if (atlasApplied)
            {
                if (meshFilter.sharedMesh != atlasMesh ||
                    !CurrentMaterialsMatch(atlasMaterials))
                    return false;
            }
            else if (meshFilter.sharedMesh != stockMesh ||
                     !CurrentMaterialsMatch(stockMaterials))
            {
                return false;
            }

            mesh = stockMesh;
            materials = stockMaterials;
            return true;
        }

        /// <summary>
        /// Temporarily yields the exact exterior source to the Universal RMB
        /// lease. The tier owner keeps renderer-enable authority; this target
        /// continues to expose the original stock identity while the expected
        /// hybrid mesh/material pair is installed.
        /// </summary>
        internal bool TryBeginHybridRuntimePresentationLease(
            out Mesh mesh,
            out Material[] materials)
        {
            mesh = null;
            materials = null;
            if (!IsConfiguredSource || !exteriorSource || !EnsureComponents() ||
                hybridRuntimePresentationLeaseActive)
                return false;

            bool wasAtlasApplied = atlasApplied;
            if (wasAtlasApplied && !RestoreStockPresentation())
                return false;

            if (!EnsureStockPresentation())
            {
                if (wasAtlasApplied)
                    TryRestoreStoredAtlasPresentation();
                return false;
            }

            hybridRuntimePresentationLeaseActive = true;
            hybridRuntimePresentationWasAtlasApplied = wasAtlasApplied;
            hybridRuntimeExpectedMesh = null;
            hybridRuntimeExpectedMaterial = null;
            mesh = stockMesh;
            materials = stockMaterials;
            return true;
        }

        internal bool TrySetHybridRuntimePresentation(
            Mesh expectedMesh,
            Material expectedMaterial)
        {
            if (!hybridRuntimePresentationLeaseActive || expectedMesh == null ||
                expectedMaterial == null || meshFilter == null || meshRenderer == null ||
                meshFilter.sharedMesh != stockMesh || !CurrentMaterialsMatch(stockMaterials))
                return false;

            hybridRuntimeExpectedMesh = expectedMesh;
            hybridRuntimeExpectedMaterial = expectedMaterial;
            return true;
        }

        /// <summary>
        /// Swaps the mesh inside an active Universal RMB Hybrid lease while
        /// preserving Atlas' exact renderer expectation. Only the current
        /// expected Hybrid mesh/material pair may be replaced.
        /// </summary>
        internal bool TrySwapHybridRuntimeMesh(
            Mesh currentExpectedMesh,
            Mesh nextExpectedMesh,
            Material expectedMaterial)
        {
            if (!hybridRuntimePresentationLeaseActive || currentExpectedMesh == null ||
                nextExpectedMesh == null || expectedMaterial == null ||
                meshFilter == null || meshRenderer == null ||
                meshFilter.sharedMesh != currentExpectedMesh ||
                hybridRuntimeExpectedMesh != currentExpectedMesh ||
                hybridRuntimeExpectedMaterial != expectedMaterial ||
                !CurrentSingleMaterialMatches(expectedMaterial))
                return false;

            meshFilter.sharedMesh = nextExpectedMesh;
            hybridRuntimeExpectedMesh = nextExpectedMesh;
            return meshFilter.sharedMesh == nextExpectedMesh &&
                CurrentSingleMaterialMatches(expectedMaterial);
        }

        internal bool TryEndHybridRuntimePresentationLease()
        {
            if (!hybridRuntimePresentationLeaseActive)
                return true;

            // The runtime owner must restore the exact stock source before
            // this lease ends. Never overwrite an unknown third-party state.
            if (meshFilter == null || meshRenderer == null || stockMesh == null ||
                meshFilter.sharedMesh != stockMesh || !CurrentMaterialsMatch(stockMaterials))
                return false;

            bool restoreAtlas = hybridRuntimePresentationWasAtlasApplied;
            hybridRuntimePresentationLeaseActive = false;
            hybridRuntimePresentationWasAtlasApplied = false;
            hybridRuntimeExpectedMesh = null;
            hybridRuntimeExpectedMaterial = null;

            if (restoreAtlas)
            {
                PortableRuntimeV2CombinedModelsArraySource selectedSource =
                    PortableRuntimeV2CombinedModelsArraySourceSelector.GetEffectiveSource(exteriorSource);
                if (selectedSource == preparedAtlasSource)
                    TryRestoreStoredAtlasPresentation();
                else
                {
                    DestroyAtlasMesh();
                    TryApply();
                }
            }

            return true;
        }

        public bool OwnsExpectedPresentation(Mesh expectedStockMesh, Material[] expectedStockMaterials)
        {
            if (!TryGetStockPresentation(out Mesh currentStockMesh, out Material[] currentStockMaterials))
                return false;

            return ReferenceEquals(currentStockMesh, expectedStockMesh) &&
                MaterialArraysEqual(currentStockMaterials, expectedStockMaterials);
        }

        public bool RestoreStockPresentation()
        {
            if (!atlasApplied)
                return stockMesh != null && meshFilter != null && meshRenderer != null;

            if (meshFilter == null || meshRenderer == null || atlasMesh == null ||
                meshFilter.sharedMesh != atlasMesh || !CurrentMaterialsMatch(atlasMaterials))
                return false;

            meshFilter.sharedMesh = stockMesh;
            meshRenderer.sharedMaterials = stockMaterials;
            atlasApplied = false;
            appliedAtlasSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
            return true;
        }

public void BeforeSourceMaterialsChange()
        {
            if (hybridRuntimePresentationLeaseActive)
                return;

            if (!atlasApplied)
                return;

            // The filter and renderer are separate ownership checks so an
            // external material change is preserved while our private mesh is
            // restored before stock climate/dungeon logic runs.
            if (meshFilter != null && meshFilter.sharedMesh == atlasMesh)
                meshFilter.sharedMesh = stockMesh;
            if (meshRenderer != null && CurrentMaterialsMatch(atlasMaterials))
                meshRenderer.sharedMaterials = stockMaterials;
            atlasApplied = false;
            appliedAtlasSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
            DestroyAtlasMesh();
        }

        public void AfterSourceMaterialsChange()
        {
            RefreshFromStockMaterials();
        }

        public bool TryApply()
        {
            return TryApplyCore();
        }

        private bool TryApplyCore()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            diagnosticApplyAttempts++;
            diagnosticLastBuildFailure = "none";
#endif
            PortableRuntimeV2CombinedModelsArraySource selectedSource =
                PortableRuntimeV2CombinedModelsArraySourceSelector.GetEffectiveSource(exteriorSource);
            if (selectedSource == PortableRuntimeV2CombinedModelsArraySource.Stock)
            {
                bool restored = atlasApplied ? RestoreStockPresentation() : EnsureStockPresentation();
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                if (!restored)
                    RecordArrayApplyFailure("stock-mode-restore-failed");
#endif
                if (restored && atlasMesh != null)
                    DestroyAtlasMesh();
                return restored;
            }

            if (!Application.isPlaying || !IsConfiguredSource || !EnsureComponents())
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("target-prerequisite");
#endif
                return false;
            }

            // The startup scene shows demo buildings behind the main menu.
            // Array presentation there serves no performance purpose and its
            // lighting differs from the stock shader, so keep the menu visuals
            // stock and apply arrays only in the gameplay scene.
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "DaggerfallUnityGame")
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("non-gameplay-scene");
#endif
                return false;
            }

            if (hybridRuntimePresentationLeaseActive)
            {
                Mesh ignoredStockMesh;
                Material[] ignoredStockMaterials;
                return TryGetStockPresentation(out ignoredStockMesh, out ignoredStockMaterials);
            }

#if UNITY_EDITOR
            if (suppressAtlasPresentationForPlaySession)
            {
                if (atlasApplied)
                    return RestoreStockPresentation();

                return EnsureStockPresentation();
            }
#endif

            if (atlasApplied)
            {
                bool presentationStillOwned = meshFilter.sharedMesh == atlasMesh &&
                    CurrentMaterialsMatch(atlasMaterials);
                if (!presentationStillOwned)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    RecordArrayApplyFailure("array-presentation-ownership");
#endif
                    return false;
                }
                if (appliedAtlasSource == selectedSource)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    diagnosticApplySuccesses++;
#endif
                    return true;
                }

                if (!RestoreStockPresentation())
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    RecordArrayApplyFailure("array-source-change-ownership");
#endif
                    return false;
                }
                DestroyAtlasMesh();
            }

            if (!EnsureStockPresentation())
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("stock-presentation");
#endif
                return false;
            }

            PortableRuntimeV2CombinedModelsAtlasCatalog catalog = null;
            if (selectedSource == PortableRuntimeV2CombinedModelsArraySource.PcCooked)
            {
                catalog = GetValidPcCookedCatalog();
                if (catalog == null)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    RecordArrayApplyFailure("pc-cooked-catalog:" +
                        (pcCookedCatalogValidationError ?? "missing-or-invalid"));
#endif
                    return EnsureStockPresentation();
                }
            }
            else if (selectedSource == PortableRuntimeV2CombinedModelsArraySource.DeviceCache)
            {
                string deviceCacheError = null;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
                if (!PortableRuntimeV2RuntimeCookerPoc.TryGetDeviceCacheArrayCatalog(
                        out catalog, out deviceCacheError))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    RecordArrayApplyFailure(
                        "device-array-cache:" + (deviceCacheError ?? "missing-or-invalid"));
#endif
                    // A missing or rejected device cache leaves the captured stock
                    // presentation authoritative; it never falls through to the
                    // packaged PC-cooked catalog.
                    return EnsureStockPresentation();
                }
#else
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("device-array-cache-provider-unavailable");
#endif
                return EnsureStockPresentation();
#endif
            }
            else
            {
                return EnsureStockPresentation();
            }

            Mesh candidateMesh;
            Material[] candidateMaterials;
            int mappedSlots;
            if (!TryBuildAtlasPresentation(
                    catalog,
                    null,
                    daggerfallMesh,
                    meshRenderer,
                    out candidateMesh,
                    out candidateMaterials,
                    out mappedSlots,
                    null,
                    null))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure(
                    diagnosticLastBuildFailure == "none" ? "atlas-mesh-build" : diagnosticLastBuildFailure);
#endif
                return false;
            }

            if (candidateMesh == null || candidateMaterials == null ||
                candidateMesh.subMeshCount >= stockMesh.subMeshCount)
            {
                Destroy(candidateMesh);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("submesh-reduction-contract");
#endif
                return false;
            }

            atlasMesh = candidateMesh;
            atlasMaterials = candidateMaterials;
            meshFilter.sharedMesh = atlasMesh;
            meshRenderer.sharedMaterials = atlasMaterials;
            preparedAtlasSource = selectedSource;
            appliedAtlasSource = selectedSource;
            atlasApplied = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            diagnosticApplySuccesses++;
#endif
            return true;
        }

        /// <summary>
        /// Builds an RDB candidate without changing the authoritative source
        /// MeshFilter or MeshRenderer. The caller owns the returned mesh and
        /// decides when to commit the renderer-only handoff.
        /// </summary>
        internal static bool TryBuildDetachedRdbPresentation(
            DaggerfallMesh sourceDaggerfallMesh,
            MeshFilter sourceMeshFilter,
            MeshRenderer sourceMeshRenderer,
            int[] dungeonTextureTable,
            out Mesh resultMesh,
            out Material[] resultMaterials,
            out int mappedSlots,
            out int sourceSlots,
            out PortableRuntimeV2RdbArrayPageResourceCache.Lease[] resultPageResourceLeases)
        {
            resultMesh = null;
            resultMaterials = null;
            mappedSlots = 0;
            sourceSlots = 0;
            resultPageResourceLeases = Array.Empty<PortableRuntimeV2RdbArrayPageResourceCache.Lease>();

            if (!Application.isPlaying || sourceDaggerfallMesh == null ||
                sourceMeshFilter == null || sourceMeshRenderer == null ||
                dungeonTextureTable == null || dungeonTextureTable.Length != DungeonTextureTables.TableLength ||
                !sourceMeshRenderer.enabled || sourceMeshRenderer.HasPropertyBlock() ||
                sourceMeshFilter.sharedMesh == null ||
                sourceDaggerfallMesh.GetComponent<MeshFilter>() != sourceMeshFilter ||
                sourceDaggerfallMesh.GetComponent<MeshRenderer>() != sourceMeshRenderer)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("rdb-detached-prerequisite");
#endif
                return false;
            }

            if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("device-rdb-array-setting-off");
#endif
                return false;
            }

            PortableRuntimeV2RdbArrayResourceManifest manifest = GetValidRdbManifest();
            if (manifest == null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure(
                    diagnosticCatalogState == "missing" ? "catalog-missing" : "catalog-invalid");
#endif
                return false;
            }

            Mesh stockMesh = sourceMeshFilter.sharedMesh;
            MaterialScratch.Clear();
            sourceMeshRenderer.GetSharedMaterials(MaterialScratch);
            Material[] stockMaterials = MaterialScratch.ToArray();
            sourceSlots = stockMaterials.Length;

            bool presentationBuilt;
            List<PortableRuntimeV2RdbArrayPageResourceCache.Lease> acquiredPageLeases =
                new List<PortableRuntimeV2RdbArrayPageResourceCache.Lease>(4);
            try
            {
                presentationBuilt = TryBuildAtlasPresentation(
                    null,
                    manifest,
                    sourceDaggerfallMesh,
                    sourceMeshRenderer,
                    out resultMesh,
                    out resultMaterials,
                    out mappedSlots,
                    dungeonTextureTable,
                    acquiredPageLeases);
            }
            catch (Exception)
            {
                Destroy(resultMesh);
                resultMesh = null;
                resultMaterials = null;
                ReleaseRdbPageLeases(acquiredPageLeases);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("rdb-build-exception");
#endif
                return false;
            }

            if (!presentationBuilt)
            {
                Destroy(resultMesh);
                resultMesh = null;
                resultMaterials = null;
                ReleaseRdbPageLeases(acquiredPageLeases);
                return false;
            }

            if (resultMesh == null || resultMaterials == null ||
                resultMesh.subMeshCount >= stockMesh.subMeshCount)
            {
                Destroy(resultMesh);
                resultMesh = null;
                resultMaterials = null;
                ReleaseRdbPageLeases(acquiredPageLeases);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                RecordArrayApplyFailure("rdb-submesh-reduction-contract");
#endif
                return false;
            }

            resultPageResourceLeases = acquiredPageLeases.ToArray();
            return true;
        }

        private static void ReleaseRdbPageLeases(
            IList<PortableRuntimeV2RdbArrayPageResourceCache.Lease> leases)
        {
            if (leases == null)
                return;
            for (int i = 0; i < leases.Count; i++)
                if (leases[i] != null)
                    leases[i].Dispose();
            leases.Clear();
        }

        private void InitializeConfiguredSource()
        {
            if (!Application.isPlaying || !IsConfiguredSource || !EnsureComponents())
                return;

            if (stockMesh == null)
                CaptureStockPresentation();
            TryApply();
        }

        private void RefreshFromStockMaterials()
        {
            if (!Application.isPlaying || !IsConfiguredSource || !EnsureComponents())
                return;

            if (hybridRuntimePresentationLeaseActive)
                return;

            if (atlasApplied)
                BeforeSourceMaterialsChange();

            CaptureStockPresentation();
            TryApply();
        }

        private bool EnsureComponents()
        {
            if (meshFilter == null)
                meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
            if (daggerfallMesh == null)
                daggerfallMesh = GetComponent<DaggerfallMesh>();

            return meshFilter != null && meshRenderer != null && daggerfallMesh != null;
        }

        private bool EnsureStockPresentation()
        {
            if (stockMesh == null || stockMaterials == null)
                CaptureStockPresentation();

            return stockMesh != null && stockMaterials != null &&
                meshFilter.sharedMesh == stockMesh && CurrentMaterialsMatch(stockMaterials);
        }

        private void CaptureStockPresentation()
        {
            if (hybridRuntimePresentationLeaseActive)
                return;

            if (!EnsureComponents())
                return;

            if (atlasApplied)
                BeforeSourceMaterialsChange();

            stockMesh = meshFilter.sharedMesh;
            MaterialScratch.Clear();
            meshRenderer.GetSharedMaterials(MaterialScratch);
            stockMaterials = MaterialScratch.ToArray();
        }

        /// <summary>
        /// Resolves the live player climate without dereferencing a missing
        /// GameManager or PlayerGPS. A dungeon Array build must fail with a
        /// recorded reason instead of escaping OnEnable through an NRE.
        /// </summary>
        private static DaggerfallConnect.DFLocation.ClimateBaseType ResolvePlayerClimate()
        {
            Game.GameManager gameManager = Game.GameManager.Instance;
            if (gameManager == null || gameManager.PlayerGPS == null)
                return DaggerfallConnect.DFLocation.ClimateBaseType.None;
            return gameManager.PlayerGPS.ClimateSettings.ClimateType;
        }

        private static bool TryBuildAtlasPresentation(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog,
            PortableRuntimeV2RdbArrayResourceManifest rdbManifest,
            DaggerfallMesh sourceDaggerfallMesh,
            MeshRenderer sourceMeshRenderer,
            out Mesh resultMesh,
            out Material[] resultMaterials,
            out int mappedSlots,
            int[] dungeonTextureTable,
            List<PortableRuntimeV2RdbArrayPageResourceCache.Lease> acquiredRdbPageLeases)
        {
            resultMesh = null;
            resultMaterials = null;
            mappedSlots = 0;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            diagnosticMeshBuildAttempts++;
            diagnosticLastBuildFailure = "none";
#endif

            Mesh stockMesh = sourceMeshRenderer == null
                ? null
                : sourceMeshRenderer.GetComponent<MeshFilter>()?.sharedMesh;
            MaterialScratch.Clear();
            if (sourceMeshRenderer != null)
                sourceMeshRenderer.GetSharedMaterials(MaterialScratch);
            Material[] stockMaterials = sourceMeshRenderer == null
                ? null
                : MaterialScratch.ToArray();

            if (sourceDaggerfallMesh == null || stockMesh == null || !stockMesh.isReadable ||
                sourceMeshRenderer == null || sourceMeshRenderer.HasPropertyBlock() ||
                stockMaterials == null || stockMesh.subMeshCount <= 1 ||
                stockMaterials.Length != stockMesh.subMeshCount ||
                stockMesh.blendShapeCount != 0)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure(
                    stockMesh == null ? "mesh-missing" :
                    !stockMesh.isReadable ? "mesh-unreadable" :
                    sourceMeshRenderer.HasPropertyBlock() ? "renderer-property-block" :
                    stockMaterials == null ? "materials-missing" :
                    stockMesh.subMeshCount <= 1 ? "single-submesh" :
                    stockMaterials.Length != stockMesh.subMeshCount ? "material-submesh-count" :
                    "blend-shapes");
#endif
                return false;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            diagnosticMeshInputReadyTargets++;
#endif

            Vector3[] positions = stockMesh.vertices;
            Vector3[] normals = stockMesh.normals;
            Vector2[] sourceUvs = stockMesh.uv;
            if (positions == null || positions.Length == 0 ||
                normals == null || normals.Length != positions.Length ||
                sourceUvs == null || sourceUvs.Length != positions.Length)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("mesh-vertex-normal-uv-data");
#endif
                return false;
            }

            // The array shader owns TEXCOORD1 and TEXCOORD2. Preserve unknown
            // channels by refusing to overwrite pre-existing mesh metadata.
            if ((stockMesh.uv2 != null && stockMesh.uv2.Length > 0) ||
                (stockMesh.uv3 != null && stockMesh.uv3.Length > 0))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("mesh-extra-uv-channels");
#endif
                return false;
            }

            Vector4[] sourceTangents = stockMesh.tangents;
            Color32[] sourceColors = stockMesh.colors32;
            bool copyTangents = sourceTangents != null && sourceTangents.Length == positions.Length;
            bool copyColors = sourceColors != null && sourceColors.Length == positions.Length;
            int[] textureKeys = sourceDaggerfallMesh.GetDefaultTextures();
            if (textureKeys == null || textureKeys.Length != stockMaterials.Length)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("texture-key-count");
#endif
                return false;
            }

            PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] pages =
                rdbManifest == null ? GetCatalogPages(catalog) : null;
            int pageCount = rdbManifest != null
                ? rdbManifest.PageCount
                : pages == null ? 0 : pages.Length;
            if (pageCount == 0 || (rdbManifest == null && pages == null) ||
                (rdbManifest != null && acquiredRdbPageLeases == null))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("catalog-pages-missing");
#endif
                return false;
            }

            List<Vector3> outputPositions = new List<Vector3>(positions.Length);
            List<Vector3> outputNormals = new List<Vector3>(positions.Length);
            List<Vector2> outputUvs = new List<Vector2>(positions.Length);
            List<Vector4> outputArrayData = new List<Vector4>(positions.Length);
            List<Vector4> outputWrapModes = new List<Vector4>(positions.Length);
            List<Vector4> outputTangents = copyTangents ? new List<Vector4>(sourceTangents.Length) : null;
            List<Color32> outputColors = copyColors ? new List<Color32>(sourceColors.Length) : null;

            Dictionary<VertexKey, int> vertexMap = new Dictionary<VertexKey, int>(positions.Length);
            Dictionary<int, List<int>> groupedIndices = new Dictionary<int, List<int>>();
            Dictionary<int, Material> groupedMaterials = new Dictionary<int, Material>();
            Dictionary<int, PortableRuntimeV2RdbArrayPageResourceCache.Lease> acquiredRdbPagesByIndex =
                new Dictionary<int, PortableRuntimeV2RdbArrayPageResourceCache.Lease>(4);
            Dictionary<int, PortableRuntimeV2CombinedModelsAtlasCatalog.Page> loadedRdbPages =
                new Dictionary<int, PortableRuntimeV2CombinedModelsAtlasCatalog.Page>(4);
            List<int> groupOrder = new List<int>();
            bool[] slotIsArray = new bool[stockMaterials.Length];
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] slotEntries =
                new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[stockMaterials.Length];
            TextureWrapMode[] slotWrapU = new TextureWrapMode[stockMaterials.Length];
            TextureWrapMode[] slotWrapV = new TextureWrapMode[stockMaterials.Length];
            Vector2[] slotScales = new Vector2[stockMaterials.Length];
            Vector2[] slotOffsets = new Vector2[stockMaterials.Length];

            for (int slot = 0; slot < stockMaterials.Length; slot++)
            {
                Material sourceMaterial = stockMaterials[slot];
                Texture2D sourceTexture = sourceMaterial == null
                    ? null
                    : sourceMaterial.mainTexture as Texture2D;

                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                int effectiveArchive = dungeonTextureTable != null
                    ? DungeonTextureTables.ApplyTextureTable(
                        archive,
                        dungeonTextureTable,
                        ResolvePlayerClimate())
                    : ClimateSwaps.ApplyClimate(
                        archive,
                        record,
                        sourceDaggerfallMesh.Climate,
                        sourceDaggerfallMesh.Season);
                bool rdbSource = dungeonTextureTable != null;
                bool explicitRdbFallback = rdbSource &&
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(
                        effectiveArchive,
                        record,
                        frame);

                if (rdbSource)
                {
                    DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                    Material effectiveMaterial = dfUnity == null || dfUnity.MaterialReader == null
                        ? null
                        : dfUnity.MaterialReader.GetMaterial(effectiveArchive, record);
                    if (effectiveMaterial == null || !ReferenceEquals(sourceMaterial, effectiveMaterial))
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                        SetDiagnosticBuildFailure("rdb-effective-texture-table-mismatch");
#endif
                        return false;
                    }

                    if (explicitRdbFallback)
                        continue;
                }

                ulong compatibilityHash;
                PortableRuntimeV2CombinedModelsAtlasRules.CompatibilityRejectReason rejectReason;
                if (!PortableRuntimeV2CombinedModelsAtlasRules.TryComputeCompatibilityHash(
                        sourceMaterial,
                        sourceTexture,
                        out compatibilityHash,
                        out rejectReason,
                        rdbSource))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    diagnosticCompatibilityRejectSlots++;
                    diagnosticCompatibilityRejectReasons[(int)rejectReason]++;
#endif
                    if (rdbSource)
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                        SetDiagnosticBuildFailure("rdb-array-compatibility");
#endif
                        return false;
                    }
                    continue;
                }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                diagnosticCompatibleSlots++;
#endif

                ulong effectiveVariantHash =
                    PortableRuntimeV2CombinedModelsAtlasRules.ComputeEffectiveVariantHash(
                        effectiveArchive,
                        record,
                        frame);

                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page;
                entry = default(PortableRuntimeV2CombinedModelsAtlasCatalog.Entry);
                page = default(PortableRuntimeV2CombinedModelsAtlasCatalog.Page);
                bool catalogEntryFound;
                if (rdbSource)
                {
                    PortableRuntimeV2RdbArrayResourceManifest.Page pageDescriptor;
                    pageDescriptor = default(PortableRuntimeV2RdbArrayResourceManifest.Page);
                    catalogEntryFound = rdbManifest != null && rdbManifest.TryFind(
                        effectiveArchive,
                        record,
                        frame,
                        effectiveVariantHash,
                        compatibilityHash,
                        out entry,
                        out pageDescriptor);
                    page = default(PortableRuntimeV2CombinedModelsAtlasCatalog.Page);
                    if (catalogEntryFound)
                    {
                        PortableRuntimeV2RdbArrayPageResourceCache.Lease pageLease;
                        if (!acquiredRdbPagesByIndex.TryGetValue(entry.PageIndex, out pageLease))
                        {
                            string pageLoadError;
                            if (!PortableRuntimeV2RdbArrayPageResourceCache.TryAcquire(
                                    rdbManifest,
                                    entry.PageIndex,
                                    out pageLease,
                                    out pageLoadError))
                            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                                SetDiagnosticBuildFailure("rdb-page-resource:" + pageLoadError);
#endif
                                return false;
                            }
                            acquiredRdbPagesByIndex.Add(entry.PageIndex, pageLease);
                            acquiredRdbPageLeases.Add(pageLease);
                        }
                        page = pageLease.CatalogPage;
                        if (page.AtlasHash != pageDescriptor.AtlasHash ||
                            page.CompatibilityHash != pageDescriptor.CompatibilityHash)
                        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                            SetDiagnosticBuildFailure("rdb-page-resource-identity");
#endif
                            return false;
                        }
                        loadedRdbPages[entry.PageIndex] = page;
                    }
                }
                else
                {
                    catalogEntryFound = catalog != null && catalog.TryFind(
                        effectiveArchive,
                        record,
                        frame,
                        effectiveVariantHash,
                        compatibilityHash,
                        out entry,
                        out page);
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                if (catalogEntryFound)
                    diagnosticCatalogEntryHits++;
                else
                    diagnosticCatalogEntryMisses++;
#endif
                if (!catalogEntryFound)
                {
                    if (rdbSource)
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                        SetDiagnosticBuildFailure(string.Format(
                            CultureInfo.InvariantCulture,
                            "rdb-catalog-entry-miss:{0}:{1}:{2}",
                            effectiveArchive,
                            record,
                            frame));
#endif
                    }
                    if (rdbSource)
                        return false;
                    continue;
                }

                string pageContractFailure = null;
                bool runtimeManifest =
                    PortableRuntimeV2RdbRuntimeArrayProvider.Owns(rdbManifest);
                if (page.TextureArray == null)
                    pageContractFailure = "page-array-null";
                else if (page.Material == null)
                    pageContractFailure = "page-material-null";
                else if (page.Material.shader == null)
                    pageContractFailure = "page-shader-null";
                else if (page.Material.shader.name != PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName)
                    pageContractFailure = "page-shader-name";
                else if (!page.Material.HasProperty("_AtlasArray"))
                    pageContractFailure = "page-atlas-property";
                else if (page.Material.GetTexture("_AtlasArray") != page.TextureArray)
                    pageContractFailure = "page-array-binding";
                else if (page.TextureArray.filterMode != sourceTexture.filterMode)
                    pageContractFailure = "page-filter-mode";
                else if (page.TextureArray.anisoLevel != sourceTexture.anisoLevel)
                    pageContractFailure = "page-aniso-level";
                else if (!Mathf.Approximately(page.TextureArray.mipMapBias, sourceTexture.mipMapBias))
                    pageContractFailure = "page-mip-bias";
                else if (page.TextureArray.isDataSRGB != sourceTexture.isDataSRGB)
                    pageContractFailure = "page-srgb";
                else if (rdbSource && !runtimeManifest &&
                    !PortableRuntimeV2CombinedModelsAtlasRules.IsRdbArrayStorageFormatCompatible(
                    sourceTexture.format,
                    sourceTexture.graphicsFormat,
                    sourceTexture.isDataSRGB,
                    page.TextureArray.format,
                    page.TextureArray.graphicsFormat,
                    page.TextureArray.isDataSRGB))
                    pageContractFailure = "page-texture-format";
                else if (entry.SourceWidth != sourceTexture.width)
                    pageContractFailure = "source-width";
                else if (entry.SourceHeight != sourceTexture.height)
                    pageContractFailure = "source-height";
                else if (entry.SourceMipCount != sourceTexture.mipmapCount)
                    pageContractFailure = "source-mip-count";
                else if (entry.SourceWrapModeU != sourceTexture.wrapModeU)
                    pageContractFailure = "source-wrap-u";
                else if (entry.SourceWrapModeV != sourceTexture.wrapModeV)
                    pageContractFailure = "source-wrap-v";
                else if (entry.IsSrgb != sourceTexture.isDataSRGB)
                    pageContractFailure = "source-entry-srgb";

                if (pageContractFailure != null)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    diagnosticPageContractRejects++;
                    if (rdbSource)
                        SetDiagnosticBuildFailure("rdb-catalog-contract:" +
                            effectiveArchive + ":" + record + ":" + frame + ":" + pageContractFailure);
#endif
                    if (rdbSource)
                        return false;
                    continue;
                }

                // A runtime manifest copies the exact live texture into its
                // array slice, so identity is structural. The packaged manifest
                // keeps the strict source-hash comparison.
                bool sourceHashAvailable;
                bool sourceHashesMatch;
                if (runtimeManifest)
                {
                    sourceHashAvailable = true;
                    sourceHashesMatch = true;
                }
                else
                {
                    sourceHashAvailable = TryGetSourceContentHash(
                        sourceTexture,
                        effectiveArchive,
                        record,
                        frame,
                        out ulong sourceContentHash,
                        out ulong sourceMipChainHash);
                    sourceHashesMatch = sourceHashAvailable &&
                        entry.SourceContentHash == sourceContentHash &&
                        entry.SourceMipChainHash == sourceMipChainHash;
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                if (!sourceHashAvailable)
                    diagnosticSourceHashUnavailable++;
                else
                {
                    diagnosticSourceHashReady++;
                    if (!sourceHashesMatch)
                        diagnosticSourceHashMismatches++;
                }
#endif
                if (!sourceHashesMatch)
                {
                    if (rdbSource)
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                        SetDiagnosticBuildFailure("rdb-source-content-hash");
#endif
                        return false;
                    }
                    continue;
                }

                slotIsArray[slot] = true;
                slotEntries[slot] = entry;
                slotWrapU[slot] = sourceTexture.wrapModeU;
                slotWrapV[slot] = sourceTexture.wrapModeV;
                slotScales[slot] = sourceMaterial.GetTextureScale("_MainTex");
                slotOffsets[slot] = sourceMaterial.GetTextureOffset("_MainTex");
                mappedSlots++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                diagnosticMappedSlots++;
#endif
            }

            if (mappedSlots == 0)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("no-mapped-slots");
#endif
                return false;
            }

            for (int slot = 0; slot < stockMaterials.Length; slot++)
            {
                if (stockMesh.GetTopology(slot) != MeshTopology.Triangles)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    SetDiagnosticBuildFailure("non-triangle-topology");
#endif
                    return false;
                }

                int groupKey = slotIsArray[slot]
                    ? slotEntries[slot].PageIndex
                    : pageCount + slot;
                List<int> group;
                if (!groupedIndices.TryGetValue(groupKey, out group))
                {
                    group = new List<int>();
                    groupedIndices.Add(groupKey, group);
                    Material groupMaterial = stockMaterials[slot];
                    if (slotIsArray[slot])
                    {
                        if (rdbManifest != null)
                        {
                            PortableRuntimeV2CombinedModelsAtlasCatalog.Page loadedPage;
                            if (!loadedRdbPages.TryGetValue(groupKey, out loadedPage) ||
                                loadedPage.Material == null)
                            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                                SetDiagnosticBuildFailure("rdb-page-material-unavailable");
#endif
                                return false;
                            }
                            groupMaterial = loadedPage.Material;
                        }
                        else
                            groupMaterial = pages[groupKey].Material;
                    }
                    groupedMaterials.Add(groupKey, groupMaterial);
                    groupOrder.Add(groupKey);
                }

                int[] sourceIndices = stockMesh.GetIndices(slot);
                if (sourceIndices == null || sourceIndices.Length == 0 ||
                    sourceIndices.Length % 3 != 0)
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                    SetDiagnosticBuildFailure("invalid-submesh-indices");
#endif
                    return false;
                }

                Vector4 arrayData = slotIsArray[slot]
                    ? new Vector4(
                        slotEntries[slot].SamplingScale.x,
                        slotEntries[slot].SamplingScale.y,
                        slotEntries[slot].SliceIndex,
                        0f)
                    : Vector4.zero;
                Vector4 wrap = new Vector4(
                    slotIsArray[slot] && slotWrapU[slot] == TextureWrapMode.Repeat ? 1f : 0f,
                    slotIsArray[slot] && slotWrapV[slot] == TextureWrapMode.Repeat ? 1f : 0f,
                    0f,
                    0f);

                for (int i = 0; i < sourceIndices.Length; i++)
                {
                    int sourceVertex = sourceIndices[i];
                    if (sourceVertex < 0 || sourceVertex >= positions.Length)
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                        SetDiagnosticBuildFailure("vertex-index-out-of-range");
#endif
                        return false;
                    }

                    VertexKey key = new VertexKey(sourceVertex, slot);
                    int outputVertex;
                    if (!vertexMap.TryGetValue(key, out outputVertex))
                    {
                        outputVertex = outputPositions.Count;
                        vertexMap.Add(key, outputVertex);
                        outputPositions.Add(positions[sourceVertex]);
                        outputNormals.Add(normals[sourceVertex]);
                        outputUvs.Add(slotIsArray[slot]
                            ? Vector2.Scale(sourceUvs[sourceVertex], slotScales[slot]) + slotOffsets[slot]
                            : sourceUvs[sourceVertex]);
                        outputArrayData.Add(arrayData);
                        outputWrapModes.Add(wrap);
                        if (copyTangents)
                            outputTangents.Add(sourceTangents[sourceVertex]);
                        if (copyColors)
                            outputColors.Add(sourceColors[sourceVertex]);
                    }

                    group.Add(outputVertex);
                }
            }

            if (groupOrder.Count >= stockMesh.subMeshCount || groupOrder.Count == 0)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("submesh-reduction-contract");
#endif
                return false;
            }

            Mesh mesh = null;
            try
            {
                mesh = new Mesh();
                mesh.name = stockMesh.name + ".CombinedModelsArray";
                mesh.indexFormat = outputPositions.Count > 65535
                    ? IndexFormat.UInt32
                    : stockMesh.indexFormat;
                mesh.SetVertices(outputPositions);
                mesh.SetNormals(outputNormals);
                mesh.SetUVs(0, outputUvs);
                mesh.SetUVs(1, outputArrayData);
                mesh.SetUVs(2, outputWrapModes);
                if (copyTangents)
                    mesh.SetTangents(outputTangents);
                if (copyColors)
                    mesh.SetColors(outputColors);
                mesh.subMeshCount = groupOrder.Count;
                Material[] materials = new Material[groupOrder.Count];
                for (int i = 0; i < groupOrder.Count; i++)
                {
                    int groupKey = groupOrder[i];
                    mesh.SetIndices(groupedIndices[groupKey], MeshTopology.Triangles, i, false);
                    materials[i] = groupedMaterials[groupKey];
                }
                mesh.bounds = stockMesh.bounds;

                resultMesh = mesh;
                resultMaterials = materials;
                return true;
            }
            catch (Exception)
            {
                Destroy(mesh);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                SetDiagnosticBuildFailure("mesh-construction-exception");
#endif
                return false;
            }
        }

        private static PortableRuntimeV2CombinedModelsAtlasCatalog GetValidCatalog()
        {
            if (!catalogChecked)
            {
                sharedCatalog = Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    CatalogResourcePath);
                string error = null;
                catalogValid = sharedCatalog != null &&
                    sharedCatalog.ValidateDeviceRuntimeMetadataCatalog(out error);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                catalogValidationError = sharedCatalog == null ? "missing" : error ?? "none";
#endif
                catalogChecked = true;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            if (diagnosticCatalogSource != "exterior")
                CaptureCatalogDiagnosticState(
                    sharedCatalog,
                    catalogValid,
                    catalogValidationError,
                    "exterior");
#endif
            return catalogValid ? sharedCatalog : null;
        }

        private static PortableRuntimeV2CombinedModelsAtlasCatalog GetValidPcCookedCatalog()
        {
            if (!pcCookedCatalogChecked)
            {
                sharedPcCookedCatalog = Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    PcCookedCatalogResourcePath);
                string error = null;
                pcCookedCatalogValid = sharedPcCookedCatalog != null &&
                    sharedPcCookedCatalog.ValidateCatalog(out error);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                pcCookedCatalogValidationError = sharedPcCookedCatalog == null ? "missing" : error ?? "none";
#endif
                pcCookedCatalogChecked = true;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            if (diagnosticCatalogSource != "pc-cooked")
                CaptureCatalogDiagnosticState(
                    sharedPcCookedCatalog,
                    pcCookedCatalogValid,
                    pcCookedCatalogValidationError,
                    "pc-cooked");
#endif
            return pcCookedCatalogValid ? sharedPcCookedCatalog : null;
        }

        private static PortableRuntimeV2RdbArrayResourceManifest GetValidRdbManifest()
        {
            PortableRuntimeV2RdbArrayResourceManifest runtimeManifest =
                PortableRuntimeV2RdbRuntimeArrayProvider.ActiveManifest;
            if (runtimeManifest != null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                if (diagnosticCatalogSource != "rdb-runtime-manifest")
                    CaptureRdbManifestDiagnosticState(runtimeManifest, true, "none");
#endif
                return runtimeManifest;
            }
            if (!rdbCatalogChecked)
            {
                sharedRdbManifest = Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    RdbManifestResourcePath);
                string error = null;
                rdbCatalogValid = sharedRdbManifest != null &&
                    sharedRdbManifest.Validate(out error);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                rdbCatalogValidationError = sharedRdbManifest == null ? "missing" : error ?? "none";
#endif
                rdbCatalogChecked = true;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            if (diagnosticCatalogSource != "rdb-manifest")
                CaptureRdbManifestDiagnosticState(
                    sharedRdbManifest,
                    rdbCatalogValid,
                    rdbCatalogValidationError);
#endif
            return rdbCatalogValid ? sharedRdbManifest : null;
        }

        private static PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] GetCatalogPages(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog)
        {
            if (catalog == null || catalog.Pages == null)
                return null;

            PortableRuntimeV2CombinedModelsAtlasCatalog.Page[] pages =
                new PortableRuntimeV2CombinedModelsAtlasCatalog.Page[catalog.Pages.Count];
            for (int i = 0; i < pages.Length; i++)
                pages[i] = catalog.Pages[i];
            return pages;
        }

        private bool CurrentMaterialsMatch(Material[] expected)
        {
            if (meshRenderer == null || expected == null)
                return false;
            MaterialScratch.Clear();
            meshRenderer.GetSharedMaterials(MaterialScratch);
            if (MaterialScratch.Count != expected.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (!ReferenceEquals(MaterialScratch[i], expected[i]))
                    return false;
            return true;
        }

        private bool CurrentSingleMaterialMatches(Material expected)
        {
            if (meshRenderer == null || expected == null)
                return false;

            MaterialScratch.Clear();
            meshRenderer.GetSharedMaterials(MaterialScratch);
            return MaterialScratch.Count == 1 && ReferenceEquals(MaterialScratch[0], expected);
        }

        private bool TryRestoreStoredAtlasPresentation()
        {
            if (meshFilter == null || meshRenderer == null || stockMesh == null ||
                atlasMesh == null || atlasMaterials == null ||
                meshFilter.sharedMesh != stockMesh || !CurrentMaterialsMatch(stockMaterials))
                return false;

            meshFilter.sharedMesh = atlasMesh;
            meshRenderer.sharedMaterials = atlasMaterials;
            appliedAtlasSource = preparedAtlasSource;
            atlasApplied = true;
            return meshFilter.sharedMesh == atlasMesh && CurrentMaterialsMatch(atlasMaterials);
        }

        private static bool MaterialArraysEqual(Material[] first, Material[] second)
        {
            if (first == null || second == null || first.Length != second.Length)
                return false;
            for (int i = 0; i < first.Length; i++)
                if (!ReferenceEquals(first[i], second[i]))
                    return false;
            return true;
        }

        private void RestoreIfStillOwned()
        {
            if (!atlasApplied || meshFilter == null || meshRenderer == null)
                return;

            if (meshFilter.sharedMesh == atlasMesh)
                meshFilter.sharedMesh = stockMesh;
            if (CurrentMaterialsMatch(atlasMaterials))
                meshRenderer.sharedMaterials = stockMaterials;
            atlasApplied = false;
            appliedAtlasSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
        }

        private void DestroyAtlasMesh()
        {
            if (atlasMesh == null)
                return;

            if (Application.isPlaying)
                Destroy(atlasMesh);
            else
                DestroyImmediate(atlasMesh);
            atlasMesh = null;
            atlasMaterials = null;
            preparedAtlasSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
            appliedAtlasSource = PortableRuntimeV2CombinedModelsArraySource.Stock;
        }

        private struct VertexKey : IEquatable<VertexKey>
        {
            private readonly int sourceVertex;
            private readonly int sourceSubmesh;

            public VertexKey(int sourceVertex, int sourceSubmesh)
            {
                this.sourceVertex = sourceVertex;
                this.sourceSubmesh = sourceSubmesh;
            }

            public bool Equals(VertexKey other)
            {
                return sourceVertex == other.sourceVertex &&
                    sourceSubmesh == other.sourceSubmesh;
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey && Equals((VertexKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (sourceVertex * 397) ^ sourceSubmesh;
                }
            }
        }
    

internal static bool TryGetSourceContentHash(
            Texture2D texture,
            int archive,
            int record,
            int frame,
            out ulong contentHash,
            out ulong mipChainHash)
        {
            contentHash = 0;
            mipChainHash = 0;
            if (texture == null || DaggerfallUnity.Settings.AssetInjection)
                return false;

            SourceTextureContentHash cachedHash;
            bool hasCachedHash = SourceTextureContentHashes.TryGetValue(texture, out cachedHash);
            if (hasCachedHash && cachedHash.Value != 0 && cachedHash.MipChainValue != 0 &&
                (!cachedHash.HasArchiveIdentity ||
                 (cachedHash.TextureArchive == archive &&
                  cachedHash.TextureRecord == record &&
                  cachedHash.Frame == frame)))
            {
                contentHash = cachedHash.Value;
                mipChainHash = cachedHash.MipChainValue;
                return true;
            }
            if (hasCachedHash)
                SourceTextureContentHashes.Remove(texture);

            if (texture.isReadable)
            {
                try
                {
                    cachedHash = SourceTextureContentHashes.GetValue(
                        texture,
                        CreateSourceTextureContentHash);
                    contentHash = cachedHash.Value;
                    mipChainHash = cachedHash.MipChainValue;
                    return contentHash != 0 && mipChainHash != 0;
                }
                catch
                {
                    return false;
                }
            }

            PortableRuntimeV2StageDSourcePixels authoritativeSource;
            string reason;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                    DaggerfallUnity.Instance,
                    archive,
                    record,
                    frame,
                    out authoritativeSource,
                    out reason) ||
                authoritativeSource == null ||
                authoritativeSource.SourceMipPixels == null ||
                authoritativeSource.Width != texture.width ||
                authoritativeSource.Height != texture.height ||
                authoritativeSource.SourceMipCount != texture.mipmapCount ||
                authoritativeSource.SourceFilterMode != texture.filterMode ||
                authoritativeSource.SourceWrapModeU != texture.wrapModeU ||
                authoritativeSource.SourceWrapModeV != texture.wrapModeV ||
                authoritativeSource.IsSrgb != texture.isDataSRGB)
                return false;

            contentHash = authoritativeSource.ContentHash;
            mipChainHash =
                PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(authoritativeSource);
            authoritativeSource.Pixels = null;
            authoritativeSource.SourceMipPixels = null;
            if (contentHash == 0 || mipChainHash == 0)
                return false;

            SourceTextureContentHashes.Add(texture, new SourceTextureContentHash
            {
                Value = contentHash,
                MipChainValue = mipChainHash,
                TextureArchive = archive,
                TextureRecord = record,
                Frame = frame,
                HasArchiveIdentity = true,
            });
            return true;
        }

private static SourceTextureContentHash CreateSourceTextureContentHash(Texture2D texture)
        {
            try
            {
                Color32[][] mips = new Color32[texture.mipmapCount][];
                for (int mip = 0; mip < mips.Length; mip++)
                    mips[mip] = texture.GetPixels32(mip);
                ulong contentHash = PortableRuntimeV2StageDHash.HashPixels(
                    texture.width,
                    texture.height,
                    mips[0]);
                ulong mipChainHash =
                    PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                        texture.width,
                        texture.height,
                        mips);
                return new SourceTextureContentHash
                {
                    Value = contentHash,
                    MipChainValue = mipChainHash,
                };
            }
            catch
            {
                return new SourceTextureContentHash();
            }
        }
}

    public static class PortableRuntimeV2CombinedModelsAtlasRules
    {
        public const string AtlasShaderName = PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName;
        public const int AtlasOpaqueRenderQueue = 2000;

        public enum CompatibilityRejectReason
        {
            None,
            MaterialNull,
            SourceTextureNull,
            AssetInjectionEnabled,
            ShaderNull,
            ShaderNameMismatch,
            MainTexturePropertyMissing,
            ColorPropertyMissing,
            AnisotropyTooHigh,
            MipMapBiasNonZero,
            FilterModeNotPoint,
            TextureNotSrgb,
            WrapModeUNotRepeat,
            WrapModeVNotRepeat,
            WidthNotPowerOfTwo,
            HeightNotPowerOfTwo,
            MipCountMismatch,
            RenderQueueUnsupported,
            EmissionKeywordEnabled,
            MainTextureMismatch,
            TintRedMismatch,
            TintGreenMismatch,
            TintBlueMismatch,
            TintAlphaMismatch,
            Count,
        }

        public static bool IsAtlasRenderQueueSupported(int renderQueue)
        {
            return renderQueue == AtlasOpaqueRenderQueue;
        }

        public static bool IsRdbArrayStorageFormatCompatible(
            TextureFormat sourceFormat,
            UnityEngine.Experimental.Rendering.GraphicsFormat sourceGraphicsFormat,
            bool sourceIsSrgb,
            TextureFormat arrayFormat,
            UnityEngine.Experimental.Rendering.GraphicsFormat arrayGraphicsFormat,
            bool arrayIsSrgb)
        {
            if (!sourceIsSrgb || !arrayIsSrgb ||
                !UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(sourceGraphicsFormat) ||
                !UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(arrayGraphicsFormat))
            {
                return false;
            }

            if (sourceFormat == arrayFormat && sourceGraphicsFormat == arrayGraphicsFormat)
                return true;

            if (sourceFormat != TextureFormat.ARGB32 || arrayFormat != TextureFormat.RGBA32)
                return false;

            return UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(sourceGraphicsFormat) &&
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(arrayGraphicsFormat) &&
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetColorComponentCount(sourceGraphicsFormat) ==
                    UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetColorComponentCount(arrayGraphicsFormat) &&
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockSize(sourceGraphicsFormat) ==
                    UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetBlockSize(arrayGraphicsFormat);
        }

        public static ulong ComputeEffectiveVariantHash(int archive, int record, int frame)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                hash = (hash ^ (uint)archive) * 1099511628211UL;
                hash = (hash ^ (uint)record) * 1099511628211UL;
                hash = (hash ^ (uint)frame) * 1099511628211UL;
                return hash == 0 ? 1UL : hash;
            }
        }

        public static bool TryComputeCompatibilityHash(
            Material material,
            Texture2D sourceTexture,
            out ulong compatibilityHash)
        {
            CompatibilityRejectReason ignoredReason;
            return TryComputeCompatibilityHash(
                material,
                sourceTexture,
                out compatibilityHash,
                out ignoredReason);
        }

        public static bool TryComputeCompatibilityHash(
            Material material,
            Texture2D sourceTexture,
            out ulong compatibilityHash,
            out CompatibilityRejectReason rejectReason)
        {
            return TryComputeCompatibilityHash(
                material,
                sourceTexture,
                out compatibilityHash,
                out rejectReason,
                false);
        }

        public static bool TryComputeCompatibilityHash(
            Material material,
            Texture2D sourceTexture,
            out ulong compatibilityHash,
            out CompatibilityRejectReason rejectReason,
            bool allowNonPowerOfTwo)
        {
            compatibilityHash = 0;
            rejectReason = CompatibilityRejectReason.None;
            if (material == null)
                rejectReason = CompatibilityRejectReason.MaterialNull;
            else if (sourceTexture == null)
                rejectReason = CompatibilityRejectReason.SourceTextureNull;
            else if (DaggerfallUnity.Settings.AssetInjection)
                rejectReason = CompatibilityRejectReason.AssetInjectionEnabled;
            else if (material.shader == null)
                rejectReason = CompatibilityRejectReason.ShaderNull;
            else if (material.shader.name != PortableRuntimeV2RK3326Profile.StaticShaderName)
                rejectReason = CompatibilityRejectReason.ShaderNameMismatch;
            else if (!material.HasProperty("_MainTex"))
                rejectReason = CompatibilityRejectReason.MainTexturePropertyMissing;
            else if (!material.HasProperty("_Color"))
                rejectReason = CompatibilityRejectReason.ColorPropertyMissing;
            else if (sourceTexture.anisoLevel > 1)
                rejectReason = CompatibilityRejectReason.AnisotropyTooHigh;
            else if (Mathf.Abs(sourceTexture.mipMapBias) > 0.000001f)
                rejectReason = CompatibilityRejectReason.MipMapBiasNonZero;
            else if (sourceTexture.filterMode != FilterMode.Point)
                rejectReason = CompatibilityRejectReason.FilterModeNotPoint;
            else if (!sourceTexture.isDataSRGB)
                rejectReason = CompatibilityRejectReason.TextureNotSrgb;
            else if (sourceTexture.wrapModeU != TextureWrapMode.Repeat)
                rejectReason = CompatibilityRejectReason.WrapModeUNotRepeat;
            else if (sourceTexture.wrapModeV != TextureWrapMode.Repeat)
                rejectReason = CompatibilityRejectReason.WrapModeVNotRepeat;
            else if (!allowNonPowerOfTwo &&
                !PortableRuntimeV2CombinedModelsAtlasArrayData.IsPowerOfTwo(sourceTexture.width))
                rejectReason = CompatibilityRejectReason.WidthNotPowerOfTwo;
            else if (!allowNonPowerOfTwo &&
                !PortableRuntimeV2CombinedModelsAtlasArrayData.IsPowerOfTwo(sourceTexture.height))
                rejectReason = CompatibilityRejectReason.HeightNotPowerOfTwo;
            else if (sourceTexture.mipmapCount !=
                FloorLog2(Math.Max(sourceTexture.width, sourceTexture.height)) + 1)
                rejectReason = CompatibilityRejectReason.MipCountMismatch;
            else if (!IsAtlasRenderQueueSupported(material.renderQueue))
                rejectReason = CompatibilityRejectReason.RenderQueueUnsupported;
            else if (material.IsKeywordEnabled("_EMISSION"))
                rejectReason = CompatibilityRejectReason.EmissionKeywordEnabled;
            else if (material.mainTexture != sourceTexture)
                rejectReason = CompatibilityRejectReason.MainTextureMismatch;

            if (rejectReason != CompatibilityRejectReason.None)
                return false;

            Color color = material.GetColor("_Color");
            if (!Approximately(color.r, 1f))
                rejectReason = CompatibilityRejectReason.TintRedMismatch;
            else if (!Approximately(color.g, 1f))
                rejectReason = CompatibilityRejectReason.TintGreenMismatch;
            else if (!Approximately(color.b, 1f))
                rejectReason = CompatibilityRejectReason.TintBlueMismatch;
            else if (!Approximately(color.a, 1f))
                rejectReason = CompatibilityRejectReason.TintAlphaMismatch;

            if (rejectReason != CompatibilityRejectReason.None)
                return false;

            unchecked
            {
                ulong hash = 14695981039346656037UL;
                string shaderName = material.shader.name;
                for (int i = 0; i < shaderName.Length; i++)
                    hash = (hash ^ shaderName[i]) * 1099511628211UL;
                hash = (hash ^ (uint)material.renderQueue) * 1099511628211UL;
                hash = (hash ^ (uint)sourceTexture.filterMode) * 1099511628211UL;
                hash = (hash ^ (uint)sourceTexture.anisoLevel) * 1099511628211UL;
                hash = (hash ^ (uint)sourceTexture.mipmapCount) * 1099511628211UL;
                hash = (hash ^ (uint)(sourceTexture.isDataSRGB ? 1 : 0)) * 1099511628211UL;
                hash = (hash ^ (uint)sourceTexture.wrapModeU) * 1099511628211UL;
                hash = (hash ^ (uint)sourceTexture.wrapModeV) * 1099511628211UL;
                hash = (hash ^ FloatBits(sourceTexture.mipMapBias)) * 1099511628211UL;
                hash = (hash ^ (uint)DaggerfallUnity.Settings.RetroRenderingMode) * 1099511628211UL;
                hash = (hash ^ (uint)(DaggerfallUnity.Settings.UseMipMapsInRetroMode ? 1 : 0)) * 1099511628211UL;
                compatibilityHash = hash == 0 ? 1UL : hash;
            }
            return true;
        }

        private static int FloorLog2(int value)
        {
            int result = 0;
            while (value > 1)
            {
                value >>= 1;
                result++;
            }
            return result;
        }

        private static uint FloatBits(float value)
        {
            return BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
        }

        private static bool Approximately(float first, float second)
        {
            return Mathf.Abs(first - second) <= 0.0001f;
        }
    }
}
