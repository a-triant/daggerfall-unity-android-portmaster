using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using DaggerfallConnect;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityStandardAssets.Water;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// One low-end rendering policy for RK3326 / Mali-G31 handheld builds.
    /// All tuning values are loaded from the PortableRuntimeV2RK3326 INI section.
    /// </summary>
    public static class PortableRuntimeV2RK3326Profile
    {
        public const string TerrainShaderName = "Portable Runtime V2/RK3326/TerrainAlbedo";
        public const string StaticShaderName = "Portable Runtime V2/RK3326/Default";
        public const string ExteriorH1ShaderName = "Portable Runtime V2/RK3326/ExteriorH1Opaque";
        public const string StageDAtlasShaderName = PortableRuntimeV2StageDMaterialIdentityContract.RK3326ShaderName;
        public const string BillboardShaderName = "Portable Runtime V2/RK3326/SimpleBillboard";
        public const string BillboardBatchShaderName = "Portable Runtime V2/RK3326/Billboard";
        public const string NatureTorchFragmentKeyword = "PORTABLE_RUNTIME_V2_NATURE_TORCH_PER_FRAGMENT";
        public const string DungeonWaterShaderName = "Portable Runtime V2/RK3326/DungeonWater";

        public const int FirstNatureTextureArchive = (int)DFLocation.ClimateTextureSet.Nature_RainForest;
        public const int LastNatureTextureArchive = (int)DFLocation.ClimateTextureSet.Nature_Mountains_Snow;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Session-only opt-in for resuming the deferred RK nature experiment.
        // This is deliberately not serialized or exposed in the user settings UI.
        private static bool natureExperimentEnabledForDevelopment;
#endif

        static float nextQualityRefreshTime;
        static Material dungeonWaterMaterial;
        private static PortableRuntimeV2SoftwareOcclusionProvider visibilityProvider;
#if UNITY_EDITOR
        private static PortableRuntimeV2OcclusionVolumeProvider volumeVisibilityProvider;
#endif
        static Camera profileCamera;
        static RenderingPath profileCameraOriginalRenderingPath;
        static bool ownsProfileCameraRenderingPath;

        // Screen-space tiers use the manager's bounded defaults: at most 512
        // registered stock targets, 64 projected-bounds evaluations per
        // 0.10-second sample, and up to 48 nearest-target priority evaluations.
        private const int MaximumTrackedExteriorTierTargets = 512;
        private const int MaximumExteriorTierRegistrationsPerUpdate = 8;
        private static readonly PortableRuntimeV2StockCombinedModelsTierTarget[] trackedExteriorTierTargets =
            new PortableRuntimeV2StockCombinedModelsTierTarget[MaximumTrackedExteriorTierTargets];
        private static readonly bool[] registeredExteriorTierTargets =
            new bool[MaximumTrackedExteriorTierTargets];

        private static readonly bool[] queuedExteriorTierTargets =
            new bool[MaximumTrackedExteriorTierTargets];
        private static readonly PortableRuntimeV2StockCombinedModelsTierTarget[] exteriorTierRegistrationQueue =
            new PortableRuntimeV2StockCombinedModelsTierTarget[MaximumTrackedExteriorTierTargets];
        private static PortableRuntimeV2ScreenSpaceTierManager exteriorTierManager;
        private static int trackedExteriorTierTargetCount;
        private static int exteriorTierRegistrationQueueHead;
        private static int exteriorTierRegistrationQueueCount;
        private static bool exteriorTierOwnerActive;
#if UNITY_EDITOR
        public static string EditorTierTickActiveStage { get; private set; } = "idle";
        public static double EditorTierTickStageEnteredAt { get; private set; }
        public static string EditorTierTickLastCompletedStage { get; private set; } = "none";
        public static double EditorTierTickLastCompletedDurationSeconds { get; private set; }

        internal static void BeginEditorTierTickStage(string stage)
        {
            EditorTierTickActiveStage = stage;
            EditorTierTickStageEnteredAt = UnityEditor.EditorApplication.timeSinceStartup;
        }

        internal static void CompleteEditorTierTickStage(string stage)
        {
            double completedAt = UnityEditor.EditorApplication.timeSinceStartup;
            EditorTierTickLastCompletedStage = stage;
            EditorTierTickLastCompletedDurationSeconds =
                completedAt - EditorTierTickStageEnteredAt;
            EditorTierTickActiveStage = "idle";
            EditorTierTickStageEnteredAt = 0d;
        }
#endif
        private static bool floatingOriginListenerRegistered;
        private static bool exteriorTierCapacityWarningIssued;
        private static bool exteriorTierRestoreWarningIssued;
        private static bool exteriorTierSceneListenerRegistered;
        private static float nextExteriorTierRestoreRetryTime;
        private static PortableRuntimeV2VisibilityManager visibilityManager;
        private static bool visibilityPreCullListenerRegistered;
        private static bool visibilitySceneListenerRegistered;
        private static bool visibilityOcclusionEnabledForDiagnostics = false;

        /// <summary>
        /// Returns true only while the game is running on Android, or while the
        /// explicit Editor preview option is enabled during Play Mode.
        /// </summary>
        public static bool IsActive
        {
            get
            {
                if (!Application.isPlaying)
                    return false;

                SettingsManager settings = DaggerfallUnity.Settings;
                bool targetPlatform = Application.platform == RuntimePlatform.Android;
#if UNITY_EDITOR
                targetPlatform |= settings.RK3326ApplyInEditor;
#endif
                return targetPlatform && settings.RK3326ProfileEnabled;
            }
        }

        /// <summary>
        /// The RK nature experiment is off by default and can only be enabled
        /// in Editor or Development Build sessions.
        /// </summary>
        public static bool IsNatureExperimentActive
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return ShouldUseRK3326NatureExperiment(IsActive, natureExperimentEnabledForDevelopment);
#else
                return false;
#endif
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static void SetNatureExperimentEnabledForDevelopment(bool enabled)
        {
            natureExperimentEnabledForDevelopment = enabled;
        }
#endif

        public static bool ShouldUseRK3326NatureExperiment(bool profileActive, bool developmentOptIn)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return profileActive && developmentOptIn;
#else
            return false;
#endif
        }

        public static bool IsNatureTextureArchive(int archive)
        {
            return archive >= FirstNatureTextureArchive && archive <= LastNatureTextureArchive;
        }

        /// <summary>
        /// Returns true for location types treated as exterior towns by the
        /// stock PlayerGPS.IsPlayerInTown() query. These locations can own
        /// the large, streamed nature batches that contain city vegetation.
        /// </summary>
        public static bool IsExteriorCityNatureLocationType(DFRegion.LocationTypes locationType)
        {
            switch (locationType)
            {
                case DFRegion.LocationTypes.TownCity:
                case DFRegion.LocationTypes.TownHamlet:
                case DFRegion.LocationTypes.TownVillage:
                case DFRegion.LocationTypes.HomeFarms:
                case DFRegion.LocationTypes.HomeWealthy:
                case DFRegion.LocationTypes.Tavern:
                case DFRegion.LocationTypes.ReligionTemple:
                    return true;
                default:
                    return false;
            }
        }

        public static bool ShouldUseRK3326ExteriorCityNatureBatchLighting(
            bool profileActive,
            int archive,
            DFRegion.LocationTypes locationType)
        {
            return profileActive &&
                IsNatureTextureArchive(archive) &&
                IsExteriorCityNatureLocationType(locationType);
        }

        /// <summary>
        /// Exterior CombinedModels tiers are enabled by the RK profile or by
        /// the explicitly configured Windows Universal RMB runtime.
        /// </summary>
        public static bool IsExteriorDistanceTiersActive
        {
            get
            {
                return (IsActive && DaggerfallUnity.Settings.RK3326ExteriorDistanceTiersEnabled) ||
                    PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive;
            }
        }

        // Read-only owner state for the one-shot FAR activation census. These
        // accessors never create, tick, or otherwise activate the tier owner.
        internal static bool ExteriorTierOwnerActiveForDiagnostics
        {
            get { return exteriorTierOwnerActive; }
        }

        internal static bool ExteriorTierManagerPresentForDiagnostics
        {
            get { return exteriorTierManager != null; }
        }

        internal static bool ExteriorTierManagerReadyForDiagnostics
        {
            get { return exteriorTierManager != null && !exteriorTierManager.IsDisposed; }
        }

        internal static int TrackedExteriorTierTargetsForDiagnostics
        {
            get { return trackedExteriorTierTargetCount; }
        }

        internal static void GetExteriorTierRegistrationDiagnosticState(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            out int trackedIndex,
            out bool tracked,
            out bool managerRegistered,
            out bool queued)
        {
            trackedIndex = target == null ? -1 : FindTrackedExteriorTierTarget(target);
            tracked = trackedIndex >= 0;
            managerRegistered = tracked && registeredExteriorTierTargets[trackedIndex];
            queued = tracked && queuedExteriorTierTargets[trackedIndex];
        }

        internal static PortableRuntimeV2ScreenSpaceTierStatus ExteriorTierManagerStatusForDiagnostics
        {
            get
            {
                return exteriorTierManager == null
                    ? default(PortableRuntimeV2ScreenSpaceTierStatus)
                    : exteriorTierManager.GetStatus();
            }
        }

        /// <summary>
        /// Allocation-free snapshot of the active static-geometry owner.
        /// </summary>
        public static PortableRuntimeV2VisibilityManagerStatus VisibilityStatus
        {
            get
            {
                return visibilityManager == null
                    ? default(PortableRuntimeV2VisibilityManagerStatus)
                    : visibilityManager.GetStatus();
            }
        }

        public static PortableRuntimeV2SoftwareOcclusionStatistics StaticOcclusionStatistics
        {
            get
            {
                return visibilityProvider == null
                    ? default(PortableRuntimeV2SoftwareOcclusionStatistics)
                    : visibilityProvider.Statistics;
            }
        }

