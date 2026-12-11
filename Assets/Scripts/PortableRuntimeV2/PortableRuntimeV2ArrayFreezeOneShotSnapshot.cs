#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
using System;
using System.Collections;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop
{
    /// <summary>
    /// Captures one scene-scoped Array census for startup and gameplay, with a
    /// bounded game-ready fallback. It has no Update, LateUpdate, IMGUI,
    /// profiler, capture, or hotkey path.
    /// </summary>
    public sealed class PortableRuntimeV2ArrayFreezeOneShotSnapshot : MonoBehaviour
    {
        private const string StartupSceneName = "DaggerfallUnityStartup";
        private const string GameSceneName = "DaggerfallUnityGame";
        private const int MaximumGameReadyWaitSamples = 180;
        private const int FallbackDelaySeconds = 45;
        private const int StartupCaptureDelaySeconds = 3;
        private const int StartupSnapshotBit = 1;
        private const int GameplaySnapshotBit = 2;
        private const int CompleteSnapshotMask = StartupSnapshotBit | GameplaySnapshotBit;

        private static int snapshotEmittedPhases;
        private static int helperInstalled;
        private static PortableRuntimeV2ArrayFreezeOneShotSnapshot activeHelper;
        private bool startupCaptureScheduled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOneShotState()
        {
            Interlocked.Exchange(ref snapshotEmittedPhases, 0);
            Interlocked.Exchange(ref helperInstalled, 0);
            activeHelper = null;
        }

#if PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InstallOneShotHelper()
        {
            if (Application.isEditor)
                return;

            if (Interlocked.CompareExchange(ref helperInstalled, 1, 0) != 0)
                return;

            LogDiagnosticTrace("armed", "trigger=BeforeSceneLoad loggerEnabled=" + Debug.unityLogger.logEnabled);
            GameObject helper = null;
            try
            {
                helper = new GameObject("Portable Runtime V2 Array One-Shot Snapshot");
                helper.hideFlags = HideFlags.HideInHierarchy;
                DontDestroyOnLoad(helper);
                helper.AddComponent<PortableRuntimeV2ArrayFreezeOneShotSnapshot>();
            }
            catch (Exception exception)
            {
                if (helper != null)
                    Destroy(helper);
                EmitUnavailableSnapshot(
                    "BeforeSceneLoad",
                    "helper-install-failed",
                    exception.GetType().Name + ":" + exception.Message);
            }
        }

        private void OnEnable()
        {
            if (Application.isEditor)
            {
                Finish();
                return;
            }

            activeHelper = this;
            if (!Application.isPlaying)
            {
                EmitUnavailableSnapshot(
                    "helper",
                    SceneManager.GetActiveScene().name,
                    "helper-enabled",
                    "not-playing",
                    "Application.isPlaying=false");
                Finish();
                return;
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            LogDiagnosticTrace("helper-enabled", "scene=" + SceneManager.GetActiveScene().name);
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.name == StartupSceneName)
                ScheduleStartupSnapshot(activeScene);
            StartCoroutine(WaitForGameReadyThenFallback());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeHelper == this)
                activeHelper = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == StartupSceneName)
                ScheduleStartupSnapshot(scene);
        }

        private void ScheduleStartupSnapshot(Scene scene)
        {
            if (startupCaptureScheduled)
                return;

            startupCaptureScheduled = true;
            StartCoroutine(CaptureStartupSnapshot(scene));
        }

        private IEnumerator CaptureStartupSnapshot(Scene scene)
        {
            yield return null;
            yield return new WaitForSecondsRealtime(StartupCaptureDelaySeconds);

            if (!Application.isPlaying || !scene.isLoaded)
                yield break;

            LogDiagnosticTrace("startup-scene-capture", "scene=" + scene.name);
            EmitSnapshotForPhase(
                StartupSnapshotBit,
                "startup",
                scene.name,
                "startup-scene-after-bounded-delay",
                "captured",
                "none");
        }

        private IEnumerator WaitForGameReadyThenFallback()
        {
            bool gameReady = false;
            for (int sample = 0; sample < MaximumGameReadyWaitSamples; sample++)
            {
                yield return new WaitForSecondsRealtime(1f);

                if (HasSnapshotPhase(GameplaySnapshotBit))
                {
                    FinishIfComplete();
                    yield break;
                }

                if (!Application.isPlaying)
                {
                    Finish();
                    yield break;
                }

                if (IsReadyGameScene())
                {
                    gameReady = true;
                    break;
                }

                if ((sample + 1) % 30 == 0)
                    LogDiagnosticTrace("waiting-for-game-ready", "samples=" + (sample + 1));
            }

            if (!gameReady)
            {
                if (!HasSnapshotPhase(StartupSnapshotBit))
                    EmitUnavailablePhaseSnapshot(
                        StartupSnapshotBit,
                        "startup",
                        StartupSceneName,
                        "startup-scene-not-captured",
                        "unavailable",
                        "startup-scene-was-not-captured-before-readiness-timeout");
                EmitUnavailablePhaseSnapshot(
                    GameplaySnapshotBit,
                    "gameplay",
                    GameSceneName,
                    "BeforeSceneLoad",
                    "game-readiness-timeout",
                    "activeScene=" + SceneManager.GetActiveScene().name);
                Finish();
                yield break;
            }

            if (!HasSnapshotPhase(StartupSnapshotBit))
            {
                Scene startupScene = SceneManager.GetSceneByName(StartupSceneName);
                if (startupScene.isLoaded)
                    yield return new WaitForSecondsRealtime(StartupCaptureDelaySeconds + 1f);
                if (!HasSnapshotPhase(StartupSnapshotBit))
                    EmitUnavailablePhaseSnapshot(
                        StartupSnapshotBit,
                        "startup",
                        StartupSceneName,
                        "startup-scene-not-captured",
                        "unavailable",
                        "startup-scene-was-not-loaded-or-unloaded-before-capture");
            }

            LogDiagnosticTrace(
                "game-ready",
                "scene=" + SceneManager.GetActiveScene().name +
                " arrayEnabled=" +
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled);

            yield return new WaitForSecondsRealtime(FallbackDelaySeconds);
            if (!HasSnapshotPhase(GameplaySnapshotBit))
            {
                int ignoredFingerprint;
                bool applyAttemptObserved =
                    PortableRuntimeV2CombinedModelsAtlasTarget.TryGetFreezeIsolationCounterFingerprint(
                        out ignoredFingerprint);
                EmitSnapshotForPhase(
                    GameplaySnapshotBit,
                    "gameplay",
                    GameSceneName,
                    "bounded-game-ready-fallback",
                    applyAttemptObserved ? "visibility-boundary-not-seen" : "no-array-apply-attempts",
                    applyAttemptObserved ? "snapshot-boundary-not-observed" : "no-apply-or-mesh-build-attempt-observed");
            }

            FinishIfComplete();
        }

        private static bool IsReadyGameScene()
        {
            if (!Application.isPlaying || SceneManager.GetActiveScene().name != GameSceneName)
                return false;

            DaggerfallUnity daggerfallUnity = DaggerfallUnity.Instance;
            return daggerfallUnity != null && daggerfallUnity.IsReady && daggerfallUnity.IsPathValidated;
        }
