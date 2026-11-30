#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Game;
using UnityEngine;
using Wenzil.Console;
using Debug = UnityEngine.Debug;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// On-device ASTC texture cooker. Decodes Arena2 textures on the main
    /// thread, batches raw RGBA+mips to the native dfu-astc-cook helper, then
    /// appends the returned ASTC payloads to the packed texture cache.
    ///
    /// The cooker is deliberately independent from the Array/FAR job engine:
    /// it only produces the texture generation and the dependency record.
    /// Array/FAR recording and prepared-set promotion are the next wiring step.
    /// </summary>
    public sealed class PortableRuntimeV2TextureCookJob : MonoBehaviour
    {
        public const string HelperVariable = "DFU_ASTC_COOK_HELPER";
        public const string PluginVariable = "DFU_ASTC_PLUGIN";
        public const string ScopeVariable = "DFU_TEXTURE_COOK_SCOPE";
        const int BatchTextures = 32;
        const double HelperStallSeconds = 180.0;

        public struct Status
        {
            public bool IsRunning;
            public bool IsPaused;
            public bool CancelRequested;
            public string Operation;
            public string Stage;
            public string CurrentResource;
            public string Outcome;
            public string Details;
            public string Preset;
            public string Block;
            public string Scope;
            public string Generation;
            public int Completed;
            public int Total;
            public int Succeeded;
            public int Skipped;
            public int Failed;
            public long Bytes;
            public double ElapsedSeconds;
            /// <summary>
            /// Explicit machine verdict for operations that have one: "PASS"
            /// or "FAIL" for Verify, "RELOADED" for Reload. Empty otherwise.
            /// The UI never has to infer a result from a stage name.
            /// </summary>
            public string Verdict;
            /// <summary>One-line receipt describing what the verdict covers.</summary>
            public string Receipt;

            public float Progress
            {
                get { return Total <= 0 ? 0f : Mathf.Clamp01(Completed / (float)Total); }
            }
        }

        sealed class TextureItem
        {
            public int Archive;
            public int Record;
            public int Frame;
            public int Width;
            public int Height;
        }

        sealed class DecodedTexture
        {
            public uint Key;
            public int Width;
            public int Height;
            public int Mips;
            public byte Format;
            public ulong SourceHash;
            public byte[][] MipBytes;
        }

        static readonly object Gate = new object();
        static PortableRuntimeV2TextureCookJob runner;
        static bool busy;
        static bool pauseRequested;
        static bool cancelRequested;
        static bool prepareAllRunning;
        static bool prepareAllResultAcknowledged;
        static string prepareAllStage = "idle";
        static string prepareAllOutcome = "idle";
        static string prepareAllDetails = string.Empty;
        static string prepareAllRan = string.Empty;
        static readonly Queue<string> Journal = new Queue<string>();
        static int journalVersion;
        static int journalDropped;
        const int MaximumJournalLines = 160;
        static Process activeProcess;
        static PortableRuntimeV2TexturePackStore.Builder activeBuilder;
        static IntPtr[] activeAstcContexts;
        static int activeAstcWorkerCount;
        static long astcEncodeTicks;
        static long astcDecodeTicks;
        static int astcTexturesEncoded;

        [DllImport("dfuastc", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr dfu_astc_create(int block, int preset);

        [DllImport("dfuastc", CallingConvention = CallingConvention.Cdecl)]
        static extern int dfu_astc_encode(IntPtr context, [In] byte[] rgba,
            int width, int height, [Out] byte[] output, int outputCapacity, out int outputLength);

        [DllImport("dfuastc", CallingConvention = CallingConvention.Cdecl)]
        static extern void dfu_astc_destroy(IntPtr context);
        static string lastPreset = "medium";
        static string lastBlock = "8x8";
        static string lastScope = "all";
        static string statusOperation = "idle";
        static string statusStage = "idle";
        static string statusResource = string.Empty;
        static string statusOutcome = "idle";
        static string statusDetails = string.Empty;
        static string statusPreset = "medium";
        static string statusBlock = "8x8";
        static string statusScope = "all";
        static string statusGeneration = string.Empty;
        static string statusVerdict = string.Empty;
        static string statusReceipt = string.Empty;
        static int completedItems;
        static int totalItems;
        static int succeededItems;
        static int skippedItems;
        static int failedItems;
        static long cacheBytes;
        static double jobStartedAt;
        static double journalEpoch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            ReconcileStaleDownstreamToggles();
            EnsureRunner();
            try
            {
                ConsoleCommandsDatabase.RegisterCommand(
                    "prv2tex",
                    "On-device ASTC texture pack cooker",
                    "prepare [fast|medium] [6x6|8x8] [all|city|dungeon] | verify | reload | status | cancel | pause | resume",
                    ExecuteCommand);
                Debug.Log("[PRV2 TEXTURE] ready; command: prv2tex prepare [fast|medium] [6x6|8x8] [all|city|dungeon]");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PRV2 TEXTURE] command registration unavailable: " + ex.GetType().Name + ":" + ex.Message);
            }
            string autoStart = Environment.GetEnvironmentVariable("DFU_TEXTURE_COOK_AUTOSTART");
            if (!string.IsNullOrEmpty(autoStart))
                runner.StartCoroutine(runner.AutoStart(autoStart));
        }

        IEnumerator AutoStart(string scope)
        {
            while (DaggerfallUnity.Instance == null || string.IsNullOrEmpty(DaggerfallUnity.Instance.Arena2Path))
                yield return null;
            yield return null;
            string preset = Environment.GetEnvironmentVariable("DFU_TEXTURE_COOK_PRESET");
            string block = Environment.GetEnvironmentVariable("DFU_TEXTURE_COOK_BLOCK");
            string error;
            if (!TryStart("prepare", string.IsNullOrEmpty(preset) ? "medium" : preset,
                string.IsNullOrEmpty(block) ? "8x8" : block, scope, true, out error))
                Debug.LogWarning("[PRV2 TEXTURE] autostart rejected: " + error);
            else
                Debug.Log("[PRV2 TEXTURE] autostart scope=" + scope);
        }

        /// <summary>
        /// Fail closed at startup: a downstream switch left ON against a cache
        /// that was not built from the current textures returns to stock.
        /// </summary>
        static void ReconcileStaleDownstreamToggles()
        {
            try
            {
                if (PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled &&
                    !PortableRuntimeV2RuntimeCookerPoc.TryGateArrayEnable(out string arrayReason))
                {
                    string saveError;
                    PortableRuntimeV2DeviceOptimizationSettings.TrySetCombinedModelsArrayEnabled(false, out saveError);
                    Debug.LogWarning("[PRV2 SETTINGS] Array returned to stock: " + arrayReason);
                }
                if (PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled &&
                    !PortableRuntimeV2RuntimeCookerPoc.TryGateFarEnable(out string farReason))
                {
                    string saveError;
                    PortableRuntimeV2DeviceOptimizationSettings.TrySetRmbFarLodEnabled(false, out saveError);
                    Debug.LogWarning("[PRV2 SETTINGS] FAR returned to stock: " + farReason);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PRV2 SETTINGS] downstream reconcile skipped: " +
                    ex.GetType().Name + ":" + ex.Message);
            }
        }

        static void EnsureRunner()
        {
            if (runner != null)
                return;
            GameObject host = new GameObject("PortableRuntimeV2TextureCookJob");
            DontDestroyOnLoad(host);
            runner = host.AddComponent<PortableRuntimeV2TextureCookJob>();
        }

        public static Status GetStatus()
        {
            lock (Gate)
            {
                return new Status
                {
                    IsRunning = busy,
                    // A pause is only resumable while it is the run's final
                    // state; a cancel or a later start clears it.
                    IsPaused = !busy && pauseRequested && statusOutcome == "paused",
                    CancelRequested = cancelRequested,
                    Operation = statusOperation,
                    Stage = statusStage,
                    CurrentResource = statusResource,
                    Outcome = statusOutcome,
                    Details = statusDetails,
                    Preset = statusPreset,
                    Block = statusBlock,
                    Scope = statusScope,
                    Generation = statusGeneration,
                    Completed = completedItems,
                    Total = totalItems,
                    Succeeded = succeededItems,
                    Skipped = skippedItems,
                    Failed = failedItems,
                    Bytes = cacheBytes,
                    ElapsedSeconds = busy ? (Time.realtimeSinceStartupAsDouble - jobStartedAt) : 0d,
                    Verdict = statusVerdict,
                    Receipt = statusReceipt,
                };
            }
        }

        public static bool IsPreparingAll
        {
            get { return prepareAllRunning; }
        }

        /// <summary>
        /// True when a paused cook can be resumed from its staged staging
        /// records. The UI surfaces this instead of silently restarting.
        /// </summary>
        public static bool CanResume
        {
            get { lock (Gate) { return !busy && pauseRequested && !cancelRequested && statusOutcome == "paused"; } }
        }

        public struct PrepareAllStatus
        {
            public bool IsRunning;
            public string Stage;
            public string Outcome;
            public string Details;
            /// <summary>Stages this transaction actually ran, in order.</summary>
            public string Ran;
        }

        public static PrepareAllStatus GetPrepareAllStatus()
        {
            lock (Gate)
            {
                return new PrepareAllStatus
                {
                    IsRunning = prepareAllRunning,
                    Stage = prepareAllStage,
                    Outcome = prepareAllOutcome,
                    Details = prepareAllDetails,
                    Ran = prepareAllRan,
                };
            }
        }

        public static string GetJournal(out int version, out int dropped)
        {
            lock (Gate)
            {
                version = journalVersion;
                dropped = journalDropped;
                return string.Join("\n", Journal.ToArray());
            }
        }

        public static PortableRuntimeV2RuntimeCookerPoc.JobStatus GetUiJobStatus()
        {
            Status status = GetStatus();
            PrepareAllStatus all = GetPrepareAllStatus();
            if (all.IsRunning && (all.Stage == "array" || all.Stage == "far"))
            {
                // The transaction is inside the Array or FAR stage: follow that
                // job's own counters instead of the finished texture stage.
                PortableRuntimeV2RuntimeCookerPoc.JobStatus stage =
                    PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                stage.IsPrepareAll = true;
                return stage;
            }
            if (!all.IsRunning && !prepareAllResultAcknowledged &&
                !string.IsNullOrEmpty(all.Outcome) && all.Outcome != "running")
            {
                // Keep the transaction's own result, but carry the coordinator's
                // real counters so a cancelled plan does not show 0/0.
                PortableRuntimeV2RuntimeCookerPoc.JobStatus result =
                    PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                result.IsPrepareAll = true;
                result.Kind = "prepare all";
                result.Operation = all.Outcome;
                result.CurrentStage = string.Equals(all.Outcome, "cancelled", StringComparison.Ordinal)
                    ? "safe checkpoint"
                    : all.Stage;
                result.Outcome = all.Outcome;
                result.Details = all.Details;
                // The transaction is finished; a leftover coordinator cancel flag
                // must not make the finished page read "cancelling at safe checkpoint".
                result.CancelRequested = false;
                result.PauseRequested = false;
                return result;
            }
            return new PortableRuntimeV2RuntimeCookerPoc.JobStatus
            {
                IsRunning = status.IsRunning || all.IsRunning,
                IsPaused = status.IsPaused,
                IsPrepareAll = all.IsRunning,
                PauseRequested = pauseRequested,
                CancelRequested = cancelRequested,
                Kind = "texture",
                Operation = status.Operation,
                CurrentStage = all.IsRunning ? all.Stage : status.Stage,
                CurrentResource = all.IsRunning ? all.Details : status.CurrentResource,
                Outcome = status.Outcome,
                Details = status.Details,
                Completed = status.Completed,
                Total = status.Total,
                Succeeded = status.Succeeded,
                Skipped = status.Skipped,
                Failed = status.Failed,
                ElapsedSeconds = status.ElapsedSeconds,
                Verdict = status.Verdict,
                Receipt = status.Receipt,
                Activity = ComposeActivity(status),
                CacheStatus = "texture pack bytes=" + status.Bytes +
                    (string.IsNullOrEmpty(status.Generation) ? string.Empty : " generation=" + status.Generation),
                CacheScope = "texture",
            };
        }

        /// <summary>
        /// "What it is doing now": the stage plus the exact resource or counter
        /// the stage is working on. Shown next to the Completed/Total counter so
        /// the two can never disagree about the phase of the run.
        /// </summary>
        public static string ComposeActivity(Status status)
        {
            if (status.Total > 0)
                return status.Stage + " · " + status.Completed.ToString(CultureInfo.InvariantCulture) +
                    " of " + status.Total.ToString(CultureInfo.InvariantCulture) +
                    (string.IsNullOrEmpty(status.CurrentResource) ? string.Empty : " · " + status.CurrentResource);
            return string.IsNullOrEmpty(status.CurrentResource)
                ? status.Stage
                : status.Stage + " · " + status.CurrentResource;
        }

        static void LogLine(string line)
        {
            lock (Gate)
            {
                Journal.Enqueue(JournalLineLocked(line));
                while (Journal.Count > MaximumJournalLines)
                {
                    Journal.Dequeue();
                    journalDropped++;
                }
                journalVersion++;
            }
        }

        static string JournalLineLocked(string line)
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - journalEpoch;
            if (elapsed < 0d || double.IsNaN(elapsed) || double.IsInfinity(elapsed))
                elapsed = 0d;
            int seconds = (int)elapsed;
            return (seconds / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture) + " " + line;
        }

        /// <summary>
        /// Clears the run journal. Every start path calls this so the page never
        /// shows the previous run's lines next to the new run's status.
        /// </summary>
        static void ResetJournalLocked()
        {
            Journal.Clear();
            journalDropped = 0;
            journalVersion++;
            journalEpoch = Time.realtimeSinceStartupAsDouble;
        }

        public static bool TryStartPrepareAll(out string error)
        {
            return TryStartPrepareAll("medium", "8x8", out error);
        }

        /// <summary>
        /// Starts the Textures -> Array -> FAR transaction.
        ///
        /// The transaction owns the cross-job lock through the
        /// <c>prepareAllRunning</c> flag, and its own first stage is a texture
        /// job. That stage therefore has to start through
        /// <see cref="TryStartInternal"/> with the prepare-all guard skipped;
        /// the earlier code re-entered the public <see cref="TryStart"/> and was
        /// rejected by its own flag, so the transaction could never begin.
        /// The guard itself is untouched: an external caller can still never
        /// start a second cook while prepare-all runs.
        /// </summary>
        public static bool TryStartPrepareAll(string preset, string block, out string error)
        {
            return TryStartPrepareAll(preset, block, "all", out error);
        }

        public static bool TryStartPrepareAll(string preset, string block, string scope, out string error)
        {
            error = null;
            preset = string.IsNullOrEmpty(preset) ? "medium" : preset.ToLowerInvariant();
            block = string.IsNullOrEmpty(block) ? "8x8" : block.ToLowerInvariant();
            scope = string.IsNullOrEmpty(scope) ? "all" : scope.ToLowerInvariant();
            if (!Application.isPlaying)
            {
                error = "Prepare all can only run in Play Mode or a Player.";
                return false;
            }
            if (!IsKnownPreset(preset))
            {
                error = "Unsupported texture preset: " + preset;
                return false;
            }
            if (!IsKnownBlock(block))
            {
                error = "Unsupported texture block: " + block;
                return false;
            }
            if (scope != "all" && scope != "city" && scope != "dungeon")
            {
                error = "Unsupported texture scope: " + scope;
                return false;
            }
            EnsureRunner();
            if (runner == null)
            {
                error = "Texture cooker runner is unavailable.";
                return false;
            }
            lock (Gate)
            {
                if (busy || prepareAllRunning)
                {
                    error = "A texture cook is already running.";
                    return false;
                }
                if (PortableRuntimeV2RuntimeCookerPoc.IsAnyJobRunning)
                {
                    error = "The Array/FAR runtime cooker is running.";
                    return false;
                }
                prepareAllRunning = true;
                prepareAllResultAcknowledged = false;
                prepareAllStage = "textures";
                prepareAllOutcome = "running";
                prepareAllDetails = string.Empty;
                prepareAllRan = string.Empty;
                statusVerdict = string.Empty;
                statusReceipt = string.Empty;
                ResetJournalLocked();
            }
            runner.StartCoroutine(runner.RunPrepareAll(preset, block, scope));
            return true;
        }

        /// <summary>
        /// Runs the transaction stage by stage, skipping any stage the
        /// dependency record already proves current. Every stage is started
        /// through the internal entry point that the transaction is allowed to
        /// use; the public entry points stay closed while it runs.
        /// </summary>
        IEnumerator RunPrepareAll(string preset, string block, string scope)
        {
            string error;
            PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                PortableRuntimeV2PreparationDependency.Load(PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
            string variant = PortableRuntimeV2PreparationDependency.EffectiveVariant;
            PortableRuntimeV2PreparationDependency.Evaluation plan =
                PortableRuntimeV2PreparationDependency.Evaluate(snapshot, preset, block, variant);

            if (PortableRuntimeV2PreparationDependency.IsSamePackPlan(snapshot, preset, block, scope))
            {
                NotePrepareAllStage("textures", "skipped: committed pack already covers " + preset + " " + block + " " + scope);
                LogLine("prepare-all stage textures skipped: committed generation " +
                    PortableRuntimeV2PreparationDependency.ShortGeneration(snapshot.TextureGeneration));
            }
            else
            {
                NotePrepareAllStage("textures", plan.Textures.Reason);
                if (!TryStartInternal("prepare", preset, block, scope, true, true, out error))
                {
                    FinishPrepareAll(false, "texture-start-failed", error);
                    yield break;
                }
                while (busy)
                    yield return null;
                Status texture = GetStatus();
                if (texture.Outcome == "paused" || texture.Outcome == "cancelled")
                {
                    FinishPrepareAll(false, texture.Outcome,
                        "textures: " + (texture.Details ?? "stopped safely"));
                    yield break;
                }
                if (texture.Outcome != "complete")
                {
                    FinishPrepareAll(false, "texture-failed", texture.Outcome + " " + texture.Details);
                    yield break;
                }
                snapshot = PortableRuntimeV2PreparationDependency.Load(
                    PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, preset, block, variant);
            }

            if (plan.Array.State == PortableRuntimeV2PreparationDependency.StageState.Ready)
            {
                NotePrepareAllStage("array", "skipped: " + plan.Array.Reason);
                LogLine("prepare-all stage array skipped: " + plan.Array.Reason);
            }
            else
            {
                NotePrepareAllStage("array", plan.Array.Reason);
                PortableRuntimeV2RuntimeCookerPoc.BeginPrepareAllPipelineStage("array");
                if (!PortableRuntimeV2RuntimeCookerPoc.TryStartArrayJob(
                        PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, out error))
                {
                    PortableRuntimeV2RuntimeCookerPoc.CancelPrepareAllPipelineStage("array");
                    FinishPrepareAll(false, "array-start-failed", error);
                    yield break;
                }
                while (PortableRuntimeV2RuntimeCookerPoc.IsAnyJobRunning)
                    yield return null;
                PortableRuntimeV2RuntimeCookerPoc.JobStatus array =
                    PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                snapshot = PortableRuntimeV2PreparationDependency.Load(
                    PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, preset, block, variant);
                if (array.Outcome == "paused" || array.Outcome == "cancelled")
                {
                    FinishPrepareAll(false, array.Outcome,
                        "array: " + (array.Details ?? "stopped safely"));
                    yield break;
                }
                if (plan.Array.State != PortableRuntimeV2PreparationDependency.StageState.Ready)
                {
                    // The dependency record is authoritative: a job that only
                    // prepared and validated the cache (Array switch off) is a
                    // success as long as a matching Array generation was
                    // recorded.
                    FinishPrepareAll(false, "array-failed",
                        (array.Outcome ?? "no-outcome") + " · " + plan.Array.Reason);
                    yield break;
                }
            }

            if (plan.Far.State == PortableRuntimeV2PreparationDependency.StageState.Ready)
            {
                NotePrepareAllStage("far", "skipped: " + plan.Far.Reason);
                LogLine("prepare-all stage far skipped: " + plan.Far.Reason);
            }
            else
            {
                NotePrepareAllStage("far", plan.Far.Reason);
                PortableRuntimeV2RuntimeCookerPoc.BeginPrepareAllPipelineStage("far");
                bool farStarted = PortableRuntimeV2RuntimeCookerPoc.TryStartFarPrepareAll(out error);
                if (!farStarted)
                {
                    PortableRuntimeV2RuntimeCookerPoc.CancelPrepareAllPipelineStage("far");
                    FinishPrepareAll(false, "far-start-failed", error);
                    yield break;
                }
                // The full FAR entry point starts asynchronously and its own
                // job start consumes this one-shot permission; revoking it here
                // makes that internal start fail with "Prepare all is running".
                // The tracked coordinator also stays active between its per-RMB
                // sub-jobs, when no single job is busy.
                while (PortableRuntimeV2RuntimeCookerPoc.IsAnyJobRunning ||
                       PortableRuntimeV2RuntimeCookerPoc.IsFarPrepareAllRunning)
                    yield return null;
                PortableRuntimeV2RuntimeCookerPoc.JobStatus far =
                    PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                snapshot = PortableRuntimeV2PreparationDependency.Load(
                    PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, preset, block, variant);
                if (plan.Far.State != PortableRuntimeV2PreparationDependency.StageState.Ready)
                {
                    // A target rejection is not an operator cancel, even though
                    // the coordinator sets cancelRequested to stop safely.
                    bool targetFailed = far.TargetFailed;
                    bool paused = !targetFailed &&
                        (far.IsPaused ||
                         (far.Outcome != null &&
                          far.Outcome.IndexOf("paus", StringComparison.OrdinalIgnoreCase) >= 0));
                    bool cancelled = !targetFailed && !paused &&
                        (far.CancelRequested ||
                         (far.Outcome != null &&
                          far.Outcome.IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0));
                    if (targetFailed)
                    {
                        FinishPrepareAll(false, "far-failed",
                            "FAR target failed: " +
                            (far.TargetFailureReason ?? far.Outcome ?? "target rejected"));
                    }
                    else if (paused)
                    {
                        FinishPrepareAll(false, "paused",
                            "Prepare All FAR paused; press Prepare all to resume from the last validated RMB.");
                    }
                    else if (cancelled)
                    {
                        FinishPrepareAll(false, "cancelled",
                            "Prepare All FAR cancelled safely; press Prepare all to resume from the last validated RMB.");
                    }
                    else
                    {
                        FinishPrepareAll(false, "far-failed",
                            (far.Outcome ?? "no-outcome") + " · " + plan.Far.Reason);
                    }
                    yield break;
                }
            }

            FinishPrepareAll(true, "complete", "ran stages: " + prepareAllRan);
        }

        static void NotePrepareAllStage(string stage, string reason)
        {
            lock (Gate)
            {
                prepareAllStage = stage;
                prepareAllDetails = stage + ": " + reason;
                prepareAllRan = prepareAllRan.Length == 0 ? stage : prepareAllRan + "," + stage;
            }
        }

        public static void AcknowledgePrepareAllResult()
        {
            lock (Gate)
            {
                prepareAllResultAcknowledged = true;
            }
        }

        static void FinishPrepareAll(bool success, string outcome, string details)
        {
            lock (Gate)
            {
                prepareAllRunning = false;
                prepareAllResultAcknowledged = false;
                prepareAllStage = success ? "complete" : outcome;
                prepareAllOutcome = outcome;
                prepareAllDetails = details ?? string.Empty;
            }
            Debug.Log("[PRV2 TEXTURE] prepare-all " + outcome + " " + details);
            LogLine("prepare-all " + outcome + " " + details);
            if (success)
                EnableAllPreparedFeatures();
            // The cook may have materialised the full FAR mapping catalog for
            // its own reads. Drop that cached store so the runtime reloads only
            // the compact index and reads mappings on demand.
            try { PortableRuntimeV2FarPackStore.DropCachedStates(); } catch { }
        }

        // Invariant: a completed Prepare all must switch the three
        // prepared features on, each through its own gate. A failure is logged,
        // never forced; a complete cache still enables them when stages skip.
        static void EnableAllPreparedFeatures()
        {
            string error;

            if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetAstcTexturesEnabled(true, out error))
                Debug.LogWarning("[PRV2 TEXTURE] prepare-all ASTC enable failed: " + error);
            if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetCombinedModelsArrayEnabled(true, out error))
                Debug.LogWarning("[PRV2 TEXTURE] prepare-all Array enable failed: " + error);
            if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetRmbFarLodEnabled(true, out error))
                Debug.LogWarning("[PRV2 TEXTURE] prepare-all FAR enable failed: " + error);
        }

        static bool IsKnownPreset(string value)
        {
            return value == "fast" || value == "medium" || value == "thorough";
        }

        /// <summary>
        /// Cook preflight: compares the requested plan with the committed
        /// dependency record before anything is written, so a repeated
        /// "Prepare" cannot silently recook a pack that is already current.
        /// </summary>
        /// <param name="alreadyPrepared">
        /// True when the committed generation is byte-identical to what this
        /// plan would produce, so the cook must not run at all.
        /// </param>
        /// <param name="detail">
        /// Human-readable receipt: either "already prepared: generation …" or
        /// the exact list of what will be rebuilt.
        /// </param>
        public static bool TryDescribePreparePlan(string preset, string block, string scope,
            out bool alreadyPrepared, out string detail)
        {
            alreadyPrepared = false;
            detail = null;
            try
            {
                PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                    PortableRuntimeV2PreparationDependency.Load(
                        PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                string variant = PortableRuntimeV2PreparationDependency.EffectiveVariant;
                if (snapshot.Error != null)
                {
                    detail = "dependency record unreadable: " + snapshot.Error +
                        "; the rebuild would replace it";
                    return true;
                }
                if (PortableRuntimeV2PreparationDependency.IsSamePackPlan(snapshot, preset, block, scope))
                {
                    alreadyPrepared = true;
                    detail = "already prepared: generation " +
                        PortableRuntimeV2PreparationDependency.ShortGeneration(snapshot.TextureGeneration) +
                        " · " + snapshot.TextureCount + " records · " + preset + " " + block +
                        " · scope " + scope + " · source " + variant;
                    return true;
                }
                string difference = PortableRuntimeV2PreparationDependency.DescribePlanDifference(
                    snapshot, preset, block, scope, variant);
                detail = "rebuild: " + (string.IsNullOrEmpty(difference) ? "no committed pack" : difference) +
                    " · Array and FAR become stale";
                return true;
            }
            catch (Exception ex)
            {
                detail = "preflight unavailable: " + ex.GetType().Name + ":" + ex.Message;
                return false;
            }
        }

        static bool IsKnownBlock(string value)
        {
            return value == "6x6" || value == "8x8" || value == "12x12";
        }

        public static bool TryStart(string operation, string preset, string block, string scope,
            bool resume, out string error)
        {
            return TryStartInternal(operation, preset, block, scope, resume, false, out error);
        }

        /// <param name="prepareAllStage">
        /// True only for the transaction's own texture stage. It skips the
        /// prepare-all guard that would otherwise reject the transaction's
        /// first step, and nothing else.
        /// </param>
        static bool TryStartInternal(string operation, string preset, string block, string scope,
            bool resume, bool prepareAllStage, out string error)
        {
            error = null;
            operation = string.IsNullOrEmpty(operation) ? "prepare" : operation.ToLowerInvariant();
            preset = string.IsNullOrEmpty(preset) ? "medium" : preset.ToLowerInvariant();
            block = string.IsNullOrEmpty(block) ? "8x8" : block.ToLowerInvariant();
            scope = string.IsNullOrEmpty(scope) ? "all" : scope.ToLowerInvariant();
            if (!Application.isPlaying)
            {
                error = "Texture cooker jobs can only run in Play Mode or a Player.";
                return false;
            }
            if (operation != "prepare" && operation != "verify" && operation != "reload")
            {
                error = "Unknown texture operation: " + operation;
                return false;
            }
            if (!IsKnownPreset(preset))
            {
                error = "Unsupported texture preset: " + preset;
                return false;
            }
            if (!IsKnownBlock(block))
            {
                error = "Unsupported texture block: " + block;
                return false;
            }
            if (scope != "all" && scope != "city" && scope != "dungeon")
            {
                error = "Unsupported texture scope: " + scope;
                return false;
            }
            if (operation == "prepare" && string.IsNullOrEmpty(DaggerfallUnity.Instance.Arena2Path))
            {
                error = "Arena2Path is not ready.";
                return false;
            }
            if (PortableRuntimeV2RuntimeCookerPoc.IsAnyJobRunning)
            {
                error = "The Array/FAR runtime cooker is running; wait for it to finish.";
                return false;
            }
            EnsureRunner();
            if (runner == null)
            {
                error = "Texture cooker runner is unavailable.";
                return false;
            }
            lock (Gate)
            {
                if (busy)
                {
                    error = "Another texture cooker job is already running.";
                    return false;
                }
                if (prepareAllRunning && !prepareAllStage)
                {
                    error = "Prepare all is already running.";
                    return false;
                }
                if (prepareAllRunning && !string.Equals(prepareAllStageName(), "textures", StringComparison.Ordinal))
                {
                    // Defensive: the transaction may only open the texture slot
                    // while it is itself in its texture stage.
                    error = "Prepare all is running stage " + prepareAllStageName() + ".";
                    return false;
                }
                busy = true;
                pauseRequested = false;
                cancelRequested = false;
                activeProcess = null;
                statusOperation = operation;
                statusPreset = preset;
                statusBlock = block;
                statusScope = scope;
                statusStage = "starting";
                statusResource = string.Empty;
                statusOutcome = "running";
                statusDetails = string.Empty;
                statusGeneration = string.Empty;
                statusVerdict = string.Empty;
                statusReceipt = string.Empty;
                completedItems = 0;
                totalItems = 0;
                succeededItems = 0;
                skippedItems = 0;
                failedItems = 0;
                cacheBytes = 0;
                jobStartedAt = Time.realtimeSinceStartupAsDouble;
                lastPreset = preset;
                lastBlock = block;
                lastScope = scope;
                // One run, one log: the previous run's lines must never be
                // mistaken for this run's progress.
                ResetJournalLocked();
            }
            runner.StartCoroutine(runner.Run(operation, preset, block, scope, resume));
            LogLine("start " + operation + " preset=" + preset + " block=" + block + " scope=" + scope);
            return true;
        }

        static string prepareAllStageName()
        {
            return prepareAllStage ?? string.Empty;
        }

        public static bool RequestCancel()
        {
            lock (Gate)
            {
                if (!busy)
                    return false;
                cancelRequested = true;
                statusDetails = "cancel requested";
            }
            Process process = activeProcess;
            if (process != null)
            {
                try { process.Kill(); } catch { }
            }
            return true;
        }

        public static bool RequestPause()
        {
            lock (Gate)
            {
                if (!busy || cancelRequested)
                    return false;
                pauseRequested = true;
                statusDetails = "pause requested; stopping at the next batch";
            }
            return true;
        }

        public static bool TryResume(out string error)
        {
            return TryStart("prepare", lastPreset, lastBlock, lastScope, true, out error);
        }

        static string ExecuteCommand(params string[] args)
        {
            if (args == null || args.Length == 0 ||
                string.Equals(args[0], "status", StringComparison.OrdinalIgnoreCase))
            {
                Status s = GetStatus();
                return "[PRV2 TEXTURE] " + s.Outcome + " " + s.Stage +
                    " completed=" + s.Completed + "/" + s.Total +
                    " succeeded=" + s.Succeeded + " skipped=" + s.Skipped + " failed=" + s.Failed +
                    " bytes=" + s.Bytes + (s.Generation.Length > 0 ? " generation=" + s.Generation : string.Empty);
            }
            string operation = args[0].ToLowerInvariant();
            if (operation == "cancel")
                return RequestCancel() ? "Texture cook cancel requested." : "No texture cook is running.";
            if (operation == "pause")
                return RequestPause() ? "Texture cook pause requested." : "No texture cook is running.";
            if (operation == "resume")
            {
                string resumeError;
                return TryResume(out resumeError) ? "Texture cook resumed." : resumeError;
            }
            if (operation == "reload")
            {
                PortableRuntimeV2TexturePackStore.InvalidateReadCache();
                PortableRuntimeV2TexturePackStore.Statistics stats =
                    PortableRuntimeV2TexturePackStore.GetStatistics(
                        PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                return "Texture cache reloaded: records=" + stats.LogicalRecords +
                    " bytes=" + stats.Bytes + " generation=" + (stats.Generation ?? "none") +
                    (string.IsNullOrEmpty(stats.Error) ? string.Empty : " error=" + stats.Error);
            }
            string preset = args.Length > 1 ? args[1].ToLowerInvariant() : lastPreset;
            string block = args.Length > 2 ? args[2].ToLowerInvariant() : lastBlock;
            string scope = args.Length > 3 ? args[3].ToLowerInvariant() : lastScope;
            string error;
            if (!TryStart(operation, preset, block, scope, false, out error))
                return error;
            return "Texture cook " + operation + " started: preset=" + preset + " block=" + block + " scope=" + scope;
        }

        IEnumerator Run(string operation, string preset, string block, string scope, bool resume)
        {
            IEnumerator inner = RunCore(operation, preset, block, scope, resume);
            Exception failure = null;
            while (true)
            {
                bool moved;
                try { moved = inner.MoveNext(); }
                catch (Exception ex) { failure = ex; break; }
                if (!moved) break;
                yield return inner.Current;
            }
            CleanupRun(failure);
        }

        static void CleanupRun(Exception failure)
        {
            PortableRuntimeV2TexturePackStore.Builder builder = activeBuilder;
            activeBuilder = null;
            if (astcTexturesEncoded > 0)
            {
                double encodeMs = astcEncodeTicks * 1000.0 / Stopwatch.Frequency;
                double decodeMs = astcDecodeTicks * 1000.0 / Stopwatch.Frequency;
                Debug.Log("[PRV2 TEXTURE] timings workers=" + activeAstcWorkerCount +
                    " textures=" + astcTexturesEncoded +
                    " decodeMs=" + decodeMs.ToString("F0", CultureInfo.InvariantCulture) +
                    " encodeCpuMs=" + encodeMs.ToString("F0", CultureInfo.InvariantCulture));
            }
            if (activeAstcContexts != null)
            {
                for (int i = 0; i < activeAstcContexts.Length; i++)
                {
                    if (activeAstcContexts[i] == IntPtr.Zero)
                        continue;
                    try { dfu_astc_destroy(activeAstcContexts[i]); } catch { }
                    activeAstcContexts[i] = IntPtr.Zero;
                }
                activeAstcContexts = null;
            }
            activeAstcWorkerCount = 0;
            if (builder != null)
            {
                try
                {
                    if (statusOutcome != "complete")
                        builder.SaveState("interrupted", Elapsed());
                }
                catch { }
                builder.Dispose();
            }
            if (failure != null)
                Finish(false, "exception", failure.GetType().Name + ":" + failure.Message, null, 0);
            lock (Gate)
            {
                if (busy)
                {
                    busy = false;
                    if (statusOutcome == "running")
                        statusOutcome = "stopped";
                }
            }
        }

        IEnumerator RunCore(string operation, string preset, string block, string scope, bool resume)
        {
            string root = null;
            PortableRuntimeV2TexturePackStore.Builder builder = null;
            string variant = PortableRuntimeV2PreparationDependency.EffectiveVariant;
                root = PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot;
                Directory.CreateDirectory(root);

                if (operation == "reload")
                {
                    SetStage("reloading", "texture cache index", 0, 1);
                    yield return null;
                    PortableRuntimeV2TexturePackStore.InvalidateReadCache();
                    PortableRuntimeV2TexturePackStore.Statistics stats =
                        PortableRuntimeV2TexturePackStore.GetStatistics(root);
                    lock (Gate)
                    {
                        totalItems = stats.LogicalRecords;
                        completedItems = stats.LogicalRecords;
                        succeededItems = stats.LogicalRecords;
                        statusVerdict = string.IsNullOrEmpty(stats.Error) ? "RELOADED" : "FAIL";
                        statusReceipt = "records=" + stats.LogicalRecords +
                            " generation=" + (stats.Generation ?? "none") +
                            " bytes=" + stats.Bytes +
                            (string.IsNullOrEmpty(stats.Error) ? string.Empty : " error=" + stats.Error);
                    }
                    LogLine("reload records=" + stats.LogicalRecords + " bytes=" + stats.Bytes +
                        " generation=" + (stats.Generation ?? "none"));
                    Finish(string.IsNullOrEmpty(stats.Error), string.IsNullOrEmpty(stats.Error) ? "reloaded" : "reload-failed",
                        string.IsNullOrEmpty(stats.Error)
                            ? "reloaded " + stats.LogicalRecords + " records, " + stats.Bytes +
                                " bytes, generation " + (stats.Generation ?? "none")
                            : stats.Error,
                        stats.Generation, stats.Bytes);
                    yield break;
                }

                if (operation == "verify")
                {
                    SetStage("verifying", "texture pack index", 0, 0);
                    yield return null;
                    PortableRuntimeV2TexturePackStore.VerifySession session;
                    string beginError;
                    if (!PortableRuntimeV2TexturePackStore.TryBeginVerify(root, out session, out beginError))
                    {
                        lock (Gate)
                        {
                            statusVerdict = "FAIL";
                            statusReceipt = beginError;
                        }
                        LogLine("verify FAIL " + beginError);
                        Finish(false, "verify-failed", beginError, null, 0);
                        yield break;
                    }
                    using (session)
                    {
                        int total = session.Total;
                        int checkedRecords = 0;
                        string verifyError = null;
                        while (!session.Complete)
                        {
                            if (cancelRequested)
                                break;
                            if (!session.Step(64, out verifyError))
                                break;
                            checkedRecords = session.Checked;
                            SetStage("verifying", "checked " + checkedRecords + " of " + total +
                                " records", checkedRecords, total);
                            LogLine("verify " + checkedRecords + "/" + total);
                            yield return null;
                        }
                        if (cancelRequested)
                        {
                            Finish(false, "cancelled", "cancelled during verify at " + session.Checked +
                                " of " + total, null, 0);
                            yield break;
                        }
                        bool passed = verifyError == null && session.Complete;
                        lock (Gate)
                        {
                            totalItems = total;
                            completedItems = passed ? total : session.Checked;
                            succeededItems = passed ? total : session.Checked;
                            failedItems = passed ? 0 : 1;
                            statusVerdict = passed ? "PASS" : "FAIL";
                            statusReceipt = "checked " + completedItems + " of " + total +
                                " records · " + session.Bytes + " bytes" +
                                " · generation " + PortableRuntimeV2PreparationDependency.ShortGeneration(session.Generation) +
                                (passed ? string.Empty : " · " + verifyError);
                        }
                        LogLine("verify " + (passed ? "PASS" : "FAIL") + " checked=" + completedItems +
                            "/" + total + " bytes=" + session.Bytes +
                            (passed ? string.Empty : " " + verifyError));
                        Finish(passed, passed ? "verified" : "verify-failed",
                            passed
                                ? "verified records=" + total + " bytes=" + session.Bytes +
                                    " generation=" + session.Generation
                                : verifyError,
                            session.Generation, session.Bytes);
                    }
                    yield break;
                }

                SetStage("inventory", "scanning Arena2 texture archives", 0, 0);
                yield return null;
                List<TextureItem> inventory;
                string inventoryError;
                if (!BuildInventory(scope, out inventory, out inventoryError))
                {
                    Finish(false, "inventory-failed", inventoryError, null, 0);
                    yield break;
                }
                int limit;
                if (int.TryParse(Environment.GetEnvironmentVariable("DFU_TEXTURE_COOK_LIMIT"),
                    NumberStyles.None, CultureInfo.InvariantCulture, out limit) && limit > 0 &&
                    inventory.Count > limit)
                    inventory = inventory.GetRange(0, limit);
                lock (Gate)
                {
                    totalItems = inventory.Count;
                }
                SetStage("opening texture pack", "texture generation", 0, inventory.Count);
                builder = new PortableRuntimeV2TexturePackStore.Builder(
                    root, false, resume, preset, block, scope, variant);
                activeBuilder = builder;
                cacheBytes = builder.StoredBytes;

                string plugin = ResolvePlugin();
                if (string.IsNullOrEmpty(plugin) || !File.Exists(plugin))
                {
                    Finish(false, "plugin-missing",
                        "libdfuastc.so not found; set " + PluginVariable, null, 0);
                    yield break;
                }
                int blockValue = block == "8x8" ? 8 : block == "12x12" ? 12 : 6;
                int presetValue = preset == "medium" ? 60 : preset == "thorough" ? 98 : 10;
                activeAstcWorkerCount = Math.Max(1, Math.Min(4, Math.Max(1, SystemInfo.processorCount - 1)));
                int workerOverride;
                if (int.TryParse(Environment.GetEnvironmentVariable("DFU_ASTC_WORKERS"),
                        NumberStyles.None, CultureInfo.InvariantCulture, out workerOverride))
                    activeAstcWorkerCount = Math.Max(1, Math.Min(4, workerOverride));
                activeAstcContexts = new IntPtr[activeAstcWorkerCount];
                astcEncodeTicks = 0;
                astcDecodeTicks = 0;
                astcTexturesEncoded = 0;
                try
                {
                    for (int worker = 0; worker < activeAstcContexts.Length; worker++)
                        activeAstcContexts[worker] = dfu_astc_create(blockValue, presetValue);
                }
                catch (Exception ex)
                {
                    Finish(false, "plugin-failed",
                        "native ASTC plugin load failed: " + ex.GetType().Name + ":" + ex.Message, null, 0);
                    yield break;
                }
                for (int worker = 0; worker < activeAstcContexts.Length; worker++)
                {
                    if (activeAstcContexts[worker] != IntPtr.Zero)
                        continue;
                    Finish(false, "plugin-failed", "native ASTC context creation failed", null, 0);
                    yield break;
                }

                int batchStart = 0;
                while (batchStart < inventory.Count)
                {
                    if (cancelRequested)
                    {
                        builder.SaveState("cancelled", Elapsed());
                        Finish(false, "cancelled", "cancelled at batch boundary", null, builder.StoredBytes);
                        yield break;
                    }
                    if (pauseRequested)
                    {
                        builder.SaveState("paused", Elapsed());
                        lock (Gate)
                        {
                            busy = false;
                            statusStage = "paused";
                            statusOutcome = "paused";
                            statusDetails = "resume with prv2tex resume";
                        }
                        yield break;
                    }

                    int batchEnd = Math.Min(inventory.Count, batchStart + BatchTextures);
                    List<DecodedTexture> batch = new List<DecodedTexture>(batchEnd - batchStart);
                    for (int i = batchStart; i < batchEnd; i++)
                    {
                        if (cancelRequested || pauseRequested)
                            break;
                        TextureItem item = inventory[i];
                        uint key = PortableRuntimeV2TexturePackStore.MakeKey(item.Archive, item.Record, item.Frame);
                        if (builder.MarkTouched(key))
                        {
                            skippedItems++;
                            completedItems++;
                            continue;
                        }
                        SetStage("decoding", "TEXTURE." + item.Archive.ToString("000", CultureInfo.InvariantCulture) +
                            " record=" + item.Record + " frame=" + item.Frame,
                            completedItems, inventory.Count);
                        DecodedTexture decoded = null;
                        try
                        {
                            long decodeStarted = Stopwatch.GetTimestamp();
                            decoded = Decode(item, block);
                            Interlocked.Add(ref astcDecodeTicks, Stopwatch.GetTimestamp() - decodeStarted);
                        }
                        catch (Exception ex)
                        {
                            failedItems++;
                            completedItems++;
                            Debug.LogWarning("[PRV2 TEXTURE] decode failed key=" + key + " " +
                                ex.GetType().Name + ":" + ex.Message);
                            continue;
                        }
                        if (decoded != null)
                            batch.Add(decoded);
                        if ((i - batchStart) % 8 == 7)
                            yield return null;
                    }

                    if (batch.Count > 0)
                    {
                        SetStage("encoding", "batch of " + batch.Count + " textures", completedItems, inventory.Count);
                        bool batchOk = false;
                        string batchError = null;
                        yield return StartCoroutine(EncodeBatch(builder, batch,
                            ok => batchOk = ok, message => batchError = message));
                        if (!batchOk)
                        {
                            Finish(false, cancelRequested ? "cancelled" : "batch-failed",
                                batchError ?? "native helper failed", null, builder.StoredBytes);
                            yield break;
                        }
                        // EncodeBatch already counted every texture it appended
                        // (succeededItems/completedItems). Adding batch.Count
                        // here again made Completed overrun Total, so the bar
                        // reached 100% halfway through the world cook.
                        LogLine("batch records=" + batch.Count + " total=" + completedItems + "/" + totalItems);
                    }
                    cacheBytes = builder.StoredBytes;
                    batchStart = batchEnd;
                    yield return null;
                }

                if (cancelRequested || pauseRequested)
                {
                    builder.SaveState(cancelRequested ? "cancelled" : "paused", Elapsed());
                    Finish(false, cancelRequested ? "cancelled" : "paused",
                        cancelRequested ? "cancelled before commit" : "resume with prv2tex resume",
                        null, builder.StoredBytes);
                    yield break;
                }
                if (builder.CurrentRecords == 0)
                {
                    Finish(false, "empty", "no textures were cooked", null, 0);
                    yield break;
                }

                SetStage("committing", "texture pack generation", completedItems, inventory.Count);
                yield return null;
                PortableRuntimeV2TexturePackStore.Statistics completion;
                try
                {
                    completion = builder.Commit(builder.CurrentRecords, ValidateBlob, Elapsed());
                }
                catch (Exception ex)
                {
                    Finish(false, "commit-failed", ex.GetType().Name + ":" + ex.Message, null, builder.StoredBytes);
                    yield break;
                }
                if (completion == null || string.IsNullOrEmpty(completion.Generation) ||
                    completion.LogicalRecords <= 0)
                {
                    Finish(false, "commit-failed",
                        completion == null
                            ? "no completion receipt"
                            : (string.IsNullOrEmpty(completion.Error)
                                ? "empty texture generation"
                                : completion.Error),
                        null, builder.StoredBytes);
                    yield break;
                }
                string dependencyError;
                PortableRuntimeV2PreparationDependency.Snapshot previous =
                    PortableRuntimeV2PreparationDependency.Load(root);
                string previousGeneration = previous.TextureGeneration;
                string previousScope = previous.TextureScope;
                bool recorded = PortableRuntimeV2PreparationDependency.TryRecordTextures(
                    root, completion.Generation, completion.LogicalRecords, preset, block, scope,
                    variant, out dependencyError);
                bool sourceIdentityUnchanged =
                    !string.IsNullOrEmpty(previousScope) &&
                    string.Equals(previousScope, scope, StringComparison.Ordinal);
                if (recorded &&
                    !string.Equals(previousGeneration, completion.Generation, StringComparison.Ordinal) &&
                    !sourceIdentityUnchanged)
                {
                    // The committed bytes changed and the texture scope changed
                    // with them: Array and FAR were built from the old texture
                    // set, so both caches are deleted and both switches return to
                    // stock. A pure block/preset/ASTC-variant re-cook keeps the
                    // downstream caches: Array rebuild is cheap and FAR reads
                    // source colours that did not change.
                    string invalidationError;
                    bool invalidated = PortableRuntimeV2RuntimeCookerPoc.TryInvalidateDownstreamCaches(out invalidationError);
                    string clearError;
                    PortableRuntimeV2PreparationDependency.TryClearDownstream(root, out clearError);
                    if (!invalidated || !string.IsNullOrEmpty(clearError))
                        Debug.LogWarning("[PRV2 TEXTURE] downstream invalidation: " +
                            (invalidated ? string.Empty : invalidationError) +
                            (string.IsNullOrEmpty(clearError) ? string.Empty : " " + clearError));
                }
                cacheBytes = completion.Bytes;
                lock (Gate)
                {
                    totalItems = completion.LogicalRecords;
                    completedItems = completion.LogicalRecords;
                    succeededItems = completion.LogicalRecords;
                    statusVerdict = recorded ? "PASS" : "FAIL";
                    statusReceipt = "records=" + completion.LogicalRecords +
                        " generation=" + PortableRuntimeV2PreparationDependency.ShortGeneration(completion.Generation) +
                        " variant=" + variant;
                }
                Finish(recorded, recorded ? "complete" : "dependency-failed",
                    recorded
                        ? "records=" + completion.LogicalRecords + " bytes=" + completion.Bytes +
                            " generation=" + completion.Generation + " variant=" + variant
                        : dependencyError,
                    completion.Generation, completion.Bytes);
        }
        sealed class BatchOutcome
        {
            public bool Reported;
            public bool Success;
            public string Failure;
        }

        IEnumerator EncodeBatch(PortableRuntimeV2TexturePackStore.Builder builder,
            List<DecodedTexture> batch, Action<bool> completed, Action<string> error)
        {
            string failure = null;
            if (activeAstcContexts != null && activeAstcContexts.Length > 1)
            {
                // ASTC is the whole cost of a texture cook. One context can
                // only use one core, so spread the batch over independent
                // contexts; the pack append stays on the main thread.
                Task<byte[]>[] tasks = new Task<byte[]>[batch.Count];
                SemaphoreSlim gate = new SemaphoreSlim(activeAstcContexts.Length);
                ConcurrentBag<IntPtr> contexts = new ConcurrentBag<IntPtr>(activeAstcContexts);
                for (int i = 0; i < batch.Count; i++)
                {
                    int index = i;
                    tasks[index] = Task.Run(async () =>
                    {
                        await gate.WaitAsync().ConfigureAwait(false);
                        IntPtr context;
                        if (!contexts.TryTake(out context))
                            throw new InvalidOperationException("ASTC worker context unavailable");
                        try
                        {
                            long started = Stopwatch.GetTimestamp();
                            byte[] payload = EncodeTexture(context, batch[index]);
                            Interlocked.Add(ref astcEncodeTicks, Stopwatch.GetTimestamp() - started);
                            Interlocked.Increment(ref astcTexturesEncoded);
                            return payload;
                        }
                        finally
                        {
                            contexts.Add(context);
                            gate.Release();
                        }
                    });
                }
                Task all = Task.WhenAll(tasks);
                while (!all.IsCompleted)
                    yield return null;
                try
                {
                    for (int i = 0; i < batch.Count; i++)
                    {
                        Task<byte[]> task = tasks[i];
                        if (task.IsFaulted || task.IsCanceled)
                        {
                            Exception ex = task.Exception != null ? task.Exception.GetBaseException() : null;
                            failure = ex != null
                                ? ex.GetType().Name + ":" + ex.Message
                                : "ASTC worker cancelled";
                            break;
                        }
                        DecodedTexture texture = batch[i];
                        builder.Append(texture.Key, texture.SourceHash, (ushort)texture.Width,
                            (ushort)texture.Height, (byte)texture.Mips,
                            (PortableRuntimeV2TexturePackStore.Format)texture.Format, task.Result);
                        succeededItems++;
                        completedItems++;
                    }
                }
                catch (Exception ex)
                {
                    failure = ex.GetType().Name + ":" + ex.Message;
                }
                gate.Dispose();
            }
            else
            {
                IntPtr context = activeAstcContexts != null && activeAstcContexts.Length > 0
                    ? activeAstcContexts[0]
                    : IntPtr.Zero;
                for (int i = 0; i < batch.Count; i++)
                {
                    DecodedTexture texture = batch[i];
                    byte[] payload;
                    try
                    {
                        payload = EncodeTexture(context, texture);
                    }
                    catch (Exception ex)
                    {
                        failure = ex.GetType().Name + ":" + ex.Message;
                        break;
                    }
                    builder.Append(texture.Key, texture.SourceHash, (ushort)texture.Width,
                        (ushort)texture.Height, (byte)texture.Mips,
                        (PortableRuntimeV2TexturePackStore.Format)texture.Format, payload);
                    succeededItems++;
                    completedItems++;
                    if ((i & 1) == 1)
                        yield return null;
                }
            }
            completed(failure == null);
            if (failure != null)
                error(failure);
        }

        static byte[] EncodeTexture(IntPtr context, DecodedTexture texture)
        {
            int block = texture.Format == 2 ? 8 : texture.Format == 3 ? 12 : 6;
            using (MemoryStream payload = new MemoryStream())
            {
                for (int mip = 0; mip < texture.Mips; mip++)
                {
                    int width = Math.Max(1, texture.Width >> mip);
                    int height = Math.Max(1, texture.Height >> mip);
                    int blocksX = (width + block - 1) / block;
                    int blocksY = (height + block - 1) / block;
                    int capacity = blocksX * blocksY * 16;
                    byte[] output = new byte[capacity];
                    int length;
                    int result = dfu_astc_encode(context, texture.MipBytes[mip],
                        width, height, output, capacity, out length);
                    if (result != 0 || length != capacity)
                        throw new InvalidOperationException("native encode rc=" + result +
                            " length=" + length + " capacity=" + capacity);
                    payload.Write(output, 0, length);
                }
                return payload.ToArray();
            }
        }

        IEnumerator CookBatch(PortableRuntimeV2TexturePackStore.Builder builder, string helper,
            string preset, string block, List<DecodedTexture> batch,
            Action<bool> completed, Action<string> error)
        {
            BatchOutcome outcome = new BatchOutcome();
            IEnumerator inner = CookBatchCore(builder, helper, preset, block, batch, outcome);
            Exception failure = null;
            while (true)
            {
                bool moved;
                try { moved = inner.MoveNext(); }
                catch (Exception ex) { failure = ex; break; }
                if (!moved) break;
                yield return inner.Current;
            }
            if (failure != null && !outcome.Reported)
            {
                outcome.Failure = failure.GetType().Name + ":" + failure.Message;
                outcome.Reported = true;
            }
            if (!outcome.Reported)
            {
                outcome.Success = !cancelRequested;
                outcome.Failure = cancelRequested ? "cancelled" : null;
                outcome.Reported = true;
            }
            completed(outcome.Success);
            if (!outcome.Success)
                error(outcome.Failure ?? "cancelled");
        }

        IEnumerator CookBatchCore(PortableRuntimeV2TexturePackStore.Builder builder, string helper,
            string preset, string block, List<DecodedTexture> batch, BatchOutcome outcome)
        {
            string root = PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot;
            string batchRoot = Path.Combine(root, "texture-batches", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(batchRoot);
            string batchPath = Path.Combine(batchRoot, "batch.bin");
            string packPath = Path.Combine(batchRoot, "out.pack");
            string manifestPath = Path.Combine(batchRoot, "out.tsv");
            try { WriteBatch(batchPath, batch); }
            catch (Exception ex)
            {
                outcome.Failure = ex.GetType().Name + ":" + ex.Message;
                outcome.Reported = true;
                yield break;
            }
            string helperError = null;
            yield return StartCoroutine(RunHelper(helper, batchPath, packPath, manifestPath, block, preset,
                message => helperError = message));
            if (cancelRequested)
            {
                outcome.Failure = "cancelled";
                outcome.Reported = true;
                TryDelete(batchRoot);
                yield break;
            }
            if (!string.IsNullOrEmpty(helperError))
            {
                outcome.Failure = helperError;
                outcome.Reported = true;
                TryDelete(batchRoot);
                yield break;
            }
            try { AppendBatch(builder, batch, packPath, manifestPath); }
            catch (Exception ex)
            {
                outcome.Failure = ex.GetType().Name + ":" + ex.Message;
                outcome.Reported = true;
                TryDelete(batchRoot);
                yield break;
            }
            TryDelete(batchRoot);
            outcome.Success = true;
            outcome.Reported = true;
        }

        static void TryDelete(string path)
        {
            try { Directory.Delete(path, true); } catch { }
        }

        static void WriteBatch(string path, List<DecodedTexture> batch)
        {
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("DFUBATCH"));
                writer.Write(1u);
                writer.Write((uint)batch.Count);
                for (int i = 0; i < batch.Count; i++)
                {
                    DecodedTexture texture = batch[i];
                    writer.Write(texture.Key);
                    writer.Write((ushort)texture.Width);
                    writer.Write((ushort)texture.Height);
                    writer.Write((byte)texture.Mips);
                    writer.Write(texture.Format);
                    writer.Write(texture.SourceHash);
                    for (int mip = 0; mip < texture.Mips; mip++)
                    {
                        byte[] bytes = texture.MipBytes[mip];
                        int width = Math.Max(1, texture.Width >> mip);
                        int height = Math.Max(1, texture.Height >> mip);
                        writer.Write((ushort)width);
                        writer.Write((ushort)height);
                        writer.Write((uint)bytes.Length);
                        writer.Write(bytes);
                    }
                }
            }
        }

        IEnumerator RunHelper(string helper, string batchPath, string packPath, string manifestPath,
            string block, string preset, Action<string> error)
        {
            Process process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = helper,
                Arguments = Quote(batchPath) + " " + Quote(packPath) + " " + Quote(manifestPath) +
                    " " + block + " " + preset,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(helper),
            };
            ConcurrentQueue<string> output = new ConcurrentQueue<string>();
            ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
            process.OutputDataReceived += (sender, args) => { if (args.Data != null) output.Enqueue(args.Data); };
            process.ErrorDataReceived += (sender, args) => { if (args.Data != null) errors.Enqueue(args.Data); };
            try
            {
                process.Start();
            }
            catch (Exception ex)
            {
                error("helper start failed: " + ex.GetType().Name + ":" + ex.Message);
                yield break;
            }
            lock (Gate) { activeProcess = process; }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            double lastProgress = Time.realtimeSinceStartupAsDouble;
            while (!process.HasExited)
            {
                if (cancelRequested)
                {
                    try { process.Kill(); } catch { }
                    break;
                }
                string line;
                while (output.TryDequeue(out line))
                {
                    if (line.StartsWith("PROGRESS ", StringComparison.Ordinal))
                    {
                        string[] parts = line.Substring(9).Split('/');
                        int done;
                        int total;
                        if (parts.Length == 2 && int.TryParse(parts[0], out done) && int.TryParse(parts[1], out total) && total > 0)
                        {
                            SetStage("encoding", "helper " + done + "/" + total, completedItems, totalItems);
                        }
                    }
                    lastProgress = Time.realtimeSinceStartupAsDouble;
                }
                if (Time.realtimeSinceStartupAsDouble - lastProgress > HelperStallSeconds)
                {
                    try { process.Kill(); } catch { }
                    error("helper stalled for " + HelperStallSeconds.ToString("F0", CultureInfo.InvariantCulture) + " seconds");
                    break;
                }
                yield return null;
            }
            try { process.WaitForExit(); } catch { }
            lock (Gate) { activeProcess = null; }
            string errorText = string.Empty;
            string item;
            while (errors.TryDequeue(out item))
                errorText += item + "\n";
            int exitCode = 0;
            try { exitCode = process.ExitCode; } catch { }
            process.Dispose();
            if (cancelRequested)
            {
                error("cancelled");
                yield break;
            }
            if (!string.IsNullOrEmpty(errorText) || exitCode != 0)
            {
                error("helper exit=" + exitCode + " " + errorText.Trim());
                yield break;
            }
            error(null);
        }

        static void AppendBatch(PortableRuntimeV2TexturePackStore.Builder builder,
            List<DecodedTexture> batch, string packPath, string manifestPath)
        {
            Dictionary<uint, DecodedTexture> byKey = new Dictionary<uint, DecodedTexture>(batch.Count);
            for (int i = 0; i < batch.Count; i++)
                byKey[batch[i].Key] = batch[i];
            using (FileStream pack = new FileStream(packPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (StreamReader manifest = new StreamReader(manifestPath, Encoding.UTF8))
            {
                string header = manifest.ReadLine();
                string line;
                while ((line = manifest.ReadLine()) != null)
                {
                    if (line.Length == 0)
                        continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length != 7)
                        throw new InvalidDataException("Bad helper manifest row");
                    uint key = uint.Parse(parts[0], CultureInfo.InvariantCulture);
                    int width = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    int height = int.Parse(parts[2], CultureInfo.InvariantCulture);
                    int mips = int.Parse(parts[3], CultureInfo.InvariantCulture);
                    byte format = byte.Parse(parts[4], CultureInfo.InvariantCulture);
                    long offset = long.Parse(parts[5], CultureInfo.InvariantCulture);
                    int length = int.Parse(parts[6], CultureInfo.InvariantCulture);
                    DecodedTexture source;
                    if (!byKey.TryGetValue(key, out source))
                        throw new InvalidDataException("Helper returned an unknown key");
                    if (offset < 0 || length < 1 || offset > pack.Length - length)
                        throw new InvalidDataException("Helper manifest bounds");
                    pack.Position = offset;
                    byte[] payload = new byte[length];
                    int read = 0;
                    while (read < length)
                    {
                        int count = pack.Read(payload, read, length - read);
                        if (count <= 0)
                            throw new EndOfStreamException("Truncated helper pack");
                        read += count;
                    }
                    builder.Append(key, source.SourceHash, (ushort)width, (ushort)height,
                        (byte)mips, (PortableRuntimeV2TexturePackStore.Format)format, payload);
                }
            }
        }

        static DecodedTexture Decode(TextureItem item, string block)
        {
            string arena2 = DaggerfallUnity.Instance.Arena2Path;
            string path = Path.Combine(arena2, TextureFile.IndexToFileName(item.Archive));
            TextureFile textureFile = new TextureFile(path, FileUsage.UseMemory, true);
            DFSize size;
            Color32[] colors = textureFile.GetColor32(item.Record, item.Frame, -1, 0, out size);
            Texture2D texture = new Texture2D(size.Width, size.Height, TextureFormat.ARGB32, true);
            try
            {
                texture.SetPixels32(colors);
                texture.Apply(true, false);
                int mips = texture.mipmapCount;
                byte[][] mipBytes = new byte[mips][];
                ulong hash = 1469598103934665603UL;
                for (int mip = 0; mip < mips; mip++)
                {
                    Color32[] pixels = texture.GetPixels32(mip);
                    byte[] bytes = new byte[pixels.Length * 4];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Color32 pixel = pixels[i];
                        int offset = i * 4;
                        bytes[offset] = pixel.r;
                        bytes[offset + 1] = pixel.g;
                        bytes[offset + 2] = pixel.b;
                        bytes[offset + 3] = pixel.a;
                    }
                    mipBytes[mip] = bytes;
                    if (mip == 0)
                    {
                        for (int i = 0; i < bytes.Length; i++)
                        {
                            hash ^= bytes[i];
                            hash *= 1099511628211UL;
                        }
                    }
                }
                byte format = block == "8x8" ? (byte)2 : block == "12x12" ? (byte)3 : (byte)1;
                return new DecodedTexture
                {
                    Key = PortableRuntimeV2TexturePackStore.MakeKey(item.Archive, item.Record, item.Frame),
                    Width = size.Width,
                    Height = size.Height,
                    Mips = mips,
                    Format = format,
                    SourceHash = hash,
                    MipBytes = mipBytes,
                };
            }
            finally
            {
                Destroy(texture);
            }
        }

        static bool ValidateBlob(PortableRuntimeV2TexturePackStore.TextureBlob blob)
        {
            if (blob == null || blob.Data == null)
                return false;
            int block = (int)blob.Format == 2 ? 8 : (int)blob.Format == 3 ? 12 : 6;
            int width = blob.Width;
            int height = blob.Height;
            long expected = 0;
            for (int mip = 0; mip < blob.Mips; mip++)
            {
                int blocksX = (Math.Max(1, width) + block - 1) / block;
                int blocksY = (Math.Max(1, height) + block - 1) / block;
                expected += (long)blocksX * blocksY * 16;
                width >>= 1;
                height >>= 1;
            }
            return expected == blob.Data.Length;
        }

        static bool BuildInventory(string scope, out List<TextureItem> inventory, out string error)
        {
            inventory = new List<TextureItem>();
            error = null;
            try
            {
                string arena2 = DaggerfallUnity.Instance.Arena2Path;
                string[] files = Directory.GetFiles(arena2, "TEXTURE.*");
                List<int> archives = new List<int>();
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileName(files[i]);
                    int archive;
                    if (!int.TryParse(name.Substring(8), NumberStyles.None, CultureInfo.InvariantCulture, out archive))
                        continue;
                    if (archive < 0 || archive > 599)
                        continue;
                    if (scope == "city" &&
                        !((archive >= 100 && archive <= 199) || (archive >= 300 && archive <= 399)))
                        continue;
                    if (scope == "dungeon" && archive > 99)
                        continue;
                    archives.Add(archive);
                }
                archives.Sort();
                for (int i = 0; i < archives.Count; i++)
                {
                    int archive = archives[i];
                    string path = Path.Combine(arena2, TextureFile.IndexToFileName(archive));
                    TextureFile textureFile;
                    try
                    {
                        textureFile = new TextureFile(path, FileUsage.UseMemory, true);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[PRV2 TEXTURE] archive " + archive + " unavailable: " + ex.Message);
                        continue;
                    }
                    for (int record = 0; record < textureFile.RecordCount; record++)
                    {
                        DFSize size = textureFile.GetSize(record);
                        if (size.Width < 1 || size.Height < 1 || size.Width > 2048 || size.Height > 2048)
                            continue;
                        int frames = textureFile.GetFrameCount(record);
                        for (int frame = 0; frame < frames; frame++)
                        {
                            inventory.Add(new TextureItem
                            {
                                Archive = archive,
                                Record = record,
                                Frame = frame,
                                Width = size.Width,
                                Height = size.Height,
                            });
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ":" + ex.Message;
                inventory = null;
                return false;
            }
        }

        static string ResolveHelper()
        {
            string configured = Environment.GetEnvironmentVariable(HelperVariable);
            if (!string.IsNullOrEmpty(configured))
                return configured;
            string arena2 = DaggerfallUnity.Instance.Arena2Path;
            if (string.IsNullOrEmpty(arena2))
                return null;
            string port = Path.GetDirectoryName(Path.GetDirectoryName(arena2));
            return Path.Combine(port, "runtime", "dfu-astc-cook");
        }

        static string ResolvePlugin()
        {
            string configured = Environment.GetEnvironmentVariable(PluginVariable);
            if (!string.IsNullOrEmpty(configured))
                return configured;
            string arena2 = DaggerfallUnity.Instance.Arena2Path;
            if (string.IsNullOrEmpty(arena2))
                return null;
            string port = Path.GetDirectoryName(Path.GetDirectoryName(arena2));
            return Path.Combine(port, "runtime", "libdfuastc.so");
        }

        static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        static double Elapsed()
        {
            return Math.Max(0d, Time.realtimeSinceStartupAsDouble - jobStartedAt);
        }

        static void SetStage(string stage, string resource, int completed, int total)
        {
            lock (Gate)
            {
                statusStage = stage;
                statusResource = resource;
                completedItems = Math.Max(completedItems, completed);
                if (total > 0)
                    totalItems = total;
            }
        }

        static void Finish(bool success, string outcome, string details, string generation, long bytes)
        {
            lock (Gate)
            {
                busy = false;
                statusStage = success ? "complete" : outcome;
                statusOutcome = outcome;
                statusDetails = details ?? string.Empty;
                statusGeneration = generation ?? string.Empty;
                cacheBytes = bytes;
                // Never move Completed: it is the count of textures this run
                // actually encoded or skipped. Total is the invariant instead,
                // so the bar cannot read 11211/11211 at the halfway point.
                if (success && totalItems < completedItems)
                    totalItems = completedItems;
            }
            Debug.Log("[PRV2 TEXTURE] " + outcome + " " + details);
            LogLine(outcome + " " + details);
        }
    }
}
#endif