#if UNITY_EDITOR
        public static PortableRuntimeV2OcclusionVolumeStatistics VolumeOcclusionStatistics
        {
            get
            {
                return volumeVisibilityProvider == null
                    ? default(PortableRuntimeV2OcclusionVolumeStatistics)
                    : volumeVisibilityProvider.Statistics;
            }
        }

        public static bool IsVolumeOcclusionPrototypeInstalled
        {
            get { return volumeVisibilityProvider != null; }
        }
#endif

        /// <summary>
        /// Session-only qualification control. It is deliberately not stored
        /// in SettingsManager or a user settings file.
        /// </summary>
        public static bool VisibilityOcclusionEnabledForDiagnostics
        {
            get { return visibilityOcclusionEnabledForDiagnostics; }
        }

        public static void SetVisibilityOcclusionEnabledForDiagnostics(bool enabled)
        {
            if (visibilityOcclusionEnabledForDiagnostics == enabled)
                return;
            visibilityOcclusionEnabledForDiagnostics = enabled;
            if (visibilityManager != null && !visibilityManager.IsDisposed)
                visibilityManager.InvalidateAll();
        }

        /// <summary>Invalidate cached proofs when stock streaming changes.</summary>
        public static void InvalidateVisibility()
        {
            if (visibilityManager != null && !visibilityManager.IsDisposed)
                visibilityManager.InvalidateAll();
        }

        public static Shader GetTerrainShader()
        {
            return IsActive ? FindSupportedShader(TerrainShaderName) : null;
        }

        public static Shader GetStaticShader()
        {
            return IsActive ? FindSupportedShader(StaticShaderName) : null;
        }

        public static string GetExteriorH1ShaderName()
        {
            return GetExteriorH1ShaderName(IsActive);
        }

        public static string GetExteriorH1ShaderName(bool profileActive)
        {
            return profileActive
                ? ExteriorH1ShaderName
                : PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderName;
        }

        public static string GetExteriorH1ShaderSemanticVersion()
        {
            return GetExteriorH1ShaderSemanticVersion(IsActive);
        }

        public static string GetExteriorH1ShaderSemanticVersion(bool profileActive)
        {
            return profileActive
                ? PortableRuntimeV2ExteriorOpaqueMaterialContract.RK3326ShaderSemanticVersion
                : PortableRuntimeV2ExteriorOpaqueMaterialContract.ShaderSemanticVersion;
        }

        public static Shader GetBillboardShader()
        {
            bool profileActive = IsActive;
            if (!profileActive || !DaggerfallUnity.HasInstance)
                return null;

            MaterialReader materialReader = DaggerfallUnity.Instance.MaterialReader;
            bool hasMaterialReader = materialReader != null;
            bool generateNormals = hasMaterialReader && materialReader.GenerateNormals;
            if (!ShouldUseRK3326BillboardShader(
                profileActive,
                DaggerfallUnity.Settings.GeneralBillboardShadows,
                DaggerfallUnity.Settings.AssetInjection,
                hasMaterialReader,
                generateNormals))
                return null;

            return FindSupportedShader(BillboardShaderName);
        }

        public static Shader GetBillboardShader(int archive)
        {
            if (IsNatureTextureArchive(archive) && !IsNatureExperimentActive)
                return null;

            return GetBillboardShader();
        }

        public static bool ShouldUseRK3326BillboardShader(
            bool profileActive,
            bool generalBillboardShadows,
            bool assetInjectionEnabled,
            bool hasMaterialReader,
            bool generateNormals)
        {
            return profileActive && !generalBillboardShadows && !assetInjectionEnabled &&
                hasMaterialReader && !generateNormals;
        }

        public static Shader GetBillboardBatchShader()
        {
            bool profileActive = IsActive;
            if (!profileActive || !DaggerfallUnity.HasInstance)
                return null;

            MaterialReader materialReader = DaggerfallUnity.Instance.MaterialReader;
            bool hasMaterialReader = materialReader != null;
            bool generateNormals = hasMaterialReader && materialReader.GenerateNormals;
            if (!ShouldUseRK3326BillboardBatchShader(
                profileActive,
                DaggerfallUnity.Settings.NatureBillboardShadows,
                DaggerfallUnity.Settings.AssetInjection,
                hasMaterialReader,
                generateNormals))
                return null;

            return FindSupportedShader(BillboardBatchShaderName);
        }

        public static Shader GetBillboardBatchShader(int archive)
        {
            if (IsNatureTextureArchive(archive) && !IsNatureExperimentActive)
                return null;

            return GetBillboardBatchShader();
        }

        public static Shader GetBillboardBatchShader(int archive, bool exteriorCityNatureBatch)
        {
            if (IsNatureTextureArchive(archive) &&
                !IsNatureExperimentActive &&
                !exteriorCityNatureBatch &&
                !ShouldUseRK3326NatureBillboardBatchTorchLighting(IsActive, archive))
                return null;

            return GetBillboardBatchShader();
        }

        public static bool ShouldUseRK3326NatureBillboardBatchTorchLighting(bool profileActive, int archive)
        {
            return profileActive && IsNatureTextureArchive(archive);
        }

        public static bool ShouldUseRK3326BillboardBatchShader(
            bool profileActive,
            bool natureBillboardShadows,
            bool assetInjectionEnabled,
            bool hasMaterialReader,
            bool generateNormals)
        {
            return profileActive && !natureBillboardShadows && !assetInjectionEnabled &&
                hasMaterialReader && !generateNormals;
        }

        public static bool ShouldUseRK3326BillboardShaderForArchive(
            bool profileActive,
            int archive,
            bool developmentNatureOptIn,
            bool generalBillboardShadows,
            bool assetInjectionEnabled,
            bool hasMaterialReader,
            bool generateNormals)
        {
            if (IsNatureTextureArchive(archive) &&
                !ShouldUseRK3326NatureExperiment(profileActive, developmentNatureOptIn))
                return false;

            return ShouldUseRK3326BillboardShader(
                profileActive,
                generalBillboardShadows,
                assetInjectionEnabled,
                hasMaterialReader,
                generateNormals);
        }

        public static bool ShouldUseRK3326BillboardBatchShaderForArchive(
            bool profileActive,
            int archive,
            bool developmentNatureOptIn,
            bool natureBillboardShadows,
            bool assetInjectionEnabled,
            bool hasMaterialReader,
            bool generateNormals)
        {
            if (IsNatureTextureArchive(archive) &&
                !ShouldUseRK3326NatureExperiment(profileActive, developmentNatureOptIn))
                return false;

            return ShouldUseRK3326BillboardBatchShader(
                profileActive,
                natureBillboardShadows,
                assetInjectionEnabled,
                hasMaterialReader,
                generateNormals);
        }

        public static bool IsTerrainShaderAvailable
        {
            get { return FindSupportedShader(TerrainShaderName) != null; }
        }

        /// <summary>
        /// Called by the persistent DaggerfallUnity coordinator. This keeps
        /// quality overrides in force after stock settings and scene changes.
        /// </summary>
        public static void Initialize()
        {
            nextQualityRefreshTime = 0f;
            bool active = IsActive;
            ApplyCameraRenderingPathForProfile(Camera.main, active);
            ApplyNow();
        }

        public static void Tick(float unscaledTime)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            PortableRuntimeV2FpsBottleneckDiagnostics.Tick(unscaledTime, exteriorTierManager,
                exteriorTierRegistrationQueueCount, trackedExteriorTierTargetCount);
