#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Explicit, editor-only, synchronous build transactions for diagnostic
    /// payloads and the clean performance release payload. This class has no
    /// startup hook and must only be invoked through one of its menu items.
    /// </summary>
    public static class PortableRuntimeV2AtomicAndroidBuild
    {
        public const string MenuPath =
            "Portable Runtime V2/Qualification/Build Atomic Isolation + Source Timings Android ARM64";

        public const string CleanMenuPath =
            "Portable Runtime V2/Qualification/Build Clean Performance Release Android ARM64";

        public const string RenderPerformanceDiagnosticsReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build Clean Performance + Render Diagnostics Release Android ARM64";

        public const string FreezeIsolationReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build Array Freeze-Isolation Overlay-Only Release Android ARM64";

        public const string FreezeIsolationCleanRuntimeReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build Array Freeze-Isolation Clean Runtime Release Android ARM64";

        public const string TerrainSolidAlbedoMenuPath =
            "Portable Runtime V2/Qualification/Build Terrain Solid Albedo Diagnostic Android ARM64";

        public const string TerrainSolidAlbedoReleaseEquivalentMenuPath =
            "Portable Runtime V2/Qualification/Build Terrain Solid Albedo Release-Equivalent Shader-Included Android ARM64";

        public const string CityLightAbcDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build City Light A-B-C Diagnostic Release Android ARM64 GLES3";

        public const string RK3326LowEndReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build RK3326 Low-End Renderer Release Android ARM64";

        public const string FarOnlyDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S FAR-Only Diagnostic Release Android ARM64 GLES3";

        public const string FarTierActivationDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S FAR Tier-Activation Snapshot Diagnostic Release Android ARM64 GLES3";

        public const string FarRuntimeCookerPocDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S FAR Runtime Cooker POC Diagnostic Release Android ARM64 GLES3";

        public const string ArrayRuntimeActivationDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S Array Runtime Activation Diagnostic Release Android ARM64 GLES3";

        public const string ArraySourceSelectorDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S CombinedModels Array Source Selector Diagnostic Release Android ARM64 GLES3";

        public const string CompactReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build R36S Compact Device-Generated Release Android ARM64 GLES3";

        public const string VisibilityDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build RK3326 Hybrid Nature + Distance Tiers Visibility Diagnostic Release Android ARM64";



        public const string StaticGeometryOcclusionDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build RK3326 Static Geometry Occlusion Diagnostic Release Android ARM64";
        public const string VisibilitySnapshotOnlyDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build RK3326 Hybrid Nature + Distance Tiers Visibility Snapshot-Only Diagnostic Release Android ARM64";

        public const string DevicePauseDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build Current-Best Device Pause Diagnostic Release Android ARM64";

        public const string DiagnosticToolboxReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build Generic Diagnostic Toolbox Release Android ARM64";

        public const string DungeonBlockCullingDiagnosticReleaseMenuPath =
            "Portable Runtime V2/Qualification/Build RK3326 DungeonBlock Culling A-B Diagnostic Release Android ARM64";

        public const string RK3326HybridNatureDistanceTiersOutputRelativePath =
            "Builds/RuntimeV2_RK3326_HybridNature_DistanceTiers_Release_ARM64_20260920_02.apk";

        public const string VisibilityDiagnosticReleaseOutputRelativePath =
            "Builds/RuntimeV2_RK3326_HybridNature_DistanceTiers_VisibilityDiagnostic_Release_ARM64_20260921_01.apk";



        public const string StaticGeometryOcclusionDiagnosticReleaseOutputRelativePath =
            "Builds/RuntimeV2_RK3326_StaticGeometryOcclusion_Release_ARM64_20260921_01.apk";
        public const string VisibilitySnapshotOnlyDiagnosticReleaseOutputRelativePath =
            "Builds/RuntimeV2_RK3326_HybridNature_DistanceTiers_VisibilitySnapshotOnly_Release_ARM64_20260921_01.apk";

        private const string BaseDefine =
            "UNITY_POST_PROCESSING_STACK_V2;PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES";
        private const string IsolationDefine = "PORTABLE_RUNTIME_V2_ISOLATION";
        private const string SourceTimingsDefine = "PORTABLE_RUNTIME_V2_SOURCE_TIMINGS";
        public const string FrameworkDiagnosticsCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS";

        public const string FrameworkNoProfilerRecorderCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_NO_PROFILER_RECORDER";

        public const string FrameworkOverlayOnlyCompileDefine =
            "PORTABLE_RUNTIME_V2_FRAMEWORK_OVERLAY_ONLY";

        public const string ArrayFreezeOneShotCompileDefine =
            "PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT";

        public const string StaticGeometryOcclusionDiagnosticsCompileDefine =
            "PORTABLE_RUNTIME_V2_STATIC_OCCLUSION_DIAGNOSTICS";
        public const string VisibilitySnapshotOnlyDiagnosticsCompileDefine =
            "PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS";
        public const string FarMeshStageTraceCompileDefine =
            "PORTABLE_RUNTIME_V2_FAR_MESH_STAGE_TRACE";
        public const string RuntimeCookerPocCompileDefine =
            "PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC";
        public const string OptimizationManagerDiagnosticCompileDefine =
            "PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC";
        public const string ArraySourceSelectorDiagnosticCompileDefine =
            "PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC";
        public const string CompactDeviceGeneratedReleaseCompileDefine =
            "PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE";
        public const string DevicePauseDiagnosticCompileDefine =
            "PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC";
        public const string DiagnosticToolboxCompileDefine =
            "PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX";
        public const string DungeonBlockCullingDiagnosticCompileDefine =
            "PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC";
        private const string HeavyDiagnosticsDefine = FrameworkDiagnosticsCompileDefine;
        private const string NoProfilerRecorderDefine = FrameworkNoProfilerRecorderCompileDefine;

        public const string DungeonBlockCullingDiagnosticReleaseOutputRelativePath =
            "Builds/RuntimeV2_RK3326_DungeonBlockCulling_AB_Diagnostic_Release_ARM64_20261007.apk";

        private const string DiagnosticOutputRelativePath =
            "Builds/RuntimeV2_Isolation_SourceTimings_Release_ARM64_20260915_atomic.apk";

        public const string TerrainSolidAlbedoOutputRelativePath =
            "Builds/RuntimeV2_TerrainSolidAlbedo_Diagnostic_Release_ARM64_20260918.apk";

        public const string TerrainSolidAlbedoReleaseEquivalentOutputRelativePath =
            "Builds/RuntimeV2_TerrainSolidAlbedo_ReleaseEquivalent_ShaderIncluded_ARM64_20260919.apk";

        public const string CityLightAbcDiagnosticReleaseOutputRelativePath =
            "Builds/RuntimeV2_CityLights_ABC_Diagnostic_Release_ARM64_GLES3_20261011.apk";

        public const string TerrainSolidAlbedoShaderAssetPath =
            "Assets/Shaders/PortableRuntimeV2TerrainSolidAlbedo.shader";

        public const string TerrainSolidAlbedoShaderName =
            "Portable Runtime V2/Diagnostics/TerrainSolidAlbedo";

        public const string RK3326LowEndOutputRelativePath =
            "Builds/RuntimeV2_RK3326_LowEnd_Renderer_Release_ARM64_20260928_01.apk";

        private const string RK3326ProductionOutputPrefix =
            "Builds/RuntimeV2_RK3326_Production_Release_ARM64_";
        private static int rk3326ProductionOutputSequence;

        private const string FarOnlyDiagnosticOutputPrefix =
            "Builds/RuntimeV2_R36S_FAROnly_Diagnostic_Release_ARM64_GLES3_";

        private const string FarTierActivationDiagnosticOutputPrefix =
            "Builds/RuntimeV2_R36S_FAR_TierActivation_Snapshot_Diagnostic_Release_ARM64_GLES3_";

        private const string FarRuntimeCookerPocDiagnosticOutputPrefix =
            "Builds/RuntimeV2_R36S_FAR_RuntimeCooker_POC_Diagnostic_Release_ARM64_GLES3_";

        private const string ArrayRuntimeActivationDiagnosticOutputPrefix =
            "Builds/RuntimeV2_R36S_ArrayRuntimeActivation_OptimizationManager_Diagnostic_Release_ARM64_GLES3_";

        private const string ArraySourceSelectorDiagnosticOutputPrefix =
            "Builds/RuntimeV2_R36S_CombinedModelsArray_SourceSelector_Diagnostic_Release_ARM64_GLES3_";

        private const string CompactReleaseOutputPrefix =
            "Builds/R36S_Compact_DeviceGenerated_Release_ARM64_GLES3_";
        private const string CompactReleaseStagingPrefix = "CompactReleaseStaging_";
        private const string StagingManifestFileName = "transaction.json";
        private const int StagingManifestVersion = 1;

        private static readonly string[] RK3326ProductionShaderAssetPaths =
        {
            "Assets/Shaders/PortableRuntimeV2RK3326Terrain.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326Default.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326ExteriorH1Opaque.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326StageDAtlas.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326SimpleBillboard.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326ExteriorFarProxy.shader",
            "Assets/Resources/PortableRuntimeV2RK3326DungeonWater.shader",
            "Assets/Shaders/PortableRuntimeV2CombinedModelsAtlas.shader",
            "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader",
        };

        private const string RdbActionArrayShaderAssetPath =
            "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader";

        private static readonly string[] DeviceGeneratedRequiredMetadataAssetPaths =
        {
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog.asset",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest.asset",
            "Assets/Resources/PortableRuntimeV2/RdbActionModels/Catalog.asset",
        };

        private static readonly string[] DeviceGeneratedExcludedPayloadDirectoryPaths =
        {
            "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked",
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Pages",
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Materials",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/Arrays",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/Materials",
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar",
        };

        private static readonly string[] DeviceGeneratedExcludedPayloadAssetPaths =
        {
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayCatalog.asset",
        };

        private static readonly string[] DeviceGeneratedExcludedBuildReportPrefixes =
        {
            "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/",
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Pages/",
            "Assets/Resources/PortableRuntimeV2/CombinedModels/Materials/",
            "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/Arrays/",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/Materials/",
            "Assets/Resources/PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayCatalog.asset",
            "Assets/Resources/PortableRuntimeV2/RdbActionModels/Array_",
            "Assets/Resources/PortableRuntimeV2/RdbActionModels/Material_",
            "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/",
        };

        private const string AlwaysIncludedShadersPropertyPath = "m_AlwaysIncludedShaders";

        public const string CleanOutputRelativePath =
            "Builds/RuntimeV2_Clean_Performance_Release_ARM64_20260917_final.apk";

        public const string RenderPerformanceDiagnosticsReleaseOutputRelativePath =
            "Builds/RuntimeV2_ArrayShaderPackagingFix_Diagnostics_Release_ARM64_20260927.apk";

        public const string FreezeIsolationReleaseOutputRelativePath =
            "Builds/RuntimeV2_ArrayFreezeIsolation_NoProfilerDiagnostics_Release_ARM64_20260927.apk";

        public const string FreezeIsolationCleanRuntimeReleaseOutputRelativePath =
            "Builds/RuntimeV2_ArrayFreezeIsolation_CleanRuntime_Release_ARM64_20260927.apk";

        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/DaggerfallUnityStartup.unity",
            "Assets/Scenes/DaggerfallUnityGame.unity",
        };

        private static readonly string[] DiagnosticExtraScriptingDefines =
        {
            IsolationDefine,
            SourceTimingsDefine,
        };

        private static readonly string[] CleanExtraScriptingDefines = new string[0];

        private static readonly string[] RenderPerformanceDiagnosticsExtraScriptingDefines =
        {
            FrameworkDiagnosticsCompileDefine,
        };

        private static readonly string[] FreezeIsolationExtraScriptingDefines =
        {
            FrameworkDiagnosticsCompileDefine,
            FrameworkNoProfilerRecorderCompileDefine,
            FrameworkOverlayOnlyCompileDefine,
        };

        private static readonly string[] FreezeIsolationCleanRuntimeExtraScriptingDefines =
        {
            ArrayFreezeOneShotCompileDefine,
        };

        private static readonly string[] VisibilityDiagnosticExtraScriptingDefines =
        {
            HeavyDiagnosticsDefine,
        };



        private static readonly string[] StaticGeometryOcclusionDiagnosticExtraScriptingDefines =
        {
            StaticGeometryOcclusionDiagnosticsCompileDefine,
        };
        private static readonly string[] VisibilitySnapshotOnlyDiagnosticExtraScriptingDefines =
        {
            VisibilitySnapshotOnlyDiagnosticsCompileDefine,
        };
        private static readonly string[] FarTierActivationDiagnosticExtraScriptingDefines =
        {
            VisibilitySnapshotOnlyDiagnosticsCompileDefine,
            FarMeshStageTraceCompileDefine,
        };

        private static readonly string[] FarRuntimeCookerPocDiagnosticExtraScriptingDefines =
        {
            VisibilitySnapshotOnlyDiagnosticsCompileDefine,
            FarMeshStageTraceCompileDefine,
            RuntimeCookerPocCompileDefine,
            OptimizationManagerDiagnosticCompileDefine,
        };

        private static readonly string[] ArrayRuntimeActivationDiagnosticExtraScriptingDefines =
        {
            VisibilitySnapshotOnlyDiagnosticsCompileDefine,
            FarMeshStageTraceCompileDefine,
            RuntimeCookerPocCompileDefine,
            OptimizationManagerDiagnosticCompileDefine,
            ArrayFreezeOneShotCompileDefine,
        };

        private static readonly string[] ArraySourceSelectorDiagnosticExtraScriptingDefines =
        {
            RuntimeCookerPocCompileDefine,
            OptimizationManagerDiagnosticCompileDefine,
            ArrayFreezeOneShotCompileDefine,
            ArraySourceSelectorDiagnosticCompileDefine,
        };

        private static readonly string[] CompactReleaseExtraScriptingDefines =
        {
            RuntimeCookerPocCompileDefine,
            OptimizationManagerDiagnosticCompileDefine,
            CompactDeviceGeneratedReleaseCompileDefine,
        };

        private static string[] CompactFpsBottleneckExtraScriptingDefines()
        {
            var result = new string[CompactReleaseExtraScriptingDefines.Length + 1];
            Array.Copy(CompactReleaseExtraScriptingDefines, result, CompactReleaseExtraScriptingDefines.Length);
            result[result.Length - 1] = "PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS";
            return result;
        }

        private static readonly string[] DevicePauseDiagnosticExtraScriptingDefines =
        {
            DevicePauseDiagnosticCompileDefine,
        };

        private static readonly string[] DiagnosticToolboxExtraScriptingDefines =
        {
            DiagnosticToolboxCompileDefine,
        };

        private static readonly string[] DungeonBlockCullingDiagnosticExtraScriptingDefines =
        {
            DungeonBlockCullingDiagnosticCompileDefine,
        };

        private static readonly string[] TerrainSolidAlbedoExtraScriptingDefines =
        {
            IsolationDefine,
        };

        private static bool invocationConsumed;
        private static bool arraySourceSelectorBuildQueued;
        private static bool compactReleaseBuildQueued;

        [InitializeOnLoadMethod]
        private static void ScheduleInterruptedStagingRecovery()
        {
            EditorApplication.delayCall += RecoverInterruptedStagingTransactionsOnLoad;
        }

        [MenuItem(MenuPath)]
        private static void BuildAtomicQualificationPlayer()
        {
            InvokeBuild(
                DiagnosticOutputRelativePath,
                DiagnosticExtraScriptingDefines,
                "diagnostic isolation + source timings");
        }

        [MenuItem(CleanMenuPath)]
        private static void BuildCleanPerformanceReleasePlayer()
        {
            InvokeBuild(
                CleanOutputRelativePath,
                CleanExtraScriptingDefines,
                "clean performance release");
        }

        [MenuItem(RenderPerformanceDiagnosticsReleaseMenuPath)]
        private static void BuildRenderPerformanceDiagnosticsReleasePlayer()
        {
            InvokeBuild(
                RenderPerformanceDiagnosticsReleaseOutputRelativePath,
                RenderPerformanceDiagnosticsExtraScriptingDefines,
                "clean performance release + render diagnostics",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(DungeonBlockCullingDiagnosticReleaseMenuPath)]
        private static void BuildDungeonBlockCullingDiagnosticReleasePlayer()
        {
            InvokeBuild(
                DungeonBlockCullingDiagnosticReleaseOutputRelativePath,
                DungeonBlockCullingDiagnosticExtraScriptingDefines,
                "RK3326 DungeonBlock culling A-B diagnostic release-equivalent (default ON)",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(FreezeIsolationReleaseMenuPath)]
        private static void BuildFreezeIsolationReleasePlayer()
        {
            InvokeBuild(
                FreezeIsolationReleaseOutputRelativePath,
                FreezeIsolationExtraScriptingDefines,
                "array freeze isolation: overlay only, no ProfilerRecorder",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(FreezeIsolationCleanRuntimeReleaseMenuPath)]
        private static void BuildFreezeIsolationCleanRuntimeReleasePlayer()
        {
            InvokeBuild(
                FreezeIsolationCleanRuntimeReleaseOutputRelativePath,
                FreezeIsolationCleanRuntimeExtraScriptingDefines,
                "array freeze isolation: clean runtime with one-shot array snapshot",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(TerrainSolidAlbedoMenuPath)]
        private static void BuildTerrainSolidAlbedoDiagnosticPlayer()
        {
            InvokeDevelopmentBuild(
                TerrainSolidAlbedoOutputRelativePath,
                TerrainSolidAlbedoExtraScriptingDefines,
                "terrain solid-albedo development diagnostic");
        }

        [MenuItem(TerrainSolidAlbedoReleaseEquivalentMenuPath)]
        private static void BuildTerrainSolidAlbedoReleaseEquivalentPlayer()
        {
            InvokeBuild(
                TerrainSolidAlbedoReleaseEquivalentOutputRelativePath,
                TerrainSolidAlbedoExtraScriptingDefines,
                "terrain solid-albedo release-equivalent with build-scoped shader inclusion",
                true);
        }

        [MenuItem(CityLightAbcDiagnosticReleaseMenuPath)]
        private static void BuildCityLightAbcDiagnosticReleasePlayer()
        {
            InvokeBuild(
                CityLightAbcDiagnosticReleaseOutputRelativePath,
                TerrainSolidAlbedoExtraScriptingDefines,
                "city-light A/B/C release-equivalent diagnostic GLES3",
                new string[0],
                new[] { GraphicsDeviceType.OpenGLES3 });
        }

        [MenuItem(RK3326LowEndReleaseMenuPath)]
        private static void BuildRK3326LowEndReleasePlayer()
        {
            InvokeBuild(
                GetUniqueRK3326ProductionOutputRelativePath(),
                CleanExtraScriptingDefines,
                "RK3326 low-end renderer release candidate",
                (string[])RK3326ProductionShaderAssetPaths.Clone(),
                new[] { GraphicsDeviceType.OpenGLES3 });
        }

        [MenuItem(FarOnlyDiagnosticReleaseMenuPath)]
        private static void BuildFarOnlyDiagnosticReleasePlayer()
        {
            InvokeFarOnlyDiagnosticBuild(false);
        }

        [MenuItem(FarTierActivationDiagnosticReleaseMenuPath)]
        private static void BuildFarTierActivationDiagnosticReleasePlayer()
        {
            InvokeFarOnlyDiagnosticBuild(true);
        }

        [MenuItem(FarRuntimeCookerPocDiagnosticReleaseMenuPath)]
        private static void BuildFarRuntimeCookerPocDiagnosticReleasePlayer()
        {
            InvokeFarOnlyDiagnosticBuild(false, true);
        }

        [MenuItem(ArrayRuntimeActivationDiagnosticReleaseMenuPath)]
        private static void BuildArrayRuntimeActivationDiagnosticReleasePlayer()
        {
            InvokeFarOnlyDiagnosticBuild(false, true, true);
        }

        [MenuItem(ArraySourceSelectorDiagnosticReleaseMenuPath)]
        private static void BuildArraySourceSelectorDiagnosticReleasePlayer()
        {
            if (invocationConsumed || arraySourceSelectorBuildQueued)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            arraySourceSelectorBuildQueued = true;
            EditorApplication.delayCall += InvokeArraySourceSelectorDiagnosticBuild;
        }

        public static void BuildArraySourceSelectorDiagnosticReleasePlayerBatch()
        {
            InvokeArraySourceSelectorDiagnosticBuild();
        }

        [MenuItem(CompactReleaseMenuPath)]
        private static void BuildCompactDeviceGeneratedReleasePlayer()
        {
            if (invocationConsumed || compactReleaseBuildQueued)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            compactReleaseBuildQueued = true;
            EditorApplication.delayCall += InvokeCompactDeviceGeneratedReleaseBuild;
        }

        // Batch entry point: Unity -batchmode -executeMethod <this>.
        public static void BuildCompactDeviceGeneratedReleasePlayerBatch()
        {
            compactReleaseBuildQueued = true;
            InvokeCompactDeviceGeneratedReleaseBuild();
        }

        // Batch entry point used by automation: persist the Android build
        // target before a build transaction is requested.
        public static void SwitchActiveBuildTargetToAndroidBatch()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                Debug.Log("[PRV2 BUILD] active target already Android.");
                return;
            }

            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android, BuildTarget.Android);
            Debug.Log("[PRV2 BUILD] switch to Android returned " + switched +
                "; active=" + EditorUserBuildSettings.activeBuildTarget);
        }

        // Explicit Release diagnostic build; no persisted scripting defines.
        public static void QueueCompactFpsBottleneckDiagnosticRelease()
        {
            if (invocationConsumed || compactReleaseBuildQueued)
                throw new InvalidOperationException("An Android build is already queued or consumed.");
            compactReleaseBuildQueued = true;
            EditorApplication.delayCall += () =>
            {
                if (!compactReleaseBuildQueued) return;
                compactReleaseBuildQueued = false;
                InvokeFarOnlyDiagnosticBuild(false, true, false, true, true);
            };
        }

        private static void InvokeCompactDeviceGeneratedReleaseBuild()
        {
            if (!compactReleaseBuildQueued)
                return;

            compactReleaseBuildQueued = false;
            InvokeFarOnlyDiagnosticBuild(
                includeTierActivationSnapshot: false,
                includeRuntimeCookerPoc: true,
                includeArrayRuntimeActivationSnapshot: false,
                compactRelease: true);
        }

        private static void InvokeFarOnlyDiagnosticBuild(
            bool includeTierActivationSnapshot,
            bool includeRuntimeCookerPoc = false,
            bool includeArrayRuntimeActivationSnapshot = false,
            bool compactRelease = false,
            bool fpsBottleneckDiagnostics = false)
        {
            string buildLabel = compactRelease
                ? "R36S compact device-generated Release: Stock + device Array and shared FAR with automatic RK3326 snow"
                : includeArrayRuntimeActivationSnapshot
                ? "R36S Array runtime activation diagnostic: strict device cache, ownership snapshot and Optimization Manager"
                : includeRuntimeCookerPoc
                ? "R36S FAR runtime cooker POC diagnostic: optimized CombinedModels array baseline plus Android FAR tiers"
                : includeTierActivationSnapshot
                ? "R36S FAR-tier activation snapshot diagnostic: optimized CombinedModels array baseline plus Android FAR tiers"
                : "R36S FAR-only diagnostic: optimized CombinedModels array baseline plus Android FAR tiers";

            if (fpsBottleneckDiagnostics)
                buildLabel += " + opt-in Phase137 FPS bottleneck diagnostics";

            if (invocationConsumed)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            invocationConsumed = true;

            string outputRelativePath = compactRelease
                ? GetUniqueCompactReleaseOutputRelativePath()
                : includeArrayRuntimeActivationSnapshot
                ? GetUniqueArrayRuntimeActivationDiagnosticOutputRelativePath()
                : includeRuntimeCookerPoc
                ? GetUniqueFarRuntimeCookerPocDiagnosticOutputRelativePath()
                : includeTierActivationSnapshot
                    ? GetUniqueFarTierActivationDiagnosticOutputRelativePath()
                    : GetUniqueFarOnlyDiagnosticOutputRelativePath();
            string outputPath = GetOutputPath(outputRelativePath);
            string projectRoot = GetProjectRoot();
            string farResourcesDirectory = Path.Combine(
                projectRoot, "Assets", "Resources", "PortableRuntimeV2", "UniversalRmbFar");
            string midResourcesDirectory = Path.Combine(
                projectRoot, "Assets", "Resources", "PortableRuntimeV2", "UniversalRmbMid");
            string hybridStreamingDirectory = Path.Combine(
                projectRoot, "Assets", "StreamingAssets", "PortableRuntimeV2", "UniversalRmb");
            string stagingRoot = Path.Combine(
                projectRoot,
                "Library",
                "PortableRuntimeV2",
                (compactRelease ? CompactReleaseStagingPrefix : "FarOnlyDiagnosticStaging_") +
                    DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" +
                    Guid.NewGuid().ToString("N"));
            string stagedHybridStreamingDirectory = Path.Combine(stagingRoot, "UniversalRmb");
            string stagedFarMeshDirectory = Path.Combine(stagingRoot, "UnreferencedFarMeshes");
            string stagedMidResourcesDirectory = Path.Combine(stagingRoot, "ExcludedUniversalRmbMid");
            var stagedFiles = new System.Collections.Generic.List<string[]>();
            var stagedDirectories = new System.Collections.Generic.List<string[]>();
            bool stagingStarted = false;
            bool deviceGeneratedResourcesStaged = false;
            BaselineState compactBaseline = null;
            StagingTransactionManifest stagingManifest = null;
            string stagingManifestPath = Path.Combine(stagingRoot, StagingManifestFileName);
            int stagedHybridResourceFileCount = 0;
            long stagedHybridResourceBytes = 0L;
            string stagedHybridResourceFingerprint = null;
            int stagedMidResourceFileCount = 0;
            long stagedMidResourceBytes = 0;
            string stagedMidResourceFingerprint = null;
            int stagedDeviceGeneratedResourceFileCount = 0;
            long stagedDeviceGeneratedResourceBytes = 0;
            string[] expectedHybridFiles =
            {
                "universal-rmb-global-candidate-win64-v2",
                "universal-rmb-global-candidate-win64-v2.meta",
                "universal-rmb-global-near-candidate-win64-v3",
                "universal-rmb-global-near-candidate-win64-v3.meta",
                "universal-rmb-global-near-candidate-win64-v4",
                "universal-rmb-global-near-candidate-win64-v4.meta",
            };

            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException(
                        "FAR-only diagnostic build requires an idle Edit Mode Editor.");

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    throw new InvalidOperationException(
                        "Switch the active build target to Android before invoking the atomic FAR-only build.");

                if (compactRelease)
                {
                    RecoverExistingStagingTransactions(projectRoot);
                    compactBaseline = CaptureBaseline();
                    VerifyBaseline(compactBaseline, outputPath);
                }

                if (Directory.Exists(stagingRoot))
                    throw new InvalidOperationException(
                        "Refusing to reuse an existing FAR-only staging path: " + stagingRoot);

                System.Collections.Generic.HashSet<string> requiredFarResources = includeRuntimeCookerPoc
                    ? new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    : GetFarOnlyDiagnosticRequiredResourcePaths();

                if (includeRuntimeCookerPoc)
                    VerifyDeviceGeneratedRequiredMetadataResources();

                VerifyExpectedHybridStreamingFiles(hybridStreamingDirectory, expectedHybridFiles);
                string[] hybridResourceFiles = new string[expectedHybridFiles.Length];
                for (int i = 0; i < expectedHybridFiles.Length; i++)
                    hybridResourceFiles[i] = Path.Combine(hybridStreamingDirectory, expectedHybridFiles[i]);
                AddFileTotals(
                    hybridResourceFiles,
                    ref stagedHybridResourceFileCount,
                    ref stagedHybridResourceBytes);
                stagedHybridResourceFingerprint = ComputeFileInventoryFingerprint(
                    hybridStreamingDirectory, hybridResourceFiles);
                if (!Directory.Exists(midResourcesDirectory))
                    throw new InvalidOperationException(
                        "The MID candidate Resources folder is missing; refusing a FAR-only package with an unknown MID state.");
                string[] midResourceFiles = Directory.GetFiles(
                    midResourcesDirectory, "*", SearchOption.AllDirectories);
                if (midResourceFiles.Length == 0)
                    throw new InvalidOperationException(
                        "The MID candidate Resources folder is unexpectedly empty; refusing an unverified FAR-only package.");
                AddFileTotals(midResourceFiles, ref stagedMidResourceFileCount, ref stagedMidResourceBytes);
                stagedMidResourceFingerprint = ComputeFileInventoryFingerprint(
                    midResourcesDirectory, midResourceFiles);

                Directory.CreateDirectory(stagingRoot);
                stagingStarted = true;
                Directory.CreateDirectory(stagedHybridStreamingDirectory);
                Directory.CreateDirectory(stagedFarMeshDirectory);
                Directory.CreateDirectory(stagedMidResourcesDirectory);

                if (compactRelease)
                {
                    stagingManifest = CreateCompactReleaseStagingManifest(
                        compactBaseline,
                        projectRoot,
                        stagingRoot,
                        hybridStreamingDirectory,
                        expectedHybridFiles,
                        midResourcesDirectory,
                        midResourceFiles);
                    WriteStagingTransactionManifest(stagingManifestPath, stagingManifest);
                    Debug.Log(
                        "[PortableRuntimeV2CompactBuild] STAGING_MANIFEST_WRITTEN " +
                        "version=" + StagingManifestVersion +
                        " entries=" + stagingManifest.entries.Length +
                        " midResourceFiles=" + stagedMidResourceFileCount +
                        " midResourceBytes=" + stagedMidResourceBytes +
                        " output=" + outputPath);
                }

                for (int i = 0; i < expectedHybridFiles.Length; i++)
                {
                    string sourcePath = Path.Combine(hybridStreamingDirectory, expectedHybridFiles[i]);
                    string stagedPath = Path.Combine(stagedHybridStreamingDirectory, expectedHybridFiles[i]);
                    if (!File.Exists(sourcePath))
                        throw new InvalidOperationException(
                            "Expected Hybrid StreamingAsset disappeared before FAR-only staging: " + sourcePath);
                    EnsureStagingManifestEntry(stagingManifest, false, sourcePath, stagedPath);
                    File.Move(sourcePath, stagedPath);
                    stagedFiles.Add(new[] { sourcePath, stagedPath });
                }

                for (int i = 0; i < midResourceFiles.Length; i++)
                {
                    string sourcePath = midResourceFiles[i];
                    string relativePath = sourcePath.Substring(midResourcesDirectory.Length)
                        .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string stagedPath = Path.Combine(stagedMidResourcesDirectory, relativePath);
                    string stagedParent = Path.GetDirectoryName(stagedPath);
                    if (!string.IsNullOrEmpty(stagedParent))
                        Directory.CreateDirectory(stagedParent);
                    EnsureStagingManifestEntry(stagingManifest, false, sourcePath, stagedPath);
                    File.Move(sourcePath, stagedPath);
                    stagedFiles.Add(new[] { sourcePath, stagedPath });
                }

                int stagedFarMeshCount = 0;
                if (includeRuntimeCookerPoc)
                {
                    StageDeviceGeneratedPcResources(
                        projectRoot,
                        stagingRoot,
                        stagedFiles,
                        stagedDirectories,
                        stagingManifest,
                        out stagedDeviceGeneratedResourceFileCount,
                        out stagedDeviceGeneratedResourceBytes);
                    deviceGeneratedResourcesStaged = true;
                    VerifyDeviceGeneratedBuildInputsExcluded(projectRoot);
                }
                else
                {
                    string[] farAssetFiles = Directory.GetFiles(
                        farResourcesDirectory, "*.asset", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < farAssetFiles.Length; i++)
                    {
                        string assetPath = farAssetFiles[i];
                        string relativeAssetPath = MakeProjectRelativeAssetPath(projectRoot, assetPath);
                        if (requiredFarResources.Contains(relativeAssetPath))
                            continue;

                        Type assetType = AssetDatabase.GetMainAssetTypeAtPath(relativeAssetPath);
                        if (assetType != typeof(Mesh))
                            continue;

                        string metaPath = assetPath + ".meta";
                        if (!File.Exists(metaPath))
                            throw new InvalidOperationException(
                                "Refusing to stage a FAR mesh without its metadata: " + assetPath);

                        string stagedAssetPath = Path.Combine(stagedFarMeshDirectory, Path.GetFileName(assetPath));
                        string stagedMetaPath = stagedAssetPath + ".meta";
                        File.Move(assetPath, stagedAssetPath);
                        stagedFiles.Add(new[] { assetPath, stagedAssetPath });
                        File.Move(metaPath, stagedMetaPath);
                        stagedFiles.Add(new[] { metaPath, stagedMetaPath });
                        stagedFarMeshCount++;
                    }
                }

                Debug.Log(
                    "[PortableRuntimeV2FarOnlyBuild] STAGING_BEGIN " +
                    "excludedHybridFiles=" + expectedHybridFiles.Length +
                    " excludedMidResourceFiles=" + midResourceFiles.Length +
                    " stagedUnreferencedFarMeshes=" + stagedFarMeshCount +
                    " deviceGeneratedOnly=" + includeRuntimeCookerPoc +
                    " excludedPcCookedResourceFiles=" + stagedDeviceGeneratedResourceFileCount +
                    " excludedPcCookedResourceBytes=" + stagedDeviceGeneratedResourceBytes +
                    " tierActivationSnapshotOnly=" + includeTierActivationSnapshot +
                    " requiredFarResources=" + requiredFarResources.Count +
                    " output=" + outputPath);

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                if (includeRuntimeCookerPoc)
                {
                    VerifyDeviceGeneratedRequiredMetadataResources();
                    VerifyDeviceGeneratedBuildInputsExcluded(projectRoot);
                }
                else
                {
                    VerifyFarOnlyDiagnosticResources(requiredFarResources, farResourcesDirectory);
                }
                VerifyFarOnlyDiagnosticInputsExcluded(midResourcesDirectory, hybridStreamingDirectory);

                Action<BuildReport> verifyFarOnlyBuildReport = report =>
                {
                    string[] shaderAssetPaths = (string[])RK3326ProductionShaderAssetPaths.Clone();
                    if (includeRuntimeCookerPoc)
                        VerifyDeviceGeneratedDiagnosticBuildReport(report, shaderAssetPaths);
                    else
                        VerifyFarOnlyDiagnosticBuildReport(report, requiredFarResources, shaderAssetPaths);
                };

                ExecuteBuildTransaction(
                    outputRelativePath,
                    fpsBottleneckDiagnostics
                        ? CompactFpsBottleneckExtraScriptingDefines()
                        : compactRelease
                        ? CompactReleaseExtraScriptingDefines
                        : includeArrayRuntimeActivationSnapshot
                        ? ArrayRuntimeActivationDiagnosticExtraScriptingDefines
                        : includeRuntimeCookerPoc
                        ? FarRuntimeCookerPocDiagnosticExtraScriptingDefines
                        : includeTierActivationSnapshot
                            ? FarTierActivationDiagnosticExtraScriptingDefines
                            : CleanExtraScriptingDefines,
                    buildLabel,
                    (string[])RK3326ProductionShaderAssetPaths.Clone(),
                    new[] { GraphicsDeviceType.OpenGLES3 },
                    true,
                    verifyFarOnlyBuildReport,
                    cleanBuildCache: !compactRelease,
                    buildAddressablesWithPlayer: compactRelease);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[PortableRuntimeV2FarOnlyBuild] FAILED buildLabel=" + buildLabel + " " + exception);
            }
            finally
            {
                Exception restoreFailure = null;
                try
                {
                    for (int i = stagedFiles.Count - 1; i >= 0; i--)
                    {
                        string sourcePath = stagedFiles[i][0];
                        string stagedPath = stagedFiles[i][1];
                        if (!File.Exists(stagedPath))
                            throw new InvalidOperationException(
                                "Staged FAR diagnostic source is missing during restore: " + stagedPath);
                        if (File.Exists(sourcePath))
                            throw new InvalidOperationException(
                                "Cannot restore staged FAR diagnostic source because its path is occupied: " +
                                sourcePath);
                        string sourceDirectory = Path.GetDirectoryName(sourcePath);
                        if (!string.IsNullOrEmpty(sourceDirectory))
                            Directory.CreateDirectory(sourceDirectory);
                        File.Move(stagedPath, sourcePath);
                    }

                    for (int i = stagedDirectories.Count - 1; i >= 0; i--)
                    {
                        string sourcePath = stagedDirectories[i][0];
                        string stagedPath = stagedDirectories[i][1];
                        if (!Directory.Exists(stagedPath))
                            throw new InvalidOperationException(
                                "Staged device-generated build source is missing during restore: " + stagedPath);
                        if (File.Exists(sourcePath))
                            throw new InvalidOperationException(
                                "Cannot restore staged device-generated build source because a file occupies its path: " +
                                sourcePath);

                        if (Directory.Exists(sourcePath))
                        {
                            RestoreStagedDirectoryContents(stagedPath, sourcePath);
                        }
                        else
                        {
                            string sourceDirectory = Path.GetDirectoryName(sourcePath);
                            if (!string.IsNullOrEmpty(sourceDirectory))
                                Directory.CreateDirectory(sourceDirectory);
                            Directory.Move(stagedPath, sourcePath);
                        }
                    }

                    if (stagingStarted)
                    {
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                        if (includeRuntimeCookerPoc)
                        {
                            if (deviceGeneratedResourcesStaged)
                                VerifyRestoredDeviceGeneratedPcResources(
                                    stagedDeviceGeneratedResourceFileCount,
                                    stagedDeviceGeneratedResourceBytes);
                            else
                                VerifyDeviceGeneratedRequiredMetadataResources();
                        }
                        else
                        {
                            VerifyRestoredFarDiagnosticResources(farResourcesDirectory);
                        }
                        VerifyExpectedHybridStreamingFiles(hybridStreamingDirectory, expectedHybridFiles);
                        string[] restoredMidFiles = Directory.GetFiles(
                            midResourcesDirectory, "*", SearchOption.AllDirectories);
                        VerifyInventory(
                            midResourcesDirectory,
                            restoredMidFiles,
                            stagedMidResourceFileCount,
                            stagedMidResourceBytes,
                            stagedMidResourceFingerprint,
                            "restored MID resource tree");
                        string[] restoredHybridFiles = Directory.GetFiles(
                            hybridStreamingDirectory, "*", SearchOption.TopDirectoryOnly);
                        long hybridBytes = 0L;
                        int hybridFileCount = 0;
                        AddFileTotals(restoredHybridFiles, ref hybridFileCount, ref hybridBytes);
                        string hybridFingerprint = ComputeFileInventoryFingerprint(
                            hybridStreamingDirectory, restoredHybridFiles);
                        if (hybridFileCount != stagedHybridResourceFileCount ||
                            hybridBytes != stagedHybridResourceBytes ||
                            !string.Equals(hybridFingerprint, stagedHybridResourceFingerprint,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "Restored Hybrid StreamingAssets inventory differs from its pre-build file list.");
                        }

                        if (compactBaseline != null)
                        {
                            if (stagingManifest != null)
                                VerifyStagingManifestRestored(stagingManifest);
                            RestoreBaseline(compactBaseline);
                            VerifyRestoredBaseline(compactBaseline);
                        }

                        if (compactRelease)
                        {
                            DeleteStagingRoot(stagingRoot, stagingManifestPath);
                        }
                        else if (Directory.GetFiles(stagingRoot, "*", SearchOption.AllDirectories).Length != 0)
                        {
                            throw new InvalidOperationException(
                                "FAR-only staging still contains files after restoration: " + stagingRoot);
                        }

                        Debug.Log(
                            (compactRelease
                                ? "[PortableRuntimeV2CompactBuild] RESTORE_COMPLETE "
                                : "[PortableRuntimeV2FarOnlyBuild] RESTORE_COMPLETE ") +
                            "hybridStreamingFiles=" + expectedHybridFiles.Length +
                            " hybridStreamingBytes=" + stagedHybridResourceBytes +
                            " hybridInventoryFingerprint=" + stagedHybridResourceFingerprint +
                            " midResourceFiles=" + stagedMidResourceFileCount +
                            " midResourceBytes=" + stagedMidResourceBytes +
                            " midInventoryFingerprint=" + stagedMidResourceFingerprint +
                            " farResourcesValidated=" + !includeRuntimeCookerPoc +
                            " deviceGeneratedResourcesValidated=" +
                                (includeRuntimeCookerPoc && deviceGeneratedResourcesStaged) +
                            " stagedFilesRestored=" + stagedFiles.Count +
                            " stagedDirectoriesRestored=" + stagedDirectories.Count);
                    }
                }
                catch (Exception exception)
                {
                    restoreFailure = exception;
                    Debug.LogError(
                        "[PortableRuntimeV2FarOnlyBuild] RESTORE_FAILED " + exception);
                }

                if (restoreFailure != null)
                    throw new InvalidOperationException(
                        "FAR-only build staging could not be fully restored. Recovery paths: " +
                        stagingRoot + "; " + hybridStreamingDirectory, restoreFailure);
            }
        }

        private static System.Collections.Generic.HashSet<string>
            GetFarOnlyDiagnosticRequiredResourcePaths()
        {
            const string farResourcePrefix =
                "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/";
            const string fullCatalogPath =
                "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarLodCatalog.asset";
            const string partialCatalogPath =
                "Assets/Resources/PortableRuntimeV2/UniversalRmbFar/PortableRuntimeV2ExteriorFarPartialLodCatalog.asset";

            var required = new System.Collections.Generic.HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var fullCatalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarLodCatalog>(
                fullCatalogPath);
            var partialCatalog = AssetDatabase.LoadAssetAtPath<PortableRuntimeV2ExteriorFarPartialLodCatalog>(
                partialCatalogPath);
            if (fullCatalog == null || partialCatalog == null)
                throw new InvalidOperationException("One or both accepted FAR Resources catalogs are missing.");

            string validationError;
            if (!fullCatalog.Validate(out validationError))
                throw new InvalidOperationException("Full FAR catalog validation failed: " + validationError);
            if (!partialCatalog.Validate(out validationError))
                throw new InvalidOperationException("Partial FAR catalog validation failed: " + validationError);

            required.Add(fullCatalogPath);
            required.Add(partialCatalogPath);
            AddFarDiagnosticCatalogMeshes(required, fullCatalog.Entries, farResourcePrefix);
            AddFarDiagnosticPartialCatalogMeshes(required, partialCatalog.Entries, farResourcePrefix);
            return required;
        }

        private static void AddFarDiagnosticCatalogMeshes(
            System.Collections.Generic.HashSet<string> required,
            PortableRuntimeV2ExteriorFarLodCatalog.Entry[] entries,
            string farResourcePrefix)
        {
            if (entries == null)
                throw new InvalidOperationException("A FAR Resources catalog has no entries.");

            for (int i = 0; i < entries.Length; i++)
            {
                Mesh mesh = entries[i] == null ? null : entries[i].FarLodMesh;
                string meshPath = mesh == null ? null : AssetDatabase.GetAssetPath(mesh);
                if (string.IsNullOrEmpty(meshPath) ||
                    !meshPath.StartsWith(farResourcePrefix, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(Path.Combine(GetProjectRoot(), meshPath.Replace('/', Path.DirectorySeparatorChar))))
                {
                    throw new InvalidOperationException(
                        "FAR catalog mesh does not resolve inside the accepted Resources folder at entry " + i +
                        ": " + meshPath);
                }

                required.Add(meshPath);
            }
        }

        private static void AddFarDiagnosticPartialCatalogMeshes(
            System.Collections.Generic.HashSet<string> required,
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry[] entries,
            string farResourcePrefix)
        {
            if (entries == null)
                throw new InvalidOperationException("The partial FAR Resources catalog has no entries.");

            for (int i = 0; i < entries.Length; i++)
            {
                Mesh mesh = entries[i] == null ? null : entries[i].FarLodMesh;
                string meshPath = mesh == null ? null : AssetDatabase.GetAssetPath(mesh);
                if (string.IsNullOrEmpty(meshPath) ||
                    !meshPath.StartsWith(farResourcePrefix, StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(Path.Combine(GetProjectRoot(), meshPath.Replace('/', Path.DirectorySeparatorChar))))
                {
                    throw new InvalidOperationException(
                        "Partial FAR catalog mesh does not resolve inside the accepted Resources folder at entry " +
                        i + ": " + meshPath);
                }

                required.Add(meshPath);
            }
        }

        private static void VerifyExpectedHybridStreamingFiles(
            string directory,
            string[] expectedNames)
        {
            if (!Directory.Exists(directory))
                throw new InvalidOperationException("Expected Android-excluded Hybrid StreamingAssets folder is missing.");

            string[] files = Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly);
            var actualNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
                actualNames.Add(Path.GetFileName(files[i]));
            if (actualNames.Count != expectedNames.Length)
                throw new InvalidOperationException(
                    "Hybrid StreamingAssets contents differ from the expected three RMB bundles; refusing to stage.");
            for (int i = 0; i < expectedNames.Length; i++)
                if (!actualNames.Contains(expectedNames[i]))
                    throw new InvalidOperationException(
                        "Hybrid StreamingAssets file is missing; refusing to stage: " + expectedNames[i]);
        }

        private static void VerifyFarOnlyDiagnosticResources(
            System.Collections.Generic.HashSet<string> required,
            string farResourcesDirectory)
        {
            string projectRoot = GetProjectRoot();
            string[] assetFiles = Directory.GetFiles(
                farResourcesDirectory, "*.asset", SearchOption.TopDirectoryOnly);
            var currentAssetPaths = new System.Collections.Generic.HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < assetFiles.Length; i++)
                currentAssetPaths.Add(MakeProjectRelativeAssetPath(projectRoot, assetFiles[i]));

            foreach (string requiredPath in required)
                if (!currentAssetPaths.Contains(requiredPath) || AssetDatabase.GetMainAssetTypeAtPath(requiredPath) == null)
                    throw new InvalidOperationException(
                        "Required FAR Resources asset is unavailable during the diagnostic build: " + requiredPath);

            foreach (string currentPath in currentAssetPaths)
            {
                Type assetType = AssetDatabase.GetMainAssetTypeAtPath(currentPath);
                if (assetType == typeof(Mesh) && !required.Contains(currentPath))
                    throw new InvalidOperationException(
                        "Unreferenced FAR mesh remains in Resources during the diagnostic build: " + currentPath);
            }
        }

        private static void VerifyFarOnlyDiagnosticInputsExcluded(
            string midResourcesDirectory,
            string hybridStreamingDirectory)
        {
            if (Directory.Exists(midResourcesDirectory) &&
                Directory.GetFiles(midResourcesDirectory, "*", SearchOption.AllDirectories).Length != 0)
            {
                throw new InvalidOperationException(
                    "MID candidate Resources were recreated during FAR-only staging.");
            }

            if (Directory.Exists(hybridStreamingDirectory) &&
                Directory.GetFiles(hybridStreamingDirectory, "*", SearchOption.AllDirectories).Length != 0)
            {
                throw new InvalidOperationException(
                    "Hybrid StreamingAssets were recreated during FAR-only staging.");
            }
        }

        private static void VerifyFarOnlyDiagnosticBuildReport(
            BuildReport report,
            System.Collections.Generic.HashSet<string> requiredFarResources,
            string[] shaderAssetPaths)
        {
            if (report == null)
                throw new InvalidOperationException("FAR-only BuildReport is null.");
            if (report.summary.platform != BuildTarget.Android ||
                report.summary.platformGroup != BuildTargetGroup.Android)
            {
                throw new InvalidOperationException(
                    "FAR-only BuildReport target mismatch: " + report.summary.platform + "/" +
                    report.summary.platformGroup + ".");
            }
            if ((report.summary.options & BuildOptions.Development) == BuildOptions.Development)
                throw new InvalidOperationException(
                    "FAR-only diagnostic APK must be a non-development Release build.");

            foreach (string requiredPath in requiredFarResources)
                if (!BuildReportContainsPackedAssetSourcePath(report, requiredPath))
                    throw new InvalidOperationException(
                        "FAR-only BuildReport omitted required FAR source asset: " + requiredPath);

            for (int i = 0; i < shaderAssetPaths.Length; i++)
                if (!BuildReportContainsPackedAssetSourcePath(report, shaderAssetPaths[i]))
                    throw new InvalidOperationException(
                        "FAR-only BuildReport omitted accepted production shader: " + shaderAssetPaths[i]);

            const string combinedModelsCatalogPath =
                "Assets/Resources/PortableRuntimeV2/CombinedModels/CombinedModelsAtlasCatalog.asset";
            string[] combinedModelsArrayPaths =
            {
                "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/ArrayGlobalAtlas_42DB3E924FE4A070/Arrays/ArrayFamily_0_16x16_BFF25FB9B832B19E.asset",
                "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/ArrayGlobalAtlas_42DB3E924FE4A070/Arrays/ArrayFamily_1_32x32_0904B5BF6AB9D631.asset",
                "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/ArrayGlobalAtlas_42DB3E924FE4A070/Arrays/ArrayFamily_2_64x64_5FB2F5FB608EAA87.asset",
                "Assets/Resources/PortableRuntimeV2/CombinedModels/GlobalCooked/ArrayGlobalAtlas_42DB3E924FE4A070/Arrays/ArrayFamily_3_64x128_9AF5E208FF5D23D3.asset",
            };
            if (!BuildReportContainsPackedAssetSourcePath(report, combinedModelsCatalogPath))
                throw new InvalidOperationException(
                    "FAR-only BuildReport omitted the accepted CombinedModels Array catalog.");
            for (int i = 0; i < combinedModelsArrayPaths.Length; i++)
                if (!BuildReportContainsPackedAssetSourcePath(report, combinedModelsArrayPaths[i]))
                    throw new InvalidOperationException(
                        "FAR-only BuildReport omitted a required CombinedModels Texture2DArray: " +
                        combinedModelsArrayPaths[i]);

            const string midResourcesPrefix =
                "Assets/Resources/PortableRuntimeV2/UniversalRmbMid/";
            const string hybridStreamingPrefix =
                "Assets/StreamingAssets/PortableRuntimeV2/UniversalRmb/";
            if (BuildReportContainsPackedAssetSourcePathPrefix(report, midResourcesPrefix))
                throw new InvalidOperationException(
                    "FAR-only BuildReport contains MID Hybrid Resources under " + midResourcesPrefix);
            if (BuildReportContainsPackedAssetSourcePathPrefix(report, hybridStreamingPrefix))
                throw new InvalidOperationException(
                    "FAR-only BuildReport contains a NEAR/MID Hybrid StreamingAsset under " +
                    hybridStreamingPrefix);

            Debug.Log(
                "[PortableRuntimeV2FarOnlyBuild] CONTENT_VALIDATED=true " +
                "backend=IL2CPP platform=Android " +
                "farRequiredResources=" + requiredFarResources.Count +
                " combinedModelsArrayTextures=" + combinedModelsArrayPaths.Length +
                " nearMidHybridResourcesExcluded=true output=" + report.summary.outputPath);
        }

        private static void VerifyRestoredFarDiagnosticResources(string farResourcesDirectory)
        {
            System.Collections.Generic.HashSet<string> required =
                GetFarOnlyDiagnosticRequiredResourcePaths();
            foreach (string requiredPath in required)
            {
                string assetFile = Path.Combine(
                    GetProjectRoot(), requiredPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(assetFile) || AssetDatabase.GetMainAssetTypeAtPath(requiredPath) == null)
                    throw new InvalidOperationException(
                        "Accepted FAR Resources asset was not restored: " + requiredPath);
            }

            if (!Directory.Exists(farResourcesDirectory))
                throw new InvalidOperationException("FAR Resources folder was not restored.");
        }

        private static void StageDeviceGeneratedPcResources(
            string projectRoot,
            string stagingRoot,
            System.Collections.Generic.List<string[]> stagedFiles,
            System.Collections.Generic.List<string[]> stagedDirectories,
            StagingTransactionManifest stagingManifest,
            out int stagedFileCount,
            out long stagedBytes)
        {
            stagedFileCount = 0;
            stagedBytes = 0;

            string stagedResourceRoot = Path.Combine(stagingRoot, "ExcludedDeviceGeneratedPcPayload");
            for (int i = 0; i < DeviceGeneratedExcludedPayloadDirectoryPaths.Length; i++)
            {
                string relativePath = DeviceGeneratedExcludedPayloadDirectoryPaths[i];
                string sourcePath = Path.Combine(projectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!Directory.Exists(sourcePath))
                    throw new InvalidOperationException(
                        "Expected PC-cooked device-generated payload directory is missing: " + relativePath);

                string[] files = Directory.GetFiles(sourcePath, "*", SearchOption.AllDirectories);
                if (files.Length == 0)
                    throw new InvalidOperationException(
                        "Expected PC-cooked device-generated payload directory is empty: " + relativePath);
                AddFileTotals(files, ref stagedFileCount, ref stagedBytes);

                string stagedPath = Path.Combine(
                    stagedResourceRoot,
                    relativePath.Replace('/', Path.DirectorySeparatorChar));
                string stagedParent = Path.GetDirectoryName(stagedPath);
                if (!string.IsNullOrEmpty(stagedParent))
                    Directory.CreateDirectory(stagedParent);
                if (Directory.Exists(stagedPath))
                    throw new InvalidOperationException(
                        "Refusing to overwrite a staged PC-cooked resource directory: " + stagedPath);

                EnsureStagingManifestEntry(stagingManifest, true, sourcePath, stagedPath);
                Directory.Move(sourcePath, stagedPath);
                stagedDirectories.Add(new[] { sourcePath, stagedPath });
            }

            for (int i = 0; i < DeviceGeneratedExcludedPayloadAssetPaths.Length; i++)
                StageDeviceGeneratedAssetAndMeta(
                    projectRoot,
                    stagedResourceRoot,
                    DeviceGeneratedExcludedPayloadAssetPaths[i],
                    stagedFiles,
                    stagingManifest,
                    ref stagedFileCount,
                    ref stagedBytes);

            string actionRoot = Path.Combine(
                projectRoot, "Assets", "Resources", "PortableRuntimeV2", "RdbActionModels");
            string[] actionArrays = Directory.GetFiles(actionRoot, "Array_*.asset", SearchOption.TopDirectoryOnly);
            string[] actionMaterials = Directory.GetFiles(actionRoot, "Material_*.mat", SearchOption.TopDirectoryOnly);
            Array.Sort(actionArrays, StringComparer.OrdinalIgnoreCase);
            Array.Sort(actionMaterials, StringComparer.OrdinalIgnoreCase);
            if (actionArrays.Length == 0 || actionArrays.Length != actionMaterials.Length)
                throw new InvalidOperationException(
                    "Action Array payload inventory is empty or its Array/material families do not match.");

            for (int i = 0; i < actionArrays.Length; i++)
                StageDeviceGeneratedAssetAndMeta(
                    projectRoot,
                    stagedResourceRoot,
                    MakeProjectRelativeAssetPath(projectRoot, actionArrays[i]),
                    stagedFiles,
                    stagingManifest,
                    ref stagedFileCount,
                    ref stagedBytes);
            for (int i = 0; i < actionMaterials.Length; i++)
                StageDeviceGeneratedAssetAndMeta(
                    projectRoot,
                    stagedResourceRoot,
                    MakeProjectRelativeAssetPath(projectRoot, actionMaterials[i]),
                    stagedFiles,
                    stagingManifest,
                    ref stagedFileCount,
                    ref stagedBytes);
        }

        private static void StageDeviceGeneratedAssetAndMeta(
            string projectRoot,
            string stagedResourceRoot,
            string relativeAssetPath,
            System.Collections.Generic.List<string[]> stagedFiles,
            StagingTransactionManifest stagingManifest,
            ref int stagedFileCount,
            ref long stagedBytes)
        {
            string sourceAssetPath = Path.Combine(
                projectRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string sourceMetaPath = sourceAssetPath + ".meta";
            if (!File.Exists(sourceAssetPath) || !File.Exists(sourceMetaPath))
                throw new InvalidOperationException(
                    "Refusing to stage a PC-cooked payload without both asset and metadata files: " +
                    relativeAssetPath);

            string stagedAssetPath = Path.Combine(
                stagedResourceRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string stagedParent = Path.GetDirectoryName(stagedAssetPath);
            if (!string.IsNullOrEmpty(stagedParent))
                Directory.CreateDirectory(stagedParent);
            string stagedMetaPath = stagedAssetPath + ".meta";

            StageDeviceGeneratedFile(sourceAssetPath, stagedAssetPath, stagedFiles, stagingManifest,
                ref stagedFileCount, ref stagedBytes);
            StageDeviceGeneratedFile(sourceMetaPath, stagedMetaPath, stagedFiles, stagingManifest,
                ref stagedFileCount, ref stagedBytes);
        }

        private static void StageDeviceGeneratedFile(
            string sourcePath,
            string stagedPath,
            System.Collections.Generic.List<string[]> stagedFiles,
            StagingTransactionManifest stagingManifest,
            ref int stagedFileCount,
            ref long stagedBytes)
        {
            if (!File.Exists(sourcePath) || File.Exists(stagedPath))
                throw new InvalidOperationException(
                    "PC-cooked payload staging source is missing or destination is occupied: " + sourcePath);

            long length = new FileInfo(sourcePath).Length;
            EnsureStagingManifestEntry(stagingManifest, false, sourcePath, stagedPath);
            File.Move(sourcePath, stagedPath);
            stagedFiles.Add(new[] { sourcePath, stagedPath });
            stagedFileCount++;
            stagedBytes += length;
        }

        private static void VerifyDeviceGeneratedRequiredMetadataResources()
        {
            for (int i = 0; i < DeviceGeneratedRequiredMetadataAssetPaths.Length; i++)
            {
                string assetPath = DeviceGeneratedRequiredMetadataAssetPaths[i];
                string diskPath = Path.Combine(
                    GetProjectRoot(), assetPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(diskPath) || AssetDatabase.GetMainAssetTypeAtPath(assetPath) == null)
                    throw new InvalidOperationException(
                        "Required device-generated preparation metadata is missing: " + assetPath);

                string[] dependencies = AssetDatabase.GetDependencies(assetPath, true);
                for (int dependencyIndex = 0; dependencyIndex < dependencies.Length; dependencyIndex++)
                    if (IsDeviceGeneratedExcludedPayloadPath(dependencies[dependencyIndex]))
                        throw new InvalidOperationException(
                            "Required device-generated metadata directly references excluded PC payload " +
                            dependencies[dependencyIndex] + " from " + assetPath);
            }
        }

        private static bool IsDeviceGeneratedExcludedPayloadPath(string assetPath)
        {
            string normalizedPath = assetPath == null ? string.Empty : assetPath.Replace('\\', '/');
            for (int i = 0; i < DeviceGeneratedExcludedBuildReportPrefixes.Length; i++)
                if (normalizedPath.StartsWith(
                    DeviceGeneratedExcludedBuildReportPrefixes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static void VerifyDeviceGeneratedBuildInputsExcluded(string projectRoot)
        {
            for (int i = 0; i < DeviceGeneratedExcludedPayloadDirectoryPaths.Length; i++)
            {
                string relativePath = DeviceGeneratedExcludedPayloadDirectoryPaths[i];
                string sourcePath = Path.Combine(projectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(sourcePath) &&
                    Directory.GetFiles(sourcePath, "*", SearchOption.AllDirectories).Length != 0)
                {
                    throw new InvalidOperationException(
                        "PC-cooked resource files remain under an excluded device-generated payload directory: " +
                        relativePath);
                }
            }

            for (int i = 0; i < DeviceGeneratedExcludedPayloadAssetPaths.Length; i++)
            {
                string assetPath = Path.Combine(
                    projectRoot,
                    DeviceGeneratedExcludedPayloadAssetPaths[i].Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(assetPath) || File.Exists(assetPath + ".meta"))
                    throw new InvalidOperationException(
                        "PC-cooked Resource catalog remains during the device-generated build: " +
                        DeviceGeneratedExcludedPayloadAssetPaths[i]);
            }

            string actionRoot = Path.Combine(
                projectRoot, "Assets", "Resources", "PortableRuntimeV2", "RdbActionModels");
            if (Directory.GetFiles(actionRoot, "Array_*.asset*", SearchOption.TopDirectoryOnly).Length != 0 ||
                Directory.GetFiles(actionRoot, "Material_*.mat*", SearchOption.TopDirectoryOnly).Length != 0)
            {
                throw new InvalidOperationException(
                    "PC-cooked dungeon Action Array family assets remain during the device-generated build.");
            }

            VerifyDeviceGeneratedRequiredMetadataResources();
        }

        private static void VerifyRestoredDeviceGeneratedPcResources(
            int expectedFileCount,
            long expectedBytes)
        {
            VerifyDeviceGeneratedRequiredMetadataResources();

            int actualFileCount = 0;
            long actualBytes = 0;
            for (int i = 0; i < DeviceGeneratedExcludedPayloadDirectoryPaths.Length; i++)
            {
                string directoryPath = Path.Combine(
                    GetProjectRoot(),
                    DeviceGeneratedExcludedPayloadDirectoryPaths[i].Replace('/', Path.DirectorySeparatorChar));
                if (!Directory.Exists(directoryPath))
                    throw new InvalidOperationException(
                        "PC-cooked payload directory was not restored: " +
                        DeviceGeneratedExcludedPayloadDirectoryPaths[i]);
                AddFileTotals(
                    Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories),
                    ref actualFileCount,
                    ref actualBytes);
            }

            for (int i = 0; i < DeviceGeneratedExcludedPayloadAssetPaths.Length; i++)
                AddRestoredFileAndMetaTotals(
                    DeviceGeneratedExcludedPayloadAssetPaths[i], ref actualFileCount, ref actualBytes);

            string actionRoot = Path.Combine(
                GetProjectRoot(), "Assets", "Resources", "PortableRuntimeV2", "RdbActionModels");
            string[] actionArrays = Directory.GetFiles(actionRoot, "Array_*.asset", SearchOption.TopDirectoryOnly);
            string[] actionMaterials = Directory.GetFiles(actionRoot, "Material_*.mat", SearchOption.TopDirectoryOnly);
            if (actionArrays.Length == 0 || actionArrays.Length != actionMaterials.Length)
                throw new InvalidOperationException(
                    "Restored Action Array payload inventory is empty or its family counts no longer match.");
            for (int i = 0; i < actionArrays.Length; i++)
                AddRestoredFileAndMetaTotals(
                    MakeProjectRelativeAssetPath(GetProjectRoot(), actionArrays[i]),
                    ref actualFileCount,
                    ref actualBytes);
            for (int i = 0; i < actionMaterials.Length; i++)
                AddRestoredFileAndMetaTotals(
                    MakeProjectRelativeAssetPath(GetProjectRoot(), actionMaterials[i]),
                    ref actualFileCount,
                    ref actualBytes);

            if (actualFileCount != expectedFileCount || actualBytes != expectedBytes)
                throw new InvalidOperationException(
                    "Restored device-generated build payload inventory differs from its staged snapshot: " +
                    "expectedFiles=" + expectedFileCount + " actualFiles=" + actualFileCount +
                    " expectedBytes=" + expectedBytes + " actualBytes=" + actualBytes);
        }

        private static void AddRestoredFileAndMetaTotals(
            string relativeAssetPath,
            ref int fileCount,
            ref long bytes)
        {
            string assetPath = Path.Combine(
                GetProjectRoot(), relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string metaPath = assetPath + ".meta";
            if (!File.Exists(assetPath) || !File.Exists(metaPath))
                throw new InvalidOperationException(
                    "Restored PC-cooked asset or metadata is missing: " + relativeAssetPath);
            AddFileTotals(new[] { assetPath, metaPath }, ref fileCount, ref bytes);
        }

        private static void AddFileTotals(string[] filePaths, ref int fileCount, ref long bytes)
        {
            for (int i = 0; i < filePaths.Length; i++)
            {
                fileCount++;
                bytes += new FileInfo(filePaths[i]).Length;
            }
        }

        private static StagingTransactionManifest CreateCompactReleaseStagingManifest(
            BaselineState baseline,
            string projectRoot,
            string stagingRoot,
            string hybridStreamingDirectory,
            string[] expectedHybridFiles,
            string midResourcesDirectory,
            string[] midResourceFiles)
        {
            string fullProjectRoot = Path.GetFullPath(projectRoot);
            string fullStagingRoot = Path.GetFullPath(stagingRoot);
            var manifest = new StagingTransactionManifest
            {
                version = StagingManifestVersion,
                projectRoot = fullProjectRoot,
                stagingRoot = fullStagingRoot,
                transactionId = Path.GetFileName(fullStagingRoot),
                buildSettings = CreateStagingBuildSettings(baseline),
            };
            var entries = new System.Collections.Generic.List<StagingManifestEntry>();

            string stagedHybridRoot = Path.Combine(fullStagingRoot, "UniversalRmb");
            string[] hybridInventory = Directory.GetFiles(
                hybridStreamingDirectory, "*", SearchOption.TopDirectoryOnly);
            if (hybridInventory.Length != expectedHybridFiles.Length)
                throw new InvalidOperationException(
                    "Hybrid StreamingAssets inventory differs from the exact six-file exclusion plan: expected=" +
                    expectedHybridFiles.Length + " actual=" + hybridInventory.Length);

            for (int i = 0; i < expectedHybridFiles.Length; i++)
            {
                string sourcePath = Path.Combine(hybridStreamingDirectory, expectedHybridFiles[i]);
                string stagedPath = Path.Combine(stagedHybridRoot, expectedHybridFiles[i]);
                AddStagingFileEntry(entries, fullProjectRoot, fullStagingRoot, sourcePath, stagedPath);
            }

            string stagedMidRoot = Path.Combine(fullStagingRoot, "ExcludedUniversalRmbMid");
            for (int i = 0; i < midResourceFiles.Length; i++)
            {
                string sourcePath = Path.GetFullPath(midResourceFiles[i]);
                string relativePath = sourcePath.Substring(Path.GetFullPath(midResourcesDirectory).Length)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                AddStagingFileEntry(
                    entries,
                    fullProjectRoot,
                    fullStagingRoot,
                    sourcePath,
                    Path.Combine(stagedMidRoot, relativePath));
            }

            string stagedResourceRoot = Path.Combine(
                fullStagingRoot, "ExcludedDeviceGeneratedPcPayload");
            for (int i = 0; i < DeviceGeneratedExcludedPayloadDirectoryPaths.Length; i++)
            {
                string relativePath = DeviceGeneratedExcludedPayloadDirectoryPaths[i];
                string sourcePath = Path.Combine(
                    fullProjectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
                string stagedPath = Path.Combine(
                    stagedResourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
                AddStagingDirectoryEntry(entries, fullProjectRoot, fullStagingRoot, sourcePath, stagedPath);
            }

            for (int i = 0; i < DeviceGeneratedExcludedPayloadAssetPaths.Length; i++)
                AddStagingAssetAndMetaEntries(
                    entries, fullProjectRoot, fullStagingRoot, stagedResourceRoot,
                    DeviceGeneratedExcludedPayloadAssetPaths[i]);

            string actionRoot = Path.Combine(
                fullProjectRoot, "Assets", "Resources", "PortableRuntimeV2", "RdbActionModels");
            string[] actionArrays = Directory.GetFiles(
                actionRoot, "Array_*.asset", SearchOption.TopDirectoryOnly);
            string[] actionMaterials = Directory.GetFiles(
                actionRoot, "Material_*.mat", SearchOption.TopDirectoryOnly);
            Array.Sort(actionArrays, StringComparer.OrdinalIgnoreCase);
            Array.Sort(actionMaterials, StringComparer.OrdinalIgnoreCase);
            if (actionArrays.Length == 0 || actionArrays.Length != actionMaterials.Length)
                throw new InvalidOperationException(
                    "Action Array payload inventory is empty or its Array/material families do not match.");

            for (int i = 0; i < actionArrays.Length; i++)
                AddStagingAssetAndMetaEntries(
                    entries, fullProjectRoot, fullStagingRoot, stagedResourceRoot,
                    MakeProjectRelativeAssetPath(fullProjectRoot, actionArrays[i]));
            for (int i = 0; i < actionMaterials.Length; i++)
                AddStagingAssetAndMetaEntries(
                    entries, fullProjectRoot, fullStagingRoot, stagedResourceRoot,
                    MakeProjectRelativeAssetPath(fullProjectRoot, actionMaterials[i]));

            manifest.entries = entries.ToArray();
            ValidateStagingManifest(manifest, fullProjectRoot, fullStagingRoot);
            return manifest;
        }

        private static void AddStagingAssetAndMetaEntries(
            System.Collections.Generic.List<StagingManifestEntry> entries,
            string projectRoot,
            string stagingRoot,
            string stagedResourceRoot,
            string relativeAssetPath)
        {
            string sourceAssetPath = Path.Combine(
                projectRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            string stagedAssetPath = Path.Combine(
                stagedResourceRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            AddStagingFileEntry(entries, projectRoot, stagingRoot, sourceAssetPath, stagedAssetPath);
            AddStagingFileEntry(entries, projectRoot, stagingRoot, sourceAssetPath + ".meta", stagedAssetPath + ".meta");
        }

        private static void AddStagingFileEntry(
            System.Collections.Generic.List<StagingManifestEntry> entries,
            string projectRoot,
            string stagingRoot,
            string sourcePath,
            string stagedPath)
        {
            string fullSource = Path.GetFullPath(sourcePath);
            string fullStaged = Path.GetFullPath(stagedPath);
            if (!File.Exists(fullSource))
                throw new InvalidOperationException("Compact staging source file is missing: " + fullSource);
            ValidateStagingSourcePath(projectRoot, fullSource);
            ValidateStagingDestinationPath(stagingRoot, fullStaged);

            var files = new[] { fullSource };
            entries.Add(new StagingManifestEntry
            {
                isDirectory = false,
                sourcePath = fullSource,
                stagedPath = fullStaged,
                expectedFiles = 1,
                expectedBytes = new FileInfo(fullSource).Length,
                expectedFingerprint = ComputeFileInventoryFingerprint(
                    Path.GetDirectoryName(fullSource), files),
            });
        }

        private static void AddStagingDirectoryEntry(
            System.Collections.Generic.List<StagingManifestEntry> entries,
            string projectRoot,
            string stagingRoot,
            string sourcePath,
            string stagedPath)
        {
            string fullSource = Path.GetFullPath(sourcePath);
            string fullStaged = Path.GetFullPath(stagedPath);
            if (!Directory.Exists(fullSource))
                throw new InvalidOperationException("Compact staging source directory is missing: " + fullSource);
            ValidateStagingSourcePath(projectRoot, fullSource);
            ValidateStagingDestinationPath(stagingRoot, fullStaged);

            string[] files = Directory.GetFiles(fullSource, "*", SearchOption.AllDirectories);
            if (files.Length == 0)
                throw new InvalidOperationException("Compact staging source directory is empty: " + fullSource);
            int fileCount = 0;
            long bytes = 0L;
            AddFileTotals(files, ref fileCount, ref bytes);
            entries.Add(new StagingManifestEntry
            {
                isDirectory = true,
                sourcePath = fullSource,
                stagedPath = fullStaged,
                expectedFiles = fileCount,
                expectedBytes = bytes,
                expectedFingerprint = ComputeFileInventoryFingerprint(fullSource, files),
            });
            Debug.Log(
                "[PortableRuntimeV2CompactBuild] SOURCE_INVENTORY " +
                "path=" + MakeProjectRelativeAssetPath(projectRoot, fullSource) +
                " files=" + fileCount + " bytes=" + bytes +
                " pathLengthFingerprint=" + ComputeFileInventoryFingerprint(fullSource, files));
        }

        private static string ComputeFileInventoryFingerprint(string rootPath, string[] filePaths)
        {
            string fullRoot = Path.GetFullPath(rootPath).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var normalizedPaths = new string[filePaths.Length];
            for (int i = 0; i < filePaths.Length; i++)
            {
                string fullPath = Path.GetFullPath(filePaths[i]);
                if (!fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "Inventory path is outside its declared root: " + fullPath + " root=" + fullRoot);
                normalizedPaths[i] = fullPath.Substring(fullRoot.Length).Replace('\\', '/') + "\t" +
                    new FileInfo(fullPath).Length.ToString(CultureInfo.InvariantCulture);
            }
            Array.Sort(normalizedPaths, StringComparer.OrdinalIgnoreCase);

            var input = new StringBuilder();
            for (int i = 0; i < normalizedPaths.Length; i++)
                input.Append(normalizedPaths[i]).Append('\n');
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input.ToString()));
                var result = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    result.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
                return result.ToString();
            }
        }

        private static StagingBuildSettings CreateStagingBuildSettings(BaselineState baseline)
        {
            GraphicsDeviceType[] apis = baseline.AndroidGraphicsApis ?? new GraphicsDeviceType[0];
            string[] apiNames = new string[apis.Length];
            for (int i = 0; i < apis.Length; i++)
                apiNames[i] = apis[i].ToString();

            string[] shaderPaths = new string[baseline.AlwaysIncludedShaders.Length];
            for (int i = 0; i < baseline.AlwaysIncludedShaders.Length; i++)
                shaderPaths[i] = baseline.AlwaysIncludedShaders[i] == null
                    ? string.Empty
                    : AssetDatabase.GetAssetPath(baseline.AlwaysIncludedShaders[i]);

            return new StagingBuildSettings
            {
                activeBuildTarget = (int)baseline.ActiveBuildTarget,
                selectedBuildTargetGroup = (int)baseline.SelectedBuildTargetGroup,
                scriptingBackend = (int)baseline.ScriptingBackend,
                androidTargetArchitectures = (int)baseline.AndroidTargetArchitectures,
                development = baseline.Development,
                allowDebugging = baseline.AllowDebugging,
                connectProfiler = baseline.ConnectProfiler,
                buildWithDeepProfilingSupport = baseline.BuildWithDeepProfilingSupport,
                androidBuildType = (int)baseline.AndroidBuildType,
                buildAppBundle = baseline.BuildAppBundle,
                persistedDefines = baseline.PersistedDefines,
                useDefaultAndroidGraphicsApis = baseline.UseDefaultAndroidGraphicsApis,
                androidGraphicsApis = apiNames,
                alwaysIncludedShaderAssetPaths = shaderPaths,
            };
        }

        private static Shader ReadCurrentAlwaysIncludedShader(int index)
        {
            try
            {
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(
                    "ProjectSettings/GraphicsSettings.asset");
                if (assets == null || assets.Length == 0)
                    return null;
                SerializedObject serialized = new SerializedObject(assets[0]);
                SerializedProperty list = serialized.FindProperty("m_AlwaysIncludedShaders");
                if (list == null || index < 0 || index >= list.arraySize)
                    return null;
                return list.GetArrayElementAtIndex(index).objectReferenceValue as Shader;
            }
            catch
            {
                return null;
            }
        }

        private static BaselineState RestoreStagingBuildSettings(StagingBuildSettings settings)
        {
            if (settings == null)
                throw new InvalidOperationException("Interrupted compact build has no captured build settings.");

            string[] shaderPaths = settings.alwaysIncludedShaderAssetPaths ?? new string[0];
            Shader[] shaders = new Shader[shaderPaths.Length];
            for (int i = 0; i < shaderPaths.Length; i++)
            {
                if (string.IsNullOrEmpty(shaderPaths[i]))
                    continue;
                shaders[i] = AssetDatabase.LoadAssetAtPath<Shader>(shaderPaths[i]);
                if (shaders[i] == null)
                {
                    // Built-in shaders live in Resources/unity_builtin_extra and
                    // are not loadable by asset path. Keep the reference the
                    // project already holds for that slot instead of failing
                    // the whole staging restore.
                    shaders[i] = ReadCurrentAlwaysIncludedShader(i);
                    if (shaders[i] == null)
                        throw new InvalidOperationException(
                            "Captured always-included shader could not be restored: " + shaderPaths[i]);
                }
            }

            string[] apiNames = settings.androidGraphicsApis ?? new string[0];
            GraphicsDeviceType[] apis = new GraphicsDeviceType[apiNames.Length];
            for (int i = 0; i < apiNames.Length; i++)
                apis[i] = (GraphicsDeviceType)Enum.Parse(typeof(GraphicsDeviceType), apiNames[i]);

            return new BaselineState
            {
                ActiveBuildTarget = (BuildTarget)settings.activeBuildTarget,
                SelectedBuildTargetGroup = (BuildTargetGroup)settings.selectedBuildTargetGroup,
                ScriptingBackend = (ScriptingImplementation)settings.scriptingBackend,
                AndroidTargetArchitectures = (AndroidArchitecture)settings.androidTargetArchitectures,
                Development = settings.development,
                AllowDebugging = settings.allowDebugging,
                ConnectProfiler = settings.connectProfiler,
                BuildWithDeepProfilingSupport = settings.buildWithDeepProfilingSupport,
                AndroidBuildType = (AndroidBuildType)settings.androidBuildType,
                BuildAppBundle = settings.buildAppBundle,
                PersistedDefines = settings.persistedDefines,
                UseDefaultAndroidGraphicsApis = settings.useDefaultAndroidGraphicsApis,
                AndroidGraphicsApis = apis,
                AlwaysIncludedShaders = shaders,
            };
        }

        private static void WriteStagingTransactionManifest(
            string manifestPath,
            StagingTransactionManifest manifest)
        {
            string temporaryPath = manifestPath + ".tmp";
            if (File.Exists(temporaryPath))
                throw new InvalidOperationException(
                    "A staging manifest temporary file already exists: " + temporaryPath);
            string json = JsonUtility.ToJson(manifest, true);
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
            using (FileStream stream = new FileStream(
                temporaryPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                stream.Flush(true);

            if (File.Exists(manifestPath))
                File.Replace(temporaryPath, manifestPath, null);
            else
                File.Move(temporaryPath, manifestPath);
        }

        private static void EnsureStagingManifestEntry(
            StagingTransactionManifest manifest,
            bool isDirectory,
            string sourcePath,
            string stagedPath)
        {
            if (manifest == null)
                return;

            string fullSource = Path.GetFullPath(sourcePath);
            string fullStaged = Path.GetFullPath(stagedPath);
            for (int i = 0; i < manifest.entries.Length; i++)
            {
                StagingManifestEntry entry = manifest.entries[i];
                if (entry.isDirectory == isDirectory &&
                    AssetPathsEqual(entry.sourcePath, fullSource) &&
                    AssetPathsEqual(entry.stagedPath, fullStaged))
                {
                    VerifyStagingManifestEntrySource(entry);
                    return;
                }
            }

            throw new InvalidOperationException(
                "A staged build input was not recorded in the recoverable transaction manifest: " + fullSource);
        }

        private static void VerifyStagingManifestEntrySource(StagingManifestEntry entry)
        {
            if (entry.isDirectory)
            {
                if (!Directory.Exists(entry.sourcePath))
                    throw new InvalidOperationException("Planned source directory disappeared: " + entry.sourcePath);
                string[] files = Directory.GetFiles(entry.sourcePath, "*", SearchOption.AllDirectories);
                VerifyInventory(entry.sourcePath, files, entry.expectedFiles,
                    entry.expectedBytes, entry.expectedFingerprint, "planned directory");
            }
            else
            {
                if (!File.Exists(entry.sourcePath))
                    throw new InvalidOperationException("Planned source file disappeared: " + entry.sourcePath);
                VerifyInventory(Path.GetDirectoryName(entry.sourcePath), new[] { entry.sourcePath },
                    entry.expectedFiles, entry.expectedBytes, entry.expectedFingerprint, "planned file");
            }
        }

        private static void VerifyInventory(
            string rootPath,
            string[] filePaths,
            int expectedFiles,
            long expectedBytes,
            string expectedFingerprint,
            string description)
        {
            int actualFiles = 0;
            long actualBytes = 0L;
            AddFileTotals(filePaths, ref actualFiles, ref actualBytes);
            string fingerprint = ComputeFileInventoryFingerprint(rootPath, filePaths);
            if (actualFiles != expectedFiles || actualBytes != expectedBytes ||
                !string.Equals(fingerprint, expectedFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Staging inventory changed for " + description + ": expectedFiles=" + expectedFiles +
                    " actualFiles=" + actualFiles + " expectedBytes=" + expectedBytes +
                    " actualBytes=" + actualBytes + " expectedFingerprint=" + expectedFingerprint +
                    " actualFingerprint=" + fingerprint);
            }
        }

        private static void ValidateStagingManifest(
            StagingTransactionManifest manifest,
            string projectRoot,
            string stagingRoot)
        {
            if (manifest == null || manifest.version != StagingManifestVersion ||
                !AssetPathsEqual(manifest.projectRoot, projectRoot) ||
                !AssetPathsEqual(manifest.stagingRoot, stagingRoot) ||
                string.IsNullOrEmpty(manifest.transactionId) ||
                manifest.entries == null || manifest.entries.Length == 0)
                throw new InvalidOperationException("Compact staging transaction manifest is invalid.");

            var sources = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var staged = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < manifest.entries.Length; i++)
            {
                StagingManifestEntry entry = manifest.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.sourcePath) ||
                    string.IsNullOrEmpty(entry.stagedPath) || entry.expectedFiles <= 0 ||
                    entry.expectedBytes < 0 || string.IsNullOrEmpty(entry.expectedFingerprint))
                    throw new InvalidOperationException("Compact staging manifest contains an invalid entry.");

                string fullSource = Path.GetFullPath(entry.sourcePath);
                string fullStaged = Path.GetFullPath(entry.stagedPath);
                ValidateStagingSourcePath(projectRoot, fullSource);
                ValidateStagingDestinationPath(stagingRoot, fullStaged);
                if (!AssetPathsEqual(fullSource, entry.sourcePath) || !AssetPathsEqual(fullStaged, entry.stagedPath))
                    throw new InvalidOperationException("Compact staging manifest paths are not canonical.");
                if (!sources.Add(fullSource) || !staged.Add(fullStaged))
                    throw new InvalidOperationException("Compact staging manifest contains duplicate paths.");
            }
        }

        private static void ValidateStagingSourcePath(string projectRoot, string sourcePath)
        {
            string fullProjectRoot = Path.GetFullPath(projectRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullSource = Path.GetFullPath(sourcePath);
            if (!fullSource.StartsWith(fullProjectRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Staging source is outside the project: " + fullSource);

            string relative = fullSource.Substring(fullProjectRoot.Length).Replace('\\', '/');
            if (!relative.StartsWith("Assets/Resources/PortableRuntimeV2/", StringComparison.OrdinalIgnoreCase) &&
                !relative.StartsWith("Assets/StreamingAssets/PortableRuntimeV2/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Staging source is outside the approved V2 resource roots: " + relative);
        }

        private static void ValidateStagingDestinationPath(string stagingRoot, string stagedPath)
        {
            string fullStagingRoot = Path.GetFullPath(stagingRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullStaged = Path.GetFullPath(stagedPath);
            if (!fullStaged.StartsWith(fullStagingRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Staging destination is outside its transaction root: " + fullStaged);
        }

        private static void RecoverInterruptedStagingTransactionsOnLoad()
        {
            if (invocationConsumed || compactReleaseBuildQueued || EditorApplication.isPlaying ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
                return;

            try
            {
                RecoverExistingStagingTransactions(GetProjectRoot());
            }
            catch (Exception exception)
            {
                Debug.LogError("[PortableRuntimeV2CompactBuild] STAGING_RECOVERY_FAILED " + exception);
            }
        }

        private static void RecoverExistingStagingTransactions(string projectRoot)
        {
            string stagingParent = Path.GetFullPath(Path.Combine(
                projectRoot, "Library", "PortableRuntimeV2"));
            if (!Directory.Exists(stagingParent))
                return;

            string[] roots = Directory.GetDirectories(stagingParent, "*", SearchOption.TopDirectoryOnly);
            Array.Sort(roots, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < roots.Length; i++)
            {
                string root = Path.GetFullPath(roots[i]);
                string name = Path.GetFileName(root);
                if (!name.StartsWith(CompactReleaseStagingPrefix, StringComparison.OrdinalIgnoreCase) &&
                    !name.StartsWith("FarOnlyDiagnosticStaging_", StringComparison.OrdinalIgnoreCase))
                    continue;

                EnsureStageRootIsSafe(stagingParent, root);
                string manifestPath = Path.Combine(root, StagingManifestFileName);
                if (File.Exists(manifestPath))
                {
                    RecoverManifestStagingTransaction(projectRoot, root, manifestPath);
                    continue;
                }

                string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                string temporaryManifest = manifestPath + ".tmp";
                if (files.Length == 1 && AssetPathsEqual(files[0], temporaryManifest))
                {
                    File.Delete(temporaryManifest);
                    files = new string[0];
                }

                if (files.Length == 0)
                {
                    DeleteEmptyStagingRoot(stagingParent, root);
                    continue;
                }

                if (name.StartsWith("FarOnlyDiagnosticStaging_", StringComparison.OrdinalIgnoreCase))
                {
                    RecoverLegacyFarOnlyStagingTransaction(projectRoot, stagingParent, root, files);
                    continue;
                }

                throw new InvalidOperationException(
                    "Compact staging files exist without their recovery manifest; no source was moved: " +
                    string.Join("; ", files));
            }
        }

        private static void RecoverManifestStagingTransaction(
            string projectRoot,
            string stagingRoot,
            string manifestPath)
        {
            StagingTransactionManifest manifest = JsonUtility.FromJson<StagingTransactionManifest>(
                File.ReadAllText(manifestPath));
            ValidateStagingManifest(manifest, Path.GetFullPath(projectRoot), Path.GetFullPath(stagingRoot));

            for (int i = manifest.entries.Length - 1; i >= 0; i--)
                RestoreStagingManifestEntry(manifest.entries[i]);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            VerifyStagingManifestRestored(manifest);
            VerifyDeviceGeneratedRequiredMetadataResources();

            BaselineState baseline = RestoreStagingBuildSettings(manifest.buildSettings);
            RestoreBaseline(baseline);
            VerifyRestoredBaseline(baseline);
            DeleteStagingRoot(stagingRoot, manifestPath);
            Debug.Log(
                "[PortableRuntimeV2CompactBuild] RECOVERED_INTERRUPTED_TRANSACTION " +
                "transaction=" + manifest.transactionId + " entries=" + manifest.entries.Length +
                " settingsRestored=true");
        }

        private static void RestoreStagingManifestEntry(StagingManifestEntry entry)
        {
            bool sourceExists = entry.isDirectory
                ? Directory.Exists(entry.sourcePath)
                : File.Exists(entry.sourcePath);
            bool stagedExists = entry.isDirectory
                ? Directory.Exists(entry.stagedPath)
                : File.Exists(entry.stagedPath);

            if (entry.isDirectory)
            {
                if (stagedExists)
                {
                    if (sourceExists)
                        RestoreStagedDirectoryContents(entry.stagedPath, entry.sourcePath);
                    else
                    {
                        string parent = Path.GetDirectoryName(entry.sourcePath);
                        if (!string.IsNullOrEmpty(parent))
                            Directory.CreateDirectory(parent);
                        Directory.Move(entry.stagedPath, entry.sourcePath);
                    }
                }
                else if (!sourceExists)
                    throw new InvalidOperationException(
                        "Both source and staged directory are missing during recovery: " + entry.sourcePath);
            }
            else
            {
                if (sourceExists && stagedExists)
                    throw new InvalidOperationException(
                        "Source path is occupied while its staged file still exists; refusing to overwrite: " +
                        entry.sourcePath);
                if (!sourceExists && !stagedExists)
                    throw new InvalidOperationException(
                        "Both source and staged file are missing during recovery: " + entry.sourcePath);
                if (stagedExists)
                {
                    if (new FileInfo(entry.stagedPath).Length != entry.expectedBytes)
                        throw new InvalidOperationException(
                            "Staged source size changed; refusing recovery: " + entry.stagedPath);
                    string parent = Path.GetDirectoryName(entry.sourcePath);
                    if (!string.IsNullOrEmpty(parent))
                        Directory.CreateDirectory(parent);
                    File.Move(entry.stagedPath, entry.sourcePath);
                }
            }
        }

        private static void VerifyStagingManifestRestored(StagingTransactionManifest manifest)
        {
            for (int i = 0; i < manifest.entries.Length; i++)
            {
                StagingManifestEntry entry = manifest.entries[i];
                if (entry.isDirectory)
                {
                    if (!Directory.Exists(entry.sourcePath))
                        throw new InvalidOperationException(
                            "Restored staging source directory is missing: " + entry.sourcePath);
                    VerifyInventory(entry.sourcePath,
                        Directory.GetFiles(entry.sourcePath, "*", SearchOption.AllDirectories),
                        entry.expectedFiles, entry.expectedBytes, entry.expectedFingerprint,
                        "restored directory");
                }
                else
                {
                    if (!File.Exists(entry.sourcePath))
                        throw new InvalidOperationException(
                            "Restored staging source file is missing: " + entry.sourcePath);
                    VerifyInventory(Path.GetDirectoryName(entry.sourcePath), new[] { entry.sourcePath },
                        entry.expectedFiles, entry.expectedBytes, entry.expectedFingerprint,
                        "restored file");
                }
            }
        }

        private static void RecoverLegacyFarOnlyStagingTransaction(
            string projectRoot,
            string stagingParent,
            string stagingRoot,
            string[] stagedFiles)
        {
            var restorePairs = new System.Collections.Generic.List<string[]>();
            for (int i = 0; i < stagedFiles.Length; i++)
            {
                string sourcePath = MapLegacyStagedFileToSource(projectRoot, stagingRoot, stagedFiles[i]);
                if (File.Exists(sourcePath) || Directory.Exists(sourcePath))
                    throw new InvalidOperationException(
                        "Legacy staged source path is occupied; refusing to overwrite: " + sourcePath);
                restorePairs.Add(new[] { sourcePath, stagedFiles[i] });
            }

            for (int i = 0; i < restorePairs.Count; i++)
            {
                string sourcePath = restorePairs[i][0];
                string stagedPath = restorePairs[i][1];
                string parent = Path.GetDirectoryName(sourcePath);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);
                File.Move(stagedPath, sourcePath);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            VerifyDeviceGeneratedRequiredMetadataResources();
            DeleteStagingRoot(stagingRoot, null);
            Debug.Log(
                "[PortableRuntimeV2CompactBuild] RECOVERED_LEGACY_STAGING " +
                "transaction=" + Path.GetFileName(stagingRoot) + " files=" + restorePairs.Count +
                " settingsSnapshotAvailable=false");
        }

        private static string MapLegacyStagedFileToSource(
            string projectRoot,
            string stagingRoot,
            string stagedPath)
        {
            string fullRoot = Path.GetFullPath(stagingRoot).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullStaged = Path.GetFullPath(stagedPath);
            if (!fullStaged.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Legacy staged file is outside its transaction: " + fullStaged);

            string relative = fullStaged.Substring(fullRoot.Length);
            string[] mappings =
            {
                "UniversalRmb" + Path.DirectorySeparatorChar,
                "ExcludedUniversalRmbMid" + Path.DirectorySeparatorChar,
                "UnreferencedFarMeshes" + Path.DirectorySeparatorChar,
                "ExcludedDeviceGeneratedPcPayload" + Path.DirectorySeparatorChar,
            };
            for (int i = 0; i < mappings.Length; i++)
            {
                if (!relative.StartsWith(mappings[i], StringComparison.OrdinalIgnoreCase))
                    continue;

                string remainder = relative.Substring(mappings[i].Length);
                string sourceRoot;
                if (i == 0)
                    sourceRoot = Path.Combine(projectRoot, "Assets", "StreamingAssets", "PortableRuntimeV2", "UniversalRmb");
                else if (i == 1)
                    sourceRoot = Path.Combine(projectRoot, "Assets", "Resources", "PortableRuntimeV2", "UniversalRmbMid");
                else if (i == 2)
                    sourceRoot = Path.Combine(projectRoot, "Assets", "Resources", "PortableRuntimeV2", "UniversalRmbFar");
                else
                    sourceRoot = projectRoot;

                string sourcePath = Path.GetFullPath(Path.Combine(sourceRoot, remainder));
                ValidateStagingSourcePath(projectRoot, sourcePath);
                return sourcePath;
            }

            throw new InvalidOperationException(
                "Legacy staging file does not match a recognized FAR-only exclusion path: " + fullStaged);
        }

        private static void EnsureStageRootIsSafe(string stagingParent, string stagingRoot)
        {
            string parent = Path.GetFullPath(stagingParent).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string root = Path.GetFullPath(stagingRoot);
            if (!root.StartsWith(parent, StringComparison.OrdinalIgnoreCase) ||
                (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Staging recovery root is unsafe: " + root);

            foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException(
                        "Staging recovery refuses reparse-point directories: " + directory);
        }

        private static void DeleteEmptyStagingRoot(string stagingParent, string stagingRoot)
        {
            EnsureStageRootIsSafe(stagingParent, stagingRoot);
            if (Directory.GetFiles(stagingRoot, "*", SearchOption.AllDirectories).Length != 0)
                throw new InvalidOperationException("Refusing to remove a staging root that still contains files.");
            Directory.Delete(stagingRoot, true);
            Debug.Log(
                "[PortableRuntimeV2CompactBuild] REMOVED_EMPTY_LEGACY_STAGING_ROOT " +
                Path.GetFileName(stagingRoot));
        }

        private static void DeleteStagingRoot(string stagingRoot, string manifestPath)
        {
            string stagingParent = Path.Combine(GetProjectRoot(), "Library", "PortableRuntimeV2");
            EnsureStageRootIsSafe(stagingParent, stagingRoot);
            string[] files = Directory.GetFiles(stagingRoot, "*", SearchOption.AllDirectories);
            string temporaryManifest = manifestPath == null ? null : manifestPath + ".tmp";
            for (int i = 0; i < files.Length; i++)
                if ((manifestPath == null || !AssetPathsEqual(files[i], manifestPath)) &&
                    (temporaryManifest == null || !AssetPathsEqual(files[i], temporaryManifest)))
                    throw new InvalidOperationException(
                        "Refusing to remove a staging transaction with unowned files: " + files[i]);

            if (!string.IsNullOrEmpty(manifestPath) && File.Exists(manifestPath))
                File.Delete(manifestPath);
            if (!string.IsNullOrEmpty(temporaryManifest) && File.Exists(temporaryManifest))
                File.Delete(temporaryManifest);
            if (Directory.GetFiles(stagingRoot, "*", SearchOption.AllDirectories).Length != 0)
                throw new InvalidOperationException("Staging transaction files remain after manifest cleanup.");
            Directory.Delete(stagingRoot, true);
        }

        private static void RestoreStagedDirectoryContents(string stagedPath, string destinationPath)
        {
            if (!Directory.Exists(stagedPath) || !Directory.Exists(destinationPath))
                throw new InvalidOperationException(
                    "Both staged and recreated destination directories must exist during restore.");

            string[] stagedFiles = Directory.GetFiles(stagedPath, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < stagedFiles.Length; i++)
            {
                string destinationFile = Path.Combine(destinationPath, Path.GetFileName(stagedFiles[i]));
                if (File.Exists(destinationFile) || Directory.Exists(destinationFile))
                    throw new InvalidOperationException(
                        "Cannot restore staged device-generated file because its path is occupied: " +
                        destinationFile);
                File.Move(stagedFiles[i], destinationFile);
            }

            string[] stagedDirectories = Directory.GetDirectories(stagedPath, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < stagedDirectories.Length; i++)
            {
                string destinationDirectory = Path.Combine(
                    destinationPath, Path.GetFileName(stagedDirectories[i]));
                if (File.Exists(destinationDirectory))
                    throw new InvalidOperationException(
                        "Cannot restore staged device-generated directory because a file occupies its path: " +
                        destinationDirectory);
                if (Directory.Exists(destinationDirectory))
                    RestoreStagedDirectoryContents(stagedDirectories[i], destinationDirectory);
                else
                    Directory.Move(stagedDirectories[i], destinationDirectory);
            }
        }

        private static void VerifyDeviceGeneratedDiagnosticBuildReport(
            BuildReport report,
            string[] shaderAssetPaths)
        {
            if (report == null)
                throw new InvalidOperationException("Device-generated BuildReport is null.");
            if (report.summary.platform != BuildTarget.Android ||
                report.summary.platformGroup != BuildTargetGroup.Android)
            {
                throw new InvalidOperationException(
                    "Device-generated BuildReport target mismatch: " + report.summary.platform + "/" +
                    report.summary.platformGroup + ".");
            }
            if ((report.summary.options & BuildOptions.Development) == BuildOptions.Development)
                throw new InvalidOperationException(
                    "Device-generated diagnostic APK must be a non-development Release build.");

            if (HasUnenumeratedScriptOnlyPlayerData(report))
            {
                Debug.LogWarning("[PortableRuntimeV2CompactBuild] CONTENT_REQUIRES_ARCHIVE_VERIFICATION " +
                    "script-only build reused player data; packedAssets is empty, so metadata/shader inclusion " +
                    "and cooked-payload exclusion are not established by this report. output=" + report.summary.outputPath);
                return;
            }

            for (int i = 0; i < DeviceGeneratedRequiredMetadataAssetPaths.Length; i++)
                if (!BuildReportContainsPackedAssetSourcePath(report, DeviceGeneratedRequiredMetadataAssetPaths[i]))
                    throw new InvalidOperationException(
                        "Device-generated BuildReport omitted preparation metadata: " +
                        DeviceGeneratedRequiredMetadataAssetPaths[i]);

            for (int i = 0; i < shaderAssetPaths.Length; i++)
                if (!BuildReportContainsPackedAssetSourcePath(report, shaderAssetPaths[i]))
                    throw new InvalidOperationException(
                        "Device-generated BuildReport omitted accepted production shader: " + shaderAssetPaths[i]);

            string[] excludedPrefixes = new string[DeviceGeneratedExcludedBuildReportPrefixes.Length + 2];
            Array.Copy(
                DeviceGeneratedExcludedBuildReportPrefixes,
                excludedPrefixes,
                DeviceGeneratedExcludedBuildReportPrefixes.Length);
            excludedPrefixes[excludedPrefixes.Length - 2] =
                "Assets/Resources/PortableRuntimeV2/UniversalRmbMid/";
            excludedPrefixes[excludedPrefixes.Length - 1] =
                "Assets/StreamingAssets/PortableRuntimeV2/UniversalRmb/";
            for (int i = 0; i < excludedPrefixes.Length; i++)
                if (BuildReportContainsPackedAssetSourcePathPrefix(report, excludedPrefixes[i]))
                    throw new InvalidOperationException(
                        "Device-generated BuildReport contains PC-cooked payload under " + excludedPrefixes[i]);

            Debug.Log(
                "[PortableRuntimeV2FarOnlyBuild] DEVICE_GENERATED_CONTENT_VALIDATED=true " +
                "backend=IL2CPP platform=Android requiredMetadata=" +
                DeviceGeneratedRequiredMetadataAssetPaths.Length +
                " excludedPcCookedPrefixes=" + excludedPrefixes.Length +
                " nearMidHybridResourcesExcluded=true output=" + report.summary.outputPath);
        }

        private static string MakeProjectRelativeAssetPath(string projectRoot, string absolutePath)
        {
            string prefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (!absolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected a project asset path, got: " + absolutePath);
            return absolutePath.Substring(prefix.Length).Replace(Path.DirectorySeparatorChar, '/');
        }

        private static string GetUniqueFarOnlyDiagnosticOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = FarOnlyDiagnosticOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        private static string GetUniqueFarTierActivationDiagnosticOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = FarTierActivationDiagnosticOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        private static string GetUniqueFarRuntimeCookerPocDiagnosticOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = FarRuntimeCookerPocDiagnosticOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        private static string GetUniqueArrayRuntimeActivationDiagnosticOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = ArrayRuntimeActivationDiagnosticOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        private static string GetUniqueArraySourceSelectorDiagnosticOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = ArraySourceSelectorDiagnosticOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        private static string GetUniqueCompactReleaseOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            for (int sequence = 0; ; sequence++)
            {
                string suffix = sequence == 0 ? string.Empty : "_" + sequence.ToString(CultureInfo.InvariantCulture);
                string relativePath = CompactReleaseOutputPrefix + timestamp + suffix + ".apk";
                if (!File.Exists(GetOutputPath(relativePath)))
                    return relativePath;
            }
        }

        [MenuItem("Portable Runtime V2/Qualification/Build RK3326 Hybrid Nature + Distance-Tier Release Android ARM64")]
        private static void BuildRK3326HybridNatureDistanceTiersReleasePlayer()
        {
            InvokeBuild(
                RK3326HybridNatureDistanceTiersOutputRelativePath,
                CleanExtraScriptingDefines,
                "RK3326 hybrid nature + distance-tier release candidate",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(VisibilityDiagnosticReleaseMenuPath)]
        private static void BuildVisibilityDiagnosticReleasePlayer()
        {
            InvokeBuild(
                VisibilityDiagnosticReleaseOutputRelativePath,
                VisibilityDiagnosticExtraScriptingDefines,
                "RK3326 hybrid nature + distance tiers visibility diagnostic release-equivalent",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(VisibilitySnapshotOnlyDiagnosticReleaseMenuPath)]
        private static void BuildVisibilitySnapshotOnlyDiagnosticReleasePlayer()
        {
            InvokeBuild(
                VisibilitySnapshotOnlyDiagnosticReleaseOutputRelativePath,
                VisibilitySnapshotOnlyDiagnosticExtraScriptingDefines,
                "RK3326 hybrid nature + distance tiers visibility snapshot-only diagnostic release-equivalent",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }

        [MenuItem(DevicePauseDiagnosticReleaseMenuPath)]
        private static void BuildCurrentBestDevicePauseDiagnosticReleasePlayer()
        {
            string outputRelativePath =
                "Builds/RuntimeV2_CurrentBest_DevicePauseDiagnostic_Release_ARM64_" +
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) +
                ".apk";

            InvokeBuild(
                outputRelativePath,
                DevicePauseDiagnosticExtraScriptingDefines,
                "current-best device pause differential diagnostic release",
                GetDevicePauseDiagnosticShaderAssetPaths(),
                new[] { GraphicsDeviceType.OpenGLES3 });
        }

        [MenuItem(DiagnosticToolboxReleaseMenuPath)]
        private static void BuildGenericDiagnosticToolboxReleasePlayer()
        {
            string outputRelativePath =
                "Builds/RuntimeV2_DiagnosticToolbox_Release_ARM64_" +
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) +
                ".apk";

            InvokeBuild(
                outputRelativePath,
                DiagnosticToolboxExtraScriptingDefines,
                "generic save-independent diagnostic toolbox release",
                GetDevicePauseDiagnosticShaderAssetPaths(),
                new[] { GraphicsDeviceType.OpenGLES3 });
        }

        public static string[] GetCleanExtraScriptingDefines()
        {
            return (string[])CleanExtraScriptingDefines.Clone();
        }

        public static string[] GetFreezeIsolationExtraScriptingDefines()
        {
            return (string[])FreezeIsolationExtraScriptingDefines.Clone();
        }

        public static string[] GetFreezeIsolationCleanRuntimeExtraScriptingDefines()
        {
            return (string[])FreezeIsolationCleanRuntimeExtraScriptingDefines.Clone();
        }

        public static string[] GetTerrainSolidAlbedoReleaseEquivalentExtraScriptingDefines()
        {
            return (string[])TerrainSolidAlbedoExtraScriptingDefines.Clone();
        }

        public static string[] GetRK3326ProductionShaderAssetPaths()
        {
            return (string[])RK3326ProductionShaderAssetPaths.Clone();
        }

        public static string GetUniqueRK3326ProductionOutputRelativePath()
        {
            string timestamp = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmss_fff",
                CultureInfo.InvariantCulture);
            string outputRelativePath;
            do
            {
                int sequence = rk3326ProductionOutputSequence++;
                string suffix = sequence == 0
                    ? string.Empty
                    : "_" + sequence.ToString("D2", CultureInfo.InvariantCulture);
                outputRelativePath = RK3326ProductionOutputPrefix + timestamp + suffix + ".apk";
            }
            while (File.Exists(GetOutputPath(outputRelativePath)) ||
                   Directory.Exists(GetOutputPath(outputRelativePath)));

            return outputRelativePath;
        }

        public static string[] GetVisibilityDiagnosticExtraScriptingDefines()
        {
            return (string[])VisibilityDiagnosticExtraScriptingDefines.Clone();
        }

        public static string[] GetVisibilitySnapshotOnlyDiagnosticExtraScriptingDefines()
        {
            return (string[])VisibilitySnapshotOnlyDiagnosticExtraScriptingDefines.Clone();
        }

        public static string[] GetDevicePauseDiagnosticExtraScriptingDefines()
        {
            return (string[])DevicePauseDiagnosticExtraScriptingDefines.Clone();
        }

        public static string[] GetDiagnosticToolboxExtraScriptingDefines()
        {
            return (string[])DiagnosticToolboxExtraScriptingDefines.Clone();
        }

        public static string[] GetDungeonBlockCullingDiagnosticExtraScriptingDefines()
        {
            return (string[])DungeonBlockCullingDiagnosticExtraScriptingDefines.Clone();
        }

        public static string[] GetDevicePauseDiagnosticShaderAssetPaths()
        {
            if (Array.IndexOf(RK3326ProductionShaderAssetPaths, RdbActionArrayShaderAssetPath) >= 0)
                return (string[])RK3326ProductionShaderAssetPaths.Clone();

            string[] shaderAssetPaths = new string[RK3326ProductionShaderAssetPaths.Length + 1];
            Array.Copy(
                RK3326ProductionShaderAssetPaths,
                shaderAssetPaths,
                RK3326ProductionShaderAssetPaths.Length);
            shaderAssetPaths[shaderAssetPaths.Length - 1] = RdbActionArrayShaderAssetPath;
            return shaderAssetPaths;
        }

        public static string[] GetAlwaysIncludedShaderAssetPaths()
        {
            Shader[] shaders = ReadAlwaysIncludedShaders();
            string[] paths = new string[shaders.Length];
            for (int i = 0; i < shaders.Length; i++)
                paths[i] = shaders[i] == null ? string.Empty : AssetDatabase.GetAssetPath(shaders[i]);

            return paths;
        }

        public static bool BuildReportContainsPackedAssetSourcePath(
            BuildReport report,
            string expectedAssetPath)
        {
            if (report == null || string.IsNullOrEmpty(expectedAssetPath))
                return false;

            PackedAssets[] packedAssets = report.packedAssets;
            if (packedAssets == null)
                return false;

            for (int i = 0; i < packedAssets.Length; i++)
            {
                PackedAssetInfo[] contents = packedAssets[i].contents;
                if (contents == null)
                    continue;

                for (int j = 0; j < contents.Length; j++)
                {
                    if (AssetPathsEqual(contents[j].sourceAssetPath, expectedAssetPath))
                        return true;
                }
            }

            return false;
        }

        public static bool BuildReportContainsPackedAssetSourcePathPrefix(
            BuildReport report,
            string expectedAssetPathPrefix)
        {
            if (report == null || string.IsNullOrEmpty(expectedAssetPathPrefix))
                return false;

            string normalizedPrefix = expectedAssetPathPrefix.Replace('\\', '/');
            PackedAssets[] packedAssets = report.packedAssets;
            if (packedAssets == null)
                return false;

            for (int i = 0; i < packedAssets.Length; i++)
            {
                PackedAssetInfo[] contents = packedAssets[i].contents;
                if (contents == null)
                    continue;

                for (int j = 0; j < contents.Length; j++)
                {
                    string sourcePath = contents[j].sourceAssetPath;
                    if (!string.IsNullOrEmpty(sourcePath) &&
                        sourcePath.Replace('\\', '/').StartsWith(
                            normalizedPrefix, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        private static void InvokeBuild(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel,
            bool includeTerrainSolidAlbedoShader = false)
        {
            string[] shaderAssetPaths = includeTerrainSolidAlbedoShader
                ? new[] { TerrainSolidAlbedoShaderAssetPath }
                : new string[0];
            InvokeBuild(outputRelativePath, extraScriptingDefines, buildLabel, shaderAssetPaths);
        }

        private static void InvokeBuild(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel,
            string[] shaderAssetPaths)
        {
            InvokeBuild(
                outputRelativePath,
                extraScriptingDefines,
                buildLabel,
                shaderAssetPaths,
                null);
        }

        private static void InvokeBuild(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel,
            string[] shaderAssetPaths,
            GraphicsDeviceType[] explicitGraphicsApis)
        {
            if (invocationConsumed)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            invocationConsumed = true;

            try
            {
                ExecuteBuildTransaction(
                    outputRelativePath,
                    extraScriptingDefines,
                    buildLabel,
                    shaderAssetPaths,
                    explicitGraphicsApis);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[PortableRuntimeV2AtomicBuild] FAILED buildLabel=" + buildLabel + " " + exception);
            }
        }

        private static void InvokeArraySourceSelectorDiagnosticBuild()
        {
            arraySourceSelectorBuildQueued = false;
            if (invocationConsumed)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            invocationConsumed = true;
            string outputRelativePath = GetUniqueArraySourceSelectorDiagnosticOutputRelativePath();
            string buildLabel = "R36S CombinedModels Array source selector diagnostic: STOCK / PC_COOKED / DEVICE_CACHE";
            try
            {
                VerifyArraySourceSelectorBuildInputs();
                ExecuteBuildTransaction(
                    outputRelativePath,
                    ArraySourceSelectorDiagnosticExtraScriptingDefines,
                    buildLabel,
                    (string[])RK3326ProductionShaderAssetPaths.Clone(),
                    new[] { GraphicsDeviceType.OpenGLES3 },
                    true,
                    VerifyArraySourceSelectorDiagnosticBuildReport);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[PortableRuntimeV2ArraySourceSelectorBuild] FAILED buildLabel=" + buildLabel + " " + exception);
            }
        }

        private static void VerifyArraySourceSelectorBuildInputs()
        {
            string projectRoot = GetProjectRoot();
            string resourcesRoot = Path.Combine(projectRoot, "Assets", "Resources", "PortableRuntimeV2", "CombinedModels");
            string pcCatalog = Path.Combine(resourcesRoot, "CombinedModelsAtlasCatalog.asset");
            string metadataCatalog = Path.Combine(resourcesRoot, "CombinedModelsAtlasMetadataCatalog.asset");
            string pagesDirectory = Path.Combine(resourcesRoot, "Pages");
            string materialsDirectory = Path.Combine(resourcesRoot, "Materials");
            if (!File.Exists(pcCatalog) || !File.Exists(metadataCatalog))
                throw new InvalidOperationException(
                    "Both the packaged PC-cooked catalog and metadata-only device catalog are required.");

            string[] pageAssets = Directory.Exists(pagesDirectory)
                ? Directory.GetFiles(pagesDirectory, "*.asset", SearchOption.TopDirectoryOnly)
                : new string[0];
            string[] materialAssets = Directory.Exists(materialsDirectory)
                ? Directory.GetFiles(materialsDirectory, "*.mat", SearchOption.TopDirectoryOnly)
                : new string[0];
            if (pageAssets.Length != 4 || materialAssets.Length != 4)
                throw new InvalidOperationException(
                    "Expected all four existing PC-cooked Array page assets and materials; found pages=" +
                    pageAssets.Length + " materials=" + materialAssets.Length + ".");
        }

        private static void VerifyArraySourceSelectorDiagnosticBuildReport(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.Android ||
                report.summary.platformGroup != BuildTargetGroup.Android)
                throw new InvalidOperationException("Array source selector BuildReport target is not Android.");
            if ((report.summary.options & BuildOptions.Development) == BuildOptions.Development)
                throw new InvalidOperationException("Array source selector APK must be Release, not Development.");

            string projectRoot = GetProjectRoot();
            string resourcesRoot = Path.Combine(projectRoot, "Assets", "Resources", "PortableRuntimeV2", "CombinedModels");
            string pcCatalog = MakeProjectRelativeAssetPath(
                projectRoot, Path.Combine(resourcesRoot, "CombinedModelsAtlasCatalog.asset"));
            string metadataCatalog = MakeProjectRelativeAssetPath(
                projectRoot, Path.Combine(resourcesRoot, "CombinedModelsAtlasMetadataCatalog.asset"));
            string pagesDirectory = Path.Combine(resourcesRoot, "Pages");
            string materialsDirectory = Path.Combine(resourcesRoot, "Materials");
            if (!BuildReportContainsPackedAssetSourcePath(report, pcCatalog) ||
                !BuildReportContainsPackedAssetSourcePath(report, metadataCatalog))
                throw new InvalidOperationException(
                    "BuildReport omitted one of the two required Array catalogs.");

            string[] pageAssets = Directory.GetFiles(pagesDirectory, "*.asset", SearchOption.TopDirectoryOnly);
            string[] materialAssets = Directory.GetFiles(materialsDirectory, "*.mat", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < pageAssets.Length; i++)
            {
                string assetPath = MakeProjectRelativeAssetPath(projectRoot, pageAssets[i]);
                if (!BuildReportContainsPackedAssetSourcePath(report, assetPath))
                    throw new InvalidOperationException("BuildReport omitted PC-cooked page asset: " + assetPath);
            }
            for (int i = 0; i < materialAssets.Length; i++)
            {
                string assetPath = MakeProjectRelativeAssetPath(projectRoot, materialAssets[i]);
                if (!BuildReportContainsPackedAssetSourcePath(report, assetPath))
                    throw new InvalidOperationException("BuildReport omitted PC-cooked page material: " + assetPath);
            }

            Debug.Log(
                "[PortableRuntimeV2ArraySourceSelectorBuild] CONTENT_VALIDATED=true modeCount=3" +
                " pcCookedCatalog=" + pcCatalog + " pcPages=" + pageAssets.Length +
                " pcMaterials=" + materialAssets.Length + " deviceMetadata=" + metadataCatalog +
                " release=true platform=Android api=OpenGLES3 output=" + report.summary.outputPath);
        }

        private static void InvokeDevelopmentBuild(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel)
        {
            if (invocationConsumed)
                throw new InvalidOperationException(
                    "The Android build helper has already been invoked in this editor session.");

            invocationConsumed = true;

            try
            {
                ExecuteDevelopmentBuildTransaction(
                    outputRelativePath,
                    extraScriptingDefines,
                    buildLabel);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[PortableRuntimeV2AtomicBuild] FAILED buildLabel=" + buildLabel + " " + exception);
            }
        }

        private static void ExecuteBuildTransaction(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel,
            string[] shaderAssetPaths,
            GraphicsDeviceType[] explicitGraphicsApis,
            bool explicitlySelectIl2CppBackend = false,
            Action<BuildReport> reportValidator = null,
            bool cleanBuildCache = true,
            bool buildAddressablesWithPlayer = false)
        {
            BaselineState baseline = CaptureBaseline();
            string outputPath = GetOutputPath(outputRelativePath);
            bool buildReturned = false;
            AddressableAssetSettings addressableSettings = null;
            AddressableAssetSettings.PlayerBuildOption originalAddressablesBuildOption =
                AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;
            bool addressablesBuildOptionOverridden = false;

            try
            {
                VerifyBaseline(baseline, outputPath);
                LogBaseline(baseline, outputPath);

                if (buildAddressablesWithPlayer)
                {
                    addressableSettings = AddressableAssetSettingsDefaultObject.Settings;
                    if (addressableSettings == null)
                        throw new InvalidOperationException(
                            "Compact Android build requires configured Addressables settings.");

                    originalAddressablesBuildOption =
                        addressableSettings.BuildAddressablesWithPlayerBuild;
                    addressablesBuildOptionOverridden = true;
                    addressableSettings.BuildAddressablesWithPlayerBuild =
                        AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                    if (addressableSettings.BuildAddressablesWithPlayerBuild !=
                        AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer)
                        throw new InvalidOperationException(
                            "Could not enable Addressables content for the compact Player build.");

                    Debug.Log(
                        "[PortableRuntimeV2CompactBuild] ADDRESSABLES_BUILD_OPTION " +
                        "original=" + originalAddressablesBuildOption +
                        " temporary=" + addressableSettings.BuildAddressablesWithPlayerBuild);
                }

                ApplyTemporarySettings(explicitGraphicsApis);
                if (shaderAssetPaths != null && shaderAssetPaths.Length > 0)
                    IncludeShadersForBuild(baseline, shaderAssetPaths);

                VerifyTemporaryGraphicsApis(explicitGraphicsApis);
                if (explicitlySelectIl2CppBackend)
                    VerifyTemporaryAndroidBuildConfiguration(buildLabel);

                LogTemporarySettings(extraScriptingDefines, buildLabel);

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = (string[])BuildScenes.Clone(),
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.DetailedBuildReport |
                        (explicitlySelectIl2CppBackend && cleanBuildCache
                            ? BuildOptions.CleanBuildCache
                            : BuildOptions.None),
                    extraScriptingDefines = (string[])extraScriptingDefines.Clone(),
                };

                if (explicitlySelectIl2CppBackend && cleanBuildCache &&
                    (options.options & BuildOptions.CleanBuildCache) != BuildOptions.CleanBuildCache)
                {
                    throw new InvalidOperationException(
                        "The FAR-only BuildPlayerOptions did not request a fresh Bee/player build graph.");
                }

                if (explicitlySelectIl2CppBackend && !cleanBuildCache &&
                    (options.options & BuildOptions.CleanBuildCache) == BuildOptions.CleanBuildCache)
                {
                    throw new InvalidOperationException(
                        "The compact build must reuse the existing Bee/player build graph.");
                }

                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] BUILD_ENTER " +
                    "buildLabel=" + buildLabel + " " +
                    "BuildPipeline.BuildPlayer synchronous=true " +
                    "target=Android targetGroup=Android options=" + options.options +
                    " selectedGroup=" + EditorUserBuildSettings.selectedBuildTargetGroup +
                    " scriptingBackend=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
                    " androidArch=" + PlayerSettings.Android.targetArchitectures + " " +
                    "extraScriptingDefines=" + string.Join(";", options.extraScriptingDefines) +
                    " output=" + options.locationPathName);

                BuildReport report = BuildPipeline.BuildPlayer(options);
                buildReturned = true;
                LogBuildReport(report, buildLabel);

                if (report == null)
                    throw new InvalidOperationException("BuildPipeline.BuildPlayer returned null.");

                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "BuildPipeline.BuildPlayer returned " + report.summary.result + ".");
                }

                if (shaderAssetPaths != null && shaderAssetPaths.Length > 0)
                    VerifyShadersInPlayerBuildReport(report, shaderAssetPaths);

                if (reportValidator != null)
                    reportValidator(report);
            }
            finally
            {
                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] RESTORE_BEGIN " +
                    "buildReturned=" + buildReturned);

                try
                {
                    if (addressablesBuildOptionOverridden)
                    {
                        addressableSettings.BuildAddressablesWithPlayerBuild =
                            originalAddressablesBuildOption;
                        if (addressableSettings.BuildAddressablesWithPlayerBuild !=
                            originalAddressablesBuildOption)
                            throw new InvalidOperationException(
                                "Addressables player-build option was not restored after the build.");

                        Debug.Log(
                            "[PortableRuntimeV2CompactBuild] ADDRESSABLES_BUILD_OPTION_RESTORED " +
                            "value=" + originalAddressablesBuildOption);
                    }
                }
                finally
                {
                    RestoreBaseline(baseline);
                    VerifyRestoredBaseline(baseline);

                    Debug.Log(
                        "[PortableRuntimeV2AtomicBuild] RESTORE_COMPLETE " +
                        "buildLabel=" + buildLabel + " " +
                        "buildReturned=" + buildReturned +
                        " persistedDefinesUnchanged=true");
                }

            }
        }

        private static void ExecuteDevelopmentBuildTransaction(
            string outputRelativePath,
            string[] extraScriptingDefines,
            string buildLabel)
        {
            BaselineState baseline = CaptureBaseline();
            string outputPath = GetOutputPath(outputRelativePath);
            bool buildReturned = false;

            try
            {
                VerifyBaseline(baseline, outputPath);
                LogBaseline(baseline, outputPath);

                ApplyTemporaryDevelopmentSettings();
                LogTemporarySettings(extraScriptingDefines, buildLabel);

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = (string[])BuildScenes.Clone(),
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.DetailedBuildReport | BuildOptions.Development,
                    extraScriptingDefines = (string[])extraScriptingDefines.Clone(),
                };

                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] BUILD_ENTER " +
                    "buildLabel=" + buildLabel + " " +
                    "BuildPipeline.BuildPlayer synchronous=true " +
                    "target=Android targetGroup=Android " +
                    "options=DetailedBuildReport|Development " +
                    "extraScriptingDefines=" + string.Join(";", options.extraScriptingDefines) +
                    " output=" + options.locationPathName);

                BuildReport report = BuildPipeline.BuildPlayer(options);
                buildReturned = true;
                LogBuildReport(report, buildLabel);

                if (report == null)
                    throw new InvalidOperationException("BuildPipeline.BuildPlayer returned null.");

                if (report.summary.result != BuildResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "BuildPipeline.BuildPlayer returned " + report.summary.result + ".");
                }
            }
            finally
            {
                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] RESTORE_BEGIN " +
                    "buildReturned=" + buildReturned);

                RestoreBaseline(baseline);
                VerifyRestoredBaseline(baseline);

                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] RESTORE_COMPLETE " +
                    "buildLabel=" + buildLabel + " " +
                    "buildReturned=" + buildReturned +
                    " persistedDefinesUnchanged=true");
            }
        }

        private static BaselineState CaptureBaseline()
        {
            BuildTargetGroup group = BuildTargetGroup.Android;
            return new BaselineState
            {
                ActiveBuildTarget = EditorUserBuildSettings.activeBuildTarget,
                SelectedBuildTargetGroup = EditorUserBuildSettings.selectedBuildTargetGroup,
                ScriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android),
                AndroidTargetArchitectures = PlayerSettings.Android.targetArchitectures,
                Development = EditorUserBuildSettings.development,
                AllowDebugging = EditorUserBuildSettings.allowDebugging,
                ConnectProfiler = EditorUserBuildSettings.connectProfiler,
                BuildWithDeepProfilingSupport =
                    EditorUserBuildSettings.buildWithDeepProfilingSupport,
                AndroidBuildType = EditorUserBuildSettings.androidBuildType,
                BuildAppBundle = EditorUserBuildSettings.buildAppBundle,
                PersistedDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(group),
                AlwaysIncludedShaders = ReadAlwaysIncludedShaders(),
                UseDefaultAndroidGraphicsApis =
                    PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android),
                AndroidGraphicsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android),
            };
        }

        private static void VerifyBaseline(BaselineState baseline, string outputPath)
        {
            if (!AreSameShaderList(ReadAlwaysIncludedShaders(), baseline.AlwaysIncludedShaders))
                throw new InvalidOperationException(
                    "GraphicsSettings Always Included Shaders changed before build preflight completed.");

            if (baseline.ActiveBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException(
                    "Preflight active target must be Android, got " + baseline.ActiveBuildTarget + ".");

            if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android) != baseline.ScriptingBackend ||
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != baseline.ScriptingBackend)
            {
                throw new InvalidOperationException(
                    "Preflight Android scripting backend APIs disagree. " +
                    "group=" + PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android) +
                    " named=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
                    " baseline=" + baseline.ScriptingBackend + ".");
            }

            if (baseline.PersistedDefines != BaseDefine)
                throw new InvalidOperationException(
                    "Preflight persisted Android defines must be exactly " + BaseDefine +
                    ", got " + baseline.PersistedDefines + ".");

            if (baseline.PersistedDefines.Contains(HeavyDiagnosticsDefine) ||
                baseline.PersistedDefines.Contains(NoProfilerRecorderDefine) ||

                baseline.PersistedDefines.Contains(DungeonBlockCullingDiagnosticCompileDefine) ||
                baseline.PersistedDefines.Contains(StaticGeometryOcclusionDiagnosticsCompileDefine) ||
                baseline.PersistedDefines.Contains(VisibilitySnapshotOnlyDiagnosticsCompileDefine) ||
                baseline.PersistedDefines.Contains(IsolationDefine) ||
                baseline.PersistedDefines.Contains(SourceTimingsDefine))
            {
                throw new InvalidOperationException(
                    "Preflight persisted Android defines contain a temporary or forbidden symbol: " +
                    baseline.PersistedDefines + ".");
            }

            if (baseline.ScriptingBackend != ScriptingImplementation.Mono2x)
                throw new InvalidOperationException(
                    "Preflight scripting backend must be Mono2x, got " +
                    baseline.ScriptingBackend + ".");

            if (baseline.AndroidTargetArchitectures != AndroidArchitecture.ARMv7 ||
                (int)baseline.AndroidTargetArchitectures != 1)
            {
                throw new InvalidOperationException(
                    "Preflight Android architecture must be ARMv7 raw 1, got " +
                    baseline.AndroidTargetArchitectures + " raw " +
                    (int)baseline.AndroidTargetArchitectures + ".");
            }

            if (baseline.Development || baseline.AllowDebugging || baseline.ConnectProfiler ||
                baseline.BuildWithDeepProfilingSupport || baseline.BuildAppBundle)
            {
                throw new InvalidOperationException(
                    "Preflight requires Development, debugging, profiler, deep profiling, and App Bundle off.");
            }

            if (baseline.AndroidBuildType != AndroidBuildType.Release)
                throw new InvalidOperationException(
                    "Preflight Android build type must be Release, got " +
                    baseline.AndroidBuildType + ".");

            if (File.Exists(outputPath))
                throw new InvalidOperationException(
                    "Refusing to overwrite existing output: " + outputPath);

            string projectRoot = GetProjectRoot();
            for (int i = 0; i < BuildScenes.Length; i++)
            {
                string scenePath = Path.Combine(projectRoot, BuildScenes[i]);
                if (!File.Exists(scenePath))
                    throw new InvalidOperationException(
                        "Required build scene is missing: " + scenePath);
            }
        }

        private static void ApplyTemporarySettings(GraphicsDeviceType[] explicitGraphicsApis)
        {
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.buildWithDeepProfilingSupport = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildType = AndroidBuildType.Release;

            if (explicitGraphicsApis != null)
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, (GraphicsDeviceType[])explicitGraphicsApis.Clone());
            }
        }

        private static void VerifyTemporaryAndroidBuildConfiguration(string buildLabel)
        {
            ScriptingImplementation namedBackend =
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            ScriptingImplementation groupBackend =
                PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android);
            AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android ||
                EditorUserBuildSettings.selectedBuildTargetGroup != BuildTargetGroup.Android ||
                namedBackend != ScriptingImplementation.IL2CPP ||
                groupBackend != ScriptingImplementation.IL2CPP ||
                architectures != AndroidArchitecture.ARM64 ||
                (int)architectures != 2 ||
                EditorUserBuildSettings.androidBuildType != AndroidBuildType.Release)
            {
                throw new InvalidOperationException(
                    "FAR-only effective Android backend verification failed before BuildPlayer. " +
                    "buildLabel=" + buildLabel +
                    " activeTarget=" + EditorUserBuildSettings.activeBuildTarget +
                    " selectedGroup=" + EditorUserBuildSettings.selectedBuildTargetGroup +
                    " namedBackend=" + namedBackend +
                    " groupBackend=" + groupBackend +
                    " architectures=" + architectures + " raw=" + (int)architectures +
                    " buildType=" + EditorUserBuildSettings.androidBuildType);
            }

            Debug.Log(
                "[PortableRuntimeV2FarOnlyBuild] EFFECTIVE_BACKEND_VERIFIED=true " +
                "activeTarget=Android selectedGroup=Android namedBackend=IL2CPP " +
                "groupBackend=IL2CPP arch=ARM64 buildType=Release");
        }

        private static void VerifyTemporaryGraphicsApis(GraphicsDeviceType[] explicitGraphicsApis)
        {
            if (explicitGraphicsApis == null)
                return;

            GraphicsDeviceType[] actual = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) ||
                !AreSameGraphicsApiList(actual, explicitGraphicsApis))
            {
                throw new InvalidOperationException(
                    "Temporary Android graphics API verification failed. expectedDefault=false expected=" +
                    FormatGraphicsApis(explicitGraphicsApis) + " actualDefault=" +
                    PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) + " actual=" +
                    FormatGraphicsApis(actual));
            }
        }

        private static void ApplyTemporaryDevelopmentSettings()
        {
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.development = true;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.buildWithDeepProfilingSupport = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildType = AndroidBuildType.Release;
        }

        private static void RestoreBaseline(BaselineState baseline)
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, baseline.ScriptingBackend);
            EditorUserBuildSettings.selectedBuildTargetGroup = baseline.SelectedBuildTargetGroup;
            PlayerSettings.Android.targetArchitectures = baseline.AndroidTargetArchitectures;
            EditorUserBuildSettings.development = baseline.Development;
            EditorUserBuildSettings.allowDebugging = baseline.AllowDebugging;
            EditorUserBuildSettings.connectProfiler = baseline.ConnectProfiler;
            EditorUserBuildSettings.buildWithDeepProfilingSupport =
                baseline.BuildWithDeepProfilingSupport;
            EditorUserBuildSettings.buildAppBundle = baseline.BuildAppBundle;
            EditorUserBuildSettings.androidBuildType = baseline.AndroidBuildType;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.Android,
                (GraphicsDeviceType[])baseline.AndroidGraphicsApis.Clone());
            PlayerSettings.SetUseDefaultGraphicsAPIs(
                BuildTarget.Android,
                baseline.UseDefaultAndroidGraphicsApis);

            RestoreAlwaysIncludedShaders(baseline.AlwaysIncludedShaders);

            AssetDatabase.SaveAssets();
        }

        private static void VerifyRestoredBaseline(BaselineState baseline)
        {
            BuildTargetGroup group = BuildTargetGroup.Android;
            string currentDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
            ScriptingImplementation currentBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            ScriptingImplementation currentGroupBackend = PlayerSettings.GetScriptingBackend(group);
            AndroidArchitecture currentArchitectures = PlayerSettings.Android.targetArchitectures;
            bool currentUseDefaultGraphicsApis =
                PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            GraphicsDeviceType[] currentGraphicsApis =
                PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);

            if (currentDefines != baseline.PersistedDefines ||
                currentBackend != baseline.ScriptingBackend ||
                currentGroupBackend != baseline.ScriptingBackend ||
                EditorUserBuildSettings.selectedBuildTargetGroup != baseline.SelectedBuildTargetGroup ||
                currentArchitectures != baseline.AndroidTargetArchitectures ||
                EditorUserBuildSettings.development != baseline.Development ||
                EditorUserBuildSettings.allowDebugging != baseline.AllowDebugging ||
                EditorUserBuildSettings.connectProfiler != baseline.ConnectProfiler ||
                EditorUserBuildSettings.buildWithDeepProfilingSupport !=
                    baseline.BuildWithDeepProfilingSupport ||
                EditorUserBuildSettings.buildAppBundle != baseline.BuildAppBundle ||
                EditorUserBuildSettings.androidBuildType != baseline.AndroidBuildType)
            {
                throw new InvalidOperationException(
                    "Exact baseline restoration verification failed. Current=" +
                    FormatCurrentState() + " expected=" + FormatBaseline(baseline));
            }

            if (currentUseDefaultGraphicsApis != baseline.UseDefaultAndroidGraphicsApis ||
                !AreSameGraphicsApiList(currentGraphicsApis, baseline.AndroidGraphicsApis))
            {
                throw new InvalidOperationException(
                    "Exact Android graphics API restoration verification failed. currentDefault=" +
                    currentUseDefaultGraphicsApis + " current=" + FormatGraphicsApis(currentGraphicsApis) +
                    " expectedDefault=" + baseline.UseDefaultAndroidGraphicsApis +
                    " expected=" + FormatGraphicsApis(baseline.AndroidGraphicsApis));
            }

            if (!AreSameShaderList(ReadAlwaysIncludedShaders(), baseline.AlwaysIncludedShaders))
            {
                throw new InvalidOperationException(
                    "Exact GraphicsSettings Always Included Shaders restoration verification failed.");
            }
        }

        private static void IncludeShadersForBuild(BaselineState baseline, string[] shaderAssetPaths)
        {
            Shader[] current = ReadAlwaysIncludedShaders();
            if (!AreSameShaderList(current, baseline.AlwaysIncludedShaders))
                throw new InvalidOperationException(
                    "Always Included Shaders changed after baseline capture.");

            Shader[] toInclude = new Shader[shaderAssetPaths.Length];
            for (int i = 0; i < shaderAssetPaths.Length; i++)
            {
                string assetPath = shaderAssetPaths[i];
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(assetPath);
                if (shader == null)
                    throw new InvalidOperationException("Shader asset did not load: " + assetPath);

                string actualPath = AssetDatabase.GetAssetPath(shader);
                if (!AssetPathsEqual(actualPath, assetPath) || !shader.isSupported)
                {
                    throw new InvalidOperationException(
                        "Shader asset identity/support check failed. expectedPath=" + assetPath +
                        " actualPath=" + actualPath + " shader=" + shader.name +
                        " supported=" + shader.isSupported);
                }

                if (ContainsShader(baseline.AlwaysIncludedShaders, shader))
                    throw new InvalidOperationException(
                        "Shader is already in the persisted Always Included list; " +
                        "refusing to misclassify a permanent inclusion as build-scoped: " + assetPath);

                for (int prior = 0; prior < i; prior++)
                {
                    if (ContainsShader(new[] { toInclude[prior] }, shader))
                        throw new InvalidOperationException("Duplicate shader asset path: " + assetPath);
                }

                toInclude[i] = shader;
            }

            Shader[] temporary = new Shader[current.Length + toInclude.Length];
            Array.Copy(current, temporary, current.Length);
            Array.Copy(toInclude, 0, temporary, current.Length, toInclude.Length);
            WriteAlwaysIncludedShaders(temporary);

            Shader[] actual = ReadAlwaysIncludedShaders();
            for (int i = 0; i < toInclude.Length; i++)
            {
                if (!ContainsShader(actual, toInclude[i]))
                    throw new InvalidOperationException(
                        "Temporary Always Included Shaders write missed " + shaderAssetPaths[i]);

                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] BUILD_SCOPED_SHADER_INCLUDED " +
                    "shader=" + toInclude[i].name + " asset=" + shaderAssetPaths[i]);
            }

            Debug.Log(
                "[PortableRuntimeV2AtomicBuild] BUILD_SCOPED_SHADER_SET_INCLUDED " +
                "count=" + toInclude.Length +
                " baselineCount=" + baseline.AlwaysIncludedShaders.Length +
                " temporaryCount=" + temporary.Length);
        }

        private static void RestoreAlwaysIncludedShaders(Shader[] baselineShaders)
        {
            Shader[] current = ReadAlwaysIncludedShaders();
            if (!AreSameShaderList(current, baselineShaders))
                WriteAlwaysIncludedShaders(baselineShaders);
        }

        private static Shader[] ReadAlwaysIncludedShaders()
        {
            UnityEngine.Object settings = UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings();
            if (settings == null)
                throw new InvalidOperationException("Unity GraphicsSettings object is unavailable.");

            SerializedObject serializedSettings = new SerializedObject(settings);
            SerializedProperty shaders =
                serializedSettings.FindProperty(AlwaysIncludedShadersPropertyPath);
            if (shaders == null || !shaders.isArray)
            {
                throw new InvalidOperationException(
                    "GraphicsSettings serialized property is missing or invalid: " +
                    AlwaysIncludedShadersPropertyPath);
            }

            Shader[] result = new Shader[shaders.arraySize];
            for (int i = 0; i < shaders.arraySize; i++)
                result[i] = shaders.GetArrayElementAtIndex(i).objectReferenceValue as Shader;

            return result;
        }

        private static void WriteAlwaysIncludedShaders(Shader[] shaders)
        {
            UnityEngine.Object settings = UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings();
            if (settings == null)
                throw new InvalidOperationException("Unity GraphicsSettings object is unavailable.");

            SerializedObject serializedSettings = new SerializedObject(settings);
            SerializedProperty serializedShaders =
                serializedSettings.FindProperty(AlwaysIncludedShadersPropertyPath);
            if (serializedShaders == null || !serializedShaders.isArray)
            {
                throw new InvalidOperationException(
                    "GraphicsSettings serialized property is missing or invalid: " +
                    AlwaysIncludedShadersPropertyPath);
            }

            serializedShaders.arraySize = shaders.Length;
            for (int i = 0; i < shaders.Length; i++)
                serializedShaders.GetArrayElementAtIndex(i).objectReferenceValue = shaders[i];

            if (serializedSettings.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
        }

        private static bool AreSameShaderList(Shader[] left, Shader[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;

            for (int i = 0; i < left.Length; i++)
            {
                if (ReferenceEquals(left[i], right[i]))
                    continue;

                if (left[i] == null || right[i] == null ||
                    left[i].GetInstanceID() != right[i].GetInstanceID())
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AreSameGraphicsApiList(
            GraphicsDeviceType[] left,
            GraphicsDeviceType[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return false;

            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                    return false;
            }

            return true;
        }

        private static string FormatGraphicsApis(GraphicsDeviceType[] graphicsApis)
        {
            return graphicsApis == null ? "<null>" : string.Join(";", graphicsApis);
        }

        private static bool ContainsShader(Shader[] shaders, Shader expected)
        {
            if (shaders == null || expected == null)
                return false;

            for (int i = 0; i < shaders.Length; i++)
            {
                if (ReferenceEquals(shaders[i], expected))
                    return true;

                if (shaders[i] != null && shaders[i].GetInstanceID() == expected.GetInstanceID())
                    return true;
            }

            return false;
        }

        private static bool AssetPathsEqual(string left, string right)
        {
            if (left == null || right == null)
                return false;

            return string.Equals(
                left.Replace('\\', '/'),
                right.Replace('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
        }

        private static void VerifyShadersInPlayerBuildReport(BuildReport report, string[] shaderAssetPaths)
        {
            if (HasUnenumeratedScriptOnlyPlayerData(report))
            {
                Debug.LogWarning("[PortableRuntimeV2AtomicBuild] PLAYER_SHADER_REPORT_INDETERMINATE " +
                    "script-only build has no packedAssets enumeration; verify the reused archive data independently.");
                return;
            }

            for (int i = 0; i < shaderAssetPaths.Length; i++)
            {
                if (!BuildReportContainsPackedAssetSourcePath(report, shaderAssetPaths[i]))
                {
                    throw new InvalidOperationException(
                        "Player shader inclusion contract failed: BuildReport.packedAssets does not " +
                        "contain " + shaderAssetPaths[i] + ".");
                }

                Debug.Log(
                    "[PortableRuntimeV2AtomicBuild] PLAYER_SHADER_INCLUDED=true " +
                    "evidence=BuildReport.packedAssets sourceAssetPath=" +
                    shaderAssetPaths[i] + " output=" + report.summary.outputPath);
            }
        }

        private static bool HasUnenumeratedScriptOnlyPlayerData(BuildReport report)
        {
            if (report == null || report.packedAssets.Length != 0)
                return false;
            foreach (BuildStep step in report.steps)
                if (string.Equals(step.name, "Run script only build", StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static void LogBaseline(BaselineState baseline, string outputPath)
        {
            Debug.Log(
                "[PortableRuntimeV2AtomicBuild] PREFLIGHT " +
                FormatBaseline(baseline) + " outputAbsent=" + !File.Exists(outputPath));
        }

        private static void LogTemporarySettings(string[] extraScriptingDefines, string buildLabel)
        {
            Debug.Log(
                "[PortableRuntimeV2AtomicBuild] TEMPORARY " +
                "buildLabel=" + buildLabel + " " +
                FormatCurrentState() +
                " effectiveExtraDefines=" + string.Join(";", extraScriptingDefines));
        }

        private static void LogBuildReport(BuildReport report, string buildLabel)
        {
            if (report == null)
            {
                Debug.LogError(
                    "[PortableRuntimeV2AtomicBuild] BUILD_RETURNED report=null");
                return;
            }

            BuildSummary summary = report.summary;
            Debug.Log(
                "[PortableRuntimeV2AtomicBuild] BUILD_RETURNED " +
                "buildLabel=" + buildLabel + " " +
                "result=" + summary.result +
                " totalErrors=" + summary.totalErrors +
                " totalWarnings=" + summary.totalWarnings +
                " totalSize=" + summary.totalSize +
                " totalTime=" + summary.totalTime +
                " output=" + summary.outputPath);
        }

        private static string FormatCurrentState()
        {
            BuildTargetGroup group = BuildTargetGroup.Android;
            return "defines=" + PlayerSettings.GetScriptingDefineSymbolsForGroup(group) +
                   " selectedGroup=" + EditorUserBuildSettings.selectedBuildTargetGroup +
                   " backend=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
                   " groupBackend=" + PlayerSettings.GetScriptingBackend(group) +
                   " arch=" + PlayerSettings.Android.targetArchitectures +
                   " archRaw=" + (int)PlayerSettings.Android.targetArchitectures +
                   " development=" + EditorUserBuildSettings.development +
                   " allowDebugging=" + EditorUserBuildSettings.allowDebugging +
                   " connectProfiler=" + EditorUserBuildSettings.connectProfiler +
                   " deepProfiling=" + EditorUserBuildSettings.buildWithDeepProfilingSupport +
                   " appBundle=" + EditorUserBuildSettings.buildAppBundle +
                   " androidBuildType=" + EditorUserBuildSettings.androidBuildType +
                   " graphicsApisDefault=" + PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) +
                   " graphicsApis=" + FormatGraphicsApis(PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)) +
                   " alwaysIncludedShaderCount=" + ReadAlwaysIncludedShaders().Length +
                   " terrainSolidAlbedoAlwaysIncluded=" +
                   ContainsShader(
                       ReadAlwaysIncludedShaders(),
                       AssetDatabase.LoadAssetAtPath<Shader>(TerrainSolidAlbedoShaderAssetPath));
        }

        private static string FormatBaseline(BaselineState baseline)
        {
            return "active=" + baseline.ActiveBuildTarget +
                   " selectedGroup=" + baseline.SelectedBuildTargetGroup +
                   " defines=" + baseline.PersistedDefines +
                   " backend=" + baseline.ScriptingBackend +
                   " arch=" + baseline.AndroidTargetArchitectures +
                   " archRaw=" + (int)baseline.AndroidTargetArchitectures +
                   " development=" + baseline.Development +
                   " allowDebugging=" + baseline.AllowDebugging +
                   " connectProfiler=" + baseline.ConnectProfiler +
                   " deepProfiling=" + baseline.BuildWithDeepProfilingSupport +
                   " appBundle=" + baseline.BuildAppBundle +
                   " androidBuildType=" + baseline.AndroidBuildType +
                   " graphicsApisDefault=" + baseline.UseDefaultAndroidGraphicsApis +
                   " graphicsApis=" + FormatGraphicsApis(baseline.AndroidGraphicsApis) +
                   " alwaysIncludedShaderCount=" + baseline.AlwaysIncludedShaders.Length +
                   " terrainSolidAlbedoAlwaysIncluded=" +
                   ContainsShader(
                       baseline.AlwaysIncludedShaders,
                       AssetDatabase.LoadAssetAtPath<Shader>(TerrainSolidAlbedoShaderAssetPath));
        }

        private static string GetProjectRoot()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }

        private static string GetOutputPath(string outputRelativePath)
        {
            return Path.GetFullPath(Path.Combine(GetProjectRoot(), outputRelativePath));
        }

        private sealed class BaselineState
        {
            public BuildTarget ActiveBuildTarget;
            public BuildTargetGroup SelectedBuildTargetGroup;
            public ScriptingImplementation ScriptingBackend;
            public AndroidArchitecture AndroidTargetArchitectures;
            public bool Development;
            public bool AllowDebugging;
            public bool ConnectProfiler;
            public bool BuildWithDeepProfilingSupport;
            public AndroidBuildType AndroidBuildType;
            public bool BuildAppBundle;
            public string PersistedDefines;
            public Shader[] AlwaysIncludedShaders;
            public bool UseDefaultAndroidGraphicsApis;
            public GraphicsDeviceType[] AndroidGraphicsApis;
        }

        [Serializable]
        private sealed class StagingTransactionManifest
        {
            public int version;
            public string projectRoot;
            public string stagingRoot;
            public string transactionId;
            public StagingBuildSettings buildSettings;
            public StagingManifestEntry[] entries;
        }

        [Serializable]
        private sealed class StagingManifestEntry
        {
            public bool isDirectory;
            public string sourcePath;
            public string stagedPath;
            public int expectedFiles;
            public long expectedBytes;
            public string expectedFingerprint;
        }

        [Serializable]
        private sealed class StagingBuildSettings
        {
            public int activeBuildTarget;
            public int selectedBuildTargetGroup;
            public int scriptingBackend;
            public int androidTargetArchitectures;
            public bool development;
            public bool allowDebugging;
            public bool connectProfiler;
            public bool buildWithDeepProfilingSupport;
            public int androidBuildType;
            public bool buildAppBundle;
            public string persistedDefines;
            public bool useDefaultAndroidGraphicsApis;
            public string[] androidGraphicsApis;
            public string[] alwaysIncludedShaderAssetPaths;
        }


        public static string[] GetStaticGeometryOcclusionDiagnosticExtraScriptingDefines()
        {
            return (string[])StaticGeometryOcclusionDiagnosticExtraScriptingDefines.Clone();
        }


        [MenuItem(StaticGeometryOcclusionDiagnosticReleaseMenuPath)]
        private static void BuildStaticGeometryOcclusionDiagnosticReleasePlayer()
        {
            InvokeBuild(
                StaticGeometryOcclusionDiagnosticReleaseOutputRelativePath,
                StaticGeometryOcclusionDiagnosticExtraScriptingDefines,
                "RK3326 static geometry occlusion diagnostic release-equivalent",
                (string[])RK3326ProductionShaderAssetPaths.Clone());
        }
}
}
#endif
