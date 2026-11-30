#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Exact cross-run boundary gate for an Editor-only matched replay.
    /// This is deliberately separate from the continuous A/B/A gate: live
    /// motion and WorldTime progression are allowed inside a run, but the
    /// corresponding start and end boundaries must match across all runs.
    /// A PASS here covers state/counter comparability only; visual review and
    /// full Stock restoration remain separate required acceptance gates.
    /// </summary>
    internal static partial class PortableRuntimeV2MatchedReplayQualification
    {
        internal const int RequiredReadyStartFrame = 180;
        internal const int RequiredReadyEndFrame = 960;
        internal const int RequiredWarmupFrames = 180;
        internal const int RequiredMeasuredFrames = 600;
        internal const string StableTargetRendererFingerprintSchema =
            "stable-target-content-v1";
        internal const string ResultSessionKeyPrefix =
            "PortableRuntimeV2.MatchedReplay.Record.";

        private static readonly Regex ReplayIdPattern = new Regex(
            "^[A-Za-z0-9_.-]{1,96}$",
            RegexOptions.CultureInvariant);
        private static readonly Regex StableTargetFingerprintPattern = new Regex(
            "^[0-9a-f]{64}$",
            RegexOptions.CultureInvariant);

        [Serializable]
        internal sealed class Boundary
        {
            public int ReadyRelativeFrame;
            public string ScenePath;
            public string SaveIdentity;
            public string EnvironmentFingerprint;
            public string CameraFingerprint;
            public string ActorFingerprint;
            public string DynamicRendererFingerprint;
            public string TargetRendererFingerprint;
            public ulong WorldTimeSeconds;
        }

        [Serializable]
        internal sealed class RunRecord
        {
            public string ReplayId;
            public string Label;
            public string Mode;
            public int WarmupFrames;
            public int MeasuredFrames;
            public int TargetCount;
            public int LeaseCount;
            public int WindowCount;
            public string TargetRendererFingerprintSchema;
            public string StockRendererFingerprint;
            public string ActiveTargetRendererFingerprintStart;
            public string ActiveTargetRendererFingerprintEnd;
            public string ProfilerReport;
            public Boundary Start;
            public Boundary End;
        }

        internal static bool TryCreateRunRecord(
            string replayId,
            string label,
            string mode,
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sample,
            Boundary start,
            Boundary end,
            string stockRendererFingerprint,
            string activeTargetRendererFingerprintStart,
            string activeTargetRendererFingerprintEnd,
            int targetCount,
            int leaseCount,
            int windowCount,
            out RunRecord record,
            out string error)
        {
            record = null;
            error = null;
            if (sample == null || start == null || end == null)
            {
                error = "matched replay capture sample or boundary is missing";
                return false;
            }

            if (sample.WorldTimeStartSeconds != start.WorldTimeSeconds ||
                sample.WorldTimeEndSeconds != end.WorldTimeSeconds)
            {
                error = "ProfilerRecorder sample WorldTime does not match its captured boundaries";
                return false;
            }

            if (!string.Equals(
                    start.TargetRendererFingerprint,
                    activeTargetRendererFingerprintStart,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    end.TargetRendererFingerprint,
                    activeTargetRendererFingerprintEnd,
                    StringComparison.Ordinal))
            {
                error = "captured target renderer fingerprints do not match the run boundary records";
                return false;
            }

            if (!string.Equals(
                    sample.RendererSignature,
                    activeTargetRendererFingerprintEnd,
                    StringComparison.Ordinal))
            {
                error = "ProfilerRecorder sample renderer signature does not match its end boundary";
                return false;
            }

            if (!IsStableTargetFingerprint(stockRendererFingerprint) ||
                !IsStableTargetFingerprint(activeTargetRendererFingerprintStart) ||
                !IsStableTargetFingerprint(activeTargetRendererFingerprintEnd))
            {
                error = "matched replay renderer identities must use stable SHA-256 content fingerprints";
                return false;
            }

            RunRecord candidate = new RunRecord
            {
                ReplayId = replayId,
                Label = label,
                Mode = mode,
                WarmupFrames = RequiredWarmupFrames,
                MeasuredFrames = RequiredMeasuredFrames,
                TargetCount = targetCount,
                LeaseCount = leaseCount,
                WindowCount = windowCount,
                TargetRendererFingerprintSchema = StableTargetRendererFingerprintSchema,
                StockRendererFingerprint = stockRendererFingerprint,
                ActiveTargetRendererFingerprintStart = activeTargetRendererFingerprintStart,
                ActiveTargetRendererFingerprintEnd = activeTargetRendererFingerprintEnd,
                ProfilerReport = sample.Report,
                Start = start,
                End = end,
            };

            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample parsedSample;
            if (!TryValidateRun(candidate, label, mode, out parsedSample, out error))
                return false;

            record = candidate;
            return true;
        }

        internal static bool TryCreateAndStoreRunRecord(
            string replayId,
            string label,
            string mode,
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sample,
            Boundary start,
            Boundary end,
            string stockRendererFingerprint,
            string activeTargetRendererFingerprintStart,
            string activeTargetRendererFingerprintEnd,
            int targetCount,
            int leaseCount,
            int windowCount,
            out string error)
        {
            RunRecord record;
            if (!TryCreateRunRecord(
                    replayId,
                    label,
                    mode,
                    sample,
                    start,
                    end,
                    stockRendererFingerprint,
                    activeTargetRendererFingerprintStart,
                    activeTargetRendererFingerprintEnd,
                    targetCount,
                    leaseCount,
                    windowCount,
                    out record,
                    out error))
                return false;

            return TryStoreRun(replayId, record, out error);
        }

        internal static bool TryCompare(
            RunRecord a0,
            RunRecord b1,
            RunRecord a1,
            out string report)
        {
            report = null;
            string error;
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sampleA0;
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sampleB1;
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sampleA1;

            if (!TryValidateRun(a0, "A0", "Stock", out sampleA0, out error) ||
                !TryValidateRun(b1, "B1", "Hybrid", out sampleB1, out error) ||
                !TryValidateRun(a1, "A1", "Stock", out sampleA1, out error))
            {
                report = "MATCHED_REPLAY_STATE=UNQUALIFIED; reason=" + error;
                return false;
            }

            if (!string.Equals(a0.ReplayId, b1.ReplayId, StringComparison.Ordinal) ||
                !string.Equals(a0.ReplayId, a1.ReplayId, StringComparison.Ordinal))
                return Fail("run records do not belong to the same replay id", out report);

            if (!PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSourcesMatch(
                    sampleA0, sampleB1) ||
                !PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSourcesMatch(
                    sampleA1, sampleB1))
                return Fail("ProfilerRecorder metric sources differ", out report);

            if (!PortableRuntimeV2UniversalRmbAbaCaptureController.CounterControlsMatch(
                    sampleA0, sampleA1))
                return Fail("A0/A1 Stock ProfilerRecorder controls do not match exactly", out report);

            if (!string.Equals(
                    a0.StockRendererFingerprint,
                    b1.StockRendererFingerprint,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    a1.StockRendererFingerprint,
                    b1.StockRendererFingerprint,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    a0.StockRendererFingerprint,
                    a1.StockRendererFingerprint,
                    StringComparison.Ordinal))
                return Fail("qualified Stock renderer identity differs between replay runs", out report);

            if (!string.Equals(
                    a0.ActiveTargetRendererFingerprintStart,
                    a0.ActiveTargetRendererFingerprintEnd,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    b1.ActiveTargetRendererFingerprintStart,
                    b1.ActiveTargetRendererFingerprintEnd,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    a1.ActiveTargetRendererFingerprintStart,
                    a1.ActiveTargetRendererFingerprintEnd,
                    StringComparison.Ordinal))
                return Fail("active RMB target renderer identity changed within a replay window", out report);

            if (!string.Equals(
                    a0.ActiveTargetRendererFingerprintStart,
                    a1.ActiveTargetRendererFingerprintStart,
                    StringComparison.Ordinal))
                return Fail("A0/A1 Stock target renderer state differs", out report);

            Boundary[] starts = { a0.Start, b1.Start, a1.Start };
            Boundary[] ends = { a0.End, b1.End, a1.End };
            if (!ActorMembershipStableWithinRuns(a0, b1, a1, out error) ||
                !CorrespondingBoundariesMatch(starts, "start", out error) ||
                !CorrespondingBoundariesMatch(ends, "end", out error))
                return Fail(error, out report);

            if (!string.Equals(
                    a0.Start.EnvironmentFingerprint,
                    a0.End.EnvironmentFingerprint,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    b1.Start.EnvironmentFingerprint,
                    b1.End.EnvironmentFingerprint,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    a1.Start.EnvironmentFingerprint,
                    a1.End.EnvironmentFingerprint,
                    StringComparison.Ordinal))
                return Fail("climate/season/render environment changed within a replay window", out report);

            if (a0.End.WorldTimeSeconds < a0.Start.WorldTimeSeconds ||
                b1.End.WorldTimeSeconds < b1.Start.WorldTimeSeconds ||
                a1.End.WorldTimeSeconds < a1.Start.WorldTimeSeconds)
                return Fail("WorldTime regressed within a replay window", out report);

            StringBuilder comparison = new StringBuilder(768);
            comparison.Append("MATCHED_REPLAY_STATE=PASS")
                .Append("; profilerSource=Frame Work ProfilerRecorder")
                .Append("; frameOffsets=start:").Append(RequiredReadyStartFrame)
                .Append(",end:").Append(RequiredReadyEndFrame)
                .Append("; warmup=").Append(RequiredWarmupFrames)
                .Append("; measured=").Append(RequiredMeasuredFrames)
                .Append("; actorStart=exact; actorEnd=exact")
                .Append("; dynamicRendererStart=exact; dynamicRendererEnd=exact")
                .Append("; worldTimeStart=exact; worldTimeEnd=exact")
                .Append("; stockRendererA0A1=exact")
                .Append("; stockCountersA0A1=exact")
                .Append("; withinWindowMotionAndWorldTimeProgression=allowed")
                .Append("; performanceDeltaConvention=(B1/A0-1)*100; negative=lower");

            string[] metricNames = { "drawcalls", "batches", "setpass", "triangles", "vertices" };
            for (int i = 0; i < metricNames.Length; i++)
            {
                if (!TryAppendMetricComparison(
                        comparison,
                        metricNames[i],
                        sampleA0,
                        sampleB1,
                        sampleA1,
                        out error))
                    return Fail(error, out report);
            }

            AppendTimingComparison(comparison, "frameMeanMs", sampleA0.FrameMean, sampleB1.FrameMean, sampleA1.FrameMean);
            AppendTimingComparison(comparison, "frameP95Ms", sampleA0.FrameP95, sampleB1.FrameP95, sampleA1.FrameP95);
            AppendTimingComparison(comparison, "frameMaxMs", sampleA0.FrameMax, sampleB1.FrameMax, sampleA1.FrameMax);
            comparison.Append("; visualAndFullRestorationGates=still-required");
            report = comparison.ToString();
            return true;
        }

        private static bool TryAppendMetricComparison(
            StringBuilder comparison,
            string metricName,
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample a0,
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample b1,
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample a1,
            out string error)
        {
            error = null;
            PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSummary metricA0;
            PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSummary metricB1;
            PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSummary metricA1;
            if (!a0.Metrics.TryGetValue(metricName, out metricA0) ||
                !b1.Metrics.TryGetValue(metricName, out metricB1) ||
                !a1.Metrics.TryGetValue(metricName, out metricA1) ||
                metricA0.Mean <= 0.0 || metricB1.Mean <= 0.0 || metricA1.Mean <= 0.0)
            {
                error = "matched replay comparison is missing a positive " + metricName + " mean";
                return false;
            }

            double percent = ((metricB1.Mean / metricA0.Mean) - 1.0) * 100.0;
            comparison.Append("; ").Append(metricName).Append("MeanA0B1A1=")
                .Append(FormatComparisonNumber(metricA0.Mean)).Append('/')
                .Append(FormatComparisonNumber(metricB1.Mean)).Append('/')
                .Append(FormatComparisonNumber(metricA1.Mean))
                .Append(';').Append(metricName).Append("HybridVsA0Pct=")
                .Append(FormatComparisonNumber(percent));
            return true;
        }

        private static void AppendTimingComparison(
            StringBuilder comparison,
            string metricName,
            double a0,
            double b1,
            double a1)
        {
            double percent = ((b1 / a0) - 1.0) * 100.0;
            comparison.Append("; ").Append(metricName).Append("A0B1A1=")
                .Append(FormatComparisonNumber(a0)).Append('/')
                .Append(FormatComparisonNumber(b1)).Append('/')
                .Append(FormatComparisonNumber(a1))
                .Append(';').Append(metricName).Append("HybridVsA0Pct=")
                .Append(FormatComparisonNumber(percent));
        }

        private static string FormatComparisonNumber(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        internal static bool TryStoreRun(
            string replayId,
            RunRecord record,
            out string error)
        {
            error = null;
            if (!IsValidReplayId(replayId))
            {
                error = "replay id must contain 1-96 ASCII letters, digits, dot, underscore, or hyphen";
                return false;
            }

            if (record == null ||
                !string.Equals(record.ReplayId, replayId, StringComparison.Ordinal))
            {
                error = "record replay id does not match the requested replay id";
                return false;
            }

            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample ignored;
            if (!TryValidateRun(record, record.Label, record.Mode, out ignored, out error))
                return false;

            string key = BuildSessionKey(replayId, record.Label);
            if (!string.IsNullOrEmpty(SessionState.GetString(key, string.Empty)))
            {
                error = "a record already exists for this replay id and label; refusing overwrite";
                return false;
            }

            string json = JsonUtility.ToJson(record);
            if (string.IsNullOrEmpty(json) || json == "{}")
            {
                error = "record serialization produced no data";
                return false;
            }

            SessionState.SetString(key, json);
            return true;
        }

        internal static bool TryCompareStoredRuns(string replayId, out string report)
        {
            report = null;
            if (!IsValidReplayId(replayId))
                return Fail("invalid replay id", out report);

            RunRecord a0;
            RunRecord b1;
            RunRecord a1;
            string error;
            if (!TryLoadRun(replayId, "A0", out a0, out error) ||
                !TryLoadRun(replayId, "B1", out b1, out error) ||
                !TryLoadRun(replayId, "A1", out a1, out error))
                return Fail(error, out report);

            return TryCompare(a0, b1, a1, out report);
        }

        internal static bool TryValidateRun(
            RunRecord run,
            string expectedLabel,
            string expectedMode,
            out PortableRuntimeV2UniversalRmbAbaCaptureController.Sample parsedSample,
            out string error)
        {
            parsedSample = null;
            error = null;
            if (run == null)
            {
                error = expectedLabel + " run record is missing";
                return false;
            }

            if (!IsValidReplayId(run.ReplayId) ||
                !string.Equals(run.Label, expectedLabel, StringComparison.Ordinal) ||
                !string.Equals(run.Mode, expectedMode, StringComparison.Ordinal) ||
                !string.Equals(
                    run.TargetRendererFingerprintSchema,
                    StableTargetRendererFingerprintSchema,
                    StringComparison.Ordinal))
            {
                error = expectedLabel + " label/mode/replay id or stable target fingerprint schema is invalid";
                return false;
            }

            int expectedTargets = PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount;
            int expectedLeases = expectedMode == "Hybrid"
                ? PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredHybridCount
                : 0;
            int expectedWindows = expectedMode == "Hybrid"
                ? PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredWindowCount
                : 0;
            if (run.TargetCount != expectedTargets ||
                run.LeaseCount != expectedLeases ||
                run.WindowCount != expectedWindows)
            {
                error = expectedLabel + " target/lease/window counts do not match the qualified state";
                return false;
            }

            if (run.WarmupFrames != RequiredWarmupFrames ||
                run.MeasuredFrames != RequiredMeasuredFrames)
            {
                error = expectedLabel + " did not use the required 180+600 ProfilerRecorder window";
                return false;
            }

            if (run.Start == null || run.End == null ||
                run.Start.ReadyRelativeFrame != RequiredReadyStartFrame ||
                run.End.ReadyRelativeFrame != RequiredReadyEndFrame)
            {
                error = expectedLabel + " did not capture at the exact READY-relative frame boundaries";
                return false;
            }

            if (string.IsNullOrEmpty(run.StockRendererFingerprint) ||
                string.IsNullOrEmpty(run.ActiveTargetRendererFingerprintStart) ||
                string.IsNullOrEmpty(run.ActiveTargetRendererFingerprintEnd))
            {
                error = expectedLabel + " renderer identity evidence is missing";
                return false;
            }

            if (!IsStableTargetFingerprint(run.StockRendererFingerprint) ||
                !IsStableTargetFingerprint(run.ActiveTargetRendererFingerprintStart) ||
                !IsStableTargetFingerprint(run.ActiveTargetRendererFingerprintEnd))
            {
                error = expectedLabel + " stable target renderer SHA-256 fingerprint is malformed";
                return false;
            }

            if (!BoundaryHasRequiredFingerprints(run.Start) ||
                !BoundaryHasRequiredFingerprints(run.End))
            {
                error = expectedLabel + " scene/actor/renderer/WorldTime boundary evidence is incomplete";
                return false;
            }

            if (!string.Equals(
                    run.Start.TargetRendererFingerprint,
                    run.ActiveTargetRendererFingerprintStart,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    run.End.TargetRendererFingerprint,
                    run.ActiveTargetRendererFingerprintEnd,
                    StringComparison.Ordinal))
            {
                error = expectedLabel + " target renderer fingerprints do not match their exact frame boundaries";
                return false;
            }

            if (expectedMode == "Stock" &&
                (!string.Equals(
                    run.StockRendererFingerprint,
                    run.ActiveTargetRendererFingerprintStart,
                    StringComparison.Ordinal) ||
                 !string.Equals(
                    run.StockRendererFingerprint,
                    run.ActiveTargetRendererFingerprintEnd,
                    StringComparison.Ordinal)))
            {
                error = expectedLabel + " active target renderer fingerprint does not match its exact Stock baseline";
                return false;
            }

            string expectedCaptureReason = "RMB-MATCHED-" + expectedLabel;
            return PortableRuntimeV2UniversalRmbAbaCaptureController.TryParseSampleReport(
                run.ProfilerReport,
                expectedCaptureReason,
                out parsedSample,
                out error);
        }

        private static bool CorrespondingBoundariesMatch(
            Boundary[] boundaries,
            string label,
            out string error)
        {
            error = null;
            if (boundaries == null || boundaries.Length != 3 || boundaries[0] == null)
            {
                error = label + " boundary set is incomplete";
                return false;
            }

            Boundary expected = boundaries[0];
            for (int i = 1; i < boundaries.Length; i++)
            {
                Boundary current = boundaries[i];
                if (current == null)
                {
                    error = label + " boundary is missing";
                    return false;
                }

                if (!string.Equals(expected.ScenePath, current.ScenePath, StringComparison.Ordinal) ||
                    !string.Equals(expected.SaveIdentity, current.SaveIdentity, StringComparison.Ordinal) ||
                    !string.Equals(expected.EnvironmentFingerprint, current.EnvironmentFingerprint, StringComparison.Ordinal) ||
                    !string.Equals(expected.CameraFingerprint, current.CameraFingerprint, StringComparison.Ordinal))
                {
                    error = label + " scene/save/environment/camera fingerprint mismatch";
                    return false;
                }

                if (!string.Equals(expected.ActorFingerprint, current.ActorFingerprint, StringComparison.Ordinal))
                {
                    error = label + " actor fingerprint mismatch";
                    return false;
                }

                if (!string.Equals(
                        expected.DynamicRendererFingerprint,
                        current.DynamicRendererFingerprint,
                        StringComparison.Ordinal))
                {
                    error = label + " dynamic renderer fingerprint mismatch";
                    return false;
                }

                if (expected.WorldTimeSeconds != current.WorldTimeSeconds)
                {
                    error = label + " exact WorldTime fingerprint mismatch";
                    return false;
                }

                if (expected.ReadyRelativeFrame != current.ReadyRelativeFrame)
                {
                    error = label + " simulation-frame boundary mismatch";
                    return false;
                }
            }

            return true;
        }

        private static bool BoundaryHasRequiredFingerprints(Boundary boundary)
        {
            return boundary != null &&
                !string.IsNullOrEmpty(boundary.ScenePath) &&
                !string.IsNullOrEmpty(boundary.SaveIdentity) &&
                !string.IsNullOrEmpty(boundary.EnvironmentFingerprint) &&
                !string.IsNullOrEmpty(boundary.CameraFingerprint) &&
                !string.IsNullOrEmpty(boundary.ActorFingerprint) &&
                !string.IsNullOrEmpty(boundary.DynamicRendererFingerprint) &&
                IsStableTargetFingerprint(boundary.TargetRendererFingerprint);
        }

        private static bool TryLoadRun(
            string replayId,
            string label,
            out RunRecord record,
            out string error)
        {
            record = null;
            error = null;
            string json = SessionState.GetString(BuildSessionKey(replayId, label), string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                error = "stored " + label + " matched-replay record is missing";
                return false;
            }

            try
            {
                record = JsonUtility.FromJson<RunRecord>(json);
            }
            catch (Exception exception)
            {
                error = "stored " + label + " record could not be read: " +
                    exception.GetType().Name;
                return false;
            }

            if (record == null ||
                !string.Equals(record.ReplayId, replayId, StringComparison.Ordinal))
            {
                error = "stored " + label + " record has a mismatched replay id";
                return false;
            }

            return true;
        }

        private static bool IsValidReplayId(string replayId)
        {
            return !string.IsNullOrEmpty(replayId) && ReplayIdPattern.IsMatch(replayId);
        }

        private static bool IsStableTargetFingerprint(string fingerprint)
        {
            return !string.IsNullOrEmpty(fingerprint) &&
                StableTargetFingerprintPattern.IsMatch(fingerprint);
        }

        private static string BuildSessionKey(string replayId, string label)
        {
            return ResultSessionKeyPrefix + replayId + "." + label;
        }

        private static bool Fail(string reason, out string report)
        {
            report = "MATCHED_REPLAY_STATE=UNQUALIFIED; reason=" + reason;
            return false;
        }
    

private static bool ActorMembershipStableWithinRuns(
            RunRecord a0,
            RunRecord b1,
            RunRecord a1,
            out string error)
        {
            error = null;
            if (!string.Equals(a0.Start.ActorFingerprint, a0.End.ActorFingerprint, StringComparison.Ordinal) ||
                !string.Equals(b1.Start.ActorFingerprint, b1.End.ActorFingerprint, StringComparison.Ordinal) ||
                !string.Equals(a1.Start.ActorFingerprint, a1.End.ActorFingerprint, StringComparison.Ordinal))
            {
                error = "actor identity set changed within a replay window";
                return false;
            }

            return true;
        }
}
}
#endif