#endif

            TickExteriorDistanceTiers(unscaledTime);
#if UNITY_EDITOR
            BeginEditorTierTickStage("profile-visibility-tick");
#endif
            TickVisibility(unscaledTime);
#if UNITY_EDITOR
            CompleteEditorTierTickStage("profile-visibility-tick");
            BeginEditorTierTickStage("profile-post-visibility");
#endif
#if UNITY_EDITOR
            if (PortableRuntimeV2SpatialHlodController.IsEditorExperimentEnabled)
                PortableRuntimeV2SpatialHlodController.Tick(unscaledTime);
#endif
#if UNITY_EDITOR
            CompleteEditorTierTickStage("profile-post-visibility");
#endif

            if (unscaledTime < nextQualityRefreshTime)
                return;

#if UNITY_EDITOR
            BeginEditorTierTickStage("profile-quality-refresh");
#endif
            nextQualityRefreshTime = unscaledTime + 0.5f;
            bool active = IsActive;
            ApplyCameraRenderingPathForProfile(Camera.main, active);
            if (!active)
            {
#if UNITY_EDITOR
                CompleteEditorTierTickStage("profile-quality-refresh");
#endif
                return;
            }

            ApplyQualitySettings();
            ApplyTerrainQuality();
#if UNITY_EDITOR
            CompleteEditorTierTickStage("profile-quality-refresh");
#endif
        }

        /// <summary>
        /// Reapply immediately after stock code changes quality or shadow state.
        /// </summary>
        public static void ApplyNow()
        {
            bool active = IsActive;
            ApplyCameraRenderingPathForProfile(Camera.main, active);
            if (active)
                EnsureVisibilityManager();
            SynchronizeExteriorTierOwner(IsExteriorDistanceTiersActive);
            TickVisibility(Time.unscaledTime);
            if (!active)
                return;

            ApplyQualitySettings();
            ApplyTerrainQuality();
            nextQualityRefreshTime = Time.unscaledTime + 0.5f;
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
        private static void RecordExteriorTierRegistrationTrace(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            string eventName)
        {
            if (target == null)
                return;

            PortableRuntimeV2ExteriorTierRegistrationTrace.Record(
                target,
                eventName,
                target.HasPendingTierRegistrationCoroutineForDiagnostics);
        }
#endif

        /// <summary>
        /// Called by stock CombinedModels targets after their final block
        /// transform and initial climate materials are available. The owner
        /// retains only a fixed-capacity list so it can safely restore and
        /// re-register live targets when the RK profile is toggled.
        /// </summary>
        public static void RegisterCombinedModelsTierTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            if (target == null)
                return;

            target.RecordTierRegistrationRequestForDiagnostics();
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "profile-register-request");
#endif
            if (!target.IsAlive)
            {
                target.RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.TargetUnavailable);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "profile-target-unavailable");
#endif
                return;
            }

            int index = FindTrackedExteriorTierTarget(target);
            if (index < 0)
            {
                if (trackedExteriorTierTargetCount >= trackedExteriorTierTargets.Length)
                {
                    if (!exteriorTierCapacityWarningIssued)
                        PruneDeadTrackedExteriorTierTargets();

                    if (trackedExteriorTierTargetCount < trackedExteriorTierTargets.Length)
                        index = trackedExteriorTierTargetCount++;
                    else
                    {
                        if (!exteriorTierCapacityWarningIssued)
                        {
                            Debug.LogWarning("RK3326 exterior tier target registry is full; additional CombinedModels targets remain on the stock renderer.");
                            exteriorTierCapacityWarningIssued = true;
                        }
                        target.RecordTierRegistrationStateForDiagnostics(
                            PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.RegistryCapacityRejected);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                        RecordExteriorTierRegistrationTrace(target, "profile-registry-capacity-rejected");
#endif
                        return;
                    }
                }
                else
                    index = trackedExteriorTierTargetCount++;

                trackedExteriorTierTargets[index] = target;
                registeredExteriorTierTargets[index] = false;

                queuedExteriorTierTargets[index] = false;
            }

            target.RecordTierRegistrationStateForDiagnostics(
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.Tracked);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "profile-tracked");
#endif

            if (!IsExteriorDistanceTiersActive)
            {
                target.RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ConfigurationGateDisabled);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "profile-configuration-disabled");
