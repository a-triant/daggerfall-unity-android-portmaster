#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Boundary = DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2MatchedReplayQualification.Boundary;
using RunRecord = DaggerfallWorkshop.PortableRuntimeV2.Editor.PortableRuntimeV2MatchedReplayQualification.RunRecord;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    internal static partial class PortableRuntimeV2UniversalRmbAbaCaptureController
    {
        private const string MatchedReplayMenu =
            "Daggerfall Tools/Portable Runtime V2/Experiments/Universal RMB Live Qualification/Matched Replay/";
        private const string MatchedReplayArmedKey =
            "PortableRuntimeV2.MatchedReplay.Armed";
        private const string MatchedReplayStartedKey =
            "PortableRuntimeV2.MatchedReplay.Started";
        private const string MatchedReplayLabelKey =
            "PortableRuntimeV2.MatchedReplay.Label";
        private const string MatchedReplayIdKey =
            "PortableRuntimeV2.MatchedReplay.Id";
        private const string MatchedReplayCurrentIdKey =
            "PortableRuntimeV2.MatchedReplay.CurrentId";
        private const string MatchedReplayResultKey =
            "PortableRuntimeV2.MatchedReplay.LastResult";
        private const string MatchedReplayExpectedSaveName = "ц";
        private const string MatchedReplayExpectedCharacterName = "Helseth S'tham";
        private const string MatchedReplaySuppressionOwnedKey =
            "PortableRuntimeV2.MatchedReplay.SuppressionOwned";
        private const string MatchedReplaySuppressionPreviousKey =
            "PortableRuntimeV2.MatchedReplay.SuppressionPrevious";
        private const double MatchedReplayReadyTimeoutSeconds = 120.0;
        private const double MatchedReplayCaptureTimeoutSeconds = 190.0;

        private enum MatchedReplayRunStage
        {
            Idle,
            WaitForReady,
            WaitForProfilerIdle,
            WaitForHybrid,
            WaitForStartBoundary,
            Measuring,
            RestoreStock,
        }

        private static bool matchedReplayRunActive;
        private static bool matchedReplayHybridRequested;
        private static int matchedReplayReadyFrame = -1;
        private static int matchedReplayLastObservedFrame = -1;
        private static double matchedReplayDeadline;
        private static MatchedReplayRunStage matchedReplayRunStage;
        private static InvariantFingerprint matchedReplayBaselineInvariant;
        private static string matchedReplayMode;
        private static string matchedReplayLabel;
        private static string matchedReplayId;
        private static string matchedReplayProfileBefore;
        private static string matchedReplayStockFingerprint;
        private static string matchedReplayActiveFingerprintStart;
        private static Boundary matchedReplayStartBoundary;
        private static Sample matchedReplaySample;
        private static RunRecord matchedReplayPendingRecord;
        private static string matchedReplayFailure;

        [InitializeOnLoadMethod]
        private static void InstallMatchedReplayRunCapture()
        {
            EditorApplication.update -= TickMatchedReplayRunCapture;
            EditorApplication.update += TickMatchedReplayRunCapture;
            EditorApplication.playModeStateChanged -= OnMatchedReplayPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnMatchedReplayPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnMatchedReplayBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnMatchedReplayBeforeAssemblyReload;

            if (SessionState.GetBool(MatchedReplayStartedKey, false))
                RecoverMatchedReplayAfterReload();
        }

        [MenuItem(MatchedReplayMenu + "Arm new A0 Stock run")]
        private static void ArmMatchedReplayA0()
        {
            ArmMatchedReplayRun("A0", "Stock", true);
        }

        [MenuItem(MatchedReplayMenu + "Arm B1 Hybrid run")]
        private static void ArmMatchedReplayB1()
        {
            ArmMatchedReplayRun("B1", "Hybrid", false);
        }

        [MenuItem(MatchedReplayMenu + "Arm A1 Stock run")]
        private static void ArmMatchedReplayA1()
        {
            ArmMatchedReplayRun("A1", "Stock", false);
        }

        [MenuItem(MatchedReplayMenu + "Compare stored A0 B1 A1 runs")]
        private static void CompareStoredMatchedReplayRuns()
        {
            string replayId = SessionState.GetString(MatchedReplayCurrentIdKey, string.Empty);
            string report;
            bool passed = PortableRuntimeV2MatchedReplayQualification.TryCompareStoredRuns(
                replayId,
                out report);
            SessionState.SetString(MatchedReplayResultKey, report ?? string.Empty);
            if (passed)
                Debug.Log("[RMB matched replay] " + report);
            else
                Debug.LogWarning("[RMB matched replay] " + report);
        }

        [MenuItem(MatchedReplayMenu + "Log matched replay status")]
        private static void LogMatchedReplayStatus()
        {
            Debug.Log("[RMB matched replay] armed=" +
                SessionState.GetBool(MatchedReplayArmedKey, false) +
                "; started=" + SessionState.GetBool(MatchedReplayStartedKey, false) +
                "; replayId=" + SessionState.GetString(MatchedReplayCurrentIdKey, string.Empty) +
                "; result=" + SessionState.GetString(MatchedReplayResultKey, string.Empty));
        }

        private static void ArmMatchedReplayRun(string label, string mode, bool createReplay)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                matchedReplayRunActive || active || ownsAutomaticCaptureSuppression ||
                SessionState.GetBool(MatchedReplayArmedKey, false))
            {
                Debug.LogWarning("[RMB matched replay] Arm refused: Editor/capture controller is not idle.");
                return;
            }

            string replayId;
            if (createReplay)
            {
                replayId = Guid.NewGuid().ToString("N");
            }
            else
            {
                replayId = SessionState.GetString(MatchedReplayCurrentIdKey, string.Empty);
                if (string.IsNullOrEmpty(replayId))
                {
                    Debug.LogWarning("[RMB matched replay] Arm refused: no current replay id exists; start with A0.");
                    return;
                }

                string prerequisiteLabel = label == "B1" ? "A0" : "B1";
                string prerequisiteMode = prerequisiteLabel == "A0" ? "Stock" : "Hybrid";
                RunRecord prerequisite;
                string prerequisiteError;
                if (!TryReadStoredMatchedReplayRun(
                        replayId,
                        prerequisiteLabel,
                        prerequisiteMode,
                        out prerequisite,
                        out prerequisiteError))
                {
                    Debug.LogWarning(
                        "[RMB matched replay] Arm refused: " + prerequisiteError);
                    return;
                }
            }

            string existing = SessionState.GetString(
                PortableRuntimeV2MatchedReplayQualification.ResultSessionKeyPrefix +
                replayId + "." + label,
                string.Empty);
            if (!string.IsNullOrEmpty(existing))
            {
                Debug.LogWarning(
                    "[RMB matched replay] Arm refused: " + label +
                    " is already recorded; records are immutable and will not be overwritten.");
                return;
            }

            SessionState.SetString(MatchedReplayCurrentIdKey, replayId);
            SessionState.SetString(MatchedReplayIdKey, replayId);
            SessionState.SetString(MatchedReplayLabelKey, label);
            SessionState.SetBool(MatchedReplayArmedKey, true);
            SessionState.SetBool(MatchedReplayStartedKey, false);
            SessionState.SetString(
                MatchedReplayResultKey,
                "ARMED; label=" + label + "; mode=" + mode + "; replayId=" + replayId +
                "; invoke the qualified Solid-Wall save workflow separately.");
            Debug.Log("[RMB matched replay] " + SessionState.GetString(MatchedReplayResultKey, string.Empty));
        }

        private static bool TryReadStoredMatchedReplayRun(
            string replayId,
            string label,
            string mode,
            out PortableRuntimeV2MatchedReplayQualification.RunRecord record,
            out string error)
        {
            record = null;
            error = null;
            string key = PortableRuntimeV2MatchedReplayQualification.ResultSessionKeyPrefix +
                replayId + "." + label;
            string json = SessionState.GetString(key, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                error = "stored prerequisite " + label + " record is missing";
                return false;
            }

            try
            {
                record = JsonUtility.FromJson<PortableRuntimeV2MatchedReplayQualification.RunRecord>(json);
            }
            catch (Exception exception)
            {
                error = "stored prerequisite " + label + " record is unreadable: " +
                    exception.GetType().Name;
                return false;
            }

            Sample ignored;
            return PortableRuntimeV2MatchedReplayQualification.TryValidateRun(
                record,
                label,
                mode,
                out ignored,
                out error);
        }

        private static void TickMatchedReplayRunCapture()
        {
            if (!matchedReplayRunActive &&
                !SessionState.GetBool(MatchedReplayArmedKey, false))
                return;

            if (!EditorApplication.isPlaying || !Application.isPlaying)
                return;

            if (!matchedReplayRunActive)
            {
                if (active)
                {
                    FinishMatchedReplayFailure(
                        "the continuous A/B/A controller is already active", true);
                    return;
                }

                matchedReplayRunActive = true;
                matchedReplayRunStage = MatchedReplayRunStage.WaitForReady;
                matchedReplayDeadline = EditorApplication.timeSinceStartup +
                    MatchedReplayReadyTimeoutSeconds;
                matchedReplayLabel = SessionState.GetString(MatchedReplayLabelKey, string.Empty);
                matchedReplayId = SessionState.GetString(MatchedReplayIdKey, string.Empty);
                matchedReplayMode = matchedReplayLabel == "B1" ? "Hybrid" : "Stock";
                matchedReplayFailure = null;
                matchedReplayHybridRequested = false;
                matchedReplayReadyFrame = -1;
                matchedReplayLastObservedFrame = -1;
                matchedReplayPendingRecord = null;
                matchedReplayStartBoundary = null;
                matchedReplaySample = null;
                matchedReplayActiveFingerprintStart = null;
                matchedReplayBaselineInvariant = null;
                SessionState.SetBool(MatchedReplayStartedKey, true);
                Application.logMessageReceived -= OnMatchedReplayLogMessage;
                Application.logMessageReceived += OnMatchedReplayLogMessage;
                SessionState.SetString(MatchedReplayResultKey, "WAITING_FOR_QUALIFIED_READY; label=" + matchedReplayLabel);
            }

            if (EditorApplication.isPaused || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                FailMatchedReplay("pause, compilation, or asset-update state changed during the run");
                return;
            }

            if (matchedReplayRunStage == MatchedReplayRunStage.RestoreStock)
            {
                TickMatchedReplayStockRestore();
                return;
            }

            if (EditorApplication.timeSinceStartup > matchedReplayDeadline)
            {
                FailMatchedReplay("bounded run-stage timeout at " + matchedReplayRunStage);
                return;
            }

            if (matchedReplayRunStage == MatchedReplayRunStage.WaitForReady)
            {
                TickMatchedReplayWaitForReady();
                return;
            }

            if (matchedReplayRunStage == MatchedReplayRunStage.WaitForProfilerIdle)
            {
                if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    return;

                TickMatchedReplayWaitForReady();
                return;
            }

            if (Time.frameCount == matchedReplayLastObservedFrame)
                return;
            matchedReplayLastObservedFrame = Time.frameCount;

            if (!VerifyMatchedReplayInvariant())
                return;

            switch (matchedReplayRunStage)
            {
                case MatchedReplayRunStage.WaitForHybrid:
                case MatchedReplayRunStage.WaitForStartBoundary:
                    TickMatchedReplayWaitForStartBoundary();
                    break;
                case MatchedReplayRunStage.Measuring:
                    TickMatchedReplayMeasuredWindow();
                    break;
            }
        }

        private static void TickMatchedReplayWaitForReady()
        {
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

            if (!predicates.SavedPoseAndRuntimeReadiness || !predicates.GodMode)
                return;

            if (CodexRuntimeEvidenceValidity.IsInvalid)
                return;

            if (!predicates.StockOptOutAndExactRendererRestoration ||
                !predicates.ProfilerRecorderAvailability ||
                !predicates.AutomaticCaptureSuppressionAvailable)
            {
                FailMatchedReplay(
                    "qualified READY gates failed: " +
                    DescribeStartGate(
                        predicates,
                        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed,
                        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed,
                        stockDetails,
                        godModeDetails,
                        poseDetails,
                        profilerDetails,
                        captureDetails,
                        "matched replay"));
                return;
            }

            if (!ownsAutomaticCaptureSuppression)
            {
                try
                {
                    if (!AcquireAutomaticCaptureSuppression())
                    {
                        FailMatchedReplay("automatic profiler suppression could not be acquired");
                        return;
                    }
                    SessionState.SetBool(MatchedReplaySuppressionOwnedKey, true);
                    SessionState.SetBool(
                        MatchedReplaySuppressionPreviousKey,
                        savedAutomaticSuppression);
                }
                catch (Exception exception)
                {
                    FailMatchedReplay("automatic profiler suppression failed: " + exception.Message);
                    return;
                }
            }

            if (predicates.AutomaticFrameWorkCaptureActive ||
                PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            {
                matchedReplayRunStage = MatchedReplayRunStage.WaitForProfilerIdle;
                matchedReplayDeadline = EditorApplication.timeSinceStartup + TransitionTimeoutSeconds;
                SessionState.SetString(MatchedReplayResultKey, "WAITING_FOR_EXISTING_PROFILER_WINDOW");
                return;
            }

            BeginMatchedReplayReadyWindow(fingerprint, stock);
        }

        private static void BeginMatchedReplayReadyWindow(
            InvariantFingerprint fingerprint,
            RuntimeSnapshot stock)
        {
            if (fingerprint == null || stock == null || !IsStockReady(stock) ||
                stock.TargetCount != RequiredTargetCount)
            {
                FailMatchedReplay("Stock READY fingerprint or exact renderer snapshot is unavailable");
                return;
            }

            matchedReplayBaselineInvariant = fingerprint;
            matchedReplayReadyFrame = Time.frameCount;
            matchedReplayDeadline = EditorApplication.timeSinceStartup + TransitionTimeoutSeconds;

            if (matchedReplayMode == "Stock")
            {
                matchedReplayStockFingerprint = null;
                if (matchedReplayLabel == "A1")
                {
                    RunRecord a0;
                    string error;
                    if (!TryReadStoredMatchedReplayRun(matchedReplayId, "A0", "Stock", out a0, out error))
                    {
                        FailMatchedReplay(error);
                        return;
                    }
                    matchedReplayStockFingerprint = a0.StockRendererFingerprint;
                    string currentStockFingerprintA1;
                    if (!PortableRuntimeV2MatchedReplayQualification
                            .TryCaptureStableTargetRendererFingerprint(
                                out currentStockFingerprintA1,
                                out error) ||
                        !string.Equals(
                            matchedReplayStockFingerprint,
                            currentStockFingerprintA1,
                            StringComparison.Ordinal))
                    {
                        FailMatchedReplay(error ?? "A1 READY Stock content fingerprint differs from A0");
                        return;
                    }
                }
                else
                {
                    string error;
                    if (!PortableRuntimeV2MatchedReplayQualification
                            .TryCaptureStableTargetRendererFingerprint(
                                out matchedReplayStockFingerprint,
                                out error))
                    {
                        FailMatchedReplay(error);
                        return;
                    }
                }

                matchedReplayRunStage = MatchedReplayRunStage.WaitForStartBoundary;
                return;
            }

            RunRecord a0Record;
            string prerequisiteError;
            if (!TryReadStoredMatchedReplayRun(
                    matchedReplayId,
                    "A0",
                    "Stock",
                    out a0Record,
                    out prerequisiteError))
            {
                FailMatchedReplay(prerequisiteError);
                return;
            }
            matchedReplayStockFingerprint = a0Record.StockRendererFingerprint;

            string currentStockFingerprint;
            if (!PortableRuntimeV2MatchedReplayQualification
                    .TryCaptureStableTargetRendererFingerprint(
                        out currentStockFingerprint,
                        out prerequisiteError) ||
                !string.Equals(
                    matchedReplayStockFingerprint,
                    currentStockFingerprint,
                    StringComparison.Ordinal))
            {
                FailMatchedReplay(
                    prerequisiteError ?? "B1 READY Stock content fingerprint differs from A0");
                return;
            }

            PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(true);
            matchedReplayHybridRequested = true;
            matchedReplayRunStage = MatchedReplayRunStage.WaitForHybrid;
            SessionState.SetString(MatchedReplayResultKey, "WAITING_FOR_EXACT_HYBRID_ACQUISITION");
        }

        private static bool VerifyMatchedReplayInvariant()
        {
            InvariantFingerprint current;
            string error;
            if (!TryCaptureInvariant(out current, out error))
            {
                FailMatchedReplay(error);
                return false;
            }

            string mismatch;
            if (!InvariantMatches(matchedReplayBaselineInvariant, current, out mismatch))
            {
                FailMatchedReplay("within-run fixed scene/player/camera/actor-membership gate: " + mismatch);
                return false;
            }

            return true;
        }

        private static void TickMatchedReplayWaitForStartBoundary()
        {
            int offset = Time.frameCount - matchedReplayReadyFrame;
            if (offset > PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame)
            {
                FailMatchedReplay("missed the exact READY-relative start boundary at frame offset 180");
                return;
            }

            bool hybrid = matchedReplayMode == "Hybrid";
            RuntimeSnapshot state;
            string error;
            if (!TryBuildRuntimeSnapshot(out state, out error))
            {
                if (offset == PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame)
                    FailMatchedReplay("runtime state snapshot unavailable at start boundary: " + error);
                return;
            }

            if (!IsExpectedState(state, hybrid))
            {
                if (hybrid && offset < PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame)
                    return;
                FailMatchedReplay("required Stock/Hybrid state did not settle by the exact start boundary: " + Describe(state));
                return;
            }

            if (offset < PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame)
                return;

            Boundary boundary;
            RuntimeSnapshot capturedState;
            if (!TryCaptureMatchedReplayBoundary(
                    PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame,
                    hybrid,
                    out boundary,
                    out capturedState,
                    out error))
            {
                FailMatchedReplay("start boundary capture failed: " + error);
                return;
            }

            matchedReplayStartBoundary = boundary;
            matchedReplayActiveFingerprintStart = boundary.TargetRendererFingerprint;
            matchedReplayProfileBefore = PortableRuntimeV2FrameWorkDiagnostics.LastReport;
            if (!PortableRuntimeV2FrameWorkDiagnostics.ArmGuardedAbaCapture(
                    WarmupFrames,
                    MeasuredFrames,
                    "RMB-MATCHED-" + matchedReplayLabel))
            {
                FailMatchedReplay("Frame Work ProfilerRecorder refused the bounded matched window");
                return;
            }

            matchedReplayRunStage = MatchedReplayRunStage.Measuring;
            matchedReplayDeadline = EditorApplication.timeSinceStartup +
                MatchedReplayCaptureTimeoutSeconds;
            SessionState.SetString(
                MatchedReplayResultKey,
                "CAPTURING; label=" + matchedReplayLabel +
                "; startOffset=" + PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame +
                "; endOffset=" + PortableRuntimeV2MatchedReplayQualification.RequiredReadyEndFrame);
        }

        private static void TickMatchedReplayMeasuredWindow()
        {
            int offset = Time.frameCount - matchedReplayReadyFrame;
            int requiredEnd = PortableRuntimeV2MatchedReplayQualification.RequiredReadyEndFrame;
            string report = PortableRuntimeV2FrameWorkDiagnostics.LastReport;
            bool newReport = !string.IsNullOrEmpty(report) &&
                !string.Equals(report, matchedReplayProfileBefore, StringComparison.Ordinal);

            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
            {
                if (offset >= requiredEnd)
                    FailMatchedReplay("ProfilerRecorder remained active beyond exact READY-relative end boundary");
                return;
            }

            if (!newReport)
            {
                if (offset >= requiredEnd)
                    FailMatchedReplay("ProfilerRecorder report was missing or stale at the exact end boundary");
                return;
            }

            if (offset != requiredEnd)
            {
                FailMatchedReplay("ProfilerRecorder completed outside exact READY-relative end boundary; offset=" + offset);
                return;
            }

            Sample sample;
            string error;
            if (!TryParseSampleReport(
                    report,
                    "RMB-MATCHED-" + matchedReplayLabel,
                    out sample,
                    out error))
            {
                FailMatchedReplay("ProfilerRecorder report failed the existing metric gates: " + error);
                return;
            }

            Boundary endBoundary;
            RuntimeSnapshot endState;
            if (!TryCaptureMatchedReplayBoundary(
                    PortableRuntimeV2MatchedReplayQualification.RequiredReadyEndFrame,
                    matchedReplayMode == "Hybrid",
                    out endBoundary,
                    out endState,
                    out error))
            {
                FailMatchedReplay("end boundary capture failed: " + error);
                return;
            }

            sample.WorldTimeStartSeconds = matchedReplayStartBoundary.WorldTimeSeconds;
            sample.WorldTimeEndSeconds = endBoundary.WorldTimeSeconds;
            sample.RendererSignature = endBoundary.TargetRendererFingerprint;

            int targetCount = endState.TargetCount;
            int leaseCount = matchedReplayMode == "Hybrid" ? endState.TargetLeases : 0;
            int windowCount = matchedReplayMode == "Hybrid" ? endState.ActiveWindows : 0;
            matchedReplaySample = sample;

            if (!PortableRuntimeV2MatchedReplayQualification.TryCreateRunRecord(
                    matchedReplayId,
                    matchedReplayLabel,
                    matchedReplayMode,
                    sample,
                    matchedReplayStartBoundary,
                    endBoundary,
                    matchedReplayStockFingerprint,
                    matchedReplayActiveFingerprintStart,
                    endBoundary.TargetRendererFingerprint,
                    targetCount,
                    leaseCount,
                    windowCount,
                    out matchedReplayPendingRecord,
                    out error))
            {
                FailMatchedReplay("captured run record failed validation: " + error);
                return;
            }

            if (matchedReplayMode == "Hybrid")
            {
                matchedReplayRunStage = MatchedReplayRunStage.RestoreStock;
                matchedReplayDeadline = EditorApplication.timeSinceStartup + AbortRestoreTimeoutSeconds;
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                return;
            }

            StoreMatchedReplayRecordAndFinish();
        }

        private static bool TryCaptureMatchedReplayBoundary(
            int readyRelativeFrame,
            bool hybrid,
            out PortableRuntimeV2MatchedReplayQualification.Boundary boundary,
            out RuntimeSnapshot state,
            out string error)
        {
            boundary = null;
            state = null;
            error = null;
            if (readyRelativeFrame != PortableRuntimeV2MatchedReplayQualification.RequiredReadyStartFrame &&
                readyRelativeFrame != PortableRuntimeV2MatchedReplayQualification.RequiredReadyEndFrame)
            {
                error = "unsupported matched replay frame boundary";
                return false;
            }

            InvariantFingerprint invariant;
            if (!TryCaptureInvariant(out invariant, out error) ||
                !TryBuildRuntimeSnapshot(out state, out error) ||
                !IsExpectedState(state, hybrid))
            {
                if (string.IsNullOrEmpty(error))
                    error = "runtime ownership state does not match the required sample mode";
                return false;
            }

            DynamicRendererSnapshot dynamicSnapshot;
            if (!TryCaptureDynamicRendererSnapshot(out dynamicSnapshot, out error))
                return false;

            string actorFingerprint;
            string dynamicRendererFingerprint;
            if (!PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                    dynamicSnapshot,
                    out actorFingerprint,
                    out dynamicRendererFingerprint,
                    out error))
                return false;

            string targetRendererFingerprint;
            if (!PortableRuntimeV2MatchedReplayQualification.TryCaptureStableTargetRendererFingerprint(
                    out targetRendererFingerprint,
                    out error))
                return false;

            ulong worldTime;
            if (!TryReadWorldTimeSeconds(out worldTime, out error))
                return false;

            string environmentFingerprint;
            if (!TryBuildMatchedReplayEnvironmentFingerprint(
                    invariant.TargetConditions,
                    invariant.WorldCondition,
                    invariant.RenderSettings,
                    out environmentFingerprint,
                    out error))
                return false;

            int saveKey = SessionState.GetInt(
                global::CodexStartAndLoadLatestSave.SaveKeyPreferenceKey,
                -1);
            string saveIdentity;
            if (!TryBuildMatchedReplaySaveIdentity(
                    saveKey,
                    SessionState.GetString(
                        global::CodexStartAndLoadLatestSave.SaveNamePreferenceKey,
                        string.Empty),
                    SessionState.GetString(
                        global::CodexStartAndLoadLatestSave.CharacterPreferenceKey,
                        string.Empty),
                    out saveIdentity,
                    out error))
                return false;

            boundary = new PortableRuntimeV2MatchedReplayQualification.Boundary
            {
                ReadyRelativeFrame = readyRelativeFrame,
                ScenePath = invariant.ScenePath,
                SaveIdentity = saveIdentity,
                EnvironmentFingerprint = environmentFingerprint,
                CameraFingerprint = BuildMatchedReplayCameraFingerprint(invariant),
                ActorFingerprint = actorFingerprint,
                DynamicRendererFingerprint = dynamicRendererFingerprint,
                TargetRendererFingerprint = targetRendererFingerprint,
                WorldTimeSeconds = worldTime,
            };
            return true;
        }

        internal static bool TryBuildMatchedReplayEnvironmentFingerprint(
            string targetConditions,
            string worldCondition,
            string renderSettings,
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            const string transientTargetIdSuffix = "|targets=";
            if (string.IsNullOrEmpty(targetConditions) ||
                string.IsNullOrEmpty(worldCondition) ||
                string.IsNullOrEmpty(renderSettings))
            {
                error = "matched replay environment evidence is incomplete";
                return false;
            }

            int transientSuffix = targetConditions.IndexOf(
                transientTargetIdSuffix,
                StringComparison.Ordinal);
            if (transientSuffix <= 0)
            {
                error = "matched replay target conditions do not contain a separable transient identity suffix";
                return false;
            }

            string stableConditions = targetConditions.Substring(0, transientSuffix);
            fingerprint = HashMatchedReplayText(
                stableConditions + "|" + worldCondition + "|" + renderSettings);
            return true;
        }

        internal static bool TryBuildMatchedReplaySaveIdentity(
            int saveKey,
            string saveName,
            string characterName,
            out string identity,
            out string error)
        {
            identity = null;
            error = null;
            if (saveKey < 0 ||
                !string.Equals(saveName, MatchedReplayExpectedSaveName, StringComparison.Ordinal) ||
                !string.Equals(characterName, MatchedReplayExpectedCharacterName, StringComparison.Ordinal))
            {
                error = "qualified Solid-Wall save identity does not match the expected save key/name/character";
                return false;
            }

            identity = "key=" + saveKey.ToString(CultureInfo.InvariantCulture) +
                ";saveName=" + saveName + ";character=" + characterName;
            return true;
        }

        private static void TickMatchedReplayStockRestore()
        {
            RuntimeSnapshot snapshot;
            string error;
            if (TryBuildRuntimeSnapshot(out snapshot, out error) &&
                IsStockReady(snapshot) &&
                snapshot.TargetCount == RequiredTargetCount)
            {
                string stockFingerprint;
                if (PortableRuntimeV2MatchedReplayQualification.TryCaptureStableTargetRendererFingerprint(
                        out stockFingerprint,
                        out error) &&
                    string.Equals(
                        matchedReplayStockFingerprint,
                        stockFingerprint,
                        StringComparison.Ordinal))
                {
                    matchedReplayHybridRequested = false;
                        if (!string.IsNullOrEmpty(matchedReplayFailure))
                        {
                            FinishMatchedReplayFailure(
                                matchedReplayFailure,
                                true);
                            return;
                        }

                    StoreMatchedReplayRecordAndFinish();
                    return;
                }
            }

            if (EditorApplication.timeSinceStartup > matchedReplayDeadline)
                FinishMatchedReplayFailure(
                    "exact Stock restoration did not settle before the bounded timeout: " + (error ?? "signature mismatch"),
                    false);
        }

        private static void StoreMatchedReplayRecordAndFinish()
        {
            string error = null;
            if (matchedReplayPendingRecord == null ||
                !PortableRuntimeV2MatchedReplayQualification.TryStoreRun(
                    matchedReplayId,
                    matchedReplayPendingRecord,
                    out error))
            {
                FinishMatchedReplayFailure(
                    "validated run record could not be stored: " + (error ?? "record is missing"),
                    matchedReplayMode != "Hybrid" || !matchedReplayHybridRequested);
                return;
            }

            FinishMatchedReplaySuccess();
        }

        private static void FailMatchedReplay(string reason)
        {
            if (matchedReplayRunStage == MatchedReplayRunStage.RestoreStock)
            {
                if (string.IsNullOrEmpty(matchedReplayFailure))
                    matchedReplayFailure = reason ?? "unspecified matched replay failure";
                return;
            }

            matchedReplayFailure = reason ?? "unspecified matched replay failure";
            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                PortableRuntimeV2FrameWorkDiagnostics.Cancel("matched replay aborted: " + matchedReplayFailure);

            if (EditorApplication.isPlaying && Application.isPlaying &&
                matchedReplayMode == "Hybrid" && matchedReplayHybridRequested)
            {
                matchedReplayRunStage = MatchedReplayRunStage.RestoreStock;
                matchedReplayDeadline = EditorApplication.timeSinceStartup + AbortRestoreTimeoutSeconds;
                SessionState.SetString(
                    MatchedReplayResultKey,
                    "ABORTING; reason=" + matchedReplayFailure + "; waiting for exact Stock restoration");
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                return;
            }

            FinishMatchedReplayFailure(matchedReplayFailure, true);
        }

        private static void FinishMatchedReplaySuccess()
        {
            bool suppressionRestored = RestoreMatchedReplayAutomaticCaptureSuppression();
            string result = suppressionRestored
                ? "MATCHED_REPLAY_RUN=PASS; label=" + matchedReplayLabel +
                    "; mode=" + matchedReplayMode + "; replayId=" + matchedReplayId +
                    "; sample=180+600; boundaryOffsets=180/960; stockRestored=true; autoCaptureRestored=true"
                : "MATCHED_REPLAY_RUN=UNQUALIFIED; record stored but automatic capture suppression did not restore";
            SessionState.SetString(MatchedReplayResultKey, result);
            Debug.Log(suppressionRestored
                ? "[RMB matched replay] " + result
                : "[RMB matched replay] " + result);
            ClearMatchedReplayActiveState();
        }

        private static void FinishMatchedReplayFailure(string reason, bool stockRestored)
        {
            bool suppressionRestored = RestoreMatchedReplayAutomaticCaptureSuppression();
            string result = "MATCHED_REPLAY_RUN=UNQUALIFIED; label=" +
                (matchedReplayLabel ?? SessionState.GetString(MatchedReplayLabelKey, string.Empty)) +
                "; replayId=" + (matchedReplayId ?? SessionState.GetString(MatchedReplayIdKey, string.Empty)) +
                "; reason=" + (reason ?? matchedReplayFailure ?? "unspecified") +
                "; stockRestored=" + stockRestored +
                "; autoCaptureRestored=" + suppressionRestored;
            SessionState.SetString(MatchedReplayResultKey, result);
            Debug.LogWarning("[RMB matched replay] " + result);
            ClearMatchedReplayActiveState();
        }

        private static bool RestoreMatchedReplayAutomaticCaptureSuppression()
        {
            bool restored;
            if (ownsAutomaticCaptureSuppression)
            {
                restored = RestoreAutomaticCaptureSuppression();
            }
            else if (SessionState.GetBool(MatchedReplaySuppressionOwnedKey, false))
            {
                bool previous = SessionState.GetBool(MatchedReplaySuppressionPreviousKey, false);
                restored = RestoreAutomaticCaptureSuppressionValue(
                    true,
                    previous,
                    delegate(bool value)
                    {
                        PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed = value;
                    });
                restored = restored &&
                    PortableRuntimeV2FrameWorkDiagnostics.AutomaticCaptureSuppressed == previous;
            }
            else
            {
                restored = true;
            }

            SessionState.SetBool(MatchedReplaySuppressionOwnedKey, false);
            return restored;
        }

        private static void ClearMatchedReplayActiveState()
        {
            Application.logMessageReceived -= OnMatchedReplayLogMessage;
            SessionState.SetBool(MatchedReplayArmedKey, false);
            SessionState.SetBool(MatchedReplayStartedKey, false);
            SessionState.SetBool(MatchedReplaySuppressionOwnedKey, false);
            matchedReplayRunActive = false;
            matchedReplayRunStage = MatchedReplayRunStage.Idle;
            matchedReplayHybridRequested = false;
            matchedReplayReadyFrame = -1;
            matchedReplayLastObservedFrame = -1;
            matchedReplayBaselineInvariant = null;
            matchedReplayPendingRecord = null;
            matchedReplayStartBoundary = null;
            matchedReplaySample = null;
        }

        private static void OnMatchedReplayLogMessage(string condition, string stackTrace, LogType type)
        {
            if (!matchedReplayRunActive || type != LogType.Error && type != LogType.Exception)
                return;
            FailMatchedReplay(
                "new Unity Console " + type + " during bounded capture: " + condition);
        }

        private static void OnMatchedReplayPlayModeStateChanged(PlayModeStateChange state)
        {
            if ((state == PlayModeStateChange.ExitingPlayMode ||
                 state == PlayModeStateChange.EnteredEditMode) &&
                (matchedReplayRunActive || SessionState.GetBool(MatchedReplayArmedKey, false)))
            {
                AbortMatchedReplayForExit("Play Mode exited before the run completed");
            }
        }

        private static void OnMatchedReplayBeforeAssemblyReload()
        {
            if (matchedReplayRunActive || SessionState.GetBool(MatchedReplayStartedKey, false))
                AbortMatchedReplayForExit("Editor assembly reload invalidated the matched replay run");
        }

        private static void RecoverMatchedReplayAfterReload()
        {
            if (EditorApplication.isPlaying && Application.isPlaying)
            {
                if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                    PortableRuntimeV2FrameWorkDiagnostics.Cancel("matched replay invalidated by Editor assembly reload");
                if (PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled)
                    PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
            }

            bool suppressionRestored = RestoreMatchedReplayAutomaticCaptureSuppression();
            string result = "MATCHED_REPLAY_RUN=UNQUALIFIED; reason=Editor assembly reload invalidated live boundary state" +
                "; stockRestoreRequested=" +
                (!EditorApplication.isPlaying || !Application.isPlaying ||
                 !PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled) +
                "; autoCaptureRestored=" + suppressionRestored;
            SessionState.SetString(MatchedReplayResultKey, result);
            SessionState.SetBool(MatchedReplayArmedKey, false);
            SessionState.SetBool(MatchedReplayStartedKey, false);
            matchedReplayRunActive = false;
            Debug.LogWarning("[RMB matched replay] " + result);
        }

        private static void AbortMatchedReplayForExit(string reason)
        {
            if (PortableRuntimeV2FrameWorkDiagnostics.IsCapturing)
                PortableRuntimeV2FrameWorkDiagnostics.Cancel("matched replay aborted: " + reason);
            if (EditorApplication.isPlaying && Application.isPlaying &&
                matchedReplayMode == "Hybrid" && matchedReplayHybridRequested)
            {
                matchedReplayRunStage = MatchedReplayRunStage.RestoreStock;
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
            }
            FinishMatchedReplayFailure(reason, false);
        }

        private static string BuildMatchedReplayCameraFingerprint(InvariantFingerprint invariant)
        {
            StringBuilder value = new StringBuilder(256);
            AppendVector(value, invariant.PlayerPosition);
            AppendQuaternion(value, invariant.PlayerRotation);
            AppendVector(value, invariant.CameraPosition);
            AppendQuaternion(value, invariant.CameraRotation);
            value.Append(invariant.FieldOfView.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                .Append(invariant.CameraAspect.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                .Append(invariant.ScreenWidth.ToString(CultureInfo.InvariantCulture)).Append('x')
                .Append(invariant.ScreenHeight.ToString(CultureInfo.InvariantCulture));
            return HashMatchedReplayText(value.ToString());
        }

        private static void AppendVector(StringBuilder value, Vector3 vector)
        {
            value.Append(vector.x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(vector.y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(vector.z.ToString("R", CultureInfo.InvariantCulture)).Append('|');
        }

        private static void AppendQuaternion(StringBuilder value, Quaternion quaternion)
        {
            value.Append(quaternion.x.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(quaternion.y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(quaternion.z.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(quaternion.w.ToString("R", CultureInfo.InvariantCulture)).Append('|');
        }

        private static string HashMatchedReplayText(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                StringBuilder hash = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    hash.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return hash.ToString();
            }
        }
    }
}
#endif