#endif

        private void Finish()
        {
            StopAllCoroutines();
#if PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            SceneManager.sceneLoaded -= HandleSceneLoaded;
#endif
            enabled = false;
            if (activeHelper == this)
                activeHelper = null;
            if (gameObject != null)
                Destroy(gameObject);
        }

        public static bool EmitSnapshotOnce()
        {
            return EmitSnapshotOnce("explicit-call", "manual-trigger", "none");
        }

        internal static bool EmitSnapshotOnce(string trigger, string outcome, string failureState)
        {
            if (!Application.isPlaying)
                return false;

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.name != GameSceneName)
                return false;

            return EmitSnapshotForPhase(
                GameplaySnapshotBit,
                "gameplay",
                activeScene.name,
                trigger,
                outcome,
                failureState);
        }

        private static bool EmitSnapshotForPhase(
            int phaseBit,
            string phase,
            string sceneName,
            string trigger,
            string outcome,
            string failureState)
        {
            if (!Application.isPlaying || !TryClaimSnapshotPhase(phaseBit))
                return false;

            try
            {
                int ignoredFingerprint;
                string counterState =
                    PortableRuntimeV2CombinedModelsAtlasTarget.TryGetFreezeIsolationCounterFingerprint(
                        out ignoredFingerprint)
                    ? "apply-attempts-observed"
                    : "no-apply-attempts-observed";
                string snapshot = PortableRuntimeV2CombinedModelsAtlasTarget.BuildFreezeIsolationSnapshot(
                    phase,
                    sceneName,
                    trigger,
                    outcome,
                    counterState,
                    failureState);
                if (string.IsNullOrEmpty(snapshot))
                {
                    Debug.Log(BuildUnavailableSnapshotLine(
                        phase,
                        sceneName,
                        trigger,
                        "snapshot-build-unavailable",
                        "BuildFreezeIsolationSnapshot returned empty"));
                    FinishIfComplete();
                    return false;
                }

                Debug.Log(snapshot);
                FinishIfComplete();
                return true;
            }
            catch (Exception exception)
            {
                Debug.Log(BuildUnavailableSnapshotLine(
                    phase,
                    sceneName,
                    trigger,
                    "snapshot-build-failed",
                    exception.GetType().Name + ":" + exception.Message));
                FinishIfComplete();
                return false;
            }
        }

        internal static bool EmitUnavailableSnapshot(string trigger, string outcome, string failureState)
        {
            Debug.Log(BuildUnavailableSnapshotLine(
                "diagnostic",
                SceneManager.GetActiveScene().name,
                trigger,
                outcome,
                failureState));
            return true;
        }

        internal static bool EmitUnavailableSnapshot(
            string phase,
            string sceneName,
            string trigger,
            string outcome,
            string failureState)
        {
            Debug.Log(BuildUnavailableSnapshotLine(
                phase,
                sceneName,
                trigger,
                outcome,
                failureState));
            return true;
        }

        private static bool EmitUnavailablePhaseSnapshot(
            int phaseBit,
            string phase,
            string sceneName,
            string trigger,
            string outcome,
            string failureState)
        {
            if (!TryClaimSnapshotPhase(phaseBit))
                return false;

            Debug.Log(BuildUnavailableSnapshotLine(phase, sceneName, trigger, outcome, failureState));
            FinishIfComplete();
            return true;
        }

        internal static string BuildUnavailableSnapshotLine(
            string trigger,
            string outcome,
            string failureState)
        {
            return BuildUnavailableSnapshotLine(
                "diagnostic",
                SceneManager.GetActiveScene().name,
                trigger,
                outcome,
                failureState);
        }

        internal static string BuildUnavailableSnapshotLine(
            string phase,
            string sceneName,
            string trigger,
            string outcome,
            string failureState)
        {
            return "[V2_ARRAY_FREEZE_SNAPSHOT] phase=" + ToDiagnosticToken(phase) +
                " scene=" + ToDiagnosticToken(sceneName) +
                " trigger=" + ToDiagnosticToken(trigger) +
                " outcome=" + ToDiagnosticToken(outcome) +
                " enabled=UNAVAILABLE ownerCensus=UNAVAILABLE counters=UNAVAILABLE" +
                " cache=UNAVAILABLE failure=" + ToDiagnosticToken(failureState);
        }

        private static bool HasSnapshotPhase(int phaseBit)
        {
            return (Volatile.Read(ref snapshotEmittedPhases) & phaseBit) != 0;
        }

        private static bool TryClaimSnapshotPhase(int phaseBit)
        {
            while (true)
            {
                int current = Volatile.Read(ref snapshotEmittedPhases);
                if ((current & phaseBit) != 0)
                    return false;
                if (Interlocked.CompareExchange(
                        ref snapshotEmittedPhases,
                        current | phaseBit,
                        current) == current)
                    return true;
            }
        }

        private static void FinishIfComplete()
        {
            if ((Volatile.Read(ref snapshotEmittedPhases) & CompleteSnapshotMask) == CompleteSnapshotMask)
                FinishActiveHelper();
        }

        private static string ToDiagnosticToken(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "UNAVAILABLE";

            return value.Replace(' ', '_').Replace('\r', '_').Replace('\n', '_').Replace('=', '-');
        }

        private static void LogDiagnosticTrace(string phase, string details)
        {
            Debug.Log("[V2_ARRAY_DIAGNOSTIC] phase=" + ToDiagnosticToken(phase) + " " + details);
        }

        private static void FinishActiveHelper()
        {
            PortableRuntimeV2ArrayFreezeOneShotSnapshot helper = activeHelper;
            if (helper != null)
                helper.Finish();
        }
    }
}
#endif