#endif
                SynchronizeExteriorTierOwner(false);
                return;
            }

            if (!exteriorTierOwnerActive && !TryActivateExteriorTierOwner())
            {
                target.RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.OwnerActivationFailed);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "profile-owner-activation-failed");
#endif
                return;
            }

            EnqueueExteriorTierTargetAt(index);
        }

        /// <summary>
        /// Removes a disabled/destroyed stock target from the bounded owner.
        /// The target performs its own idempotent restoration in its lifecycle
        /// callback if manager restoration was refused due to an ownership
        /// conflict.
        /// </summary>
        public static void UnregisterCombinedModelsTierTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            bool destroyed)
        {
            if (ReferenceEquals(target, null))
                return;

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, destroyed
                ? "profile-unregister-destroyed-begin"
                : "profile-unregister-disabled-begin");
#endif

            int index = FindTrackedExteriorTierTarget(target);
            RemoveQueuedExteriorTierTarget(target, index);
            if (visibilityManager != null)
                visibilityManager.Unregister(target);
            if (index >= 0 && registeredExteriorTierTargets[index] && exteriorTierManager != null)
            {
                string error;
                if (exteriorTierManager.Unregister(target, out error) ||
                    error == "The exact target instance is not registered.")
                    registeredExteriorTierTargets[index] = false;
            }

            // OnDisable also removes the active registration. OnEnable will
            // add it again after the object's final transform is established.
            if (destroyed || !target.isActiveAndEnabled)
                RemoveTrackedExteriorTierTargetAt(index);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "profile-unregister-complete");
#endif
        }

        /// <summary>
        /// Temporarily releases manager ownership around stock climate or
        /// dungeon material replacement without dropping lifecycle tracking.
        /// </summary>
        public static void SuspendCombinedModelsTierTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            if (ReferenceEquals(target, null))
                return;

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "profile-suspend-begin");
#endif

            if (visibilityManager != null)
                visibilityManager.Suspend(target);

            int index = FindTrackedExteriorTierTarget(target);
            // A pending request has no tier ownership to release. Keep an
            // admitted slot through the synchronous stock material swap; the
            // next profile Update sees the completed sharedMaterials state.
            // Disable and destroy still remove queued targets through Unregister.
            bool keepAdmittedRegistration =
                index >= 0 &&
                queuedExteriorTierTargets[index] &&
                !registeredExteriorTierTargets[index] &&
                exteriorTierOwnerActive &&
                exteriorTierManager != null &&
                target.IsAlive;
            if (!keepAdmittedRegistration)
                RemoveQueuedExteriorTierTarget(target, index);
            if (exteriorTierManager == null ||
                index < 0 || !registeredExteriorTierTargets[index])
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "profile-suspend-complete-unregistered");
#endif
                return;
            }

            string error;
            if (exteriorTierManager.Unregister(target, out error) ||
                error == "The exact target instance is not registered.")
                registeredExteriorTierTargets[index] = false;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "profile-suspend-complete");
