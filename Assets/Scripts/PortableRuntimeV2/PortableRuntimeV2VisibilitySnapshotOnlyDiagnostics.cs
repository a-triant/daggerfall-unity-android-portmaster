using System;
using System.Globalization;
using System.Text;
using DaggerfallWorkshop;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded registration-event history used only by Editor diagnostics and
    /// the snapshot-only diagnostic Android payload. Production builds do not
    /// call this recorder.
    /// </summary>
    internal static class PortableRuntimeV2ExteriorTierRegistrationTrace
    {
        private const int MaximumEvents = 2048;
        private const int MaximumEventsPerTargetRow = 20;

        private struct TraceEntry
        {
            public int TargetInstanceId;
            public int Frame;
            public float Realtime;
            public string EventName;
            public PortableRuntimeV2ExteriorTierRegistrationDiagnosticState RegistrationState;
            public int Requests;
            public int ManagerAttempts;
            public bool TargetEnabled;
            public bool GameObjectActive;
            public bool CoroutinePending;
        }

        private static readonly TraceEntry[] entries = new TraceEntry[MaximumEvents];
        private static int nextWriteIndex;
        private static int retainedCount;
        private static int overwrittenCount;

        internal static void Record(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            string eventName,
            bool coroutinePending = false)
        {
            if (target == null || string.IsNullOrEmpty(eventName))
                return;

            TraceEntry entry = new TraceEntry();
            entry.TargetInstanceId = target.GetInstanceID();
            entry.Frame = Time.frameCount;
            entry.Realtime = Time.realtimeSinceStartup;
            entry.EventName = eventName;
            entry.RegistrationState = target.TierRegistrationStateForDiagnostics;
            entry.Requests = target.TierRegistrationRequestCountForDiagnostics;
            entry.ManagerAttempts = target.TierManagerRegistrationAttemptCountForDiagnostics;
            entry.TargetEnabled = target.enabled;
            entry.GameObjectActive = target.gameObject.activeInHierarchy;
            entry.CoroutinePending = coroutinePending;
            entries[nextWriteIndex] = entry;

            nextWriteIndex++;
            if (nextWriteIndex == MaximumEvents)
                nextWriteIndex = 0;

            if (retainedCount < MaximumEvents)
                retainedCount++;
            else
                overwrittenCount++;
        }

        internal static void AppendTargetHistory(StringBuilder row, int targetInstanceId)
        {
            if (row == null)
                return;

            int oldestIndex = nextWriteIndex - retainedCount;
            if (oldestIndex < 0)
                oldestIndex += MaximumEvents;

            int targetEventCount = 0;
            for (int i = 0; i < retainedCount; i++)
            {
                int index = (oldestIndex + i) % MaximumEvents;
                if (entries[index].TargetInstanceId == targetInstanceId)
                    targetEventCount++;
            }

            int skipCount = Math.Max(0, targetEventCount - MaximumEventsPerTargetRow);
            int seenCount = 0;
            int appendedCount = 0;
            row.Append(" tierTrace=\"");
            for (int i = 0; i < retainedCount; i++)
            {
                int index = (oldestIndex + i) % MaximumEvents;
                TraceEntry entry = entries[index];
                if (entry.TargetInstanceId != targetInstanceId)
                    continue;
                if (seenCount++ < skipCount)
                    continue;

                if (appendedCount++ > 0)
                    row.Append('|');
                row.Append(entry.EventName)
                    .Append('@')
                    .Append(entry.Frame)
                    .Append('/')
                    .Append(entry.Realtime.ToString("F3", CultureInfo.InvariantCulture))
                    .Append(':')
                    .Append(entry.RegistrationState)
                    .Append(':')
                    .Append(entry.TargetEnabled ? '1' : '0')
                    .Append(entry.GameObjectActive ? '1' : '0')
                    .Append(entry.CoroutinePending ? '1' : '0')
                    .Append(':')
                    .Append(entry.Requests)
                    .Append('/')
                    .Append(entry.ManagerAttempts);
            }

            row.Append("\" tierTraceEvents=")
                .Append(targetEventCount);
            if (skipCount > 0)
                row.Append(" tierTraceEarlierOmitted=").Append(skipCount);
        }

        internal static void LogSummary()
        {
            Debug.Log(
                "visibility.tierRegistrationTrace retainedEvents=" + retainedCount +
                " overwrittenEvents=" + overwrittenCount +
                " capacity=" + MaximumEvents);
        }
    }
}

