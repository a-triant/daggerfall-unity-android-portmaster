#if PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC
using System;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Release-equivalent, device-only pause differential capture. L1+R1+L3
    /// only arms the run; the owner handles the initial Pause interaction.
    /// </summary>
    public sealed class PortableRuntimeV2DevicePauseDiagnostic : MonoBehaviour
    {
        private const string GameScenePath = "Assets/Scenes/DaggerfallUnityGame.unity";
        private const string ExpectedSaveName = "ц";
        private const string ExpectedCharacterName = "Helseth S'tham";
        private const string ExpectedRegionName = "Daggerfall";
        private const string ExpectedLocationName = "Daggerfall";
        private const string ManifestId = "R36S_CURRENT_BEST_PRODUCTION_2026-10-02";
        private const int ExpectedWidth = 640;
        private const int ExpectedHeight = 480;
        private const int MaximumSamples = 65536;
        private const int MaximumBoundaries = 24;
        private const double StartupTimeoutSeconds = 900.0;
        private const double TransitionTimeoutSeconds = 20.0;
        private const double SettleSeconds = 8.0;
        private const double CaptureSeconds = 30.0;
        private const float PositionTolerance = 0.04f;
        private const float RotationToleranceDegrees = 0.35f;
        private const float NormalTimeScale = 1.0f;
        private const float PausedTimeScale = 0.0f;
        private const float TimeScaleTolerance = 0.0001f;

        private static readonly Vector3 ExpectedPlayerPosition =
            new Vector3(81.6378f, 320.4695f, 637.6350f);
        private static readonly Quaternion ExpectedPlayerRotation =
            Quaternion.Euler(0f, 127.6991f, 0f);
        private static readonly Vector3 ExpectedCameraPosition =
            new Vector3(81.6378f, 321.3695f, 637.6350f);
        private static readonly Quaternion ExpectedCameraRotation =
            Quaternion.Euler(355.9998f, 127.6991f, 0f);

        private static readonly DiagnosticState[] States =
        {
            DiagnosticState.N1,
            DiagnosticState.P1,
            DiagnosticState.N2,
            DiagnosticState.T1,
            DiagnosticState.N3,
            DiagnosticState.P2,
            DiagnosticState.N4,
            DiagnosticState.T2,
            DiagnosticState.N5,
        };

        private enum Phase
        {
            WaitingForGameplay,
            WaitingForArm,
            WaitingForChordRelease,
            WaitingForOwnerResume,
            Settling,
            WaitingForState,
            Capturing,
            Complete,
            Invalid,
        }

        private enum DiagnosticState : byte
        {
            N1,
            P1,
            N2,
            T1,
            N3,
            P2,
            N4,
            T2,
            N5,
        }

        private struct ControlSnapshot
        {
            internal bool AutoRun;
            internal bool Crouching;
            internal bool UsingRightHand;
            internal bool Sheathed;
        }

        private struct ActorSnapshot
        {
            internal int MobilePeople;
            internal int Enemies;
            internal ulong MobilePeopleHash;
            internal ulong EnemiesHash;
        }

        private struct FrameSample
        {
            internal int FrameIndex;
            internal byte State;
            internal float UnscaledDeltaTime;
            internal float TimeScale;
            internal bool GamePaused;
            internal bool InputPaused;
        }

        private struct BoundarySample
        {
            internal string Label;
            internal int CapturedFrameCount;
            internal string Region;
            internal string Location;
            internal ActorSnapshot Actors;
            internal int ResidentArrays;
            internal int AppliedArrays;
            internal int StockOrFallbackArrays;
            internal Vector3 PlayerPosition;
            internal Vector3 PlayerEuler;
            internal Vector3 CameraPosition;
            internal Vector3 CameraEuler;
            internal int Width;
            internal int Height;
            internal int TargetFrameRate;
            internal int VSyncCount;
            internal float TimeScale;
            internal bool GamePaused;
            internal bool InputPaused;
            internal string TopWindow;
            internal bool IsExterior;
            internal bool IsInsideBuilding;
            internal bool IsInsideDungeon;
        }

        private static PortableRuntimeV2DevicePauseDiagnostic owner;

        // 65,536 fixed records avoid per-frame allocations and fit the full
        // 9 x 30-second matrix even above the unchanged 30 FPS device cap.
        private readonly FrameSample[] samples = new FrameSample[MaximumSamples];
        private readonly BoundarySample[] boundaries = new BoundarySample[MaximumBoundaries];
        private int sampleCount;
        private int boundaryCount;
        private int frameIndex;
        private int stateIndex;
        private int readyPlayerInstanceId;
        private int readyCameraInstanceId;
        private int readySceneHandle;
        private int readyTargetFrameRate;
        private int readyVSyncCount;
        private double bootTime;
        private double phaseStartTime;
        private double captureStartTime;
        private float originalTimeScale = NormalTimeScale;
        private bool previousArmChordHeld;
        private bool ownsTimeScaleZero;
        private bool harnessOpenedStockPause;
        private bool reportWritten;
        private string invalidReason = string.Empty;
        private string lastReportPath = string.Empty;
        private Phase phase = Phase.WaitingForGameplay;
        private GameManager gameManager;
        private InputManager inputManager;
        private SaveLoadManager saveLoadManager;
        private Transform playerTransform;
        private Transform cameraTransform;
        private ControlSnapshot readyControls;
        private ActorSnapshot readyActors;
        private int readyResidentArrays;
        private int readyAppliedArrays;
        private int readyStockOrFallbackArrays;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (owner != null)
                return;

            GameObject host = new GameObject("PortableRuntimeV2.DevicePauseDiagnostic");
            DontDestroyOnLoad(host);
            owner = host.AddComponent<PortableRuntimeV2DevicePauseDiagnostic>();
        }

        private void Awake()
        {
            if (owner != null && owner != this)
            {
                Destroy(gameObject);
                return;
            }

            owner = this;
            bootTime = Time.realtimeSinceStartupAsDouble;
            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] waiting for the validated Solid-Wall save; " +
                "arm with L1+R1+L3, release, then manually resume");
        }

        private void Update()
        {
            if (phase == Phase.Complete || phase == Phase.Invalid)
                return;

            double now = Time.realtimeSinceStartupAsDouble;
            if (phase == Phase.WaitingForGameplay)
            {
                TryInitializeValidatedGameplay();
                if (phase == Phase.WaitingForGameplay && now - bootTime > StartupTimeoutSeconds)
                    Invalidate("timed out waiting for the exact loaded benchmark save and healthy gameplay");
                return;
            }

            if (!ValidateLiveInvariants(out string invariantFailure))
            {
                Invalidate(invariantFailure);
                return;
            }

            switch (phase)
            {
                case Phase.WaitingForArm:
                    UpdateWaitingForArm();
                    break;

                case Phase.WaitingForChordRelease:
                    if (!IsArmChordHeld())
                    {
                        phase = Phase.WaitingForOwnerResume;
                        phaseStartTime = now;
                        Debug.Log(
                            "[PortableRuntimeV2DevicePauseDiagnostic] arm latched; all three buttons released; " +
                            "waiting for owner to resume");
                    }
                    break;

                case Phase.WaitingForOwnerResume:
                    if (IsNormalState())
                    {
                        if (!ValidateReadyPoseAndControls(out invariantFailure))
                        {
                            Invalidate(invariantFailure);
                            return;
                        }

                        phase = Phase.Settling;
                        phaseStartTime = now;
                        stateIndex = -1; // Initial normal settle before READY/N1.
                        Debug.Log(
                            "[PortableRuntimeV2DevicePauseDiagnostic] owner resumed; pose unchanged; " +
                            "normal settle started");
                    }
                    else if (now - phaseStartTime > StartupTimeoutSeconds)
                    {
                        Invalidate("owner did not resume to the normal HUD after arming");
                    }
                    break;

                case Phase.Settling:
                    if (stateIndex < 0)
                    {
                        if (!IsNormalState())
                        {
                            Invalidate("initial normal state changed during arm settle");
                            break;
                        }

                        if (now - phaseStartTime >= SettleSeconds)
                        {
                            if (!CaptureReadyBoundary(out invariantFailure) ||
                                !CaptureBoundary("N1_BEGIN", out invariantFailure))
                            {
                                Invalidate(invariantFailure);
                                return;
                            }

                            stateIndex = 0;
                            BeginCapture(now);
                        }
                    }
                    else
                    {
                        if (!IsExpectedState(States[stateIndex]))
                        {
                            Invalidate("settled measurement state no longer matches " + States[stateIndex]);
                            break;
                        }

                        if (now - phaseStartTime >= SettleSeconds)
                        {
                            if (!CaptureBoundary(StateCode(States[stateIndex]) + "_BEGIN", out invariantFailure))
                            {
                                Invalidate(invariantFailure);
                                return;
                            }

                            BeginCapture(now);
                        }
                    }
                    break;

                case Phase.WaitingForState:
                    if (IsExpectedState(States[stateIndex]))
                    {
                        phase = Phase.Settling;
                        phaseStartTime = now;
                        Debug.Log(
                            "[PortableRuntimeV2DevicePauseDiagnostic] state=" +
                            StateCode(States[stateIndex]) + " reached; settling");
                    }
                    else if (now - phaseStartTime > TransitionTimeoutSeconds)
                    {
                        Invalidate("timed out waiting for diagnostic state " + StateCode(States[stateIndex]));
                    }
                    break;

                case Phase.Capturing:
                    UpdateCapture(now);
                    break;
            }
        }

        private void OnGUI()
        {
            if (phase == Phase.Capturing)
                return;

            string status;
            switch (phase)
            {
                case Phase.WaitingForGameplay:
                    status = "DEVICE TEST: LOAD SOLID-WALL SAVE";
                    break;
                case Phase.WaitingForArm:
                    status = "DEVICE TEST: READY — Pause, press L1+R1+L3, release, resume";
                    break;
                case Phase.WaitingForChordRelease:
                    status = "DEVICE TEST: ARMED — release L1+R1+L3";
                    break;
                case Phase.WaitingForOwnerResume:
                    status = "DEVICE TEST: ARMED — resume normally";
                    break;
                case Phase.Settling:
                    status = stateIndex < 0
                        ? "DEVICE TEST: NORMAL 1 settling"
                        : "DEVICE TEST: " + StateCode(States[stateIndex]) + " settling";
                    break;
                case Phase.WaitingForState:
                    status = "DEVICE TEST: waiting for " + StateCode(States[stateIndex]);
                    break;
                case Phase.Complete:
                    status = "DEVICE TEST: COMPLETE";
                    break;
                case Phase.Invalid:
                    status = "DEVICE TEST: INVALID — see report/log";
                    break;
                default:
                    return;
            }

            GUI.Label(new Rect(8f, 8f, Mathf.Max(1f, Screen.width - 16f), 20f), status);
        }

        private void TryInitializeValidatedGameplay()
        {
            if (SceneManager.GetActiveScene().path != GameScenePath ||
                !DaggerfallUnity.HasInstance ||
                !DaggerfallUnity.Instance.IsReady ||
                !DaggerfallUnity.Instance.IsPathValidated)
            {
                return;
            }

            gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.IsReady ||
                gameManager.PlayerObject == null || gameManager.PlayerMotor == null ||
                gameManager.WeaponManager == null || gameManager.MainCamera == null ||
                gameManager.PlayerEntity == null || gameManager.StreamingWorld == null ||
                !gameManager.StreamingWorld.IsReady)
            {
                return;
            }

            inputManager = InputManager.Instance;
            saveLoadManager = gameManager.SaveLoadManager;
            if (inputManager == null || saveLoadManager == null || saveLoadManager.LoadInProgress)
                return;

            string saveName = saveLoadManager.DeviceDiagnosticLastSuccessfulSaveName;
            string characterName = saveLoadManager.DeviceDiagnosticLastSuccessfulCharacterName;
            if (string.IsNullOrEmpty(saveName) || string.IsNullOrEmpty(characterName))
                return;

            if (!string.Equals(saveName, ExpectedSaveName, StringComparison.Ordinal) ||
                !string.Equals(characterName, ExpectedCharacterName, StringComparison.Ordinal))
            {
                Invalidate(
                    "loaded save identity mismatch: saveName=" + saveName +
                    " characterName=" + characterName);
                return;
            }

            DaggerfallLocation location = gameManager.StreamingWorld.CurrentPlayerLocationObject;
            if (location == null)
                return;

            DaggerfallLocation.LocationSummary summary = location.Summary;
            if (!string.Equals(summary.RegionName, ExpectedRegionName, StringComparison.Ordinal) ||
                !string.Equals(summary.LocationName, ExpectedLocationName, StringComparison.Ordinal))
            {
                Invalidate(
                    "benchmark location mismatch: region=" + summary.RegionName +
                    " location=" + summary.LocationName);
                return;
            }

            if (gameManager.IsPlayerInside || gameManager.IsPlayerInsideDungeon ||
                gameManager.IsPlayerInsideBuilding)
            {
                Invalidate("the exact benchmark save did not load into its expected exterior control");
                return;
            }

            playerTransform = gameManager.PlayerObject.transform;
            cameraTransform = gameManager.MainCamera.transform;
            if (!ValidateExpectedPose(out string poseFailure))
            {
                Invalidate(poseFailure);
                return;
            }

            if (Screen.width != ExpectedWidth || Screen.height != ExpectedHeight)
            {
                Invalidate(
                    "resolution mismatch: expected=" + ExpectedWidth + "x" + ExpectedHeight +
                    " actual=" + Screen.width + "x" + Screen.height);
                return;
            }

            if (!Mathf.Approximately(Time.timeScale, NormalTimeScale))
            {
                Invalidate("benchmark save became ready with unexpected timeScale=" + Time.timeScale);
                return;
            }

            if (!ValidateArmBindings(out string bindingsFailure))
            {
                Invalidate(bindingsFailure);
                return;
            }

            // GodMode is established before READY and remains fixed for all samples.
            gameManager.PlayerEntity.GodMode = true;
            readyControls = CaptureControls();
            readyPlayerInstanceId = playerTransform.GetInstanceID();
            readyCameraInstanceId = cameraTransform.GetInstanceID();
            readySceneHandle = SceneManager.GetActiveScene().handle;
            originalTimeScale = Time.timeScale;
            readyTargetFrameRate = Application.targetFrameRate;
            readyVSyncCount = QualitySettings.vSyncCount;
            previousArmChordHeld = IsArmChordHeld();
            phase = Phase.WaitingForArm;

            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] gameplay READY for arm: " +
                "saveName=" + saveName + " characterName=" + characterName +
                " region=" + summary.RegionName + " location=" + summary.LocationName +
                " GodMode=true resolution=" + Screen.width + "x" + Screen.height +
                " arm=L1+R1+L3 (fresh chord only; no Pause-state gate)");
        }

        private bool ValidateArmBindings(out string reason)
        {
            KeyCode[] keys =
            {
                KeyCode.JoystickButton4,
                KeyCode.JoystickButton5,
                KeyCode.JoystickButton8,
            };
            InputManager.Actions[] actions =
            {
                InputManager.Actions.AutoRun,
                InputManager.Actions.SwitchHand,
                InputManager.Actions.Crouch,
            };

            for (int i = 0; i < keys.Length; i++)
            {
                InputManager.Actions actual = inputManager.GetActionBoundToKeycode(keys[i]);
                if (actual != actions[i])
                {
                    reason =
                        "L1+R1+L3 mapping mismatch at " + keys[i] +
                        ": expected=" + actions[i] + " actual=" + actual;
                    return false;
                }
            }

            reason = string.Empty;
            return true;
        }

        private void UpdateWaitingForArm()
        {
            bool chordHeld = IsArmChordHeld();
            bool newChord = chordHeld && !previousArmChordHeld;
            previousArmChordHeld = chordHeld;
            if (!newChord)
                return;

            phase = Phase.WaitingForChordRelease;
            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] ARM latched by L1+R1+L3; " +
                "measurement has not started; release all three buttons");
        }

        private void BeginCapture(double now)
        {
            if (sampleCount >= samples.Length)
            {
                Invalidate("frame sample capacity exhausted");
                return;
            }

            phase = Phase.Capturing;
            captureStartTime = now;
            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] capture begin state=" +
                StateCode(States[stateIndex]) + " durationSeconds=" +
                CaptureSeconds.ToString("0", CultureInfo.InvariantCulture));
        }

        private void UpdateCapture(double now)
        {
            if (!IsExpectedState(States[stateIndex]))
            {
                Invalidate("pause/time-scale state changed during " + StateCode(States[stateIndex]));
                return;
            }

            if (sampleCount >= samples.Length)
            {
                Invalidate("frame sample capacity exhausted");
                return;
            }

            float delta = Time.unscaledDeltaTime;
            if (float.IsNaN(delta) || float.IsInfinity(delta) || delta <= 0f)
            {
                Invalidate("invalid unscaledDeltaTime sample");
                return;
            }

            samples[sampleCount++] = new FrameSample
            {
                FrameIndex = frameIndex++,
                State = (byte)States[stateIndex],
                UnscaledDeltaTime = delta,
                TimeScale = Time.timeScale,
                GamePaused = GameManager.IsGamePaused,
                InputPaused = inputManager.IsPaused,
            };

            if (now - captureStartTime >= CaptureSeconds)
                EndCapture(now);
        }

        private void EndCapture(double now)
        {
            if (!CaptureBoundary(StateCode(States[stateIndex]) + "_END", out string reason))
            {
                Invalidate(reason);
                return;
            }

            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] capture end state=" +
                StateCode(States[stateIndex]) + " samples=" + CountSamplesForState(States[stateIndex]));

            stateIndex++;
            if (stateIndex >= States.Length)
            {
                phase = Phase.Complete;
                RestoreOwnedTimeScale();
                WriteReport(true);
                Debug.Log(
                    "[PortableRuntimeV2DevicePauseDiagnostic] COMPLETE; report=" + lastReportPath);
                return;
            }

            StartNextStateTransition(now);
        }

        private void StartNextStateTransition(double now)
        {
            DiagnosticState next = States[stateIndex];
            switch (next)
            {
                case DiagnosticState.P1:
                case DiagnosticState.P2:
                    if (!DaggerfallUI.HasInstance)
                    {
                        Invalidate("DaggerfallUI instance was unavailable for the stock Pause transition");
                        return;
                    }

                    DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenPauseOptionsDialog);
                    harnessOpenedStockPause = true;
                    break;

                case DiagnosticState.N2:
                case DiagnosticState.N4:
                    if (!harnessOpenedStockPause || !IsStockPauseOpen())
                    {
                        Invalidate("the expected stock Pause Options window was not open for resume");
                        return;
                    }

                    DaggerfallUI.UIManager.PopWindow();
                    harnessOpenedStockPause = false;
                    break;

                case DiagnosticState.T1:
                case DiagnosticState.T2:
                    if (!GameManager.IsGamePaused && !inputManager.IsPaused && !IsStockPauseOpen())
                    {
                        Time.timeScale = PausedTimeScale;
                        ownsTimeScaleZero = true;
                    }
                    else
                    {
                        Invalidate("refusing timeScale-only pause while stock Pause is active");
                        return;
                    }
                    break;

                case DiagnosticState.N3:
                case DiagnosticState.N5:
                    if (ownsTimeScaleZero)
                    {
                        Time.timeScale = originalTimeScale;
                        ownsTimeScaleZero = false;
                    }
                    break;
            }

            phase = Phase.WaitingForState;
            phaseStartTime = now;
            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] requesting state=" + StateCode(next));
        }

        private bool IsExpectedState(DiagnosticState state)
        {
            bool gamePaused = GameManager.IsGamePaused;
            bool inputPaused = inputManager != null && inputManager.IsPaused;
            bool stockPauseOpen = IsStockPauseOpen();
            bool normalWindow = IsNormalTopWindow();

            switch (state)
            {
                case DiagnosticState.P1:
                case DiagnosticState.P2:
                    return !gameManager.IsPlayingGame() && gamePaused && inputPaused && stockPauseOpen &&
                           Mathf.Abs(Time.timeScale - NormalTimeScale) <= TimeScaleTolerance;

                case DiagnosticState.T1:
                case DiagnosticState.T2:
                    return gameManager.IsPlayingGame() && !gamePaused && !inputPaused && !stockPauseOpen && normalWindow &&
                           Mathf.Abs(Time.timeScale - PausedTimeScale) <= TimeScaleTolerance;

                default:
                    return gameManager.IsPlayingGame() && !gamePaused && !inputPaused && !stockPauseOpen && normalWindow &&
                           Mathf.Abs(Time.timeScale - NormalTimeScale) <= TimeScaleTolerance;
            }
        }

        private bool IsNormalState()
        {
            return gameManager != null && gameManager.IsPlayingGame() &&
                   !GameManager.IsGamePaused &&
                   inputManager != null &&
                   !inputManager.IsPaused &&
                   !IsStockPauseOpen() &&
                   IsNormalTopWindow() &&
                   Mathf.Abs(Time.timeScale - originalTimeScale) <= TimeScaleTolerance;
        }

        private static bool IsArmChordHeld()
        {
            return Input.GetKey(KeyCode.JoystickButton4) &&
                   Input.GetKey(KeyCode.JoystickButton5) &&
                   Input.GetKey(KeyCode.JoystickButton8);
        }

        private static bool IsStockPauseOpen()
        {
            return DaggerfallUI.HasInstance &&
                   DaggerfallUI.UIManager.TopWindow is DaggerfallPauseOptionsWindow;
        }

        private static bool IsNormalTopWindow()
        {
            if (!DaggerfallUI.HasInstance)
                return false;

            IUserInterfaceWindow top = DaggerfallUI.UIManager.TopWindow;
            return top == null || top is DaggerfallHUD;
        }

        private bool ValidateLiveInvariants(out string reason)
        {
            if (gameManager == null || GameManager.Instance != gameManager ||
                !DaggerfallUnity.HasInstance || !DaggerfallUnity.Instance.IsReady ||
                !DaggerfallUnity.Instance.IsPathValidated ||
                SceneManager.GetActiveScene().path != GameScenePath ||
                SceneManager.GetActiveScene().handle != readySceneHandle)
            {
                reason = "gameplay scene, path validation, or GameManager identity changed";
                return false;
            }

            if (!gameManager.IsReady || gameManager.PlayerObject == null ||
                gameManager.PlayerEntity == null || playerTransform == null || cameraTransform == null ||
                inputManager == null || saveLoadManager == null || saveLoadManager.LoadInProgress ||
                gameManager.PlayerMotor == null || gameManager.WeaponManager == null)
            {
                reason = "gameplay/player/save state became unavailable";
                return false;
            }

            if (gameManager.PlayerObject.transform.GetInstanceID() != readyPlayerInstanceId ||
                gameManager.MainCamera == null ||
                gameManager.MainCamera.transform.GetInstanceID() != readyCameraInstanceId)
            {
                reason = "player or camera object identity changed after READY";
                return false;
            }

            if (!string.Equals(saveLoadManager.DeviceDiagnosticLastSuccessfulSaveName,
                    ExpectedSaveName, StringComparison.Ordinal) ||
                !string.Equals(saveLoadManager.DeviceDiagnosticLastSuccessfulCharacterName,
                    ExpectedCharacterName, StringComparison.Ordinal))
            {
                reason = "benchmark save identity changed after READY";
                return false;
            }

            if (!gameManager.PlayerEntity.GodMode)
            {
                reason = "GodMode changed after READY";
                return false;
            }

            if (Screen.width != ExpectedWidth || Screen.height != ExpectedHeight)
            {
                reason = "resolution changed after READY";
                return false;
            }

            if (Application.targetFrameRate != readyTargetFrameRate ||
                QualitySettings.vSyncCount != readyVSyncCount)
            {
                reason = "frame-cap or VSync setting changed after READY";
                return false;
            }

            if (!ValidateExpectedPose(out reason))
                return false;

            return ControlsMatchReady(out reason);
        }

        private bool ValidateReadyPoseAndControls(out string reason)
        {
            if (!ValidateExpectedPose(out reason) || !ControlsMatchReady(out reason))
                return false;

            if (!Mathf.Approximately(Time.timeScale, originalTimeScale))
            {
                reason = "timeScale changed before NORMAL 1";
                return false;
            }

            return true;
        }

        private bool ValidateExpectedPose(out string reason)
        {
            if (playerTransform == null || cameraTransform == null)
            {
                reason = "player or camera transform is unavailable";
                return false;
            }

            if (Vector3.Distance(playerTransform.position, ExpectedPlayerPosition) > PositionTolerance ||
                Quaternion.Angle(playerTransform.rotation, ExpectedPlayerRotation) > RotationToleranceDegrees)
            {
                reason = "player pose mismatch: position=" + FormatVector(playerTransform.position) +
                         " rotation=" + FormatVector(playerTransform.eulerAngles);
                return false;
            }

            if (Vector3.Distance(cameraTransform.position, ExpectedCameraPosition) > PositionTolerance ||
                Quaternion.Angle(cameraTransform.rotation, ExpectedCameraRotation) > RotationToleranceDegrees)
            {
                reason = "camera pose mismatch: position=" + FormatVector(cameraTransform.position) +
                         " rotation=" + FormatVector(cameraTransform.eulerAngles);
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private bool ControlsMatchReady(out string reason)
        {
            ControlSnapshot current = CaptureControls();
            if (current.AutoRun != readyControls.AutoRun)
            {
                reason = "AutoRun action leaked through the arm chord";
                return false;
            }

            if (current.Crouching != readyControls.Crouching)
            {
                reason = "Crouch action leaked through the arm chord";
                return false;
            }

            if (current.UsingRightHand != readyControls.UsingRightHand)
            {
                reason = "SwitchHand action leaked through the arm chord";
                return false;
            }

            if (current.Sheathed != readyControls.Sheathed)
            {
                reason = "weapon sheath state changed during diagnostic arming/capture";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private ControlSnapshot CaptureControls()
        {
            return new ControlSnapshot
            {
                AutoRun = inputManager.ToggleAutorun,
                Crouching = gameManager.PlayerMotor.IsCrouching,
                UsingRightHand = gameManager.WeaponManager.UsingRightHand,
                Sheathed = gameManager.WeaponManager.Sheathed,
            };
        }

        private bool CaptureReadyBoundary(out string reason)
        {
            readyActors = CaptureActors();
            PortableRuntimeV2CombinedModelsAtlasTarget.GetCurrentPresentationCounts(
                out readyResidentArrays,
                out readyAppliedArrays,
                out readyStockOrFallbackArrays);

            if (readyResidentArrays <= 0 ||
                readyAppliedArrays + readyStockOrFallbackArrays != readyResidentArrays)
            {
                reason = "current exterior array presentation counts are unavailable or inconsistent";
                return false;
            }

            if (!AppendBoundary(
                    "READY",
                    readyActors,
                    readyResidentArrays,
                    readyAppliedArrays,
                    readyStockOrFallbackArrays,
                    out reason))
                return false;

            Debug.Log(
                "[PortableRuntimeV2DevicePauseDiagnostic] READY boundary actors=" +
                readyActors.MobilePeople + "/" + readyActors.Enemies +
                " arrays=" + readyAppliedArrays + "/" + readyResidentArrays +
                " stockOrFallback=" + readyStockOrFallbackArrays);
            return true;
        }

        private bool CaptureBoundary(string label, out string reason)
        {
            ActorSnapshot actors = CaptureActors();
            if (!ActorsMatchReady(actors))
            {
                reason = "actor composition changed at " + label;
                return false;
            }

            PortableRuntimeV2CombinedModelsAtlasTarget.GetCurrentPresentationCounts(
                out int residentArrays,
                out int appliedArrays,
                out int stockOrFallbackArrays);
            if (residentArrays != readyResidentArrays || appliedArrays != readyAppliedArrays ||
                stockOrFallbackArrays != readyStockOrFallbackArrays)
            {
                reason = "exterior array/fallback presentation counts changed at " + label;
                return false;
            }

            if (appliedArrays + stockOrFallbackArrays != residentArrays)
            {
                reason = "exterior array/fallback presentation counts are inconsistent at " + label;
                return false;
            }

            return AppendBoundary(
                label,
                actors,
                residentArrays,
                appliedArrays,
                stockOrFallbackArrays,
                out reason);
        }

        private bool AppendBoundary(
            string label,
            ActorSnapshot actors,
            int residentArrays,
            int appliedArrays,
            int stockOrFallbackArrays,
            out string reason)
        {
            if (boundaryCount >= boundaries.Length)
            {
                reason = "boundary record capacity exhausted";
                return false;
            }

            DaggerfallLocation location = gameManager.StreamingWorld.CurrentPlayerLocationObject;
            if (location == null)
            {
                reason = "current benchmark location disappeared at " + label;
                return false;
            }

            DaggerfallLocation.LocationSummary summary = location.Summary;
            if (!string.Equals(summary.RegionName, ExpectedRegionName, StringComparison.Ordinal) ||
                !string.Equals(summary.LocationName, ExpectedLocationName, StringComparison.Ordinal))
            {
                reason = "benchmark location changed at " + label;
                return false;
            }

            IUserInterfaceWindow top = DaggerfallUI.HasInstance ? DaggerfallUI.UIManager.TopWindow : null;
            boundaries[boundaryCount++] = new BoundarySample
            {
                Label = label,
                CapturedFrameCount = sampleCount,
                Region = summary.RegionName,
                Location = summary.LocationName,
                Actors = actors,
                ResidentArrays = residentArrays,
                AppliedArrays = appliedArrays,
                StockOrFallbackArrays = stockOrFallbackArrays,
                PlayerPosition = playerTransform.position,
                PlayerEuler = playerTransform.eulerAngles,
                CameraPosition = cameraTransform.position,
                CameraEuler = cameraTransform.eulerAngles,
                Width = Screen.width,
                Height = Screen.height,
                TargetFrameRate = Application.targetFrameRate,
                VSyncCount = QualitySettings.vSyncCount,
                TimeScale = Time.timeScale,
                GamePaused = GameManager.IsGamePaused,
                InputPaused = inputManager.IsPaused,
                TopWindow = top == null ? "<null>" : top.GetType().FullName,
                IsExterior = !gameManager.IsPlayerInside,
                IsInsideBuilding = gameManager.IsPlayerInsideBuilding,
                IsInsideDungeon = gameManager.IsPlayerInsideDungeon,
            };

            reason = string.Empty;
            return true;
        }

        private static ActorSnapshot CaptureActors()
        {
            MobilePersonNPC[] mobilePeople = FindObjectsOfType<MobilePersonNPC>();
            EnemyMotor[] enemies = FindObjectsOfType<EnemyMotor>();
            return new ActorSnapshot
            {
                MobilePeople = mobilePeople.Length,
                Enemies = enemies.Length,
                MobilePeopleHash = HashObjectIds(mobilePeople),
                EnemiesHash = HashObjectIds(enemies),
            };
        }

        private static ulong HashObjectIds<T>(T[] objects) where T : UnityEngine.Object
        {
            int[] ids = new int[objects.Length];
            for (int i = 0; i < objects.Length; i++)
                ids[i] = objects[i] == null ? 0 : objects[i].GetInstanceID();
            Array.Sort(ids);

            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            for (int i = 0; i < ids.Length; i++)
            {
                unchecked
                {
                    hash ^= (uint)ids[i];
                    hash *= prime;
                }
            }

            return hash;
        }

        private bool ActorsMatchReady(ActorSnapshot current)
        {
            return current.MobilePeople == readyActors.MobilePeople &&
                   current.Enemies == readyActors.Enemies &&
                   current.MobilePeopleHash == readyActors.MobilePeopleHash &&
                   current.EnemiesHash == readyActors.EnemiesHash;
        }

        private void Invalidate(string reason)
        {
            if (phase == Phase.Invalid || phase == Phase.Complete)
                return;

            invalidReason = string.IsNullOrEmpty(reason) ? "unspecified diagnostic invalidation" : reason;
            phase = Phase.Invalid;
            RestoreOwnedTimeScale();
            Debug.LogError("[PortableRuntimeV2DevicePauseDiagnostic] INVALID: " + invalidReason);

            if (readyPlayerInstanceId != 0 || sampleCount > 0)
                WriteReport(false);
        }

        private void RestoreOwnedTimeScale()
        {
            if (!ownsTimeScaleZero)
                return;

            Time.timeScale = originalTimeScale;
            ownsTimeScaleZero = false;
        }

        private void WriteReport(bool valid)
        {
            if (reportWritten)
                return;

            reportWritten = true;
            try
            {
                string fileName = "PortableRuntimeV2_DevicePauseDiagnostic_" +
                                  DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) +
                                  ".csv";
                lastReportPath = Path.Combine(Application.persistentDataPath, fileName);
                StringBuilder text = new StringBuilder(2 * 1024 * 1024);

                text.AppendLine("RECORD,KEY,VALUE");
                AddMeta(text, "result", valid ? "VALID" : "INVALID");
                AddMeta(text, "invalidReason", invalidReason);
                AddMeta(text, "manifestId", ManifestId);
                AddMeta(text, "applicationVersion", Application.version);
                AddMeta(text, "applicationBuildGuid", Application.buildGUID);
                AddMeta(text, "unityVersion", Application.unityVersion);
                AddMeta(text, "deviceModel", SystemInfo.deviceModel);
                AddMeta(text, "deviceName", SystemInfo.deviceName);
                AddMeta(text, "graphicsDevice", SystemInfo.graphicsDeviceName);
                AddMeta(text, "graphicsApi", SystemInfo.graphicsDeviceType.ToString());
                AddMeta(text, "saveName", saveLoadManager == null ? string.Empty : saveLoadManager.DeviceDiagnosticLastSuccessfulSaveName);
                AddMeta(text, "characterName", saveLoadManager == null ? string.Empty : saveLoadManager.DeviceDiagnosticLastSuccessfulCharacterName);
                AddMeta(text, "godModeAtEnd", gameManager != null && gameManager.PlayerEntity != null && gameManager.PlayerEntity.GodMode);
                AddMeta(text, "targetFrameRate", Application.targetFrameRate);
                AddMeta(text, "vSyncCount", QualitySettings.vSyncCount);
                AddMeta(text, "unchangedTargetFrameRate", readyTargetFrameRate);
                AddMeta(text, "unchangedVSyncCount", readyVSyncCount);
                AddMeta(text, "width", Screen.width);
                AddMeta(text, "height", Screen.height);
                AddMeta(text, "sampleCount", sampleCount);

                text.AppendLine();
                text.AppendLine(
                    "BOUNDARY,label,captured_frame_count,region,location,mobile_people,enemy_motors," +
                    "mobile_id_hash,enemy_id_hash,resident_arrays,array_applied,stock_or_fallback," +
                    "is_exterior,is_inside_building,is_inside_dungeon,player_position,player_euler," +
                    "camera_position,camera_euler,width,height,target_fps,vsync,time_scale,game_paused," +
                    "input_paused,top_window");
                for (int i = 0; i < boundaryCount; i++)
                {
                    BoundarySample b = boundaries[i];
                    text.Append("BOUNDARY,").Append(Csv(b.Label)).Append(',')
                        .Append(b.CapturedFrameCount).Append(',').Append(Csv(b.Region)).Append(',')
                        .Append(Csv(b.Location)).Append(',').Append(b.Actors.MobilePeople).Append(',')
                        .Append(b.Actors.Enemies).Append(',').Append(b.Actors.MobilePeopleHash.ToString("X16", CultureInfo.InvariantCulture)).Append(',')
                        .Append(b.Actors.EnemiesHash.ToString("X16", CultureInfo.InvariantCulture)).Append(',')
                        .Append(b.ResidentArrays).Append(',').Append(b.AppliedArrays).Append(',')
                        .Append(b.StockOrFallbackArrays).Append(',').Append(b.IsExterior).Append(',')
                        .Append(b.IsInsideBuilding).Append(',').Append(b.IsInsideDungeon).Append(',')
                        .Append(Csv(FormatVector(b.PlayerPosition))).Append(',')
                        .Append(Csv(FormatVector(b.PlayerEuler))).Append(',').Append(Csv(FormatVector(b.CameraPosition))).Append(',')
                        .Append(Csv(FormatVector(b.CameraEuler))).Append(',').Append(b.Width).Append(',').Append(b.Height).Append(',')
                        .Append(b.TargetFrameRate).Append(',').Append(b.VSyncCount).Append(',')
                        .Append(FormatFloat(b.TimeScale)).Append(',').Append(b.GamePaused).Append(',')
                        .Append(b.InputPaused).Append(',').AppendLine(Csv(b.TopWindow));
                }

                AppendStateSummaries(text);

                text.AppendLine();
                text.AppendLine("FRAME,frame_index,state,unscaled_delta_time_ms,time_scale,game_paused,input_paused");
                for (int i = 0; i < sampleCount; i++)
                {
                    FrameSample sample = samples[i];
                    text.Append("FRAME,").Append(sample.FrameIndex).Append(',')
                        .Append(StateCode((DiagnosticState)sample.State)).Append(',')
                        .Append(FormatFloat(sample.UnscaledDeltaTime * 1000f)).Append(',')
                        .Append(FormatFloat(sample.TimeScale)).Append(',')
                        .Append(sample.GamePaused).Append(',').AppendLine(sample.InputPaused.ToString());
                }

                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(lastReportPath, text.ToString(), new UTF8Encoding(false));
                Debug.Log(
                    "[PortableRuntimeV2DevicePauseDiagnostic] report written: " + lastReportPath);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "[PortableRuntimeV2DevicePauseDiagnostic] report write failed: " + exception);
            }
        }

        private void AppendStateSummaries(StringBuilder text)
        {
            text.AppendLine();
            text.AppendLine(
                "STATE_SUMMARY,state,samples,mean_fps,median_fps,mean_frame_ms,median_frame_ms," +
                "p95_frame_ms,p99_frame_ms,max_frame_ms,min_sample_fps,gt_33_3ms,gt_40ms,gt_50ms,gt_100ms");

            for (int state = 0; state < States.Length; state++)
            {
                int count = CountSamplesForState(States[state]);
                if (count == 0)
                    continue;

                float[] frameMs = new float[count];
                double fpsSum = 0.0;
                double frameMsSum = 0.0;
                float maximumMs = 0f;
                int over33 = 0;
                int over40 = 0;
                int over50 = 0;
                int over100 = 0;
                int index = 0;
                for (int i = 0; i < sampleCount; i++)
                {
                    if (samples[i].State != (byte)States[state])
                        continue;

                    float ms = samples[i].UnscaledDeltaTime * 1000f;
                    frameMs[index++] = ms;
                    frameMsSum += ms;
                    fpsSum += 1000.0 / ms;
                    if (ms > maximumMs) maximumMs = ms;
                    if (ms > 33.3f) over33++;
                    if (ms > 40f) over40++;
                    if (ms > 50f) over50++;
                    if (ms > 100f) over100++;
                }

                Array.Sort(frameMs);
                float medianMs = Percentile(frameMs, 0.50);
                float p95Ms = Percentile(frameMs, 0.95);
                float p99Ms = Percentile(frameMs, 0.99);
                text.Append("STATE_SUMMARY,").Append(StateCode(States[state])).Append(',').Append(count).Append(',')
                    .Append(FormatDouble(fpsSum / count)).Append(',')
                    .Append(FormatFloat(medianMs <= 0f ? 0f : 1000f / medianMs)).Append(',')
                    .Append(FormatDouble(frameMsSum / count)).Append(',').Append(FormatFloat(medianMs)).Append(',')
                    .Append(FormatFloat(p95Ms)).Append(',').Append(FormatFloat(p99Ms)).Append(',')
                    .Append(FormatFloat(maximumMs)).Append(',')
                    .Append(FormatFloat(maximumMs <= 0f ? 0f : 1000f / maximumMs)).Append(',')
                    .Append(over33).Append(',').Append(over40).Append(',').Append(over50).Append(',')
                    .AppendLine(over100.ToString(CultureInfo.InvariantCulture));
            }
        }

        private int CountSamplesForState(DiagnosticState state)
        {
            int count = 0;
            for (int i = 0; i < sampleCount; i++)
            {
                if (samples[i].State == (byte)state)
                    count++;
            }

            return count;
        }

        private static float Percentile(float[] sorted, double percentile)
        {
            if (sorted == null || sorted.Length == 0)
                return 0f;

            int index = (int)Math.Ceiling(percentile * (sorted.Length - 1));
            index = Mathf.Clamp(index, 0, sorted.Length - 1);
            return sorted[index];
        }

        private static string StateCode(DiagnosticState state)
        {
            return state.ToString();
        }

        private static string FormatVector(Vector3 vector)
        {
            return FormatFloat(vector.x) + "|" + FormatFloat(vector.y) + "|" + FormatFloat(vector.z);
        }

        private static string FormatFloat(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string FormatDouble(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string Csv(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static void AddMeta(StringBuilder text, string key, object value)
        {
            text.Append("META,").Append(Csv(key)).Append(',')
                .AppendLine(Csv(Convert.ToString(value, CultureInfo.InvariantCulture)));
        }
    }
}
#endif