#endif
        }

        public static void RegisterStaticGeometryVisibilityTarget(
            PortableRuntimeV2StaticGeometryVisibilityTarget target)
        {
            if (target == null || !target.IsAlive)
                return;
            EnsureVisibilityManager();
            if (visibilityManager != null && !visibilityManager.IsDisposed)
                visibilityManager.Register(target);
        }

        public static void UnregisterStaticGeometryVisibilityTarget(
            PortableRuntimeV2StaticGeometryVisibilityTarget target)
        {
            if (ReferenceEquals(target, null) || visibilityManager == null || visibilityManager.IsDisposed)
                return;
            visibilityManager.Unregister(target);
        }

        public static void SuspendStaticGeometryVisibilityTarget(
            PortableRuntimeV2StaticGeometryVisibilityTarget target)
        {
            if (ReferenceEquals(target, null) || visibilityManager == null || visibilityManager.IsDisposed)
                return;
            visibilityManager.Suspend(target);
        }

        private static void TickVisibility(float unscaledTime)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Visibility))
            {
#endif

            bool enabled = IsActive && visibilityOcclusionEnabledForDiagnostics;
            if (IsActive)
                EnsureVisibilityManager();
            if (visibilityManager != null && !visibilityManager.IsDisposed)
                visibilityManager.Tick(Camera.main, unscaledTime, enabled);
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static void EnsureVisibilityManager()
        {
            if (visibilityManager == null || visibilityManager.IsDisposed)
            {
#if UNITY_EDITOR
                visibilityProvider = null;
                volumeVisibilityProvider = new PortableRuntimeV2OcclusionVolumeProvider();
                visibilityManager = new PortableRuntimeV2VisibilityManager(
                    volumeVisibilityProvider,
                    PortableRuntimeV2VisibilityManagerSettings.Default);
#else
                visibilityProvider = new PortableRuntimeV2SoftwareOcclusionProvider();
                visibilityManager = new PortableRuntimeV2VisibilityManager(
                    visibilityProvider,
                    PortableRuntimeV2VisibilityManagerSettings.Default);
#endif
            }

            if (!visibilityPreCullListenerRegistered)
            {
                Camera.onPreCull += VisibilityOwner_OnCameraPreCull;
                visibilityPreCullListenerRegistered = true;
            }
            if (!visibilitySceneListenerRegistered)
            {
                SceneManager.sceneUnloaded += VisibilityOwner_OnSceneUnloaded;
                visibilitySceneListenerRegistered = true;
            }
            SetFloatingOriginListener(true);
        }

        private static void VisibilityOwner_OnCameraPreCull(Camera camera)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.PreCull))
            {
#endif

            if (visibilityManager == null || visibilityManager.IsDisposed || camera != Camera.main)
                return;
            bool enabled = IsActive && visibilityOcclusionEnabledForDiagnostics;
            if (!visibilityManager.IsCurrentCameraReady(camera))
                visibilityManager.Tick(camera, Time.unscaledTime, enabled);
            visibilityManager.ValidateCameraBeforeCull(
                camera,
                enabled);
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static void VisibilityOwner_OnSceneUnloaded(Scene scene)
        {
            if (visibilityManager != null && !visibilityManager.IsDisposed)
                visibilityManager.InvalidateAll();
        }

        private static void TickExteriorDistanceTiers(float unscaledTime)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Owner))
            {
#endif

            bool shouldBeActive = IsExteriorDistanceTiersActive;
#if UNITY_EDITOR
            BeginEditorTierTickStage("owner-sync");
#endif
            SynchronizeExteriorTierOwner(shouldBeActive);
#if UNITY_EDITOR
            CompleteEditorTierTickStage("owner-sync");
#endif
            if (!exteriorTierOwnerActive || exteriorTierManager == null)
                return;

#if UNITY_EDITOR
            BeginEditorTierTickStage("pending-far-build");
#endif
            ProcessPendingExteriorFarBuild();
#if UNITY_EDITOR
            CompleteEditorTierTickStage("pending-far-build");
            BeginEditorTierTickStage("tier-registration-drain");
#endif
            ProcessExteriorTierRegistrationQueue();
            RetryUnregisteredExteriorTierTargets(unscaledTime);
#if UNITY_EDITOR
            CompleteEditorTierTickStage("tier-registration-drain");
#endif
            Camera camera = Camera.main;
#if UNITY_EDITOR
            BeginEditorTierTickStage("tier-evaluate");
#endif
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            if (!PortableRuntimeV2FpsBottleneckDiagnostics.FreezeEvaluation)
#endif
            exteriorTierManager.Evaluate(camera, unscaledTime);
#if UNITY_EDITOR
            CompleteEditorTierTickStage("tier-evaluate");
#endif
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static void ProcessPendingExteriorFarBuild()
        {
            if (!exteriorTierOwnerActive)
                return;

            // FAR mesh generation is bounded to one target at a time, but a
            // build costs 30-50 ms. Running one every frame turns a city pan
            // into a sustained 10-15 FPS stretch. Rate-limit the queue; the
            // stock renderer stays visible until its validated proxy is ready.
            float now = Time.realtimeSinceStartup;
            if (now < nextFarBuildAllowed)
                return;
            if (PortableRuntimeV2StockCombinedModelsTierTarget.ProcessOnePendingFarBuild())
                nextFarBuildAllowed = now + FarBuildIntervalSeconds();
        }

        private static float nextFarBuildAllowed;

        private static float FarBuildIntervalSeconds()
        {
            const float fallback = 0.20f;
            string value = Environment.GetEnvironmentVariable("DFU_FAR_BUILD_INTERVAL_MS");
            float milliseconds;
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out milliseconds))
                return Mathf.Clamp(milliseconds, 0f, 2000f) * 0.001f;
            return fallback;
        }

        internal static void RequestExteriorTierReapplication()
        {
            if (!exteriorTierOwnerActive || exteriorTierManager == null || exteriorTierManager.IsDisposed)
                return;

            exteriorTierManager.RequestCurrentTierReapplication();
        }

        /// <summary>
        /// Applies the FAR distance boundary after a slider change. The manager
        /// captured the old boundary at construction, so the update is applied
        /// in place: targets keep their registration and no proxy is rebuilt.
        /// </summary>
        internal static void RequestExteriorTierSettingsRefresh()
        {
            if (!exteriorTierOwnerActive || exteriorTierManager == null ||
                exteriorTierManager.IsDisposed || !IsExteriorDistanceTiersActive)
                return;

            /* Update the boundary in place. Tearing the owner down restored
             * every target to stock and rebuilt each proxy at 0.2 s apiece,
             * which stalled a city for minutes after a slider change. */
            exteriorTierManager.UpdateFarDistanceMeters(
                PortableRuntimeV2DeviceOptimizationSettings.FarStartDistanceMeters);
            exteriorTierManager.UpdateDetailBlockBudget(
                PortableRuntimeV2DeviceOptimizationSettings.FarDetailBlockBudget);
        }

        private static void SynchronizeExteriorTierOwner(bool shouldBeActive)
        {
            if (!shouldBeActive)
            {
                if (exteriorTierOwnerActive || exteriorTierManager != null)
                    PortableRuntimeV2SpatialHlodController.RestoreBeforeTierOwnerShutdown();
                exteriorTierOwnerActive = false;
                TryDisposeExteriorTierManager();
                return;
            }

            if (exteriorTierOwnerActive)
                return;

#if UNITY_EDITOR
            PortableRuntimeV2SpatialHlodController.PrepareForTierOwnerActivation();
#endif

            if (!TryActivateExteriorTierOwner())
                return;
        }

        private static bool TryActivateExteriorTierOwner()
        {
            long activateStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!IsExteriorDistanceTiersActive)
                return false;

            if (exteriorTierManager == null || exteriorTierManager.IsDisposed)
            {
                exteriorTierManager = null;
                ClearExteriorTierRegistrationFlags();
            }
            else if (!TryDisposeExteriorTierManager())
            {
                return false;
            }

            if (exteriorTierManager == null)
            {
                exteriorTierManager = new PortableRuntimeV2ScreenSpaceTierManager(
                    PortableRuntimeV2ScreenSpaceTierSettings.ForCurrentPreferences());
                exteriorTierManager.UpdateDetailBlockBudget(
                    PortableRuntimeV2DeviceOptimizationSettings.FarDetailBlockBudget);
            }
            EnsureVisibilityManager();

            SetFloatingOriginListener(true);
            SetExteriorTierSceneListener(true);
            exteriorTierOwnerActive = true;
            exteriorTierRestoreWarningIssued = false;
            PortableRuntimeV2FarHealth.Reset();

            QueueUnregisteredExteriorTierTargets();

            double activateMs = (System.Diagnostics.Stopwatch.GetTimestamp() - activateStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;
            UnityEngine.Debug.Log("[PRV2 LOAD] tier-activate tracked=" +
                trackedExteriorTierTargetCount.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                " ms=" + activateMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));

            return true;
        }

        private static bool TryDisposeExteriorTierManager()
        {
            if (exteriorTierRestoreWarningIssued && Time.unscaledTime < nextExteriorTierRestoreRetryTime)
                return false;

            if (exteriorTierManager == null)
            {
                ClearExteriorTierRegistrationFlags();
                exteriorTierRestoreWarningIssued = false;
                SetFloatingOriginListener(visibilityManager != null && !visibilityManager.IsDisposed);
                SetExteriorTierSceneListener(false);
                return true;
            }

            string error;
            if (exteriorTierManager.TryDispose(out error))
            {
                exteriorTierManager = null;
                ClearExteriorTierRegistrationFlags();
                exteriorTierRestoreWarningIssued = false;
                nextExteriorTierRestoreRetryTime = 0f;
                SetFloatingOriginListener(visibilityManager != null && !visibilityManager.IsDisposed);
                SetExteriorTierSceneListener(false);
                return true;
            }

            if (!exteriorTierRestoreWarningIssued)
                Debug.LogWarning("RK3326 exterior tier owner could not safely restore and dispose; it will retry periodically.");
            exteriorTierRestoreWarningIssued = true;
            nextExteriorTierRestoreRetryTime = Time.unscaledTime + 0.5f;
            return false;
        }

        private static void RegisterExteriorTierTargetAt(int index)
        {
            if (!exteriorTierOwnerActive || exteriorTierManager == null ||
                index < 0 || index >= trackedExteriorTierTargetCount ||
                registeredExteriorTierTargets[index])
                return;

            PortableRuntimeV2StockCombinedModelsTierTarget target = trackedExteriorTierTargets[index];
            if (target == null || !target.IsAlive)
                return;

            target.RecordTierManagerRegistrationAttemptForDiagnostics();
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "manager-attempt");
#endif
            string error;
            if (exteriorTierManager.Register(target, out error))
            {
                registeredExteriorTierTargets[index] = true;
                target.RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ManagerAccepted);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "manager-accepted");
