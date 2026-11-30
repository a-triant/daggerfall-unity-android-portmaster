#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Editor-only, fail-closed Stock/Hybrid/Stock capture controller.
    /// It uses the existing Frame Work ProfilerRecorder and never writes
    /// player/camera transforms, WorldTime, saves, or production settings.
    /// </summary>
    [InitializeOnLoad]
    internal static partial class PortableRuntimeV2UniversalRmbAbaCaptureController
    {
        internal const int RequiredTargetCount = 67;
        internal const int RequiredHybridCount = 30;
        internal const int RequiredWindowCount = 30;
        internal const int WarmupFrames = 180;
        internal const int MeasuredFrames = 600;
        internal const int RequiredStableTransitionFrames = 30;
        internal const int MaxDynamicRendererObservations = 2048;
        internal const int MaxDynamicRendererDiffRows = 24;
        internal const int MaxActorIdentityDiffRows = 8;
        internal const string WindowObjectName =
            "PortableRuntimeV2 Universal RMB Dynamic Windows";
        internal const string LoaderResultSessionKey =
            "Codex.DFU.LoadLatest.Result";

        private const string MenuRoot =
            "Daggerfall Tools/Portable Runtime V2/Experiments/Universal RMB Live Qualification/";
        private const string StartMenu =
            MenuRoot + "Run Guarded Stock-Hybrid-Stock ProfilerRecorder A/B/A";
        private const string AbortMenu =
            MenuRoot + "Abort Guarded Stock-Hybrid-Stock ProfilerRecorder A/B/A";
        private const string PrepareMenu =
            MenuRoot + "Prepare Solid-Wall GodMode for Guarded A/B/A";
        private const string PrepareAwayMenu =
            MenuRoot + "Prepare Away GodMode for Guarded A/B/A";
        private const string ResultSessionKey =
            "PortableRuntimeV2.UniversalRmbAba.LastResult";
        private const double TransitionTimeoutSeconds = 45.0;
        private const double AbortRestoreTimeoutSeconds = 15.0;
        private const float PositionToleranceSquared = 0.0001f;
        private const float RotationToleranceDegrees = 0.02f;
        private const float ProjectionTolerance = 0.0001f;

        internal sealed class BenchmarkProfile
        {
            internal readonly string Id;
            internal readonly string SaveName;
            internal readonly string CharacterName;
            internal readonly int TargetCount;
            internal readonly int HybridCount;
            internal readonly int WindowCount;
            internal readonly int PartialV2Count;
            internal readonly int StockTierPresentationCount;
            internal readonly int DistanceCullingCount;
            internal readonly int NoAuthorityCount;

            internal BenchmarkProfile(
                string id,
                string saveName,
                string characterName,
                int targetCount,
                int hybridCount,
                int windowCount,
                int partialV2Count,
                int stockTierPresentationCount,
                int distanceCullingCount,
                int noAuthorityCount)
            {
                Id = id;
                SaveName = saveName;
                CharacterName = characterName;
                TargetCount = targetCount;
                HybridCount = hybridCount;
                WindowCount = windowCount;
                PartialV2Count = partialV2Count;
                StockTierPresentationCount = stockTierPresentationCount;
                DistanceCullingCount = distanceCullingCount;
                NoAuthorityCount = noAuthorityCount;
            }
        }

        private static readonly BenchmarkProfile SolidWallBenchmarkProfile =
            new BenchmarkProfile(
                "solid-wall", "ц", "Helseth S'tham", 67, 30, 30, 30, 30, 0, 7);
        private static readonly BenchmarkProfile AwayBenchmarkProfile =
            new BenchmarkProfile(
                "away", "away", "Helseth S'tham", 64, 28, 28, 28, 30, 0, 6);
        private static BenchmarkProfile activeBenchmarkProfile;

        private static int ExpectedTargetCount
        {
            get { return activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.TargetCount; }
        }

        internal static bool TryResolveBenchmarkProfile(
            string saveName,
            string characterName,
            out BenchmarkProfile profile)
        {
            profile = null;
            if (!string.Equals(characterName, "Helseth S'tham", StringComparison.Ordinal))
                return false;

            if (string.Equals(saveName, SolidWallBenchmarkProfile.SaveName, StringComparison.Ordinal))
                profile = SolidWallBenchmarkProfile;
            else if (string.Equals(saveName, AwayBenchmarkProfile.SaveName, StringComparison.Ordinal))
                profile = AwayBenchmarkProfile;

            return profile != null;
        }

        private static bool TryResolveSelectedBenchmarkProfile(
            string loaderResult,
            bool requirePassedLoad,
            out BenchmarkProfile profile,
            out string error)
        {
            profile = null;
            error = null;
            string saveName = SessionState.GetString(
                CodexStartAndLoadLatestSave.SaveNamePreferenceKey,
                string.Empty);
            string characterName = SessionState.GetString(
                CodexStartAndLoadLatestSave.CharacterPreferenceKey,
                string.Empty);
            if (!TryResolveBenchmarkProfile(saveName, characterName, out profile))
            {
                error = "selected save identity is not a supported RMB benchmark: saveName=" +
                    (saveName ?? "<null>") + "; character=" +
                    (characterName ?? "<null>");
                return false;
            }

            if (!requirePassedLoad)
                return true;

            int saveKey = SessionState.GetInt(
                CodexStartAndLoadLatestSave.SaveKeyPreferenceKey,
                -1);
            string expectedResultPrefix = "PASS; key=" +
                saveKey.ToString(CultureInfo.InvariantCulture) +
                "; saveName=" + profile.SaveName +
                "; character=" + profile.CharacterName + ";";
            if (saveKey < 0 || string.IsNullOrEmpty(loaderResult) ||
                !loaderResult.StartsWith(expectedResultPrefix, StringComparison.Ordinal))
            {
                error = "qualified benchmark load result does not match the selected identity; expected=" +
                    expectedResultPrefix + "; result=" + (loaderResult ?? "<null>");
                profile = null;
                return false;
            }

            return true;
        }

        private enum RunStage
        {
            Idle,
            WaitForProfilerCaptureIdle,
            CaptureA0,
            WaitHybrid,
            CaptureB1,
            WaitStockA1,
            CaptureA1,
            RestoreAfterAbort,
        }

        internal enum StartGateDisposition
        {
            Refuse,
            WaitForProfilerRecorder,
            Begin,
        }

        internal struct StartGatePredicates
        {
            internal bool StockOptOutAndExactRendererRestoration;
            internal bool GodMode;
            internal bool SavedPoseAndRuntimeReadiness;
            internal bool ProfilerRecorderAvailability;
            internal bool AutomaticFrameWorkCaptureActive;
            internal bool AutomaticCaptureSuppressionAvailable;
        }

        internal struct MetricSummary
        {
            internal int Samples;
            internal double Mean;
            internal double P95;
            internal double Max;
            internal string Source;
        }

        internal sealed class Sample
        {
            internal string Label;
            internal string Report;
            internal ulong WorldTimeStartSeconds;
            internal ulong WorldTimeEndSeconds;
            internal string WorldConditionStart;
            internal string WorldConditionEnd;
            internal string ActorIdsStart;
            internal string ActorIdsEnd;
            internal bool ActorMotionObservedInCapture;
            internal int CameraVisibleRmbTargetsStart;
            internal int CameraVisibleRmbTargetsEnd;
            internal int CameraVisibleRmbSubmissionSlotsStart;
            internal int CameraVisibleRmbSubmissionSlotsEnd;

            internal string RendererSignature;
            internal Dictionary<string, MetricSummary> Metrics =
                new Dictionary<string, MetricSummary>(StringComparer.Ordinal);
            internal double FrameMean;
            internal double FrameP95;
            internal double FrameMax;
            internal DynamicRendererSnapshot DynamicRendererStart;
            internal DynamicRendererSnapshot DynamicRendererEnd;
        }

        internal struct DynamicRendererObservation
        {
            internal int OwnerId;
            internal string OwnerType;
            internal int RendererId;
            internal string RendererName;
            internal string RendererType;
            internal bool Active;
            internal bool Enabled;
            internal bool Visible;
            internal bool CameraFrustumVisible;
            internal bool ForceRenderingOff;
            internal string MaterialIds;
            internal int MaterialSlotCount;
            internal bool HasMeshFilter;
            internal int MeshFilterId;
            internal int SharedMeshId;
            internal string SharedMeshName;
            internal int MeshSubMeshCount;
            internal int MeshVertexCount;
            internal long MeshTriangleCount;
            internal bool HasTransformPositionSnapshot;
            internal Vector3 OwnerPosition;
            internal Vector3 RendererPosition;
            internal bool HasTransformPoseSnapshot;
            internal Quaternion OwnerRotation;
            internal Quaternion RendererRotation;
            internal Vector3 OwnerLossyScale;
            internal Vector3 RendererLossyScale;
            internal string TextureIds;

            internal Component OwnerComponent;
            internal Renderer RendererComponent;
            internal string MeshUvFingerprint;

        }

        internal struct DynamicRendererLoadRange
        {
            internal int MinimumVisibleRenderers;
            internal int MaximumVisibleRenderers;
            internal long MinimumVisibleMaterialSlots;
            internal long MaximumVisibleMaterialSlots;
            internal long MaximumPotentialMaterialSlotUpperBound;
            internal long MinimumVisibleSubmissionUpperBound;
            internal long MaximumVisibleSubmissionUpperBound;
            internal long MaximumPotentialSubmissionUpperBound;
            internal long MinimumVisibleTriangles;
            internal long MaximumVisibleTriangles;
            internal long MaximumPotentialTriangleUpperBound;
            internal long MinimumVisibleVertices;
            internal long MaximumVisibleVertices;
            internal long MaximumPotentialVertexUpperBound;

            internal long VisibleSubmissionRange
            {
                get { return MaximumVisibleSubmissionUpperBound - MinimumVisibleSubmissionUpperBound; }
            }

            internal long VisibleMaterialSlotRange
            {
                get { return MaximumVisibleMaterialSlots - MinimumVisibleMaterialSlots; }
            }

            internal long VisibleTriangleRange
            {
                get { return MaximumVisibleTriangles - MinimumVisibleTriangles; }
            }

            internal long VisibleVertexRange
            {
                get { return MaximumVisibleVertices - MinimumVisibleVertices; }
            }
        }

        internal sealed class DynamicRendererSnapshot
        {
            internal List<DynamicRendererObservation> Observations;
            internal int TotalCount;
            internal int OmittedCount;
            internal int CameraFrustumVisibleRendererCount;
            internal long CameraFrustumVisibleMaterialSlots;
            internal long CameraFrustumVisibleSubmissionUpperBound;
            internal long ActiveRendererSubmissionUpperBound;
            internal long ActiveRendererMaterialSlotUpperBound;
            internal long ActiveRendererTriangleUpperBound;
            internal long ActiveRendererVertexUpperBound;
            internal long CameraFrustumVisibleTriangles;
            internal long CameraFrustumVisibleVertices;
            internal string Fingerprint;
        }

        private sealed class RuntimeSnapshot
        {
            internal int TargetCount;
            internal int PackageLeases;
            internal int TargetLeases;
            internal int PendingReleases;
            internal int ActiveWindows;
            internal int PartialV2;
            internal int StockTierPresentation;
            internal int DistanceCulling;
            internal int NoAuthority;
            internal int SourceIdentityCount;
            internal int CameraVisibleRmbTargets;
            internal int CameraVisibleRmbSubmissionSlots;
            internal string RendererSignature;
        }

        internal sealed class InvariantFingerprint
        {
            internal string ScenePath;
            internal int SceneHandle;
            internal string ActorIds;
            internal ulong ActorPoseHash;
            internal string TargetConditions;
            internal string WorldCondition;
            internal string RenderSettings;
            internal Vector3 PlayerPosition;
            internal Quaternion PlayerRotation;
            internal Vector3 CameraPosition;
            internal Quaternion CameraRotation;
            internal float FieldOfView;
            internal float CameraAspect;
            internal int ScreenWidth;
            internal int ScreenHeight;
            internal DaggerfallUnity Dfu;
            internal GameManager Manager;
            internal PlayerMotor PlayerMotor;
            internal PlayerEntity PlayerEntity;
            internal Camera Camera;
            internal PortableRuntimeV2UniversalRmbRuntimeTarget[] Targets;
            internal DaggerfallMesh[] TargetOwners;
            internal int[] TargetClimateValues;
            internal int[] TargetSeasonValues;
            internal bool[] TargetEnabledStates;
            internal ActorPoseEntry[] ActorPoseEntries;
            internal int TargetLifecycleVersion;
            internal int WorldSeasonValue;
            internal bool WorldIsDay;
            internal bool WorldIsNight;
            internal bool WorldCityLightsOn;
            internal int QualityLevel;
            internal int VSyncCount;
            internal int AntiAliasing;
            internal int TargetFrameRate;
            internal float TimeScale;
        }

        internal struct ActorPoseEntry
        {
            internal Transform Transform;
            internal int InstanceId;
            internal uint Category;
        }

        private static readonly string[] RequiredMetrics =
        {
            "cpu.frame", "drawcalls", "batches", "setpass", "triangles", "vertices",
        };

        private static readonly Regex MetricLine = new Regex(
            @"^metric\.(cpu\.frame|drawcalls|batches|setpass|triangles|vertices)=samples:(\d+),mean:([^,]+),p95:([^,]+),max:([^,]+),source:(.+)$",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex FrameLine = new Regex(
            @"^frame\.meanMs=([^ ]+) p95Ms=([^ ]+) maxMs=([^ ]+)",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly Regex NumberPrefix = new Regex(
            @"^[0-9]+(?:\.[0-9]+)?",
            RegexOptions.CultureInvariant);

        private static bool active;
        private static bool savedAutomaticSuppression;
        private static bool ownsAutomaticCaptureSuppression;
        private static bool logHookInstalled;
        private static bool beforeRenderHookInstalled;
        private static int lastObservedFrame = -1;
        private static int lastTransitionFrame = -1;
        private static int stableTransitionFrames;
        private static int transitionStartFrame;
        private static double transitionDeadline;
        private static double sampleDeadline;
        private static double profilerIdleDeadline;
        private static RunStage stage;
        private static InvariantFingerprint preProfilerWaitInvariant;
        private static string pendingFailure;
        private static string runId;
        private static string screenshotDirectory;
        private static string baselineStockSignature;
        private static InvariantFingerprint baselineInvariant;
        private static InvariantFingerprint lastObservedInvariant;
        private static string reportBeforeCapture;
        private static string currentSampleLabel;
        private static ulong currentSampleWorldTimeStartSeconds;
        private static string currentSampleWorldConditionStart;
        private static string currentSampleActorIdsStart;
        private static bool currentSampleActorMotionObserved;
        private static ActorPoseEntry[] currentSampleActorPoseEntries;
        private static ulong currentSampleActorPoseHashStart;
        private static int currentSampleCameraVisibleRmbTargetsStart;
        private static int currentSampleCameraVisibleRmbSubmissionSlotsStart;

        private static string currentSampleStartSignature;
        private static DynamicRendererSnapshot currentSampleDynamicRendererStart;
        private static Sample sampleA0;
        private static Sample sampleB1;
        private static Sample sampleA1;
        private static string restorationResult;

        static PortableRuntimeV2UniversalRmbAbaCaptureController()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private static void OnBeforeAssemblyReload()
        {
            bool captureSettingsRestored = RestoreAutomaticCaptureSuppression();
            bool packageRetired =
                PortableRuntimeV2UniversalRmbRuntimePackage.PrepareForEditorAssemblyReload();

            if (!captureSettingsRestored || !packageRetired)
            {
                Debug.LogWarning(
                    "[RMB A/B/A] Editor reload cleanup incomplete; " +
                    "captureSettingsRestored=" + captureSettingsRestored +
                    "; packageRetired=" + packageRetired +
                    "; activeLeases=" +
                    PortableRuntimeV2UniversalRmbRuntimePackage.ActiveLeaseCount +
                    "; bundleLoaded=" +
                    PortableRuntimeV2UniversalRmbRuntimePackage.IsBundleLoaded +
                    ". Stock ownership was not forcibly overridden.");
            }
        }

        [MenuItem(PrepareMenu)]
        private static void PrepareSolidWallGodMode()
        {
            PrepareBenchmarkGodMode(SolidWallBenchmarkProfile);
        }

        [MenuItem(PrepareAwayMenu)]
        private static void PrepareAwayGodMode()
        {
            PrepareBenchmarkGodMode(AwayBenchmarkProfile);
        }

        private static void PrepareBenchmarkGodMode(BenchmarkProfile requestedProfile)
        {
            if (active)
            {
                Debug.LogWarning("[RMB A/B/A] Refused GodMode preparation while a guarded sequence is active.");
                return;
            }

            string loaderResult = SessionState.GetString(
                LoaderResultSessionKey,
                string.Empty);
            BenchmarkProfile selectedProfile;
            string identityError;
            if (!TryResolveSelectedBenchmarkProfile(
                    loaderResult,
                    true,
                    out selectedProfile,
                    out identityError) ||
                selectedProfile.Id != requestedProfile.Id)
            {
                Debug.LogWarning(
                    "[RMB A/B/A] Refused GodMode preparation: requested profile=" +
                    requestedProfile.Id + "; selectedProfile=" +
                    (selectedProfile == null ? "<none>" : selectedProfile.Id) +
                    "; identity=" + (identityError ?? "profile mismatch"));
                return;
            }
            activeBenchmarkProfile = selectedProfile;

            DaggerfallUnity dfu = DaggerfallUnity.Instance;
            GameManager manager = GameManager.Instance;
            DaggerfallUI ui = DaggerfallUI.Instance;
            SaveLoadManager saveLoad = SaveLoadManager.Instance;
            Camera camera = Camera.main;
            bool editorReady = EditorApplication.isPlaying &&
                Application.isPlaying &&
                !EditorApplication.isPaused &&
                !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating &&
                Time.timeScale == 1.0f &&
                Screen.width == 640 &&
                Screen.height == 480 &&
                SceneManager.GetActiveScene().path == "Assets/Scenes/DaggerfallUnityGame.unity";
            bool worldReady = dfu != null && dfu.IsReady && dfu.IsPathValidated && dfu.WorldTime != null &&
                manager != null && manager.IsReady && manager.IsPlayingGame() &&
                manager.PlayerMotor != null && manager.PlayerEntity != null;
            bool saveReady = saveLoad != null && saveLoad.IsReady() && !saveLoad.LoadInProgress;
            bool uiManagerReady = ui != null && ui.UserInterfaceManager != null;
            string topWindow = uiManagerReady && ui.UserInterfaceManager.TopWindow != null
                ? ui.UserInterfaceManager.TopWindow.GetType().Name
                : "<none>";
            bool viewReady = camera != null && topWindow == "DaggerfallHUD";
            bool profilerReady = PortableRuntimeV2Config.FrameWorkInstrumentationEnabled &&
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerCompiled &&
                !PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
            bool stockModeReady =
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled;
            bool healthy = editorReady && worldReady && saveReady && viewReady && profilerReady && stockModeReady;
            string readiness = string.Format(
                "editor={0};world={1};save={2};view={3}(top={4});profiler={5};stockMode={6};resolution={7}x{8};timeScale={9};scene={10}",
                editorReady,
                worldReady,
                saveReady,
                viewReady,
                topWindow,
                profilerReady,
                stockModeReady,
                Screen.width,
                Screen.height,
                Time.timeScale,
                SceneManager.GetActiveScene().path);;
            RuntimeSnapshot stock = null;
            string error = null;
            if (!healthy ||
                !TryBuildRuntimeSnapshot(out stock, out error) ||
                !IsStockReady(stock) ||
                stock.TargetCount != ExpectedTargetCount)
            {
                Debug.LogWarning(
                    "[RMB A/B/A] Refused GodMode preparation: readiness/Stock gate failed; " +
                    "checks=" + readiness + "; " +
                    (error ?? (stock == null ? "game/save/HUD/instrumentation state not ready" : Describe(stock))));;
                return;
            }

            bool godModeBefore = manager.PlayerEntity.GodMode;
            manager.PlayerEntity.GodMode = true;
            if (!manager.PlayerEntity.GodMode)
            {
                Debug.LogWarning("[RMB A/B/A] GodMode readiness setter did not take effect; no capture may start.");
                return;
            }

            MobilePersonNPC[] mobilePeople = UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>();
            EnemyMotor[] enemies = UnityEngine.Object.FindObjectsOfType<EnemyMotor>();
            DaggerfallEntityBehaviour[] entities = UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
            Debug.Log(
                "[RMB A/B/A] GODMODE_READY; profile=" + selectedProfile.Id +
                "; loader=" + loaderResult + "; " +
                "frame=" + Time.frameCount +
                "; scene=" + SceneManager.GetActiveScene().path +
                "; GodMode=" + godModeBefore + "->" + manager.PlayerEntity.GodMode +
                "; stockTargets=" + stock.TargetCount +
                "; leases/windows=" + stock.PackageLeases + "/" + stock.ActiveWindows +
                "; resolution=" + Screen.width + "x" + Screen.height +
                "; playerPosition=" + manager.PlayerMotor.transform.position +
                "; playerRotation=" + manager.PlayerMotor.transform.rotation.eulerAngles +
                "; cameraPosition=" + camera.transform.position +
                "; cameraRotation=" + camera.transform.rotation.eulerAngles +
                "; WorldTime=" + dfu.WorldTime.Now.SeasonValue +
                "/day=" + dfu.WorldTime.Now.IsDay +
                "/night=" + dfu.WorldTime.Now.IsNight +
                "; actors=mobile:" + mobilePeople.Length +
                ",enemyMotor:" + enemies.Length +
                ",entity:" + entities.Length +
                "; no save or WorldTime write.");
        }

        [MenuItem(PrepareMenu, true)]
        private static bool ValidatePrepareSolidWallGodMode()
        {
            return ValidatePrepareBenchmarkGodMode(SolidWallBenchmarkProfile);
        }

        [MenuItem(PrepareAwayMenu, true)]
        private static bool ValidatePrepareAwayGodMode()
        {
            return ValidatePrepareBenchmarkGodMode(AwayBenchmarkProfile);
        }

        private static bool ValidatePrepareBenchmarkGodMode(BenchmarkProfile requestedProfile)
        {
            if (!EditorApplication.isPlaying || !Application.isPlaying || active)
                return false;

            BenchmarkProfile selectedProfile;
            string error;
            return TryResolveSelectedBenchmarkProfile(
                    SessionState.GetString(LoaderResultSessionKey, string.Empty),
                    true,
                    out selectedProfile,
                    out error) &&
                selectedProfile.Id == requestedProfile.Id;
        }

        internal static StartGateDisposition EvaluateStartGate(
            StartGatePredicates predicates)
        {
            if (!predicates.StockOptOutAndExactRendererRestoration ||
                !predicates.GodMode ||
                !predicates.SavedPoseAndRuntimeReadiness ||
                !predicates.ProfilerRecorderAvailability ||
                !predicates.AutomaticCaptureSuppressionAvailable)
            {
                return StartGateDisposition.Refuse;
            }

            return predicates.AutomaticFrameWorkCaptureActive
                ? StartGateDisposition.WaitForProfilerRecorder
                : StartGateDisposition.Begin;
        }

        internal static bool CanInspectStartGateRuntimeState(
            bool runtimeEvidenceReady,
            bool loaderIdentityReady,
            bool gameplaySceneReady,
            bool gameManagerAvailable,
            bool playerObjectAvailable,
            bool playerMotorAvailable,
            bool playerEntityBehaviourAvailable)
        {
            return runtimeEvidenceReady && loaderIdentityReady && gameplaySceneReady &&
                gameManagerAvailable && playerObjectAvailable && playerMotorAvailable &&
                playerEntityBehaviourAvailable;
        }

        internal static string DescribeStartGate(
            StartGatePredicates predicates,
            bool suppressionBefore,
            bool suppressionAfter,
            string stockDetails,
            string godModeDetails,
            string poseDetails,
            string profilerDetails,
            string captureDetails,
            string suppressionOwner)
        {
            return "Stock opt-out and exact renderer restoration=" +
                GateState(predicates.StockOptOutAndExactRendererRestoration) +
                "{" + stockDetails + "}; GodMode=" +
                GateState(predicates.GodMode) + "{" + godModeDetails +
                "}; Saved pose and runtime readiness=" +
                GateState(predicates.SavedPoseAndRuntimeReadiness) +
                "{" + poseDetails + "}; ProfilerRecorder availability=" +
                GateState(predicates.ProfilerRecorderAvailability) +
                "{" + profilerDetails +
                "}; Automatic Frame Work capture state=" +
                (predicates.AutomaticFrameWorkCaptureActive ? "ACTIVE" : "INACTIVE") +
                "{" + captureDetails + "}; Auto-capture suppression state=before:" +
                suppressionBefore + ";after:" + suppressionAfter +
                ";exclusiveOwnerAvailable:" +
                predicates.AutomaticCaptureSuppressionAvailable +
                ";owner=" + (suppressionOwner ?? "none");
        }

        internal static bool RestoreAutomaticCaptureSuppressionValue(
            bool acquired,
            bool previousValue,
            Action<bool> setValue)
        {
            if (!acquired)
                return true;
            if (setValue == null)
                return false;

            setValue(previousValue);
            return true;
        }

        private static string GateState(bool ready)
        {
            return ready ? "PASS" : "FAIL";
        }

        private static StartGatePredicates CollectStartGatePredicates(
            out InvariantFingerprint fingerprint,
            out RuntimeSnapshot stock,
            out string loaderResult,
            out string stockDetails,
            out string godModeDetails,
            out string poseDetails,
            out string profilerDetails,
            out string captureDetails)
        {
            loaderResult = SessionState.GetString(
                LoaderResultSessionKey,
                string.Empty);
            BenchmarkProfile selectedProfile;
            string identityError;
            bool loaderIdentityReady = TryResolveSelectedBenchmarkProfile(
                loaderResult,
                true,
                out selectedProfile,
                out identityError);
            activeBenchmarkProfile = loaderIdentityReady ? selectedProfile : null;

            bool runtimeEvidenceReady = !CodexRuntimeEvidenceValidity.IsInvalid;
            bool gameplaySceneReady = string.Equals(
                SceneManager.GetActiveScene().path,
                "Assets/Scenes/DaggerfallUnityGame.unity",
                StringComparison.Ordinal);
            GameManager runtimeManager = GameManager.Instance;
            GameObject playerObject = null;
            if (runtimeEvidenceReady && loaderIdentityReady && gameplaySceneReady &&
                runtimeManager != null)
            {
                // GameManager.PlayerMotor/PlayerEntity use error-logging lookup helpers.
                // Do not access those properties until the tagged object and required
                // components actually exist in this scene.
                playerObject = GameObject.FindGameObjectWithTag("Player");
            }

            bool playerObjectAvailable = playerObject != null;
            bool playerMotorAvailable = playerObjectAvailable &&
                playerObject.GetComponent<PlayerMotor>() != null;
            bool playerEntityBehaviourAvailable = playerObjectAvailable &&
                playerObject.GetComponent<DaggerfallEntityBehaviour>() != null;
            if (!CanInspectStartGateRuntimeState(
                    runtimeEvidenceReady,
                    loaderIdentityReady,
                    gameplaySceneReady,
                    runtimeManager != null,
                    playerObjectAvailable,
                    playerMotorAvailable,
                    playerEntityBehaviourAvailable))
            {
                fingerprint = null;
                stock = null;
                string deferred = "runtimeEvidenceReady=" + runtimeEvidenceReady +
                    "; qualifiedBenchmarkSaveIdentity=" + loaderIdentityReady +
                    "; gameplayScene=" + gameplaySceneReady +
                    "; GameManager=" + (runtimeManager != null) +
                    "; PlayerObject=" + playerObjectAvailable +
                    "; PlayerMotor=" + playerMotorAvailable +
                    "; PlayerEntityBehaviour=" + playerEntityBehaviourAvailable +
                    "; unsafe GameManager player access deferred";
                stockDetails = "Stock renderer state deferred; " + deferred;
                godModeDetails = "GodMode inspection deferred; " + deferred;
                poseDetails = "Saved pose/runtime fingerprint deferred; " + deferred;
                profilerDetails = "ProfilerRecorder inspection deferred until safe runtime readiness";
                captureDetails = "Frame Work capture inspection deferred until safe runtime readiness";
                return default(StartGatePredicates);
            }

            string fingerprintError;
            bool fingerprintReady = TryCaptureInvariant(
                out fingerprint,
                out fingerprintError);
            bool godModeReady = GameManager.Instance != null &&
                GameManager.Instance.PlayerEntity != null &&
                GameManager.Instance.PlayerEntity.GodMode;
            godModeDetails = "GameManager=" + (GameManager.Instance != null) +
                "; PlayerEntity=" +
                (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null) +
                "; PlayerEntity.GodMode=" + godModeReady;
            bool poseAndRuntimeReady = loaderIdentityReady && fingerprintReady;
            poseDetails = "qualifiedBenchmarkSaveIdentity=" + loaderIdentityReady +
                "; profile=" + (activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.Id) +
                "; runtimeFingerprint=" + fingerprintReady +
                (identityError == null ? string.Empty : "; identityError=" + identityError) +
                (fingerprintError == null ? string.Empty : "; fingerprintError=" + fingerprintError) +
                (fingerprint == null ? string.Empty :
                    "; scene=" + fingerprint.ScenePath +
                    "; player=" + fingerprint.PlayerPosition + "/" + fingerprint.PlayerRotation.eulerAngles +
                    "; camera=" + fingerprint.CameraPosition + "/" + fingerprint.CameraRotation.eulerAngles +
                    "; resolution=" + fingerprint.ScreenWidth + "x" + fingerprint.ScreenHeight);

            string snapshotError;
            bool stockSnapshotAvailable = TryBuildRuntimeSnapshot(
                out stock,
                out snapshotError);
            bool stockRendererRestored = stockSnapshotAvailable &&
                activeBenchmarkProfile != null &&
                IsStockReady(stock) &&
                stock.TargetCount == ExpectedTargetCount &&
                !string.IsNullOrEmpty(stock.RendererSignature);
            bool stockOptOut =
                !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled;
            bool stockGate = stockOptOut && stockRendererRestored;
            stockDetails = "runtimeOptIn=" +
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled +
                "; snapshotAvailable=" + stockSnapshotAvailable +
                (snapshotError == null ? string.Empty : "; snapshotError=" + snapshotError) +
                "; exactStockState=" + stockRendererRestored +
                (stock == null ? "; snapshot=<none>" :
                    "; " + Describe(stock) +
                    "; rendererSignatureSha256=" + Hash(stock.RendererSignature));

            bool instrumentationEnabled =
                PortableRuntimeV2Config.FrameWorkInstrumentationEnabled;
            bool recorderLayerCompiled =
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerCompiled;
            bool profilerAvailable = instrumentationEnabled && recorderLayerCompiled;
            profilerDetails = "instrumentationEnabled=" + instrumentationEnabled +
                "; recorderMetricLayerCompiled=" + recorderLayerCompiled +
                "; layerState=" +
                PortableRuntimeV2FrameWorkDiagnostics.ProfilerRecorderMetricLayerState;

            bool frameWorkCaptureActive =
                PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
            string captureState = frameWorkCaptureActive
                ? (PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring ? "MEASURING" : "WARMUP")
                : (PortableRuntimeV2FrameWorkDiagnostics.IsInactive ? "INACTIVE" : "TERMINAL");
            captureDetails = "state=" + captureState +
                "; lastReportPresent=" +
                !string.IsNullOrEmpty(PortableRuntimeV2FrameWorkDiagnostics.LastReport);

            bool suppressionEnabled =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            return new StartGatePredicates
            {
                StockOptOutAndExactRendererRestoration = stockGate,
                GodMode = godModeReady,
                SavedPoseAndRuntimeReadiness = poseAndRuntimeReady,
                ProfilerRecorderAvailability = profilerAvailable,
                AutomaticFrameWorkCaptureActive = frameWorkCaptureActive,
                AutomaticCaptureSuppressionAvailable =
                    !suppressionEnabled || ownsAutomaticCaptureSuppression,
            };
        }

        private static bool AcquireAutomaticCaptureSuppression()
        {
            savedAutomaticSuppression =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            ownsAutomaticCaptureSuppression = true;
            try
            {
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = true;
            }
            catch
            {
                RestoreAutomaticCaptureSuppression();
                throw;
            }
            return PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
        }

        private static bool RestoreAutomaticCaptureSuppression()
        {
            if (!ownsAutomaticCaptureSuppression)
                return true;

            bool restored = false;
            try
            {
                restored = RestoreAutomaticCaptureSuppressionValue(
                    true,
                    savedAutomaticSuppression,
                    delegate(bool value)
                    {
                        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = value;
                    });
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[RMB A/B/A] Automatic capture suppression restore failed: " +
                    exception.GetType().Name + ": " + exception.Message);
                restored = false;
            }
            finally
            {
                ownsAutomaticCaptureSuppression = false;
            }

            return restored &&
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed ==
                    savedAutomaticSuppression;
        }

        [MenuItem(StartMenu)]
        private static void Start()
        {
            if (active)
            {
                Debug.LogWarning("[RMB A/B/A] An existing guarded sequence is already active.");
                return;
            }

            InvariantFingerprint fingerprint;
            RuntimeSnapshot stock;
            string loaderResult;
            string stockDetails;
            string godModeDetails;
            string poseDetails;
            string profilerDetails;
            string captureDetails;
            StartGatePredicates predicates = CollectStartGatePredicates(
                out fingerprint,
                out stock,
                out loaderResult,
                out stockDetails,
                out godModeDetails,
                out poseDetails,
                out profilerDetails,
                out captureDetails);
            bool suppressionBefore =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            StartGateDisposition disposition = EvaluateStartGate(predicates);
            if (disposition == StartGateDisposition.Refuse)
            {
                Debug.LogWarning(
                    "[RMB A/B/A] START_GATE; decision=REFUSE; " +
                    DescribeStartGate(
                        predicates,
                        suppressionBefore,
                        suppressionBefore,
                        stockDetails,
                        godModeDetails,
                        poseDetails,
                        profilerDetails,
                        captureDetails,
                        ownsAutomaticCaptureSuppression ? "guarded A/B/A" : "none"));
                return;
            }

            if (!AcquireAutomaticCaptureSuppression())
            {
                bool suppressionAfterFailedAcquire =
                    PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
                RestoreAutomaticCaptureSuppression();
                Debug.LogWarning(
                    "[RMB A/B/A] START_GATE; decision=REFUSE; Auto-capture suppression could not be acquired; " +
                    DescribeStartGate(
                        predicates,
                        suppressionBefore,
                        suppressionAfterFailedAcquire,
                        stockDetails,
                        godModeDetails,
                        poseDetails,
                        profilerDetails,
                        captureDetails,
                        "guarded A/B/A"));
                return;
            }

            bool suppressionAfter =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            Debug.Log(
                "[RMB A/B/A] START_GATE; decision=" + disposition + "; " +
                DescribeStartGate(
                    predicates,
                    suppressionBefore,
                    suppressionAfter,
                    stockDetails,
                    godModeDetails,
                    poseDetails,
                    profilerDetails,
                    captureDetails,
                    "guarded A/B/A"));

            try
            {
                if (disposition == StartGateDisposition.WaitForProfilerRecorder)
                {
                    preProfilerWaitInvariant = fingerprint;
                    profilerIdleDeadline = EditorApplication.timeSinceStartup +
                        TransitionTimeoutSeconds;
                    pendingFailure = null;
                    active = true;
                    stage = RunStage.WaitForProfilerCaptureIdle;
                    lastObservedFrame = -1;
                    InstallHooks();
                    Debug.Log(
                        "[RMB A/B/A] WAIT; state=pre-existing Frame Work ProfilerRecorder capture; " +
                        "automatic capture is suppressed until that bounded window finishes; timeoutSeconds=" +
                        TransitionTimeoutSeconds + ".");
                    return;
                }

                BeginSequence(fingerprint, stock, loaderResult);
            }
            catch (Exception exception)
            {
                if (active)
                {
                    FinishRun(
                        "UNQUALIFIED; reason=guarded controller failed during start: " +
                        exception.GetType().Name + ": " + exception.Message,
                        false,
                        false);
                }
                else
                {
                    RestoreAutomaticCaptureSuppression();
                }

                Debug.LogError(
                    "[RMB A/B/A] Guarded start failed: " +
                    exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static void BeginSequence(
            InvariantFingerprint fingerprint,
            RuntimeSnapshot stock,
            string loaderResult)
        {
            baselineInvariant = fingerprint;
            baselineStockSignature = stock.RendererSignature;
            runId = DateTime.UtcNow.ToString(
                "yyyyMMdd_HHmmss_fffffff",
                CultureInfo.InvariantCulture);
            screenshotDirectory = Path.GetFullPath(Path.Combine(
                Application.dataPath,
                "..",
                "Library",
                "Phase4FixedPose",
                "GuardedAba_" + runId));
            currentSampleDynamicRendererStart = null;
            currentSampleWorldTimeStartSeconds = 0UL;
            currentSampleActorPoseEntries = null;
            currentSampleActorPoseHashStart = 0UL;

            sampleA0 = null;
            sampleB1 = null;
            sampleA1 = null;
            pendingFailure = null;
            restorationResult = "not-started";
            preProfilerWaitInvariant = null;
            lastObservedFrame = -1;
            if (!active)
            {
                active = true;
                InstallHooks();
            }

            Debug.Log(
                "[RMB A/B/A] START; save=" + loaderResult +
                "; scene=" + fingerprint.ScenePath +
                "; resolution=" + fingerprint.ScreenWidth + "x" + fingerprint.ScreenHeight +
                "; actorFingerprint=" + Hash(fingerprint.ActorIds) +
                "; conditions=" + Hash(fingerprint.TargetConditions + "|" + fingerprint.WorldCondition) +
                "; stockTargets=" + stock.TargetCount +
                "; autoCaptureSuppressed=true; source=Frame Work ProfilerRecorder.");

            lastObservedInvariant = fingerprint;
            BeginSample("A0_stock", RunStage.CaptureA0, baselineStockSignature);
        }

        [MenuItem(StartMenu, true)]
        private static bool ValidateStart()
        {
            return EditorApplication.isPlaying && Application.isPlaying && !active;
        }

        [MenuItem(AbortMenu)]
        private static void AbortFromMenu()
        {
            if (active)
                RequestFailure("operator invoked the bounded abort menu");
        }

        [MenuItem(AbortMenu, true)]
        private static bool ValidateAbort()
        {
            return active;
        }

        private static void InstallHooks()
        {
            EditorApplication.update += Tick;
            Application.onBeforeRender += ObserveBeforeRender;
            Application.logMessageReceived += OnLogMessage;
            beforeRenderHookInstalled = true;
            logHookInstalled = true;
        }

        private static void RemoveHooks()
        {
            EditorApplication.update -= Tick;
            if (beforeRenderHookInstalled)
            {
                Application.onBeforeRender -= ObserveBeforeRender;
                beforeRenderHookInstalled = false;
            }
            if (logHookInstalled)
            {
                Application.logMessageReceived -= OnLogMessage;
                logHookInstalled = false;
            }
        }

        private static void ObserveBeforeRender()
        {
            ObserveInvariants();
        }

        private static void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (!active || (type != LogType.Error && type != LogType.Exception))
                return;

            RequestFailure(
                "new Console " + type + ": " +
                (condition ?? "message unavailable"));
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode && active)
            {
                FinishRun(
                    "UNQUALIFIED; reason=Play Mode exit began during the guarded sequence; no incomplete sample is accepted.",
                    false,
                    false);
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (active)
                {
                    FinishRun(
                        "UNQUALIFIED; reason=Play Mode exited before the guarded sequence finished; no incomplete sample is accepted.",
                        false,
                        false);
                }
                else
                {
                    RestoreAutomaticCaptureSuppression();
                }
            }
        }

        private static void ObserveInvariants()
        {
            if (!active || Time.frameCount == lastObservedFrame)
                return;

            lastObservedFrame = Time.frameCount;
            if (!EditorApplication.isPlaying || !Application.isPlaying ||
                EditorApplication.isPaused || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                RequestFailure("Play Mode, pause, compilation, or asset-update state changed");
                return;
            }

            if (stage == RunStage.WaitForProfilerCaptureIdle)
                return;

            string error = null;
            InvariantFingerprint expected = baselineInvariant ?? preProfilerWaitInvariant;
            if (expected == null || !TryValidateLiveInvariant(expected, out error))
            {
                RequestFailure(error ?? "read-only runtime invariant snapshot is unavailable");
                return;
            }

            ObserveActorPoseMovement();
        }

        private static void Tick()
        {
            if (!active)
                return;

            try
            {
                ObserveInvariants();
                if (!string.IsNullOrEmpty(pendingFailure) &&
                    stage != RunStage.RestoreAfterAbort)
                {
                    BeginAbortRecovery(pendingFailure);
                    return;
                }

                switch (stage)
                {
                    case RunStage.WaitForProfilerCaptureIdle:
                        TickWaitForProfilerCaptureIdle();
                        break;
                    case RunStage.CaptureA0:
                    case RunStage.CaptureB1:
                    case RunStage.CaptureA1:
                        TickCapture();
                        break;
                    case RunStage.WaitHybrid:
                        TickWaitForState(true);
                        break;
                    case RunStage.WaitStockA1:
                        TickWaitForState(false);
                        break;
                    case RunStage.RestoreAfterAbort:
                        TickAbortRestore();
                        break;
                }
            }
            catch (Exception exception)
            {
                RequestFailure(
                    "guarded controller exception: " +
                    exception.GetType().Name + ": " + exception.Message);
                if (stage != RunStage.RestoreAfterAbort)
                    BeginAbortRecovery(pendingFailure);
                else
                    TickAbortRestore();
            }
        }

        private static void TickWaitForProfilerCaptureIdle()
        {
            if (EditorApplication.timeSinceStartup > profilerIdleDeadline)
            {
                Debug.LogWarning(
                    "[RMB A/B/A] START_GATE_TIMEOUT; predicate=Automatic Frame Work capture state remains ACTIVE; " +
                    "the existing recorder window did not finish within " +
                    TransitionTimeoutSeconds + " seconds; no A0/B1/A1 sample started.");
                FinishRun(
                    "UNQUALIFIED; reason=pre-existing Frame Work ProfilerRecorder capture did not become idle before the bounded start timeout.",
                    false,
                    false);
                return;
            }

            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                return;

            InvariantFingerprint current;
            RuntimeSnapshot stock;
            string loaderResult;
            string stockDetails;
            string godModeDetails;
            string poseDetails;
            string profilerDetails;
            string captureDetails;
            StartGatePredicates predicates = CollectStartGatePredicates(
                out current,
                out stock,
                out loaderResult,
                out stockDetails,
                out godModeDetails,
                out poseDetails,
                out profilerDetails,
                out captureDetails);

            string poseContinuityError = null;
            bool poseContinuous = preProfilerWaitInvariant != null &&
                current != null &&
                InvariantMatches(
                    preProfilerWaitInvariant,
                    current,
                    out poseContinuityError);
            if (!poseContinuous)
            {
                predicates.SavedPoseAndRuntimeReadiness = false;
                poseDetails += "; savedPoseStableAcrossProfilerWait=false" +
                    (string.IsNullOrEmpty(poseContinuityError)
                        ? "; reason=pre-wait fingerprint unavailable"
                        : "; reason=" + poseContinuityError);
            }
            else
            {
                poseDetails += "; savedPoseStableAcrossProfilerWait=true";
            }

            StartGateDisposition disposition = EvaluateStartGate(predicates);
            bool suppressionNow =
                PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed;
            string startGate = DescribeStartGate(
                predicates,
                savedAutomaticSuppression,
                suppressionNow,
                stockDetails,
                godModeDetails,
                poseDetails,
                profilerDetails,
                captureDetails,
                ownsAutomaticCaptureSuppression ? "guarded A/B/A" : "none");
            Debug.Log(
                "[RMB A/B/A] START_GATE_RECHECK; decision=" + disposition + "; " + startGate);

            if (disposition != StartGateDisposition.Begin)
            {
                FinishRun(
                    "UNQUALIFIED; reason=start readiness changed while the previous recorder capture finished; " +
                    startGate,
                    false,
                    predicates.StockOptOutAndExactRendererRestoration);
                return;
            }

            BeginSequence(current, stock, loaderResult);
        }

        private static void BeginSample(
            string label,
            RunStage captureStage,
            string expectedStartSignature)
        {
            RuntimeSnapshot current;
            string error;
            if (!TryBuildRuntimeSnapshot(out current, out error))
            {
                RequestFailure("sample boundary snapshot failed: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }

            bool expectHybrid = captureStage == RunStage.CaptureB1;
            if (!IsExpectedState(current, expectHybrid) ||
                current.TargetCount != ExpectedTargetCount)
            {
                RequestFailure(
                    "sample boundary state was not settled: " + Describe(current));
                BeginAbortRecovery(pendingFailure);
                return;
            }

            if (captureStage != RunStage.CaptureA0 &&
                !string.Equals(
                    expectedStartSignature,
                    current.RendererSignature,
                    StringComparison.Ordinal))
            {
                RequestFailure(label + " renderer signature did not match the stable state boundary.");
                BeginAbortRecovery(pendingFailure);
                return;
            }

            InvariantFingerprint sampleStartInvariant;
            if (!TryCaptureInvariant(out sampleStartInvariant, out error) ||
                !InvariantMatches(baselineInvariant, sampleStartInvariant, out error))
            {
                RequestFailure(label + " full start invariant snapshot failed: " +
                    (error ?? "scene, RMB, world, render, resolution, or pose mismatch"));
                BeginAbortRecovery(pendingFailure);
                return;
            }
            lastObservedInvariant = sampleStartInvariant;

            DynamicRendererSnapshot dynamicRendererStart;
            if (!TryCaptureDynamicRendererSnapshot(
                    out dynamicRendererStart,
                    out error))
            {
                RequestFailure(
                    label + " dynamic renderer snapshot failed: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }

            if (lastObservedInvariant == null ||
                !InvariantMatches(baselineInvariant, lastObservedInvariant, out error))
            {
                RequestFailure(label + " start invariant snapshot is unavailable or mismatched: " +
                    (error ?? "no invariant was observed"));
                BeginAbortRecovery(pendingFailure);
                return;
            }

            string screenshotPath;
            if (!TryCaptureScreenshot(label, out screenshotPath, out error))
            {
                RequestFailure(label + " screenshot capture could not start: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }

            ulong worldTimeStartSeconds;
            if (!TryReadWorldTimeSeconds(out worldTimeStartSeconds, out error))
            {
                RequestFailure(label + " read-only WorldTime start snapshot failed: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }
            currentSampleWorldTimeStartSeconds = worldTimeStartSeconds;

            currentSampleLabel = label;
            currentSampleStartSignature = current.RendererSignature;
            currentSampleDynamicRendererStart = dynamicRendererStart;
            currentSampleWorldConditionStart = lastObservedInvariant.WorldCondition;
            currentSampleActorIdsStart = lastObservedInvariant.ActorIds;
            currentSampleActorMotionObserved = false;
            currentSampleActorPoseEntries = lastObservedInvariant.ActorPoseEntries;
            currentSampleActorPoseHashStart = lastObservedInvariant.ActorPoseHash;
            currentSampleCameraVisibleRmbTargetsStart = current.CameraVisibleRmbTargets;
            currentSampleCameraVisibleRmbSubmissionSlotsStart =
                current.CameraVisibleRmbSubmissionSlots;
            reportBeforeCapture = PortableRuntimeV2FrameWorkDiagnostics.LastReport;
            sampleDeadline = EditorApplication.timeSinceStartup + 190.0;
            stage = captureStage;
            if (!PortableRuntimeV2FrameWorkDiagnostics.ArmGuardedAbaCapture(
                    WarmupFrames,
                    MeasuredFrames,
                    "RMB-ABA-" + label))
            {
                RequestFailure(label + " ProfilerRecorder arm was refused.");
                BeginAbortRecovery(pendingFailure);
                return;
            }

            Debug.Log(
                "[RMB A/B/A] CAPTURE; label=" + label +
                "; warmup=" + WarmupFrames +
                "; measured=" + MeasuredFrames +
                "; source=Frame Work ProfilerRecorder" +
                "; screenshot=" + screenshotPath +
                "; targetState=" + Describe(current) +
                "; actorCountStart=" + CountActorIdentities(currentSampleActorIdsStart) +
                "; frame=" + Time.frameCount);
        }

        private static void TickCapture()
        {
            if (EditorApplication.timeSinceStartup > sampleDeadline)
            {
                RequestFailure(currentSampleLabel + " did not complete within the bounded capture timeout.");
                BeginAbortRecovery(pendingFailure);
                return;
            }

            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                return;

            string report = PortableRuntimeV2FrameWorkDiagnostics.LastReport;
            if (string.IsNullOrEmpty(report) ||
                string.Equals(report, reportBeforeCapture, StringComparison.Ordinal))
                return;

            Sample sample;
            string error;
            if (!TryParseSampleReport(
                    report,
                    "RMB-ABA-" + currentSampleLabel,
                    out sample,
                    out error))
            {
                RequestFailure(currentSampleLabel + " report failed validation: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }

            ulong worldTimeEndSeconds;
            if (!TryReadWorldTimeSeconds(out worldTimeEndSeconds, out error))
            {
                RequestFailure(currentSampleLabel + " read-only WorldTime end snapshot failed: " + error);
                BeginAbortRecovery(pendingFailure);
                return;
            }
            sample.WorldTimeStartSeconds = currentSampleWorldTimeStartSeconds;
            sample.WorldTimeEndSeconds = worldTimeEndSeconds;

            InvariantFingerprint invariantEnd;
            string invariantEndError = null;
            if (!TryCaptureInvariant(out invariantEnd, out invariantEndError) ||
                !InvariantMatches(baselineInvariant, invariantEnd, out invariantEndError))
            {
                RequestFailure(currentSampleLabel + " end invariant snapshot is unavailable or mismatched: " +
                    (invariantEnd == null ? "no invariant was observed" : invariantEndError));
                BeginAbortRecovery(pendingFailure);
                return;
            }
            lastObservedInvariant = invariantEnd;
            sample.WorldConditionStart = currentSampleWorldConditionStart;
            sample.WorldConditionEnd = invariantEnd.WorldCondition;
            sample.ActorIdsStart = currentSampleActorIdsStart;
            sample.ActorIdsEnd = invariantEnd.ActorIds;
            sample.ActorMotionObservedInCapture = currentSampleActorMotionObserved;
            sample.CameraVisibleRmbTargetsStart = currentSampleCameraVisibleRmbTargetsStart;
            sample.CameraVisibleRmbSubmissionSlotsStart =
                currentSampleCameraVisibleRmbSubmissionSlotsStart;

            RuntimeSnapshot after;
            if (!TryBuildRuntimeSnapshot(out after, out error) ||
                !IsExpectedState(after, stage == RunStage.CaptureB1) ||
                !string.Equals(
                    currentSampleStartSignature,
                    after.RendererSignature,
                    StringComparison.Ordinal))
            {
                RequestFailure(
                    currentSampleLabel + " renderer ownership/state drifted during the measured window: " +
                    (error ?? Describe(after)));
                BeginAbortRecovery(pendingFailure);
                return;
            }
            sample.CameraVisibleRmbTargetsEnd = after.CameraVisibleRmbTargets;
            sample.CameraVisibleRmbSubmissionSlotsEnd =
                after.CameraVisibleRmbSubmissionSlots;

            DynamicRendererSnapshot dynamicRendererEnd;
            string dynamicRendererError;
            if (!TryCaptureDynamicRendererSnapshot(
                    out dynamicRendererEnd,
                    out dynamicRendererError))
            {
                RequestFailure(
                    currentSampleLabel + " dynamic renderer snapshot failed: " +
                    dynamicRendererError);
                BeginAbortRecovery(pendingFailure);
                return;
            }

            sample.Report = report;
            sample.RendererSignature = after.RendererSignature;
            sample.DynamicRendererStart = currentSampleDynamicRendererStart;
            sample.DynamicRendererEnd = dynamicRendererEnd;

            if (stage == RunStage.CaptureA0)
            {
                if (!string.Equals(
                        baselineStockSignature,
                        sample.RendererSignature,
                        StringComparison.Ordinal))
                {
                    RequestFailure("A0 Stock renderer signature changed from its captured baseline.");
                    BeginAbortRecovery(pendingFailure);
                    return;
                }

                sampleA0 = sample;
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(true);
                BeginStateWait(true, RunStage.WaitHybrid);
                Debug.Log("[RMB A/B/A] TRANSITION; Stock opt-out -> Hybrid opt-in.");
                return;
            }

            if (stage == RunStage.CaptureB1)
            {
                sampleB1 = sample;
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                BeginStateWait(false, RunStage.WaitStockA1);
                Debug.Log("[RMB A/B/A] TRANSITION; Hybrid opt-in -> Stock opt-out.");
                return;
            }

            sampleA1 = sample;
            CompleteSequence();
        }

        private static void BeginStateWait(bool hybrid, RunStage nextStage)
        {
            stage = nextStage;
            stableTransitionFrames = 0;
            lastTransitionFrame = -1;
            transitionStartFrame = Time.frameCount;
            transitionDeadline =
                EditorApplication.timeSinceStartup + TransitionTimeoutSeconds;
            Debug.Log(
                "[RMB A/B/A] WAIT; state=" + (hybrid ? "Hybrid" : "Stock") +
                "; requiredStableFrames=" + RequiredStableTransitionFrames +
                "; timeoutSeconds=" + TransitionTimeoutSeconds +
                "; frame=" + Time.frameCount);
        }

        private static void TickWaitForState(bool hybrid)
        {
            if (EditorApplication.timeSinceStartup > transitionDeadline)
            {
                RequestFailure(
                    (hybrid ? "Hybrid acquisition" : "Stock restoration") +
                    " failed its bounded settle gate after " +
                    (Time.frameCount - transitionStartFrame) + " frames.");
                BeginAbortRecovery(pendingFailure);
                return;
            }

            if (Time.frameCount == lastTransitionFrame)
                return;
            lastTransitionFrame = Time.frameCount;

            RuntimeSnapshot current;
            string error;
            bool stateReady = TryBuildRuntimeSnapshot(out current, out error) &&
                IsExpectedState(current, hybrid) &&
                current.TargetCount == ExpectedTargetCount;
            if (!stateReady)
            {
                stableTransitionFrames = 0;
                return;
            }

            if (!hybrid &&
                !string.Equals(
                    baselineStockSignature,
                    current.RendererSignature,
                    StringComparison.Ordinal))
            {
                stableTransitionFrames = 0;
                return;
            }

            stableTransitionFrames++;
            if (stableTransitionFrames < RequiredStableTransitionFrames)
                return;

            if (hybrid)
                BeginSample("B1_hybrid", RunStage.CaptureB1, current.RendererSignature);
            else
                BeginSample("A1_stock", RunStage.CaptureA1, baselineStockSignature);
        }

        private static bool TryCaptureDynamicRendererSnapshot(
            out DynamicRendererSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            try
            {
                Camera mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    error = "main camera is unavailable for dynamic-renderer contribution accounting";
                    return false;
                }
                Plane[] cameraFrustum = GeometryUtility.CalculateFrustumPlanes(mainCamera);

                List<Component> owners = new List<Component>();
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>());
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<EnemyMotor>());
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>());
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<ParticleSystemRenderer>());
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<TrailRenderer>());
                AddDynamicRendererOwners(
                    owners,
                    UnityEngine.Object.FindObjectsOfType<LineRenderer>());
                owners.Sort(delegate(Component left, Component right)
                {
                    int rank = GetDynamicRendererOwnerRank(left).CompareTo(
                        GetDynamicRendererOwnerRank(right));
                    if (rank != 0)
                        return rank;
                    return left.GetInstanceID().CompareTo(right.GetInstanceID());
                });

                Dictionary<int, DynamicRendererObservation> byRendererId =
                    new Dictionary<int, DynamicRendererObservation>();
                for (int i = 0; i < owners.Count; i++)
                {
                    Component owner = owners[i];
                    if (owner == null)
                        continue;

                    Renderer[] renderers = owner.GetComponentsInChildren<Renderer>(true);
                    for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                    {
                        Renderer renderer = renderers[rendererIndex];
                        if (renderer == null)
                            continue;

                        int rendererId = renderer.GetInstanceID();
                        if (byRendererId.ContainsKey(rendererId))
                            continue;
                        if (byRendererId.Count >= MaxDynamicRendererObservations)
                        {
                            error = "dynamic actor renderer observation cap exceeded: " +
                                MaxDynamicRendererObservations;
                            return false;
                        }

                        MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
                        Mesh sharedMesh = meshFilter != null ? meshFilter.sharedMesh : null;
                        Material[] sharedMaterials = renderer.sharedMaterials;
                        bool isMobilePersonOwner = owner is MobilePersonNPC;
                        byRendererId.Add(rendererId, new DynamicRendererObservation
                        {
                            OwnerId = owner.GetInstanceID(),
                            OwnerType = owner.GetType().Name,
                            RendererId = rendererId,
                            RendererName = renderer.gameObject.name,
                            RendererType = renderer.GetType().Name,
                            Active = renderer.gameObject.activeInHierarchy,
                            Enabled = renderer.enabled,
                            Visible = renderer.isVisible,
                            CameraFrustumVisible = GeometryUtility.TestPlanesAABB(
                                cameraFrustum,
                                renderer.bounds),
                            ForceRenderingOff = renderer.forceRenderingOff,
                            MaterialSlotCount = sharedMaterials != null
                                ? sharedMaterials.Length
                                : 0,
                            HasTransformPositionSnapshot = true,
                            OwnerPosition = owner.transform.position,
                            RendererPosition = renderer.transform.position,
                            HasTransformPoseSnapshot = true,
                            OwnerRotation = owner.transform.rotation,
                            RendererRotation = renderer.transform.rotation,
                            OwnerLossyScale = owner.transform.lossyScale,
                            RendererLossyScale = renderer.transform.lossyScale,
                            MaterialIds = BuildDynamicRendererMaterialIds(sharedMaterials),
                            TextureIds = BuildDynamicRendererTextureIds(sharedMaterials),
                            MeshUvFingerprint = isMobilePersonOwner
                                ? BuildDynamicMeshUvFingerprint(sharedMesh)
                                : string.Empty,
                            HasMeshFilter = meshFilter != null,
                            MeshFilterId = meshFilter != null ? meshFilter.GetInstanceID() : 0,
                            SharedMeshId = sharedMesh != null ? sharedMesh.GetInstanceID() : 0,
                            SharedMeshName = sharedMesh != null ? sharedMesh.name : string.Empty,
                            MeshSubMeshCount = sharedMesh != null ? sharedMesh.subMeshCount : 0,
                            MeshVertexCount = sharedMesh != null ? sharedMesh.vertexCount : 0,
                            MeshTriangleCount = CountDynamicMeshTriangles(sharedMesh),
                            OwnerComponent = owner,
                            RendererComponent = renderer,
                        });
                    }
                }

                List<DynamicRendererObservation> observations =
                    new List<DynamicRendererObservation>(byRendererId.Values);
                snapshot = CreateDynamicRendererSnapshot(
                    observations,
                    MaxDynamicRendererObservations);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        internal static long CountDynamicMeshTriangles(Mesh mesh)
        {
            if (mesh == null)
                return 0;

            long triangleCount = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                long indexCount = mesh.GetIndexCount(i);
                switch (mesh.GetTopology(i))
                {
                    case MeshTopology.Triangles:
                        triangleCount += indexCount / 3;
                        break;
                    case MeshTopology.Quads:
                        triangleCount += (indexCount / 4) * 2;
                        break;
                }
            }

            return triangleCount;
        }

        private static void AddDynamicRendererOwners<T>(
            List<Component> owners,
            T[] components)
            where T : Component
        {
            if (components == null)
                return;
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] != null)
                    owners.Add(components[i]);
            }
        }

        private static int GetDynamicRendererOwnerRank(Component owner)
        {
            if (owner is MobilePersonNPC)
                return 0;
            if (owner is EnemyMotor)
                return 1;
            if (owner is DaggerfallEntityBehaviour)
                return 2;
            if (owner is ParticleSystemRenderer)
                return 3;
            if (owner is TrailRenderer)
                return 4;
            if (owner is LineRenderer)
                return 5;
            return 6;
        }

        private static string BuildDynamicRendererMaterialIds(Material[] materials)
        {
            if (materials == null || materials.Length == 0)
                return string.Empty;

            StringBuilder result = new StringBuilder(materials.Length * 8);
            for (int i = 0; i < materials.Length; i++)
            {
                if (i > 0)
                    result.Append(',');
                result.Append(materials[i] != null ? materials[i].GetInstanceID() : 0);
            }
            return result.ToString();
        }

        private static string BuildDynamicRendererTextureIds(Material[] materials)
        {
            if (materials == null || materials.Length == 0)
                return string.Empty;

            StringBuilder result = new StringBuilder(materials.Length * 24);
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                if (materialIndex > 0)
                    result.Append(';');

                Material material = materials[materialIndex];
                if (material == null)
                {
                    result.Append("null");
                    continue;
                }

                result.Append(material.GetInstanceID()).Append('{');
                string[] texturePropertyNames = material.GetTexturePropertyNames();
                Array.Sort(texturePropertyNames, StringComparer.Ordinal);
                for (int propertyIndex = 0; propertyIndex < texturePropertyNames.Length; propertyIndex++)
                {
                    if (propertyIndex > 0)
                        result.Append(',');

                    string propertyName = texturePropertyNames[propertyIndex];
                    Texture texture = material.GetTexture(propertyName);
                    result.Append(propertyName).Append('=')
                        .Append(texture == null ? "null" :
                            texture.name + "#" + texture.GetInstanceID().ToString(CultureInfo.InvariantCulture));
                }
                result.Append('}');
            }

            return result.ToString();
        }

        private static string BuildDynamicMeshUvFingerprint(Mesh mesh)
        {
            if (mesh == null)
                return string.Empty;

            Vector2[] uvs = mesh.uv;
            StringBuilder source = new StringBuilder(uvs.Length * 32 + 16);
            source.Append("count=").Append(uvs.Length.ToString(CultureInfo.InvariantCulture)).Append(';');
            for (int i = 0; i < uvs.Length; i++)
            {
                source.Append(uvs[i].x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(uvs[i].y.ToString("R", CultureInfo.InvariantCulture)).Append(';');
            }

            return Hash(source.ToString());
        }

        private static bool TryCaptureInvariant(
            out InvariantFingerprint fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;

            try
            {
                if (!EditorApplication.isPlaying || !Application.isPlaying)
                {
                    error = "qualified runtime is not in Play Mode";
                    return false;
                }

                if (activeBenchmarkProfile == null)
                {
                    error = "qualified RMB benchmark profile is unavailable";
                    return false;
                }

                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                GameManager manager = GameManager.Instance;
                Camera camera = Camera.main;
                if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated ||
                    dfu.WorldTime == null || manager == null ||
                    manager.PlayerMotor == null || manager.PlayerEntity == null ||
                    camera == null || !manager.PlayerEntity.GodMode)
                {
                    error = "gameplay, GodMode, WorldTime, player, or main camera readiness failed";
                    return false;
                }

                string scenePath = SceneManager.GetActiveScene().path;
                if (!string.Equals(
                        scenePath,
                        "Assets/Scenes/DaggerfallUnityGame.unity",
                        StringComparison.Ordinal))
                {
                    error = "active scene is not DaggerfallUnityGame";
                    return false;
                }

                PortableRuntimeV2UniversalRmbRuntimeTarget[] targets =
                    UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                if (targets.Length != ExpectedTargetCount)
                {
                    error = "target identity count changed: expected " +
                        ExpectedTargetCount + ", observed " + targets.Length;
                    return false;
                }

                Array.Sort(
                    targets,
                    delegate(
                        PortableRuntimeV2UniversalRmbRuntimeTarget a,
                        PortableRuntimeV2UniversalRmbRuntimeTarget b)
                    {
                        return a.GetInstanceID().CompareTo(b.GetInstanceID());
                    });

                StringBuilder targetIds = new StringBuilder(targets.Length * 12);
                SortedSet<string> conditions = new SortedSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < targets.Length; i++)
                {
                    PortableRuntimeV2UniversalRmbRuntimeTarget target = targets[i];
                    if (target == null)
                    {
                        error = "target was destroyed while building the scene fingerprint";
                        return false;
                    }

                    DaggerfallMesh owner = target.GetComponent<DaggerfallMesh>();
                    if (owner == null)
                    {
                        error = "a runtime target lost its DaggerfallMesh climate owner";
                        return false;
                    }

                    if (i > 0)
                        targetIds.Append(',');
                    targetIds.Append(target.GetInstanceID());
                    conditions.Add(owner.Climate + "/" + owner.Season);
                }

                MobilePersonNPC[] mobilePeople =
                    UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>();
                EnemyMotor[] enemies =
                    UnityEngine.Object.FindObjectsOfType<EnemyMotor>();
                DaggerfallEntityBehaviour[] entities =
                    UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
                List<string> actorIds = new List<string>(
                    mobilePeople.Length + enemies.Length + entities.Length);
                for (int i = 0; i < mobilePeople.Length; i++)
                    actorIds.Add("MobilePersonNPC:" + mobilePeople[i].GetInstanceID());
                for (int i = 0; i < enemies.Length; i++)
                    actorIds.Add("EnemyMotor:" + enemies[i].GetInstanceID());
                for (int i = 0; i < entities.Length; i++)
                    actorIds.Add("DaggerfallEntityBehaviour:" + entities[i].GetInstanceID());
                actorIds.Sort(StringComparer.Ordinal);
                ulong actorPoseHash = BuildActorPoseFingerprint(
                    mobilePeople,
                    enemies,
                    entities);

                var now = dfu.WorldTime.Now;
                fingerprint = new InvariantFingerprint
                {
                    ScenePath = scenePath,
                    SceneHandle = SceneManager.GetActiveScene().handle,
                    ActorIds = String.Join(",", actorIds),
                    ActorPoseHash = actorPoseHash,
                    TargetConditions = String.Join(",", conditions) + "|targets=" + targetIds,
                    WorldCondition = now.SeasonValue + "|day=" + now.IsDay +
                        "|night=" + now.IsNight + "|cityLights=" + now.IsCityLightsOn,
                    RenderSettings = "quality=" + QualitySettings.GetQualityLevel() +
                        "|vSync=" + QualitySettings.vSyncCount +
                        "|aa=" + QualitySettings.antiAliasing +
                        "|targetFrameRate=" + Application.targetFrameRate +
                        "|timeScale=" + Time.timeScale,
                    PlayerPosition = manager.PlayerMotor.transform.position,
                    PlayerRotation = manager.PlayerMotor.transform.rotation,
                    CameraPosition = camera.transform.position,
                    CameraRotation = camera.transform.rotation,
                    FieldOfView = camera.fieldOfView,
                    CameraAspect = camera.aspect,
                    ScreenWidth = Screen.width,
                    ScreenHeight = Screen.height,
                    Dfu = dfu,
                    Manager = manager,
                    PlayerMotor = manager.PlayerMotor,
                    PlayerEntity = manager.PlayerEntity,
                    Camera = camera,
                    Targets = (PortableRuntimeV2UniversalRmbRuntimeTarget[])targets.Clone(),
                    TargetOwners = new DaggerfallMesh[targets.Length],
                    TargetClimateValues = new int[targets.Length],
                    TargetSeasonValues = new int[targets.Length],
                    TargetEnabledStates = new bool[targets.Length],
                    ActorPoseEntries = BuildActorPoseEntries(mobilePeople, enemies, entities),
                    TargetLifecycleVersion =
                        PortableRuntimeV2UniversalRmbRuntimeTarget.EditorTargetLifecycleVersion,
                    WorldSeasonValue = (int)now.SeasonValue,
                    WorldIsDay = now.IsDay,
                    WorldIsNight = now.IsNight,
                    WorldCityLightsOn = now.IsCityLightsOn,
                    QualityLevel = QualitySettings.GetQualityLevel(),
                    VSyncCount = QualitySettings.vSyncCount,
                    AntiAliasing = QualitySettings.antiAliasing,
                    TargetFrameRate = Application.targetFrameRate,
                    TimeScale = Time.timeScale,
                };
                for (int i = 0; i < targets.Length; i++)
                {
                    DaggerfallMesh owner = targets[i].GetComponent<DaggerfallMesh>();
                    fingerprint.TargetOwners[i] = owner;
                    fingerprint.TargetClimateValues[i] = (int)owner.Climate;
                    fingerprint.TargetSeasonValues[i] = (int)owner.Season;
                    fingerprint.TargetEnabledStates[i] = targets[i].enabled;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = "read-only runtime fingerprint failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static ulong BuildActorPoseFingerprint(
            MobilePersonNPC[] mobilePeople,
            EnemyMotor[] enemies,
            DaggerfallEntityBehaviour[] entities)
        {
            return BuildActorPoseFingerprint(
                BuildActorPoseEntries(mobilePeople, enemies, entities));
        }

        private static ActorPoseEntry[] BuildActorPoseEntries(
            MobilePersonNPC[] mobilePeople,
            EnemyMotor[] enemies,
            DaggerfallEntityBehaviour[] entities)
        {
            int count = (mobilePeople == null ? 0 : mobilePeople.Length) +
                (enemies == null ? 0 : enemies.Length) +
                (entities == null ? 0 : entities.Length);
            ActorPoseEntry[] entries = new ActorPoseEntry[count];
            int index = 0;
            AddActorPoseEntries(entries, ref index, mobilePeople, 1u);
            AddActorPoseEntries(entries, ref index, enemies, 2u);
            AddActorPoseEntries(entries, ref index, entities, 3u);
            return entries;
        }

        private static void AddActorPoseEntries<T>(
            ActorPoseEntry[] entries,
            ref int index,
            T[] actors,
            uint category)
            where T : Component
        {
            if (actors == null)
                return;

            for (int i = 0; i < actors.Length; i++)
            {
                T actor = actors[i];
                if (actor == null)
                    continue;
                entries[index++] = new ActorPoseEntry
                {
                    Transform = actor.transform,
                    InstanceId = actor.GetInstanceID(),
                    Category = category,
                };
            }
        }

        internal static ulong BuildActorPoseFingerprint(ActorPoseEntry[] actors)
        {
            uint xor = 0u;
            uint sum = 0u;
            if (actors != null)
            {
                for (int i = 0; i < actors.Length; i++)
                    AccumulateActorPoseHash(ref xor, ref sum, actors[i]);
            }
            return ((ulong)xor << 32) | sum;
        }

        private static void AccumulateActorPoseHash(
            ref uint xor,
            ref uint sum,
            ActorPoseEntry actor)
        {
            Transform actorTransform = actor.Transform;
            bool alive = actorTransform != null;
            Vector3 position = alive ? actorTransform.position : Vector3.zero;
            unchecked
            {
                uint hash = 2166136261u;
                hash = (hash ^ actor.Category) * 16777619u;
                hash = (hash ^ (uint)actor.InstanceId) * 16777619u;
                hash = (hash ^ (alive ? 1u : 0u)) * 16777619u;
                hash = (hash ^ (uint)Mathf.RoundToInt(position.x * 100f)) * 16777619u;
                hash = (hash ^ (uint)Mathf.RoundToInt(position.y * 100f)) * 16777619u;
                hash = (hash ^ (uint)Mathf.RoundToInt(position.z * 100f)) * 16777619u;
                xor ^= hash;
                sum += (hash << 13) | (hash >> 19);
            }
        }

        private static bool TryValidateLiveInvariant(
            InvariantFingerprint expected,
            out string error)
        {
            error = null;
            try
            {
                if (expected == null || !EditorApplication.isPlaying || !Application.isPlaying ||
                    EditorApplication.isPaused || EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    error = "Play Mode, pause, compilation, asset-update, or invariant state changed";
                    return false;
                }

                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                GameManager manager = GameManager.Instance;
                Camera camera = Camera.main;
                if (dfu == null || !dfu.IsReady || !dfu.IsPathValidated || dfu.WorldTime == null ||
                    manager == null || manager.PlayerMotor == null || manager.PlayerEntity == null ||
                    camera == null || !manager.PlayerEntity.GodMode)
                {
                    error = "gameplay, GodMode, WorldTime, player, or main camera readiness failed";
                    return false;
                }

                if (!ReferenceEquals(dfu, expected.Dfu) ||
                    !ReferenceEquals(manager, expected.Manager) ||
                    !ReferenceEquals(manager.PlayerMotor, expected.PlayerMotor) ||
                    !ReferenceEquals(manager.PlayerEntity, expected.PlayerEntity) ||
                    !ReferenceEquals(camera, expected.Camera))
                {
                    error = "gameplay, player, or main-camera identity changed during the sequence";
                    return false;
                }

                if (SceneManager.GetActiveScene().handle != expected.SceneHandle)
                {
                    error = "active scene changed during the sequence";
                    return false;
                }

                if (PortableRuntimeV2UniversalRmbRuntimeTarget.EditorTargetLifecycleVersion !=
                    expected.TargetLifecycleVersion)
                {
                    error = "RMB target enable/disable lifecycle changed during the sequence";
                    return false;
                }

                if (expected.Targets == null || expected.TargetOwners == null ||
                    expected.TargetClimateValues == null || expected.TargetSeasonValues == null ||
                    expected.TargetEnabledStates == null ||
                    activeBenchmarkProfile == null ||
                    expected.Targets.Length != ExpectedTargetCount ||
                    expected.TargetOwners.Length != expected.Targets.Length ||
                    expected.TargetClimateValues.Length != expected.Targets.Length ||
                    expected.TargetSeasonValues.Length != expected.Targets.Length ||
                    expected.TargetEnabledStates.Length != expected.Targets.Length)
                {
                    error = "RMB target identity snapshot is incomplete";
                    return false;
                }

                for (int i = 0; i < expected.Targets.Length; i++)
                {
                    PortableRuntimeV2UniversalRmbRuntimeTarget target = expected.Targets[i];
                    DaggerfallMesh owner = expected.TargetOwners[i];
                    if (target == null || owner == null || target.transform != owner.transform ||
                        !target.gameObject.activeInHierarchy ||
                        target.enabled != expected.TargetEnabledStates[i] ||
                        (int)owner.Climate != expected.TargetClimateValues[i] ||
                        (int)owner.Season != expected.TargetSeasonValues[i])
                    {
                        error = "RMB target identity, climate, season, or activation changed during the sequence";
                        return false;
                    }
                }

                var now = dfu.WorldTime.Now;
                if ((int)now.SeasonValue != expected.WorldSeasonValue ||
                    now.IsDay != expected.WorldIsDay || now.IsNight != expected.WorldIsNight ||
                    now.IsCityLightsOn != expected.WorldCityLightsOn)
                {
                    error = "world season or day/night lighting condition changed";
                    return false;
                }

                if (QualitySettings.GetQualityLevel() != expected.QualityLevel ||
                    QualitySettings.vSyncCount != expected.VSyncCount ||
                    QualitySettings.antiAliasing != expected.AntiAliasing ||
                    Application.targetFrameRate != expected.TargetFrameRate ||
                    Time.timeScale != expected.TimeScale)
                {
                    error = "render or time-scale setting changed";
                    return false;
                }

                if (Screen.width != expected.ScreenWidth || Screen.height != expected.ScreenHeight)
                {
                    error = "Game View resolution changed";
                    return false;
                }

                Transform playerTransform = manager.PlayerMotor.transform;
                Transform cameraTransform = camera.transform;
                if ((expected.PlayerPosition - playerTransform.position).sqrMagnitude >
                        PositionToleranceSquared ||
                    Quaternion.Angle(expected.PlayerRotation, playerTransform.rotation) >
                        RotationToleranceDegrees ||
                    (expected.CameraPosition - cameraTransform.position).sqrMagnitude >
                        PositionToleranceSquared ||
                    Quaternion.Angle(expected.CameraRotation, cameraTransform.rotation) >
                        RotationToleranceDegrees ||
                    Mathf.Abs(expected.FieldOfView - camera.fieldOfView) > ProjectionTolerance ||
                    Mathf.Abs(expected.CameraAspect - camera.aspect) > ProjectionTolerance)
                {
                    error = "player/camera pose or projection changed during the sequence";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "read-only runtime invariant check failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static void ObserveActorPoseMovement()
        {
            if ((stage != RunStage.CaptureA0 &&
                 stage != RunStage.CaptureB1 &&
                 stage != RunStage.CaptureA1) ||
                currentSampleActorPoseEntries == null || currentSampleActorMotionObserved)
                return;

            if (BuildActorPoseFingerprint(currentSampleActorPoseEntries) !=
                currentSampleActorPoseHashStart)
                currentSampleActorMotionObserved = true;
        }

        internal static bool InvariantMatches(
            InvariantFingerprint expected,
            InvariantFingerprint current,
            out string reason)
        {
            reason = null;
            if (!string.Equals(expected.ScenePath, current.ScenePath, StringComparison.Ordinal))
                reason = "active scene changed during the sequence";
            else if (!string.Equals(
                         expected.TargetConditions,
                         current.TargetConditions,
                         StringComparison.Ordinal))
                reason = "RMB target identity, climate, or season changed";
            else if (!string.Equals(expected.WorldCondition, current.WorldCondition, StringComparison.Ordinal))
                reason = "world season or day/night lighting condition changed";
            else if (!string.Equals(expected.RenderSettings, current.RenderSettings, StringComparison.Ordinal))
                reason = "render or time-scale setting changed";
            else if (expected.ScreenWidth != current.ScreenWidth ||
                expected.ScreenHeight != current.ScreenHeight)
                reason = "Game View resolution changed";
            else if ((expected.PlayerPosition - current.PlayerPosition).sqrMagnitude >
                    PositionToleranceSquared ||
                Quaternion.Angle(expected.PlayerRotation, current.PlayerRotation) >
                    RotationToleranceDegrees ||
                (expected.CameraPosition - current.CameraPosition).sqrMagnitude >
                    PositionToleranceSquared ||
                Quaternion.Angle(expected.CameraRotation, current.CameraRotation) >
                    RotationToleranceDegrees ||
                Math.Abs(expected.FieldOfView - current.FieldOfView) > ProjectionTolerance ||
                Math.Abs(expected.CameraAspect - current.CameraAspect) > ProjectionTolerance)
                reason = "player/camera pose or projection changed";
            return reason == null;
        }

        private static int CountActorIdentities(string actorIds)
        {
            return string.IsNullOrEmpty(actorIds)
                ? 0
                : actorIds.Split(',').Length;
        }

        internal static string DescribeActorIdentityDifference(
            string beforeActorIds,
            string afterActorIds,
            int maxRows)
        {
            SortedSet<string> before = ParseActorIdentities(beforeActorIds);
            SortedSet<string> after = ParseActorIdentities(afterActorIds);
            List<string> added = new List<string>();
            List<string> removed = new List<string>();

            foreach (string identity in before)
            {
                if (!after.Contains(identity))
                    removed.Add(identity);
            }

            foreach (string identity in after)
            {
                if (!before.Contains(identity))
                    added.Add(identity);
            }

            return "added=" + FormatActorIdentityDiffList(added, maxRows) +
                "; removed=" + FormatActorIdentityDiffList(removed, maxRows);
        }

        private static SortedSet<string> ParseActorIdentities(string actorIds)
        {
            SortedSet<string> identities = new SortedSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(actorIds))
                return identities;

            string[] values = actorIds.Split(',');
            for (int i = 0; i < values.Length; i++)
            {
                string identity = values[i].Trim();
                if (identity.Length != 0)
                    identities.Add(identity);
            }
            return identities;
        }

        private static string FormatActorIdentityDiffList(List<string> identities, int maxRows)
        {
            int rowLimit = Math.Max(0, maxRows);
            int emitted = Math.Min(identities.Count, rowLimit);
            StringBuilder result = new StringBuilder(64);
            result.Append("count=").Append(identities.Count).Append(";items=[");
            for (int i = 0; i < emitted; i++)
            {
                if (i > 0)
                    result.Append(',');
                result.Append(identities[i]);
            }
            result.Append("];omitted=").Append(identities.Count - emitted);
            return result.ToString();
        }

        private static bool TryBuildRuntimeSnapshot(
            out RuntimeSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            try
            {
                Camera mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    error = "main camera is unavailable for RMB submission accounting";
                    return false;
                }
                Plane[] cameraFrustum = GeometryUtility.CalculateFrustumPlanes(mainCamera);
                PortableRuntimeV2UniversalRmbRuntimeTarget[] targets =
                    UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                Array.Sort(
                    targets,
                    delegate(
                        PortableRuntimeV2UniversalRmbRuntimeTarget a,
                        PortableRuntimeV2UniversalRmbRuntimeTarget b)
                    {
                        return a.GetInstanceID().CompareTo(b.GetInstanceID());
                    });

                RuntimeSnapshot result = new RuntimeSnapshot
                {
                    TargetCount = targets.Length,
                    PackageLeases = PortableRuntimeV2UniversalRmbRuntimePackage.ActiveLeaseCount,
                };
                StringBuilder signature = new StringBuilder(targets.Length * 96);

                for (int i = 0; i < targets.Length; i++)
                {
                    PortableRuntimeV2UniversalRmbRuntimeTarget target = targets[i];
                    if (target == null)
                    {
                        error = "RMB runtime target disappeared";
                        return false;
                    }

                    string sourceIdentity;
                    string sourceIdentityError;
                    if (!target.TryGetEditorMatchedReplaySourceIdentity(
                            out sourceIdentity,
                            out sourceIdentityError))
                    {
                        error = sourceIdentityError ??
                            "runtime target lacks qualified source identity";
                        return false;
                    }
                    result.SourceIdentityCount++;

                    if (target.IsHybridActive)
                        result.TargetLeases++;
                    if (target.IsHybridReleasePending)
                        result.PendingReleases++;

                    DaggerfallMesh owner = target.GetComponent<DaggerfallMesh>();
                    MeshFilter filter = target.GetComponent<MeshFilter>();
                    MeshRenderer renderer = target.GetComponent<MeshRenderer>();
                    Material[] sourceMaterials = renderer != null
                        ? renderer.sharedMaterials
                        : null;
                    if (owner == null || filter == null || renderer == null ||
                        filter.sharedMesh == null || sourceMaterials == null)
                    {
                        error = "RMB source mesh/material boundary is unavailable";
                        return false;
                    }

                    if (filter.sharedMesh.subMeshCount != sourceMaterials.Length)
                    {
                        error = "RMB source submesh/material slot count mismatch for " +
                            target.name + "#" + target.GetInstanceID();
                        return false;
                    }

                    if (target.gameObject.activeInHierarchy && renderer.enabled &&
                        !renderer.forceRenderingOff &&
                        GeometryUtility.TestPlanesAABB(cameraFrustum, renderer.bounds))
                    {
                        result.CameraVisibleRmbTargets++;
                        result.CameraVisibleRmbSubmissionSlots += sourceMaterials.Length;
                    }

                    PortableRuntimeV2ExteriorRendererAuthorityKind authority =
                        PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer);
                    if (authority == PortableRuntimeV2ExteriorRendererAuthorityKind.PartialV2)
                        result.PartialV2++;
                    else if (authority == PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation)
                        result.StockTierPresentation++;
                    else if (authority == PortableRuntimeV2ExteriorRendererAuthorityKind.DistanceCulling)
                        result.DistanceCulling++;
                    else if (authority == PortableRuntimeV2ExteriorRendererAuthorityKind.None)
                        result.NoAuthority++;

                    Transform windows = target.transform.Find(WindowObjectName);
                    bool windowsActive = windows != null && windows.gameObject.activeInHierarchy;
                    if (windowsActive)
                        result.ActiveWindows++;

                    signature.Append(target.GetInstanceID()).Append('|')
                        .Append(sourceIdentity).Append('|')
                        .Append(renderer.GetInstanceID()).Append('|')
                        .Append(owner.Climate).Append('/').Append(owner.Season).Append('|')
                        .Append(filter.sharedMesh.GetInstanceID()).Append('|')
                        .Append(renderer.enabled ? '1' : '0').Append('|')
                        .Append((byte)authority).Append('|');
                    AppendMaterials(signature, sourceMaterials);
                    signature.Append("|W:");
                    if (windowsActive)
                    {
                        MeshFilter windowFilter = windows.GetComponent<MeshFilter>();
                        MeshRenderer windowRenderer = windows.GetComponent<MeshRenderer>();
                        Material[] windowMaterials = windowRenderer != null
                            ? windowRenderer.sharedMaterials
                            : null;
                        if (windowFilter == null || windowRenderer == null ||
                            windowFilter.sharedMesh == null ||
                            windowMaterials == null)
                        {
                            error = "active dynamic-window presentation is incomplete";
                            return false;
                        }

                        if (windowFilter.sharedMesh.subMeshCount != windowMaterials.Length)
                        {
                            error = "active dynamic-window submesh/material slot count mismatch for " +
                                target.name + "#" + target.GetInstanceID();
                            return false;
                        }

                        if (windows.gameObject.activeInHierarchy && windowRenderer.enabled &&
                            !windowRenderer.forceRenderingOff &&
                            GeometryUtility.TestPlanesAABB(cameraFrustum, windowRenderer.bounds))
                        {
                            result.CameraVisibleRmbSubmissionSlots += windowMaterials.Length;
                        }

                        signature.Append(windows.GetInstanceID()).Append('/')
                            .Append(windowFilter.sharedMesh.GetInstanceID()).Append('/')
                            .Append(windowRenderer.enabled ? '1' : '0').Append('/');
                        AppendMaterials(signature, windowMaterials);
                    }
                    else
                    {
                        signature.Append("inactive");
                    }
                    signature.AppendLine();
                }

                result.RendererSignature = signature.ToString();
                snapshot = result;
                return true;
            }
            catch (Exception exception)
            {
                error = "renderer snapshot failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static void AppendMaterials(StringBuilder builder, Material[] materials)
        {
            if (materials == null)
            {
                builder.Append("null");
                return;
            }

            for (int i = 0; i < materials.Length; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(materials[i] == null ? 0 : materials[i].GetInstanceID());
            }
        }

        private static bool IsStockReady(RuntimeSnapshot snapshot)
        {
            return activeBenchmarkProfile != null && snapshot != null && IsStockSnapshotReady(
                snapshot.TargetCount,
                snapshot.PackageLeases,
                snapshot.TargetLeases,
                snapshot.PendingReleases,
                snapshot.ActiveWindows,
                snapshot.PartialV2,
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled,
                ExpectedTargetCount);
        }

        internal static bool IsStockSnapshotReady(
            int targetCount,
            int packageLeases,
            int targetLeases,
            int pendingReleases,
            int activeWindows,
            int partialV2AuthorityCount,
            bool runtimeOptInEnabled)
        {
            return IsStockSnapshotReady(
                targetCount,
                packageLeases,
                targetLeases,
                pendingReleases,
                activeWindows,
                partialV2AuthorityCount,
                runtimeOptInEnabled,
                RequiredTargetCount);
        }

        internal static bool IsStockSnapshotReady(
            int targetCount,
            int packageLeases,
            int targetLeases,
            int pendingReleases,
            int activeWindows,
            int partialV2AuthorityCount,
            bool runtimeOptInEnabled,
            int expectedTargetCount)
        {
            return expectedTargetCount > 0 && targetCount == expectedTargetCount &&
                packageLeases == 0 &&
                targetLeases == 0 &&
                pendingReleases == 0 &&
                activeWindows == 0 &&
                partialV2AuthorityCount == 0 &&
                !runtimeOptInEnabled;
        }

internal static bool TryValidateProvisionedStockTargets(
            out int targetCount,
            out string evidence)
        {
            BenchmarkProfile selectedProfile;
            string profileError;
            bool profileReady = TryResolveSelectedBenchmarkProfile(
                SessionState.GetString(LoaderResultSessionKey, string.Empty),
                false,
                out selectedProfile,
                out profileError);
            activeBenchmarkProfile = profileReady ? selectedProfile : null;

            targetCount = -1;
            RuntimeSnapshot snapshot;
            string snapshotError;
            bool snapshotAvailable = TryBuildRuntimeSnapshot(out snapshot, out snapshotError);
            if (snapshot != null)
                targetCount = snapshot.TargetCount;

            bool provisioningEnabled =
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled;
            bool runtimeOptInEnabled =
                PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled;
            bool exactStockState = profileReady && snapshotAvailable && IsStockReady(snapshot) &&
                !string.IsNullOrEmpty(snapshot.RendererSignature);
            bool ready = provisioningEnabled && !runtimeOptInEnabled && exactStockState;

            StringBuilder result = new StringBuilder(512);
            result.Append("editorTargetProvisioning=").Append(provisioningEnabled)
                .Append("; runtimeOptIn=").Append(runtimeOptInEnabled)
                .Append("; benchmarkProfile=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.Id)
                .Append("; snapshotAvailable=").Append(snapshotAvailable)
                .Append("; exactStockState=").Append(exactStockState)
                .Append("; targets=").Append(targetCount).Append('/')
                .Append(activeBenchmarkProfile == null ? -1 : ExpectedTargetCount);
            if (!string.IsNullOrEmpty(profileError))
                result.Append("; profileError=").Append(profileError);
            if (!string.IsNullOrEmpty(snapshotError))
                result.Append("; snapshotError=").Append(snapshotError);
            if (snapshot != null)
            {
                result.Append("; packageLeases=").Append(snapshot.PackageLeases)
                    .Append("; targetLeases=").Append(snapshot.TargetLeases)
                    .Append("; pendingReleases=").Append(snapshot.PendingReleases)
                    .Append("; activeWindows=").Append(snapshot.ActiveWindows)
                    .Append("; partialV2Authority=").Append(snapshot.PartialV2)
                    .Append("; rendererSignatureSha256=").Append(Hash(snapshot.RendererSignature));
            }
            evidence = result.ToString();
            return ready;
        }


        private static bool IsHybridReady(RuntimeSnapshot snapshot)
        {
            return activeBenchmarkProfile != null && snapshot != null &&
                IsHybridSnapshotReady(
                    activeBenchmarkProfile,
                    snapshot.TargetCount,
                    snapshot.PackageLeases,
                    snapshot.TargetLeases,
                    snapshot.PendingReleases,
                    snapshot.ActiveWindows,
                    snapshot.PartialV2,
                    snapshot.StockTierPresentation,
                    snapshot.DistanceCulling,
                    snapshot.NoAuthority);
        }

        internal static bool IsHybridSnapshotReady(
            BenchmarkProfile profile,
            int targetCount,
            int packageLeases,
            int targetLeases,
            int pendingReleases,
            int activeWindows,
            int partialV2,
            int stockTierPresentation,
            int distanceCulling,
            int noAuthority)
        {
            return profile != null &&
                targetCount == profile.TargetCount &&
                packageLeases == profile.HybridCount &&
                targetLeases == profile.HybridCount &&
                pendingReleases == 0 &&
                activeWindows == profile.WindowCount &&
                partialV2 == profile.PartialV2Count &&
                stockTierPresentation == profile.StockTierPresentationCount &&
                distanceCulling == profile.DistanceCullingCount &&
                noAuthority == profile.NoAuthorityCount;
        }

        private static bool IsExpectedState(RuntimeSnapshot snapshot, bool hybrid)
        {
            return hybrid ? IsHybridReady(snapshot) : IsStockReady(snapshot);
        }

        private static bool TryCaptureScreenshot(
            string label,
            out string path,
            out string error)
        {
            path = null;
            error = null;
            try
            {
                Directory.CreateDirectory(screenshotDirectory);
                path = Path.Combine(screenshotDirectory, label + ".png");
                if (File.Exists(path))
                {
                    error = "unique run folder already contains " + label + ".png";
                    return false;
                }
                ScreenCapture.CaptureScreenshot(path);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        internal static bool TryParseSampleReport(
            string report,
            string expectedReason,
            out Sample parsedSample,
            out string error)
        {
            parsedSample = null;
            error = null;
            if (string.IsNullOrEmpty(report))
            {
                error = "report is missing";
                return false;
            }

            if (report.IndexOf(
                    "phase=Complete reason=" + expectedReason + " timedOut=False",
                    StringComparison.Ordinal) < 0)
            {
                error = "capture phase/reason/timeout did not pass";
                return false;
            }

            if (report.IndexOf(
                    "frames.warmup=180/180 measured=600/600",
                    StringComparison.Ordinal) < 0)
            {
                error = "the complete 180+600 frame gate did not pass";
                return false;
            }

            Match frameMatch = FrameLine.Match(report);
            double frameMean;
            double frameP95;
            double frameMax;
            if (!frameMatch.Success ||
                !TryReadPositive(frameMatch.Groups[1].Value, out frameMean) ||
                !TryReadPositive(frameMatch.Groups[2].Value, out frameP95) ||
                !TryReadPositive(frameMatch.Groups[3].Value, out frameMax))
            {
                error = "frame mean/p95/max is missing, zero, or invalid";
                return false;
            }

            Sample sample = new Sample
            {
                Label = expectedReason,
                Report = report,
                FrameMean = frameMean,
                FrameP95 = frameP95,
                FrameMax = frameMax,
            };

            MatchCollection matches = MetricLine.Matches(report);
            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];
                string label = match.Groups[1].Value;
                int samples;
                double mean;
                double p95;
                double max;
                string source = match.Groups[6].Value.Trim();
                if (!int.TryParse(match.Groups[2].Value, out samples) ||
                    samples != MeasuredFrames ||
                    !TryReadPositive(match.Groups[3].Value, out mean) ||
                    !TryReadPositive(match.Groups[4].Value, out p95) ||
                    !TryReadPositive(match.Groups[5].Value, out max) ||
                    mean > max || p95 > max ||
                    string.IsNullOrEmpty(source) ||
                    string.Equals(source, "UNAVAILABLE", StringComparison.OrdinalIgnoreCase))
                {
                    error = "metric " + label + " has missing/zero samples or no ProfilerRecorder source";
                    return false;
                }

                if (sample.Metrics.ContainsKey(label))
                {
                    error = "metric " + label + " was reported more than once";
                    return false;
                }

                sample.Metrics.Add(label, new MetricSummary
                {
                    Samples = samples,
                    Mean = mean,
                    P95 = p95,
                    Max = max,
                    Source = source,
                });
            }

            for (int i = 0; i < RequiredMetrics.Length; i++)
            {
                if (!sample.Metrics.ContainsKey(RequiredMetrics[i]))
                {
                    error = "required nonzero ProfilerRecorder metric is missing: " +
                        RequiredMetrics[i];
                    return false;
                }
            }

            parsedSample = sample;
            return true;
        }

        internal static bool TryReadPositive(string text, out double value)
        {
            value = 0.0;
            Match match = NumberPrefix.Match(text ?? string.Empty);
            return match.Success &&
                double.TryParse(
                    match.Value,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out value) &&
                !double.IsNaN(value) &&
                !double.IsInfinity(value) &&
                value > 0.0;
        }

        private static void CompleteSequence()
        {
            bool controlsMatch = string.Equals(
                sampleA0.RendererSignature,
                sampleA1.RendererSignature,
                StringComparison.Ordinal);
            bool sourcesMatch = MetricSourcesMatch(sampleA0, sampleB1) &&
                MetricSourcesMatch(sampleA1, sampleB1);
            bool dynamicRendererStatesMatch = DynamicRendererSnapshotsMatchAcrossSamples(
                sampleA0.DynamicRendererStart,
                sampleA0.DynamicRendererEnd,
                sampleB1.DynamicRendererStart,
                sampleB1.DynamicRendererEnd,
                sampleA1.DynamicRendererStart,
                sampleA1.DynamicRendererEnd);
            bool dynamicRendererPositionsMatch = DynamicRendererPositionsMatchAcrossSamples(
                sampleA0.DynamicRendererStart,
                sampleA0.DynamicRendererEnd,
                sampleB1.DynamicRendererStart,
                sampleB1.DynamicRendererEnd,
                sampleA1.DynamicRendererStart,
                sampleA1.DynamicRendererEnd);
            DynamicRendererLoadRange dynamicLoad;
            bool dynamicLoadAvailable = TrySummarizeDynamicRendererLoadRange(
                new[]
                {
                    sampleA0.DynamicRendererStart,
                    sampleA0.DynamicRendererEnd,
                    sampleB1.DynamicRendererStart,
                    sampleB1.DynamicRendererEnd,
                    sampleA1.DynamicRendererStart,
                    sampleA1.DynamicRendererEnd,
                },
                out dynamicLoad);
            bool worldTimeMatches = WorldTimeMatchesAcrossSamples(sampleA0, sampleB1, sampleA1);

            double drawCallUncertainty = double.PositiveInfinity;
            double batchUncertainty = double.PositiveInfinity;
            double setPassUncertainty = double.PositiveInfinity;
            double triangleUncertainty = double.PositiveInfinity;
            double vertexUncertainty = double.PositiveInfinity;
            double cpuFrameUncertainty = double.PositiveInfinity;
            bool controlVariabilityAvailable =
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "drawcalls", out drawCallUncertainty) &&
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "batches", out batchUncertainty) &&
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "setpass", out setPassUncertainty) &&
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "triangles", out triangleUncertainty) &&
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "vertices", out vertexUncertainty) &&
                TryGetCounterControlUncertainty(sampleA0, sampleA1, "cpu.frame", out cpuFrameUncertainty);

            bool rmbFrustumCoverageStable = RmbFrustumCoverageStable(
                sampleA0,
                sampleB1,
                sampleA1);
            bool actorCompositionStable = ActorCompositionMatchesAcrossSamples(
                sampleA0,
                sampleB1,
                sampleA1);
            bool actorMotionObservedInCapture =
                sampleA0.ActorMotionObservedInCapture ||
                sampleB1.ActorMotionObservedInCapture ||
                sampleA1.ActorMotionObservedInCapture;
            bool actorLoadStableForVisibleRange = actorCompositionStable &&
                dynamicRendererPositionsMatch && !actorMotionObservedInCapture;
            long stockRmbSlots = (sampleA0.CameraVisibleRmbSubmissionSlotsStart +
                sampleA1.CameraVisibleRmbSubmissionSlotsStart) / 2;
            long rmbSubmissionSlotSaving = stockRmbSlots -
                sampleB1.CameraVisibleRmbSubmissionSlotsStart;
            long dynamicActorSubmissionEnvelope =
                DynamicActorSubmissionEnvelope(
                    dynamicLoadAvailable,
                    dynamicLoad,
                    actorCompositionStable,
                    dynamicRendererPositionsMatch,
                    actorMotionObservedInCapture);
            long dynamicActorMaterialEnvelope = actorLoadStableForVisibleRange
                ? dynamicLoad.VisibleMaterialSlotRange
                : dynamicLoad.MaximumPotentialMaterialSlotUpperBound;
            long dynamicActorTriangleEnvelope = actorLoadStableForVisibleRange
                ? dynamicLoad.VisibleTriangleRange
                : dynamicLoad.MaximumPotentialTriangleUpperBound;
            long dynamicActorVertexEnvelope = actorLoadStableForVisibleRange
                ? dynamicLoad.VisibleVertexRange
                : dynamicLoad.MaximumPotentialVertexUpperBound;
            double stockDrawCalls = (sampleA0.Metrics["drawcalls"].Mean +
                sampleA1.Metrics["drawcalls"].Mean) * 0.5;
            bool drawCallSavingBeyondUncertainty = dynamicLoadAvailable &&
                controlVariabilityAvailable &&
                IsHybridDeltaBeyondUncertainty(
                    stockDrawCalls,
                    sampleB1.Metrics["drawcalls"].Mean,
                    drawCallUncertainty,
                    dynamicActorSubmissionEnvelope);
            bool rmbSubmissionSavingAttributable = dynamicLoadAvailable &&
                rmbFrustumCoverageStable && rmbSubmissionSlotSaving > 0 &&
                rmbSubmissionSlotSaving > dynamicActorSubmissionEnvelope;
            bool actorLoadAccountedForPerformance =
                DynamicActorLoadAttributionPass(
                    dynamicLoadAvailable,
                    dynamicActorSubmissionEnvelope,
                    rmbFrustumCoverageStable,
                    rmbSubmissionSlotSaving,
                    stockDrawCalls,
                    sampleB1.Metrics["drawcalls"].Mean,
                    drawCallUncertainty);
            bool countersDoNotRegress = dynamicLoadAvailable && controlVariabilityAvailable &&
                IsWithinControlVariability(sampleA0, sampleB1, sampleA1, "batches",
                    batchUncertainty + dynamicActorSubmissionEnvelope) &&
                IsWithinControlVariability(sampleA0, sampleB1, sampleA1, "setpass",
                    setPassUncertainty + dynamicActorMaterialEnvelope) &&
                IsWithinControlVariability(sampleA0, sampleB1, sampleA1, "triangles",
                    triangleUncertainty + dynamicActorTriangleEnvelope) &&
                IsWithinControlVariability(sampleA0, sampleB1, sampleA1, "vertices",
                    vertexUncertainty + dynamicActorVertexEnvelope) &&
                IsWithinControlVariability(sampleA0, sampleB1, sampleA1, "cpu.frame",
                    cpuFrameUncertainty);
            bool rmbSequenceFunctional = RmbFunctionalChecksPass(
                sampleA0,
                sampleB1,
                sampleA1,
                controlsMatch,
                rmbFrustumCoverageStable,
                worldTimeMatches);
            bool wholeFramePerformanceQualified = sourcesMatch && dynamicLoadAvailable &&
                controlVariabilityAvailable && actorLoadAccountedForPerformance &&
                countersDoNotRegress && worldTimeMatches;
            bool qualified = rmbSequenceFunctional && wholeFramePerformanceQualified;

            StringBuilder result = new StringBuilder(6144);
            result.Append("RMB_PROFILERRECORDER_STOCK_HYBRID_STOCK; outcome=")
                .Append(qualified ? "QUALIFIED" : "UNQUALIFIED")
                .Append("; source=Frame Work ProfilerRecorder")
                .Append("; benchmarkProfile=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.Id)
                .Append("; saveName=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.SaveName)
                .Append("; character=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.CharacterName)
                .Append("; saveKey=")
                .Append(SessionState.GetInt(CodexStartAndLoadLatestSave.SaveKeyPreferenceKey, -1))
                .Append("; scene=").Append(baselineInvariant.ScenePath)
                .Append("; resolution=").Append(baselineInvariant.ScreenWidth)
                .Append('x').Append(baselineInvariant.ScreenHeight)
                .Append("; rmbSequenceFunctional=").Append(rmbSequenceFunctional ? "PASS" : "FAIL")
                .Append("; stockRestoration=").Append(controlsMatch ? "exact" : "FAIL")
                .Append("; wholeFramePerformance=")
                .Append(wholeFramePerformanceQualified ? "QUALIFIED" : "UNQUALIFIED")
                .Append("; dynamicActorLoadAttribution=")
                .Append(actorLoadAccountedForPerformance ? "PASS" : "FAIL")
                .Append("; dynamicActorLoadEnvelope=")
                .Append(dynamicActorSubmissionEnvelope)
                .Append("; dynamicActorLoadEnvelopeMode=")
                .Append(actorLoadStableForVisibleRange
                    ? "visible-boundary-range"
                    : "all-active-renderer-upper-bound")
                .Append("; dynamicActorMaterialEnvelope=")
                .Append(dynamicActorMaterialEnvelope)
                .Append("; dynamicActorTriangleEnvelope=")
                .Append(dynamicActorTriangleEnvelope)
                .Append("; dynamicActorVertexEnvelope=")
                .Append(dynamicActorVertexEnvelope)
                .Append("; actorCompositionAtBoundaries=")
                .Append(actorCompositionStable ? "stable" : "variable")
                .Append("; dynamicRendererPositionsAtBoundaries=")
                .Append(dynamicRendererPositionsMatch ? "stable" : "variable")
                .Append("; actorMotionObservedInCapture=")
                .Append(actorMotionObservedInCapture ? "true" : "false")
                .Append("; actorIdsA0Start=").Append(Hash(sampleA0.ActorIdsStart))
                .Append("; actorIdsA0End=").Append(Hash(sampleA0.ActorIdsEnd))
                .Append("; actorIdsB1Start=").Append(Hash(sampleB1.ActorIdsStart))
                .Append("; actorIdsB1End=").Append(Hash(sampleB1.ActorIdsEnd))
                .Append("; actorIdsA1Start=").Append(Hash(sampleA1.ActorIdsStart))
                .Append("; actorIdsA1End=").Append(Hash(sampleA1.ActorIdsEnd))
                .Append("; climateSeasonStable=true; conditions=")
                .Append(Hash(baselineInvariant.TargetConditions + "|" + baselineInvariant.WorldCondition))
                .Append("; warmup=180; measured=600 per state")
                .Append("; targetStates=A0:")
                .Append(activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.TargetCount)
                .Append("/0lease/0window,B1:")
                .Append(activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.TargetCount)
                .Append('/')
                .Append(activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.HybridCount)
                .Append("lease/")
                .Append(activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.WindowCount)
                .Append("window,A1:")
                .Append(activeBenchmarkProfile == null ? 0 : activeBenchmarkProfile.TargetCount)
                .Append("/0lease/0window")
                .Append("; stockRendererSignatureA0A1=").Append(controlsMatch ? "exact" : "MISMATCH")
                .Append("; profilerSourcesA0B1A1=").Append(sourcesMatch ? "same" : "MISMATCH")
                .Append("; stockCounterVariability=measured")
                .Append("; counterUncertainty.drawcalls=").Append(drawCallUncertainty.ToString("0.###", CultureInfo.InvariantCulture))
                .Append("; counterUncertainty.cpuFrameMs=").Append(cpuFrameUncertainty.ToString("0.###", CultureInfo.InvariantCulture))
                .Append("; dynamicRendererBoundaryStateDiagnostic=")
                .Append(dynamicRendererStatesMatch ? "exact" : "MISMATCH")
                .Append("; dynamicRendererPositionDiagnostic=")
                .Append(dynamicRendererPositionsMatch ? "exact" : "MISMATCH")
                .Append("; dynamicActorLoadAccounting=").Append(dynamicLoadAvailable ? "available" : "UNAVAILABLE")
                .Append("; dynamicActorLoadRange=visibleRenderers:")
                .Append(dynamicLoad.MaximumVisibleRenderers - dynamicLoad.MinimumVisibleRenderers)
                .Append(",visibleMaterialSlots:").Append(dynamicLoad.VisibleMaterialSlotRange)
                .Append(",visibleSubmissionUpperBound:").Append(dynamicLoad.VisibleSubmissionRange)
                .Append(",maximumPotentialSubmissionUpperBound:")
                .Append(dynamicLoad.MaximumPotentialSubmissionUpperBound)
                .Append(",maximumPotentialMaterialSlots:")
                .Append(dynamicLoad.MaximumPotentialMaterialSlotUpperBound)
                .Append(",maximumPotentialTriangles:")
                .Append(dynamicLoad.MaximumPotentialTriangleUpperBound)
                .Append(",maximumPotentialVertices:")
                .Append(dynamicLoad.MaximumPotentialVertexUpperBound)
                .Append(",triangles:").Append(dynamicLoad.VisibleTriangleRange)
                .Append(",vertices:").Append(dynamicLoad.VisibleVertexRange)
                .Append("; rmbCameraFrustumTargets=A0:")
                .Append(sampleA0.CameraVisibleRmbTargetsStart)
                .Append(",B1:").Append(sampleB1.CameraVisibleRmbTargetsStart)
                .Append(",A1:").Append(sampleA1.CameraVisibleRmbTargetsStart)
                .Append("; rmbCameraFrustumSubmissionSlots=A0:")
                .Append(sampleA0.CameraVisibleRmbSubmissionSlotsStart)
                .Append(",B1:").Append(sampleB1.CameraVisibleRmbSubmissionSlotsStart)
                .Append(",A1:").Append(sampleA1.CameraVisibleRmbSubmissionSlotsStart)
                .Append("; rmbFrustumSubmissionSlotSaving=").Append(rmbSubmissionSlotSaving)
                .Append("; rmbSubmissionAttribution=").Append(rmbSubmissionSavingAttributable ? "PASS" : "FAIL")
                .Append("; drawCallAttribution=").Append(drawCallSavingBeyondUncertainty ? "PASS" : "UNCERTAIN")
                .Append("; counterNoRegression=").Append(countersDoNotRegress ? "PASS" : "FAIL")
                .Append("; worldTimeControlA0B1A1=").Append(
                    worldTimeMatches ? "same-semantic-condition-and-monotonic" : "MISMATCH")
                .Append("; screenshots=").Append(screenshotDirectory)
                .AppendLine();

            result.Append("dynamicRendererA0A1Diff=")
                .Append(DescribeDynamicRendererDifference(
                    sampleA0.DynamicRendererEnd,
                    sampleA1.DynamicRendererEnd,
                    MaxDynamicRendererDiffRows))
                .AppendLine();

            AppendSample(result, "A0 Stock", sampleA0);
            AppendSample(result, "B1 Hybrid", sampleB1);
            AppendSample(result, "A1 Stock", sampleA1);
            if (qualified)
                AppendDeltas(result);
            else
                result.AppendLine("performanceDelta=diagnostic-only; an integrity, attribution, actor-load envelope, variability, or no-regression gate failed.");

            restorationResult = "Stock opt-out; leases/windows zero; exact A0/A1 renderer signature restored.";
            FinishRun(result.ToString(), qualified, true);
        }

        private static bool IsWithinControlVariability(
            Sample stockA0,
            Sample hybrid,
            Sample stockA1,
            string metricName,
            double uncertainty)
        {
            if (stockA0 == null || hybrid == null || stockA1 == null ||
                double.IsNaN(uncertainty) || double.IsInfinity(uncertainty) || uncertainty < 0.0)
            {
                return false;
            }

            MetricSummary a0;
            MetricSummary b1;
            MetricSummary a1;
            if (!stockA0.Metrics.TryGetValue(metricName, out a0) ||
                !hybrid.Metrics.TryGetValue(metricName, out b1) ||
                !stockA1.Metrics.TryGetValue(metricName, out a1))
            {
                return false;
            }

            double stockMean = (a0.Mean + a1.Mean) * 0.5;
            double stockP95 = (a0.P95 + a1.P95) * 0.5;
            double stockMaximum = (a0.Max + a1.Max) * 0.5;
            return b1.Mean <= stockMean + uncertainty &&
                b1.P95 <= stockP95 + uncertainty &&
                b1.Max <= stockMaximum + uncertainty;
        }

        internal static bool RmbFrustumCoverageStable(
            Sample stockA0,
            Sample hybrid,
            Sample stockA1)
        {
            if (stockA0 == null || hybrid == null || stockA1 == null)
                return false;

            int expectedTargets = stockA0.CameraVisibleRmbTargetsStart;
            return expectedTargets > 0 &&
                stockA0.CameraVisibleRmbTargetsEnd == expectedTargets &&
                hybrid.CameraVisibleRmbTargetsStart == expectedTargets &&
                hybrid.CameraVisibleRmbTargetsEnd == expectedTargets &&
                stockA1.CameraVisibleRmbTargetsStart == expectedTargets &&
                stockA1.CameraVisibleRmbTargetsEnd == expectedTargets &&
                stockA0.CameraVisibleRmbSubmissionSlotsStart ==
                    stockA0.CameraVisibleRmbSubmissionSlotsEnd &&
                stockA1.CameraVisibleRmbSubmissionSlotsStart ==
                    stockA1.CameraVisibleRmbSubmissionSlotsEnd &&
                stockA0.CameraVisibleRmbSubmissionSlotsStart ==
                    stockA1.CameraVisibleRmbSubmissionSlotsStart &&
                hybrid.CameraVisibleRmbSubmissionSlotsStart ==
                    hybrid.CameraVisibleRmbSubmissionSlotsEnd;
        }

        internal static bool ActorCompositionMatchesAcrossSamples(
            params Sample[] samples)
        {
            if (samples == null || samples.Length != 3 || samples[0] == null ||
                samples[0].ActorIdsStart == null)
            {
                return false;
            }

            string expected = samples[0].ActorIdsStart;
            for (int i = 0; i < samples.Length; i++)
            {
                Sample sample = samples[i];
                if (sample == null || sample.ActorIdsStart == null ||
                    sample.ActorIdsEnd == null ||
                    !string.Equals(sample.ActorIdsStart, expected, StringComparison.Ordinal) ||
                    !string.Equals(sample.ActorIdsEnd, expected, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool RmbFunctionalChecksPass(
            Sample stockA0,
            Sample hybrid,
            Sample stockA1,
            bool exactStockRestoration,
            bool rmbFrustumCoverageStable,
            bool worldTimeMatches)
        {
            return stockA0 != null && hybrid != null && stockA1 != null &&
                exactStockRestoration && rmbFrustumCoverageStable && worldTimeMatches;
        }

        internal static long DynamicActorSubmissionEnvelope(
            bool dynamicLoadAvailable,
            DynamicRendererLoadRange dynamicLoad,
            bool actorCompositionStable,
            bool dynamicRendererPositionsMatch,
            bool actorMotionObservedInCapture)
        {
            if (!dynamicLoadAvailable)
                return -1;

            if (actorCompositionStable && dynamicRendererPositionsMatch &&
                !actorMotionObservedInCapture)
            {
                return dynamicLoad.VisibleSubmissionRange;
            }

            return dynamicLoad.MaximumPotentialSubmissionUpperBound;
        }

        internal static bool DynamicActorLoadAttributionPass(
            bool dynamicLoadAvailable,
            long dynamicSubmissionEnvelope,
            bool rmbFrustumCoverageStable,
            long rmbSubmissionSlotSaving,
            double stockDrawCallMean,
            double hybridDrawCallMean,
            double stockControlUncertainty)
        {
            return dynamicLoadAvailable && dynamicSubmissionEnvelope >= 0 &&
                rmbFrustumCoverageStable && rmbSubmissionSlotSaving > 0 &&
                rmbSubmissionSlotSaving > dynamicSubmissionEnvelope &&
                IsHybridDeltaBeyondUncertainty(
                    stockDrawCallMean,
                    hybridDrawCallMean,
                    stockControlUncertainty,
                    dynamicSubmissionEnvelope);
        }

        internal static bool MetricSourcesMatch(Sample a, Sample b)
        {
            if (a == null || b == null)
                return false;
            for (int i = 0; i < RequiredMetrics.Length; i++)
            {
                MetricSummary left;
                MetricSummary right;
                if (!a.Metrics.TryGetValue(RequiredMetrics[i], out left) ||
                    !b.Metrics.TryGetValue(RequiredMetrics[i], out right) ||
                    !string.Equals(left.Source, right.Source, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        internal static bool CounterControlsMatch(Sample a, Sample b)
        {
            if (a == null || b == null)
                return false;
            for (int i = 0; i < RequiredMetrics.Length; i++)
            {
                MetricSummary left;
                MetricSummary right;
                if (!a.Metrics.TryGetValue(RequiredMetrics[i], out left) ||
                    !b.Metrics.TryGetValue(RequiredMetrics[i], out right) ||
                    left.Mean != right.Mean ||
                    left.P95 != right.P95 ||
                    left.Max != right.Max)
                    return false;
            }
            return true;
        }

        internal static bool TryGetCounterControlUncertainty(
            Sample a,
            Sample b,
            string metricName,
            out double uncertainty)
        {
            uncertainty = double.PositiveInfinity;
            if (a == null || b == null || string.IsNullOrEmpty(metricName))
                return false;

            MetricSummary left;
            MetricSummary right;
            if (!a.Metrics.TryGetValue(metricName, out left) ||
                !b.Metrics.TryGetValue(metricName, out right) ||
                left.Samples != MeasuredFrames || right.Samples != MeasuredFrames ||
                left.Mean <= 0.0 || right.Mean <= 0.0 ||
                left.P95 < 0.0 || right.P95 < 0.0 ||
                left.Max < left.Mean || right.Max < right.Mean ||
                !string.Equals(left.Source, right.Source, StringComparison.Ordinal))
            {
                return false;
            }

            double controlDrift = Math.Max(
                Math.Abs(left.Mean - right.Mean),
                Math.Max(
                    Math.Abs(left.P95 - right.P95),
                    Math.Abs(left.Max - right.Max)));
            double withinControlSpread = Math.Max(
                Math.Max(0.0, left.Max - left.Mean),
                Math.Max(0.0, right.Max - right.Mean));
            uncertainty = controlDrift + withinControlSpread;
            return !double.IsNaN(uncertainty) && !double.IsInfinity(uncertainty);
        }

        internal static bool IsHybridDeltaBeyondUncertainty(
            double stockControlMean,
            double hybridMean,
            double controlUncertainty,
            long dynamicContributionRange)
        {
            if (double.IsNaN(stockControlMean) || double.IsInfinity(stockControlMean) ||
                double.IsNaN(hybridMean) || double.IsInfinity(hybridMean) ||
                double.IsNaN(controlUncertainty) || double.IsInfinity(controlUncertainty) ||
                controlUncertainty < 0.0 || dynamicContributionRange < 0)
            {
                return false;
            }

            double hybridSaving = stockControlMean - hybridMean;
            return hybridSaving > controlUncertainty + dynamicContributionRange;
        }

        internal static DynamicRendererSnapshot CreateDynamicRendererSnapshot(
            IList<DynamicRendererObservation> observations,
            int maxEntries)
        {
            List<DynamicRendererObservation> sorted = observations == null
                ? new List<DynamicRendererObservation>()
                : new List<DynamicRendererObservation>(observations);
            sorted.Sort(CompareDynamicRendererObservations);

            int totalCount = sorted.Count;
            int entryLimit = Math.Max(0, maxEntries);
            int omittedCount = Math.Max(0, totalCount - entryLimit);
            if (omittedCount > 0)
                sorted.RemoveRange(entryLimit, omittedCount);

            DynamicRendererSnapshot snapshot = new DynamicRendererSnapshot
            {
                Observations = sorted,
                TotalCount = totalCount,
                OmittedCount = omittedCount,
            };
            for (int i = 0; i < sorted.Count; i++)
            {
                DynamicRendererObservation observation = sorted[i];
                if (observation.Active && observation.Enabled &&
                    !observation.ForceRenderingOff)
                {
                    snapshot.ActiveRendererSubmissionUpperBound += Math.Max(
                        observation.MaterialSlotCount,
                        observation.MeshSubMeshCount);
                    snapshot.ActiveRendererMaterialSlotUpperBound +=
                        observation.MaterialSlotCount;
                    snapshot.ActiveRendererTriangleUpperBound +=
                        observation.MeshTriangleCount;
                    snapshot.ActiveRendererVertexUpperBound +=
                        observation.MeshVertexCount;
                }
                if (!observation.Active || !observation.Enabled ||
                    observation.ForceRenderingOff || !observation.CameraFrustumVisible)
                {
                    continue;
                }

                snapshot.CameraFrustumVisibleRendererCount++;
                snapshot.CameraFrustumVisibleMaterialSlots += observation.MaterialSlotCount;
                snapshot.CameraFrustumVisibleSubmissionUpperBound += Math.Max(
                    observation.MaterialSlotCount,
                    observation.MeshSubMeshCount);
                snapshot.CameraFrustumVisibleTriangles += observation.MeshTriangleCount;
                snapshot.CameraFrustumVisibleVertices += observation.MeshVertexCount;
            }
            snapshot.Fingerprint = BuildDynamicRendererFingerprint(snapshot);
            return snapshot;
        }

        internal static bool TrySummarizeDynamicRendererLoadRange(
            params DynamicRendererSnapshot[] snapshots)
        {
            return TrySummarizeDynamicRendererLoadRange(snapshots, out _);
        }

        internal static bool TrySummarizeDynamicRendererLoadRange(
            DynamicRendererSnapshot[] snapshots,
            out DynamicRendererLoadRange range)
        {
            range = default(DynamicRendererLoadRange);
            if (snapshots == null || snapshots.Length != 6 || snapshots[0] == null ||
                snapshots[0].OmittedCount != 0)
            {
                return false;
            }

            range.MinimumVisibleRenderers = int.MaxValue;
            range.MinimumVisibleMaterialSlots = long.MaxValue;
            range.MinimumVisibleSubmissionUpperBound = long.MaxValue;
            range.MaximumPotentialSubmissionUpperBound = 0;
            range.MaximumPotentialMaterialSlotUpperBound = 0;
            range.MinimumVisibleTriangles = long.MaxValue;
            range.MaximumPotentialTriangleUpperBound = 0;
            range.MinimumVisibleVertices = long.MaxValue;
            range.MaximumPotentialVertexUpperBound = 0;
            for (int i = 0; i < snapshots.Length; i++)
            {
                DynamicRendererSnapshot snapshot = snapshots[i];
                if (snapshot == null || snapshot.OmittedCount != 0 ||
                    snapshot.TotalCount != snapshot.Observations.Count)
                {
                    range = default(DynamicRendererLoadRange);
                    return false;
                }

                range.MinimumVisibleRenderers = Math.Min(
                    range.MinimumVisibleRenderers,
                    snapshot.CameraFrustumVisibleRendererCount);
                range.MaximumVisibleRenderers = Math.Max(
                    range.MaximumVisibleRenderers,
                    snapshot.CameraFrustumVisibleRendererCount);
                range.MinimumVisibleMaterialSlots = Math.Min(
                    range.MinimumVisibleMaterialSlots,
                    snapshot.CameraFrustumVisibleMaterialSlots);
                range.MaximumVisibleMaterialSlots = Math.Max(
                    range.MaximumVisibleMaterialSlots,
                    snapshot.CameraFrustumVisibleMaterialSlots);
                range.MinimumVisibleSubmissionUpperBound = Math.Min(
                    range.MinimumVisibleSubmissionUpperBound,
                    snapshot.CameraFrustumVisibleSubmissionUpperBound);
                range.MaximumVisibleSubmissionUpperBound = Math.Max(
                    range.MaximumVisibleSubmissionUpperBound,
                    snapshot.CameraFrustumVisibleSubmissionUpperBound);
                range.MaximumPotentialSubmissionUpperBound = Math.Max(
                    range.MaximumPotentialSubmissionUpperBound,
                    snapshot.ActiveRendererSubmissionUpperBound);
                range.MaximumPotentialMaterialSlotUpperBound = Math.Max(
                    range.MaximumPotentialMaterialSlotUpperBound,
                    snapshot.ActiveRendererMaterialSlotUpperBound);
                range.MaximumPotentialTriangleUpperBound = Math.Max(
                    range.MaximumPotentialTriangleUpperBound,
                    snapshot.ActiveRendererTriangleUpperBound);
                range.MaximumPotentialVertexUpperBound = Math.Max(
                    range.MaximumPotentialVertexUpperBound,
                    snapshot.ActiveRendererVertexUpperBound);
                range.MinimumVisibleTriangles = Math.Min(
                    range.MinimumVisibleTriangles,
                    snapshot.CameraFrustumVisibleTriangles);
                range.MaximumVisibleTriangles = Math.Max(
                    range.MaximumVisibleTriangles,
                    snapshot.CameraFrustumVisibleTriangles);
                range.MinimumVisibleVertices = Math.Min(
                    range.MinimumVisibleVertices,
                    snapshot.CameraFrustumVisibleVertices);
                range.MaximumVisibleVertices = Math.Max(
                    range.MaximumVisibleVertices,
                    snapshot.CameraFrustumVisibleVertices);
            }

            return true;
        }

internal static string DescribeDynamicRendererDifference(
            DynamicRendererSnapshot before,
            DynamicRendererSnapshot after,
            int maxRows)
        {
            if (before == null || after == null)
                return "unavailable";

            Dictionary<int, DynamicRendererObservation> beforeById =
                new Dictionary<int, DynamicRendererObservation>();
            Dictionary<int, DynamicRendererObservation> afterById =
                new Dictionary<int, DynamicRendererObservation>();
            for (int i = 0; i < before.Observations.Count; i++)
                beforeById[before.Observations[i].RendererId] = before.Observations[i];
            for (int i = 0; i < after.Observations.Count; i++)
                afterById[after.Observations[i].RendererId] = after.Observations[i];

            int added = 0;
            int removed = 0;
            int changed = 0;
            int rowLimit = Math.Max(0, maxRows);
            List<string> rows = new List<string>(rowLimit);

            for (int i = 0; i < before.Observations.Count; i++)
            {
                DynamicRendererObservation oldState = before.Observations[i];
                DynamicRendererObservation newState;
                if (!afterById.TryGetValue(oldState.RendererId, out newState))
                {
                    removed++;
                    AddDynamicRendererDiffRow(
                        rows,
                        rowLimit,
                        "- " + DescribeDynamicRendererObservationForDifference(oldState));
                }
                else if (!DynamicRendererStatesEqual(oldState, newState))
                {
                    changed++;
                    AddDynamicRendererDiffRow(
                        rows,
                        rowLimit,
                        "~ " + DescribeDynamicRendererObservationForDifference(oldState) +
                        " -> " + DescribeDynamicRendererObservationForDifference(newState));
                }
            }

            for (int i = 0; i < after.Observations.Count; i++)
            {
                DynamicRendererObservation newState = after.Observations[i];
                if (beforeById.ContainsKey(newState.RendererId))
                    continue;
                added++;
                AddDynamicRendererDiffRow(
                    rows,
                    rowLimit,
                    "+ " + DescribeDynamicRendererObservationForDifference(newState));
            }

            int totalDiffs = added + removed + changed;
            StringBuilder result = new StringBuilder(512);
            result.Append("added=").Append(added)
                .Append("; removed=").Append(removed)
                .Append("; changed=").Append(changed)
                .Append("; rowsOmitted=").Append(Math.Max(0, totalDiffs - rows.Count))
                .Append("; snapshotOmitted=").Append(before.OmittedCount)
                .Append('/').Append(after.OmittedCount)
                .Append("; entries=");
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0)
                    result.Append(" || ");
                result.Append(rows[i]);
            }
            return result.ToString();
        }

        private static string BuildDynamicRendererFingerprint(
            DynamicRendererSnapshot snapshot)
        {
            StringBuilder result = new StringBuilder(256);
            result.Append("total=").Append(snapshot.TotalCount)
                .Append("; stored=").Append(snapshot.Observations.Count)
                .Append("; omitted=").Append(snapshot.OmittedCount)
                .AppendLine();
            for (int i = 0; i < snapshot.Observations.Count; i++)
            {
                result.Append(DescribeDynamicRendererObservation(snapshot.Observations[i]))
                    .AppendLine();
            }
            return result.ToString();
        }

        private static int CompareDynamicRendererObservations(
            DynamicRendererObservation left,
            DynamicRendererObservation right)
        {
            int comparison = left.RendererId.CompareTo(right.RendererId);
            if (comparison != 0)
                return comparison;
            comparison = left.OwnerId.CompareTo(right.OwnerId);
            if (comparison != 0)
                return comparison;
            comparison = string.Compare(
                left.OwnerType,
                right.OwnerType,
                StringComparison.Ordinal);
            if (comparison != 0)
                return comparison;
            return string.Compare(
                left.RendererName,
                right.RendererName,
                StringComparison.Ordinal);
        }

        private static bool DynamicRendererStatesEqual(
            DynamicRendererObservation left,
            DynamicRendererObservation right)
        {
            return left.OwnerId == right.OwnerId &&
                left.RendererId == right.RendererId &&
                left.Active == right.Active &&
                left.Enabled == right.Enabled &&
                left.Visible == right.Visible &&
                left.ForceRenderingOff == right.ForceRenderingOff &&
                left.HasMeshFilter == right.HasMeshFilter &&
                left.MeshFilterId == right.MeshFilterId &&
                left.SharedMeshId == right.SharedMeshId &&
                left.MeshVertexCount == right.MeshVertexCount &&
                left.MeshTriangleCount == right.MeshTriangleCount &&
                left.HasTransformPositionSnapshot == right.HasTransformPositionSnapshot &&
                (!left.HasTransformPositionSnapshot ||
                    (ExactVector3Equals(left.OwnerPosition, right.OwnerPosition) &&
                     ExactVector3Equals(left.RendererPosition, right.RendererPosition))) &&
                left.HasTransformPoseSnapshot == right.HasTransformPoseSnapshot &&
                (!left.HasTransformPoseSnapshot ||
                    (ExactQuaternionEquals(left.OwnerRotation, right.OwnerRotation) &&
                     ExactQuaternionEquals(left.RendererRotation, right.RendererRotation) &&
                     ExactVector3Equals(left.OwnerLossyScale, right.OwnerLossyScale) &&
                     ExactVector3Equals(left.RendererLossyScale, right.RendererLossyScale))) &&
                string.Equals(left.OwnerType, right.OwnerType, StringComparison.Ordinal) &&
                string.Equals(left.RendererName, right.RendererName, StringComparison.Ordinal) &&
                string.Equals(left.RendererType, right.RendererType, StringComparison.Ordinal) &&
                string.Equals(left.MaterialIds, right.MaterialIds, StringComparison.Ordinal) &&
                string.Equals(left.TextureIds, right.TextureIds, StringComparison.Ordinal) &&
                string.Equals(left.MeshUvFingerprint, right.MeshUvFingerprint, StringComparison.Ordinal) &&
                string.Equals(left.SharedMeshName, right.SharedMeshName, StringComparison.Ordinal);
        }

        private static string DescribeDynamicRendererObservation(
            DynamicRendererObservation observation)
        {
            return (observation.OwnerType ?? "?") + "#" + observation.OwnerId + "/" +
                (observation.RendererType ?? "?") + "#" + observation.RendererId + "@" +
                (observation.RendererName ?? "?") +
                "[active=" + observation.Active +
                "; enabled=" + observation.Enabled +
                "; visible=" + observation.Visible +
                "; mainCameraFrustum=" + observation.CameraFrustumVisible +
                "; forceOff=" + observation.ForceRenderingOff +
                "; materials=" + (observation.MaterialIds ?? string.Empty) +
                "; materialSlots=" + observation.MaterialSlotCount +
                "; textures=" + (observation.TextureIds ?? string.Empty) +
                "; meshUvSha256=" + (observation.MeshUvFingerprint ?? string.Empty) +
                "; pose=" + DescribeDynamicRendererPose(observation) +
                "; meshFilter=" + (observation.HasMeshFilter
                    ? observation.MeshFilterId.ToString(CultureInfo.InvariantCulture)
                    : "none") +
                "; meshSubMeshes=" + observation.MeshSubMeshCount.ToString(CultureInfo.InvariantCulture) +
                "; sharedMesh=" + (observation.SharedMeshId != 0
                    ? (observation.SharedMeshName ?? string.Empty) + "#" +
                        observation.SharedMeshId.ToString(CultureInfo.InvariantCulture)
                    : "none") +
                "; meshVertices=" + observation.MeshVertexCount.ToString(CultureInfo.InvariantCulture) +
                "; meshTriangles=" + observation.MeshTriangleCount.ToString(CultureInfo.InvariantCulture) + "]";
        }

        private static void AddDynamicRendererDiffRow(
            List<string> rows,
            int rowLimit,
            string value)
        {
            if (rows.Count < rowLimit)
                rows.Add(value);
        }

        private static string DescribeDynamicRendererSnapshot(
            DynamicRendererSnapshot snapshot)
        {
            if (snapshot == null)
                return "unavailable";
            return "total=" + snapshot.TotalCount +
                "; stored=" + snapshot.Observations.Count +
                "; omitted=" + snapshot.OmittedCount +
                "; cameraVisibleRenderers=" + snapshot.CameraFrustumVisibleRendererCount +
                "; cameraVisibleMaterialSlots=" + snapshot.CameraFrustumVisibleMaterialSlots +
                "; cameraVisibleSubmissionUpperBound=" + snapshot.CameraFrustumVisibleSubmissionUpperBound +
                "; cameraVisibleTriangles=" + snapshot.CameraFrustumVisibleTriangles +
                "; cameraVisibleVertices=" + snapshot.CameraFrustumVisibleVertices +
                "; sha256=" + Hash(snapshot.Fingerprint);
        }

        private static string DynamicRendererSnapshotMatchStatus(
            DynamicRendererSnapshot before,
            DynamicRendererSnapshot after)
        {
            if (before == null || after == null)
                return "unavailable";
            if (before.OmittedCount != 0 || after.OmittedCount != 0)
                return "truncated";
            return string.Equals(
                before.Fingerprint,
                after.Fingerprint,
                StringComparison.Ordinal)
                ? "exact"
                : "MISMATCH";
        }

        internal static bool DynamicRendererSnapshotsMatchAcrossSamples(
            params DynamicRendererSnapshot[] snapshots)
        {
            if (snapshots == null || snapshots.Length != 6 || snapshots[0] == null ||
                snapshots[0].OmittedCount != 0)
            {
                return false;
            }

            for (int i = 1; i < snapshots.Length; i++)
            {
                if (!string.Equals(
                        DynamicRendererSnapshotMatchStatus(snapshots[0], snapshots[i]),
                        "exact",
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool DynamicRendererPositionsMatchAcrossSamples(
            params DynamicRendererSnapshot[] snapshots)
        {
            if (snapshots == null || snapshots.Length != 6 || snapshots[0] == null ||
                snapshots[0].OmittedCount != 0)
            {
                return false;
            }

            for (int i = 1; i < snapshots.Length; i++)
            {
                if (!string.Equals(
                        DynamicRendererSnapshotMatchStatus(snapshots[0], snapshots[i]),
                        "exact",
                        StringComparison.Ordinal) ||
                    !DynamicRendererPositionsEqual(snapshots[0], snapshots[i]))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool WorldTimeMatchesAcrossSamples(params Sample[] samples)
        {
            if (samples == null || samples.Length != 3 || samples[0] == null)
                return false;

            string expectedCondition = samples[0].WorldConditionStart;
            if (string.IsNullOrEmpty(expectedCondition))
                return false;

            ulong previousEndSeconds = 0UL;
            for (int i = 0; i < samples.Length; i++)
            {
                Sample sample = samples[i];
                if (sample == null ||
                    sample.WorldTimeEndSeconds < sample.WorldTimeStartSeconds ||
                    !string.Equals(
                        sample.WorldConditionStart,
                        expectedCondition,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        sample.WorldConditionEnd,
                        expectedCondition,
                        StringComparison.Ordinal) ||
                    (i > 0 && sample.WorldTimeStartSeconds < previousEndSeconds))
                {
                    return false;
                }

                previousEndSeconds = sample.WorldTimeEndSeconds;
            }

            return true;
        }

        private static bool DynamicRendererPositionsEqual(
            DynamicRendererSnapshot before,
            DynamicRendererSnapshot after)
        {
            if (before == null || after == null ||
                before.OmittedCount != 0 || after.OmittedCount != 0 ||
                before.TotalCount != after.TotalCount ||
                before.Observations.Count != after.Observations.Count)
            {
                return false;
            }

            for (int i = 0; i < before.Observations.Count; i++)
            {
                DynamicRendererObservation left = before.Observations[i];
                DynamicRendererObservation right = after.Observations[i];
                if (!left.HasTransformPositionSnapshot ||
                    !right.HasTransformPositionSnapshot ||
                    left.RendererId != right.RendererId ||
                    left.OwnerId != right.OwnerId ||
                    !ExactVector3Equals(left.OwnerPosition, right.OwnerPosition) ||
                    !ExactVector3Equals(left.RendererPosition, right.RendererPosition))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool ExactVector3Equals(Vector3 left, Vector3 right)
        {
            return left.x == right.x && left.y == right.y && left.z == right.z;
        }

        private static bool ExactQuaternionEquals(Quaternion left, Quaternion right)
        {
            return left.x == right.x && left.y == right.y &&
                left.z == right.z && left.w == right.w;
        }

        private static string DescribeDynamicRendererPose(DynamicRendererObservation observation)
        {
            if (!observation.HasTransformPoseSnapshot)
                return "unavailable";

            return "ownerRot=(" +
                observation.OwnerRotation.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerRotation.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerRotation.z.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerRotation.w.ToString("R", CultureInfo.InvariantCulture) + ")" +
                "; rendererRot=(" +
                observation.RendererRotation.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererRotation.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererRotation.z.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererRotation.w.ToString("R", CultureInfo.InvariantCulture) + ")" +
                "; ownerScale=(" +
                observation.OwnerLossyScale.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerLossyScale.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerLossyScale.z.ToString("R", CultureInfo.InvariantCulture) + ")" +
                "; rendererScale=(" +
                observation.RendererLossyScale.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererLossyScale.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererLossyScale.z.ToString("R", CultureInfo.InvariantCulture) + ")";
        }

        internal static string DynamicRendererPositionSnapshotMatchStatus(
            DynamicRendererSnapshot before,
            DynamicRendererSnapshot after)
        {
            if (before == null || after == null)
                return "unavailable";
            if (before.OmittedCount != 0 || after.OmittedCount != 0)
                return "truncated";
            if (!string.Equals(
                    DynamicRendererSnapshotMatchStatus(before, after),
                    "exact",
                    StringComparison.Ordinal))
            {
                return "structure-mismatch";
            }

            return DynamicRendererPositionsEqual(before, after)
                ? "exact"
                : "POSITION_MISMATCH";
        }

        internal static void AppendSample(StringBuilder result, string label, Sample sample)
        {
            result.Append(label).Append("; frameMs=")
                .Append(sample.FrameMean.ToString("0.###", CultureInfo.InvariantCulture)).Append('/')
                .Append(sample.FrameP95.ToString("0.###", CultureInfo.InvariantCulture)).Append('/')
                .Append(sample.FrameMax.ToString("0.###", CultureInfo.InvariantCulture))
                .Append("; worldTime=")
                .Append(DescribeWorldTimeRange(
                    sample.WorldTimeStartSeconds,
                    sample.WorldTimeEndSeconds));
            result.Append("; worldCondition=")
                .Append(sample.WorldConditionStart ?? "unavailable")
                .Append("->").Append(sample.WorldConditionEnd ?? "unavailable")
                .Append("; actorBoundaryDelta=")
                .Append(DescribeActorIdentityDifference(
                    sample.ActorIdsStart,
                    sample.ActorIdsEnd,
                    MaxActorIdentityDiffRows))
                .Append("; actorMotionObservedInCapture=")
                .Append(sample.ActorMotionObservedInCapture ? "true" : "false")
                .Append("; cameraFrustumRmbTargets=")
                .Append(sample.CameraVisibleRmbTargetsStart).Append('/')
                .Append(sample.CameraVisibleRmbTargetsEnd)
                .Append("; cameraFrustumRmbSubmissionSlots=")
                .Append(sample.CameraVisibleRmbSubmissionSlotsStart).Append('/')
                .Append(sample.CameraVisibleRmbSubmissionSlotsEnd);
            for (int i = 0; i < RequiredMetrics.Length; i++)
            {
                MetricSummary metric = sample.Metrics[RequiredMetrics[i]];
                result.Append("; ").Append(RequiredMetrics[i]).Append('=')
                    .Append(metric.Mean.ToString("0.###", CultureInfo.InvariantCulture)).Append('/')
                    .Append(metric.P95.ToString("0.###", CultureInfo.InvariantCulture)).Append('/')
                    .Append(metric.Max.ToString("0.###", CultureInfo.InvariantCulture))
                    .Append(" [").Append(metric.Source).Append(']');
            }
            if (sample.DynamicRendererStart != null || sample.DynamicRendererEnd != null)
            {
                result.Append("; dynamicRendererStart=")
                    .Append(DescribeDynamicRendererSnapshot(sample.DynamicRendererStart))
                    .Append("; dynamicRendererEnd=")
                    .Append(DescribeDynamicRendererSnapshot(sample.DynamicRendererEnd))
                    .Append("; dynamicRendererWindowDiff=")
                    .Append(DescribeDynamicRendererDifference(
                        sample.DynamicRendererStart,
                        sample.DynamicRendererEnd,
                        8));
            }
            result.AppendLine();
        }

        private static void AppendDeltas(StringBuilder result)
        {
            result.AppendLine("hybridMeanMinusStockControlMean:");
            for (int i = 0; i < RequiredMetrics.Length; i++)
            {
                string key = RequiredMetrics[i];
                if (string.Equals(key, "cpu.frame", StringComparison.Ordinal))
                    continue;
                double stockMean =
                    (sampleA0.Metrics[key].Mean + sampleA1.Metrics[key].Mean) * 0.5;
                double hybridMean = sampleB1.Metrics[key].Mean;
                result.Append(key).Append('=')
                    .Append((hybridMean - stockMean).ToString("0.###", CultureInfo.InvariantCulture))
                    .AppendLine();
            }
            result.AppendLine(
                "cpu.frame=diagnostic-only; frame-time measurements are recorded and checked for no-regression, not attributed to RMB while actor/world work varies.");
        }

        private static void BeginAbortRecovery(string reason)
        {
            if (stage == RunStage.RestoreAfterAbort)
                return;

            pendingFailure = string.IsNullOrEmpty(reason)
                ? "unspecified sequence gate failure"
                : reason;

            try
            {
                if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    PortableRuntimeV2FrameWorkDiagnostics.Cancel("RMB A/B/A abort: " + pendingFailure);
            }
            catch
            {
                // Preserve the original failure; opt-out recovery still follows.
            }

            if (EditorApplication.isPlaying && Application.isPlaying)
            {
                try
                {
                    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                }
                catch (Exception exception)
                {
                    restorationResult = "opt-out request threw " +
                        exception.GetType().Name + ": " + exception.Message;
                }
            }
            else
            {
                restorationResult = "runtime was exiting; restoration could not be sampled";
            }

            stage = RunStage.RestoreAfterAbort;
            stableTransitionFrames = 0;
            lastTransitionFrame = -1;
            transitionDeadline =
                EditorApplication.timeSinceStartup + AbortRestoreTimeoutSeconds;
            Debug.LogWarning(
                "[RMB A/B/A] UNQUALIFIED; " + pendingFailure +
                "; requesting Stock restoration and waiting for lease retirement.");
        }

        private static void TickAbortRestore()
        {
            if (EditorApplication.isPlaying && Application.isPlaying)
            {
                RuntimeSnapshot snapshot;
                string error;
                bool stockReady = TryBuildRuntimeSnapshot(out snapshot, out error) &&
                    IsStockReady(snapshot);
                if (stockReady &&
                    (string.IsNullOrEmpty(baselineStockSignature) ||
                     string.Equals(
                         baselineStockSignature,
                         snapshot.RendererSignature,
                         StringComparison.Ordinal)))
                {
                    if (Time.frameCount != lastTransitionFrame)
                    {
                        lastTransitionFrame = Time.frameCount;
                        stableTransitionFrames++;
                    }

                    if (stableTransitionFrames >= RequiredStableTransitionFrames)
                    {
                        restorationResult =
                            "Stock opt-out settled; active leases/windows/pending releases are zero.";
                        FinishRun(BuildFailureResult(restorationResult), false, true);
                        return;
                    }
                }
                else
                {
                    stableTransitionFrames = 0;
                }
            }

            if (EditorApplication.timeSinceStartup > transitionDeadline)
            {
                restorationResult = string.IsNullOrEmpty(restorationResult)
                    ? "Stock restoration did not settle within " +
                        AbortRestoreTimeoutSeconds + " seconds"
                    : restorationResult + "; Stock restoration did not settle within " +
                        AbortRestoreTimeoutSeconds + " seconds";
                FinishRun(BuildFailureResult(restorationResult), false, false);
            }
        }

        private static string BuildFailureResult(string restoration)
        {
            StringBuilder result = new StringBuilder(2048);
            result.Append("RMB_PROFILERRECORDER_STOCK_HYBRID_STOCK; outcome=UNQUALIFIED")
                .Append("; source=Frame Work ProfilerRecorder")
                .Append("; reason=").Append(pendingFailure)
                .Append("; restore=").Append(restoration)
                .Append("; benchmarkProfile=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.Id)
                .Append("; saveName=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.SaveName)
                .Append("; character=")
                .Append(activeBenchmarkProfile == null ? "<none>" : activeBenchmarkProfile.CharacterName)
                .Append("; saveKey=")
                .Append(SessionState.GetInt(CodexStartAndLoadLatestSave.SaveKeyPreferenceKey, -1))
                .Append("; scene=").Append(SceneManager.GetActiveScene().path)
                .Append("; artifacts=").Append(screenshotDirectory)
                .AppendLine();
            AppendAvailableSample(result, "A0 Stock", sampleA0);
            AppendAvailableSample(result, "B1 Hybrid", sampleB1);
            AppendAvailableSample(result, "A1 Stock", sampleA1);
            return result.ToString();
        }

        private static void AppendAvailableSample(StringBuilder result, string label, Sample sample)
        {
            if (sample != null)
                AppendSample(result, label, sample);
        }

        private static void RequestFailure(string reason)
        {
            if (active && string.IsNullOrEmpty(pendingFailure))
                pendingFailure = reason ?? "unspecified sequence failure";
        }

        private static void FinishRun(string result, bool qualified, bool stockConfirmed)
        {
            active = false;
            RemoveHooks();
            currentSampleActorPoseEntries = null;
            currentSampleActorPoseHashStart = 0UL;
            if (EditorApplication.isPlaying && Application.isPlaying)
            {
                try
                {
                    if (PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
                        PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                }
                catch (Exception exception)
                {
                    result += "finalOptOutError=" + exception.GetType().Name +
                        ": " + exception.Message + Environment.NewLine;
                    qualified = false;
                }
            }

            bool automaticCaptureSuppressionRestored =
                RestoreAutomaticCaptureSuppression();
            if (!automaticCaptureSuppressionRestored)
            {
                result += "automaticCaptureSuppressionRestored=False" + Environment.NewLine;
                qualified = false;
            }
            SessionState.SetString(ResultSessionKey, result);
            Debug.Log(
                "[RMB A/B/A] FINAL; qualified=" + qualified +
                "; stockRestored=" + stockConfirmed +
                "; autoCaptureSuppressionRestored=" + automaticCaptureSuppressionRestored +
                Environment.NewLine + result);
            stage = RunStage.Idle;
        }

        private static string Describe(RuntimeSnapshot snapshot)
        {
            if (snapshot == null)
                return "snapshot unavailable";
            return "targets=" + snapshot.TargetCount +
                "; packageLeases=" + snapshot.PackageLeases +
                "; targetLeases=" + snapshot.TargetLeases +
                "; pending=" + snapshot.PendingReleases +
                "; windows=" + snapshot.ActiveWindows +
                "; authorityPartialV2=" + snapshot.PartialV2 +
                "; authorityStockTier=" + snapshot.StockTierPresentation +
                "; authorityDistanceCulling=" + snapshot.DistanceCulling +
                "; authorityNone=" + snapshot.NoAuthority +
                "; sourceIdentities=" + snapshot.SourceIdentityCount + "/" + snapshot.TargetCount +
                "; cameraFrustumRmbTargets=" + snapshot.CameraVisibleRmbTargets +
                "; cameraFrustumRmbSubmissionSlots=" + snapshot.CameraVisibleRmbSubmissionSlots;
        }

        private static string Hash(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                StringBuilder text = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    text.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

    
        internal static string DescribeWorldTimeRange(ulong startSeconds, ulong endSeconds)
        {
            string elapsedSeconds = endSeconds >= startSeconds
                ? (endSeconds - startSeconds).ToString(CultureInfo.InvariantCulture)
                : "INVALID_DECREASE";
            return "startSeconds=" + startSeconds.ToString(CultureInfo.InvariantCulture) +
                ";endSeconds=" + endSeconds.ToString(CultureInfo.InvariantCulture) +
                ";elapsedSeconds=" + elapsedSeconds;
        }


        private static bool TryReadWorldTimeSeconds(out ulong seconds, out string error)
        {
            seconds = 0UL;
            error = null;
            try
            {
                DaggerfallUnity dfu = DaggerfallUnity.Instance;
                if (dfu == null || dfu.WorldTime == null)
                {
                    error = "DaggerfallUnity.WorldTime is unavailable";
                    return false;
                }

                seconds = dfu.WorldTime.Now.ToSeconds();
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }


private static string DescribeDynamicRendererObservationForDifference(
            DynamicRendererObservation observation)
        {
            string description = DescribeDynamicRendererObservation(observation);
            if (!observation.HasTransformPositionSnapshot)
                return description;

            return description +
                "; ownerPosition=(" +
                observation.OwnerPosition.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerPosition.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.OwnerPosition.z.ToString("R", CultureInfo.InvariantCulture) + ")" +
                "; rendererPosition=(" +
                observation.RendererPosition.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererPosition.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                observation.RendererPosition.z.ToString("R", CultureInfo.InvariantCulture) + ")";
        }
}
}
#endif