#if PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Release-equivalent, one-shot visibility diagnostics. This controller is
    /// compiled only for the snapshot-only candidate and has no frame-profile
    /// or input path.
    /// </summary>
    internal sealed class PortableRuntimeV2VisibilitySnapshotOnlyDiagnosticsOwner : MonoBehaviour
    {
        private const float AutoArmStationarySeconds = 8.0f;
        private const float StationaryDistanceSquared = 0.0001f;
        private const string SnapshotLabel = "auto-stationary-exterior";
        private const string OwnerObjectName = "PortableRuntimeV2.VisibilitySnapshotOnlyDiagnostics";

        private static readonly int[] PostSnapshotFrameTargets = { 1, 2, 5, 15 };
        private static PortableRuntimeV2VisibilitySnapshotOnlyDiagnosticsOwner owner;

        private Vector3 lastObservedPosition;
        private int lastObservedMapPixelX;
        private int lastObservedMapPixelY;
        private bool hasObservedPosition;
        private bool exteriorEligibilityReceiptEmitted;
        private bool stationaryTimerReceiptEmitted;
        private bool stationaryTimerRunning;
        private bool snapshotAttempted;
        private bool rearmEligibilityReceiptEmitted;
        private float stationarySeconds;
        private int snapshotEndFrame;
        private int postSnapshotFrameMask;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (owner != null)
                return;

            GameObject ownerObject = new GameObject(OwnerObjectName);
            ownerObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(ownerObject);
            owner = ownerObject.AddComponent<PortableRuntimeV2VisibilitySnapshotOnlyDiagnosticsOwner>();
            EmitBoundary(
                "controller-installed",
                false,
                0,
                0,
                false,
                false,
                "owner=" + OwnerObjectName);
        }

        private void Update()
        {
            if (snapshotAttempted)
            {
                AdvancePostSnapshotReceipts(
                    true,
                    lastObservedMapPixelX,
                    lastObservedMapPixelY,
                    true,
                    true);
                return;
            }

            Vector3 position;
            int mapPixelX;
            int mapPixelY;
            bool settled;
            bool exterior;
            bool stateAvailable = PortableRuntimeV2SourceTimingQualification.TryGetState(
                out position,
                out mapPixelX,
                out mapPixelY,
                out settled,
                out exterior);

            if (!stateAvailable)
            {
                stationarySeconds = 0.0f;
                stationaryTimerRunning = false;
                hasObservedPosition = false;
                return;
            }

            bool exteriorEligible = settled && exterior;
            if (exteriorEligible && !exteriorEligibilityReceiptEmitted)
            {
                exteriorEligibilityReceiptEmitted = true;
                EmitBoundary(
                    "exterior-eligibility-entered",
                    true,
                    mapPixelX,
                    mapPixelY,
                    exterior,
                    settled,
                    "ready=true");
            }

            bool stationary = hasObservedPosition &&
                (position - lastObservedPosition).sqrMagnitude <= StationaryDistanceSquared &&
                mapPixelX == lastObservedMapPixelX &&
                mapPixelY == lastObservedMapPixelY;

            if (stationary && exteriorEligible)
            {
                if (!stationaryTimerRunning)
                {
                    stationaryTimerRunning = true;
                    stationarySeconds = 0.0f;
                    if (!stationaryTimerReceiptEmitted)
                    {
                        stationaryTimerReceiptEmitted = true;
                        EmitBoundary(
                            "stationary-timer-started",
                            true,
                            mapPixelX,
                            mapPixelY,
                            exterior,
                            settled,
                            "stationarySeconds=0.000 thresholdSeconds=" +
                            AutoArmStationarySeconds.ToString("F3", CultureInfo.InvariantCulture));
                    }
                }

                stationarySeconds += Time.unscaledDeltaTime;
            }
            else
            {
                stationarySeconds = 0.0f;
                stationaryTimerRunning = false;
            }

            lastObservedPosition = position;
            lastObservedMapPixelX = mapPixelX;
            lastObservedMapPixelY = mapPixelY;
            hasObservedPosition = true;

            if (!stationary || !exteriorEligible ||
                stationarySeconds < AutoArmStationarySeconds)
            {
                return;
            }

            snapshotAttempted = true;
            EmitBoundary(
                "stationary-threshold-reached",
                true,
                mapPixelX,
                mapPixelY,
                exterior,
                settled,
                "stationarySeconds=" + stationarySeconds.ToString("F3", CultureInfo.InvariantCulture) +
                " thresholdSeconds=" + AutoArmStationarySeconds.ToString("F3", CultureInfo.InvariantCulture));

            CaptureVisibilitySnapshot(
                mapPixelX,
                mapPixelY,
                settled,
                exterior);
        }

        private void CaptureVisibilitySnapshot(
            int mapPixelX,
            int mapPixelY,
            bool settled,
            bool exterior)
        {
            EmitBoundary(
                "snapshot-BEGIN",
                true,
                mapPixelX,
                mapPixelY,
                exterior,
                settled,
                "label=" + SnapshotLabel);

            string exceptionType = "none";
            try
            {
                PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(SnapshotLabel);
            }
            catch (Exception exception)
            {
                exceptionType = exception.GetType().Name;
            }
            finally
            {
                snapshotEndFrame = Time.frameCount;
                postSnapshotFrameMask = 0;
                PortableRuntimeV2ExteriorTierRegistrationTrace.LogSummary();
                EmitBoundary(
                    "snapshot-END",
                    true,
                    mapPixelX,
                    mapPixelY,
                    exterior,
                    settled,
                    "label=" + SnapshotLabel +
                    " exception=" + exceptionType +
                    " snapshotEndFrame=" + snapshotEndFrame);
            }
        }

        private void AdvancePostSnapshotReceipts(
            bool stateAvailable,
            int mapPixelX,
            int mapPixelY,
            bool settled,
            bool exterior)
        {
            int framesSinceSnapshot;
            unchecked
            {
                framesSinceSnapshot = Time.frameCount - snapshotEndFrame;
            }

            for (int i = 0; i < PostSnapshotFrameTargets.Length; i++)
            {
                int targetFrame = PostSnapshotFrameTargets[i];
                int markerBit = 1 << i;
                if (framesSinceSnapshot < targetFrame || (postSnapshotFrameMask & markerBit) != 0)
                    continue;

                postSnapshotFrameMask |= markerBit;
                EmitBoundary(
                    "post-snapshot-frame-plus-" + targetFrame + "-reached",
                    stateAvailable,
                    mapPixelX,
                    mapPixelY,
                    exterior,
                    settled,
                    "snapshotEndFrame=" + snapshotEndFrame +
                    " framesAfterSnapshot=" + framesSinceSnapshot +
                    " stateSource=last-known-snapshot-state");
            }

            if ((postSnapshotFrameMask & (1 << (PostSnapshotFrameTargets.Length - 1))) == 0 ||
                rearmEligibilityReceiptEmitted)
            {
                return;
            }

            rearmEligibilityReceiptEmitted = true;
            EmitBoundary(
                "re-arm-eligibility-reached",
                stateAvailable,
                mapPixelX,
                mapPixelY,
                exterior,
                settled,
                "snapshotBudget=one-per-process exhausted=true nextArm=next-process" +
                " stateSource=last-known-snapshot-state");

            // The §57 candidate is intentionally a single census per process.
            // Stop this owner after the bounded post-snapshot observation window.
            enabled = false;
        }

        private static void EmitBoundary(
            string eventName,
            bool stateAvailable,
            int mapPixelX,
            int mapPixelY,
            bool exterior,
            bool settled,
            string details)
        {
            string map = stateAvailable
                ? mapPixelX + "," + mapPixelY
                : "UNAVAILABLE";
            string exteriorValue = stateAvailable ? exterior.ToString() : "UNAVAILABLE";
            string settledValue = stateAvailable ? settled.ToString() : "UNAVAILABLE";
            Debug.Log(
                "visibility.snapshotOnly.boundary event=" + eventName +
                " frame=" + Time.frameCount +
                " realtime=" + Time.realtimeSinceStartup.ToString("F3", CultureInfo.InvariantCulture) +
                " mapPixel=" + map +
                " exterior=" + exteriorValue +
                " settled=" + settledValue +
                " " + details);

#if PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            if (eventName == "snapshot-END" &&
                SceneManager.GetActiveScene().name == "DaggerfallUnityGame")
            {
                bool captureCompleted = stateAvailable && exterior && settled &&
                    details != null && details.Contains("exception=none");
                DaggerfallWorkshop.PortableRuntimeV2ArrayFreezeOneShotSnapshot.EmitSnapshotOnce(
                    "visibility.snapshotOnly.snapshot-END",
                    captureCompleted ? "boundary-complete" : "boundary-state-incomplete",
                    captureCompleted ? "none" : "visibility-boundary-or-capture-incomplete");
            }
#endif
        }
    }

}
#endif