#endif
                // Register visibility after the tier owner has captured its
                // stock renderer and current selected representation.
                if (visibilityManager != null)
                    visibilityManager.Register(target);
                return;
            }

            target.RecordTierRegistrationStateForDiagnostics(
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ManagerRejected,
                error);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "manager-rejected");
#endif

            // The FAR Tier gate remains authoritative. When an opted-in
            // Universal RMB target is present, collect the full slot-level
            // rejection once so that its exact package lease can only proceed
            // when every Tier rejection belongs to catalog-pinned stock
            // dynamic-window slots.
            if (PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget hybridTarget =
                    target.GetComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (hybridTarget != null && hybridTarget.NeedsStockTierRejectionInspection)
                {
                    PortableRuntimeV2StockCombinedModelsFarFailureReport report;
                    target.TryInspectTierEligibilityForHybridFallback(out report);
                    hybridTarget.OnStockTierRegistrationRejected(report);
                }
            }
        }

        private static void QueueUnregisteredExteriorTierTargets()
        {
            PruneDeadTrackedExteriorTierTargets();
            for (int i = 0; i < trackedExteriorTierTargetCount;)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget target = trackedExteriorTierTargets[i];
                if (target == null || !target.IsAlive)
                {
                    RemoveTrackedExteriorTierTargetAt(i);
                    continue;
                }

                if (!registeredExteriorTierTargets[i])
                    EnqueueExteriorTierTargetAt(i);
                i++;
            }
        }

        private static void EnqueueExteriorTierTargetAt(int index)
        {
            if (!exteriorTierOwnerActive || index < 0 || index >= trackedExteriorTierTargetCount)
                return;

            if (registeredExteriorTierTargets[index] || queuedExteriorTierTargets[index])
            {
                PortableRuntimeV2StockCombinedModelsTierTarget existingTarget =
                    trackedExteriorTierTargets[index];
                if (existingTarget != null)
                {
                    existingTarget.RecordTierRegistrationStateForDiagnostics(
                        registeredExteriorTierTargets[index]
                            ? PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.ManagerAccepted
                            : PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.Queued);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                    RecordExteriorTierRegistrationTrace(existingTarget,
                        registeredExteriorTierTargets[index]
                            ? "queue-already-manager-registered"
                            : "queue-already-queued");
#endif
                }
                return;
            }

            PortableRuntimeV2StockCombinedModelsTierTarget target = trackedExteriorTierTargets[index];
            if (target == null || !target.IsAlive)
                return;

            if (exteriorTierRegistrationQueueCount >= exteriorTierRegistrationQueue.Length)
            {
                PruneDeadTrackedExteriorTierTargets();
                CompactExteriorTierRegistrationQueue();
                index = FindTrackedExteriorTierTarget(target);
                if (index < 0 || registeredExteriorTierTargets[index] ||
                    queuedExteriorTierTargets[index])
                    return;
            }
            if (exteriorTierRegistrationQueueCount >= exteriorTierRegistrationQueue.Length)
            {
                target.RecordTierRegistrationStateForDiagnostics(
                    PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.QueueCapacityRejected);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "queue-capacity-rejected");
#endif
                return;
            }

            int tail = (exteriorTierRegistrationQueueHead + exteriorTierRegistrationQueueCount) %
                exteriorTierRegistrationQueue.Length;
            exteriorTierRegistrationQueue[tail] = target;
            exteriorTierRegistrationQueueCount++;
            queuedExteriorTierTargets[index] = true;
            target.RecordTierRegistrationStateForDiagnostics(
                PortableRuntimeV2ExteriorTierRegistrationDiagnosticState.Queued);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "queue-enqueued");
#endif
        }

        private static float nextExteriorTierRegistrationRetry;

        /// <summary>
        /// A rejected registration (renderer disabled for a frame, materials
        /// mid-swap, a transient ownership conflict) used to be permanent: the
        /// target stayed tracked, unregistered and unreferenced, so that block
        /// lost tier and FAR management for the whole location.
        /// </summary>
        private static void RetryUnregisteredExteriorTierTargets(float unscaledTime)
        {
            if (!exteriorTierOwnerActive || exteriorTierManager == null ||
                unscaledTime < nextExteriorTierRegistrationRetry)
                return;
            nextExteriorTierRegistrationRetry = unscaledTime + 2f;
            for (int i = 0; i < trackedExteriorTierTargetCount; i++)
            {
                if (registeredExteriorTierTargets[i] ||
                    queuedExteriorTierTargets[i])
                    continue;
                PortableRuntimeV2StockCombinedModelsTierTarget target =
                    trackedExteriorTierTargets[i];
                if (target == null || !target.IsAlive)
                    continue;
                EnqueueExteriorTierTargetAt(i);
            }
        }

        private static void ProcessExteriorTierRegistrationQueue()
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Registration))
            {
#endif

            int processed = 0;
            while (exteriorTierRegistrationQueueCount > 0 &&
                processed < MaximumExteriorTierRegistrationsPerUpdate)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget target =
                    exteriorTierRegistrationQueue[exteriorTierRegistrationQueueHead];
                exteriorTierRegistrationQueue[exteriorTierRegistrationQueueHead] = null;
                exteriorTierRegistrationQueueHead =
                    (exteriorTierRegistrationQueueHead + 1) % exteriorTierRegistrationQueue.Length;
                exteriorTierRegistrationQueueCount--;
                processed++;

                if (ReferenceEquals(target, null))
                    continue;

                int index = FindTrackedExteriorTierTarget(target);
                if (index < 0)
                    continue;
                queuedExteriorTierTargets[index] = false;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "queue-dequeued");
#endif

                if (target == null || !target.IsAlive)
                {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                    RecordExteriorTierRegistrationTrace(target, "queue-target-unavailable");
#endif
                    RemoveTrackedExteriorTierTargetAt(index);
                    continue;
                }

                RegisterExteriorTierTargetAt(index);
            }
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static void CompactExteriorTierRegistrationQueue()
        {
            int originalCount = exteriorTierRegistrationQueueCount;
            int writeCount = 0;
            for (int readOffset = 0; readOffset < originalCount; readOffset++)
            {
                int sourceIndex = (exteriorTierRegistrationQueueHead + readOffset) %
                    exteriorTierRegistrationQueue.Length;
                PortableRuntimeV2StockCombinedModelsTierTarget target =
                    exteriorTierRegistrationQueue[sourceIndex];
                exteriorTierRegistrationQueue[sourceIndex] = null;

                int trackedIndex = ReferenceEquals(target, null)
                    ? -1
                    : FindTrackedExteriorTierTarget(target);
                if (trackedIndex < 0 || target == null || !target.IsAlive ||
                    registeredExteriorTierTargets[trackedIndex])
                {
                    if (trackedIndex >= 0)
                        queuedExteriorTierTargets[trackedIndex] = false;
                    continue;
                }

                int destinationIndex = (exteriorTierRegistrationQueueHead + writeCount) %
                    exteriorTierRegistrationQueue.Length;
                exteriorTierRegistrationQueue[destinationIndex] = target;
                queuedExteriorTierTargets[trackedIndex] = true;
                writeCount++;
            }

            exteriorTierRegistrationQueueCount = writeCount;
            if (writeCount == 0)
                exteriorTierRegistrationQueueHead = 0;
        }

        private static void PruneDeadTrackedExteriorTierTargets()
        {
            for (int i = 0; i < trackedExteriorTierTargetCount;)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget target = trackedExteriorTierTargets[i];
                if (target != null && target.IsAlive)
                {
                    i++;
                    continue;
                }

                if (registeredExteriorTierTargets[i] && exteriorTierManager != null &&
                    !ReferenceEquals(target, null))
                {
                    string error;
                    if (exteriorTierManager.Unregister(target, out error) ||
                        error == "The exact target instance is not registered.")
                        registeredExteriorTierTargets[i] = false;
                }
                RemoveTrackedExteriorTierTargetAt(i);
            }
        }

        private static void RemoveQueuedExteriorTierTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            int trackedIndex)
        {
            if (trackedIndex >= 0 && trackedIndex < trackedExteriorTierTargetCount)
            {
                bool wasQueued = queuedExteriorTierTargets[trackedIndex];
                queuedExteriorTierTargets[trackedIndex] = false;
                if (!ReferenceEquals(target, null))
                {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                    RecordExteriorTierRegistrationTrace(target, wasQueued
                        ? "queue-remove-flag-cleared"
                        : "queue-remove-flag-already-clear");
#endif
                }
            }
            if (ReferenceEquals(target, null) || exteriorTierRegistrationQueueCount == 0)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                if (!ReferenceEquals(target, null))
                    RecordExteriorTierRegistrationTrace(target, "queue-remove-no-entry");
#endif
                return;
            }

            int removeOffset = -1;
            for (int offset = 0; offset < exteriorTierRegistrationQueueCount; offset++)
            {
                int queueIndex = (exteriorTierRegistrationQueueHead + offset) %
                    exteriorTierRegistrationQueue.Length;
                if (ReferenceEquals(exteriorTierRegistrationQueue[queueIndex], target))
                {
                    removeOffset = offset;
                    break;
                }
            }
            if (removeOffset < 0)
            {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
                RecordExteriorTierRegistrationTrace(target, "queue-remove-target-not-found");
#endif
                return;
            }

            for (int offset = removeOffset; offset < exteriorTierRegistrationQueueCount - 1; offset++)
            {
                int destinationIndex = (exteriorTierRegistrationQueueHead + offset) %
                    exteriorTierRegistrationQueue.Length;
                int sourceIndex = (exteriorTierRegistrationQueueHead + offset + 1) %
                    exteriorTierRegistrationQueue.Length;
                exteriorTierRegistrationQueue[destinationIndex] =
                    exteriorTierRegistrationQueue[sourceIndex];
            }

            int tail = (exteriorTierRegistrationQueueHead + exteriorTierRegistrationQueueCount - 1) %
                exteriorTierRegistrationQueue.Length;
            exteriorTierRegistrationQueue[tail] = null;
            exteriorTierRegistrationQueueCount--;
            if (exteriorTierRegistrationQueueCount == 0)
                exteriorTierRegistrationQueueHead = 0;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            RecordExteriorTierRegistrationTrace(target, "queue-remove-entry-removed");
#endif
        }

        private static int FindTrackedExteriorTierTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            for (int i = 0; i < trackedExteriorTierTargetCount; i++)
            {
                if (ReferenceEquals(trackedExteriorTierTargets[i], target))
                    return i;
            }
            return -1;
        }

        private static void RemoveTrackedExteriorTierTargetAt(int index)
        {
            if (index < 0 || index >= trackedExteriorTierTargetCount)
                return;

            PortableRuntimeV2StockCombinedModelsTierTarget target = trackedExteriorTierTargets[index];
            if (visibilityManager != null && !ReferenceEquals(target, null))
                visibilityManager.Unregister(target);
            RemoveQueuedExteriorTierTarget(trackedExteriorTierTargets[index], index);
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
            if (!ReferenceEquals(target, null))
                RecordExteriorTierRegistrationTrace(target, "profile-untracked");
#endif
            int last = --trackedExteriorTierTargetCount;
            trackedExteriorTierTargets[index] = trackedExteriorTierTargets[last];
            registeredExteriorTierTargets[index] = registeredExteriorTierTargets[last];

            queuedExteriorTierTargets[index] = queuedExteriorTierTargets[last];
            trackedExteriorTierTargets[last] = null;
            registeredExteriorTierTargets[last] = false;

            queuedExteriorTierTargets[last] = false;
            if (trackedExteriorTierTargetCount < trackedExteriorTierTargets.Length)
                exteriorTierCapacityWarningIssued = false;
        }

        private static void ClearExteriorTierRegistrationFlags()
        {
            for (int i = 0; i < trackedExteriorTierTargetCount; i++)
                registeredExteriorTierTargets[i] = false;
        }

        private static void SetFloatingOriginListener(bool listen)
        {
            if (listen == floatingOriginListenerRegistered)
                return;

            if (listen)
                FloatingOrigin.OnPositionUpdate += ExteriorTierOwner_OnFloatingOriginPositionUpdate;
            else
                FloatingOrigin.OnPositionUpdate -= ExteriorTierOwner_OnFloatingOriginPositionUpdate;

            floatingOriginListenerRegistered = listen;
        }

        private static void SetExteriorTierSceneListener(bool listen)
        {
            if (listen == exteriorTierSceneListenerRegistered)
                return;

            if (listen)
                SceneManager.sceneUnloaded += ExteriorTierOwner_OnSceneUnloaded;
            else
                SceneManager.sceneUnloaded -= ExteriorTierOwner_OnSceneUnloaded;

            exteriorTierSceneListenerRegistered = listen;
        }

        private static void ExteriorTierOwner_OnFloatingOriginPositionUpdate(Vector3 worldOffset)
        {
            if (exteriorTierManager != null)
                exteriorTierManager.ApplyWorldOffset(worldOffset);
            if (visibilityManager != null)
                visibilityManager.InvalidateAll();
        }

        private static void ExteriorTierOwner_OnSceneUnloaded(Scene scene)
        {
            long unloadStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            exteriorTierOwnerActive = false;
            if (!TryDisposeExteriorTierManager())
                return;

            if (IsExteriorDistanceTiersActive)
                TryActivateExteriorTierOwner();

            double unloadMs = (System.Diagnostics.Stopwatch.GetTimestamp() - unloadStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (unloadMs >= 10.0)
            {
                UnityEngine.Debug.Log("[PRV2 LOAD] scene-unload ms=" +
                    unloadMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// RK3326 materials provide a single ForwardBase pass. Keep the game
        /// camera on Forward while the profile owns rendering, then restore the
        /// camera's original path when the profile is disabled or the camera is
        /// replaced. The stock renderer selection is otherwise left intact.
        /// </summary>
        public static void ApplyCameraRenderingPathForProfile(
            Camera camera,
            bool profileActive)
        {
            if (!profileActive)
            {
                RestoreProfileCameraRenderingPath();
                return;
            }

            if (camera == null)
                return;

            if (profileCamera != camera)
            {
                RestoreProfileCameraRenderingPath();
                profileCamera = camera;
                profileCameraOriginalRenderingPath = camera.renderingPath;
                ownsProfileCameraRenderingPath = true;
            }

            if (camera.renderingPath != RenderingPath.Forward)
                camera.renderingPath = RenderingPath.Forward;
        }

        private static void RestoreProfileCameraRenderingPath()
        {
            if (ownsProfileCameraRenderingPath && profileCamera != null &&
                profileCamera.renderingPath == RenderingPath.Forward)
            {
                profileCamera.renderingPath = profileCameraOriginalRenderingPath;
            }

            profileCamera = null;
            ownsProfileCameraRenderingPath = false;
        }

        public static void ReapplyShadowQuality()
        {
            if (!IsActive)
                return;

            SettingsManager settings = DaggerfallUnity.Settings;
            QualitySettings.shadows = settings.RK3326RealtimeShadows ? ShadowQuality.HardOnly : ShadowQuality.Disable;
            QualitySettings.shadowResolution = ShadowResolution.Low;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowDistance = Mathf.Clamp(settings.RK3326ShadowDistance, 0f, 80f);
        }

        public static float GetTerrainPixelError(float terrainCenterDistance, SettingsManager settings)
        {
            if (settings == null)
                return 5f;

            return GetTerrainPixelError(
                terrainCenterDistance,
                settings.RK3326TerrainNearPixelError,
                settings.RK3326TerrainMidPixelError,
                settings.RK3326TerrainFarPixelError,
                settings.RK3326TerrainMidDistance,
                settings.RK3326TerrainFarDistance);
        }

        public static float GetTerrainPixelError(
            float terrainCenterDistance,
            float nearPixelError,
            float midPixelError,
            float farPixelError,
            float midDistance,
            float farDistance)
        {
            float near = Mathf.Clamp(nearPixelError, 1f, 100f);
            float mid = Mathf.Clamp(midPixelError, 1f, 100f);
            float far = Mathf.Clamp(farPixelError, 1f, 100f);
            midDistance = Mathf.Max(1f, midDistance);
            farDistance = Mathf.Max(midDistance + 1f, farDistance);
            float distance = Mathf.Max(0f, terrainCenterDistance);

            if (distance < midDistance)
                return Mathf.Lerp(near, mid, distance / midDistance);
            if (distance < farDistance)
                return Mathf.Lerp(mid, far, (distance - midDistance) / (farDistance - midDistance));
            return far;
        }

        /// <summary>
        /// Replaces only the stock dungeon-water material on a runtime instance.
        /// The prefab/shared source material is never edited.
        /// </summary>
        public static bool ApplyDungeonWaterMaterial(GameObject waterObject)
        {
            if (!IsActive || waterObject == null)
                return false;

            Renderer renderer = waterObject.GetComponent<Renderer>();
            if (renderer == null)
                renderer = waterObject.GetComponentInChildren<Renderer>(true);
            if (renderer == null)
                return false;

            Material source = renderer.sharedMaterial;
            if (source == null || !source.HasProperty("_horizonColor") || !source.HasProperty("_transparency"))
                return false;

            if (dungeonWaterMaterial == null)
                dungeonWaterMaterial = CreateDungeonWaterMaterial(source);
            if (dungeonWaterMaterial == null)
                return false;

            return TryApplyDungeonWaterReplacement(renderer, dungeonWaterMaterial);
        }

        private static bool TryApplyDungeonWaterReplacement(Renderer renderer, Material replacementMaterial)
        {
            if (renderer == null || replacementMaterial == null)
                return false;

            renderer.sharedMaterial = replacementMaterial;
            if (renderer.sharedMaterial != replacementMaterial)
                return false;

            WaterBasic legacyWaterDriver = renderer.GetComponent<WaterBasic>();
            if (legacyWaterDriver != null)
                legacyWaterDriver.enabled = false;

            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        private static void ApplyQualitySettings()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            // The RK Terrain shader supplies the bounded custom Torch path.
            // If the shader or texture-array prerequisites are unavailable,
            // TerrainMaterialProvider falls back to stock and must retain the
            // active quality level's pixel-light budget for point-light coverage.
            if (IsTerrainShaderAvailable && TilemapTextureArrayTerrainMaterialProvider.IsSupported)
                QualitySettings.pixelLightCount = 0;
            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.softParticles = false;
            QualitySettings.softVegetation = false;
            QualitySettings.lodBias = Mathf.Clamp(settings.RK3326LodBias, 0.2f, 2.0f);
            QualitySettings.skinWeights = ToSkinWeights(settings.RK3326SkinWeights);
            ReapplyShadowQuality();
        }

        private static void ApplyTerrainQuality()
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Terrain[] terrains = Terrain.activeTerrains;
            SettingsManager settings = DaggerfallUnity.Settings;
            Vector3 cameraPosition = camera.transform.position;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || terrain.terrainData == null)
                    continue;

                Vector3 center = terrain.transform.position + terrain.terrainData.size * 0.5f;
                float dx = cameraPosition.x - center.x;
                float dz = cameraPosition.z - center.z;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                float pixelError = GetTerrainPixelError(distance, settings);
                if (Mathf.Abs(terrain.heightmapPixelError - pixelError) >= 0.25f)
                    terrain.heightmapPixelError = pixelError;
            }
        }

        private static SkinWeights ToSkinWeights(int value)
        {
            switch (value)
            {
                case 1: return SkinWeights.OneBone;
                case 4: return SkinWeights.FourBones;
                default: return SkinWeights.TwoBones;
            }
        }

        private static Material CreateDungeonWaterMaterial(Material source)
        {
            Shader shader = FindSupportedShader(DungeonWaterShaderName);
            if (shader == null)
                return null;

            Material material = new Material(shader);
            material.name = "DungeonWater [RK3326]";
            material.SetColor("_Color", source.GetColor("_horizonColor"));
            material.SetFloat("_Transparency", source.GetFloat("_transparency"));
            if (source.HasProperty("_WaveScale"))
                material.SetFloat("_WaveScale", source.GetFloat("_WaveScale"));
            if (source.HasProperty("WaveSpeed"))
                material.SetVector("_WaveSpeed", source.GetVector("WaveSpeed"));
            Texture bump = source.GetTexture("_BumpMap");
            if (bump != null)
                material.SetTexture("_BumpMap", bump);

            if (DaggerfallUnity.Settings.RK3326DungeonWaterWaves && bump != null)
            {
                material.SetFloat("_UseNormalMap", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.SetFloat("_UseNormalMap", 0f);
                material.DisableKeyword("_NORMALMAP");
            }

            return material;
        }

        private static Shader FindSupportedShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            return shader != null && shader.isSupported ? shader : null;
        }
    }
}
