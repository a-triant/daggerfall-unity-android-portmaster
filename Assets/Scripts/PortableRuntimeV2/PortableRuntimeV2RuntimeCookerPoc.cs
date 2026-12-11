#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;
using UnityEngine.Rendering;
using Wenzil.Console;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Opt-in, non-rendering runtime cooker proof. Its commands create disposable
    /// candidates and cache records only; no candidate is assigned to a renderer
    /// or added to a production catalog.
    /// </summary>
    [DefaultExecutionOrder(-31900)]
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc : MonoBehaviour
    {
        public enum JobOperation
        {
            Prepare,
            Verify,
            Reload,
        }

        public struct JobStatus
        {
            public bool IsRunning;
            public bool IsPaused;
            public bool IsPrepareAll;
            public bool IsInitializing;
            public bool PauseRequested;
            public bool CancelRequested;
            public bool TargetFailed;
            public string TargetFailureReason;
            public string Kind;
            public string Operation;
            public string CurrentResource;
            public string CurrentStage;
            public string CacheStatus;
            public string Outcome;
            public string Details;
            public int Completed;
            public int Total;
            public int Succeeded;
            public int Skipped;
            public int Failed;
            public int StageCompleted;
            public int StageTotal;
            public long Operations;
            public long WorkerCpuMilliseconds;
            public long ManagedBytes;
            public long ManagedPeakBytes;
            public long CacheBytes;
            public string CacheScope;
            public string WorkerStageDetails;
            public double ElapsedSeconds;
            public int CompletedRmbs, TotalRmbs, CurrentRmbConditions, ConditionsPerRmb;
            public string GeometryStatus;
            /// <summary>Explicit PASS/FAIL-style verdict when the job has one.</summary>
            public string Verdict;
            /// <summary>One-line receipt describing what the verdict covers.</summary>
            public string Receipt;
            /// <summary>"What it is doing now": stage plus current resource.</summary>
            public string Activity;

            public float Progress
            {
                get { return Total <= 0 ? 0f : Mathf.Clamp01(Completed / (float)Total); }
            }
        }

        private const string CommandName = "prv2cook";
        private const string CacheVersion = "v2";

        /* One cold runtime FAR verify build costs 136-667 ms on the main thread
         * and cannot publish its result, so it repeats on every visit.  The
         * prepared pack path is the only runtime source unless the operator
         * explicitly re-enables the verify fallback. */
        private static int runtimeFarVerifyEnabled = -1;
        private static int farSkipTraceCount;

        private static bool RuntimeFarVerifyEnabled
        {
            get
            {
                if (runtimeFarVerifyEnabled < 0)
                    runtimeFarVerifyEnabled =
                        System.Environment.GetEnvironmentVariable(
                            "DFU_FAR_RUNTIME_VERIFY") == "1"
                            ? 1
                            : 0;
                return runtimeFarVerifyEnabled == 1;
            }
        }

        private const string LegacyCacheVersion = "v1";
        private const int LegacyCacheSchema = 1;
        private const int CacheSchema = 2;
        private const int SliceCount = 4;
        private const int MaximumArrayDimension = 128;
        private const int ArrayWorkingSetSafetyMultiplier = 16;
        private const long MaximumArrayWorkingSetBytes = 8L * 1024 * 1024;
        // Persistent cache growth follows actual free space on the configured
        // storage volume. Keep a conservative margin for the OS and user data;
        // this disk policy is independent of the bounded runtime budgets below.
        private const long MinimumPersistentStorageReserveBytes = 256L * 1024 * 1024;
        private const long MaximumPersistentStorageReserveBytes = 1024L * 1024 * 1024;
        private const long PersistentStorageReserveFractionDenominator = 20L;
        private const long MaximumRuntimeArrayBytes = 16L * 1024 * 1024;
        private const long MaximumRuntimeActionArrayFamilyBytes = 8L * 1024 * 1024;
        private const int MaximumRecordBytes = 4 * 1024 * 1024;
        private const int MaximumFarTextureArchives = 64;
        private const int MaximumCachedFarMeshes = 128;
        // One Mesh instance per exact (geometry, colors) pair. Targets borrow
        // these meshes and never destroy them, so leaving and re-entering a
        // building reuses the same GPU resource instead of rebuilding it.
        private static readonly Dictionary<string, Mesh> farMeshCache =
            new Dictionary<string, Mesh>(StringComparer.Ordinal);
        private static readonly Dictionary<string, long> farMeshCacheBytes =
            new Dictionary<string, long>(StringComparer.Ordinal);
        private static readonly HashSet<Mesh> sharedFarMeshes = new HashSet<Mesh>();

        internal static int FarMeshCacheCount { get { return farMeshCache.Count; } }

        internal static long FarMeshCacheBytes
        {
            get
            {
                long total = 0;
                foreach (long bytes in farMeshCacheBytes.Values)
                    total += bytes;
                return total;
            }
        }

        /// <summary>
        /// Diagnostic census: resolved FAR shared cache root, without touching
        /// or loading its pack state.
        /// </summary>
        internal static string FarSharedCacheRoot { get { return PocCache.FarSharedRoot; } }

        internal static bool IsSharedFarMesh(Mesh mesh)
        {
            return mesh != null && sharedFarMeshes.Contains(mesh);
        }

        /// <summary>
        /// Releases the session FAR mesh cache when no proxy is alive, so an
        /// interior transition cannot leave exterior meshes resident.
        /// </summary>
        internal static void DropFarMeshCacheIfUnused()
        {
            if (PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount > 0)
                return;
            if (farMeshCache.Count == 0)
                return;
            foreach (Mesh mesh in farMeshCache.Values)
            {
                if (mesh != null)
                    UnityEngine.Object.Destroy(mesh);
            }
            farMeshCache.Clear();
            farMeshCacheBytes.Clear();
            sharedFarMeshes.Clear();
            UnityEngine.Debug.Log("[PRV2 MEM] far-mesh-cache dropped");
        }
        private const int MaximumFarRmbInventoryRecords = 16384;
        private const int MaximumFarPrepareWorkItems = MaximumFarRmbInventoryRecords;
        private const int MaximumFarConditionBatchTargets = 16;
        private const int MaximumFarSimplifierInputTriangles = 4096;
        // The current full-index FAR pass found simplifier rejects up to 54
        // triangles. For those tiny sources, exact geometry can still reduce
        // material submissions when the stock mesh has multiple live submeshes.
        private const int MaximumExactGeometryFarTriangles = 54;
        // Small-mesh floor. The least aggressive supported target ratio is
        // 0.975, so a source with n triangles needs ceil(n * 0.975) < n to be
        // reducible at all; that only holds from 41 triangles up. For anything
        // at or below this floor the bounded simplifier can only fail its
        // triangle-count gate, so the source proxy itself is accepted as the
        // FAR payload (optionally with a material merge) and the record is
        // marked fallback=source-below-simplify-floor. The bounds, topology,
        // hash, silhouette and structural gates still run unchanged.
        private const int FarSourceSimplifyFloorTriangles = 32;
        private const int MaximumFarSimplifierIterations = 2048;
        private const int MaximumFarSimplifierAttempts = 91;
        private const int MaximumFarAlternateEdgeCandidates = 64;
        private const int FarRecordSchema = 3;
        private const int SilhouetteDimension = 96;
        private const long SilhouetteRasterWorkLimit = 5000000;
        private const float FarContractTargetTriangleRatio = 0.62f;
        private const float FarMaximumEdgeScaleDenominator = 128f;
        private const double MinimumSilhouetteIou = 0.98;
        private const int FarWorkerProgressPublishIntervalMilliseconds = 200;
        private const int FarWorkerStallTimeoutMilliseconds = 30000;
        private const int FarWorkerCancelGraceMilliseconds = 5000;
        private const string FarEdgeScaleSearchSemantic = "128,96,64,48,32,24,16";
        private const string LegacyFarTargetRatioSearchSemanticV1 =
            "ordinary:0.62,0.70,0.90;complex:0.62,0.625,0.65,0.675,0.70,0.75,0.80,0.85,0.875,0.90,0.925,0.95,0.975";
        private const string FarTargetRatioSearchSemantic =
            "ordinary:0.62,0.70,0.90,0.925,0.95,0.975;complex:0.62,0.625,0.65,0.675,0.70,0.75,0.80,0.85,0.875,0.90,0.925,0.95,0.975";
        private const string ArrayRuntimeMetadataCatalogPath =
            "PortableRuntimeV2/CombinedModels/CombinedModelsAtlasMetadataCatalog";
        private const string RdbActionCatalogPath = PortableRuntimeV2RdbActionVisualCatalog.ResourcePath;
        private const string ArrayLayoutSemantic = "PaddedRepeatSourceMipArray.v1";
        private const string FarSimplifierSemantic = "OfflineFarEdgeCollapse.RuntimeBoundedSearch.v3";
        private static readonly float[] OrdinaryFarTargetTriangleRatios =
            { 0.62f, 0.70f, 0.90f, 0.925f, 0.95f, 0.975f };
        private static readonly float[] ComplexFarTargetTriangleRatios =
        {
            0.62f, 0.625f, 0.65f, 0.675f, 0.70f, 0.75f, 0.80f, 0.85f,
            0.875f, 0.90f, 0.925f, 0.95f, 0.975f,
        };
        private static readonly float[] FarEdgeScaleDenominators = { 128f, 96f, 64f, 48f, 32f, 24f, 16f };

        private static PortableRuntimeV2RuntimeCookerPoc owner;
        private static PortableRuntimeV2CombinedModelsAtlasCatalog deviceArrayCatalog;
        private static string deviceArrayCacheRoot;
        private static string deviceArrayCacheError;
        private static bool deviceArrayCacheAttempted;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
        private static int diagnosticArrayCacheRequests;
        private static int diagnosticArrayCacheExpectedRecords;
        private static int diagnosticArrayCacheRecordsChecked;
        private static int diagnosticArrayCacheRecordsValid;
        private static int diagnosticArrayCacheRecordsRejected;
        private static int diagnosticArrayCacheExpectedBatches;
        private static int diagnosticArrayCacheCompleteBatches;
        private static int diagnosticArrayCachePagesBuilt;
        private static long diagnosticArrayCacheGpuBytes;
        private static string diagnosticArrayCacheState = "not-requested";
        private static string diagnosticArrayCacheFirstFailure = "none";

        internal static string GetArrayRuntimeCacheDiagnosticSummary()
        {
            bool cacheRecordsObserved = diagnosticArrayCacheExpectedRecords > 0;
            string unavailable = "UNAVAILABLE";
            string records = cacheRecordsObserved
                ? diagnosticArrayCacheRecordsValid + "/" + diagnosticArrayCacheExpectedRecords
                : unavailable;
            string checkedRecords = cacheRecordsObserved
                ? diagnosticArrayCacheRecordsChecked.ToString(CultureInfo.InvariantCulture)
                : unavailable;
            string rejectedRecords = cacheRecordsObserved
                ? diagnosticArrayCacheRecordsRejected.ToString(CultureInfo.InvariantCulture)
                : unavailable;
            string batches = cacheRecordsObserved
                ? diagnosticArrayCacheCompleteBatches + "/" + diagnosticArrayCacheExpectedBatches
                : unavailable;
            string pages = cacheRecordsObserved
                ? diagnosticArrayCachePagesBuilt.ToString(CultureInfo.InvariantCulture)
                : unavailable;
            string gpuMemory = cacheRecordsObserved
                ? FormatDiagnosticMebibytes(diagnosticArrayCacheGpuBytes)
                : unavailable;
            string root = cacheRecordsObserved && !string.IsNullOrEmpty(deviceArrayCacheRoot)
                ? deviceArrayCacheRoot
                : unavailable;
            string failure = cacheRecordsObserved || diagnosticArrayCacheState == "rejected" ||
                diagnosticArrayCacheState == "exception"
                ? (string.IsNullOrEmpty(diagnosticArrayCacheFirstFailure)
                    ? "none"
                    : diagnosticArrayCacheFirstFailure.Replace(' ', '_'))
                : unavailable;

            return "ARRAY CACHE enabled=" +
                PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled +
                " state=" + diagnosticArrayCacheState +
                " requests=" + diagnosticArrayCacheRequests +
                " records=" + records +
                " checked=" + checkedRecords +
                " rejected=" + rejectedRecords +
                " batches=" + batches +
                " pages=" + pages +
                " gpuMiB=" + gpuMemory +
                " root=" + root +
                " why=" + failure;
        }

        private static void ResetArrayRuntimeCacheDiagnostics()
        {
            diagnosticArrayCacheRequests = 0;
            diagnosticArrayCacheExpectedRecords = 0;
            diagnosticArrayCacheRecordsChecked = 0;
            diagnosticArrayCacheRecordsValid = 0;
            diagnosticArrayCacheRecordsRejected = 0;
            diagnosticArrayCacheExpectedBatches = 0;
            diagnosticArrayCacheCompleteBatches = 0;
            diagnosticArrayCachePagesBuilt = 0;
            diagnosticArrayCacheGpuBytes = 0L;
            diagnosticArrayCacheState = "not-requested";
            diagnosticArrayCacheFirstFailure = "none";
        }

        private static string FormatDiagnosticMebibytes(long bytes)
        {
            return Math.Max(0L, bytes / (1024L * 1024L)).ToString(CultureInfo.InvariantCulture);
        }
#endif
        private readonly object statusGate = new object();
        private volatile bool busy;
        private volatile bool pauseRequested;
        private volatile bool paused;
        private volatile bool cancelRequested;
        private volatile string latestStatus = "idle";
        private string activeJobKind = string.Empty;
        private JobOperation activeOperation;
        private string currentResource = string.Empty;
        private volatile string currentStage = "idle";
        private string currentCacheStatus = "not checked";
        private string activeCacheScope;
        private int completedItems;
        private int totalItems;
        private int succeededItems;
        private int skippedItems;
        private int failedItems;
        private int stageCompleted;
        private int stageTotal;
        private long operationCount;
        private long workerActiveMilliseconds;
        private long managedBytes;
        private long managedPeakBytes;
        private volatile string workerStageDetails = string.Empty;
        private FarWorkerControl activeWorker;
        private Task quarantinedFarWorkerTask;
        private FarWorkerControl quarantinedFarWorker;
        private double jobStartedAt;
        private double lastElapsedSeconds;
        private long lastCacheBytes;
        private string latestDetail = string.Empty;
        private RunMetrics activeMetrics;
        private bool farPrepareAllActive;
        private bool farPrepareAllTracked;
        private string farPrepareAllPlanHash;
        private string farPrepareAllInventoryHash;
        private string farPrepareAllArrayGeneration;
        private string farPrepareAllArrayVariant;
        private int farPrepareAllInventoryCount;
        private int farPrepareAllBatchSize;
        private int farPrepareAllConditionIndex;
        private int farPrepareAllBatchStart;
        private int farPrepareAllBatchOffset;
        private int farPrepareAllCompleted;
        private int farPrepareAllSucceeded;
        private int farPrepareAllSkipped;
        private int farPrepareAllFailed;
        private bool farPrepareAllTargetFailed;
        private string farPrepareAllTargetFailure;
        private int farPrepareAllTotal;
        private string farPrepareAllLastState;
        private List<FarPrepareClimateSample> farPrepareAllConditions;

        private sealed class SliceRecord
        {
            public int Width;
            public int Height;
            public ulong SourceMipHash;
            public ulong PaddedMipHash;
            public Color32[][] Mips;
        }

        private sealed class ArrayCacheBatch
        {
            public int PageIndex;
            public List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> Entries;
        }

        private sealed class ActionArrayFamilyBatch
        {
            public int FamilyIndex;
            public List<PortableRuntimeV2RdbActionVisualCatalog.Entry> Entries;
        }

        private sealed class FarRecord
        {
            public int VertexCount;
            public int TriangleCount;
            public int EdgeCollapses;
            public int BoundaryEdgeCollapses;
            public int TargetTriangles;
            public int TargetTriangleOverrun;
            public float TargetTriangleRatio;
            public float EdgeScaleDenominator;
            public ulong InputMeshHash;
            public ulong CandidateMeshHash;
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Color32[] Colors;
            // Present only for v2 shared-geometry records. Legacy FAR cache
            // serialization intentionally keeps its existing schema.
            public int[] ColorSourceIndices;
            public int[] Indices;
            public Bounds Bounds;
        }

        private sealed class FarSharedContext
        {
            public string CacheRoot;
            public string GeometryIdentity;
            public string GeometrySourceFingerprint;
            public string SourceFingerprint;
            public string PolicyFingerprint;
            public string InputGeometryFingerprint;
            public string InputColorFingerprint;
            public string MappingId;
            public int Climate;
            public int Season;
            public int WindowStyle;
            public ulong InputMeshHash;
            /* Source-map key for this exact source/condition bundle.  Recorded
             * when the cook publishes the mapping so the runtime fast path can
             * resolve it without re-simplifying the block. */
            public ulong SourceKeyA;
            public ulong SourceKeyB;
            public ConditionTrace Trace;
        }

        private sealed class RunMetrics
        {
            public string Job;
            public string Target;
            public string CacheScope;
            public string Outcome;
            public long ElapsedMilliseconds;
            public long AllocatedBefore;
            public long AllocatedAfter;
            public long ReservedBefore;
            public long ReservedAfter;
            public long MonoBefore;
            public long MonoAfter;
            public long CacheBytesBefore;
            public long CacheBytesAfter;
            public long OutputBytes;
            public long FarMappingsProcessed;
            public long FarMappingsCreated;
            public long FarMappingsReused;
            public long FarGeometryPayloadsGenerated;
            public long FarGeometryPayloadsReused;
            public long FarColorPayloadsGenerated;
            public long FarColorPayloadsReused;
            public long FarBytesSavedEstimate;
            public long FarPackedBytes;
            public long FarCacheHits;
            public long FarCacheMisses;
            public long FarCacheFailures;
            public long FarSimplificationMilliseconds;
            public long YieldStart, YieldWaitStart;
            public long DurableStart, DurableTicksStart, ResumeStart, ResumeTicksStart, JournalStart, JournalTicksStart;
            public long SetClimateStart, SetClimateTicksStart, ValidateStart, ValidateTicksStart;
            public long ClimateResolveStart, ClimateApplyStart;
            public long MaterialHitStart, MaterialMissStart;
            public long MemorySampleStart, MemorySampleTicksStart, WorkerWaitStart, WorkerWaitTicksStart;
            public readonly Dictionary<string, MainStageAggregate> MainStages = new Dictionary<string, MainStageAggregate>(StringComparer.Ordinal);
            public string Detail;
            public readonly List<string> StageDetails = new List<string>();
            public readonly List<string> FarInventoryOutcomes = new List<string>();
        }

        private sealed class StageMeter
        {
            public string Name;
            public Stopwatch Watch;
            public long ManagedStart;
            public long ManagedEnd;
            public long ManagedPeak;
            public long UnityAllocatedStart;
            public long UnityAllocatedEnd;
            public long UnityAllocatedPeak;
            public long UnityReservedStart;
            public long UnityReservedEnd;
            public long UnityReservedPeak;
            public long WorkUnits;
        }

        private sealed class WorkerStageMetric
        {
            public string Name;
            public long ActiveTicks;
            public long ManagedStart;
            public long ManagedEnd;
            public long ManagedPeak;
            public long WorkUnits;
        }

        private sealed class FarWorkerControl : IDisposable
        {
            private readonly PortableRuntimeV2RuntimeCookerPoc host;
            private readonly PortableRuntimeV2FarWorkerSignal signal =
                new PortableRuntimeV2FarWorkerSignal();
            private readonly Dictionary<string, WorkerStageMetric> stages =
                new Dictionary<string, WorkerStageMetric>(StringComparer.Ordinal);
            private string activeStage;
            private long lastTick;
            private long lastPublishedTicks;
            private long lastDiagnosticSampleTicks;
            private long lastSampledManagedBytes;
            private bool timerRunning;
            private int lastCompleted;
#if UNITY_EDITOR
            private int sourceChildActive, sourceChildPaused;
            private int editorDiagnosticSamples;
            private long editorDiagnosticMemoryTicks, editorDiagnosticSummaryTicks;
#endif
            private long totalTicks;
            private readonly long baseWorkerActiveMilliseconds;
            private readonly ConditionTrace conditionTrace;
            private bool conditionWorkerStarted;
#if UNITY_EDITOR
            private double conditionWorkerCpuStarted;
#endif

            public FarWorkerControl(PortableRuntimeV2RuntimeCookerPoc host)
            {
                this.host = host;
                conditionTrace = host.activeConditionTrace;
                conditionTrace?.Mark(ConditionBoundary.Queued);
                lock (host.statusGate)
                {
                    baseWorkerActiveMilliseconds = host.workerActiveMilliseconds;
                }
                lastSampledManagedBytes = GC.GetTotalMemory(false);
                lastPublishedTicks = Stopwatch.GetTimestamp();
                if (host.cancelRequested)
                    signal.Cancel();
                else if (host.pauseRequested)
                    signal.RequestPause();
            }

            public void RequestPause()
            {
                signal.RequestPause();
            }

            public void Resume()
            {
                signal.Resume();
            }

            public void Cancel()
            {
                signal.Cancel();
            }

            public bool TryCancelIfStalled()
            {
                if (host.pauseRequested || host.cancelRequested ||
                    !signal.TryCancelIfStalled(FarWorkerStallTimeoutMilliseconds))
                    return false;

                host.cancelRequested = true;
                host.pauseRequested = false;
                host.latestStatus = "FAR worker made no checkpoint progress; cancelling safely";
                host.currentStage = "cancelling stalled FAR worker";
                return true;
            }

            public bool IsStallCancellationExpired
            {
                get { return signal.IsStallCancellationExpired(FarWorkerCancelGraceMilliseconds); }
            }

            public void Report(string stage, int completed, int total)
            {
                if (conditionTrace != null && !conditionWorkerStarted)
                {
                    conditionWorkerStarted = true;
                    conditionTrace.Mark(ConditionBoundary.WorkerStarted);
                    conditionTrace.WorkerThread = Thread.CurrentThread.ManagedThreadId;
#if UNITY_EDITOR
                    conditionWorkerCpuStarted = EditorThreadCpuMilliseconds();
#endif
                }
                Checkpoint();
                long now = Stopwatch.GetTimestamp();
                bool stageChanged = !string.Equals(activeStage, stage, StringComparison.Ordinal);
                bool attemptRestarted = !stageChanged && completed == 0 && lastCompleted > 0;
                if (stageChanged || attemptRestarted)
                {
                    AccountTicks(now);
                    CloseStage(lastSampledManagedBytes);
                    activeStage = stage;
                    lastCompleted = 0;
                    WorkerStageMetric metric;
                    if (!stages.TryGetValue(stage, out metric))
                    {
                        metric = new WorkerStageMetric
                        {
                            Name = stage,
                            ManagedStart = lastSampledManagedBytes,
                            ManagedPeak = lastSampledManagedBytes,
                        };
                        stages.Add(stage, metric);
                    }
                    timerRunning = true;
                    lastTick = now;
                }

                WorkerStageMetric active;
                if (stages.TryGetValue(activeStage, out active))
                {
                    if (completed > lastCompleted)
                        active.WorkUnits += completed - lastCompleted;
                }
                if (completed > lastCompleted)
                    Interlocked.Add(ref host.operationCount, completed - lastCompleted);
                lastCompleted = completed;

                bool stageCompleted = completed >= total && total > 0;
                bool publish = PortableRuntimeV2FarWorkerSignal.ShouldPublishProgress(
                    stageChanged, attemptRestarted, stageCompleted, now,
                    lastPublishedTicks, FarWorkerProgressPublishIntervalMilliseconds);
                long memory = lastSampledManagedBytes;
                // Stage transitions remain immediately visible. Heap inspection and
                // formatting the complete history have an independent bounded clock:
                // simplifier inner loops can change stages thousands of times.
                bool sampleDiagnostics = publish && (lastDiagnosticSampleTicks == 0 ||
                    (now - lastDiagnosticSampleTicks) * 1000.0 / Stopwatch.Frequency >= FarWorkerProgressPublishIntervalMilliseconds);
#if UNITY_EDITOR
                // Retained exact reference for matched performance measurements.
                if (editorFarSilhouetteMode < 4) sampleDiagnostics = publish;
#endif
                if (sampleDiagnostics)
                {
                    lastDiagnosticSampleTicks = now;
#if UNITY_EDITOR
                    editorDiagnosticSamples++;
                    long diagnosticMemoryStarted = Stopwatch.GetTimestamp();
#endif
                    memory = GC.GetTotalMemory(false);
#if UNITY_EDITOR
                    editorDiagnosticMemoryTicks += Stopwatch.GetTimestamp() - diagnosticMemoryStarted;
#endif
                    lastSampledManagedBytes = memory;
                    if (active != null)
                    {
                        active.ManagedEnd = memory;
                        active.ManagedPeak = Math.Max(active.ManagedPeak, memory);
                    }
                }

                if (stageCompleted)
                {
                    AccountTicks(now);
                    CloseStage(memory);
                }

                if (publish)
                {
                    // The stage summary may allocate. Build it before taking the
                    // shared status lock so a GC rendezvous cannot trap Unity's
                    // main thread behind a worker-held lock.
#if UNITY_EDITOR
                    long diagnosticSummaryStarted = Stopwatch.GetTimestamp();
#endif
                    string details = sampleDiagnostics ? string.Join(" || ", BuildStageDetails()) : null;
#if UNITY_EDITOR
                    if (sampleDiagnostics) editorDiagnosticSummaryTicks += Stopwatch.GetTimestamp() - diagnosticSummaryStarted;
#endif
                    lock (host.statusGate)
                    {
                        host.currentStage = stage;
                        host.stageCompleted = Math.Max(0, completed);
                        host.stageTotal = Math.Max(0, total);
                        host.managedBytes = memory;
                        host.managedPeakBytes = Math.Max(host.managedPeakBytes, memory);
                        host.workerActiveMilliseconds = baseWorkerActiveMilliseconds +
                            totalTicks * 1000L / Stopwatch.Frequency;
                    }
                    if (details != null) host.workerStageDetails = details;
                    lastPublishedTicks = now;
                }
                signal.MarkProgress();
            }

            public void SampleUnityMemory(long allocated, long reserved)
            {
                long managed = GC.GetTotalMemory(false);
                if (!Monitor.TryEnter(host.statusGate, 0))
                    return;
                try
                {
                    StageMeter meter = host.activeStageMeter;
                    if (meter != null)
                    {
                        meter.UnityAllocatedEnd = allocated;
                        meter.UnityAllocatedPeak = Math.Max(meter.UnityAllocatedPeak, allocated);
                        meter.UnityReservedEnd = reserved;
                        meter.UnityReservedPeak = Math.Max(meter.UnityReservedPeak, reserved);
                        meter.ManagedEnd = managed;
                        meter.ManagedPeak = Math.Max(meter.ManagedPeak, managed);
                    }
                    host.managedBytes = managed;
                    host.managedPeakBytes = Math.Max(host.managedPeakBytes, managed);
                }
                finally
                {
                    Monitor.Exit(host.statusGate);
                }
            }

            public long Finish()
            {
                if (conditionTrace != null)
                {
                    conditionTrace.Mark(ConditionBoundary.WorkerDone);
#if UNITY_EDITOR
                    if (conditionWorkerStarted) conditionTrace.WorkerCpuMs += EditorThreadCpuMilliseconds() - conditionWorkerCpuStarted;
#endif
                }
                long now = Stopwatch.GetTimestamp();
                long memory = GC.GetTotalMemory(false);
                AccountTicks(now);
                CloseStage(memory);
                long activeMilliseconds = baseWorkerActiveMilliseconds +
                    totalTicks * 1000L / Stopwatch.Frequency;
                string details = string.Join(" || ", BuildStageDetails());
                lock (host.statusGate)
                {
                    host.workerActiveMilliseconds = activeMilliseconds;
                    host.managedBytes = memory;
                    host.managedPeakBytes = Math.Max(host.managedPeakBytes, host.managedBytes);
                }
                host.workerStageDetails = details;
                return activeMilliseconds;
            }

            public string[] GetStageDetails()
            {
                return BuildStageDetails();
            }

#if UNITY_EDITOR
            public void BeginSourceChild() { Interlocked.Exchange(ref sourceChildActive, 1); }
            public void EndSourceChild() { Interlocked.Exchange(ref sourceChildActive, 0); Interlocked.Exchange(ref sourceChildPaused, 0); }
            public void SourceChildCheckpoint(string stage, int complete, int total)
            {
                try
                {
                    if (host.cancelRequested) signal.Cancel();
                    if (signal.IsPaused) Interlocked.Exchange(ref sourceChildPaused, 1);
                    signal.Checkpoint();
                }
                finally { Interlocked.Exchange(ref sourceChildPaused, 0); }
                signal.MarkProgress();
            }
            public void WaitForSourceChild(Task task)
            {
                while (!task.IsCompleted) { Checkpoint(); Thread.Sleep(1); }
                task.GetAwaiter().GetResult();
            }
#endif
            public void Dispose()
            {
                signal.Dispose();
            }

            private void Checkpoint()
            {
                if (host.cancelRequested)
                    signal.Cancel();
                else if (host.pauseRequested)
                    signal.RequestPause();

                bool pausedAtCheckpoint = signal.IsPaused;
#if UNITY_EDITOR
                // Pause is acknowledged only when both CPU lanes are quiescent.
                if (pausedAtCheckpoint)
                {
                    while (signal.IsPaused && Volatile.Read(ref sourceChildActive) != 0 &&
                        Volatile.Read(ref sourceChildPaused) == 0) Thread.Sleep(1);
                    pausedAtCheckpoint = signal.IsPaused;
                }
#endif
                if (pausedAtCheckpoint)
                {
                    AccountTicks(Stopwatch.GetTimestamp());
                    timerRunning = false;
                    host.activeClock.Pause();
                    host.paused = true;
                    host.latestStatus = "paused inside " + (activeStage ?? "bounded FAR work");
                }

                signal.Checkpoint();

                if (pausedAtCheckpoint && !host.cancelRequested)
                {
                    host.activeClock.Resume();
                    host.paused = false;
                    host.latestStatus = "FAR work resumed at a bounded checkpoint";
                    if (activeStage != null)
                    {
                        timerRunning = true;
                        lastTick = Stopwatch.GetTimestamp();
                    }
                }
            }

            private string[] BuildStageDetails()
            {
                List<string> details = new List<string>(stages.Count);
                foreach (WorkerStageMetric metric in stages.Values)
                {
                    long activeTicks = metric.ActiveTicks;
                    if (timerRunning && string.Equals(activeStage, metric.Name, StringComparison.Ordinal))
                        activeTicks += Math.Max(0L, Stopwatch.GetTimestamp() - lastTick);
                    long milliseconds = activeTicks * 1000L / Stopwatch.Frequency;
                    details.Add("workerStage=" + metric.Name +
                        " activeMs=" + milliseconds.ToString(CultureInfo.InvariantCulture) +
                        " workUnits=" + metric.WorkUnits.ToString(CultureInfo.InvariantCulture) +
                        " managedStart=" + metric.ManagedStart.ToString(CultureInfo.InvariantCulture) +
                        " managedEnd=" + metric.ManagedEnd.ToString(CultureInfo.InvariantCulture) +
                        " managedPeakSampled=" + metric.ManagedPeak.ToString(CultureInfo.InvariantCulture));
                }
                return details.ToArray();
            }

            private void AccountTicks(long now)
            {
                if (!timerRunning || now <= lastTick)
                    return;
                long elapsed = now - lastTick;
                totalTicks += elapsed;
                WorkerStageMetric metric;
                if (activeStage != null && stages.TryGetValue(activeStage, out metric))
                    metric.ActiveTicks += elapsed;
                host.workerActiveMilliseconds = baseWorkerActiveMilliseconds +
                    totalTicks * 1000L / Stopwatch.Frequency;
                lastTick = now;
            }

            private void CloseStage(long memory)
            {
                WorkerStageMetric metric;
                if (activeStage != null && stages.TryGetValue(activeStage, out metric))
                {
                    metric.ManagedEnd = memory;
                    metric.ManagedPeak = Math.Max(metric.ManagedPeak, memory);
                }
                activeStage = null;
                timerRunning = false;
                lastCompleted = 0;
            }
        }

        private StageMeter activeStageMeter;

        private sealed class MeshCpuData
        {
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Color32[] Colors;
            public int[] Indices;
            public Bounds Bounds;
        }

        private sealed class FarColorSampleResult
        {
            public bool Succeeded;
            public bool Cancelled;
            public Color32[] Colors;
            public int MaxConcurrentArchives;
            public string Error;
        }

        private sealed class FarCpuSearchResult
        {
            public PortableRuntimeV2FarMeshSimplificationResult Simplification;
            public int AttemptCount;
            public float EdgeScaleDenominator;
            public double MinimumSilhouetteIou;
            public string Failure;
            public string Error;
            public bool Cancelled;
        }

        private sealed class FarSilhouetteResult
        {
            public bool Passed;
            public double MinimumIou = 1.0;
            public string Error;
            public bool Cancelled;
        }

        private sealed class FarTargetResult
        {
            public bool Succeeded;
            public bool Cancelled;
            public bool NotApplicable;
            public string Outcome = "rejected";
            public string Detail = string.Empty;
            public long OutputBytes;
        }

        private sealed class FarPrepareClimateSample
        {
            public ClimateBases Climate;
            public ClimateSeason Season;
            public WindowStyle WindowStyle;
            public int TargetCount;
            public int BatchStartIndex;
            public int BatchSize;
            public string ExampleBlock;
        }

        private sealed class FarPrepareWorkItem
        {
            public string BlockName;
            public FarPrepareClimateSample Condition;
            public string ConditionSource;
        }

        private sealed class FarPrepareAllCheckpointState
        {
            public int Schema = 2;
            public double ActiveSeconds;
            public string SourceEpoch;
            public string ArrayGeneration;
            public string ArrayVariant;
            public string PlanHash;
            public string InventoryHash;
            public int InventoryCount;
            public int BatchSize;
            public int ConditionIndex;
            public int BatchStart;
            public int BatchOffset;
            public int Completed;
            public int Succeeded;
            public int Skipped;
            public int Failed;
            public string State;
        }

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#endif
        private static void Install()
        {
            if (owner != null)
                return;
            GameObject host = new GameObject("PortableRuntimeV2.RuntimeCookerPoc");
            DontDestroyOnLoad(host);
            owner = host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
        }

        public static JobStatus GetJobStatus()
        {
            if (owner == null)
            {
                return new JobStatus
                {
                    Kind = "idle",
                    CurrentStage = "runtime cooker is not initialized",
                    CacheStatus = "not checked",
                    Outcome = "idle",
                    Details = string.Empty,
                };
            }

            if (!Monitor.TryEnter(owner.statusGate, 0))
            {
                return new JobStatus
                {
                    IsRunning = owner.busy,
                    IsInitializing = owner.farPreparationInitializing,
                    IsPaused = owner.paused,
                    PauseRequested = owner.pauseRequested,
                    IsPrepareAll = owner.farPrepareAllTracked,
                    CompletedRmbs = owner.farPrepareAllBatchStart,
                    TotalRmbs = owner.farPrepareAllInventoryCount,
                    CurrentRmbConditions = owner.farPrepareAllConditionIndex,
                    ConditionsPerRmb = owner.farPrepareAllConditions == null ? 60 : owner.farPrepareAllConditions.Count,
                    Completed = owner.farPrepareAllTracked ? owner.farPrepareAllCompleted : owner.succeededItems + owner.skippedItems + owner.failedItems,
                    Total = owner.farPrepareAllTracked ? owner.farPrepareAllTotal : owner.totalItems,
                    Succeeded = owner.farPrepareAllTracked ? owner.farPrepareAllSucceeded : owner.succeededItems,
                    Skipped = owner.farPrepareAllTracked ? owner.farPrepareAllSkipped : owner.skippedItems,
                    Failed = owner.farPrepareAllTracked ? owner.farPrepareAllFailed : owner.failedItems,
                    GeometryStatus = owner.geometryStatus,
                    CancelRequested = owner.cancelRequested,
                    TargetFailed = owner.farPrepareAllTargetFailed,
                    TargetFailureReason = owner.farPrepareAllTargetFailure,
                    Kind = owner.activeJobKind,
                    Operation = owner.activeOperation.ToString(),
                    CurrentResource = owner.currentResource,
                    CurrentStage = owner.currentStage,
                    CacheStatus = owner.currentCacheStatus,
                    Outcome = owner.latestStatus,
                    WorkerStageDetails = owner.workerStageDetails,
                    ElapsedSeconds = owner.activeClock.Seconds,
                };
            }

            try
            {
                return new JobStatus
                {
                    IsRunning = owner.busy,
                    IsInitializing = owner.farPreparationInitializing,
                    IsPaused = owner.paused,
                    IsPrepareAll = owner.farPrepareAllTracked,
                    CompletedRmbs = owner.farPrepareAllBatchStart,
                    TotalRmbs = owner.farPrepareAllInventoryCount,
                    CurrentRmbConditions = owner.farPrepareAllConditionIndex,
                    ConditionsPerRmb = owner.farPrepareAllConditions == null ? 60 : owner.farPrepareAllConditions.Count,
                    GeometryStatus = owner.geometryStatus,
                    PauseRequested = owner.pauseRequested,
                    CancelRequested = owner.cancelRequested,
                    TargetFailed = owner.farPrepareAllTargetFailed,
                    TargetFailureReason = owner.farPrepareAllTargetFailure,
                    Kind = owner.activeJobKind,
                    Operation = owner.activeOperation.ToString(),
                    CurrentResource = owner.currentResource,
                    CurrentStage = owner.currentStage,
                    CacheStatus = owner.currentCacheStatus,
                    Outcome = owner.latestStatus,
                    Details = owner.latestOutcomeDetail + "\n" + (owner.activeMetrics != null ? owner.activeMetrics.Detail : owner.latestDetail),
                    WorkerStageDetails = owner.workerStageDetails,
                    Completed = owner.farPrepareAllTracked
                        ? owner.farPrepareAllCompleted
                        : owner.succeededItems + owner.skippedItems + owner.failedItems,
                    Total = owner.farPrepareAllTracked ? owner.farPrepareAllTotal : owner.totalItems,
                    Succeeded = owner.farPrepareAllTracked ? owner.farPrepareAllSucceeded : owner.succeededItems,
                    Skipped = owner.farPrepareAllTracked ? owner.farPrepareAllSkipped : owner.skippedItems,
                    Failed = owner.farPrepareAllTracked ? owner.farPrepareAllFailed : owner.failedItems,
                    StageCompleted = owner.stageCompleted,
                    StageTotal = owner.stageTotal,
                    Operations = owner.operationCount,
                    WorkerCpuMilliseconds = owner.workerActiveMilliseconds,
                    ManagedBytes = owner.managedBytes,
                    ManagedPeakBytes = owner.managedPeakBytes,
                    CacheBytes = owner.activeMetrics != null
                        ? owner.activeMetrics.CacheBytesBefore
                        : owner.lastCacheBytes,
                    CacheScope = owner.activeCacheScope,
                    ElapsedSeconds = owner.activeClock.Seconds,
                };
            }
            finally
            {
                Monitor.Exit(owner.statusGate);
            }
        }

        public static string GetCacheDetails()
        {
            return PocCache.BuildDetails();
        }

        /// <summary>
        /// The "Prepare all (textures, Array, FAR)" transaction lives in the
        /// texture cooker and drives the Array and FAR jobs sequentially. It
        /// must start exactly one job per stage even though its own cross-job
        /// flag stays raised for the whole transaction, so it announces the
        /// stage it is about to start and that one call consumes the
        /// permission. Any other caller is still rejected while prepare-all
        /// runs.
        /// </summary>
        private static string prepareAllPipelineStage;

        internal static void BeginPrepareAllPipelineStage(string jobKind)
        {
            prepareAllPipelineStage = jobKind;
        }

        internal static void CancelPrepareAllPipelineStage(string jobKind)
        {
            if (string.Equals(prepareAllPipelineStage, jobKind, StringComparison.Ordinal))
                prepareAllPipelineStage = null;
        }

        private static bool ConsumePrepareAllPipelinePermission(string jobKind)
        {
            if (prepareAllPipelineStage != null &&
                string.Equals(prepareAllPipelineStage, jobKind, StringComparison.Ordinal))
            {
                prepareAllPipelineStage = null;
                return true;
            }
            return false;
        }

        /// <summary>
        /// A downstream cache may only be switched on when it was built from the
        /// texture generation and variant the runtime is serving now.
        /// </summary>
        public static bool TryGateArrayEnable(out string reason)
        {
            PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                PortableRuntimeV2PreparationDependency.Load(TexturePrepareRoot);
            PortableRuntimeV2PreparationDependency.Evaluation evaluation =
                PortableRuntimeV2PreparationDependency.Evaluate(snapshot, null, null,
                    PortableRuntimeV2PreparationDependency.EffectiveVariant);
            if (evaluation.Array.State == PortableRuntimeV2PreparationDependency.StageState.Ready)
            {
                reason = null;
                return true;
            }
            reason = "Array cannot be enabled: " + evaluation.Array.Reason +
                ". Rebuild it in Device Array preparation for the current textures.";
            return false;
        }

        public static bool TryGateFarEnable(out string reason)
        {
            PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                PortableRuntimeV2PreparationDependency.Load(TexturePrepareRoot);
            PortableRuntimeV2PreparationDependency.Evaluation evaluation =
                PortableRuntimeV2PreparationDependency.Evaluate(snapshot, null, null,
                    PortableRuntimeV2PreparationDependency.EffectiveVariant);
            if (evaluation.Far.State == PortableRuntimeV2PreparationDependency.StageState.Ready)
            {
                reason = null;
                return true;
            }
            reason = "FAR cannot be enabled: " + evaluation.Far.Reason +
                ". Rebuild it in FAR shared-cache preparation for the current textures.";
            return false;
        }

        public static bool TryStartArrayJob(JobOperation operation, out string error)
        {
            return TryStartJob("array", operation, null, out error);
        }

        public static bool TryStartFarJob(JobOperation operation, out string error)
        {
            return TryStartJob("far", operation, null, null, out error);
        }

        /// <summary>
        /// A new texture generation invalidates both downstream stages: delete
        /// the Array and FAR caches and return the two switches to stock.
        /// Called only after a texture commit that changed the generation.
        /// </summary>
        public static bool TryInvalidateDownstreamCaches(out string error)
        {
            error = null;
            try
            {
                DeleteCacheRoot(Path.Combine(PocCache.Root, "array-v2"));
                DeleteCacheRoot(PocCache.FarSharedRoot);
                string saveError;
                if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetCombinedModelsArrayEnabled(false, out saveError))
                    error = "Array switch: " + saveError;
                if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetRmbFarLodEnabled(false, out saveError))
                    error = (string.IsNullOrEmpty(error) ? string.Empty : error + "; ") + "FAR switch: " + saveError;
                return string.IsNullOrEmpty(error);
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ":" + e.Message;
                return false;
            }
        }

        private static void DeleteCacheRoot(string path)
        {
            if (!Directory.Exists(path))
                return;
            DirectoryInfo info = new DirectoryInfo(path);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Refusing to delete a reparse-point cache root: " + path);
            Directory.Delete(path, true);
        }

        public static bool TryStartFarConditionJob(
            JobOperation operation,
            ClimateBases climate,
            ClimateSeason season,
            WindowStyle windowStyle,
            out string error)
        {
            if (operation != JobOperation.Prepare && operation != JobOperation.Verify)
            {
                error = "Explicit FAR condition selection is supported for Prepare and Verify only.";
                return false;
            }

            if (!Enum.IsDefined(typeof(ClimateBases), climate) ||
                !Enum.IsDefined(typeof(ClimateSeason), season) ||
                !Enum.IsDefined(typeof(WindowStyle), windowStyle))
            {
                error = "FAR condition must use defined climate, season, and window-style values.";
                return false;
            }

            FarPrepareClimateSample condition = new FarPrepareClimateSample
            {
                Climate = climate,
                Season = season,
                WindowStyle = windowStyle,
                TargetCount = 0,
                BatchStartIndex = 0,
                BatchSize = 0,
            };
            return TryStartJob("far", operation, null, null, condition, out error);
        }

        public static bool TryStartFarConditionRangeJob(
            JobOperation operation,
            ClimateBases climate,
            ClimateSeason season,
            WindowStyle windowStyle,
            int startIndex,
            int batchSize,
            out string error)
        {
            if (operation != JobOperation.Prepare && operation != JobOperation.Verify)
            {
                error = "Explicit FAR condition ranges support Prepare and Verify only.";
                return false;
            }

            if (!Enum.IsDefined(typeof(ClimateBases), climate) ||
                !Enum.IsDefined(typeof(ClimateSeason), season) ||
                !Enum.IsDefined(typeof(WindowStyle), windowStyle))
            {
                error = "FAR condition must use defined climate, season, and window-style values.";
                return false;
            }

            if (startIndex < 0)
            {
                error = "FAR condition range start index must be zero or greater.";
                return false;
            }

            if (batchSize <= 0 || batchSize > MaximumFarConditionBatchTargets)
            {
                error = "FAR condition batch size must be between 1 and " +
                    MaximumFarConditionBatchTargets + " targets.";
                return false;
            }

            FarPrepareClimateSample condition = new FarPrepareClimateSample
            {
                Climate = climate,
                Season = season,
                WindowStyle = windowStyle,
                TargetCount = 0,
                BatchStartIndex = startIndex,
                BatchSize = batchSize,
            };
            return TryStartJob("far", operation, null, null, condition, out error);
        }

        public static bool TryGetFarConditionInventoryCount(out int count, out string error)
        {
            count = 0;
            string[] blockNames;
            if (!TryGetArena2RmbBlockNames(out blockNames, out _, out error))
                return false;

            count = blockNames.Length;
            return count > 0;
        }

        /// <summary>
        /// Prepares every supported climate/season/window condition from the
        /// device's Arena2 inventory, one private RMB and its complete condition
        /// plan at a time. The versioned cursor advances after each durable
        /// outcome. Legacy cursors are reconciled through exact mapping reads.
        /// </summary>
        private static bool TryStartFarPrepareAllWithSourceEpoch(double initializationSeconds, out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "Runtime cooker jobs can only run in Play Mode or a Player.";
                return false;
            }

            if (owner != null && owner.busy)
            {
                error = "Another runtime cooker job is already running.";
                return false;
            }

            if (owner == null)
                Install();
            if (owner == null)
            {
                error = "Runtime cooker is not initialized.";
                return false;
            }

            string[] blockNames;
            int rejectedNames;
            if (!TryGetArena2RmbBlockNames(out blockNames, out rejectedNames, out error))
                return false;

            List<FarPrepareClimateSample> conditions = BuildFarPrepareAllConditionPlan(out error);
            if (conditions == null || conditions.Count == 0)
                return false;

            long total = (long)blockNames.Length * conditions.Count;
            if (total <= 0 || total > int.MaxValue)
            {
                error = "Prepare All FAR work total is outside the bounded progress range.";
                return false;
            }

            string planHash = ComputeFarPrepareAllPlanHash(conditions);
            string inventoryHash = ComputeFarPrepareAllInventoryHash(blockNames);
            FarPrepareAllCheckpointState checkpoint;
            bool hasCheckpoint;
            if (!PocCache.TryReadFarPrepareAllCheckpointScoped(owner.farPrepareAllCacheScope, out checkpoint, out hasCheckpoint, out error))
                return false;

            if (!hasCheckpoint || string.Equals(checkpoint.State, "complete", StringComparison.Ordinal))
            {
                checkpoint = new FarPrepareAllCheckpointState
                {
                    PlanHash = planHash,
                    InventoryHash = inventoryHash,
                    InventoryCount = blockNames.Length,
                    BatchSize = MaximumFarConditionBatchTargets,
                    ConditionIndex = 0,
                    BatchStart = 0,
                    BatchOffset = 0,
                    Completed = 0,
                    Succeeded = 0,
                    Skipped = 0,
                    Failed = 0,
                    State = "starting",
                };
            }
            else if (!ValidateFarPrepareAllCheckpoint(
                    checkpoint, planHash, inventoryHash, blockNames.Length, conditions.Count, out error))
            {
                return false;
            }

            PortableRuntimeV2PreparationDependency.Snapshot farArrayDependency =
                PortableRuntimeV2PreparationDependency.Load(PocCache.Root);
            bool arraySourceChanged =
                !string.Equals(checkpoint.ArrayGeneration, farArrayDependency.ArrayGeneration, StringComparison.Ordinal) ||
                !string.Equals(checkpoint.ArrayVariant, farArrayDependency.ArraySourceVariant, StringComparison.Ordinal);
            if (checkpoint.Schema == 1 || arraySourceChanged ||
                !string.Equals(checkpoint.SourceEpoch, owner.farPreparationSourceEpoch, StringComparison.Ordinal))
            {
                string legacyPath = Path.Combine(PocCache.ScopeRoot(owner.farPrepareAllCacheScope), "far-prepare-all-state.txt");
                string retained = legacyPath + (checkpoint.Schema == 1 ? ".condition-major-v1" : ".previous-source-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                try { if (File.Exists(legacyPath) && !File.Exists(retained)) File.Copy(legacyPath, retained); }
                catch (Exception exception) { error = "Cannot preserve legacy checkpoint: " + exception.Message; return false; }
                checkpoint = new FarPrepareAllCheckpointState { PlanHash = planHash, InventoryHash = inventoryHash,
                    InventoryCount = blockNames.Length, BatchSize = 1, State = "running",
                    SourceEpoch = owner.farPreparationSourceEpoch,
                    ArrayGeneration = farArrayDependency.ArrayGeneration,
                    ArrayVariant = farArrayDependency.ArraySourceVariant };
                owner.AddJournal(arraySourceChanged
                    ? "Source Array changed; full FAR rebuild from the first RMB."
                    : "Reconciling exact mappings from the first RMB; legacy or changed source cursor retained, unknown skips retried.");
            }
            owner.farPrepareAllBlockNames = blockNames;
            owner.activeClock.Start(checkpoint.ActiveSeconds + initializationSeconds);
            owner.farPrepareAllActive = true;
            owner.farPrepareAllTracked = true;
            owner.farPrepareAllConditions = conditions;
            owner.farPrepareAllPlanHash = planHash;
            owner.farPrepareAllInventoryHash = inventoryHash;
            owner.farPrepareAllArrayGeneration = farArrayDependency.ArrayGeneration;
            owner.farPrepareAllArrayVariant = farArrayDependency.ArraySourceVariant;
            owner.farPrepareAllInventoryCount = blockNames.Length;
            owner.farPrepareAllBatchSize = 1;
            owner.farPrepareAllConditionIndex = checkpoint.ConditionIndex;
            owner.farPrepareAllBatchStart = checkpoint.BatchStart;
            owner.farPrepareAllBatchOffset = checkpoint.BatchOffset;
            owner.farPrepareAllCompleted = checkpoint.Completed;
            owner.farPrepareAllSucceeded = checkpoint.Succeeded;
            owner.farPrepareAllSkipped = checkpoint.Skipped;
            owner.farPrepareAllFailed = checkpoint.Failed;
            owner.farPrepareAllTargetFailed = false;
            owner.farPrepareAllTargetFailure = null;
            owner.farPrepareAllTotal = (int)total;
            owner.farPrepareAllLastState = "running";

            if (!owner.WriteFarPrepareAllCheckpoint("running", out error))
            {
                owner.farPrepareAllActive = false;
                owner.farPrepareAllLastState = "checkpoint write failed";
                return false;
            }

            if (!owner.StartNextFarPrepareAllBatch(out error))
            {
                owner.farPrepareAllActive = false;
                owner.farPrepareAllLastState = "start failed; resumable checkpoint retained";
                owner.WriteFarPrepareAllCheckpoint("interrupted", out _);
                return false;
            }

            Debug.Log("[PRV2 COOKER POC] Prepare All FAR started; inventory=" + blockNames.Length +
                " conditions=" + conditions.Count + " work=" + total + " rejectedInventoryNames=" + rejectedNames +
                " traversal=RMB-major conditionsPerRmb=" + conditions.Count + " resume=" +
                (checkpoint.Completed > 0 ? "yes" : "no") + "; validated FAR cache records are reused.");
            return true;
        }

        private static List<FarPrepareClimateSample> BuildFarPrepareAllConditionPlan(out string error)
        {
            error = null;
            Array climates = Enum.GetValues(typeof(ClimateBases));
            Array seasons = Enum.GetValues(typeof(ClimateSeason));
            Array windows = Enum.GetValues(typeof(WindowStyle));
            List<FarPrepareClimateSample> result = new List<FarPrepareClimateSample>(
                climates.Length * seasons.Length * windows.Length);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
            for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
            for (int windowIndex = 0; windowIndex < windows.Length; windowIndex++)
            {
                ClimateBases climate = (ClimateBases)climates.GetValue(climateIndex);
                ClimateSeason season = (ClimateSeason)seasons.GetValue(seasonIndex);
                WindowStyle windowStyle = (WindowStyle)windows.GetValue(windowIndex);
                if (!Enum.IsDefined(typeof(ClimateBases), climate) ||
                    !Enum.IsDefined(typeof(ClimateSeason), season) ||
                    !Enum.IsDefined(typeof(WindowStyle), windowStyle))
                {
                    error = "The FAR condition plan contains an undefined game climate, season, or window style.";
                    return null;
                }

                string key = ((int)climate).ToString(CultureInfo.InvariantCulture) + "/" +
                    ((int)season).ToString(CultureInfo.InvariantCulture) + "/" +
                    ((int)windowStyle).ToString(CultureInfo.InvariantCulture);
                if (!seen.Add(key))
                    continue;
                result.Add(new FarPrepareClimateSample
                {
                    Climate = climate,
                    Season = season,
                    WindowStyle = windowStyle,
                    TargetCount = 0,
                    BatchStartIndex = 0,
                    BatchSize = 0,
                });
            }

            result.Sort((left, right) =>
            {
                int climate = ((int)left.Climate).CompareTo((int)right.Climate);
                if (climate != 0) return climate;
                int season = ((int)left.Season).CompareTo((int)right.Season);
                return season != 0 ? season : ((int)left.WindowStyle).CompareTo((int)right.WindowStyle);
            });
            if (result.Count == 0)
                error = "No supported FAR climate/season/window conditions were found.";
            return result;
        }

        private static string ComputeFarPrepareAllPlanHash(List<FarPrepareClimateSample> conditions)
        {
            List<string> parts = new List<string>
            {
                "PortableRuntimeV2.FarPrepareAll.v2.SharedGeometryPack1",
                MaximumFarConditionBatchTargets.ToString(CultureInfo.InvariantCulture),
                FarSimplifierSemantic,
                FarRecordSchema.ToString(CultureInfo.InvariantCulture),
                FarTargetRatioSearchSemantic,
                FarEdgeScaleSearchSemantic,
                MaximumFarSimplifierInputTriangles.ToString(CultureInfo.InvariantCulture),
                MaximumFarSimplifierIterations.ToString(CultureInfo.InvariantCulture),
                MaximumFarSimplifierAttempts.ToString(CultureInfo.InvariantCulture),
                MinimumSilhouetteIou.ToString("R", CultureInfo.InvariantCulture),
                QualitySettings.activeColorSpace.ToString(),
            };
            for (int i = 0; i < conditions.Count; i++)
                parts.Add((int)conditions[i].Climate + "/" + (int)conditions[i].Season + "/" + (int)conditions[i].WindowStyle);
            return HashParts(parts.ToArray()).ToString("X16", CultureInfo.InvariantCulture);
        }

        private static string ComputeFarPrepareAllInventoryHash(string[] blockNames)
        {
            List<string> parts = new List<string>(blockNames.Length + 1)
            {
                "PortableRuntimeV2.Arena2RmbInventory.v1",
            };
            for (int i = 0; i < blockNames.Length; i++)
                parts.Add(blockNames[i]);
            return HashParts(parts.ToArray()).ToString("X16", CultureInfo.InvariantCulture);
        }

        private static bool ValidateFarPrepareAllCheckpoint(
            FarPrepareAllCheckpointState checkpoint,
            string planHash,
            string inventoryHash,
            int inventoryCount,
            int conditionCount,
            out string error)
        {
            error = null;
            if (checkpoint == null || !string.Equals(checkpoint.PlanHash, planHash, StringComparison.Ordinal) ||
                !string.Equals(checkpoint.InventoryHash, inventoryHash, StringComparison.Ordinal) ||
                checkpoint.InventoryCount != inventoryCount ||
                (checkpoint.Schema == 1 ? checkpoint.BatchSize != MaximumFarConditionBatchTargets : checkpoint.BatchSize != 1))
            {
                error = "Saved Prepare All FAR checkpoint does not match the current Arena2 inventory or supported condition plan; it was preserved unchanged.";
                return false;
            }

            if (checkpoint.Schema == 2)
            {
                long covered = (long)checkpoint.BatchStart * conditionCount + checkpoint.ConditionIndex;
                if (checkpoint.BatchStart > inventoryCount || checkpoint.ConditionIndex >= conditionCount ||
                    checkpoint.BatchOffset != 0 || checkpoint.Completed != covered ||
                    checkpoint.Succeeded + (long)checkpoint.Skipped != covered ||
                    (checkpoint.BatchStart == inventoryCount && checkpoint.ConditionIndex != 0) ||
                    double.IsNaN(checkpoint.ActiveSeconds) || double.IsInfinity(checkpoint.ActiveSeconds) || checkpoint.ActiveSeconds < 0)
                { error = "Invalid RMB-major checkpoint; retained unchanged."; return false; }
                return true;
            }
            long total = (long)inventoryCount * conditionCount;
            long expectedCompleted = (long)checkpoint.ConditionIndex * inventoryCount +
                checkpoint.BatchStart + checkpoint.BatchOffset;
            int currentBatchCapacity = checkpoint.BatchStart < inventoryCount
                ? Math.Min(checkpoint.BatchSize, inventoryCount - checkpoint.BatchStart)
                : 0;
            if (checkpoint.ConditionIndex < 0 || checkpoint.ConditionIndex > conditionCount ||
                checkpoint.BatchStart < 0 || checkpoint.BatchStart > inventoryCount ||
                checkpoint.BatchOffset < 0 || checkpoint.BatchOffset >= checkpoint.BatchSize ||
                (checkpoint.BatchStart % checkpoint.BatchSize) != 0 ||
                checkpoint.BatchOffset >= currentBatchCapacity ||
                checkpoint.Completed < 0 || checkpoint.Completed > total ||
                checkpoint.Succeeded < 0 || checkpoint.Skipped < 0 || checkpoint.Failed < 0 ||
                (long)checkpoint.Succeeded + checkpoint.Skipped + checkpoint.Failed != checkpoint.Completed ||
                checkpoint.Completed != expectedCompleted ||
                (checkpoint.ConditionIndex == conditionCount && checkpoint.Completed != total) ||
                (checkpoint.ConditionIndex < conditionCount && checkpoint.BatchStart >= inventoryCount))
            {
                error = "Saved Prepare All FAR checkpoint is outside its bounded cursor or progress limits; it was preserved unchanged.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Reconstructs and validates the bounded FAR source signature against
        /// an existing device cache record. A miss never starts the simplifier;
        /// the returned mesh is made only from a record that passes the
        /// cooker's structural, hash, bounds, ratio, and silhouette gates.
        /// </summary>
        private static bool TryCreateFarCandidateFromSourceMap(
            Mesh source,
            int[] textureKeys,
            string blockName,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            DaggerfallMesh daggerfallMesh,
            out Mesh candidate,
            out string detail)
        {
            candidate = null;
            detail = null;
            if (source == null || textureKeys == null || daggerfallMesh == null)
                return false;
            long fastStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            string root = PocCache.FarSharedRoot;
            ulong sourceHash = ComputeFarSourceKeyHash(source);
            ulong auxHash = ComputeFarSourceKeyAux(
                textureKeys, archiveCount, archiveCapOnly, genericWindowEmissionSlotMask,
                (int)daggerfallMesh.Climate, (int)daggerfallMesh.Season, (int)daggerfallMesh.WindowStyle);
            PortableRuntimeV2FarPackStore.ConditionMapping mapping;
            string error;
            if (!PortableRuntimeV2FarPackStore.TryResolveSourceMapping(
                    root, sourceHash, auxHash, out mapping, out error) || mapping == null)
                return false;
            if (string.IsNullOrEmpty(mapping.GeometryPayloadId) ||
                string.IsNullOrEmpty(mapping.ColorPayloadId))
                return false;

            string meshKey = mapping.GeometryPayloadId + ":" + mapping.ColorPayloadId;
            Mesh cachedMesh;
            if (farMeshCache.TryGetValue(meshKey, out cachedMesh) && cachedMesh != null)
            {
                candidate = cachedMesh;
                detail = "source-map=mesh-cache mapped=" + mapping.GeometryPayloadId.Substring(0, 12);
                LogFarFast(blockName, fastStarted, "cache");
                return true;
            }

            byte[] geometryBytes;
            byte[] colorBytes;
            bool decodedHit = PortableRuntimeV2FarPackStore.TryReadDecodedPayloads(
                root, mapping.GeometryPayloadId, mapping.ColorPayloadId,
                out geometryBytes, out colorBytes);
            if (!decodedHit)
            {
                bool geometryHit;
                bool colorHit;
                if (!PortableRuntimeV2FarPackStore.TryReadPayload(
                        root, mapping.GeometryPayloadId, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                        out geometryBytes, out geometryHit, out error) || !geometryHit ||
                    !PortableRuntimeV2FarPackStore.TryReadPayload(
                        root, mapping.ColorPayloadId, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                        out colorBytes, out colorHit, out error) || !colorHit)
                    return false;
                PortableRuntimeV2FarPackStore.AppendDecodedPayloads(
                    root, mapping.GeometryPayloadId, mapping.ColorPayloadId,
                    geometryBytes, colorBytes);
            }
            PortableRuntimeV2FarSharedGeometryPayload geometry;
            if (!PortableRuntimeV2FarSharedResourceCodec.TryDeserializeGeometryTrusted(
                    geometryBytes, out geometry, out error))
                return false;
            Color32[] colors;
            if (!PortableRuntimeV2FarSharedResourceCodec.TryDeserializeColors(
                    colorBytes, geometry.VertexCount, out colors, out error))
                return false;
            Mesh mesh;
            try
            {
                mesh = PortableRuntimeV2FarSharedResourceCodec.CreateMeshTrusted(
                    geometry, colors,
                    "FarSharedFast_" + (mapping.GeometryPayloadId ?? "unknown").Substring(0, 12));
            }
            catch
            {
                return false;
            }
            if (mesh == null)
                return false;
            if (ComputeMeshHash(mesh) != mapping.CandidateMeshHash)
            {
                Destroy(mesh);
                return false;
            }
            try { mesh.UploadMeshData(true); } catch { }
            if (farMeshCache.Count < MaximumCachedFarMeshes)
            {
                farMeshCache[meshKey] = mesh;
                farMeshCacheBytes[meshKey] = EstimateFarMeshBytes(geometry, mesh);
                sharedFarMeshes.Add(mesh);
            }
            candidate = mesh;
            detail = "source-map=hit mapped=" + mapping.GeometryPayloadId.Substring(0, 12) +
                " decoded=" + (decodedHit ? "hit" : "miss") +
                " archiveCount=" + archiveCount.ToString(CultureInfo.InvariantCulture);
            LogFarFast(blockName, fastStarted, decodedHit ? "decoded" : "pack");
            return true;
        }

        /// <summary>
        /// Bounded estimate of one cached FAR mesh, mirroring the arrays that
        /// PortableRuntimeV2FarSharedResourceCodec uploads. Used only by the
        /// memory census; never reads mesh arrays back from the GPU.
        /// </summary>
        private static long EstimateFarMeshBytes(
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Mesh mesh)
        {
            if (geometry.Vertices == null)
                return 0;
            long vertices = geometry.Vertices.Length;
            long indices = geometry.Indices == null ? 0 : geometry.Indices.Length;
            int indexBytes = mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2;
            return vertices * (12 + 12 + 4) + indices * indexBytes;
        }

        private static void LogFarFast(string blockName, long started, string mode)        {
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency;
            if (ms >= 20.0)
            {
                UnityEngine.Debug.Log("[PRV2 LOAD] far-fast block=" + (blockName ?? "<empty>") +
                    " mode=" + mode +
                    " ms=" + ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        private static ulong ComputeFarSourceKeyHash(Mesh source)
        {
            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Color32[] colors = source.colors32;
            int[] indices = source.GetTriangles(0, true);
            return ComputeMeshHashStreams(vertices, normals, colors, indices);
        }

        private static ulong ComputeFarSourceKeyAux(
            int[] textureKeys,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            int climate,
            int season,
            int windowStyle)
        {
            ulong hash = 1469598103934665603UL;
            HashRef(ref hash, "PRV2.FAR.SourceMap.v1");
            HashRef(ref hash, FarSimplifierSemantic);
            HashRef(ref hash, FarTargetRatioSearchSemantic);
            HashRef(ref hash, FarEdgeScaleSearchSemantic);
            HashRef(ref hash, MaximumFarSimplifierInputTriangles);
            HashRef(ref hash, MaximumFarSimplifierIterations);
            HashRef(ref hash, MaximumFarSimplifierAttempts);
            HashRef(ref hash, MaximumFarAlternateEdgeCandidates);
            HashRef(ref hash, MaximumExactGeometryFarTriangles);
            HashRef(ref hash, MaximumFarTextureArchives);
            HashRef(ref hash, MinimumSilhouetteIou.ToString("R", CultureInfo.InvariantCulture));
            HashRef(ref hash, archiveCount);
            HashRef(ref hash, archiveCapOnly ? 1 : 0);
            HashRef(ref hash, (long)genericWindowEmissionSlotMask);
            HashRef(ref hash, climate);
            HashRef(ref hash, season);
            HashRef(ref hash, windowStyle);
            HashRef(ref hash, textureKeys.Length);
            for (int i = 0; i < textureKeys.Length; i++)
                HashRef(ref hash, textureKeys[i]);
            HashRef(ref hash, FarEdgeScaleDenominators.Length);
            for (int i = 0; i < FarEdgeScaleDenominators.Length; i++)
                HashRef(ref hash, FarEdgeScaleDenominators[i]);
            HashRef(ref hash, OrdinaryFarTargetTriangleRatios.Length);
            for (int i = 0; i < OrdinaryFarTargetTriangleRatios.Length; i++)
                HashRef(ref hash, OrdinaryFarTargetTriangleRatios[i]);
            HashRef(ref hash, ComplexFarTargetTriangleRatios.Length);
            for (int i = 0; i < ComplexFarTargetTriangleRatios.Length; i++)
                HashRef(ref hash, ComplexFarTargetTriangleRatios[i]);
            return hash;
        }

        private static void HashRef(ref ulong hash, string value)
        {
            hash ^= (ulong)(value == null ? 0 : value.Length);
            hash *= 1099511628211UL;
            if (value == null)
                return;
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= 1099511628211UL;
            }
        }

        private static void HashRef(ref ulong hash, int value)
        {
            HashRef(ref hash, (long)value);
        }

        private static void HashRef(ref ulong hash, uint value)
        {
            HashRef(ref hash, (long)value);
        }

        private static void HashRef(ref ulong hash, long value)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    hash ^= (byte)(value >> (i * 8));
                    hash *= 1099511628211UL;
                }
            }
        }

        private static void HashRef(ref ulong hash, float value)
        {
            HashRef(ref hash, (long)BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        private static void HashRef(ref ulong hash, bool value)
        {
            HashRef(ref hash, value ? 1L : 0L);
        }

        private static void RecordFarSourceMapping(
            Mesh source,
            int[] textureKeys,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            DaggerfallMesh daggerfallMesh,
            string mappingId)
        {
            try
            {
                if (source == null || textureKeys == null || daggerfallMesh == null ||
                    string.IsNullOrEmpty(mappingId))
                    return;
                PortableRuntimeV2FarPackStore.AppendSourceMapping(
                    PocCache.FarSharedRoot,
                    ComputeFarSourceKeyHash(source),
                    ComputeFarSourceKeyAux(
                        textureKeys, archiveCount, archiveCapOnly, genericWindowEmissionSlotMask,
                        (int)daggerfallMesh.Climate, (int)daggerfallMesh.Season,
                        (int)daggerfallMesh.WindowStyle),
                    mappingId);
            }
            catch
            {
                // A shortcut that cannot be persisted only costs rebuild time.
            }
        }

        internal static bool TryCreateDeviceCacheFarCandidate(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            out Mesh candidate,
            out string detail)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Candidate))
            {
#endif

            candidate = null;
            detail = null;
            if (target == null)
            {
                detail = "FAR cache target is unavailable";
                return false;
            }

            Mesh source;
            Material[] materials;
            int[] textureKeys;
            string blockName;
            bool archiveCapOnly;
            ulong genericWindowEmissionSlotMask;
            string sourceError;
            long sourceStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!target.TryGetDeviceCacheFarSource(
                    out source,
                    out materials,
                    out textureKeys,
                    out blockName,
                    out archiveCapOnly,
                    out genericWindowEmissionSlotMask,
                    out sourceError))
            {
                detail = sourceError ?? "FAR source eligibility rejected";
                return false;
            }
            double sourceMs = (System.Diagnostics.Stopwatch.GetTimestamp() - sourceStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;

            if (!TryNormalizeFarPocBlock(blockName, out _))
            {
                detail = "device cache target is not a safe Arena2 RMB identity: " + (blockName ?? "<empty>");
                return false;
            }

            DaggerfallMesh daggerfallMesh = target.GetComponent<DaggerfallMesh>();
            int archiveCount = CountClimateResolvedArchives(textureKeys, daggerfallMesh);
            if (archiveCount > MaximumFarTextureArchives)
            {
                detail = "device cache source exceeds the FAR archive cap; archiveCount=" + archiveCount;
                return false;
            }

            Mesh fastCandidate;
            string fastDetail;
            if (TryCreateFarCandidateFromSourceMap(
                    source, textureKeys, blockName, archiveCount, archiveCapOnly,
                    genericWindowEmissionSlotMask, daggerfallMesh,
                    out fastCandidate, out fastDetail))
            {
                candidate = fastCandidate;
                detail = fastDetail;
                return true;
            }

            if (!RuntimeFarVerifyEnabled)
            {
                /* The verify path re-derives the proxy from the source mesh and
                 * checks it against the device cache: 136-667 ms on the main
                 * thread for one cold block, and it cannot publish anything, so
                 * the same block pays again on the next visit.  Only the pack
                 * path above produces a proxy cheaply; an unprepared block
                 * stays stock instead of freezing the frame. */
                detail = "runtime FAR verify path disabled; block=" +
                         (blockName ?? "<empty>");
                if (farSkipTraceCount < 40)
                {
                    farSkipTraceCount++;
                    UnityEngine.Debug.Log("[PRV2 FARTRACE] skip=verify block=" +
                        (blockName ?? "<empty>"));
                }
                return false;
            }

            string outcome;
            long outputBytes;
            long targetStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            bool cacheAccepted = ProcessFarTarget(
                target,
                source,
                materials,
                textureKeys,
                blockName,
                archiveCount,
                archiveCapOnly,
                genericWindowEmissionSlotMask,
                null, // Do not derive the runtime cache candidate from a PC-cooked partial proxy.
                JobOperation.Verify,
                true,
                null,
                out outcome,
                out detail,
                out outputBytes,
                out candidate);
            double targetMs = (System.Diagnostics.Stopwatch.GetTimestamp() - targetStarted) *
                1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (sourceMs + targetMs >= 50.0)
            {
                UnityEngine.Debug.Log("[PRV2 LOAD] far-candidate block=" + (blockName ?? "<empty>") +
                    " sourceMs=" + sourceMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                    " targetMs=" + targetMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            }
            if (!cacheAccepted || candidate == null)
            {
                if (candidate != null)
                {
                    Destroy(candidate);
                    candidate = null;
                }
                if (string.IsNullOrEmpty(detail))
                    detail = outcome ?? "FAR device cache record rejected";
                return false;
            }

            candidate.name = "DeviceGeneratedFarProxy_" + blockName;
            return true;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool TryStartJob(string jobKind, JobOperation operation, string requestedBlock, out string error)
        {
            return TryStartJob(jobKind, operation, requestedBlock, null, null, out error);
        }

        private static bool TryStartJob(string jobKind, JobOperation operation, string requestedBlock, string cacheScope, out string error)
        {
            return TryStartJob(jobKind, operation, requestedBlock, cacheScope, null, out error);
        }

        private static bool TryStartJob(
            string jobKind,
            JobOperation operation,
            string requestedBlock,
            string cacheScope,
            FarPrepareClimateSample explicitCondition,
            out string error)
        {
            error = null;
            if (jobKind == "far" && !string.IsNullOrEmpty(requestedBlock))
            {
                string normalizedBlock;
                if (!TryNormalizeFarPocBlock(requestedBlock, out normalizedBlock))
                {
                    error = "Expected an Arena2 RMB name with exactly eight ASCII letters or digits.";
                    return false;
                }
                requestedBlock = normalizedBlock;
            }

            if (!Application.isPlaying)
            {
                error = "Runtime cooker jobs can only run in Play Mode or a Player.";
                return false;
            }

            if (owner == null)
                Install();
            if (owner == null)
            {
                error = "Runtime cooker is not initialized.";
                return false;
            }

            owner.ReapQuarantinedFarWorker();
            Task quarantinedWorker = Interlocked.CompareExchange(
                ref owner.quarantinedFarWorkerTask, null, null);
            if (quarantinedWorker != null)
            {
                error = "A prior FAR worker did not stop after cancellation; this cooker remains disabled until that worker exits or the game restarts.";
                return false;
            }

            if (owner.busy)
            {
                error = "Another runtime cooker job is already running.";
                return false;
            }
            if (PortableRuntimeV2TextureCookJob.GetStatus().IsRunning)
            {
                error = "The ASTC texture cooker is running; wait for it to finish.";
                return false;
            }
            if (PortableRuntimeV2TextureCookJob.IsPreparingAll &&
                !ConsumePrepareAllPipelinePermission(jobKind))
            {
                error = "Prepare all (textures, Array, FAR) is running.";
                return false;
            }

            lock (owner.statusGate)
            {
                if (!owner.farPrepareAllActive || !string.Equals(jobKind, "far", StringComparison.Ordinal))
                    owner.farPrepareAllTracked = false;
                owner.busy = true;
                owner.pauseRequested = false;
                owner.paused = false;
                owner.cancelRequested = false;
                owner.activeJobKind = jobKind;
                if(jobKind=="array"){owner.arraySessionFresh=nextArrayFresh;owner.arrayResumeRequested=nextArrayResume;}
                owner.activeOperation = operation;
                owner.activeCacheScope = cacheScope;
                owner.currentResource = jobKind == "array" ? "four CombinedModels identities" :
                    explicitCondition != null
                        ? "Arena2 RMB inventory " + explicitCondition.Climate + "/" +
                            explicitCondition.Season + "/" + explicitCondition.WindowStyle
                        :
                    string.IsNullOrEmpty(requestedBlock) ? "Arena2 RMB inventory" : requestedBlock + ".RMB";
                owner.currentStage = "starting bounded " + operation.ToString().ToLowerInvariant() + " job";
                owner.currentCacheStatus = "checking " + PocCache.TotalBytes().ToString(CultureInfo.InvariantCulture) + " persisted bytes";
                owner.completedItems = 0;
                owner.totalItems = jobKind == "array" ? SliceCount :
                    string.IsNullOrEmpty(requestedBlock) ? 0 : 1;
                owner.succeededItems = 0;
                owner.skippedItems = 0;
                owner.failedItems = 0;
                owner.stageCompleted = 0;
                owner.stageTotal = 0;
                owner.operationCount = 0;
                owner.workerActiveMilliseconds = 0;
                owner.workerStageDetails = string.Empty;
                owner.managedBytes = GC.GetTotalMemory(false);
                owner.managedPeakBytes = owner.managedBytes;
                owner.activeWorker = null;
                if (!owner.farPrepareAllActive) owner.activeClock.Start();
                owner.jobStartedAt = Time.realtimeSinceStartupAsDouble;
                owner.lastElapsedSeconds = 0d;
                owner.latestDetail = string.Empty;
                owner.activeMetrics = null;
                owner.latestStatus = operation.ToString().ToLowerInvariant() + " queued; no output is complete yet";
            }
            if (!owner.farPrepareAllActive) owner.BeginJournalSession();
            owner.WriteResumeCheckpoint("running");
            IEnumerator job = jobKind == "array" ? owner.RunArrayJob(operation)
                : owner.RunFarJob(requestedBlock, operation, cacheScope, explicitCondition);
#if UNITY_EDITOR
            if (editorJobScheduler != null) editorJobScheduler(job);
            else
#endif
                owner.StartCoroutine(jobKind=="array"&&!LegacyArrayMode ? new FarCoroutineStepper(job) : WrapFarJobForScheduling(jobKind, job));
            return true;
        }

        public static bool RequestPause()
        {
            if (owner == null || !owner.busy || owner.cancelRequested) return false;
            owner.pauseRequested = true;
            owner.latestStatus = "pause requested; stopping at the next bounded checkpoint";
            owner.editorConditionPipeline?.RequestPause();
            FarWorkerControl worker = Interlocked.CompareExchange(ref owner.activeWorker, null, null);
            if (worker != null)
                worker.RequestPause();
            owner.WriteResumeCheckpoint("pause-requested");
            return true;
        }

        public static bool Resume()
        {
            if (owner == null || !owner.busy || (!owner.pauseRequested && !owner.paused)) return false;
            owner.pauseRequested = false;
            owner.activeClock.Resume();
            owner.paused = false;
            owner.latestStatus = owner.activeOperation.ToString().ToLowerInvariant() + " resumed at a bounded checkpoint";
            owner.editorConditionPipeline?.Resume();
            FarWorkerControl worker = Interlocked.CompareExchange(ref owner.activeWorker, null, null);
            if (worker != null)
                worker.Resume();
            owner.WriteResumeCheckpoint("running");
            return true;
        }

        public static bool RequestCancel()
        {
            if (owner == null || !owner.busy) return false;
            owner.cancelRequested = true;
            owner.pauseRequested = false;
            owner.latestStatus = "cancel requested; stopping at the next bounded checkpoint";
            owner.editorConditionPipeline?.Cancel();
            FarWorkerControl worker = Interlocked.CompareExchange(ref owner.activeWorker, null, null);
            if (worker != null)
                worker.Cancel();
            owner.WriteResumeCheckpoint("cancel-requested");
            return true;
        }

        private bool StartNextFarPrepareAllBatch(out string error)
        {
            error = null;
            if (!farPrepareAllActive || farPrepareAllConditions == null)
            {
                error = "Prepare All FAR has no active condition plan.";
                return false;
            }

            if (farPrepareAllBatchStart >= farPrepareAllInventoryCount)
            {
                farPrepareAllActive = false;
                activeClock.Stop();
                currentStage = "all FAR RMBs complete";
                latestStatus = "FAR preparation complete";
                AddJournal(latestStatus);
                string fingerprint;
                string dependencyError;
                if (PortableRuntimeV2PreparationDependency.TryComputeFileSetFingerprint(
                        PocCache.FarSharedRoot, out fingerprint, out dependencyError) &&
                    PortableRuntimeV2PreparationDependency.TryRecordFar(
                        PocCache.Root, fingerprint, out dependencyError))
                    AddJournal("FAR dependency recorded: generation=" + fingerprint);
                else
                    AddJournal("FAR dependency record failed: " + dependencyError);
                return WriteFarPrepareAllCheckpoint("complete", out error);
            }
            if (farPrepareAllBlockNames == null || farPrepareAllConditionIndex < 0 ||
                farPrepareAllConditionIndex >= farPrepareAllConditions.Count)
            { error = "Invalid RMB-major preparation cursor"; return false; }
            if (!WriteFarPrepareAllCheckpoint("running", out error)) return false;
            AddJournal("FAR " + (farPrepareAllBatchStart + 1) + "/" +
                farPrepareAllInventoryCount + " " +
                farPrepareAllBlockNames[farPrepareAllBatchStart] + " start");
            // Each RMB is a separate internal job; the pipeline permission is
            // one-shot and must be armed for every internal start.
            BeginPrepareAllPipelineStage("far");
            if (!TryStartJob("far", JobOperation.Prepare,
                    farPrepareAllBlockNames[farPrepareAllBatchStart], farPrepareAllCacheScope, null, out error))
            {
                CancelPrepareAllPipelineStage("far");
                return false;
            }
            return true;
        }

        private void RecordFarPrepareAllTargetOutcome(bool succeeded, bool skipped)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(5,"RecordFarPrepareAllTargetOutcome"))
            {
#endif

            if (!farPrepareAllActive)
                return;

            if (!succeeded && !skipped)
            {
                farPrepareAllFailed++;
                farPrepareAllTargetFailed = true;
                farPrepareAllTargetFailure = currentResource + " · " + currentStage +
                    (string.IsNullOrEmpty(latestOutcomeDetail) ? string.Empty : " · " + latestOutcomeDetail);
                cancelRequested = true; // Do not advance or mark an incomplete target complete.
                latestStatus = "FAR target failed: " + farPrepareAllTargetFailure;
                AddJournal("FAILED " + farPrepareAllTargetFailure + "; stopping, committed records preserved");
                return;
            }
            farPrepareAllCompleted++;
            if (skipped) farPrepareAllSkipped++;
            else farPrepareAllSucceeded++;
            farPrepareAllConditionIndex++;
            if (farPrepareAllConditionIndex == farPrepareAllConditions.Count)
            {
                string completedBlock = farPrepareAllBlockNames[farPrepareAllBatchStart];
                farPrepareAllBatchStart++;
                farPrepareAllConditionIndex = 0;
                AddJournal("FAR " + farPrepareAllBatchStart + "/" +
                    farPrepareAllInventoryCount + " " + completedBlock + " complete");
            }
            if (editorPhase126WriterAcknowledging) { farPrepareAllLastState = "running"; return; }
            if (!WriteFarPrepareAllCheckpoint("running", out string checkpointError))
            {
                latestDetail = checkpointError;
                cancelRequested = true;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private bool WriteFarPrepareAllCheckpoint(string state, out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(7,"WriteFarPrepareAllCheckpoint"))
            {
#endif

            if (!farPrepareAllTracked || string.IsNullOrEmpty(farPrepareAllPlanHash) ||
                string.IsNullOrEmpty(farPrepareAllInventoryHash))
            {
                error = "Prepare All FAR checkpoint identity is unavailable.";
                return false;
            }

            PortableRuntimeV2PreparationDependency.Snapshot farArraySource =
                PortableRuntimeV2PreparationDependency.Load(PocCache.Root);
            FarPrepareAllCheckpointState checkpoint = new FarPrepareAllCheckpointState
            {
                Schema = 2,
                ActiveSeconds = activeClock.Seconds,
                SourceEpoch = farPreparationSourceEpoch,
                ArrayGeneration = string.IsNullOrEmpty(farPrepareAllArrayGeneration)
                    ? farArraySource.ArrayGeneration
                    : farPrepareAllArrayGeneration,
                ArrayVariant = string.IsNullOrEmpty(farPrepareAllArrayVariant)
                    ? farArraySource.ArraySourceVariant
                    : farPrepareAllArrayVariant,
                PlanHash = farPrepareAllPlanHash,
                InventoryHash = farPrepareAllInventoryHash,
                InventoryCount = farPrepareAllInventoryCount,
                BatchSize = farPrepareAllBatchSize,
                ConditionIndex = farPrepareAllConditionIndex,
                BatchStart = farPrepareAllBatchStart,
                BatchOffset = farPrepareAllBatchOffset,
                Completed = farPrepareAllCompleted,
                Succeeded = farPrepareAllSucceeded,
                Skipped = farPrepareAllSkipped,
                Failed = farPrepareAllFailed,
                State = state,
            };
            long writeStarted = Stopwatch.GetTimestamp();
            bool written;
            try { written = PocCache.TryWriteFarPrepareAllCheckpointScoped(checkpoint, farPrepareAllCacheScope, out error); }
            finally { durableCheckpointCalls++; durableCheckpointTicks += Stopwatch.GetTimestamp() - writeStarted; }
            if (written)
                farPrepareAllLastState = state;
            return written;
        
#if UNITY_EDITOR
            }
#endif
}

        private void FinishFarPrepareAllBatch()
        {
            if (!farPrepareAllActive)
                return;

            if (cancelRequested)
            {
                activeClock.Stop();
                farPrepareAllActive = false;
                farPrepareAllLastState = "cancelled; resumable";
                latestStatus = "Prepare All FAR cancelled safely at a target checkpoint. Press Prepare All FAR to resume.";
                string ignored;
                WriteFarPrepareAllCheckpoint("cancelled", out ignored);
                return;
            }

            if (totalItems <= 0 || completedItems < totalItems)
            {
                activeClock.Stop();
                farPrepareAllActive = false;
                farPrepareAllLastState = "interrupted; resumable";
                latestStatus = "Prepare All FAR stopped before the current bounded batch completed; press Prepare All FAR to resume.";
                string ignored;
                WriteFarPrepareAllCheckpoint("interrupted", out ignored);
                return;
            }

            string error;
            if (!StartNextFarPrepareAllBatch(out error))
            {
                activeClock.Stop();
                farPrepareAllActive = false;
                farPrepareAllLastState = "interrupted; resumable";
                latestStatus = "Prepare All FAR stopped; its last verified cache records are preserved.";
                latestDetail = error ?? "Could not continue the next bounded FAR batch.";
                string ignored;
                WriteFarPrepareAllCheckpoint("interrupted", out ignored);
            }
        }

        private void Awake()
        {
            if (owner != null && owner != this)
            {
                Destroy(gameObject);
                return;
            }
            owner = this;
            RegisterCommand();
            Debug.Log("[PRV2 COOKER POC] ready; commands: prv2cook array | prv2cook far | prv2cook status");
        }

        private void Update()
        {
            ReapQuarantinedFarWorker();
            FarWorkerControl worker;
            if (!Monitor.TryEnter(statusGate, 0))
                return;
            try
            {
                worker = activeWorker;
            }
            finally
            {
                Monitor.Exit(statusGate);
            }
            if (worker == null)
                return;

            worker.SampleUnityMemory(
                UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong());
        }

        private void OnDestroy()
        {
            cancelRequested = true;
            pauseRequested = false;
            FarWorkerControl worker = Interlocked.CompareExchange(ref activeWorker, null, null);
            if (worker != null)
                worker.Cancel();
            if (owner == this)
                owner = null;
        }

        private void ReapQuarantinedFarWorker()
        {
            Task task = Interlocked.CompareExchange(ref quarantinedFarWorkerTask, null, null);
            if (task == null || !task.IsCompleted)
                return;

            if (Interlocked.CompareExchange(ref quarantinedFarWorkerTask, null, task) != task)
                return;

            try
            {
                task.GetAwaiter().GetResult();
            }
            catch
            {
                // The quarantined worker's terminal state is diagnostic only;
                // no output from it is eligible for publication.
            }

            FarWorkerControl worker = Interlocked.Exchange(ref quarantinedFarWorker, null);
            if (worker != null)
            {
                worker.Dispose();
                Interlocked.CompareExchange(ref activeWorker, null, worker);
            }
            latestStatus = "stalled FAR worker exited; verified cache records remain available";
        }

        private void QuarantineFarWorker(Task task, FarWorkerControl worker, string reason)
        {
            if (task == null || worker == null)
                return;

            Task existing = Interlocked.CompareExchange(ref quarantinedFarWorkerTask, task, null);
            if (existing != null && !ReferenceEquals(existing, task))
                return;

            Interlocked.Exchange(ref quarantinedFarWorker, worker);
            cancelRequested = true;
            pauseRequested = false;
            paused = false;
            currentStage = "FAR worker quarantined; no candidate was published";
            latestStatus = reason + "; cache writes stopped and new cooker jobs are blocked until the worker exits";
        }

        private static void RegisterCommand()
        {
            ConsoleCommandsDatabase.RegisterCommand(
                CommandName,
                "Opt-in Portable Runtime V2 Array/FAR runtime cooker proof",
                "array | far [RMB_NAME] | far-all | far-condition [prepare|verify] <CLIMATE> <SEASON> <WINDOW_STYLE> [START_INDEX BATCH_SIZE_1_16] | status",
                ExecuteCommand);
        }

        private static string ExecuteCommand(params string[] args)
        {
            if (owner == null)
                return "Runtime cooker POC is not initialized.";
            if (args == null || args.Length == 0 ||
                string.Equals(args[0], "status", StringComparison.OrdinalIgnoreCase))
                return owner.latestStatus + (owner.busy ? " (running)" : string.Empty);
            string operation = args[0].ToLowerInvariant();
            string error;
            bool started;
            if (operation == "array")
                started = TryStartArrayJob(JobOperation.Prepare, out error);
            else if (operation == "far-all")
                started = TryStartFarPrepareAll(out error);
            else if (operation == "far")
            {
                string requestedBlock = args.Length > 1 ? JoinArgs(args, 1) : null;
                started = requestedBlock == null
                    ? TryStartFarJob(JobOperation.Prepare, out error)
                    : TryStartJob("far", JobOperation.Prepare, requestedBlock, out error);
            }
            else if (operation == "far-condition")
            {
                JobOperation conditionOperation = JobOperation.Prepare;
                int conditionArgumentStart = 1;
                if (args.Length == 5 || args.Length == 7)
                {
                    if (!Enum.TryParse(args[1], true, out conditionOperation) ||
                        (conditionOperation != JobOperation.Prepare &&
                         conditionOperation != JobOperation.Verify))
                    {
                        return "Usage: prv2cook far-condition [prepare|verify] <CLIMATE> <SEASON> <WINDOW_STYLE> [START_INDEX BATCH_SIZE_1_16]; range start is zero-based.";
                    }
                    conditionArgumentStart = 2;
                }

                int conditionArgumentCount = args.Length - conditionArgumentStart;
                ClimateBases climate;
                ClimateSeason season;
                WindowStyle windowStyle;
                if ((conditionArgumentCount != 3 && conditionArgumentCount != 5) ||
                    !Enum.TryParse(args[conditionArgumentStart], true, out climate) ||
                    !Enum.IsDefined(typeof(ClimateBases), climate) ||
                    !Enum.TryParse(args[conditionArgumentStart + 1], true, out season) ||
                    !Enum.IsDefined(typeof(ClimateSeason), season) ||
                    !Enum.TryParse(args[conditionArgumentStart + 2], true, out windowStyle) ||
                    !Enum.IsDefined(typeof(WindowStyle), windowStyle))
                {
                    return "Usage: prv2cook far-condition [prepare|verify] <CLIMATE> <SEASON> <WINDOW_STYLE> [START_INDEX BATCH_SIZE_1_16]; range start is zero-based.";
                }
                if (conditionArgumentCount == 5)
                {
                    int startIndex;
                    int batchSize;
                    if (!int.TryParse(args[conditionArgumentStart + 3], NumberStyles.None,
                            CultureInfo.InvariantCulture, out startIndex) ||
                        !int.TryParse(args[conditionArgumentStart + 4], NumberStyles.None,
                            CultureInfo.InvariantCulture, out batchSize))
                    {
                        return "FAR condition ranges require an unsigned zero-based start index and batch size 1-16.";
                    }
                    started = TryStartFarConditionRangeJob(
                        conditionOperation, climate, season, windowStyle, startIndex, batchSize, out error);
                }
                else
                {
                    started = TryStartFarConditionJob(conditionOperation, climate, season, windowStyle, out error);
                }
            }
            else
                return "Usage: prv2cook array | prv2cook far [RMB_NAME] | prv2cook far-condition [prepare|verify] <CLIMATE> <SEASON> <WINDOW_STYLE> [START_INDEX BATCH_SIZE_1_16] | prv2cook status; condition range indexes are zero-based in the normalized Arena2 RMB inventory.";
            if (!started)
                return error;
            return "Runtime cooker POC " + operation + " job started; status is written to the Unity log and persistent cache.";
        }

        internal static bool TryNormalizeFarPocBlock(string requestedBlock, out string normalizedBlock)
        {
            normalizedBlock = null;
            if (string.IsNullOrWhiteSpace(requestedBlock))
                return false;

            string candidate = requestedBlock.Trim();
            if (candidate.EndsWith(".RMB", StringComparison.OrdinalIgnoreCase))
                candidate = candidate.Substring(0, candidate.Length - 4);
            if (candidate.Length != 8)
                return false;

            for (int i = 0; i < candidate.Length; i++)
            {
                char ch = candidate[i];
                if (!((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') ||
                    (ch >= '0' && ch <= '9')))
                    return false;
            }

            normalizedBlock = candidate.ToUpperInvariant();
            return true;
        }

        private static bool TryGetArena2RmbBlockNames(
            out string[] blockNames,
            out int rejectedNames,
            out string error)
        {
            blockNames = Array.Empty<string>();
            rejectedNames = 0;
            error = null;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null)
            {
                error = "Daggerfall Unity must finish content-reader initialization before Arena2 RMB preparation.";
                return false;
            }

            try
            {
                BlocksFile blockFile = dfUnity.ContentReader.BlockFileReader;
                if (blockFile.Count < 0 || blockFile.Count > MaximumFarRmbInventoryRecords)
                {
                    error = "BLOCKS.BSA record count is outside the bounded inventory limit: " + blockFile.Count;
                    return false;
                }

                List<string> found = new List<string>();
                HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < blockFile.Count; i++)
                {
                    if (blockFile.GetBlockType(i) != DFBlock.BlockTypes.Rmb)
                        continue;

                    string sourceName = blockFile.GetBlockName(i);
                    string normalized;
                    if (!TryNormalizeFarPocBlock(sourceName, out normalized))
                    {
                        rejectedNames++;
                        continue;
                    }

                    if (unique.Add(normalized))
                        found.Add(normalized);
                }

                found.Sort(StringComparer.OrdinalIgnoreCase);
                blockNames = found.ToArray();
                if (blockNames.Length == 0)
                {
                    error = "BLOCKS.BSA contains no RMB names accepted by the safe eight-character identity check.";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = "BLOCKS.BSA RMB inventory failed: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool HasExpectedFarPocBlockIdentity(string actualName, string expectedName)
        {
            string normalizedActual;
            return TryNormalizeFarPocBlock(actualName, out normalizedActual) &&
                string.Equals(normalizedActual, expectedName, StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasAnyRendererInHierarchy(GameObject root)
        {
            return root != null && root.GetComponentsInChildren<Renderer>(true).Length > 0;
        }

        private static string JoinArgs(string[] args, int start)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = start; i < args.Length; i++)
            {
                if (i > start) builder.Append(' ');
                builder.Append(args[i]);
            }
            return builder.ToString();
        }

        private IEnumerator SafeCheckpoint()
        {
            string resumeStage = currentStage;
            bool pausedStateSaved = false;
            long now = Stopwatch.GetTimestamp();
            bool batchCheapFarWork = activeJobKind == "far" || (activeJobKind == "array" && !LegacyArrayMode);
#if UNITY_EDITOR
            batchCheapFarWork &= !editorLegacyCheckpointPacing;
#endif
            if (batchCheapFarWork && !checkpointBudget.ShouldYield(now, pauseRequested || cancelRequested))
                yield break;
            checkpointYieldCount++;
            long yieldedAt = now;
#if UNITY_EDITOR
            var yieldedTrace=activeConditionTrace;
            if(yieldedTrace!=null)yieldedTrace.EditorYieldCount++;
#endif
            yield return null;
            checkpointYieldWaitTicks += Stopwatch.GetTimestamp() - yieldedAt;
#if UNITY_EDITOR
            if(yieldedTrace!=null)yieldedTrace.EditorYieldTicks+=Stopwatch.GetTimestamp()-yieldedAt;
#endif
            while (pauseRequested && !cancelRequested)
            {
                if (editorConditionPipeline != null && !editorConditionPipeline.IsQuiescent)
                { yield return null; continue; }
                editorConditionPipeline?.DrainAcknowledgements();
                if (cancelRequested) break;
                activeClock.Pause();
                paused = true;
                currentStage = "paused safely between bounded operations";
                if (!pausedStateSaved)
                {
                    WriteResumeCheckpoint("paused");
                    pausedStateSaved = true;
                }
                yield return null;
            }
            if (paused)
            {
                activeClock.Resume();
                paused = false;
                currentStage = resumeStage;
                WriteResumeCheckpoint(cancelRequested ? "cancel-requested" : "running");
            }
            checkpointBudget.Resume(Stopwatch.GetTimestamp());
        }

        private bool StopForCancellation(RunMetrics metrics)
        {
            if (!cancelRequested)
                return false;
            metrics.Outcome = "cancelled-at-safe-checkpoint";
            latestStatus = "cancelled safely; completed cache records remain reusable";
            currentStage = "cancelled at a safe checkpoint";
            AppendDetail(metrics, "Job cancelled at a safe checkpoint; verified records remain available for resume.");
            return true;
        }

        private void SetStage(string resource, string stage, string cacheStatus = null)
        {
            lock (statusGate)
            {
                currentResource = activeJobKind=="array" ? arrayCategory+" · "+resource : resource ?? string.Empty;
                currentStage = stage ?? string.Empty;
                stageCompleted = 0;
                stageTotal = 0;
                if (cacheStatus != null)
                    currentCacheStatus = cacheStatus;
            }
        }

        private void RecordItemOutcome(bool succeeded, bool skipped)
        {
            lock (statusGate)
            {
                if (completedItems < totalItems)
                    completedItems++;

                if (skipped)
                    skippedItems++;
                else if (succeeded)
                    succeededItems++;
                else
                    failedItems++;
            }
            if (activeJobKind == "array")
                AddJournal(currentResource + (skipped ? " REUSED" : succeeded ? " OK" : " FAILED") + " " + currentCacheStatus);
            RecordFarPrepareAllTargetOutcome(succeeded, skipped);
#if UNITY_EDITOR
            editorConditionOutcome?.Invoke();
#endif
        }

        private void BeginMeasuredStage(string resource, string stage, int total = 1)
        {
            EndMeasuredStage();
            SampleMainStageMemory();
            long managed = mainMemoryManaged;
            long allocated = mainMemoryAllocated;
            long reserved = mainMemoryReserved;
            StageMeter meter = new StageMeter
            {
                Name = stage,
                Watch = Stopwatch.StartNew(),
                ManagedStart = managed,
                ManagedEnd = managed,
                ManagedPeak = managed,
                UnityAllocatedStart = allocated,
                UnityAllocatedEnd = allocated,
                UnityAllocatedPeak = allocated,
                UnityReservedStart = reserved,
                UnityReservedEnd = reserved,
                UnityReservedPeak = reserved,
                WorkUnits = 0,
            };
            lock (statusGate)
            {
                activeStageMeter = meter;
                currentResource = resource ?? string.Empty;
                currentStage = stage ?? string.Empty;
                stageCompleted = 0;
                stageTotal = Math.Max(0, total);
            }
        }

        private void ReportMeasuredStageProgress(int completed, int total)
        {
            lock (statusGate)
            {
                stageCompleted = Math.Max(0, completed);
                stageTotal = Math.Max(0, total);
                if (activeStageMeter != null)
                {
                    int previous = (int)activeStageMeter.WorkUnits;
                    activeStageMeter.WorkUnits = Math.Max(activeStageMeter.WorkUnits, completed);
                    if (completed > previous)
                        operationCount += completed - previous;
                }
            }
        }

        private void EndMeasuredStage()
        {
            StageMeter meter;
            lock (statusGate)
            {
                meter = activeStageMeter;
                activeStageMeter = null;
            }
            if (meter == null)
                return;

            meter.Watch.Stop();
            SampleMainStageMemory();
            meter.ManagedEnd = mainMemoryManaged;
            meter.ManagedPeak = Math.Max(meter.ManagedPeak, meter.ManagedEnd);
            meter.UnityAllocatedEnd = mainMemoryAllocated;
            meter.UnityAllocatedPeak = Math.Max(meter.UnityAllocatedPeak, meter.UnityAllocatedEnd);
            meter.UnityReservedEnd = mainMemoryReserved;
            meter.UnityReservedPeak = Math.Max(meter.UnityReservedPeak, meter.UnityReservedEnd);
            if (activeMetrics != null)
            {
                AccumulateMeasuredStage(activeMetrics, meter);
            }
        }

        private void WriteResumeCheckpoint(string state)
        {
            if(activeJobKind=="array"&&arraySession!=null){try{arraySession.SaveState(arrayCommitted?"complete":state,activeClock.Seconds);}catch(Exception ex){cancelRequested=true;latestStatus="Array state write failed; committed cache retained: "+ex.Message;}return;}

#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(6,"WriteResumeCheckpoint"))
            {
#endif

            if (editorConditionPipeline != null && editorConditionPipeline.AsyncPublication && !editorPhase126ForegroundResume)
            {
                editorConditionPipeline.ForegroundResume(() =>
                {
                    editorPhase126ForegroundResume = true;
                    try { WriteResumeCheckpoint(state); }
                    finally { editorPhase126ForegroundResume = false; }
                });
                return;
            }
            if (string.IsNullOrEmpty(activeJobKind))
                return;
            long writeStarted = Stopwatch.GetTimestamp();
            try
            {
            PocCache.WriteResumeState(
                activeJobKind,
                activeOperation.ToString(),
                completedItems,
                totalItems,
                currentResource,
                currentStage,
                currentCacheStatus,
                state,
                activeCacheScope);
            }
            finally { resumeWriteCalls++; resumeWriteTicks += Stopwatch.GetTimestamp() - writeStarted; }
        
#if UNITY_EDITOR
            }
#endif
}

        private void AddStatusDetail(string detail)
        {
            if (!string.IsNullOrEmpty(detail))
                latestDetail = detail;
        }

        private IEnumerator RunArrayJob(JobOperation operation)
        {
            arrayCategory="Exterior CombinedModels";

            latestStatus = arraySessionFresh ? "Fresh Array generation from original source running" : "array " + operation.ToString().ToLowerInvariant() + " running";
            RunMetrics metrics = BeginMetrics("array", "exterior RMB device-cache batches");
            activeMetrics = metrics;
            Texture2DArray candidate = null;
            Material candidateMaterial = null;
            try
            {
                if(!BeginArrayGeneration(operation,metrics))yield break;
                int removedTemps = LegacyArrayMode ? PocCache.RecoverInterruptedWrites() : 0;
                if (removedTemps > 0)
                    AppendDetail(metrics, "recovered incomplete cache writes=" + removedTemps);

                PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                    Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(ArrayRuntimeMetadataCatalogPath);
                string catalogError = null;
                if (catalog == null || !catalog.ValidateDeviceRuntimeMetadataCatalog(out catalogError))
                {
                    FailJob(metrics, "runtime-metadata-invalid", catalogError ?? "catalog resource missing");
                    yield break;
                }

                List<ArrayCacheBatch> batches;
                string batchError;
                if (!TryBuildArrayCacheBatches(catalog, out batches, out batchError))
                {
                    FailJob(metrics, "array-catalog-coverage-invalid", batchError);
                    yield break;
                }

                // Dungeon (RDB) and Action Array batches are no longer part of
                // this generator: dungeon pages are built at runtime from the
                // live block textures, and Action arrays follow the same
                // runtime path. The menu generator stays RMB-only.
                totalItems = catalog.Entries.Count;
                for (int batchIndex = 0; batchIndex < batches.Count; batchIndex++)
                {
                    ArrayCacheBatch batch = batches[batchIndex];
                    int pageIndex = batch.PageIndex;
                    List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> selected = batch.Entries;
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = catalog.Pages[pageIndex];
                    long estimatedWorkingSetBytes;
                    string workingSetError;
                    if (!TryEstimateArrayWorkingSetBytes(
                            page.ArrayWidth, page.ArrayHeight, page.MipCount, selected.Count,
                            out estimatedWorkingSetBytes, out workingSetError) ||
                        page.ArrayWidth > catalog.MaxArrayDimension || page.ArrayHeight > catalog.MaxArrayDimension)
                    {
                        FailJob(metrics, "legacy-array-fallback", "page=" + pageIndex + " " +
                            (workingSetError ?? "The array page exceeds the catalog dimension bound."));
                        yield break;
                    }
                    for (int i = 0; i < selected.Count; i++)
                    {
                        PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = selected[i];
                        if (entry.SourceWidth > page.ArrayWidth || entry.SourceHeight > page.ArrayHeight ||
                            entry.SourceWidth > MaximumArrayDimension || entry.SourceHeight > MaximumArrayDimension ||
                            entry.SourceMipCount != page.MipCount)
                        {
                            FailJob(metrics, "legacy-array-fallback",
                                "identity=" + IdentityText(entry) + " exceeds the bounded page dimensions or mip contract.");
                            yield break;
                        }
                    }
                    AppendDetail(metrics,
                        "batch=" + (batchIndex + 1) + "/" + batches.Count + " page=" + pageIndex +
                        " slices=" + selected.Count + " estimatedPeakCpuWorkingSetBytes=" + estimatedWorkingSetBytes +
                        " capBytes=" + MaximumArrayWorkingSetBytes +
                        " safetyMultiplier=" + ArrayWorkingSetSafetyMultiplier);

                    List<SliceRecord> slices = new List<SliceRecord>(selected.Count);
                    StringBuilder identities = new StringBuilder();
                for (int i = 0; i < selected.Count; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = selected[i];
                    string identity = IdentityText(entry);
                    SetStage(identity, "loading runtime source mip chain", "checking persisted slice records");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;

                    PortableRuntimeV2StageDSourcePixels source;
                    string sourceError;
                    if (!TryLoadArraySource(
                        DaggerfallUnity.Instance,
                        entry.TextureArchive,
                        entry.TextureRecord,
                        entry.Frame,
                        out source,
                        out sourceError))
                    {
                        FailJob(metrics, "legacy-array-fallback", "identity=" + IdentityText(entry) + " source audit: " + sourceError);
                        yield break;
                    }

                    SetStage(identity, "validating source identity and mip contract");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                    ulong actualSourceHash = HashArraySourceMips(source);
                    if (!SourceMatchesEntry(source, entry, page, actualSourceHash, out sourceError))
                    {
                        FailJob(metrics, "legacy-array-fallback", "identity=" + IdentityText(entry) + " catalog mismatch: " + sourceError);
                        yield break;
                    }

                    ulong inputHash = ComputeArrayCacheInputHash(catalog, entry, page, actualSourceHash);
                    string cacheKey = BuildArrayCacheKey(pageIndex, entry.SliceIndex);
                    bool cacheHit;
                    string cacheError;
                    SliceRecord record = null;
                    SetStage(identity, "reading and validating cache envelope", "reading array slice record");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                    bool foundCache;
                    using (EnterArrayJobRead()) foundCache = TryReadDeviceArraySlice(
                        cacheKey,
                        inputHash,
                        page,
                        actualSourceHash,
                        out record,
                        out cacheHit,
                        out cacheError,
                        operation == JobOperation.Prepare);
                    bool usedValidatedCache = foundCache;
                    if (foundCache)
                    {
                        currentCacheStatus = "slice cache hit; checksum and mip hashes passed";
                        AppendDetail(metrics, "identity=" + identity + " cache=hit");
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(cacheError))
                            AppendDetail(metrics, "identity=" + identity + " cache=" + cacheError);
                        if (operation != JobOperation.Prepare)
                        {
                            FailJob(metrics, "verified-cache-missing",
                                "identity=" + identity + " has no valid persisted slice; Prepare is required to generate it.");
                            yield break;
                        }

                        SetStage(identity, "generating padded repeat mip slice", "cache miss; preparing bounded record");
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics)) yield break;
                        Color32[][] paddedMips;
                        ulong sourceMipHash;
                        ulong paddedMipHash;
                        string buildError;
                        if (!TryBuildArrayPaddedSlice(
                            source, page.ArrayWidth, page.ArrayHeight, out paddedMips,
                            out sourceMipHash, out paddedMipHash, out buildError))
                        {
                            FailJob(metrics, "legacy-array-fallback", "identity=" + IdentityText(entry) + " padding: " + buildError);
                            yield break;
                        }

                        record = new SliceRecord
                        {
                            Width = page.ArrayWidth,
                            Height = page.ArrayHeight,
                            SourceMipHash = sourceMipHash,
                            PaddedMipHash = paddedMipHash,
                            Mips = paddedMips,
                        };
                        SetStage(identity, "serializing and persisting validated slice", "writing atomic cache record");
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics)) yield break;
                        byte[] payload = SerializeSlice(record);
                        if (!PocCache.TryWrite("array", cacheKey, inputHash, payload, out cacheError))
                        {
                            FailJob(metrics, "legacy-array-fallback", "identity=" + IdentityText(entry) + " cache write: " + cacheError);
                            yield break;
                        }
                        bool reloadedHit;
                        using (EnterArrayJobRead()) if (!TryReadDeviceArraySlice(
                                cacheKey,
                                inputHash,
                                page,
                                actualSourceHash,
                                out record,
                                out reloadedHit,
                                out cacheError) || !reloadedHit)
                        {
                            FailJob(metrics, "legacy-array-fallback", "identity=" + IdentityText(entry) + " persisted slice verification: " + cacheError);
                            yield break;
                        }
                        paddedMips = null;
                        currentCacheStatus = "slice persisted, checksum reread, and pixel hashes passed";
                        AppendDetail(metrics, "identity=" + identity + " cache=written/reloaded bytes=" + payload.Length);
                    }

                    if(operation==JobOperation.Prepare&&!StageValidatedArray("array",cacheKey,inputHash,record,metrics))yield break;
                    slices.Add(record);
                    RecordItemOutcome(true, operation == JobOperation.Prepare && usedValidatedCache);
                    record = null;
                    if (source != null)
                    {
                        source.SourceMipPixels = null;
                        source.Pixels = null;
                    }
                    source = null;
                    if (identities.Length != 0) identities.Append(';');
                    identities.Append(identity);
                    SetStage(identity, "completed source/cache validation", currentCacheStatus);
                    WriteResumeCheckpoint("running");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                }

                if (slices.Count != selected.Count || page.MipCount != slices[0].Mips.Length)
                {
                    FailJob(metrics, "legacy-array-fallback", "batch=" + batchIndex + " did not produce all complete source mip chains.");
                    yield break;
                }

                if (operation == JobOperation.Verify)
                {
                    metrics.OutputBytes += EstimateArrayBytes(slices);
                    AppendDetail(metrics, "batch=" + (batchIndex + 1) + " persisted slices match current source/mip identities; GPU array not rebuilt");
                    SetStage("CombinedModels Array batch " + (batchIndex + 1), "cache verification complete",
                        selected.Count + " valid slice records");
                }
                else
                {
                    SetStage("CombinedModels array candidate", "rebuilding Texture2DArray and validating shader binding", currentCacheStatus);
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                    string candidateError;
                    if (!TryBuildArrayCandidate(page, slices, out candidate, out candidateMaterial, out candidateError))
                    {
                        FailJob(metrics, "legacy-array-fallback", candidateError);
                        yield break;
                    }

                    metrics.OutputBytes += EstimateArrayBytes(slices);
                    AppendDetail(metrics,
                        "batch=" + (batchIndex + 1) + " array=" + page.ArrayWidth + "x" + page.ArrayHeight +
                        "x" + selected.Count + " mips=" + page.MipCount +
                        " productionShader=" + page.RuntimeArrayShader.name + " binding=valid allSliceMipHashes=match");
                    SetStage("CombinedModels Array batch " + (batchIndex + 1),
                        "runtime array validation complete; candidate remains uninstalled", currentCacheStatus);
                    if (candidateMaterial != null)
                    {
                        Destroy(candidateMaterial);
                        candidateMaterial = null;
                    }
                    if (candidate != null)
                    {
                        Destroy(candidate);
                        candidate = null;
                    }
                }
            }

                if(arraySession!=null){arrayCategory="RMB Array categories";yield return CommitArrayGeneration(metrics);if(!arrayCommitted)yield break;}

                metrics.Target = "exteriorBatches=" + batches.Count +
                    " identities=" + totalItems;
                metrics.Outcome = operation == JobOperation.Verify
                    ? "verified-cache-not-installed"
                    : operation == JobOperation.Reload
                        ? "cache-reloaded-and-validated-not-installed"
                        : "cache-prepared-and-validated-not-installed";
                latestStatus = operation == JobOperation.Verify
                    ? "all exterior RMB Array cache batches verified; no renderer or catalog changed"
                    : operation == JobOperation.Reload
                        ? "all exterior RMB Array cache batches reloaded and validated; candidates destroyed without installation"
                        : "all exterior RMB Array cache batches prepared and validated; runtime readers can consume valid records";
                SetStage("RMB Array catalog", "all exterior cache batches complete",
                    arrayCommitted ? PocCache.ArrayPhysicalDetails() : completedItems + "/" + totalItems + " validated identities");
            }
            finally
            {
                if(arraySession!=null){try{arraySession.SaveState(arrayCommitted?"complete":cancelRequested?"cancelled":"interrupted",activeClock.Seconds);}catch(Exception ex){latestStatus="Array data retained; state write failed: "+ex.Message;}finally{arraySession.Dispose();arraySession=null;}}
                if (candidateMaterial != null) Destroy(candidateMaterial);
                if (candidate != null) Destroy(candidate);
                // Verify and Reload are deliberately non-installing operations.
                // Only Prepare can add records that active consumers should see.
                if (operation == JobOperation.Prepare)
                    NotifyArrayCacheMayHaveChanged();
                lastElapsedSeconds = activeClock.Seconds;
                    if (!farPrepareAllActive) activeClock.Stop();
                busy = false;
                pauseRequested = false;
                paused = false;
                activeMetrics = null;
                FinishMetrics(metrics);
                PocCache.WriteResumeState(
                    activeJobKind, activeOperation.ToString(), completedItems, totalItems,
                    currentResource, currentStage, currentCacheStatus, metrics.Outcome);
            }
        }

        private IEnumerator RunRdbArrayJob(
            JobOperation operation,
            RunMetrics metrics,
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            List<ArrayCacheBatch> batches)
        {
            arrayCategory="RDB CombinedModels";

            for (int batchIndex = 0; batchIndex < batches.Count; batchIndex++)
            {
                ArrayCacheBatch batch = batches[batchIndex];
                PortableRuntimeV2RdbArrayResourceManifest.Page descriptor = manifest.Pages[batch.PageIndex];
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = descriptor.WithResources(null, null);
                long pageRawBytes = EstimateRdbArrayPageBytes(descriptor);
                long estimatedWorkingSetBytes = pageRawBytes * 3L;
                if (pageRawBytes <= 0 || estimatedWorkingSetBytes > MaximumArrayWorkingSetBytes)
                {
                    FailJob(metrics, "rdb-array-page-working-set-bound",
                        "page=" + batch.PageIndex + " estimatedPeakBytes=" + estimatedWorkingSetBytes +
                        " capBytes=" + MaximumArrayWorkingSetBytes);
                    yield break;
                }

                AppendDetail(metrics,
                    "RDB page=" + batch.PageIndex + "/" + batches.Count +
                    " uniqueSlices=" + batch.Entries.Count +
                    " estimatedRawBytes=" + pageRawBytes +
                    " estimatedPeakCpuBytes=" + estimatedWorkingSetBytes +
                    " capBytes=" + MaximumArrayWorkingSetBytes);

                List<SliceRecord> records = new List<SliceRecord>(batch.Entries.Count);
                for (int i = 0; i < batch.Entries.Count; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = batch.Entries[i];
                    string identity = IdentityText(entry);
                    SetStage("RDB " + identity, "loading Arena2 source mip chain", "checking persisted dungeon Array slice");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;

                    PortableRuntimeV2StageDSourcePixels source;
                    string sourceError;
                    if (!TryLoadArraySource(
                            DaggerfallUnity.Instance,
                            entry.TextureArchive,
                            entry.TextureRecord,
                            entry.Frame,
                            out source,
                            out sourceError))
                    {
                        FailJob(metrics, "stock-dungeon-array-fallback",
                            "RDB identity=" + identity + " source audit: " + sourceError);
                        yield break;
                    }

                    ulong actualSourceHash = HashArraySourceMips(source);
                    if (!SourceMatchesRdbEntry(source, entry, descriptor, actualSourceHash, out sourceError) ||
                        source.SourceMipPixels == null || source.SourceMipPixels.Length != descriptor.MipCount)
                    {
                        FailJob(metrics, "stock-dungeon-array-fallback",
                            "RDB identity=" + identity + " source/catalog mismatch: " +
                            (sourceError ?? "complete source mip chain is unavailable"));
                        yield break;
                    }

                    ulong inputHash = ComputeRdbArrayCacheInputHash(manifest, entry, descriptor, actualSourceHash);
                    string cacheKey = BuildRdbArrayCacheKey(batch.PageIndex, entry.SliceIndex);
                    SliceRecord record;
                    bool cacheHit;
                    string cacheError;
                    bool foundCache;
                    using (EnterArrayJobRead()) foundCache = TryReadDeviceRdbArraySlice(
                        cacheKey,
                        inputHash,
                        page,
                        actualSourceHash,
                        out record,
                        out cacheHit,
                        out cacheError,
                        operation == JobOperation.Prepare);
                    bool usedValidatedCache = foundCache;
                    if (foundCache)
                    {
                        currentCacheStatus = "dungeon slice cache hit; checksum and mip hashes passed";
                        AppendDetail(metrics, "RDB identity=" + identity + " cache=hit");
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(cacheError))
                            AppendDetail(metrics, "RDB identity=" + identity + " cache=" + cacheError);
                        if (operation != JobOperation.Prepare)
                        {
                            FailJob(metrics, "verified-dungeon-array-cache-missing",
                                "RDB identity=" + identity + " has no valid persisted slice; Prepare is required.");
                            yield break;
                        }

                        Color32[][] sourceMips = source.SourceMipPixels;
                        ulong mipHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                            descriptor.ArrayWidth, descriptor.ArrayHeight, sourceMips);
                        if (mipHash == 0)
                        {
                            FailJob(metrics, "stock-dungeon-array-fallback",
                                "RDB identity=" + identity + " source mip payload could not be hashed.");
                            yield break;
                        }
                        record = new SliceRecord
                        {
                            Width = descriptor.ArrayWidth,
                            Height = descriptor.ArrayHeight,
                            SourceMipHash = actualSourceHash,
                            PaddedMipHash = mipHash,
                            Mips = sourceMips,
                        };
                        SetStage("RDB " + identity, "persisting source mip record", "writing atomic dungeon Array cache record");
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics)) yield break;
                        byte[] payload = SerializeSlice(record);
                        if (!PocCache.TryWrite("rdbarray", cacheKey, inputHash, payload, out cacheError))
                        {
                            FailJob(metrics, "stock-dungeon-array-fallback",
                                "RDB identity=" + identity + " cache write: " + cacheError);
                            yield break;
                        }
                        bool reloadedHit;
                        using (EnterArrayJobRead()) if (!TryReadDeviceRdbArraySlice(
                                cacheKey, inputHash, page, actualSourceHash,
                                out record, out reloadedHit, out cacheError) || !reloadedHit)
                        {
                            FailJob(metrics, "stock-dungeon-array-fallback",
                                "RDB identity=" + identity + " persisted slice verification: " + cacheError);
                            yield break;
                        }
                        currentCacheStatus = "dungeon slice persisted and source/payload hashes reread";
                        AppendDetail(metrics, "RDB identity=" + identity + " cache=written/reloaded bytes=" + payload.Length);
                    }

                    if(operation==JobOperation.Prepare&&!StageValidatedArray("rdbarray",cacheKey,inputHash,record,metrics))yield break;
                    records.Add(record);
                    for (int mip = 0; mip < record.Mips.Length; mip++)
                        metrics.OutputBytes += (long)record.Mips[mip].Length * 4;
                    RecordItemOutcome(true, operation == JobOperation.Prepare && usedValidatedCache);
                    record = null;
                    source.SourceMipPixels = null;
                    source.Pixels = null;
                    source = null;
                    SetStage("RDB " + identity, "validated dungeon Array slice", currentCacheStatus);
                    WriteResumeCheckpoint("running");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                }

                if (records.Count != descriptor.SliceCount)
                {
                    FailJob(metrics, "stock-dungeon-array-fallback",
                        "RDB page=" + batch.PageIndex + " did not produce every unique slice.");
                    yield break;
                }

                if (operation == JobOperation.Verify)
                {
                    SetStage("RDB page " + batch.PageIndex, "verified persisted source slices", records.Count + " unique slices");
                    continue;
                }

                Texture2DArray candidateArray = null;
                Material candidateMaterial = null;
                try
                {
                    SetStage("RDB page " + batch.PageIndex, "assembling device-generated Array page", currentCacheStatus);
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                    string candidateError;
                    if (!TryBuildRdbArrayCandidate(
                            manifest, batch.PageIndex, descriptor, records,
                            out candidateArray, out candidateMaterial, out candidateError))
                    {
                        FailJob(metrics, "stock-dungeon-array-fallback", candidateError);
                        yield break;
                    }
                    AppendDetail(metrics,
                        "RDB page=" + batch.PageIndex + " array=" + descriptor.ArrayWidth + "x" +
                        descriptor.ArrayHeight + "x" + descriptor.SliceCount +
                        " mips=" + descriptor.MipCount + " deviceShaderBinding=valid");
                    SetStage("RDB page " + batch.PageIndex,
                        "device-generated Array page validated; candidate remains uninstalled",
                        "all unique source mip records matched");
                }
                finally
                {
                    if (candidateMaterial != null) Destroy(candidateMaterial);
                    if (candidateArray != null) Destroy(candidateArray);
                }
            }
        }

        private IEnumerator RunActionArrayJob(
            JobOperation operation,
            RunMetrics metrics,
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            List<ActionArrayFamilyBatch> batches)
        {
            arrayCategory="RDB Action Array";

            for (int batchIndex = 0; batchIndex < batches.Count; batchIndex++)
            {
                ActionArrayFamilyBatch batch = batches[batchIndex];
                PortableRuntimeV2RdbActionVisualCatalog.Family family = catalog.Families[batch.FamilyIndex];
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = CreateActionArrayPage(family);
                long familyRawBytes = EstimateArrayPageBytes(family.Width, family.Height, family.Mips, family.Depth);
                long estimatedWorkingSetBytes = familyRawBytes * 3L;
                if (familyRawBytes <= 0 || estimatedWorkingSetBytes > MaximumArrayWorkingSetBytes)
                {
                    FailJob(metrics, "rdb-action-array-working-set-bound",
                        "family=" + batch.FamilyIndex + " estimatedPeakBytes=" + estimatedWorkingSetBytes +
                        " capBytes=" + MaximumArrayWorkingSetBytes);
                    yield break;
                }

                AppendDetail(metrics,
                    "RDB Action family=" + batch.FamilyIndex + "/" + batches.Count +
                    " slices=" + batch.Entries.Count + " estimatedRawBytes=" + familyRawBytes +
                    " estimatedPeakCpuBytes=" + estimatedWorkingSetBytes +
                    " capBytes=" + MaximumArrayWorkingSetBytes);

                List<SliceRecord> records = new List<SliceRecord>(batch.Entries.Count);
                for (int sliceIndex = 0; sliceIndex < batch.Entries.Count; sliceIndex++)
                {
                    PortableRuntimeV2RdbActionVisualCatalog.Entry entry = batch.Entries[sliceIndex];
                    int archive;
                    int recordIndex;
                    int frame;
                    MaterialReader.ReverseTextureKey(entry.Key, out archive, out recordIndex, out frame);
                    string identity = "actionKey=" + entry.Key + " family=" + batch.FamilyIndex +
                        " slice=" + entry.Slice + " source=" + archive + "/" + recordIndex + "/" + frame;
                    SetStage(identity, "loading Arena2 source mip chain", "checking persisted dungeon Action Array slice");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;

                    PortableRuntimeV2StageDSourcePixels source;
                    string sourceError;
                    if (!TryLoadArraySource(
                            DaggerfallUnity.Instance, archive, recordIndex, frame, out source, out sourceError))
                    {
                        FailJob(metrics, "stock-dungeon-action-fallback", identity + " source audit: " + sourceError);
                        yield break;
                    }

                    if (source == null)
                    {
                        FailJob(metrics, "stock-dungeon-action-fallback", identity + " source audit returned no payload");
                        yield break;
                    }
                    ulong actualSourceHash =
                        HashArraySourceMips(source);
                    if (!source.IsValid || source.Identity.TextureArchive != archive ||
                        source.Identity.TextureRecord != recordIndex || source.Identity.Frame != frame ||
                        source.Width != family.Width || source.Height != family.Height ||
                        source.SourceMipCount != family.Mips || source.SourceMipPixels == null ||
                        source.SourceMipPixels.Length != family.Mips || !source.IsSrgb ||
                        source.SourceFilterMode != FilterMode.Point ||
                        source.SourceWrapModeU != TextureWrapMode.Repeat ||
                        source.SourceWrapModeV != TextureWrapMode.Repeat || actualSourceHash == 0)
                    {
                        FailJob(metrics, "stock-dungeon-action-fallback",
                            identity + " source dimensions, mip, sampling, color-space, or identity contract differs");
                        yield break;
                    }

                    ulong inputHash = ComputeActionArrayCacheInputHash(catalog, family, entry);
                    string cacheKey = BuildActionArrayCacheKey(batch.FamilyIndex, entry.Slice);
                    SliceRecord sliceRecord;
                    bool cacheHit;
                    string cacheError;
                    bool foundCache;
                    using (EnterArrayJobRead()) foundCache = TryReadDeviceActionArraySlice(
                        cacheKey, inputHash, page, actualSourceHash,
                        out sliceRecord, out cacheHit, out cacheError,
                        operation == JobOperation.Prepare);
                    bool usedValidatedCache = foundCache;
                    if (foundCache)
                    {
                        currentCacheStatus = "dungeon Action slice cache hit; checksum and mip hashes passed";
                        AppendDetail(metrics, identity + " cache=hit");
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(cacheError))
                            AppendDetail(metrics, identity + " cache=" + cacheError);
                        if (operation != JobOperation.Prepare)
                        {
                            FailJob(metrics, "verified-dungeon-action-array-cache-missing",
                                identity + " has no valid persisted slice; Prepare is required.");
                            yield break;
                        }

                        ulong mipHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                            family.Width, family.Height, source.SourceMipPixels);
                        if (mipHash == 0)
                        {
                            FailJob(metrics, "stock-dungeon-action-fallback",
                                identity + " source mip payload could not be hashed.");
                            yield break;
                        }
                        sliceRecord = new SliceRecord
                        {
                            Width = family.Width,
                            Height = family.Height,
                            SourceMipHash = actualSourceHash,
                            PaddedMipHash = mipHash,
                            Mips = source.SourceMipPixels,
                        };
                        SetStage(identity, "persisting source mip record", "writing atomic dungeon Action Array cache record");
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics)) yield break;
                        byte[] payload = SerializeSlice(sliceRecord);
                        if (!PocCache.TryWrite("actionarray", cacheKey, inputHash, payload, out cacheError))
                        {
                            FailJob(metrics, "stock-dungeon-action-fallback", identity + " cache write: " + cacheError);
                            yield break;
                        }
                        bool reloadedHit;
                        using (EnterArrayJobRead()) if (!TryReadDeviceActionArraySlice(
                                cacheKey, inputHash, page, actualSourceHash,
                                out sliceRecord, out reloadedHit, out cacheError) || !reloadedHit)
                        {
                            FailJob(metrics, "stock-dungeon-action-fallback",
                                identity + " persisted slice verification: " + cacheError);
                            yield break;
                        }
                        currentCacheStatus = "dungeon Action slice persisted and source/payload hashes reread";
                        AppendDetail(metrics, identity + " cache=written/reloaded bytes=" + payload.Length);
                    }

                    if(operation==JobOperation.Prepare&&!StageValidatedArray("actionarray",cacheKey,inputHash,sliceRecord,metrics))yield break;
                    records.Add(sliceRecord);
                    metrics.OutputBytes += (long)familyRawBytes / family.Depth;
                    RecordItemOutcome(true, operation == JobOperation.Prepare && usedValidatedCache);
                    source.SourceMipPixels = null;
                    source.Pixels = null;
                    source = null;
                    SetStage(identity, "validated dungeon Action Array slice", currentCacheStatus);
                    WriteResumeCheckpoint("running");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                }

                if (records.Count != family.Depth)
                {
                    FailJob(metrics, "stock-dungeon-action-fallback",
                        "RDB Action family=" + batch.FamilyIndex + " did not produce every slice.");
                    yield break;
                }
                if (operation == JobOperation.Verify)
                {
                    SetStage("RDB Action family " + batch.FamilyIndex, "verified persisted source slices",
                        records.Count + " unique slices");
                    continue;
                }

                Texture2DArray candidateArray = null;
                Material candidateMaterial = null;
                try
                {
                    SetStage("RDB Action family " + batch.FamilyIndex,
                        "assembling device-generated Action Array family", currentCacheStatus);
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                    string candidateError;
                    if (!TryBuildActionArrayCandidate(
                            catalog, batch.FamilyIndex, family, records,
                            out candidateArray, out candidateMaterial, out candidateError))
                    {
                        FailJob(metrics, "stock-dungeon-action-fallback", candidateError);
                        yield break;
                    }
                    AppendDetail(metrics,
                        "RDB Action family=" + batch.FamilyIndex + " array=" + family.Width + "x" +
                        family.Height + "x" + family.Depth + " mips=" + family.Mips +
                        " expectedPayloadDigest=" + family.PayloadDigest + " deviceShaderBinding=valid");
                    SetStage("RDB Action family " + batch.FamilyIndex,
                        "device-generated Action Array family validated; candidate remains uninstalled",
                        "all source slices and family payload digest matched");
                }
                finally
                {
                    if (candidateMaterial != null) Destroy(candidateMaterial);
                    if (candidateArray != null) Destroy(candidateArray);
                }
            }
        }

        private static long EstimateRdbArrayPageBytes(
            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor)
        {
            if (descriptor.ArrayWidth <= 0 || descriptor.ArrayHeight <= 0 ||
                descriptor.SliceCount <= 0 || descriptor.MipCount <= 0)
                return 0;
            long pixels = 0;
            int width = descriptor.ArrayWidth;
            int height = descriptor.ArrayHeight;
            for (int mip = 0; mip < descriptor.MipCount; mip++)
            {
                pixels += (long)Math.Max(1, width) * Math.Max(1, height);
                width = Math.Max(1, width >> 1);
                height = Math.Max(1, height >> 1);
            }
            return pixels * 4L * descriptor.SliceCount;
        }

        private static long EstimateArrayPageBytes(int width, int height, int mipCount, int sliceCount)
        {
            if (width <= 0 || height <= 0 || mipCount <= 0 || sliceCount <= 0)
                return 0;
            long pixels = 0;
            for (int mip = 0; mip < mipCount; mip++)
            {
                pixels += (long)Math.Max(1, width >> mip) * Math.Max(1, height >> mip);
            }
            return pixels * 4L * sliceCount;
        }

        private static void ResolveFarPrepareClimate(
            string requestedBlock,
            out ClimateBases climate,
            out ClimateSeason season,
            out WindowStyle windowStyle,
            out Dictionary<string, List<FarPrepareClimateSample>> liveBlockConditions,
            out string detail)
        {
            climate = ClimateBases.Temperate;
            season = ClimateSeason.Summer;
            windowStyle = WindowStyle.Day;
            liveBlockConditions = new Dictionary<string, List<FarPrepareClimateSample>>(StringComparer.OrdinalIgnoreCase);

            string normalizedRequestedBlock = null;
            bool hasRequestedBlock = !string.IsNullOrWhiteSpace(requestedBlock) &&
                TryNormalizeFarPocBlock(requestedBlock, out normalizedRequestedBlock);
            if (!hasRequestedBlock)
                normalizedRequestedBlock = null;

            PortableRuntimeV2StockCombinedModelsTierTarget[] liveTargets =
                UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2StockCombinedModelsTierTarget>();
            List<FarPrepareClimateSample> samples = new List<FarPrepareClimateSample>();
            Dictionary<string, List<FarPrepareClimateSample>> blockSamples =
                new Dictionary<string, List<FarPrepareClimateSample>>(StringComparer.OrdinalIgnoreCase);
            FarPrepareClimateSample exactSample = null;
            int assignedTargetCount = 0;

            for (int i = 0; i < liveTargets.Length; i++)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget target = liveTargets[i];
                if (target == null)
                    continue;

                DaggerfallMesh daggerfallMesh = target.GetComponent<DaggerfallMesh>();
                if (daggerfallMesh == null || !daggerfallMesh.HasClimateAssignment)
                    continue;

                assignedTargetCount++;
                FarPrepareClimateSample sample = null;
                for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
                {
                    FarPrepareClimateSample candidate = samples[sampleIndex];
                    if (candidate.Climate == daggerfallMesh.Climate &&
                        candidate.Season == daggerfallMesh.Season &&
                        candidate.WindowStyle == daggerfallMesh.WindowStyle)
                    {
                        sample = candidate;
                        break;
                    }
                }

                if (sample == null)
                {
                    sample = new FarPrepareClimateSample
                    {
                        Climate = daggerfallMesh.Climate,
                        Season = daggerfallMesh.Season,
                        WindowStyle = daggerfallMesh.WindowStyle,
                        ExampleBlock = target.OwningRmbBlockNameForDiagnostics,
                    };
                    samples.Add(sample);
                }
                sample.TargetCount++;

                string normalizedLiveBlock;
                if (TryNormalizeFarPocBlock(target.OwningRmbBlockNameForDiagnostics, out normalizedLiveBlock))
                {
                    List<FarPrepareClimateSample> choices;
                    if (!blockSamples.TryGetValue(normalizedLiveBlock, out choices))
                    {
                        choices = new List<FarPrepareClimateSample>();
                        blockSamples.Add(normalizedLiveBlock, choices);
                    }

                    FarPrepareClimateSample blockSample = null;
                    for (int choiceIndex = 0; choiceIndex < choices.Count; choiceIndex++)
                    {
                        FarPrepareClimateSample choice = choices[choiceIndex];
                        if (choice.Climate == daggerfallMesh.Climate &&
                            choice.Season == daggerfallMesh.Season &&
                            choice.WindowStyle == daggerfallMesh.WindowStyle)
                        {
                            blockSample = choice;
                            break;
                        }
                    }

                    if (blockSample == null)
                    {
                        blockSample = new FarPrepareClimateSample
                        {
                            Climate = daggerfallMesh.Climate,
                            Season = daggerfallMesh.Season,
                            WindowStyle = daggerfallMesh.WindowStyle,
                            ExampleBlock = normalizedLiveBlock,
                        };
                        choices.Add(blockSample);
                    }
                    blockSample.TargetCount++;
                }
            }

            int observedBlockConditionAssignments = 0;
            foreach (KeyValuePair<string, List<FarPrepareClimateSample>> pair in blockSamples)
            {
                if (pair.Value == null || pair.Value.Count == 0)
                    continue;
                liveBlockConditions[pair.Key] = pair.Value;
                observedBlockConditionAssignments += pair.Value.Count;
            }

            if (hasRequestedBlock)
            {
                List<FarPrepareClimateSample> exactChoices;
                if (liveBlockConditions.TryGetValue(normalizedRequestedBlock, out exactChoices))
                {
                    for (int i = 0; i < exactChoices.Count; i++)
                    {
                        FarPrepareClimateSample candidate = exactChoices[i];
                        if (exactSample == null || candidate.TargetCount > exactSample.TargetCount ||
                            (candidate.TargetCount == exactSample.TargetCount &&
                                string.Compare(candidate.Climate + "/" + candidate.Season + "/" + candidate.WindowStyle,
                                    exactSample.Climate + "/" + exactSample.Season + "/" + exactSample.WindowStyle,
                                    StringComparison.Ordinal) < 0))
                            exactSample = candidate;
                    }
                }
            }

            if (exactSample != null)
            {
                climate = exactSample.Climate;
                season = exactSample.Season;
                windowStyle = exactSample.WindowStyle;
                detail = "climateSource=live requested RMB " + normalizedRequestedBlock +
                    " condition=" + climate + "/" + season + "/" + windowStyle +
                    " assignedTargets=" + assignedTargetCount + " distinctConditions=" + samples.Count +
                    " observedRmbConditionAssignments=" + observedBlockConditionAssignments;
                return;
            }

            FarPrepareClimateSample selected = null;
            for (int i = 0; i < samples.Count; i++)
            {
                FarPrepareClimateSample candidate = samples[i];
                if (selected == null || candidate.TargetCount > selected.TargetCount ||
                    (candidate.TargetCount == selected.TargetCount &&
                        string.Compare(candidate.Climate + "/" + candidate.Season + "/" + candidate.WindowStyle,
                            selected.Climate + "/" + selected.Season + "/" + selected.WindowStyle,
                            StringComparison.Ordinal) < 0))
                {
                    selected = candidate;
                }
            }

            if (selected != null)
            {
                climate = selected.Climate;
                season = selected.Season;
                windowStyle = selected.WindowStyle;
                detail = "climateSource=most common live RMB condition=" + climate + "/" + season + "/" + windowStyle +
                    " representative=" + (selected.ExampleBlock ?? "<unknown>") +
                    " matchingTargets=" + selected.TargetCount + " assignedTargets=" + assignedTargetCount +
                    " distinctConditions=" + samples.Count +
                    " observedRmbConditionAssignments=" + observedBlockConditionAssignments;
                return;
            }

            detail = "climateSource=cold-start fallback condition=" + climate + "/" + season + "/" + windowStyle +
                " assignedTargets=0 observedRmbConditionAssignments=" + observedBlockConditionAssignments +
                "; runtime targets in other conditions require a matching FAR cache record";
        }

        private static string[] PrioritizeLiveFarRmbNames(
            string[] blockNames,
            Dictionary<string, List<FarPrepareClimateSample>> liveBlockConditions,
            out int prioritizedCount)
        {
            prioritizedCount = 0;
            if (blockNames == null || blockNames.Length == 0 || liveBlockConditions == null ||
                liveBlockConditions.Count == 0)
                return blockNames ?? Array.Empty<string>();

            List<string> ordered = new List<string>(blockNames.Length);
            HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < blockNames.Length; i++)
            {
                string blockName = blockNames[i];
                if (liveBlockConditions.ContainsKey(blockName) && added.Add(blockName))
                {
                    ordered.Add(blockName);
                    prioritizedCount++;
                }
            }

            for (int i = 0; i < blockNames.Length; i++)
            {
                string blockName = blockNames[i];
                if (added.Add(blockName))
                    ordered.Add(blockName);
            }

            return ordered.ToArray();
        }

        private static bool TrySelectFarConditionRange(
            string[] blockNames,
            int startIndex,
            int batchSize,
            out string[] selectedNames,
            out string error)
        {
            selectedNames = Array.Empty<string>();
            error = null;
            if (blockNames == null)
                return Fail("FAR condition range has no normalized RMB inventory.", out error);
            if (startIndex < 0)
                return Fail("FAR condition range start index must be zero or greater.", out error);
            if (batchSize <= 0 || batchSize > MaximumFarConditionBatchTargets)
            {
                return Fail("FAR condition batch size must be between 1 and " +
                    MaximumFarConditionBatchTargets + " targets.", out error);
            }

            if (startIndex >= blockNames.Length)
            {
                return Fail(
                    "FAR condition range start index " + startIndex +
                    " is outside the normalized inventory of " + blockNames.Length + " RMB identities.",
                    out error);
            }

            string[] stableNames = (string[])blockNames.Clone();
            Array.Sort(stableNames, StringComparer.OrdinalIgnoreCase);
            int selectedCount = Math.Min(batchSize, stableNames.Length - startIndex);
            selectedNames = new string[selectedCount];
            Array.Copy(stableNames, startIndex, selectedNames, 0, selectedCount);
            return true;
        }

        private static bool TryBuildFarPrepareWorkItems(
            string[] blockNames,
            Dictionary<string, List<FarPrepareClimateSample>> liveBlockConditions,
            ClimateBases fallbackClimate,
            ClimateSeason fallbackSeason,
            WindowStyle fallbackWindowStyle,
            FarPrepareClimateSample explicitCondition,
            out List<FarPrepareWorkItem> workItems,
            out string error)
        {
            workItems = new List<FarPrepareWorkItem>();
            error = null;
            if (blockNames == null)
            {
                error = "FAR worklist has no normalized RMB inventory.";
                return false;
            }
            if (explicitCondition != null &&
                (!Enum.IsDefined(typeof(ClimateBases), explicitCondition.Climate) ||
                 !Enum.IsDefined(typeof(ClimateSeason), explicitCondition.Season) ||
                 !Enum.IsDefined(typeof(WindowStyle), explicitCondition.WindowStyle)))
            {
                error = "Explicit FAR condition contains an undefined climate, season, or window style.";
                return false;
            }

            HashSet<string> addedBlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int blockIndex = 0; blockIndex < blockNames.Length; blockIndex++)
            {
                string blockName = blockNames[blockIndex];
                if (string.IsNullOrWhiteSpace(blockName) || !addedBlocks.Add(blockName))
                    continue;

                if (explicitCondition != null)
                {
                    if (workItems.Count >= MaximumFarPrepareWorkItems)
                    {
                        error = "FAR inventory exceeds the " + MaximumFarPrepareWorkItems +
                            " work-item safety bound; no inventory item was processed.";
                        return false;
                    }
                    workItems.Add(new FarPrepareWorkItem
                    {
                        BlockName = blockName,
                        Condition = new FarPrepareClimateSample
                        {
                            Climate = explicitCondition.Climate,
                            Season = explicitCondition.Season,
                            WindowStyle = explicitCondition.WindowStyle,
                            TargetCount = 0,
                            ExampleBlock = blockName,
                        },
                        ConditionSource = "explicit-condition",
                    });
                    continue;
                }

                List<FarPrepareClimateSample> conditions;
                if (liveBlockConditions != null &&
                    liveBlockConditions.TryGetValue(blockName, out conditions) &&
                    conditions != null && conditions.Count > 0)
                {
                    List<FarPrepareClimateSample> orderedConditions = new List<FarPrepareClimateSample>(conditions);
                    for (int conditionIndex = 0; conditionIndex < orderedConditions.Count; conditionIndex++)
                    {
                        if (orderedConditions[conditionIndex] == null)
                        {
                            error = "Observed FAR climate assignment is incomplete for " + blockName + ".";
                            return false;
                        }
                    }
                    orderedConditions.Sort((left, right) =>
                    {
                        int byFrequency = right.TargetCount.CompareTo(left.TargetCount);
                        if (byFrequency != 0)
                            return byFrequency;
                        string leftKey = left.Climate + "/" + left.Season + "/" + left.WindowStyle;
                        string rightKey = right.Climate + "/" + right.Season + "/" + right.WindowStyle;
                        return string.Compare(leftKey, rightKey, StringComparison.Ordinal);
                    });

                    for (int conditionIndex = 0; conditionIndex < orderedConditions.Count; conditionIndex++)
                    {
                        if (workItems.Count >= MaximumFarPrepareWorkItems)
                        {
                            error = "Observed FAR climate assignments exceed the " +
                                MaximumFarPrepareWorkItems + " work-item safety bound; no inventory item was processed.";
                            return false;
                        }
                        FarPrepareClimateSample condition = orderedConditions[conditionIndex];
                        if (condition == null)
                        {
                            error = "Observed FAR climate assignment is incomplete for " + blockName + ".";
                            return false;
                        }
                        workItems.Add(new FarPrepareWorkItem
                        {
                            BlockName = blockName,
                            Condition = condition,
                            ConditionSource = "live-RMB-assignment",
                        });
                    }
                }
                else
                {
                    if (workItems.Count >= MaximumFarPrepareWorkItems)
                    {
                        error = "FAR inventory exceeds the " + MaximumFarPrepareWorkItems +
                            " work-item safety bound; no inventory item was processed.";
                        return false;
                    }
                    workItems.Add(new FarPrepareWorkItem
                    {
                        BlockName = blockName,
                        Condition = new FarPrepareClimateSample
                        {
                            Climate = fallbackClimate,
                            Season = fallbackSeason,
                            WindowStyle = fallbackWindowStyle,
                            TargetCount = 0,
                            ExampleBlock = blockName,
                        },
                        ConditionSource = "inventory-fallback",
                    });
                }
            }

            if (workItems.Count == 0)
            {
                error = "FAR worklist contains no normalized RMB records.";
                return false;
            }
            return true;
        }

        private IEnumerator RunFarJob(
            string requestedBlock,
            JobOperation operation,
            string cacheScope,
            FarPrepareClimateSample explicitCondition)
        {
            latestStatus = "far " + operation.ToString().ToLowerInvariant() + " running";
            RunMetrics metrics = BeginMetrics("far", requestedBlock ?? "all indexed Arena2 RMB sources", cacheScope);
            activeMetrics = metrics;
            farPreparation = operation == JobOperation.Prepare ? new FarPreparationContext() : null;
            geometryStatus = operation == JobOperation.Prepare ? "checking source" : "checking cache";
            ClimateBases prepareClimate;
            ClimateSeason prepareSeason;
            WindowStyle prepareWindowStyle;
            Dictionary<string, List<FarPrepareClimateSample>> liveBlockConditions;
            try
            {
                string prepareClimateDetail;
                ResolveFarPrepareClimate(
                    requestedBlock,
                    out prepareClimate,
                    out prepareSeason,
                    out prepareWindowStyle,
                    out liveBlockConditions,
                    out prepareClimateDetail);
                AppendDetail(metrics, prepareClimateDetail);
                if (explicitCondition != null)
                {
                    prepareClimate = explicitCondition.Climate;
                    prepareSeason = explicitCondition.Season;
                    prepareWindowStyle = explicitCondition.WindowStyle;
                    AppendDetail(metrics,
                        "explicit-condition=" + prepareClimate + "/" + prepareSeason + "/" + prepareWindowStyle +
                        " overrides loaded per-RMB climate assignments for this bounded inventory pass");
                }

                // A disposable rebuild uses unique cache keys. Do not run the
                // broad default-cache temp recovery in that mode.
                if (string.IsNullOrEmpty(cacheScope))
                {
                    int removedTemps = PocCache.RecoverInterruptedWrites();
                    if (removedTemps > 0)
                        AppendDetail(metrics, "recovered incomplete cache writes=" + removedTemps);
                }

                string[] blockNames;
                int rejectedInventoryNames = 0;
                string inventoryError;
                if (string.IsNullOrEmpty(requestedBlock))
                {
                    if (!TryGetArena2RmbBlockNames(
                            out blockNames, out rejectedInventoryNames, out inventoryError))
                    {
                        FailJob(metrics, "stock-renderer-fallback", inventoryError);
                        yield break;
                    }
                    int inventoryCount = blockNames.Length;
                    if (explicitCondition != null && explicitCondition.BatchSize > 0)
                    {
                        string[] selectedNames;
                        string rangeError;
                        if (!TrySelectFarConditionRange(
                                blockNames,
                                explicitCondition.BatchStartIndex,
                                explicitCondition.BatchSize,
                                out selectedNames,
                                out rangeError))
                        {
                            FailJob(metrics, "stock-renderer-fallback", rangeError);
                            yield break;
                        }
                        blockNames = selectedNames;
                        AppendDetail(metrics,
                            "inventory=BLOCKS.BSA RMB records=" + inventoryCount +
                            " rejectedUnsafeNames=" + rejectedInventoryNames +
                            " stableConditionRangeStart=" + explicitCondition.BatchStartIndex +
                            " selectedTargets=" + blockNames.Length +
                            " maximumBatchTargets=" + MaximumFarConditionBatchTargets +
                            "; batch indexes use the normalized case-insensitive sorted inventory");
                    }
                    else
                    {
                        int liveInventoryCount;
                        blockNames = PrioritizeLiveFarRmbNames(blockNames, liveBlockConditions, out liveInventoryCount);
                        AppendDetail(metrics,
                            "inventory=BLOCKS.BSA RMB records=" + blockNames.Length +
                            " rejectedUnsafeNames=" + rejectedInventoryNames +
                            " liveRmbsPrioritized=" + liveInventoryCount +
                            " liveRmbsWithObservedConditions=" + liveBlockConditions.Count);
                    }
                }
                else
                {
                    blockNames = new[] { requestedBlock };
                }
                List<FarPrepareWorkItem> workItems;
                string workItemError;
                if (!TryBuildFarPrepareWorkItems(
                        blockNames, liveBlockConditions, prepareClimate, prepareSeason, prepareWindowStyle,
                        explicitCondition,
                        out workItems, out workItemError))
                {
                    FailJob(metrics, "stock-renderer-fallback", workItemError);
                    yield break;
                }
                if (farPrepareAllActive && !string.IsNullOrEmpty(requestedBlock))
                {
                    workItems.Clear();
                    for (int c = farPrepareAllConditionIndex; c < farPrepareAllConditions.Count; c++)
                        workItems.Add(new FarPrepareWorkItem { BlockName = requestedBlock,
                            Condition = farPrepareAllConditions[c], ConditionSource = "RMB-major exact condition plan" });
                }
                AppendDetail(metrics, explicitCondition == null
                    ? "boundedWorkItems=" + workItems.Count + " safetyLimit=" + MaximumFarPrepareWorkItems +
                        " includes every distinct loaded RMB climate/season/window assignment; unobserved RMBs use one fallback condition"
                    : explicitCondition.BatchSize > 0
                        ? "boundedWorkItems=" + workItems.Count + " safetyLimit=" + MaximumFarPrepareWorkItems +
                            " stableRangeStart=" + explicitCondition.BatchStartIndex +
                            " selected from the normalized inventory; exactly one explicit condition applies to each selected RMB; stock fallback and validation gates remain unchanged"
                        : "boundedWorkItems=" + workItems.Count + " safetyLimit=" + MaximumFarPrepareWorkItems +
                            " applies exactly one explicit condition to each indexed RMB; stock fallback and validation gates remain unchanged");

                lock (statusGate)
                {
                    totalItems = workItems.Count;
                    currentResource = string.IsNullOrEmpty(requestedBlock)
                        ? explicitCondition == null
                            ? "all indexed Arena2 RMB sources"
                            : explicitCondition.BatchSize > 0
                                ? "Arena2 RMB range " + explicitCondition.BatchStartIndex + "+" + workItems.Count +
                                    " " + prepareClimate + "/" + prepareSeason + "/" + prepareWindowStyle
                                : "all indexed Arena2 RMB sources " + prepareClimate + "/" + prepareSeason + "/" + prepareWindowStyle
                        : requestedBlock + ".RMB";
                }
                int validTargets = 0;
                bool requestedSucceeded = !string.IsNullOrEmpty(requestedBlock);
                int processed = 0;
                int noFarSourceCount = 0;
                int tinySourceCount = 0;
                BeginConditionTrace(workItems.Count);
                if (operation == JobOperation.Prepare && farPreparation != null && UseFarConditionPipeline)
                {
                    editorConditionPipeline = new ConditionPipeline(this, FarConditionWorkersForCurrentJob, completed =>
                    {
                        CommitConditionResult(completed, metrics);
                        if (completed.Error == null) { processed++; validTargets++; }
                        else requestedSucceeded = false;
                    });
                }

                for (int i = 0; i < workItems.Count; i++)
                {
                    if (editorConditionPipeline != null)
                    {
                        bool blocked=editorConditionPipeline.Outstanding>=editorConditionPipeline.Capacity;
                        long blockedAt=blocked?Stopwatch.GetTimestamp():0;
                        while (editorConditionPipeline.Outstanding >= editorConditionPipeline.Capacity)
                        { yield return PumpConditionPipeline(false); if (StopForCancellation(metrics)) yield break; }
                    }
                    TraceConditionSelected(i);
#if UNITY_EDITOR
                    editorPhase126StageCheckpoint?.Invoke("preparing",i);
#endif
                    FarPrepareWorkItem workItem = workItems[i];
                    string blockName = workItem.BlockName;
                    ClimateBases itemClimate = prepareClimate;
                    ClimateSeason itemSeason = prepareSeason;
                    WindowStyle itemWindowStyle = prepareWindowStyle;
                    string itemClimateSource = workItem.ConditionSource;
                    FarPrepareClimateSample liveCondition = workItem.Condition;
                    if (liveCondition != null)
                    {
                        itemClimate = liveCondition.Climate;
                        itemSeason = liveCondition.Season;
                        itemWindowStyle = liveCondition.WindowStyle;
                    }
#if UNITY_EDITOR
                    if(activeConditionTrace!=null){activeConditionTrace.EditorClimate=(int)itemClimate;activeConditionTrace.EditorSeason=(int)itemSeason;activeConditionTrace.EditorWindow=(int)itemWindowStyle;}
#endif
                    string sourceFileName = blockName + ".RMB";
                    bool blockWideNoRenderers = farPreparation != null &&
                        farPreparation.NoRenderersProven && farPreparation.Block != null &&
                        farPreparation.BlockName == blockName;
                    if (editorConditionPipeline != null && farPreparation != null && farPreparation.BlockName != blockName)
                    { yield return PumpConditionPipeline(true); if (StopForCancellation(metrics)) yield break; }
                    if (farPreparation != null && farPreparation.Block != null && farPreparation.BlockName != blockName)
                    { farPreparation.Dispose(); farPreparation = new FarPreparationContext(); blockWideNoRenderers = false; }
                    if (farPreparation != null) farPreparation.BlockName = blockName;
                    TraceConditionBoundary(ConditionBoundary.ApplyStarted);
                    if (!blockWideNoRenderers)
                    {
                        SetStage(sourceFileName, "starting Arena2 source decode");
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics))
                        {
                            metrics.Outcome = "cancelled-at-safe-checkpoint";
                            yield break;
                        }
                    }

                    GameObject temporaryBlock = null;
                    bool succeeded = false;
                    bool complex = false;
                    string outcome = "source-rejected";
                    string detail = string.Empty;
                    long outputBytes = 0;
                    int archiveCount = 0;
                    bool noFarSource = false;
                    PortableRuntimeV2StockCombinedModelsTierTarget target = null;
                    DaggerfallMesh daggerfallMesh = null;
                    Mesh source = null;
                    Material[] materials = null;
                    int[] textureKeys = null;
                    string capturedBlockName = null;
                    bool archiveCapOnly = false;
                    ulong genericWindowEmissionSlotMask = 0UL;
                    bool sourceReady = false;

                    // Keep the Arena2 and stock mesh APIs on Unity's main
                    // thread. These two bounded source-construction stages are
                    // timed separately so their cost is visible.
                    if (blockWideNoRenderers)
                    {
                        // Renderer presence was already proven for this exact
                        // block. Repeating the decode and hierarchy scan for
                        // every climate/season/window cannot change the answer.
                        noFarSource = true;
                        outcome = "not-applicable-no-renderers";
                        detail = "block-wide: stock RMB layout has no Renderer components; verified once for this RMB";
                    }
                    else
                    try
                    {
                        DFBlock blockData = default(DFBlock);
                        bool decoded = false;
                        BeginMeasuredStage(sourceFileName, farPreparation != null && farPreparation.Block != null
                            ? "reuse decoded RMB source" : "read Arena2 RMB", 1);
                        try
                        {
                            if (farPreparation != null && farPreparation.Block != null)
                            { decoded = true; blockData.Name = sourceFileName; }
                            else decoded = RMBLayout.GetBlockData(sourceFileName, out blockData);
                            ReportMeasuredStageProgress(1, 1);
                        }
                        catch (Exception exception)
                        {
                            detail = "Arena2 RMB read failed: " + exception.GetType().Name + ": " + exception.Message;
                        }
                        finally
                        {
                            EndMeasuredStage();
                        }

                        if (!decoded)
                        {
                            if (string.IsNullOrEmpty(detail))
                                detail = "Arena2 RMB could not be read: " + sourceFileName;
                        }
                        else if (!HasExpectedFarPocBlockIdentity(blockData.Name, blockName))
                        {
                            detail = "Arena2 returned a different block identity: " + (blockData.Name ?? "<empty>");
                        }
                        else
                        {
                            BeginMeasuredStage(sourceFileName, farPreparation != null && farPreparation.Block != null
                                ? "resolve condition materials from retained RMB" : "construct stock CombinedModels source", 1);
                            try
                            {
                                temporaryBlock = farPreparation != null ? farPreparation.Block : null;
                                if (temporaryBlock == null)
                                {
                                    temporaryBlock = RMBLayout.CreateBaseGameObject(ref blockData, 0, 0);
                                    if (farPreparation != null) { farPreparation.Block = temporaryBlock; farPreparation.SourceBuilds++; }
                                }
                                if (temporaryBlock == null)
                                {
                                    detail = "stock RMB layout did not produce a source block";
                                }
                                else
                                {
                                    temporaryBlock.SetActive(false);
                                    Transform combinedModels = temporaryBlock.transform.Find("Models/CombinedModels");
                                    if (combinedModels == null)
                                    {
                                        if (!HasAnyRendererInHierarchy(temporaryBlock))
                                        {
                                            noFarSource = true;
                                            outcome = "not-applicable-no-renderers";
                                            detail = "stock RMB layout has no Renderer components; no FAR mesh source exists";
                                            if (farPreparation != null)
                                                farPreparation.NoRenderersProven = true;
                                        }
                                        else
                                        {
                                            detail = "stock RMB layout has Renderer components but no Models/CombinedModels source; standalone renderer ownership is not covered";
                                        }
                                    }
                                    else
                                    {
                                        target = combinedModels.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                                        if (target == null)
                                            target = combinedModels.gameObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();

                                        if (farPreparation != null) farPreparation.OwnedCombinedMesh = combinedModels.GetComponent<MeshFilter>().sharedMesh;
                                        daggerfallMesh = combinedModels.GetComponent<DaggerfallMesh>();
                                        if (daggerfallMesh == null)
                                        {
                                            detail = "stock CombinedModels source is missing its DaggerfallMesh texture identity";
                                        }
                                        else
                                        {
                                            long climateStarted = Stopwatch.GetTimestamp();
#if UNITY_EDITOR
                                            using(PortableRuntimeV2FarCostProbe.Enter(40,"Condition.SetClimate"))
#endif
                                            daggerfallMesh.SetClimate(itemClimate, itemSeason, itemWindowStyle);
                                            setClimateCalls++;
                                            setClimateTicks += Stopwatch.GetTimestamp() - climateStarted;
                                            string sourceError;
                                            long validateStarted = Stopwatch.GetTimestamp();
                                            bool farSourceAccepted;
#if UNITY_EDITOR
                                            using(PortableRuntimeV2FarCostProbe.Enter(41,"Condition.SourceValidation"))
#endif
                                            farSourceAccepted = target.TryGetDeviceCacheFarSource(
                                                out source, out materials, out textureKeys, out capturedBlockName,
                                                out archiveCapOnly,
                                                out genericWindowEmissionSlotMask, out sourceError);
                                            validateSourceCalls++;
                                            validateSourceTicks += Stopwatch.GetTimestamp() - validateStarted;
                                            if (!farSourceAccepted)
                                            {
                                                detail = "production FAR eligibility rejected Arena2 source: " + sourceError;
                                            }
                                            else if (!HasExpectedFarPocBlockIdentity(capturedBlockName, blockName))
                                            {
                                                detail = "constructed source identity changed to " + (capturedBlockName ?? "<empty>");
                                            }
                                            else
                                            {
                                                archiveCount = CountClimateResolvedArchives(textureKeys, daggerfallMesh);
                                                complex = archiveCount > 8;
                                                if (archiveCount > MaximumFarTextureArchives)
                                                {
                                                    detail = "source exceeds FAR archive cap; climateResolvedArchives=" + archiveCount;
                                                }
                                                else
                                                {
                                                    sourceReady = true;
                                                }
                                            }
                                        }
                                    }
                                }
                                ReportMeasuredStageProgress(1, 1);
                            }
                            finally
                            {
                                EndMeasuredStage();
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        detail = "Arena2 source construction failed: " +
                            exception.GetType().Name + ": " + exception.Message;
                        sourceReady = false;
                    }

                    if (!blockWideNoRenderers)
                    {
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics))
                        {
                            metrics.Outcome = "cancelled-at-safe-checkpoint";
                            yield break;
                        }
                    }

                    try
                    {
                        if (sourceReady)
                        {
                            if (editorConditionPipeline != null && farPreparation != null && farPreparation.Geometry != null)
                            {
                                var sample = new FarColorSampleResult();
                                yield return SampleSequentialMaterialColorsRoutine(blockName, materials, textureKeys, daggerfallMesh,
                                    genericWindowEmissionSlotMask, metrics, sample);
                                if (sample.Cancelled) { StopForCancellation(metrics); yield break; }
                                TraceConditionBoundary(ConditionBoundary.ExtractionDone);
                                if (sample.Succeeded && TryCaptureConditionSnapshot(capturedBlockName, source, materials, textureKeys,
                                    daggerfallMesh, archiveCount, archiveCapOnly, genericWindowEmissionSlotMask, sample.Colors,
                                    cacheScope, out ConditionSnapshot snapshot))
                                {
                                    snapshot.Block = blockName;
                                    snapshot.Trace = activeConditionTrace;
#if UNITY_EDITOR
                                    if(activeConditionTrace!=null&&activeConditionTrace.EditorGeometryPolicy==null)activeConditionTrace.EditorGeometryPolicy=snapshot.Context.GeometryIdentity;
#endif
                                    if (editorConditionPipeline.TryEnqueue(snapshot, out string publicationAdmissionError)) continue;
                                    AppendDetail(metrics, "ordered condition admission declined: " + publicationAdmissionError);
                                }
                            }
                            if (editorConditionPipeline != null && editorConditionPipeline.Outstanding != 0)
                                yield return PumpConditionPipeline(true);
                            if (StopForCancellation(metrics)) yield break;
                            SetStage(sourceFileName, "starting bounded FAR validation", "checking candidate cache record");
                            FarTargetResult targetResult = new FarTargetResult();
                            IEnumerator targetRoutine = ProcessFarTargetRoutine(
                                target, daggerfallMesh, source, materials, textureKeys, capturedBlockName,
                                archiveCount, archiveCapOnly, genericWindowEmissionSlotMask, null,
                                operation, cacheScope, metrics, targetResult);
                            yield return GuardTargetRoutine(targetRoutine, targetResult);
                            if (targetResult.Cancelled)
                            {
                                metrics.Outcome = "cancelled-at-safe-checkpoint";
                                latestStatus = "FAR target cancelled safely; verified cache records remain reusable";
                                currentStage = "cancelled at a bounded checkpoint";
                                AppendDetail(metrics, "target=" + blockName + " cancelled; no partial candidate was published");
                                WriteResumeCheckpoint("cancelled");
                                yield break;
                            }
                            succeeded = targetResult.Succeeded;
                            outcome = targetResult.Outcome;
                            detail = targetResult.Detail;
                            outputBytes = targetResult.OutputBytes;
                            if (targetResult.NotApplicable)
                            {
                                noFarSource = true;
                                tinySourceCount++;
                            }
                            else
                            {
                                processed++;
                            }
                        }
                    }
                    finally
                    {
                        if (temporaryBlock != null && farPreparation == null)
                            Destroy(temporaryBlock);
                    }

                    if (editorConditionPipeline != null && editorConditionPipeline.Outstanding != 0)
                    { yield return PumpConditionPipeline(true); if (StopForCancellation(metrics)) yield break; }
                    latestOutcomeDetail = sourceFileName + " " + outcome + " " + detail;
                    if (noFarSource) geometryStatus = "no renderers";
                    else if (!succeeded) geometryStatus = "rejected; Stock retained";
                    if (succeeded) TraceConditionBoundary(ConditionBoundary.MappingCommitted);
                    RecordItemOutcome(succeeded, noFarSource);
                    TraceConditionBoundary(ConditionBoundary.CheckpointDone);
                    AddJournal(sourceFileName + " " + itemClimate + "/" + itemSeason + "/" + itemWindowStyle + " " +
                        (noFarSource ? "SKIP: no renderers" : succeeded ? "OK: " + geometryStatus : "FAILED: " + detail));
                    if (noFarSource)
                        noFarSourceCount++;
                    metrics.OutputBytes += outputBytes;
                    currentCacheStatus = noFarSource
                        ? "no FAR renderer source; no cache record is required"
                        : succeeded
                            ? "candidate cache record checksum and runtime validation passed"
                            : operation == JobOperation.Prepare
                                ? "candidate rejected; no production renderer or catalog changed"
                                : "required cache record missing or invalid; no production renderer or catalog changed";
                    AppendDetail(metrics, "source=Arena2 block=" + sourceFileName + " class=" +
                        (complex ? "complex" : "ordinary") + " archives=" + archiveCount +
                        " condition=" + itemClimate + "/" + itemSeason + "/" + itemWindowStyle +
                        " conditionSource=" + itemClimateSource +
                        " " + outcome + " " + detail);
                    if (string.Equals(metrics.Job, "far", StringComparison.Ordinal) &&
                        string.Equals(metrics.Target, "all indexed Arena2 RMB sources", StringComparison.Ordinal))
                    {
                        string compactDetail = (detail ?? string.Empty)
                            .Replace('\r', ' ')
                            .Replace('\n', ' ');
                        metrics.FarInventoryOutcomes.Add(
                            "block=" + blockName +
                            ";condition=" + itemClimate + "/" + itemSeason + "/" + itemWindowStyle +
                            ";conditionSource=" + itemClimateSource +
                            ";class=" + (complex ? "complex" : "ordinary") +
                            ";archives=" + archiveCount.ToString(CultureInfo.InvariantCulture) +
                            ";result=" + (noFarSource ? "not-applicable" : succeeded ? "passed" : "rejected") +
                            ";outcome=" + (outcome ?? string.Empty) +
                            ";outputBytes=" + outputBytes.ToString(CultureInfo.InvariantCulture) +
                            ";detail=" + compactDetail);
                    }
                    bool blockBoundary = i + 1 >= workItems.Count ||
                        !string.Equals(workItems[i + 1].BlockName, blockName, StringComparison.Ordinal);
                    bool publishSkippedCondition = !blockWideNoRenderers || blockBoundary || (i & 7) == 7;
                    if (publishSkippedCondition)
                        SetStage(sourceFileName,
                            noFarSource
                                ? "no FAR source renderer; skipped"
                                : succeeded ? "candidate validation complete" : "candidate rejected; production rendering retained",
                            currentCacheStatus);
                    if (publishSkippedCondition)
                        WriteResumeCheckpoint("running");
                    TraceConditionBoundary(ConditionBoundary.UiPublished);

                    if (succeeded)
                        validTargets++;
                    if (!string.IsNullOrEmpty(requestedBlock) && !succeeded)
                        requestedSucceeded = false;
                    if (publishSkippedCondition)
                    {
                        yield return SafeCheckpoint();
                        if (StopForCancellation(metrics))
                        {
                            metrics.Outcome = "cancelled-at-safe-checkpoint";
                            yield break;
                        }
                    }
                }

                if (editorConditionPipeline != null) yield return PumpConditionPipeline(true);
                if (StopForCancellation(metrics)) yield break;
                if (processed == 0 && failedItems == 0 && noFarSourceCount > 0)
                {
                    bool allTinySources = tinySourceCount == noFarSourceCount;
                    metrics.Outcome = allTinySources
                        ? "not-applicable-tiny-source"
                        : "no-renderable-far-source";
                    AppendDetail(metrics,
                        "notApplicableItemsWithoutRenderers=" + noFarSourceCount +
                        " tinySourceItems=" + tinySourceCount +
                        "; no candidate or production renderer was changed");
                    latestStatus = allTinySources
                        ? "requested Arena2 RMB is below the FAR simplify floor; stock layout unchanged"
                        : "requested Arena2 RMB has no FAR renderer source; stock layout unchanged";
                }
                else if (processed == 0)
                    FailJob(metrics, "stock-renderer-fallback",
                        "No Arena2-built RMB source passed the existing production FAR source checks. No renderer or catalog changed.");
                else if (!string.IsNullOrEmpty(requestedBlock))
                {
                    if (requestedSucceeded)
                    {
                        metrics.Outcome = "candidate-valid-not-installed";
                        latestStatus = "FAR candidate validated; no renderer or production catalog changed";
                    }
                    else
                    {
                        FailJob(metrics, "stock-renderer-fallback",
                            "Requested RMB failed bounded FAR candidate checks. No renderer or production catalog changed.");
                    }
                }
                else if (failedItems == 0)
                {
                    metrics.Outcome = "completed-candidates-not-installed";
                    AppendDetail(metrics, "notApplicableItemsWithoutRenderers=" + noFarSourceCount);
                    latestStatus = "all renderable indexed Arena2 RMB candidates validated; none installed";
                }
                else
                {
                    metrics.Outcome = "partial-candidate-set-stock-fallback";
                    AppendDetail(metrics, "validCandidates=" + validTargets + " inventory=" + blockNames.Length +
                        " workItems=" + workItems.Count + " notApplicableItemsWithoutRenderers=" + noFarSourceCount +
                        " failed=" + failedItems +
                        " rejected/missing candidates remain on stock FAR/legacy rendering");
                    latestStatus = "Arena2 FAR coverage incomplete; stock rendering remains active for rejected candidates";
                }
            }
            finally
            {
                if (editorConditionPipeline != null) { editorConditionPipeline.Dispose(); editorConditionPipeline = null; }
#if UNITY_EDITOR
                if(!cancelRequested&&totalItems>0&&completedItems==totalItems)editorPhase126StageCheckpoint?.Invoke("rmb-drained",completedItems);
#endif
                EndConditionTrace();
                if (farPreparation != null)
                {
                    AppendDetail(metrics, "RMB preparation: sourceBuilds=" + farPreparation.SourceBuilds +
                        " proxyBuilds=" + farPreparation.ProxyBuilds + " silhouetteChecks=" + farPreparation.SilhouetteChecks +
                        " warmGeometryHits=" + farPreparation.WarmGeometryHits +
                        " textureDecodes=" + farPreparation.TextureAverages.Decodes + " textureAverageHits=" + farPreparation.TextureAverages.Hits);
#if UNITY_EDITOR
                    editorPhase124Preparation?.Invoke(farPreparation);
#endif
                    farPreparation.Dispose();
                    farPreparation = null;
                }
                if (operation == JobOperation.Prepare)
                {
                    PortableRuntimeV2StockCombinedModelsTierTarget.NotifyFarDeviceCacheMayHaveChanged();
                    PortableRuntimeV2RK3326Profile.RequestExteriorTierReapplication();
                }
                EndMeasuredStage();
                lock (statusGate)
                {
                    lastElapsedSeconds = activeClock.Seconds;
                    if (!farPrepareAllActive) activeClock.Stop();
                    busy = false;
                    pauseRequested = false;
                    paused = false;
                    Task quarantinedWorker = Interlocked.CompareExchange(
                        ref quarantinedFarWorkerTask, null, null);
                    if (quarantinedWorker == null || quarantinedWorker.IsCompleted)
                        activeWorker = null;
                    activeStageMeter = null;
                    activeMetrics = null;
                }
                FinishMetrics(metrics);
                PocCache.WriteResumeState(
                    activeJobKind, activeOperation.ToString(), completedItems, totalItems,
                    currentResource, currentStage, currentCacheStatus, metrics.Outcome, cacheScope);
                FinishFarPrepareAllBatch();
            }
        }

        private IEnumerator GuardTargetRoutine(IEnumerator routine, FarTargetResult result)
        {
            // Unity defers nested IEnumerator children even when they yield break.
            // Drain those children here so the 4 ms SafeCheckpoint policy applies
            // to actual frames, not just explicit null-yield counters.
            using (var stepper = new FarCoroutineStepper(routine))
            {
                while (true)
                {
                    bool hasNext = false; object current = null; Exception failure = null;
                    try { hasNext = stepper.MoveNext(); if (hasNext) current = stepper.Current; }
                    catch (Exception exception) { failure = exception; }
                    if (failure != null)
                    {
                        try { stepper.Dispose(); } catch { }
                        result.Cancelled = failure is OperationCanceledException;
                        result.Outcome = "stock-renderer-fallback";
                        result.Detail = "bounded FAR stage failed: " + failure.GetType().Name + ": " + failure.Message;
                        yield break;
                    }
                    if (!hasNext) yield break;
                    yield return current;
                }
            }
        }

        private IEnumerator RunFarJob(string requestedBlock, JobOperation operation)
        {
            latestStatus = "far " + operation.ToString().ToLowerInvariant() + " running";
            RunMetrics metrics = BeginMetrics("far", requestedBlock ?? "all indexed Arena2 RMB sources");
            activeMetrics = metrics;
            try
            {
                int removedTemps = PocCache.RecoverInterruptedWrites();
                if (removedTemps > 0)
                    AppendDetail(metrics, "recovered incomplete cache writes=" + removedTemps);

                string[] blockNames;
                int rejectedInventoryNames = 0;
                string inventoryError;
                if (string.IsNullOrEmpty(requestedBlock))
                {
                    if (!TryGetArena2RmbBlockNames(
                            out blockNames, out rejectedInventoryNames, out inventoryError))
                    {
                        FailJob(metrics, "stock-renderer-fallback", inventoryError);
                        yield break;
                    }
                    AppendDetail(metrics,
                        "inventory=BLOCKS.BSA RMB records=" + blockNames.Length +
                        " rejectedUnsafeNames=" + rejectedInventoryNames);
                }
                else
                {
                    blockNames = new[] { requestedBlock };
                }
                lock (statusGate)
                {
                    totalItems = blockNames.Length;
                    currentResource = string.IsNullOrEmpty(requestedBlock)
                        ? "all indexed Arena2 RMB sources"
                        : requestedBlock + ".RMB";
                }
                int validTargets = 0;
                bool requestedSucceeded = false;
                int processed = 0;
                SetStage("installed Arena2 RMB inventory", "preparing indexed RMB sources", currentCacheStatus);
                for (int i = 0; i < blockNames.Length; i++)
                {
                    string blockName = blockNames[i];
                    string sourceFileName = blockName + ".RMB";
                    SetStage(sourceFileName, "loading source RMB and rebuilding stock CombinedModels from Arena2");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;

                    GameObject temporaryBlock = null;
                    bool succeeded = false;
                    string outcome = "source-rejected";
                    string detail = string.Empty;
                    long outputBytes = 0;
                    int archiveCount = 0;
                    bool complex = false;
                    try
                    {
                        DFBlock blockData;
                        if (!RMBLayout.GetBlockData(sourceFileName, out blockData))
                        {
                            detail = "Arena2 RMB could not be read: " + sourceFileName;
                        }
                        else if (!HasExpectedFarPocBlockIdentity(blockData.Name, blockName))
                        {
                            detail = "Arena2 returned a different block identity: " + (blockData.Name ?? "<empty>");
                        }
                        else
                        {
                            // Use the stock layout builder so ARCH3D model
                            // decoding, placements, texture keys, and material
                            // resolution match the regular runtime path. The
                            // temporary block is made inactive before any
                            // coroutine checkpoint, so it cannot render or
                            // register a production tier owner.
                            temporaryBlock = RMBLayout.CreateBaseGameObject(ref blockData, 0, 0);
                            if (temporaryBlock == null)
                            {
                                detail = "stock RMB layout did not produce a source block";
                            }
                            else
                            {
                                temporaryBlock.SetActive(false);
                                Transform combinedModels = temporaryBlock.transform.Find("Models/CombinedModels");
                                if (combinedModels == null)
                                {
                                    detail = "stock RMB layout produced no CombinedModels source; verify Combine RMB is enabled";
                                }
                                else
                                {
                                    PortableRuntimeV2StockCombinedModelsTierTarget target =
                                        combinedModels.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                                    if (target == null)
                                        target = combinedModels.gameObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();

                                    DaggerfallMesh daggerfallMesh = combinedModels.GetComponent<DaggerfallMesh>();
                                    if (daggerfallMesh == null)
                                    {
                                        detail = "stock CombinedModels source is missing its DaggerfallMesh texture identity";
                                    }
                                    else
                                    {
                                        daggerfallMesh.SetClimate(
                                            ClimateBases.Temperate, ClimateSeason.Summer, WindowStyle.Day);

                                        Mesh source;
                                        Material[] materials;
                                        int[] textureKeys;
                                        string capturedBlockName;
                                        bool archiveCapOnly;
                                        ulong genericWindowEmissionSlotMask;
                                        string sourceError;
                                        if (!target.TryGetDeviceCacheFarSource(
                                            out source, out materials, out textureKeys, out capturedBlockName,
                                            out archiveCapOnly,
                                            out genericWindowEmissionSlotMask, out sourceError))
                                        {
                                            detail = "production FAR eligibility rejected Arena2 source: " + sourceError;
                                        }
                                        else if (!HasExpectedFarPocBlockIdentity(capturedBlockName, blockName))
                                        {
                                            detail = "constructed source identity changed to " + (capturedBlockName ?? "<empty>");
                                        }
                                        else
                                        {
                                            archiveCount = CountClimateResolvedArchives(textureKeys, daggerfallMesh);
                                            complex = archiveCount > 8;
                                            if (archiveCount > MaximumFarTextureArchives)
                                            {
                                                detail = "source exceeds FAR archive cap; climateResolvedArchives=" + archiveCount;
                                            }
                                            else
                                            {
                                                SetStage(sourceFileName,
                                                    operation == JobOperation.Prepare
                                                        ? "running bounded source/proxy/simplifier/cache/3-view validation"
                                                        : operation == JobOperation.Verify
                                                            ? "verifying persisted identity, topology, bounds, and silhouette"
                                                            : "reloading cached Mesh and verifying runtime reconstruction",
                                                    "checking FAR candidate record");
                                                succeeded = ProcessFarTarget(
                                                    target, source, materials, textureKeys, capturedBlockName,
                                                    archiveCount, archiveCapOnly,
                                                    genericWindowEmissionSlotMask, null, operation,
                                                    false,
                                                    metrics,
                                                    out outcome, out detail, out outputBytes, out Mesh ignoredCandidate);
                                                if (ignoredCandidate != null)
                                                    Destroy(ignoredCandidate);
                                                processed++;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        detail = "Arena2 source construction failed: " +
                            exception.GetType().Name + ": " + exception.Message;
                    }
                    finally
                    {
                        if (temporaryBlock != null)
                            Destroy(temporaryBlock);
                    }

                    RecordItemOutcome(
                        succeeded,
                        operation == JobOperation.Prepare && succeeded &&
                            string.Equals(outcome, "cache-hit", StringComparison.Ordinal));
                    metrics.OutputBytes += outputBytes;
                    currentCacheStatus = succeeded
                        ? "candidate cache record checksum and runtime validation passed"
                        : operation == JobOperation.Prepare
                            ? "candidate rejected; no production renderer or catalog changed"
                            : "required cache record missing or invalid; no production renderer or catalog changed";
                    AppendDetail(metrics, "source=installed Arena2 block=" + sourceFileName + " class=" +
                        (complex ? "complex" : "ordinary") + " archives=" + archiveCount +
                        " " + outcome + " " + detail);
                    SetStage(sourceFileName,
                        succeeded ? "candidate validation complete" : "candidate rejected; production rendering retained",
                        currentCacheStatus);
                    WriteResumeCheckpoint("running");

                    if (succeeded)
                    {
                        validTargets++;
                    }
                    if (!string.IsNullOrEmpty(requestedBlock))
                        requestedSucceeded = succeeded;
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics)) yield break;
                }

                if (processed == 0)
                    FailJob(metrics, "stock-renderer-fallback",
                        "No Arena2-built RMB source passed the existing production FAR source checks. No renderer or catalog changed.");
                else if (!string.IsNullOrEmpty(requestedBlock))
                {
                    if (requestedSucceeded)
                    {
                        metrics.Outcome = "candidate-valid-not-installed";
                        latestStatus = "FAR candidate validated; no renderer or production catalog changed";
                    }
                    else
                    {
                        FailJob(metrics, "stock-renderer-fallback",
                            "Requested RMB failed bounded FAR candidate checks. No renderer or production catalog changed.");
                    }
                }
                else if (failedItems == 0)
                {
                    metrics.Outcome = "completed-candidates-not-installed";
                    latestStatus = "all indexed Arena2 RMB candidates validated; none installed";
                }
                else
                {
                    metrics.Outcome = "partial-candidate-set-stock-fallback";
                    AppendDetail(metrics, "validCandidates=" + validTargets + " inventory=" + blockNames.Length +
                        " failed=" + failedItems + " rejected/missing candidates remain on stock FAR/legacy rendering");
                    latestStatus = "Arena2 FAR coverage incomplete; stock rendering remains active for rejected candidates";
                }
            }
            finally
            {
                lastElapsedSeconds = activeClock.Seconds;
                    if (!farPrepareAllActive) activeClock.Stop();
                busy = false;
                pauseRequested = false;
                paused = false;
                activeMetrics = null;
                FinishMetrics(metrics);
                PocCache.WriteResumeState(
                    activeJobKind, activeOperation.ToString(), completedItems, totalItems,
                    currentResource, currentStage, currentCacheStatus, metrics.Outcome);
            }
        }

        private IEnumerator ProcessFarTargetRoutine(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            DaggerfallMesh daggerfallMesh,
            Mesh source,
            Material[] materials,
            int[] textureKeys,
            string blockName,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            Mesh acceptedPartialMesh,
            JobOperation operation,
            string cacheScope,
            RunMetrics metrics,
            FarTargetResult result)
        {
            Mesh baseProxy = acceptedPartialMesh;
            Mesh cachedCandidate = null;
            bool ownsBaseProxy = false;
            try
            {
                if (archiveCount > MaximumFarTextureArchives)
                {
                    result.Detail = "distinct archive count exceeds POC bound=" + MaximumFarTextureArchives;
                    yield break;
                }

                if (baseProxy == null)
                {
                    FarColorSampleResult sample = new FarColorSampleResult();
                    yield return SampleSequentialMaterialColorsRoutine(
                        blockName, materials, textureKeys, daggerfallMesh,
                        genericWindowEmissionSlotMask, metrics, sample);
                    if (sample.Cancelled)
                    {
                        result.Cancelled = true;
                        yield break;
                    }
                    if (!sample.Succeeded)
                    {
                        result.Detail = "color fallback=" + sample.Error;
                        yield break;
                    }

                    PortableRuntimeV2ExteriorFarProxyMeshBuildResult proxyBuild = null;
                    BeginMeasuredStage(blockName, farPreparation != null && farPreparation.Proxy != null && farPreparation.Source == source
                        ? "recolor retained FAR proxy" : "build bounded FAR proxy mesh", 1);
                    try
                    {
                        Mesh preparedProxy;
                        string recolorError;
                        bool reusedProxy = farPreparation != null &&
                            farPreparation.TryRecolor(source, sample.Colors, out preparedProxy, out recolorError);
                        if (reusedProxy)
                            proxyBuild = new PortableRuntimeV2ExteriorFarProxyMeshBuildResult { Succeeded = true,
                                Mesh = farPreparation.Proxy, SourceTriangleCount = (int)farPreparation.Proxy.GetIndexCount(0) / 3 };
                        else
                        {
                            proxyBuild = PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                                source, sample.Colors, PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
                            if (farPreparation != null && proxyBuild.Succeeded)
                                farPreparation.KeepProxy(source, proxyBuild.Mesh);
                        }
                        ReportMeasuredStageProgress(1, 1);
                    }
                    finally
                    {
                        EndMeasuredStage();
                    }
                    if (proxyBuild == null || !proxyBuild.Succeeded || proxyBuild.Mesh == null)
                    {
                        result.Detail = "proxy builder rejected=" +
                            (proxyBuild == null ? "no result" : proxyBuild.Failure + ":" + proxyBuild.FailureDetail);
                        yield break;
                    }
                    baseProxy = proxyBuild.Mesh;
                    ownsBaseProxy = farPreparation == null;
                    result.Detail = "sequentialArchiveLoads=" + archiveCount +
                        " maxConcurrentArchives=" + sample.MaxConcurrentArchives +
                        " sourceTriangles=" + proxyBuild.SourceTriangleCount;
                }
                else
                {
                    result.Detail = "acceptedPartialCatalogMesh=true";
                }

                TraceConditionBoundary(ConditionBoundary.ExtractionDone);
                TraceConditionBoundary(ConditionBoundary.InputReady);
                int proxyTriangles = (int)(baseProxy.GetIndexCount(0) / 3);
                if (proxyTriangles <= 0 || proxyTriangles > MaximumFarSimplifierInputTriangles)
                {
                    result.Detail += " simplifier input triangle count=" + proxyTriangles +
                        " exceeds bounded POC limit=" + MaximumFarSimplifierInputTriangles;
                    yield break;
                }

                bool complexTarget = archiveCount > 8;
                float[] targetRatios = complexTarget
                    ? ComplexFarTargetTriangleRatios
                    : OrdinaryFarTargetTriangleRatios;
                ulong inputMeshHash;
                BeginMeasuredStage(blockName, "hash FAR source mesh", 1);
                try
                {
                    inputMeshHash = farPreparation != null && farPreparation.Proxy == baseProxy
                        ? ComputeMeshHashStreams(farPreparation.ProxyVertices, farPreparation.ProxyNormals, baseProxy.colors32, farPreparation.ProxyIndices)
                        : ComputeMeshHash(baseProxy);
                    ReportMeasuredStageProgress(1, 1);
                }
                finally
                {
                    EndMeasuredStage();
                }
                ulong inputHash = ComputeFarCacheInputHash(
                    blockName, inputMeshHash, source.bounds, archiveCount,
                    FarTargetRatioSearchSemantic, cacheScope);
                ulong legacyInputHash = ComputeFarCacheInputHash(
                    blockName, inputMeshHash, source.bounds, archiveCount,
                    LegacyFarTargetRatioSearchSemanticV1, cacheScope);
                string cacheKey = MakeSafeBlockKey(blockName) + "_" + inputMeshHash.ToString("X16", CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(cacheScope))
                    cacheKey += "_" + cacheScope;

                FarSharedContext sharedContext;
                string sharedContextError;
                DaggerfallMesh currentDaggerfallMesh = daggerfallMesh != null
                    ? daggerfallMesh
                    : target == null ? null : target.GetComponent<DaggerfallMesh>();
                bool sharedContextReady = TryCreateFarSharedContextCore(
                    blockName, source, materials, textureKeys, archiveCount,
                    archiveCapOnly, genericWindowEmissionSlotMask,
                    currentDaggerfallMesh, baseProxy, targetRatios, inputMeshHash,
                    out sharedContext, out sharedContextError, farPreparation);
                if (sharedContextReady) sharedContext.Trace = activeConditionTrace;
#if UNITY_EDITOR
                if(sharedContextReady&&activeConditionTrace!=null)activeConditionTrace.EditorGeometryPolicy=sharedContext.GeometryIdentity;
#endif
                if (sharedContextReady && !string.IsNullOrEmpty(cacheScope))
                    sharedContext.CacheRoot = PocCache.GetFarSharedRoot(cacheScope);
                if (sharedContextReady)
                    metrics.FarMappingsProcessed++;
                else if (!string.IsNullOrEmpty(sharedContextError))
                    metrics.FarCacheFailures++;

                PortableRuntimeV2FarSharedGeometryPayload sharedGeometry = null;
                string sharedGeometryPayloadId = null;
                Mesh sharedCandidate = null;
                bool exactSharedMappingHit = false;
                FarRecord farRecord = null;
                string cacheError = null;
                bool foundRecord = false;
                bool usedLegacyInputHash = false;
                byte[] cachedBytes = null;
                bool warmGeometry = sharedContextReady && operation == JobOperation.Prepare &&
                    TryUsePreparedCandidate(sharedContext, baseProxy, out farRecord, out sharedCandidate, out sharedGeometry);
                if (warmGeometry)
                {
                    foundRecord = true;
                    sharedGeometryPayloadId = farPreparation.GeometryPayloadId;
                    geometryStatus = "reused / validated";
                }
                BeginMeasuredStage(blockName, warmGeometry ? "reuse validated RMB geometry" : "read exact FAR condition mapping", 1);
                try
                {
                    if (sharedContextReady && !warmGeometry)
                    {
                        foundRecord = TryReadFarSharedCandidate(
                            sharedContext, baseProxy, operation == JobOperation.Prepare,
                            out farRecord, out sharedCandidate, out sharedGeometry,
                            out sharedGeometryPayloadId, out exactSharedMappingHit, out cacheError);
                    }
                    ReportMeasuredStageProgress(1, 1);
                }
                finally
                {
                    EndMeasuredStage();
                }

                TraceConditionBoundary(ConditionBoundary.LookupDone);
                if (foundRecord)
                {
                    geometryStatus = warmGeometry ? "reused / validated" : "reused / validating";
                    metrics.FarCacheHits++;
                    metrics.FarGeometryPayloadsReused++;
                    if (exactSharedMappingHit)
                    {
                        metrics.FarColorPayloadsReused++;
                        metrics.FarMappingsReused++;
                    }
                    result.Detail += exactSharedMappingHit
                        ? " sharedConditionMapping=hit"
                        : " sharedGeometry=reused-for-condition";
                }
                UpdateFarProgressStatus(metrics);

                // Verify/Reload may read old FAR envelopes, but Prepare routes
                // new output through the packed format and never rewrites or
                // migrates a legacy per-RMB file in place.
                if (!foundRecord && operation != JobOperation.Prepare)
                {
                    BeginMeasuredStage(blockName, "read legacy FAR cache record", 1);
                    try
                    {
                        foundRecord = TryReadFarCacheRecord(
                            cacheKey, inputHash, legacyInputHash, inputMeshHash,
                            out cachedBytes, out farRecord,
                            out usedLegacyInputHash, out cacheError);
                        ReportMeasuredStageProgress(1, 1);
                    }
                    finally
                    {
                        EndMeasuredStage();
                    }
                    if (foundRecord)
                        metrics.FarCacheHits++;
                }
                if (!foundRecord)
                    metrics.FarCacheMisses++;
                UpdateFarProgressStatus(metrics);

                if (!sharedContextReady && operation == JobOperation.Prepare)
                {
                    result.Detail += " shared FAR identity rejected=" + (sharedContextError ?? "unknown identity error");
                    yield break;
                }

                if (foundRecord)
                {
                    if (usedLegacyInputHash)
                        result.Detail += " cacheSemantic=legacy-v1-compatible";
                    BeginMeasuredStage(blockName, warmGeometry ? "recolor retained FAR candidate" : "reconstruct cached FAR Mesh", 1);
                    try
                    {
                        cachedCandidate = sharedCandidate ?? CreateMesh(farRecord);
                        sharedCandidate = null;
                        ReportMeasuredStageProgress(1, 1);
                    }
                    finally
                    {
                        EndMeasuredStage();
                    }
                    result.Outcome = "cache-hit";
                }
                else
                {
                    if (operation != JobOperation.Prepare)
                    {
                        result.Outcome = "verified-cache-missing";
                        result.Detail += " no valid persisted FAR record; Verify and Reload never generate candidates. Run Prepare first.";
                        yield break;
                    }

                    geometryStatus = "generating";
                    MeshCpuData proxyData;
                    BeginMeasuredStage(blockName, "snapshot FAR mesh for worker", 1);
                    try
                    {
                        proxyData = CaptureMeshCpuData(baseProxy, true);
                        ReportMeasuredStageProgress(1, 1);
                    }
                    finally
                    {
                        EndMeasuredStage();
                    }

                    FarWorkerControl worker = new FarWorkerControl(this);
                    lock (statusGate)
                        activeWorker = worker;
                    Stopwatch simplificationWatch = Stopwatch.StartNew();
                    Task<FarCpuSearchResult> searchTask = null;
                    string workerStartError = null;
                    try
                    {
                        Bounds originalBounds = source.bounds;
                        searchTask = PortableRuntimeV2FarWorkerSignal.StartDedicated(() => RunFarCpuSearch(
                            proxyData, originalBounds, proxyTriangles, targetRatios,
                            blockName, worker));
                    }
                    catch (Exception exception)
                    {
                        workerStartError = "worker start failed: " + exception.GetType().Name + ": " + exception.Message;
                    }

                    if (searchTask == null)
                    {
                        lock (statusGate)
                            if (ReferenceEquals(activeWorker, worker)) activeWorker = null;
                        worker.Finish();
                        worker.Dispose();
                        result.Detail += " " + workerStartError;
                        yield break;
                    }

                    bool stallCancellationRequested = false;
                    while (!searchTask.IsCompleted)
                    {
                        if (!stallCancellationRequested)
                            stallCancellationRequested = worker.TryCancelIfStalled();
                        if (stallCancellationRequested && worker.IsStallCancellationExpired)
                        {
                            string stallError = "FAR CPU worker did not reach a cancellation checkpoint within " +
                                FarWorkerCancelGraceMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms after " +
                                FarWorkerStallTimeoutMilliseconds.ToString(CultureInfo.InvariantCulture) +
                                " ms without progress; the job was cancelled and the worker quarantined";
                            QuarantineFarWorker(searchTask, worker, stallError);
                            result.Cancelled = true;
                            result.Detail += " " + stallError;
                            yield break;
                        }
                        long waitingAt = Stopwatch.GetTimestamp();
                        workerWaitFrames++;
                        yield return null;
                        workerWaitTicks += Stopwatch.GetTimestamp() - waitingAt;
                    }
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics))
                    {
                        simplificationWatch.Stop();
                        metrics.FarSimplificationMilliseconds += simplificationWatch.ElapsedMilliseconds;
                        result.Cancelled = true;
                        lock (statusGate)
                            if (ReferenceEquals(activeWorker, worker)) activeWorker = null;
                        metrics.StageDetails.AddRange(worker.GetStageDetails());
                        worker.Dispose();
                        yield break;
                    }

                    FarCpuSearchResult search;
                    try
                    {
                        search = searchTask.GetAwaiter().GetResult();
                    }
                    catch (Exception exception)
                    {
                        search = new FarCpuSearchResult
                        {
                            Error = "FAR worker failed: " + exception.GetType().Name + ": " + exception.Message,
                        };
                    }
                    lock (statusGate)
                        if (ReferenceEquals(activeWorker, worker)) activeWorker = null;
                    metrics.StageDetails.AddRange(worker.GetStageDetails());
                    worker.Dispose();
                    simplificationWatch.Stop();
                    metrics.FarSimplificationMilliseconds += simplificationWatch.ElapsedMilliseconds;

                    if (!PortableRuntimeV2FarWorkerSignal.CanPublishResult(
                            searchTask, search.Cancelled, search.Error))
                    {
                        if (search.Cancelled)
                            result.Cancelled = true;
                        else
                            result.Detail += " FAR worker result was incomplete, faulted, or rejected; no cache output was published" +
                                (string.IsNullOrEmpty(search.Error) ? string.Empty : " error=" + search.Error);
                        yield break;
                    }

                    bool generateExactGeometryMerge = search.Simplification == null;
                    string exactGeometryMergeRejection;
                    if (generateExactGeometryMerge &&
                        !TryCanUseExactGeometryFarMaterialMerge(
                            source, baseProxy, acceptedPartialMesh, archiveCount,
                            out exactGeometryMergeRejection))
                    {
                        // A source at or below the simplifier floor can never
                        // reach a supported target ratio, and a single-submesh
                        // source has no material merge to perform. The proxy is
                        // then the only lossless FAR payload, so it is accepted
                        // as-is; the structural, hash, silhouette and bounds
                        // gates below still run. Recorded as
                        // fallback=source-below-simplify-floor so the receipt
                        // never claims a simplification that did not happen.
                        if (!IsBelowFarSimplifyFloor(proxyTriangles) ||
                            !CanAcceptSourceAsFarPayload(baseProxy))
                        {
                            result.Detail += " exactGeometryMaterialMergeRejected=" + exactGeometryMergeRejection +
                                " bounded simplifier attempts=" + search.AttemptCount +
                                " fallback=" + (search.Failure ?? "simplifier returned no candidate");
                            yield break;
                        }
                        result.Detail += " sourceTriangles=" + proxyTriangles +
                            " sourceBelowFloor=" + FarSourceSimplifyFloorTriangles +
                            " fallback=source-below-simplify-floor";
                    }
                    if (!generateExactGeometryMerge && search.MinimumSilhouetteIou < MinimumSilhouetteIou)
                    {
                        result.Detail += " worker silhouette IoU " +
                            search.MinimumSilhouetteIou.ToString("F4", CultureInfo.InvariantCulture) +
                            " is below " + MinimumSilhouetteIou.ToString("F2", CultureInfo.InvariantCulture);
                        yield break;
                    }

                    int[] candidateColorSourceIndices;
                    if (generateExactGeometryMerge)
                    {
                        cachedCandidate = Instantiate(baseProxy);
                        if (cachedCandidate == null)
                        {
                            result.Detail += " whole-source FAR candidate clone failed";
                            yield break;
                        }
                        cachedCandidate.name = (IsBelowFarSimplifyFloor(proxyTriangles)
                            ? "SourceFloorFarProxy_" : "ExactGeometryFarProxy_") + MakeSafeBlockKey(blockName);
                        if (!BoundsApproximately(source.bounds, cachedCandidate.bounds))
                        {
                            result.Detail += " whole-source candidate bounds differ from the source";
                            yield break;
                        }
                        farRecord = CaptureFarRecord(
                            cachedCandidate, inputMeshHash, 0, 0, proxyTriangles,
                            0, 0f, 1f);
                        candidateColorSourceIndices = new int[baseProxy.vertexCount];
                        for (int i = 0; i < candidateColorSourceIndices.Length; i++)
                            candidateColorSourceIndices[i] = i;
                        // The source-below-floor receipt is already in Detail;
                        // do not append a second, contradictory fallback key.
                        if (!IsBelowFarSimplifyFloor(proxyTriangles))
                            result.Detail += " bounded simplifier attempts=" + search.AttemptCount +
                                " fallback=" + (search.Failure ?? "no simplified candidate") +
                                " exactGeometryMaterialMerge=true";
                    }
                    else
                    {
                        PortableRuntimeV2FarMeshSimplificationResult accepted = search.Simplification;
                        int candidateTriangles = accepted.Indices == null ? 0 : accepted.Indices.Length / 3;
                        int expectedTargetTriangles = Mathf.CeilToInt(proxyTriangles * accepted.TargetTriangleRatio);
                        if (accepted.TargetTriangleOverrun != 0 || accepted.TargetTriangles != expectedTargetTriangles ||
                            candidateTriangles >= proxyTriangles || candidateTriangles > expectedTargetTriangles ||
                            !IsAllowedFarTargetTriangleRatio(accepted.TargetTriangleRatio, complexTarget) ||
                            !IsAllowedFarEdgeScaleDenominator(search.EdgeScaleDenominator))
                        {
                            result.Detail += " worker candidate failed the strict target/topology policy";
                            yield break;
                        }

                        BeginMeasuredStage(blockName, "create simplified FAR Mesh", 1);
                        try
                        {
                            cachedCandidate = PortableRuntimeV2FarMeshSimplifier.CreateUnityMesh(
                                accepted, MakeSafeBlockKey(blockName));
                            ReportMeasuredStageProgress(1, 1);
                        }
                        finally
                        {
                            EndMeasuredStage();
                        }
                        farRecord = CaptureFarRecord(
                            cachedCandidate, inputMeshHash, accepted.EdgeCollapses,
                            accepted.BoundaryEdgeCollapses, accepted.TargetTriangles,
                            accepted.TargetTriangleOverrun, search.EdgeScaleDenominator,
                            accepted.TargetTriangleRatio);
                        candidateColorSourceIndices = accepted.ColorSourceIndices;
                    }
                    farRecord.ColorSourceIndices = candidateColorSourceIndices;
                    sharedGeometry = CreateFarSharedGeometryPayload(
                        sharedContext, farRecord, candidateColorSourceIndices, baseProxy.vertexCount);
                    if (sharedGeometry == null)
                    {
                        result.Detail += " shared FAR geometry payload could not be formed";
                        yield break;
                    }
                    result.Outcome = "built-shared-geometry-candidate";
                }

                if (cachedCandidate == null || cachedCandidate.vertexCount <= 0 ||
                    cachedCandidate.subMeshCount != 1 || cachedCandidate.GetIndexCount(0) % 3 != 0)
                {
                    result.Detail += " persisted mesh structural validation failed";
                    result.Outcome = "stock-renderer-fallback";
                    yield break;
                }
                BeginMeasuredStage(blockName, "verify persisted FAR candidate hash", 1);
                ulong candidateHash;
                try
                {
                    candidateHash = warmGeometry ? farRecord.CandidateMeshHash : ComputeMeshHash(cachedCandidate);
                    ReportMeasuredStageProgress(1, 1);
                }
                finally
                {
                    EndMeasuredStage();
                }
                if (farRecord == null || candidateHash != farRecord.CandidateMeshHash)
                {
                    result.Detail += " persisted FAR candidate mesh hash differs from the verified cache record";
                    result.Outcome = "stock-renderer-fallback";
                    yield break;
                }

                FarSilhouetteResult silhouette = new FarSilhouetteResult();
                if (warmGeometry)
                { silhouette.Passed = true; silhouette.MinimumIou = farPreparation.MinimumIou; }
                else
                {
                    if (farPreparation != null) farPreparation.SilhouetteChecks++;
                    yield return CompareSilhouettesRoutine(baseProxy, cachedCandidate, blockName, metrics, silhouette);
                }
                if (silhouette.Cancelled)
                {
                    result.Cancelled = true;
                    yield break;
                }
                if (!silhouette.Passed)
                {
                    // A source at or below the simplify floor has no meaningful
                    // proxy to validate. When its orthographic silhouette is
                    // empty, the target is not applicable to FAR rather than a
                    // rejected cache record: stock rendering already draws the
                    // same tiny mesh.
                    bool tinySourceSilhouette = IsBelowFarSimplifyFloor(proxyTriangles) &&
                        !string.IsNullOrEmpty(silhouette.Error) &&
                        silhouette.Error.IndexOf("is empty", StringComparison.OrdinalIgnoreCase) >= 0;
                    result.Detail += " persisted silhouette fallback=" + silhouette.Error;
                    if (tinySourceSilhouette)
                    {
                        result.NotApplicable = true;
                        result.Outcome = "not-applicable-tiny-source";
                        result.Detail += " classification=not-applicable-tiny-source";
                    }
                    else
                    {
                        result.Outcome = "stock-renderer-fallback";
                    }
                    yield break;
                }

                int persistedCandidateTriangles = (int)(cachedCandidate.GetIndexCount(0) / 3);
                bool validatedExactGeometryMerge = IsExactGeometryFarMaterialMergeRecord(
                    farRecord, source, baseProxy, acceptedPartialMesh, cachedCandidate,
                    archiveCount, inputMeshHash, candidateHash);
                bool validatedSourceFloorPayload = !validatedExactGeometryMerge && IsSourceFloorFarRecord(
                    farRecord, baseProxy, cachedCandidate, inputMeshHash, candidateHash);
                bool validatedWholeSourcePayload = validatedExactGeometryMerge || validatedSourceFloorPayload;
                if (farRecord == null ||
                    (!validatedWholeSourcePayload && !IsAllowedFarTargetTriangleRatio(farRecord.TargetTriangleRatio, complexTarget)))
                {
                    result.Outcome = "stock-renderer-fallback";
                    result.Detail += " cached candidate target-ratio policy is invalid";
                    yield break;
                }
                int targetTriangles = validatedWholeSourcePayload
                    ? proxyTriangles
                    : Mathf.CeilToInt(proxyTriangles * farRecord.TargetTriangleRatio);
                if (validatedWholeSourcePayload
                    ? persistedCandidateTriangles != proxyTriangles
                    : persistedCandidateTriangles >= proxyTriangles || persistedCandidateTriangles > targetTriangles ||
                        farRecord.TargetTriangles != targetTriangles || farRecord.TargetTriangleOverrun != 0)
                {
                    result.Outcome = "stock-renderer-fallback";
                    result.Detail += " cached candidate failed target-triangle/topology gate";
                    yield break;
                }
                if (!validatedWholeSourcePayload && !IsAllowedFarEdgeScaleDenominator(farRecord.EdgeScaleDenominator))
                {
                    result.Outcome = "stock-renderer-fallback";
                    result.Detail += " cached candidate edge-scale policy is invalid";
                    yield break;
                }
                result.OutputBytes = EstimateMeshPayloadBytes(cachedCandidate);
                result.Detail += " ratio=" + (persistedCandidateTriangles / Mathf.Max(1f, proxyTriangles)).ToString("F3", CultureInfo.InvariantCulture) +
                    " targetRatio=" + farRecord.TargetTriangleRatio.ToString("F3", CultureInfo.InvariantCulture) +
                    " edgeScaleDenominator=" + farRecord.EdgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                    " minSilhouetteIoU=" + silhouette.MinimumIou.ToString("F4", CultureInfo.InvariantCulture) +
                    " edgeCollapses=" + farRecord.EdgeCollapses +
                    " boundaryCollapses=" + farRecord.BoundaryEdgeCollapses +
                    (validatedExactGeometryMerge ? " exactGeometryMaterialMerge=true" : string.Empty) +
                    (validatedSourceFloorPayload ? " fallback=source-below-simplify-floor" : string.Empty) +
                    " boundsPreserved=" + BoundsApproximately(source.bounds, cachedCandidate.bounds) +
                    " cacheScope=" + (string.IsNullOrEmpty(cacheScope) ? "default" : cacheScope);
                if (!BoundsApproximately(source.bounds, cachedCandidate.bounds))
                {
                    result.Outcome = "stock-renderer-fallback";
                    result.Detail += " bounds gate failed";
                    yield break;
                }

                TraceConditionBoundary(ConditionBoundary.Validated);
                if (operation == JobOperation.Prepare && !exactSharedMappingHit)
                {
                    if (sharedGeometry == null)
                    {
                        metrics.FarCacheFailures++;
                        result.Detail += " validated candidate has no lossless source-color remap; packed output was not written";
                        yield break;
                    }
                    bool geometryPayloadReused;
                    bool colorPayloadReused;
                    long packedBytesWritten;
                    string writeError;
                    BeginMeasuredStage(blockName, warmGeometry ? "publish exact condition colors and mapping" : "append validated shared FAR geometry and condition colors", 1);
                    try
                    {
                        TraceConditionBoundary(ConditionBoundary.PayloadStarted);
                        geometryPayloadReused = warmGeometry;
                        bool persisted = warmGeometry
                            ? TryPublishPreparedColors(sharedContext, farPreparation, cachedCandidate, candidateHash,
                                out colorPayloadReused, out packedBytesWritten, out writeError)
                            : TryPersistFarSharedCandidate(sharedContext, sharedGeometry, cachedCandidate,
                                out geometryPayloadReused, out colorPayloadReused, out packedBytesWritten, out writeError);
                        if (!persisted)
                        {
                            metrics.FarCacheFailures++;
                            result.Detail += " shared pack write rejected=" + writeError;
                            yield break;
                        }
                        ReportMeasuredStageProgress(1, 1);
                    }
                    finally
                    {
                        EndMeasuredStage();
                    }
                    TraceConditionBoundary(ConditionBoundary.PayloadDone);
                    TraceConditionBoundary(ConditionBoundary.MappingCommitted);
                    metrics.FarPackedBytes += packedBytesWritten;
                    if (packedBytesWritten == 0) metrics.FarMappingsReused++;
                    else metrics.FarMappingsCreated++;
                    if (!foundRecord)
                    {
                        if (geometryPayloadReused)
                            metrics.FarGeometryPayloadsReused++;
                        else
                            metrics.FarGeometryPayloadsGenerated++;
                    }
                    if (colorPayloadReused)
                        metrics.FarColorPayloadsReused++;
                    else
                        metrics.FarColorPayloadsGenerated++;
                    long approximateLegacyMeshBytes = EstimateMeshPayloadBytes(cachedCandidate);
                    metrics.FarBytesSavedEstimate += Math.Max(0L, approximateLegacyMeshBytes - packedBytesWritten);
                    UpdateFarProgressStatus(metrics);
                    result.Detail += " farPackBytesWritten=" + packedBytesWritten.ToString(CultureInfo.InvariantCulture) +
                        " geometryPayload=" + (geometryPayloadReused ? "reused" : "generated") +
                        " colorPayload=" + (colorPayloadReused ? "reused" : "generated");
                    yield return SafeCheckpoint();
                    if (StopForCancellation(metrics))
                    {
                        result.Cancelled = true;
                        yield break;
                    }
                }

                if (farPreparation != null && sharedGeometry != null && sharedContextReady)
                {
                    if (farPreparation.Candidate != cachedCandidate) farPreparation.ClearGeometry();
                    farPreparation.Geometry = sharedGeometry;
                    farPreparation.ValidatedIdentity = sharedContext.GeometryIdentity;
                    farPreparation.MinimumIou = silhouette.MinimumIou;
                    if (sharedGeometryPayloadId == null)
                        PortableRuntimeV2FarPackStore.TryReadGeometryReference(sharedContext.CacheRoot ?? PocCache.FarSharedRoot,
                            sharedContext.GeometryIdentity, sharedContext.GeometrySourceFingerprint,
                            sharedContext.PolicyFingerprint, out sharedGeometryPayloadId, out _);
                    farPreparation.GeometryPayloadId = sharedGeometryPayloadId;
                    farPreparation.Candidate = cachedCandidate;
                    if(ReuseValidatedFarGeometry&&editorConditionPipeline!=null)farPreparation.RememberPhase128Geometry();
                    geometryStatus = warmGeometry || foundRecord ? "reused / validated" : "generated / validated";
                }
                result.Outcome += operation == JobOperation.Verify
                    ? "-verified-not-installed"
                    : operation == JobOperation.Reload
                        ? "-reloaded-not-installed"
                        : "-not-installed";
                result.Succeeded = true;
            }
            finally
            {
                if (cachedCandidate != null && (farPreparation == null || farPreparation.Candidate != cachedCandidate))
                    Destroy(cachedCandidate);
                if (ownsBaseProxy && baseProxy != null)
                    Destroy(baseProxy);
            }
        }

        private IEnumerator SampleSequentialMaterialColorsRoutine(
            string blockName,
            Material[] materials,
            int[] textureKeys,
            DaggerfallMesh daggerfallMesh,
            ulong genericWindowEmissionSlotMask,
            RunMetrics metrics,
            FarColorSampleResult result)
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || string.IsNullOrEmpty(dfUnity.Arena2Path) ||
                materials == null || textureKeys == null || daggerfallMesh == null ||
                materials.Length != textureKeys.Length)
            {
                result.Error = "validated DFU/slot references are unavailable";
                yield break;
            }

            var phase128Identity=GroupFarTextureIdentity&&editorConditionPipeline!=null&&farPreparation!=null?farPreparation.TextureAverages:null;
            phase128Identity?.BeginConditionIdentity();
            result.Colors = new Color32[materials.Length];
            Stopwatch sliceWatch = Stopwatch.StartNew();
            BeginMeasuredStage(blockName, "sample condition material colors (active, excluding yields)", materials.Length);
            try
            {
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    bool reusedAverage;
                    if (!TryGetSequentialMaterialColorAtSlot(
                        dfUnity, materials, textureKeys, daggerfallMesh,
                        genericWindowEmissionSlotMask, slot,
                        out result.Colors[slot], out result.Error, farPreparation, out reusedAverage))
                        yield break;
                    result.MaxConcurrentArchives = Math.Max(result.MaxConcurrentArchives, 1);
                    ReportMeasuredStageProgress(slot + 1, materials.Length);
                    if (!reusedAverage || pauseRequested || cancelRequested || (slot + 1) % 8 == 0 || sliceWatch.ElapsedMilliseconds >= 4)
                    {
                        if (activeStageMeter != null) activeStageMeter.Watch.Stop();
                        yield return SafeCheckpoint();
                        if (activeStageMeter != null) activeStageMeter.Watch.Start();
                        sliceWatch.Restart();
                    }
                    if (cancelRequested) { result.Cancelled = true; yield break; }
                }
                if(phase128Identity!=null&&!phase128Identity.EndConditionIdentity(out result.Error))yield break;
                result.Succeeded = true;
            }
            finally {
                phase128Identity?.AbandonConditionIdentity();
                EndMeasuredStage(); }
        }

        private static bool TryGetSequentialMaterialColorAtSlot(
            DaggerfallUnity dfUnity,
            Material[] materials,
            int[] textureKeys,
            DaggerfallMesh daggerfallMesh,
            ulong genericWindowEmissionSlotMask,
            int slot,
            out Color32 color,
            out string error, FarPreparationContext prepared, out bool reusedAverage)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(2,"TryGetSequentialMaterialColorAtSlot"))
            {
#endif

            color = new Color32(255, 255, 255, 255);
            reusedAverage = false;
            error = null;
            int archive, record, frame;
            MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
            archive = ClimateSwaps.ApplyClimate(archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);
            if (archive < 0 || record < 0 || frame != 0)
                return Fail("unsupported texture identity at material slot " + slot, out error);
            bool isExteriorWindow = ClimateSwaps.IsExteriorWindow(archive, record);
            bool isEmissive = dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record);
            bool approvedWindowApproximation = slot < 63 &&
                (genericWindowEmissionSlotMask & (1UL << slot)) != 0;
            if (approvedWindowApproximation && !isExteriorWindow)
                return Fail("production-approved emission slot is not an exterior window at slot " + slot, out error);
            if (TextureFile.IsSpectralArchive(archive) ||
                (isExteriorWindow && !approvedWindowApproximation) ||
                (isEmissive && !approvedWindowApproximation) ||
                TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame))
                return Fail("texture semantics are outside the ordinary opaque FAR contract at slot " + slot, out error);

            Color32 average;
            bool sampled = prepared == null
                ? TryAverageTextureColorSequential(dfUnity.Arena2Path, archive, record, out average, out error)
                : prepared.TextureAverages.TryAverage(dfUnity.Arena2Path, archive, record, out average, out reusedAverage, out error);
            if (!sampled)
                return false;
            Color tint = materials[slot] != null && materials[slot].HasProperty("_Color")
                ? materials[slot].GetColor("_Color")
                : Color.white;
            color = PortableRuntimeV2ExteriorFarProxyColor.ApplyMaterialTint(
                average, tint, QualitySettings.activeColorSpace);
            if (color.a != 255)
                return Fail("material tint is not opaque at slot " + slot, out error);
            return true;
        
#if UNITY_EDITOR
            }
#endif
}

        private static FarCpuSearchResult RunFarCpuSearch(
            MeshCpuData proxy,
            Bounds originalBounds,
            int proxyTriangles,
            float[] targetRatios,
            string blockName,
            FarWorkerControl worker)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(10,"RunFarCpuSearch"))
            {
#endif

#if UNITY_EDITOR
            if (editorFarSilhouetteMode == 3 || editorFarSilhouetteMode == 5)
                return RunFarParallelAttemptSearch(proxy, originalBounds, proxyTriangles, targetRatios, blockName, worker);
#endif
            FarCpuSearchResult result = new FarCpuSearchResult
            {
                Failure = "simplifier returned no candidate",
                MinimumSilhouetteIou = 1.0,
            };
#if UNITY_EDITOR
            var sourceSilhouettes = editorFarCpuMeasurementsEnabled || editorFarSilhouetteMode != 4
                ? new FarSourceSilhouettes(proxy, worker, editorFarSilhouetteMode >= 4 ? 0 : editorFarSilhouetteMode, blockName) : null;
#endif
            try
            {
                // A source at or below the simplify floor cannot satisfy any
                // supported ratio's triangle-count gate (the least aggressive
                // ratio still rounds up to the full triangle count), so the
                // search would spend every bounded attempt to prove that. The
                // caller accepts the source proxy in this case.
                if (IsBelowFarSimplifyFloor(proxyTriangles))
                {
                    result.Failure = "source-below-simplify-floor";
                    return result;
                }
                for (int edgePass = 0;
                     edgePass < FarEdgeScaleDenominators.Length &&
                     result.AttemptCount < MaximumFarSimplifierAttempts && result.Simplification == null;
                     edgePass++)
                {
                    float edgeScaleDenominator = FarEdgeScaleDenominators[edgePass];
                    for (int ratioIndex = 0;
                         ratioIndex < targetRatios.Length &&
                         result.AttemptCount < MaximumFarSimplifierAttempts && result.Simplification == null;
                         ratioIndex++)
                    {
                        float targetRatio = targetRatios[ratioIndex];
                        int targetTriangles = Mathf.CeilToInt(proxyTriangles * targetRatio);
                        int maximumCollapseIterations = Mathf.Min(
                            MaximumFarSimplifierIterations,
                            Mathf.Max(1, proxyTriangles - targetTriangles));
                        result.AttemptCount++;
                        worker.Report("bounded simplifier attempts", result.AttemptCount, MaximumFarSimplifierAttempts);
                        PortableRuntimeV2FarMeshSimplificationResult simplified;
                        try
                        {
                            simplified = PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                                proxy.Vertices, proxy.Normals, proxy.Colors, proxy.Indices, originalBounds,
                                targetRatio, edgeScaleDenominator, 0, maximumCollapseIterations,
                                worker.Report);
                        }
                        catch (InvalidOperationException exception)
                        {
                            result.Failure = "targetRatio=" + targetRatio.ToString("R", CultureInfo.InvariantCulture) +
                                " edgeScaleDenominator=" + edgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                                " " + exception.Message;
                            continue;
                        }

                        int candidateTriangles = simplified == null || simplified.Indices == null
                            ? 0 : simplified.Indices.Length / 3;
                        if (simplified == null || simplified.TargetTriangleOverrun != 0 ||
                            simplified.TargetTriangles != targetTriangles || candidateTriangles >= proxyTriangles ||
                            candidateTriangles > targetTriangles)
                        {
                            result.Failure = "targetRatio=" + targetRatio.ToString("R", CultureInfo.InvariantCulture) +
                                " edgeScaleDenominator=" + edgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                                " target gate failed candidateTriangles=" + candidateTriangles +
                                " targetTriangles=" + targetTriangles +
                                " boundaryCollapses=" + (simplified == null ? -1 : simplified.BoundaryEdgeCollapses) +
                                " overrun=" + (simplified == null ? -1 : simplified.TargetTriangleOverrun);
                            continue;
                        }

                        MeshCpuData candidate = new MeshCpuData
                        {
                            Vertices = simplified.Vertices,
                            Indices = simplified.Indices,
                            Bounds = simplified.Bounds,
                        };
                        string silhouetteError;
                        double minimumIou;
                        if (!CompareFarSearchSilhouettes(
                                proxy, candidate, out minimumIou, out silhouetteError, worker.Report
#if UNITY_EDITOR
                                , sourceSilhouettes
#endif
                                ))
                        {
                            result.Failure = "targetRatio=" + targetRatio.ToString("R", CultureInfo.InvariantCulture) +
                                " edgeScaleDenominator=" + edgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                                " silhouette fallback=" + silhouetteError;
                            if (silhouetteError != null &&
                                silhouetteError.IndexOf("bounded raster work limit", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                result.AttemptCount = MaximumFarSimplifierAttempts;
                                break;
                            }
                            continue;
                        }

                        result.Simplification = simplified;
                        result.MinimumSilhouetteIou = minimumIou;
                        result.EdgeScaleDenominator = edgeScaleDenominator;
                    }
                }

                // Small RMBs can fail the silhouette gate because the stable
                // shortest-edge ordering repeatedly chooses the same unsafe
                // first collapse. After the ordinary bounded search is
                // exhausted, try a bounded set of alternate first collapses
                // at the least aggressive supported reduction. Every
                // candidate still passes the same topology, normal, bounds,
                // triangle-count, and silhouette checks before it can be
                // persisted.
                if (result.Simplification == null &&
                    proxyTriangles <= MaximumExactGeometryFarTriangles &&
                    targetRatios != null && targetRatios.Length > 0)
                {
                    float targetRatio = targetRatios[targetRatios.Length - 1];
                    float edgeScaleDenominator = FarEdgeScaleDenominators[FarEdgeScaleDenominators.Length - 1];
                    int targetTriangles = Mathf.CeilToInt(proxyTriangles * targetRatio);
                    if (targetTriangles <= proxyTriangles)
                    {
                        int maximumCollapseIterations = Mathf.Min(
                            MaximumFarSimplifierIterations,
                            Mathf.Max(1, proxyTriangles - targetTriangles));
                        for (int candidateOffset = 1;
                             candidateOffset <= MaximumFarAlternateEdgeCandidates &&
                             result.Simplification == null;
                             candidateOffset++)
                        {
                            result.AttemptCount++;
                            worker.Report(
                                "alternate small-mesh edge candidates",
                                candidateOffset,
                                MaximumFarAlternateEdgeCandidates);
                            PortableRuntimeV2FarMeshSimplificationResult simplified;
                            try
                            {
                                simplified = PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                                    proxy.Vertices, proxy.Normals, proxy.Colors, proxy.Indices, originalBounds,
                                    targetRatio, edgeScaleDenominator, 0, maximumCollapseIterations,
                                    worker.Report, candidateOffset, 1);
                            }
                            catch (InvalidOperationException exception)
                            {
                                result.Failure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                    " targetRatio=" + targetRatio.ToString("R", CultureInfo.InvariantCulture) +
                                    " edgeScaleDenominator=" + edgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                                    " " + exception.Message;
                                continue;
                            }

                            int candidateTriangles = simplified == null || simplified.Indices == null
                                ? 0 : simplified.Indices.Length / 3;
                            if (simplified == null || simplified.TargetTriangleOverrun != 0 ||
                                simplified.TargetTriangles != targetTriangles || candidateTriangles >= proxyTriangles ||
                                candidateTriangles > targetTriangles)
                            {
                                result.Failure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                    " failed triangle-count validation";
                                continue;
                            }

                            MeshCpuData candidate = new MeshCpuData
                            {
                                Vertices = simplified.Vertices,
                                Indices = simplified.Indices,
                                Bounds = simplified.Bounds,
                            };
                            string silhouetteError;
                            double minimumIou;
                            if (!CompareFarSearchSilhouettes(
                                    proxy, candidate, out minimumIou, out silhouetteError, worker.Report
#if UNITY_EDITOR
                                    , sourceSilhouettes
#endif
                                    ))
                            {
                                result.Failure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                    " silhouette fallback=" + silhouetteError;
                                if (silhouetteError != null &&
                                    silhouetteError.IndexOf("bounded raster work limit", StringComparison.OrdinalIgnoreCase) >= 0)
                                    break;
                                continue;
                            }

                            result.Simplification = simplified;
                            result.MinimumSilhouetteIou = minimumIou;
                            result.EdgeScaleDenominator = edgeScaleDenominator;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
            }
            catch (Exception exception)
            {
                result.Error = exception.GetType().Name + ": " + exception.Message;
            }
            finally
            {
#if UNITY_EDITOR
                sourceSilhouettes?.Dispose();
#endif
                worker.Finish();
            }
            return result;
        
#if UNITY_EDITOR
            }
#endif
}

        private IEnumerator CompareSilhouettesRoutine(
            Mesh source,
            Mesh candidate,
            string blockName,
            RunMetrics metrics,
            FarSilhouetteResult result)
        {
            MeshCpuData sourceData;
            MeshCpuData candidateData;
            BeginMeasuredStage(blockName, "snapshot meshes for silhouette validation", 1);
            try
            {
                if (!IsValidSilhouetteMesh(source) || !IsValidSilhouetteMesh(candidate))
                {
                    result.Error = "source/candidate does not meet readable single-submesh silhouette requirements";
                    yield break;
                }
                sourceData = CaptureMeshCpuData(source, false);
                candidateData = CaptureMeshCpuData(candidate, false);
                ReportMeasuredStageProgress(1, 1);
            }
            finally
            {
                EndMeasuredStage();
            }

            FarWorkerControl worker = new FarWorkerControl(this);
            lock (statusGate)
                activeWorker = worker;
            Task<FarSilhouetteResult> task = null;
            try
            {
                task = PortableRuntimeV2FarWorkerSignal.StartDedicated(() =>
                {
                    FarSilhouetteResult workerResult = new FarSilhouetteResult();
                    try
                    {
                        workerResult.Passed = TryCompareOrthographicSilhouettesData(
                            sourceData, candidateData, out workerResult.MinimumIou,
                            out workerResult.Error, worker.Report);
                    }
                    catch (OperationCanceledException)
                    {
                        workerResult.Cancelled = true;
                    }
                    catch (Exception exception)
                    {
                        workerResult.Error = exception.GetType().Name + ": " + exception.Message;
                    }
                    finally
                    {
                        worker.Finish();
                    }
                    return workerResult;
                });
            }
            catch (Exception exception)
            {
                result.Error = "silhouette worker start failed: " + exception.GetType().Name + ": " + exception.Message;
                worker.Finish();
            }

            if (task != null)
            {
                bool stallCancellationRequested = false;
                while (!task.IsCompleted)
                {
                    if (!stallCancellationRequested)
                        stallCancellationRequested = worker.TryCancelIfStalled();
                    if (stallCancellationRequested && worker.IsStallCancellationExpired)
                    {
                        result.Error = "FAR silhouette worker did not reach a cancellation checkpoint within " +
                            FarWorkerCancelGraceMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms after " +
                            FarWorkerStallTimeoutMilliseconds.ToString(CultureInfo.InvariantCulture) +
                            " ms without progress; the job was cancelled and the worker quarantined";
                        result.Cancelled = true;
                        QuarantineFarWorker(task, worker, result.Error);
                        yield break;
                    }
                    long waitingAt = Stopwatch.GetTimestamp();
                    workerWaitFrames++;
                    yield return null;
                    workerWaitTicks += Stopwatch.GetTimestamp() - waitingAt;
                }
                yield return SafeCheckpoint();
                if (StopForCancellation(metrics))
                {
                    result.Cancelled = true;
                }
                else
                {
                    try
                    {
                        FarSilhouetteResult completed = task.GetAwaiter().GetResult();
                        result.Passed = completed.Passed;
                        result.MinimumIou = completed.MinimumIou;
                        result.Error = completed.Error;
                        result.Cancelled = completed.Cancelled;
                    }
                    catch (Exception exception)
                    {
                        result.Error = exception.GetType().Name + ": " + exception.Message;
                    }
                }
            }
            lock (statusGate)
                if (ReferenceEquals(activeWorker, worker)) activeWorker = null;
            metrics.StageDetails.AddRange(worker.GetStageDetails());
            worker.Dispose();
        }

        private static bool ProcessFarTarget(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            Mesh source,
            Material[] materials,
            int[] textureKeys,
            string blockName,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            Mesh acceptedPartialMesh,
            JobOperation operation,
            bool retainValidatedCandidate,
            RunMetrics metrics,
            out string outcome,
            out string detail,
            out long outputBytes,
            out Mesh returnedCandidate)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.CacheConsume))
            {
#endif

            outcome = "rejected";
            detail = string.Empty;
            outputBytes = 0;
            returnedCandidate = null;
            Mesh baseProxy = null;
            Mesh cachedCandidate = null;
            double colorsMs = 0.0;
            double buildMs = 0.0;
            double meshHashMs = 0.0;
            double contextMs = 0.0;
            double readMs = 0.0;
            try
            {
                if (archiveCount > MaximumFarTextureArchives)
                {
                    detail = "distinct archive count exceeds POC bound=" + MaximumFarTextureArchives;
                    return false;
                }

                if (acceptedPartialMesh != null)
                {
                    baseProxy = acceptedPartialMesh;
                    detail = "acceptedPartialCatalogMesh=true";
                }
                else
                {
                    Color32[] colors;
                    string colorError;
                    int maxConcurrentArchives;
                    long colorsStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (!TryGetSequentialMaterialColors(
                        materials, textureKeys, target.GetComponent<DaggerfallMesh>(),
                        genericWindowEmissionSlotMask,
                        out colors, out maxConcurrentArchives, out colorError))
                    {
                        detail = "color fallback=" + colorError;
                        return false;
                    }
                    colorsMs = (System.Diagnostics.Stopwatch.GetTimestamp() - colorsStarted) *
                        1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    long buildStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                    PortableRuntimeV2ExteriorFarProxyMeshBuildResult proxyBuild =
                        PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                            source, colors, PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
                    buildMs = (System.Diagnostics.Stopwatch.GetTimestamp() - buildStarted) *
                        1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    if (colorsMs + buildMs >= 40.0)
                    {
                        UnityEngine.Debug.Log("[PRV2 LOAD] far-proxy-build block=" + (blockName ?? "<empty>") +
                            " colorsMs=" + colorsMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                            " buildMs=" + buildMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                            " archiveCount=" + archiveCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
                    if (!proxyBuild.Succeeded || proxyBuild.Mesh == null)
                    {
                        detail = "proxy builder rejected=" + proxyBuild.Failure + ":" + proxyBuild.FailureDetail;
                        return false;
                    }
                    baseProxy = proxyBuild.Mesh;
                    detail = "sequentialArchiveLoads=" + archiveCount + " maxConcurrentArchives=" + maxConcurrentArchives +
                        " sourceTriangles=" + proxyBuild.SourceTriangleCount;
                    colors = null;
                    proxyBuild = null;
                }

                int proxyTriangles = (int)(baseProxy.GetIndexCount(0) / 3);
                if (proxyTriangles <= 0 || proxyTriangles > MaximumFarSimplifierInputTriangles)
                {
                    detail += " simplifier input triangle count=" + proxyTriangles +
                        " exceeds bounded POC limit=" + MaximumFarSimplifierInputTriangles;
                    return false;
                }

                bool complexTarget = archiveCount > 8;
                float[] targetRatios = complexTarget
                    ? ComplexFarTargetTriangleRatios
                    : OrdinaryFarTargetTriangleRatios;
                long meshHashStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                ulong inputMeshHash = ComputeMeshHash(baseProxy);
                meshHashMs = (System.Diagnostics.Stopwatch.GetTimestamp() - meshHashStarted) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                ulong inputHash = ComputeFarCacheInputHash(
                    blockName, inputMeshHash, source.bounds, archiveCount,
                    FarTargetRatioSearchSemantic, null);
                ulong legacyInputHash = ComputeFarCacheInputHash(
                    blockName, inputMeshHash, source.bounds, archiveCount,
                    LegacyFarTargetRatioSearchSemanticV1, null);
                string cacheKey = MakeSafeBlockKey(blockName) + "_" + inputMeshHash.ToString("X16", CultureInfo.InvariantCulture);
                DaggerfallMesh daggerfallMesh = target == null ? null : target.GetComponent<DaggerfallMesh>();
                FarSharedContext sharedContext;
                string sharedContextError;
                long contextStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                bool sharedContextReady = TryCreateFarSharedContext(
                    blockName, source, materials, textureKeys, archiveCount,
                    archiveCapOnly, genericWindowEmissionSlotMask, daggerfallMesh,
                    baseProxy, targetRatios, inputMeshHash,
                    out sharedContext, out sharedContextError);
                contextMs = (System.Diagnostics.Stopwatch.GetTimestamp() - contextStarted) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (metrics != null && sharedContextReady)
                    metrics.FarMappingsProcessed++;
                else if (metrics != null && !string.IsNullOrEmpty(sharedContextError))
                    metrics.FarCacheFailures++;

                FarRecord farRecord = null;
                Mesh sharedCandidate = null;
                PortableRuntimeV2FarSharedGeometryPayload sharedGeometry = null;
                string sharedGeometryPayloadId = null;
                bool exactSharedMappingHit = false;
                string cacheError = null;
                long readStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                bool foundRecord = sharedContextReady && TryReadFarSharedCandidate(
                    sharedContext, baseProxy, operation == JobOperation.Prepare,
                    out farRecord, out sharedCandidate, out sharedGeometry,
                    out sharedGeometryPayloadId, out exactSharedMappingHit, out cacheError);
                readMs = (System.Diagnostics.Stopwatch.GetTimestamp() - readStarted) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (meshHashMs + contextMs + readMs >= 60.0)
                {
                    UnityEngine.Debug.Log("[PRV2 LOAD] far-phases block=" + (blockName ?? "<empty>") +
                        " meshHashMs=" + meshHashMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                        " contextMs=" + contextMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                        " readMs=" + readMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
                        " hit=" + foundRecord +
                        " exact=" + exactSharedMappingHit);
                }
                bool usedLegacyInputHash = false;
                if (exactSharedMappingHit && sharedContextReady && sharedContext != null)
                    RecordFarSourceMapping(
                        source, textureKeys, archiveCount, archiveCapOnly,
                        genericWindowEmissionSlotMask, daggerfallMesh, sharedContext.MappingId);
                byte[] cachedBytes = null;
                if (foundRecord)
                {
                    if (metrics != null)
                    {
                        metrics.FarCacheHits++;
                        metrics.FarGeometryPayloadsReused++;
                        if (exactSharedMappingHit)
                        {
                            metrics.FarColorPayloadsReused++;
                            metrics.FarMappingsReused++;
                        }
                    }
                    cachedCandidate = sharedCandidate;
                    sharedCandidate = null;
                    detail += exactSharedMappingHit
                        ? " sharedConditionMapping=hit"
                        : " sharedGeometry=reused-for-condition";
                    outcome = exactSharedMappingHit ? "shared-condition-cache-hit" : "shared-geometry-reused";
                }
                else if (operation != JobOperation.Prepare && TryReadFarCacheRecord(
                    cacheKey, inputHash, legacyInputHash, inputMeshHash,
                    out cachedBytes, out farRecord,
                    out usedLegacyInputHash, out cacheError))
                {
                    if (usedLegacyInputHash)
                        detail += " cacheSemantic=legacy-v1-compatible";
                    cachedCandidate = CreateMesh(farRecord);
                    outcome = "legacy-cache-hit-read-only";
                    if (metrics != null)
                        metrics.FarCacheHits++;
                }
                else
                {
                    if (metrics != null)
                        metrics.FarCacheMisses++;
                    if (!sharedContextReady && operation == JobOperation.Prepare)
                    {
                        detail += " shared FAR identity rejected=" + (sharedContextError ?? "unknown identity error");
                        outcome = "stock-renderer-fallback";
                        UpdateFarProgressStatus(metrics);
                        return false;
                    }
                    if (operation != JobOperation.Prepare)
                    {
                        outcome = "verified-cache-missing";
                        detail += " no valid persisted FAR record; Verify and Reload never generate candidates. Run Prepare first.";
                        UpdateFarProgressStatus(metrics);
                        return false;
                    }

                    Stopwatch simplificationWatch = Stopwatch.StartNew();
                    PortableRuntimeV2FarMeshSimplificationResult acceptedSimplification = null;
                    float acceptedEdgeScaleDenominator = 0f;
                    float acceptedTargetTriangleRatio = 0f;
                    string lastAttemptFailure = "simplifier returned no candidate";
                    int attemptCount = 0;
                    // No supported ratio can reduce a source at or below the
                    // floor, so the bounded search is skipped entirely and the
                    // proxy is accepted below. Gates are unchanged.
                    bool belowFloorPayload = IsBelowFarSimplifyFloor(proxyTriangles) &&
                        CanAcceptSourceAsFarPayload(baseProxy);
                    for (int edgePass = 0;
                         edgePass < FarEdgeScaleDenominators.Length && attemptCount < MaximumFarSimplifierAttempts &&
                         acceptedSimplification == null && !belowFloorPayload;
                         edgePass++)
                    {
                        float edgeScaleDenominator = FarEdgeScaleDenominators[edgePass];
                        for (int ratioIndex = 0;
                             ratioIndex < targetRatios.Length && attemptCount < MaximumFarSimplifierAttempts &&
                             acceptedSimplification == null;
                             ratioIndex++)
                        {
                            float targetRatio = targetRatios[ratioIndex];
                            int targetTrianglesForRatio = Mathf.CeilToInt(proxyTriangles * targetRatio);
                            int maximumCollapseIterations = Mathf.Min(
                                MaximumFarSimplifierIterations,
                                Mathf.Max(1, proxyTriangles - targetTrianglesForRatio));
                            string attemptLabel = "targetRatio=" + targetRatio.ToString("R", CultureInfo.InvariantCulture) +
                                " edgeScaleDenominator=" + edgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture);
                            attemptCount++;
                            PortableRuntimeV2FarMeshSimplificationResult simplified = null;
                            try
                            {
                                simplified = PortableRuntimeV2FarMeshSimplifier.SimplifyConservatively(
                                    source, baseProxy, targetRatio, MakeSafeBlockKey(blockName),
                                    edgeScaleDenominator, 0, maximumCollapseIterations);
                            }
                            catch (InvalidOperationException exception)
                            {
                                lastAttemptFailure = attemptLabel + " " + exception.Message;
                                continue;
                            }

                            if (simplified == null || simplified.Mesh == null)
                            {
                                lastAttemptFailure = attemptLabel + " simplifier returned no candidate";
                                continue;
                            }

                            Mesh attemptMesh = simplified.Mesh;
                            int attemptTriangles = (int)(attemptMesh.GetIndexCount(0) / 3);
                            if (simplified.TargetTriangleOverrun != 0 ||
                                simplified.TargetTriangles != targetTrianglesForRatio ||
                                attemptTriangles >= proxyTriangles || attemptTriangles > targetTrianglesForRatio)
                            {
                                lastAttemptFailure = attemptLabel + " target gate failed candidateTriangles=" + attemptTriangles +
                                    " targetTriangles=" + targetTrianglesForRatio +
                                    " boundaryCollapses=" + simplified.BoundaryEdgeCollapses +
                                    " overrun=" + simplified.TargetTriangleOverrun;
                                Destroy(attemptMesh);
                                continue;
                            }

                            string silhouetteError;
                            double minimumIou;
                            if (!TryCompareOrthographicSilhouettes(baseProxy, attemptMesh, out minimumIou, out silhouetteError))
                            {
                                lastAttemptFailure = attemptLabel + " silhouette fallback=" + silhouetteError;
                                Destroy(attemptMesh);
                                if (silhouetteError != null && silhouetteError.IndexOf("bounded raster work limit", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    attemptCount = MaximumFarSimplifierAttempts;
                                    break;
                                }
                                continue;
                            }

                            acceptedSimplification = simplified;
                            acceptedEdgeScaleDenominator = edgeScaleDenominator;
                            acceptedTargetTriangleRatio = targetRatio;
                            cachedCandidate = attemptMesh;
                        }
                    }

                    // The ordinary search order remains the compatibility
                    // path. Only a small source that still has no accepted
                    // candidate gets alternate first-collapse trials; each
                    // candidate is held to the same unchanged validation.
                    if (acceptedSimplification == null && !belowFloorPayload &&
                        proxyTriangles <= MaximumExactGeometryFarTriangles &&
                        targetRatios.Length > 0)
                    {
                        float targetRatio = targetRatios[targetRatios.Length - 1];
                        float edgeScaleDenominator = FarEdgeScaleDenominators[FarEdgeScaleDenominators.Length - 1];
                        int targetTrianglesForRatio = Mathf.CeilToInt(proxyTriangles * targetRatio);
                        if (targetTrianglesForRatio < proxyTriangles)
                        {
                            int maximumCollapseIterations = Mathf.Min(
                                MaximumFarSimplifierIterations,
                                Mathf.Max(1, proxyTriangles - targetTrianglesForRatio));
                            for (int candidateOffset = 1;
                                 candidateOffset <= MaximumFarAlternateEdgeCandidates &&
                                 acceptedSimplification == null;
                                 candidateOffset++)
                            {
                                attemptCount++;
                                PortableRuntimeV2FarMeshSimplificationResult simplified = null;
                                try
                                {
                                    simplified = PortableRuntimeV2FarMeshSimplifier.SimplifyConservatively(
                                        source, baseProxy, targetRatio, MakeSafeBlockKey(blockName),
                                        edgeScaleDenominator, 0, maximumCollapseIterations, candidateOffset);
                                }
                                catch (InvalidOperationException exception)
                                {
                                    lastAttemptFailure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                        " " + exception.Message;
                                    continue;
                                }

                                if (simplified == null || simplified.Mesh == null)
                                {
                                    lastAttemptFailure = "alternate first-collapse simplifier returned no candidate";
                                    continue;
                                }

                                Mesh attemptMesh = simplified.Mesh;
                                int attemptTriangles = (int)(attemptMesh.GetIndexCount(0) / 3);
                                if (simplified.TargetTriangleOverrun != 0 ||
                                    simplified.TargetTriangles != targetTrianglesForRatio ||
                                    attemptTriangles >= proxyTriangles || attemptTriangles > targetTrianglesForRatio)
                                {
                                    lastAttemptFailure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                        " failed triangle-count validation";
                                    Destroy(attemptMesh);
                                    continue;
                                }

                                string silhouetteError;
                                double minimumIou;
                                if (!TryCompareOrthographicSilhouettes(baseProxy, attemptMesh, out minimumIou, out silhouetteError))
                                {
                                    lastAttemptFailure = "alternateFirstCollapse=" + candidateOffset.ToString(CultureInfo.InvariantCulture) +
                                        " silhouette fallback=" + silhouetteError;
                                    Destroy(attemptMesh);
                                    if (silhouetteError != null &&
                                        silhouetteError.IndexOf("bounded raster work limit", StringComparison.OrdinalIgnoreCase) >= 0)
                                        break;
                                    continue;
                                }

                                acceptedSimplification = simplified;
                                acceptedEdgeScaleDenominator = edgeScaleDenominator;
                                acceptedTargetTriangleRatio = targetRatio;
                                cachedCandidate = attemptMesh;
                            }
                        }
                    }

                    simplificationWatch.Stop();
                    if (metrics != null)
                        metrics.FarSimplificationMilliseconds += simplificationWatch.ElapsedMilliseconds;
                    bool generateExactGeometryMerge = acceptedSimplification == null || cachedCandidate == null;
                    bool sourceBelowFloorPayload = generateExactGeometryMerge && belowFloorPayload;
                    int[] candidateColorSourceIndices;
                    if (generateExactGeometryMerge)
                    {
                        string exactGeometryMergeRejection;
                        if (!TryCanUseExactGeometryFarMaterialMerge(
                                source, baseProxy, acceptedPartialMesh, archiveCount,
                                out exactGeometryMergeRejection) && !sourceBelowFloorPayload)
                        {
                            detail += " exactGeometryMaterialMergeRejected=" + exactGeometryMergeRejection +
                                " bounded simplifier attempts=" + attemptCount +
                                " fallback=" + lastAttemptFailure;
                            return false;
                        }
                        if (cachedCandidate != null)
                            Destroy(cachedCandidate);
                        cachedCandidate = Instantiate(baseProxy);
                        if (cachedCandidate == null)
                        {
                            detail += " whole-source FAR candidate clone failed";
                            return false;
                        }
                        if (!BoundsApproximately(source.bounds, cachedCandidate.bounds))
                        {
                            detail += " whole-source candidate bounds differ from the source";
                            return false;
                        }
                        if (sourceBelowFloorPayload)
                            detail += " sourceTriangles=" + proxyTriangles +
                                " sourceBelowFloor=" + FarSourceSimplifyFloorTriangles +
                                " fallback=source-below-simplify-floor";
                        else
                            detail += " bounded simplifier attempts=" + attemptCount +
                                " fallback=" + lastAttemptFailure +
                                " exactGeometryMaterialMerge=true";
                    }

                    farRecord = generateExactGeometryMerge
                        ? CaptureFarRecord(cachedCandidate, inputMeshHash, 0, 0, proxyTriangles, 0, 0f, 1f)
                        : CaptureFarRecord(
                            cachedCandidate, inputMeshHash, acceptedSimplification.EdgeCollapses,
                            acceptedSimplification.BoundaryEdgeCollapses, acceptedSimplification.TargetTriangles,
                            acceptedSimplification.TargetTriangleOverrun, acceptedEdgeScaleDenominator,
                            acceptedTargetTriangleRatio);
                    if (generateExactGeometryMerge)
                    {
                        candidateColorSourceIndices = new int[baseProxy.vertexCount];
                        for (int i = 0; i < candidateColorSourceIndices.Length; i++)
                            candidateColorSourceIndices[i] = i;
                    }
                    else
                    {
                        candidateColorSourceIndices = acceptedSimplification.ColorSourceIndices;
                    }
                    farRecord.ColorSourceIndices = candidateColorSourceIndices;
                    sharedGeometry = CreateFarSharedGeometryPayload(
                        sharedContext, farRecord, candidateColorSourceIndices, baseProxy.vertexCount);
                    if (sharedGeometry == null)
                    {
                        detail += " shared FAR geometry payload could not be formed";
                        outcome = "stock-renderer-fallback";
                        return false;
                    }
                    outcome = "built-shared-geometry-candidate";
                }

                UpdateFarProgressStatus(metrics);

                if (cachedCandidate == null || cachedCandidate.vertexCount <= 0 ||
                    cachedCandidate.subMeshCount != 1 || cachedCandidate.GetIndexCount(0) % 3 != 0)
                {
                    detail += " persisted mesh structural validation failed";
                    outcome = "stock-renderer-fallback";
                    return false;
                }
                if (farRecord == null || ComputeMeshHash(cachedCandidate) != farRecord.CandidateMeshHash)
                {
                    detail += " persisted FAR candidate mesh hash differs from the verified cache record";
                    outcome = "stock-renderer-fallback";
                    return false;
                }
                int candidateTriangles = (int)(cachedCandidate.GetIndexCount(0) / 3);
                ulong candidateHash = ComputeMeshHash(cachedCandidate);
                bool persistedFloorPayload = IsSourceFloorFarRecord(
                    farRecord, baseProxy, cachedCandidate, inputMeshHash, candidateHash);
                string cachedSilhouetteError = null;
                double cachedMinimumIou = 1.0;
                // A source-floor payload is the source mesh itself; comparing it
                // with itself is pointless and a degenerate 16-triangle silhouette
                // can rasterize empty.
                if (!persistedFloorPayload &&
                    !TryCompareOrthographicSilhouettes(baseProxy, cachedCandidate, out cachedMinimumIou, out cachedSilhouetteError))
                {
                    detail += " persisted silhouette fallback=" + cachedSilhouetteError;
                    outcome = "stock-renderer-fallback";
                    return false;
                }
                bool validatedExactGeometryMerge = IsExactGeometryFarMaterialMergeRecord(
                    farRecord, source, baseProxy, acceptedPartialMesh, cachedCandidate,
                    archiveCount, inputMeshHash, candidateHash);
                bool validatedSourceFloorPayload = !validatedExactGeometryMerge && IsSourceFloorFarRecord(
                    farRecord, baseProxy, cachedCandidate, inputMeshHash, candidateHash);
                bool validatedWholeSourcePayload = validatedExactGeometryMerge || validatedSourceFloorPayload;
                if (farRecord == null ||
                    (!validatedWholeSourcePayload && !IsAllowedFarTargetTriangleRatio(farRecord.TargetTriangleRatio, complexTarget)))
                {
                    outcome = "stock-renderer-fallback";
                    detail += " cached candidate target-ratio policy is invalid";
                    return false;
                }
                int targetTriangles = validatedWholeSourcePayload
                    ? proxyTriangles
                    : Mathf.CeilToInt(proxyTriangles * farRecord.TargetTriangleRatio);
                if (validatedWholeSourcePayload
                    ? candidateTriangles != proxyTriangles
                    : candidateTriangles >= proxyTriangles || candidateTriangles > targetTriangles ||
                        farRecord.TargetTriangles != targetTriangles ||
                        farRecord.TargetTriangleOverrun != 0)
                {
                    outcome = "stock-renderer-fallback";
                    detail += " cached candidate failed target-triangle/topology gate";
                    return false;
                }
                if (!validatedWholeSourcePayload && !IsAllowedFarEdgeScaleDenominator(farRecord.EdgeScaleDenominator))
                {
                    outcome = "stock-renderer-fallback";
                    detail += " cached candidate edge-scale policy is invalid";
                    return false;
                }
                outputBytes = EstimateMeshPayloadBytes(cachedCandidate);
                detail += " ratio=" + (candidateTriangles / Mathf.Max(1f, proxyTriangles)).ToString("F3", CultureInfo.InvariantCulture) +
                    " targetRatio=" + farRecord.TargetTriangleRatio.ToString("F3", CultureInfo.InvariantCulture) +
                    " edgeScaleDenominator=" + farRecord.EdgeScaleDenominator.ToString("F0", CultureInfo.InvariantCulture) +
                    " minSilhouetteIoU=" + cachedMinimumIou.ToString("F4", CultureInfo.InvariantCulture) +
                    " edgeCollapses=" + (farRecord == null ? -1 : farRecord.EdgeCollapses) +
                    " boundaryCollapses=" + farRecord.BoundaryEdgeCollapses +
                    (validatedExactGeometryMerge ? " exactGeometryMaterialMerge=true" : string.Empty) +
                    (validatedSourceFloorPayload ? " fallback=source-below-simplify-floor" : string.Empty) +
                    " boundsPreserved=" + BoundsApproximately(source.bounds, cachedCandidate.bounds);
                if (!BoundsApproximately(source.bounds, cachedCandidate.bounds))
                {
                    outcome = "stock-renderer-fallback";
                    detail += " bounds gate failed";
                    return false;
                }
                if (operation == JobOperation.Prepare && !exactSharedMappingHit)
                {
                    if (sharedGeometry == null)
                    {
                        if (metrics != null) metrics.FarCacheFailures++;
                        outcome = "stock-renderer-fallback";
                        detail += " validated candidate has no lossless source-color remap; packed output was not written";
                        return false;
                    }
                    bool geometryPayloadReused;
                    bool colorPayloadReused;
                    long packedBytesWritten;
                    string writeError;
                    if (!TryPersistFarSharedCandidate(
                            sharedContext, sharedGeometry, cachedCandidate,
                            out geometryPayloadReused, out colorPayloadReused,
                            out packedBytesWritten, out writeError))
                    {
                        if (metrics != null) metrics.FarCacheFailures++;
                        outcome = "stock-renderer-fallback";
                        detail += " shared pack write rejected=" + writeError;
                        return false;
                    }
                    if (metrics != null)
                    {
                        metrics.FarPackedBytes += packedBytesWritten;
                        metrics.FarMappingsCreated++;
                        if (!foundRecord)
                        {
                            if (geometryPayloadReused)
                                metrics.FarGeometryPayloadsReused++;
                            else
                                metrics.FarGeometryPayloadsGenerated++;
                        }
                        if (colorPayloadReused)
                            metrics.FarColorPayloadsReused++;
                        else
                            metrics.FarColorPayloadsGenerated++;
                        metrics.FarBytesSavedEstimate += Math.Max(
                            0L, EstimateMeshPayloadBytes(cachedCandidate) - packedBytesWritten);
                    }
                    UpdateFarProgressStatus(metrics);
                    detail += " farPackBytesWritten=" + packedBytesWritten.ToString(CultureInfo.InvariantCulture) +
                        " geometryPayload=" + (geometryPayloadReused ? "reused" : "generated") +
                        " colorPayload=" + (colorPayloadReused ? "reused" : "generated");
                }
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                if (retainValidatedCandidate && target != null && operation == JobOperation.Verify)
                {
                    target.DiagnosticFarCacheKind = exactSharedMappingHit ? 1 : 2;
                    PortableRuntimeV2FpsBottleneckDiagnostics.Count(exactSharedMappingHit
                        ? PortableRuntimeV2FpsEvent.SharedCandidateAccepted : PortableRuntimeV2FpsEvent.LegacyCandidateAccepted);
                }
#endif
                outcome += operation == JobOperation.Verify
                    ? "-verified-not-installed"
                    : operation == JobOperation.Reload
                        ? "-reloaded-not-installed"
                        : "-not-installed";
                if (retainValidatedCandidate)
                {
                    returnedCandidate = cachedCandidate;
                    cachedCandidate = null;
                }
                return true;
            }
            catch (Exception exception)
            {
                outcome = "stock-renderer-fallback";
                detail += " exception=" + exception.GetType().Name + ":" + exception.Message;
                return false;
            }
            finally
            {
                if (cachedCandidate != null) Destroy(cachedCandidate);
                if (baseProxy != null && !ReferenceEquals(baseProxy, acceptedPartialMesh)) Destroy(baseProxy);
            }
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool TrySelectFourIdentities(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog,
            out int selectedPage,
            out List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> selected)
        {
            selectedPage = -1;
            selected = null;
            List<ArrayCacheBatch> batches;
            string ignoredError;
            if (!TryBuildArrayCacheBatches(catalog, out batches, out ignoredError))
                return false;

            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Entries.Count == SliceCount)
                {
                    selectedPage = batches[i].PageIndex;
                    selected = batches[i].Entries;
                    return true;
                }
            }
            return false;
        }

        private static bool TryBuildArrayCacheBatches(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog,
            out List<ArrayCacheBatch> batches,
            out string error)
        {
            batches = new List<ArrayCacheBatch>();
            error = null;
            string metadataError = null;
            if (catalog == null || !catalog.ValidateMetadataCatalog(out metadataError))
                return Fail("CombinedModels Array catalog metadata is invalid: " +
                    (metadataError ?? "catalog resource missing"), out error);

            int coveredEntries = 0;
            for (int pageIndex = 0; pageIndex < catalog.Pages.Count; pageIndex++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = catalog.Pages[pageIndex];
                if (page.SliceCount <= 0)
                    return Fail("catalog page " + pageIndex + " has no supported slice metadata", out error);

                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> pageEntries =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(page.SliceCount);
                for (int entryIndex = 0; entryIndex < catalog.Entries.Count; entryIndex++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = catalog.Entries[entryIndex];
                    if (entry.PageIndex == pageIndex)
                        pageEntries.Add(entry);
                }
                pageEntries.Sort((left, right) => left.SliceIndex.CompareTo(right.SliceIndex));
                if (pageEntries.Count != page.SliceCount)
                    return Fail("catalog page " + pageIndex + " entry coverage differs from its slice count", out error);

                for (int i = 0; i < pageEntries.Count; i++)
                {
                    if (!pageEntries[i].IsValid(catalog.PageCount) || pageEntries[i].PageIndex != pageIndex ||
                        pageEntries[i].SliceIndex != i)
                        return Fail("catalog page " + pageIndex + " is missing or duplicates slice " + i, out error);
                }

                for (int start = 0; start < pageEntries.Count; start += SliceCount)
                {
                    int count = Math.Min(SliceCount, pageEntries.Count - start);
                    List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> entries =
                        pageEntries.GetRange(start, count);
                    HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < entries.Count; i++)
                        if (!identities.Add(IdentityText(entries[i])))
                            return Fail("catalog page " + pageIndex + " has duplicate identity coverage", out error);

                    batches.Add(new ArrayCacheBatch { PageIndex = pageIndex, Entries = entries });
                }
                coveredEntries += pageEntries.Count;
            }

            if (coveredEntries != catalog.Entries.Count || batches.Count == 0)
                return Fail("CombinedModels Array batch coverage does not match catalog identities", out error);
            return true;
        }

        /// <summary>
        /// Loads complete, validated device-generated cache batches. The
        /// runtime catalog contains only batches whose persisted slice records
        /// pass validation; missing batches remain absent so their stock
        /// materials stay authoritative.
        /// </summary>
        internal static bool TryGetDeviceCacheArrayCatalog(
            out PortableRuntimeV2CombinedModelsAtlasCatalog result,
            out string error)
        {
            result = null;
            error = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            diagnosticArrayCacheRequests++;
#endif
            if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            {
                diagnosticArrayCacheState = "setting-off";
                return Fail("device-array-setting-off", out error);
            }
#else
                return Fail("device-array-setting-off", out error);
#endif

            string cacheRoot = PortableRuntimeV2DeviceOptimizationSettings.CacheRoot;
            if (string.IsNullOrWhiteSpace(cacheRoot))
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            {
                diagnosticArrayCacheState = "root-unavailable";
                diagnosticArrayCacheFirstFailure = "configured device cache root unavailable";
                return Fail("configured device cache root is unavailable", out error);
            }
#else
                return Fail("configured device cache root is unavailable", out error);
#endif

            if (deviceArrayCatalog != null)
            {
                if (!string.Equals(cacheRoot, deviceArrayCacheRoot, StringComparison.Ordinal))
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                {
                    diagnosticArrayCacheState = "root-changed-while-in-use";
                    diagnosticArrayCacheFirstFailure = "configured cache root changed while pages are active";
                    return Fail("configured device cache root changed while validated Array pages are in use", out error);
                }
#else
                    return Fail("configured device cache root changed while validated Array pages are in use", out error);
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                diagnosticArrayCacheState = diagnosticArrayCacheState == "partial" ? "partial-cached" : "valid-cached";
#endif
                result = deviceArrayCatalog;
                return true;
            }

            if (deviceArrayCacheAttempted &&
                string.Equals(cacheRoot, deviceArrayCacheRoot, StringComparison.Ordinal))
                return Fail(deviceArrayCacheError ?? "device Array cache was already rejected", out error);

            deviceArrayCacheRoot = cacheRoot;
            deviceArrayCacheAttempted = true;
            deviceArrayCacheError = "device Array cache validation did not complete";
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            ResetArrayRuntimeCacheDiagnostics();
            diagnosticArrayCacheRequests = 1;
            diagnosticArrayCacheState = "loading";
#endif

            PortableRuntimeV2CombinedModelsAtlasCatalog candidateCatalog = null;
            try
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog sourceCatalog =
                    Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(ArrayRuntimeMetadataCatalogPath);
                string catalogError = null;
                if (sourceCatalog == null || !sourceCatalog.ValidateDeviceRuntimeMetadataCatalog(out catalogError))
                    return Fail("device runtime metadata catalog rejected: " + (catalogError ?? "resource missing"), out error);

                string arrayError;
                if (!TryBuildDeviceCacheArrayRuntimeCatalog(
                        sourceCatalog, out candidateCatalog, out arrayError))
                    return Fail("device Array cache catalog rejected: " + arrayError, out error);

                deviceArrayCatalog = candidateCatalog;
                result = deviceArrayCatalog;
                deviceArrayCacheError = null;
                candidateCatalog = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                diagnosticArrayCacheState = diagnosticArrayCacheRecordsValid == diagnosticArrayCacheExpectedRecords &&
                    diagnosticArrayCacheCompleteBatches == diagnosticArrayCacheExpectedBatches &&
                    diagnosticArrayCachePagesBuilt == sourceCatalog.PageCount
                    ? "complete"
                    : "partial";
#endif
                return true;
            }
            catch (Exception exception)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                diagnosticArrayCacheState = "exception";
                if (diagnosticArrayCacheFirstFailure == "none")
                    diagnosticArrayCacheFirstFailure = exception.GetType().Name + ":" + exception.Message;
#endif
                return Fail("device array cache assembly threw " + exception.GetType().Name + ": " + exception.Message, out error);
            }
            finally
            {
                if (result == null && !string.IsNullOrEmpty(error))
                {
                    deviceArrayCacheError = error;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                    if (diagnosticArrayCacheState == "loading")
                        diagnosticArrayCacheState = "rejected";
                    if (diagnosticArrayCacheFirstFailure == "none")
                        diagnosticArrayCacheFirstFailure = error;
#endif
                }
                DestroyRuntimeCacheAsset(candidateCatalog);
            }
        }

        private static bool TryBuildDeviceCacheArrayRuntimeCatalog(
            PortableRuntimeV2CombinedModelsAtlasCatalog sourceCatalog,
            out PortableRuntimeV2CombinedModelsAtlasCatalog runtimeCatalog,
            out string error)
        {
            runtimeCatalog = null;
            error = null;
            List<ArrayCacheBatch> batches;
            if (!TryBuildArrayCacheBatches(sourceCatalog, out batches, out error))
                return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            diagnosticArrayCacheExpectedRecords = sourceCatalog.EntryCount;
            diagnosticArrayCacheExpectedBatches = batches.Count;
#endif

            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page> runtimePages =
                new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Page>(sourceCatalog.PageCount);
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> runtimeEntries =
                new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(sourceCatalog.Entries.Count);
            List<Texture2DArray> candidateArrays = new List<Texture2DArray>(sourceCatalog.PageCount);
            List<Material> candidateMaterials = new List<Material>(sourceCatalog.PageCount);
            long runtimeArrayBytes = 0;
            string firstRejection = null;
            bool ownershipTransferred = false;
            try
            {
                for (int sourcePageIndex = 0; sourcePageIndex < sourceCatalog.Pages.Count; sourcePageIndex++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page sourcePage =
                        sourceCatalog.Pages[sourcePageIndex];
                    List<ArrayCacheBatch> pageBatches = new List<ArrayCacheBatch>();
                    for (int batchIndex = 0; batchIndex < batches.Count; batchIndex++)
                    {
                        if (batches[batchIndex].PageIndex == sourcePageIndex)
                            pageBatches.Add(batches[batchIndex]);
                    }

                    long pageArrayBytes = EstimateArrayBytes(
                        sourcePage.ArrayWidth,
                        sourcePage.ArrayHeight,
                        sourcePage.MipCount,
                        sourcePage.SliceCount);
                    string pageError = null;
                    if (pageBatches.Count == 0 ||
                        pageArrayBytes <= 0 ||
                        pageArrayBytes > MaximumRuntimeArrayBytes - runtimeArrayBytes ||
                        sourcePage.ArrayWidth > sourceCatalog.MaxArrayDimension ||
                        sourcePage.ArrayHeight > sourceCatalog.MaxArrayDimension ||
                        !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                            SystemInfo.supports2DArrayTextures,
                            SystemInfo.maxTextureArraySlices,
                            SystemInfo.maxTextureSize,
                            sourcePage.ArrayWidth,
                            sourcePage.ArrayHeight,
                            sourcePage.SliceCount))
                    {
                        pageError = pageBatches.Count == 0
                            ? "source family has no cache batches"
                            : pageArrayBytes <= 0 || pageArrayBytes > MaximumRuntimeArrayBytes - runtimeArrayBytes
                                ? "runtime Array memory cap exceeded"
                                : "source family dimensions or graphics capabilities are unsupported";
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                        if (diagnosticArrayCacheFirstFailure == "none")
                            diagnosticArrayCacheFirstFailure = "page=" + sourcePageIndex + " " + pageError;
#endif
                        if (firstRejection == null)
                            firstRejection = "page=" + sourcePageIndex + " " + pageError;
                        continue;
                    }

                    Texture2DArray pageArray = null;
                    Material pageMaterial = null;
                    if (!TryCreateArrayTexture(
                            sourcePage,
                            sourcePage.SliceCount,
                            "DeviceGeneratedCombinedModelsArrayPage_" + sourcePageIndex,
                            out pageArray,
                            out pageError))
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                        if (diagnosticArrayCacheFirstFailure == "none")
                            diagnosticArrayCacheFirstFailure = "page=" + sourcePageIndex + " array allocation: " + pageError;
#endif
                        if (firstRejection == null)
                            firstRejection = "page=" + sourcePageIndex + " array allocation: " + pageError;
                        DestroyRuntimeCacheAsset(pageArray);
                        continue;
                    }
                    candidateArrays.Add(pageArray);

                    bool completeFamily = true;
                    int nextSlice = 0;
                    List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> pageEntries =
                        new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(sourcePage.SliceCount);
                    ulong[] expectedPaddedMipHashes = new ulong[sourcePage.SliceCount];
                    bool[] populatedSlices = new bool[sourcePage.SliceCount];
                    for (int batchIndex = 0; batchIndex < pageBatches.Count; batchIndex++)
                    {
                        ArrayCacheBatch batch = pageBatches[batchIndex];
                        long estimatedWorkingSetBytes;
                        string workingSetError = null;
                        if (batch.Entries == null || batch.Entries.Count <= 0 ||
                            !TryEstimateArrayWorkingSetBytes(
                                sourcePage.ArrayWidth,
                                sourcePage.ArrayHeight,
                                sourcePage.MipCount,
                                batch.Entries.Count,
                                out estimatedWorkingSetBytes,
                                out workingSetError))
                        {
                            pageError = "bounded cache batch exceeds the temporary working-set contract: " +
                                (workingSetError ?? "batch has no entries");
                            completeFamily = false;
                            break;
                        }

                        List<SliceRecord> records = new List<SliceRecord>(batch.Entries.Count);
                        string cacheError = null;
                        bool completeCacheBatch = true;
                        for (int slice = 0; slice < batch.Entries.Count; slice++)
                        {
                            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = batch.Entries[slice];
                            ulong sourceHash = entry.SourceMipChainHash;
                            if (batch.PageIndex != sourcePageIndex || entry.SliceIndex != nextSlice + slice ||
                                entry.SliceIndex < 0 || entry.SliceIndex >= sourcePage.SliceCount ||
                                sourceHash == 0)
                            {
                                pageError = "source family batch or slice coverage is not contiguous";
                                completeCacheBatch = false;
                                break;
                            }

                            ulong inputHash = ComputeArrayCacheInputHash(
                                sourceCatalog, entry, sourcePage, sourceHash);
                            string cacheKey = BuildArrayCacheKey(batch.PageIndex, entry.SliceIndex);
                            SliceRecord record;
                            bool cacheHit;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                            diagnosticArrayCacheRecordsChecked++;
#endif
                            if (!TryReadDeviceArraySlice(
                                    cacheKey,
                                    inputHash,
                                    sourcePage,
                                    sourceHash,
                                    out record,
                                    out cacheHit,
                                    out cacheError) ||
                                !cacheHit)
                            {
                                completeCacheBatch = false;
                                pageError = "identity=" + IdentityText(entry) + " " +
                                    (string.IsNullOrEmpty(cacheError) ? "device Array record missing" : cacheError);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                                diagnosticArrayCacheRecordsRejected++;
                                if (diagnosticArrayCacheFirstFailure == "none")
                                    diagnosticArrayCacheFirstFailure = pageError;
#endif
                                break;
                            }
                            records.Add(record);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                            diagnosticArrayCacheRecordsValid++;
#endif
                        }

                        if (!completeCacheBatch || records.Count != batch.Entries.Count)
                        {
                            completeFamily = false;
                            break;
                        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                        diagnosticArrayCacheCompleteBatches++;
#endif

                        for (int slice = 0; slice < batch.Entries.Count; slice++)
                        {
                            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = batch.Entries[slice];
                            SliceRecord record = records[slice];
                            if (record == null || record.Mips == null ||
                                record.Mips.Length != sourcePage.MipCount || populatedSlices[entry.SliceIndex])
                            {
                                pageError = "validated cache batch produced an invalid or duplicate Array slice";
                                completeFamily = false;
                                break;
                            }

                            for (int mip = 0; mip < record.Mips.Length; mip++)
                                pageArray.SetPixels32(record.Mips[mip], entry.SliceIndex, mip);
                            expectedPaddedMipHashes[entry.SliceIndex] = record.PaddedMipHash;
                            populatedSlices[entry.SliceIndex] = true;
                            pageEntries.Add(entry);
                        }

                        if (!completeFamily)
                            break;
                        nextSlice += batch.Entries.Count;
                    }

                    if (completeFamily &&
                        (nextSlice != sourcePage.SliceCount || pageEntries.Count != sourcePage.SliceCount))
                    {
                        pageError = "validated cache batches do not cover every source family slice";
                        completeFamily = false;
                    }
                    if (completeFamily)
                    {
                        for (int slice = 0; slice < populatedSlices.Length; slice++)
                            if (!populatedSlices[slice] || expectedPaddedMipHashes[slice] == 0)
                            {
                                pageError = "validated cache batches left a source family slice unpopulated";
                                completeFamily = false;
                                break;
                            }
                    }
                    if (completeFamily)
                    {
                        pageArray.Apply(false, false);
                        completeFamily = TryValidateArrayReadback(
                            sourcePage,
                            pageArray,
                            expectedPaddedMipHashes,
                            out pageError);
                    }
                    if (completeFamily)
                    {
                        // Runtime rendering samples the GPU resource only. Keep
                        // the CPU copy through strict round-trip validation,
                        // then release it before retaining the full catalog.
                        pageArray.Apply(false, true);
                        if (pageArray.isReadable)
                        {
                            pageError = "validated runtime Array retained its CPU-readable copy";
                            completeFamily = false;
                        }
                    }
                    if (completeFamily)
                        completeFamily = TryCreateArrayMaterial(
                            sourcePage,
                            pageArray,
                            out pageMaterial,
                            out pageError);
                    if (completeFamily && pageMaterial != null)
                        candidateMaterials.Add(pageMaterial);

                    if (!completeFamily || pageArray == null || pageMaterial == null)
                    {
                        if (string.IsNullOrEmpty(pageError))
                            pageError = "source family could not be assembled from complete cache batches";
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                        if (diagnosticArrayCacheFirstFailure == "none")
                            diagnosticArrayCacheFirstFailure = "page=" + sourcePageIndex + " array assembly: " + pageError;
#endif
                        if (firstRejection == null)
                            firstRejection = "page=" + sourcePageIndex + " array assembly: " + pageError;
                        candidateArrays.Remove(pageArray);
                        if (pageMaterial != null)
                            candidateMaterials.Remove(pageMaterial);
                        DestroyRuntimeCacheAsset(pageMaterial);
                        DestroyRuntimeCacheAsset(pageArray);
                        continue;
                    }

                    pageArray.hideFlags = HideFlags.HideAndDontSave;
                    pageMaterial.hideFlags = HideFlags.HideAndDontSave;
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page runtimePage = sourcePage;
                    runtimePage.Texture = null;
                    runtimePage.TextureArray = pageArray;
                    runtimePage.Material = pageMaterial;
                    runtimePage.SliceCount = sourcePage.SliceCount;

                    int runtimePageIndex = runtimePages.Count;
                    runtimePages.Add(runtimePage);
                    for (int entryIndex = 0; entryIndex < pageEntries.Count; entryIndex++)
                    {
                        PortableRuntimeV2CombinedModelsAtlasCatalog.Entry runtimeEntry = pageEntries[entryIndex];
                        runtimeEntry.PageIndex = runtimePageIndex;
                        runtimeEntries.Add(runtimeEntry);
                    }

                    pageArray = null;
                    pageMaterial = null;
                    runtimeArrayBytes += pageArrayBytes;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
                    diagnosticArrayCachePagesBuilt++;
                    diagnosticArrayCacheGpuBytes = runtimeArrayBytes;
#endif
                }

                if (runtimePages.Count == 0)
                    return Fail("no complete device Array cache family passed validation; " +
                        (firstRejection ?? "no cache batches were present"), out error);

                runtimeCatalog = ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
                runtimeCatalog.name = "DeviceGeneratedCombinedModelsArrayRuntimeCatalog";
                runtimeCatalog.hideFlags = HideFlags.HideAndDontSave;
                runtimeCatalog.SetArrayCookedData(
                    sourceCatalog.MaxArrayDimension,
                    runtimePages.ToArray(),
                    runtimeEntries.ToArray());

                string catalogError;
                if (!runtimeCatalog.ValidateCatalog(out catalogError))
                    return Fail("assembled device Array runtime catalog failed validation: " + catalogError, out error);

                for (int i = 0; i < runtimeEntries.Count; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry expected = runtimeEntries[i];
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry resolvedEntry;
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page resolvedPage;
                    if (!runtimeCatalog.TryFind(
                            expected.TextureArchive,
                            expected.TextureRecord,
                            expected.Frame,
                            expected.EffectiveVariantHash,
                            expected.CompatibilityHash,
                            out resolvedEntry,
                            out resolvedPage) ||
                        resolvedEntry.PageIndex != expected.PageIndex ||
                        resolvedEntry.SliceIndex != expected.SliceIndex ||
                        resolvedPage.TextureArray == null || resolvedPage.Material == null)
                        return Fail("assembled device Array runtime catalog failed a source identity remap", out error);
                }

                ownershipTransferred = true;
                return true;
            }
            catch (Exception exception)
            {
                return Fail("device Array runtime catalog assembly threw " + exception.GetType().Name +
                    ": " + exception.Message, out error);
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    DestroyRuntimeCacheAsset(runtimeCatalog);
                    runtimeCatalog = null;
                    for (int i = 0; i < candidateMaterials.Count; i++)
                        DestroyRuntimeCacheAsset(candidateMaterials[i]);
                    for (int i = 0; i < candidateArrays.Count; i++)
                        DestroyRuntimeCacheAsset(candidateArrays[i]);
                }
            }
        }

        private static long EstimateArrayBytes(
            int width,
            int height,
            int mipCount,
            int sliceCount)
        {
            if (width <= 0 || height <= 0 || mipCount <= 0 || sliceCount <= 0)
                return 0;

            long mipTexels = 0;
            int mipWidth = width;
            int mipHeight = height;
            for (int mip = 0; mip < mipCount; mip++)
            {
                mipTexels += (long)mipWidth * mipHeight;
                mipWidth = Math.Max(1, mipWidth / 2);
                mipHeight = Math.Max(1, mipHeight / 2);
            }

            return mipTexels * 4L * sliceCount;
        }

        private static bool TryCreateArrayTexture(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            int sliceCount,
            string textureName,
            out Texture2DArray array,
            out string error)
        {
            array = null;
            error = null;
            if (sliceCount <= 0 || page.MipCount <= 0 ||
                page.ArrayWidth <= 0 || page.ArrayHeight <= 0)
                return Fail("The runtime Array page descriptor is incomplete.", out error);

            TextureFormat arrayFormat = page.TextureArray != null
                ? page.TextureArray.format
                : page.RuntimeArrayFormat;
            if (arrayFormat != TextureFormat.RGBA32 ||
                !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    page.ArrayWidth,
                    page.ArrayHeight,
                    sliceCount))
                return Fail("The runtime Array dimensions, format, or graphics capabilities are unsupported.", out error);

            try
            {
                array = new Texture2DArray(
                    page.ArrayWidth,
                    page.ArrayHeight,
                    sliceCount,
                    arrayFormat,
                    true,
                    !page.IsSrgb);
                array.name = string.IsNullOrEmpty(textureName) ? "DeviceGeneratedCombinedModelsArray" : textureName;
                array.filterMode = FilterMode.Point;
                array.wrapModeU = TextureWrapMode.Clamp;
                array.wrapModeV = TextureWrapMode.Clamp;
                array.wrapModeW = TextureWrapMode.Clamp;
                array.anisoLevel = page.AnisoLevel;
                array.mipMapBias = page.MipMapBias;
                if (array.mipmapCount != page.MipCount || array.format != arrayFormat ||
                    array.isDataSRGB != page.IsSrgb || array.wrapModeU != TextureWrapMode.Clamp ||
                    array.wrapModeV != TextureWrapMode.Clamp || array.wrapModeW != TextureWrapMode.Clamp)
                {
                    DestroyRuntimeCacheAsset(array);
                    array = null;
                    return Fail("Disposable array format, mip count, or sampler differs from the production family.", out error);
                }
                return true;
            }
            catch (Exception exception)
            {
                DestroyRuntimeCacheAsset(array);
                array = null;
                return Fail("Temporary Texture2DArray allocation failed: " + exception.Message, out error);
            }
        }

        private static bool TryCreateArrayMaterial(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            Texture2DArray array,
            out Material material,
            out string error)
        {
            material = null;
            error = null;
            if (array == null)
                return Fail("The runtime Array material requires a validated page and texture.", out error);

            Shader shader = page.RuntimeArrayShader != null
                ? page.RuntimeArrayShader
                : page.Material == null ? null : page.Material.shader;
            Material sourceMaterial = page.Material;
            if (shader == null || !shader.isSupported ||
                shader.name != PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName ||
                (sourceMaterial != null &&
                 (!sourceMaterial.HasProperty(Shader.PropertyToID("_AtlasArray")) ||
                  !sourceMaterial.HasProperty(Shader.PropertyToID("_ArraySize")) ||
                  !sourceMaterial.HasProperty(Shader.PropertyToID("_AtlasMipCount")))))
                return Fail("The catalog metadata does not expose the production array shader contract.", out error);

            try
            {
                material = new Material(shader);
                if (!material.HasProperty(Shader.PropertyToID("_AtlasArray")) ||
                    !material.HasProperty(Shader.PropertyToID("_ArraySize")) ||
                    !material.HasProperty(Shader.PropertyToID("_AtlasMipCount")))
                    return Fail("The production Array shader is missing a required binding property.", out error);
                material.name = "DeviceGeneratedCombinedModelsArrayMaterial";
                material.SetTexture("_AtlasArray", array);
                material.SetVector("_ArraySize", new Vector4(
                    page.ArrayWidth, page.ArrayHeight, 1f / page.ArrayWidth, 1f / page.ArrayHeight));
                material.SetFloat("_AtlasMipCount", page.MipCount);
                material.renderQueue = 2000;
                Vector4 size = material.GetVector("_ArraySize");
                if (material.GetTexture("_AtlasArray") != array || material.renderQueue != 2000 ||
                    Mathf.Abs(size.x - page.ArrayWidth) > 0.0001f ||
                    Mathf.Abs(size.y - page.ArrayHeight) > 0.0001f ||
                    Mathf.Abs(size.z - 1f / page.ArrayWidth) > 0.000001f ||
                    Mathf.Abs(size.w - 1f / page.ArrayHeight) > 0.000001f ||
                    Mathf.Abs(material.GetFloat("_AtlasMipCount") - page.MipCount) > 0.0001f)
                    return Fail("The production array material rejected the disposable candidate binding.", out error);
                return true;
            }
            catch (Exception exception)
            {
                return Fail("Temporary Array material construction failed: " + exception.Message, out error);
            }
        }

        private static bool TryValidateArrayReadback(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            Texture2DArray array,
            ulong[] expectedPaddedMipHashes,
            out string error)
        {
            error = null;
            if (array == null || expectedPaddedMipHashes == null ||
                expectedPaddedMipHashes.Length != array.depth || array.mipmapCount != page.MipCount)
                return Fail("Runtime Array readback does not cover the complete page descriptor.", out error);

            for (int slice = 0; slice < array.depth; slice++)
            {
                if (expectedPaddedMipHashes[slice] == 0)
                    return Fail("Runtime Array readback has no expected content hash at slice=" + slice + ".", out error);
                Color32[][] roundTrip = new Color32[array.mipmapCount][];
                for (int mip = 0; mip < roundTrip.Length; mip++)
                    roundTrip[mip] = array.GetPixels32(slice, mip);
                ulong actual = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                    page.ArrayWidth, page.ArrayHeight, roundTrip);
                if (actual == 0 || actual != expectedPaddedMipHashes[slice])
                    return Fail("Texture2DArray readback differed at slice=" + slice + ".", out error);
            }
            return true;
        }

        private static ulong ComputeArrayCacheInputHash(
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong sourceHash)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(54, "Array.InputIdentityHash"))
            {
#endif

            return HashParts(
                catalog == null ? string.Empty : catalog.DatasetId ?? string.Empty,
                ArrayLayoutSemantic,
                entry.TextureArchive.ToString(CultureInfo.InvariantCulture),
                entry.TextureRecord.ToString(CultureInfo.InvariantCulture),
                entry.Frame.ToString(CultureInfo.InvariantCulture),
                entry.EffectiveVariantHash.ToString("X16", CultureInfo.InvariantCulture),
                sourceHash.ToString("X16", CultureInfo.InvariantCulture),
                page.ArrayWidth.ToString(CultureInfo.InvariantCulture),
                page.ArrayHeight.ToString(CultureInfo.InvariantCulture));
        
#if UNITY_EDITOR
            }
#endif
}

        private static string BuildArrayCacheKey(int pageIndex, int sliceIndex)
        {
            return "p" + pageIndex.ToString(CultureInfo.InvariantCulture) +
                "_s" + sliceIndex.ToString(CultureInfo.InvariantCulture);
        }

        private static string BuildRdbArrayCacheKey(int pageIndex, int sliceIndex)
        {
            return "p" + pageIndex.ToString(CultureInfo.InvariantCulture) +
                "_s" + sliceIndex.ToString(CultureInfo.InvariantCulture);
        }

        private static ulong ComputeRdbArrayCacheInputHash(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry,
            PortableRuntimeV2RdbArrayResourceManifest.Page page,
            ulong sourceHash)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(54, "Array.InputIdentityHash"))
            {
#endif

            return HashParts(
                manifest == null ? string.Empty : manifest.DatasetId ?? string.Empty,
                "DeviceGeneratedRdbCombinedModelsArraySlice.v1",
                page.AtlasHash.ToString("X16", CultureInfo.InvariantCulture),
                page.CompatibilityHash.ToString("X16", CultureInfo.InvariantCulture),
                entry.TextureArchive.ToString(CultureInfo.InvariantCulture),
                entry.TextureRecord.ToString(CultureInfo.InvariantCulture),
                entry.Frame.ToString(CultureInfo.InvariantCulture),
                entry.EffectiveVariantHash.ToString("X16", CultureInfo.InvariantCulture),
                entry.CompatibilityHash.ToString("X16", CultureInfo.InvariantCulture),
                sourceHash.ToString("X16", CultureInfo.InvariantCulture),
                page.ArrayWidth.ToString(CultureInfo.InvariantCulture),
                page.ArrayHeight.ToString(CultureInfo.InvariantCulture),
                page.MipCount.ToString(CultureInfo.InvariantCulture),
                ((int)page.FilterMode).ToString(CultureInfo.InvariantCulture),
                page.IsSrgb ? "srgb" : "linear");
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryBuildRdbArrayCacheBatches(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            out List<ArrayCacheBatch> batches,
            out string error)
        {
            batches = new List<ArrayCacheBatch>();
            error = null;
            if (manifest == null || !manifest.Validate(out error))
                return Fail("RDB Array manifest is missing or invalid: " + (error ?? "manifest missing"), out error);

            IReadOnlyList<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> allEntries = manifest.Entries;
            for (int pageIndex = 0; pageIndex < manifest.PageCount; pageIndex++)
            {
                PortableRuntimeV2RdbArrayResourceManifest.Page page = manifest.Pages[pageIndex];
                Dictionary<int, PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> bySlice =
                    new Dictionary<int, PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(page.SliceCount);
                for (int entryIndex = 0; entryIndex < allEntries.Count; entryIndex++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = allEntries[entryIndex];
                    if (entry.PageIndex != pageIndex)
                        continue;

                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry existing;
                    if (bySlice.TryGetValue(entry.SliceIndex, out existing))
                    {
                        if (existing.SourceContentHash != entry.SourceContentHash ||
                            existing.SourceMipChainHash != entry.SourceMipChainHash ||
                            existing.SourceWidth != entry.SourceWidth ||
                            existing.SourceHeight != entry.SourceHeight ||
                            existing.SourceMipCount != entry.SourceMipCount)
                            return Fail("RDB Array page " + pageIndex + " contains conflicting aliases for slice " +
                                entry.SliceIndex, out error);
                        continue;
                    }
                    bySlice.Add(entry.SliceIndex, entry);
                }

                if (bySlice.Count != page.SliceCount)
                    return Fail("RDB Array page " + pageIndex + " has incomplete unique-slice coverage", out error);

                List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> pageEntries =
                    new List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry>(page.SliceCount);
                for (int slice = 0; slice < page.SliceCount; slice++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry;
                    if (!bySlice.TryGetValue(slice, out entry))
                        return Fail("RDB Array page " + pageIndex + " is missing slice " + slice, out error);
                    pageEntries.Add(entry);
                }
                batches.Add(new ArrayCacheBatch { PageIndex = pageIndex, Entries = pageEntries });
            }

            if (batches.Count != manifest.PageCount)
                return Fail("RDB Array batch count differs from manifest page coverage", out error);
            return true;
        }

        private static bool TryBuildActionArrayCacheBatches(
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            out List<ActionArrayFamilyBatch> batches,
            out string error)
        {
            batches = new List<ActionArrayFamilyBatch>();
            error = null;
            if (catalog == null || catalog.Schema != 1 || catalog.Families == null ||
                catalog.Entries == null || catalog.Models == null || catalog.Families.Length == 0 ||
                catalog.Families.Length > 64 || catalog.Entries.Length == 0 || catalog.Entries.Length > 1024 ||
                catalog.Models.Length == 0 || catalog.Models.Length > 512)
                return Fail("RDB Action Array catalog is missing or outside its bounded schema", out error);

            HashSet<string> resourcePaths = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> textureKeys = new HashSet<int>();
            HashSet<uint> modelIds = new HashSet<uint>();
            for (int familyIndex = 0; familyIndex < catalog.Families.Length; familyIndex++)
            {
                PortableRuntimeV2RdbActionVisualCatalog.Family family = catalog.Families[familyIndex];
                int expectedMips = ExpectedMipCount(family.Width, family.Height);
                if (string.IsNullOrWhiteSpace(family.ResourcePath) || !resourcePaths.Add(family.ResourcePath) ||
                    !IsHexString(family.PayloadDigest, 64) || family.Width <= 0 || family.Height <= 0 ||
                    family.Width > 256 || family.Height > 256 || family.Depth <= 0 || family.Depth > 256 ||
                    family.Mips <= 0 || family.Mips > 16 || family.Mips != expectedMips)
                    return Fail("RDB Action Array family " + familyIndex + " has invalid identity or dimensions", out error);

                batches.Add(new ActionArrayFamilyBatch
                {
                    FamilyIndex = familyIndex,
                    Entries = new List<PortableRuntimeV2RdbActionVisualCatalog.Entry>(family.Depth),
                });
            }

            for (int modelIndex = 0; modelIndex < catalog.Models.Length; modelIndex++)
            {
                PortableRuntimeV2RdbActionVisualCatalog.Model model = catalog.Models[modelIndex];
                if (!modelIds.Add(model.ID) || !IsHexString(model.Digest, 16))
                    return Fail("RDB Action Array model digest inventory is invalid", out error);
            }

            bool[][] seenSlices = new bool[batches.Count][];
            for (int i = 0; i < batches.Count; i++)
                seenSlices[i] = new bool[catalog.Families[i].Depth];

            for (int entryIndex = 0; entryIndex < catalog.Entries.Length; entryIndex++)
            {
                PortableRuntimeV2RdbActionVisualCatalog.Entry entry = catalog.Entries[entryIndex];
                if (entry.Family < 0 || entry.Family >= batches.Count ||
                    entry.Slice < 0 || entry.Slice >= catalog.Families[entry.Family].Depth ||
                    !textureKeys.Add(entry.Key) || seenSlices[entry.Family][entry.Slice])
                    return Fail("RDB Action Array entry has a duplicate key or invalid family/slice mapping", out error);

                int archive;
                int record;
                int frame;
                MaterialReader.ReverseTextureKey(entry.Key, out archive, out record, out frame);
                if (archive < 0 || archive > short.MaxValue || record < 0 || record > byte.MaxValue ||
                    frame < 0 || frame > byte.MaxValue)
                    return Fail("RDB Action Array entry key is not a valid Arena2 texture identity", out error);

                seenSlices[entry.Family][entry.Slice] = true;
                batches[entry.Family].Entries.Add(entry);
            }

            for (int familyIndex = 0; familyIndex < batches.Count; familyIndex++)
            {
                ActionArrayFamilyBatch batch = batches[familyIndex];
                if (batch.Entries.Count != catalog.Families[familyIndex].Depth)
                    return Fail("RDB Action Array family " + familyIndex + " has incomplete slice coverage", out error);
                batch.Entries.Sort(delegate(
                    PortableRuntimeV2RdbActionVisualCatalog.Entry left,
                    PortableRuntimeV2RdbActionVisualCatalog.Entry right)
                {
                    return left.Slice.CompareTo(right.Slice);
                });
                for (int slice = 0; slice < seenSlices[familyIndex].Length; slice++)
                    if (!seenSlices[familyIndex][slice] || batch.Entries[slice].Slice != slice)
                        return Fail("RDB Action Array family " + familyIndex + " is missing slice " + slice, out error);
            }

            return true;
        }

        private static bool IsHexString(string value, int length)
        {
            if (string.IsNullOrEmpty(value) || value.Length != length)
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                    return false;
            }
            return true;
        }

        private static int ExpectedMipCount(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return 0;
            int maxDimension = Math.Max(width, height);
            int mips = 1;
            while (maxDimension > 1)
            {
                maxDimension >>= 1;
                mips++;
            }
            return mips;
        }

        private static PortableRuntimeV2CombinedModelsAtlasCatalog.Page CreateActionArrayPage(
            PortableRuntimeV2RdbActionVisualCatalog.Family family)
        {
            return new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
            {
                ArrayWidth = family.Width,
                ArrayHeight = family.Height,
                SliceCount = family.Depth,
                MipCount = family.Mips,
                IsSrgb = true,
                FilterMode = FilterMode.Point,
                AnisoLevel = 1,
                MipMapBias = 0f,
                SourceWrapModeU = TextureWrapMode.Repeat,
                SourceWrapModeV = TextureWrapMode.Repeat,
            };
        }

        private static ulong ComputeActionArrayCacheInputHash(
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            PortableRuntimeV2RdbActionVisualCatalog.Family family,
            PortableRuntimeV2RdbActionVisualCatalog.Entry entry)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(54, "Array.InputIdentityHash"))
            {
#endif

            return HashParts(
                "DeviceGeneratedRdbActionArraySourceMip.v1",
                catalog == null ? string.Empty : catalog.Schema.ToString(CultureInfo.InvariantCulture),
                catalog != null && catalog.Sharpen ? "sharpen-on" : "sharpen-off",
                family.ResourcePath ?? string.Empty,
                family.PayloadDigest ?? string.Empty,
                family.Width.ToString(CultureInfo.InvariantCulture),
                family.Height.ToString(CultureInfo.InvariantCulture),
                family.Depth.ToString(CultureInfo.InvariantCulture),
                family.Mips.ToString(CultureInfo.InvariantCulture),
                entry.Key.ToString(CultureInfo.InvariantCulture),
                entry.Family.ToString(CultureInfo.InvariantCulture),
                entry.Slice.ToString(CultureInfo.InvariantCulture));
        
#if UNITY_EDITOR
            }
#endif
}

        private static string BuildActionArrayCacheKey(int familyIndex, int sliceIndex)
        {
            return "f" + familyIndex.ToString(CultureInfo.InvariantCulture) +
                "_s" + sliceIndex.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryReadDeviceActionArraySlice(
            string cacheKey,
            ulong inputHash,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page familyPage,
            ulong expectedSourceHash,
            out SliceRecord record,
            out bool cacheHit,
            out string error,
            bool deleteSemanticallyInvalid = false)
        {
            record = null;
            cacheHit = false;
            error = null;
            byte[] payload;
            bool envelopeHit;
            if (!PocCache.TryRead("actionarray", cacheKey, inputHash, out payload, out envelopeHit, out error) ||
                !envelopeHit)
            {
                if (string.IsNullOrEmpty(error))
                    error = "device RDB Action Array cache record is missing";
                return false;
            }
            bool requireExactSourceHash = expectedSourceHash != 0;
            if (!TryDeserializeSlice(payload, familyPage, expectedSourceHash, out record, requireExactSourceHash))
            {
                error = "device RDB Action Array slice failed source, dimensions, mip, or content-hash validation";
                if (deleteSemanticallyInvalid)
                {
                    string deleteError;
                    if (!PocCache.TryDeleteRecord("actionarray", cacheKey, inputHash, out deleteError))
                        error += "; stale record could not be removed: " + deleteError;
                }
                return false;
            }
            cacheHit = true;
            return true;
        }

        internal static bool TryCreateDeviceCacheActionFamily(
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            int familyIndex,
            out Texture2DArray textureArray,
            out Material material,
            out string error)
        {
            textureArray = null;
            material = null;
            error = null;
            if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
                return Fail("device-array-setting-off", out error);
            if (string.IsNullOrWhiteSpace(PortableRuntimeV2DeviceOptimizationSettings.CacheRoot))
                return Fail("configured device cache root is unavailable", out error);
            List<ActionArrayFamilyBatch> batches;
            if (!TryBuildActionArrayCacheBatches(catalog, out batches, out error) ||
                familyIndex < 0 || familyIndex >= batches.Count)
                return Fail("RDB Action Array catalog or family index is invalid: " + (error ?? "index out of range"), out error);

            ActionArrayFamilyBatch selected = batches[familyIndex];
            PortableRuntimeV2RdbActionVisualCatalog.Family family = catalog.Families[familyIndex];
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page familyPage = CreateActionArrayPage(family);
            List<SliceRecord> records = new List<SliceRecord>(selected.Entries.Count);
            for (int i = 0; i < selected.Entries.Count; i++)
            {
                PortableRuntimeV2RdbActionVisualCatalog.Entry entry = selected.Entries[i];
                ulong inputHash = ComputeActionArrayCacheInputHash(catalog, family, entry);
                string cacheKey = BuildActionArrayCacheKey(familyIndex, entry.Slice);
                SliceRecord record;
                bool cacheHit;
                string cacheError;
                if (!TryReadDeviceActionArraySlice(
                        cacheKey, inputHash, familyPage, 0,
                        out record, out cacheHit, out cacheError) || !cacheHit)
                    return Fail("RDB Action Array family " + familyIndex + " slice " + entry.Slice +
                        " has no valid device cache record: " + (cacheError ?? "cache miss"), out error);
                records.Add(record);
            }

            return TryBuildActionArrayCandidate(
                catalog, familyIndex, family, records, out textureArray, out material, out error);
        }

        private static bool TryBuildActionArrayCandidate(
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            int familyIndex,
            PortableRuntimeV2RdbActionVisualCatalog.Family family,
            List<SliceRecord> records,
            out Texture2DArray textureArray,
            out Material material,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(55, "Array.RuntimeTextureMaterialValidation"))
            {
#endif

            textureArray = null;
            material = null;
            error = null;
            bool assetsRetained = false;
            try
            {
                if (catalog == null || familyIndex < 0 || familyIndex >= catalog.Families.Length ||
                    records == null || records.Count != family.Depth ||
                    !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                        SystemInfo.supports2DArrayTextures,
                        SystemInfo.maxTextureArraySlices,
                        SystemInfo.maxTextureSize,
                        family.Width,
                        family.Height,
                        family.Depth))
                    return Fail("RDB Action Array family dimensions or graphics capabilities are unsupported", out error);

                long rawBytes = EstimateArrayBytes(records);
                if (rawBytes <= 0 || rawBytes > MaximumRuntimeActionArrayFamilyBytes)
                    return Fail("RDB Action Array family exceeds the 8 MiB runtime family memory cap", out error);

                textureArray = new Texture2DArray(
                    family.Width, family.Height, family.Depth, TextureFormat.RGBA32, true, false);
                textureArray.name = "DeviceGeneratedRdbActionArrayFamily_" + familyIndex;
                textureArray.filterMode = FilterMode.Point;
                textureArray.wrapModeU = TextureWrapMode.Repeat;
                textureArray.wrapModeV = TextureWrapMode.Repeat;
                textureArray.wrapModeW = TextureWrapMode.Repeat;
                textureArray.anisoLevel = 1;
                textureArray.mipMapBias = 0f;
                if (textureArray.mipmapCount != family.Mips || !textureArray.isDataSRGB ||
                    textureArray.filterMode != FilterMode.Point ||
                    textureArray.wrapModeU != TextureWrapMode.Repeat ||
                    textureArray.wrapModeV != TextureWrapMode.Repeat ||
                    textureArray.wrapModeW != TextureWrapMode.Repeat || textureArray.anisoLevel != 1 ||
                    textureArray.mipMapBias != 0f || !textureArray.isReadable)
                    return Fail("Generated RDB Action Array family differs from its sampler/mip contract", out error);

                for (int slice = 0; slice < records.Count; slice++)
                {
                    SliceRecord record = records[slice];
                    if (record == null || record.SourceMipHash == 0 || record.Width != family.Width ||
                        record.Height != family.Height || record.Mips == null || record.Mips.Length != family.Mips ||
                        record.PaddedMipHash == 0)
                        return Fail("RDB Action Array slice " + slice + " differs from its family descriptor", out error);
                    for (int mip = 0; mip < record.Mips.Length; mip++)
                        textureArray.SetPixels32(record.Mips[mip], slice, mip);
                }
                textureArray.Apply(false, false);

                string actualFamilyDigest = PortableRuntimeV2RdbActionModelVisual.PayloadDigest(textureArray);
                if (!string.Equals(actualFamilyDigest, family.PayloadDigest, StringComparison.OrdinalIgnoreCase))
                    return Fail("Generated RDB Action Array family payload differs from its accepted catalog digest", out error);

                Shader shader = Shader.Find(PortableRuntimeV2RdbActionVisualCatalog.ShaderName);
                if (shader == null || !shader.isSupported)
                    return Fail("The RDB Action Array production shader is unavailable", out error);
                material = new Material(shader);
                material.name = "DeviceGeneratedRdbActionArrayMaterial_" + familyIndex;
                material.SetTexture("_MainTexArray", textureArray);
                material.SetColor("_Color", Color.white);
                material.SetTextureScale("_MainTexArray", Vector2.one);
                material.SetTextureOffset("_MainTexArray", Vector2.zero);
                material.renderQueue = 2000;
                if (material.shader.name != PortableRuntimeV2RdbActionVisualCatalog.ShaderName ||
                    material.GetTexture("_MainTexArray") != textureArray ||
                    material.GetColor("_Color") != Color.white || material.renderQueue != 2000 ||
                    material.GetTextureScale("_MainTexArray") != Vector2.one ||
                    material.GetTextureOffset("_MainTexArray") != Vector2.zero)
                    return Fail("Generated RDB Action Array material rejected its texture/sampler binding", out error);

                textureArray.hideFlags = HideFlags.HideAndDontSave;
                material.hideFlags = HideFlags.HideAndDontSave;
                assetsRetained = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "RDB Action Array candidate failed: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
            finally
            {
                if (!assetsRetained)
                {
                    DestroyRuntimeCacheAsset(material);
                    DestroyRuntimeCacheAsset(textureArray);
                    material = null;
                    textureArray = null;
                }
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool SourceMatchesRdbEntry(
            PortableRuntimeV2StageDSourcePixels source,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry,
            PortableRuntimeV2RdbArrayResourceManifest.Page page,
            ulong actualSourceHash,
            out string error)
        {
            error = null;
            if (source == null || !source.IsValid || source.Identity.TextureArchive != entry.TextureArchive ||
                source.Identity.TextureRecord != entry.TextureRecord || source.Identity.Frame != entry.Frame)
                return Fail("RDB runtime source identity differs", out error);
            if (source.Width != entry.SourceWidth || source.Height != entry.SourceHeight ||
                source.Width != page.ArrayWidth || source.Height != page.ArrayHeight ||
                source.SourceMipCount != entry.SourceMipCount || source.SourceMipCount != page.MipCount)
                return Fail("RDB runtime dimensions or mip count differ", out error);
            if (actualSourceHash == 0 || actualSourceHash != entry.SourceMipChainHash)
                return Fail("RDB runtime complete source mip hash differs", out error);
            if (source.SourceFilterMode != entry.FilterMode || source.SourceFilterMode != page.FilterMode ||
                source.SourceWrapModeU != entry.SourceWrapModeU || source.SourceWrapModeU != page.SourceWrapModeU ||
                source.SourceWrapModeV != entry.SourceWrapModeV || source.SourceWrapModeV != page.SourceWrapModeV ||
                source.IsSrgb != entry.IsSrgb || source.IsSrgb != page.IsSrgb)
                return Fail("RDB runtime sampling contract differs", out error);
            return true;
        }

        private static bool TryReadDeviceRdbArraySlice(
            string cacheKey,
            ulong inputHash,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong expectedSourceHash,
            out SliceRecord record,
            out bool cacheHit,
            out string error,
            bool deleteSemanticallyInvalid = false)
        {
            record = null;
            cacheHit = false;
            error = null;
            byte[] payload;
            bool envelopeHit;
            if (!PocCache.TryRead("rdbarray", cacheKey, inputHash, out payload, out envelopeHit, out error) ||
                !envelopeHit)
            {
                if (string.IsNullOrEmpty(error))
                    error = "device RDB Array cache record is missing";
                return false;
            }
            if (!TryDeserializeSlice(payload, page, expectedSourceHash, out record))
            {
                error = "device RDB Array slice failed source, dimensions, mip, or content-hash validation";
                if (deleteSemanticallyInvalid)
                {
                    string deleteError;
                    if (!PocCache.TryDeleteRecord("rdbarray", cacheKey, inputHash, out deleteError))
                        error += "; stale record could not be removed: " + deleteError;
                }
                return false;
            }
            cacheHit = true;
            return true;
        }

        internal static bool TryCreateDeviceCacheRdbPage(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            int pageIndex,
            out Texture2DArray textureArray,
            out Material material,
            out string error)
        {
            textureArray = null;
            material = null;
            error = null;
            if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
                return Fail("device-array-setting-off", out error);
            if (string.IsNullOrWhiteSpace(PortableRuntimeV2DeviceOptimizationSettings.CacheRoot))
                return Fail("configured device cache root is unavailable", out error);
            if (manifest == null || !manifest.Validate(out error) || pageIndex < 0 || pageIndex >= manifest.PageCount)
                return Fail("RDB Array manifest or page index is invalid: " + (error ?? "page out of range"), out error);

            List<ArrayCacheBatch> batches;
            if (!TryBuildRdbArrayCacheBatches(manifest, out batches, out error))
                return false;
            ArrayCacheBatch selectedBatch = null;
            for (int i = 0; i < batches.Count; i++)
                if (batches[i].PageIndex == pageIndex)
                {
                    selectedBatch = batches[i];
                    break;
                }
            if (selectedBatch == null)
                return Fail("RDB Array page has no complete slice inventory", out error);

            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor = manifest.Pages[pageIndex];
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = descriptor.WithResources(null, null);
            List<SliceRecord> records = new List<SliceRecord>(selectedBatch.Entries.Count);
            long cacheBytes = 0;
            for (int i = 0; i < selectedBatch.Entries.Count; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = selectedBatch.Entries[i];
                ulong inputHash = ComputeRdbArrayCacheInputHash(manifest, entry, descriptor, entry.SourceMipChainHash);
                string cacheKey = BuildRdbArrayCacheKey(pageIndex, entry.SliceIndex);
                SliceRecord record;
                bool cacheHit;
                string cacheError;
                if (!TryReadDeviceRdbArraySlice(
                        cacheKey, inputHash, page, entry.SourceMipChainHash,
                        out record, out cacheHit, out cacheError) || !cacheHit)
                    return Fail("RDB Array page " + pageIndex + " slice " + entry.SliceIndex +
                        " has no valid device cache record: " + (cacheError ?? "cache miss"), out error);
                records.Add(record);
                for (int mip = 0; mip < record.Mips.Length; mip++)
                    cacheBytes += (long)record.Mips[mip].Length * 4;
                if (cacheBytes > MaximumRuntimeArrayBytes)
                    return Fail("RDB Array page exceeds the runtime Array memory cap", out error);
            }

            return TryBuildRdbArrayCandidate(
                manifest, pageIndex, descriptor, records, out textureArray, out material, out error);
        }

        private static bool TryBuildRdbArrayCandidate(
            PortableRuntimeV2RdbArrayResourceManifest manifest,
            int pageIndex,
            PortableRuntimeV2RdbArrayResourceManifest.Page descriptor,
            List<SliceRecord> records,
            out Texture2DArray textureArray,
            out Material material,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(55, "Array.RuntimeTextureMaterialValidation"))
            {
#endif

            textureArray = null;
            material = null;
            error = null;
            if (manifest == null || records == null || pageIndex < 0 || pageIndex >= manifest.PageCount ||
                records.Count != descriptor.SliceCount || records.Count <= 0 ||
                !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(
                    SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices,
                    SystemInfo.maxTextureSize,
                    descriptor.ArrayWidth,
                    descriptor.ArrayHeight,
                    descriptor.SliceCount))
                return Fail("RDB Array page dimensions or graphics capabilities are unsupported", out error);

            long rawBytes = EstimateArrayBytes(records);
            if (rawBytes <= 0 || rawBytes > MaximumRuntimeArrayBytes)
                return Fail("RDB Array page exceeds the runtime Array memory cap", out error);

            bool assetsRetained = false;
            try
            {
                textureArray = new Texture2DArray(
                    descriptor.ArrayWidth,
                    descriptor.ArrayHeight,
                    descriptor.SliceCount,
                    TextureFormat.RGBA32,
                    true,
                    !descriptor.IsSrgb);
                textureArray.name = "DeviceGeneratedRdbCombinedModelsArray_" + pageIndex;
                textureArray.filterMode = descriptor.FilterMode;
                textureArray.anisoLevel = descriptor.AnisoLevel;
                textureArray.mipMapBias = descriptor.MipMapBias;
                textureArray.wrapModeU = TextureWrapMode.Clamp;
                textureArray.wrapModeV = TextureWrapMode.Clamp;
                textureArray.wrapModeW = TextureWrapMode.Clamp;
                if (textureArray.mipmapCount != descriptor.MipCount ||
                    (int)textureArray.format != descriptor.SourceTextureFormat ||
                    (int)textureArray.graphicsFormat != descriptor.SourceGraphicsFormat)
                    return Fail("Generated RDB Array texture format differs from its validated descriptor", out error);

                for (int slice = 0; slice < records.Count; slice++)
                {
                    SliceRecord record = records[slice];
                    if (record == null || record.Width != descriptor.ArrayWidth ||
                        record.Height != descriptor.ArrayHeight || record.Mips == null ||
                        record.Mips.Length != descriptor.MipCount)
                        return Fail("RDB Array slice record differs from its page descriptor", out error);
                    for (int mip = 0; mip < record.Mips.Length; mip++)
                        textureArray.SetPixels32(record.Mips[mip], slice, mip);
                }
                textureArray.Apply(false, false);

                Shader shader = Shader.Find(PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName);
                if (shader == null || !shader.isSupported)
                    return Fail("The production RDB Array shader is unavailable", out error);
                material = new Material(shader);
                material.name = "DeviceGeneratedRdbCombinedModelsArrayMaterial_" + pageIndex;
                material.SetTexture("_AtlasArray", textureArray);
                material.SetVector("_ArraySize", new Vector4(
                    descriptor.ArrayWidth,
                    descriptor.ArrayHeight,
                    1f / descriptor.ArrayWidth,
                    1f / descriptor.ArrayHeight));
                material.SetFloat("_AtlasMipCount", descriptor.MipCount);
                material.renderQueue = 2000;
                if (!manifest.ValidateLoadedPageResources(pageIndex, textureArray, material, out error))
                    return false;
                textureArray.hideFlags = HideFlags.HideAndDontSave;
                material.hideFlags = HideFlags.HideAndDontSave;
                assetsRetained = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "RDB device Array candidate failed: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
            finally
            {
                if (!assetsRetained)
                {
                    DestroyRuntimeCacheAsset(material);
                    DestroyRuntimeCacheAsset(textureArray);
                    material = null;
                    textureArray = null;
                }
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryReadDeviceArraySlice(
            string cacheKey,
            ulong inputHash,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong expectedSourceHash,
            out SliceRecord record,
            out bool cacheHit,
            out string error,
            bool deleteSemanticallyInvalid = false)
        {
            record = null;
            cacheHit = false;
            byte[] payload;
            bool envelopeHit;
            if (!PocCache.TryRead("array", cacheKey, inputHash, out payload, out envelopeHit, out error) || !envelopeHit)
            {
                if (string.IsNullOrEmpty(error)) error = "device Array cache record is missing";
                return false;
            }
            if (!TryDeserializeSlice(payload, page, expectedSourceHash, out record))
            {
                string validationError =
                    "device Array slice payload failed source, dimensions, mip, or content-hash validation";
                if (deleteSemanticallyInvalid)
                {
                    string deleteError;
                    if (!PocCache.TryDeleteRecord("array", cacheKey, inputHash, out deleteError))
                        validationError += "; stale record could not be removed: " + deleteError;
                }
                error = validationError;
                return false;
            }
            cacheHit = true;
            return true;
        }

        private static bool TryBuildDeviceCacheArrayRuntimeView(
            PortableRuntimeV2CombinedModelsAtlasCatalog sourceCatalog,
            int pageIndex,
            List<PortableRuntimeV2CombinedModelsAtlasCatalog.Entry> selected,
            List<SliceRecord> records,
            out PortableRuntimeV2CombinedModelsAtlasCatalog runtimeCatalog,
            out Texture2DArray candidateArray,
            out Material candidateMaterial,
            out string error)
        {
            runtimeCatalog = null;
            candidateArray = null;
            candidateMaterial = null;
            error = null;
            if (sourceCatalog == null || pageIndex < 0 || pageIndex >= sourceCatalog.Pages.Count ||
                selected == null || records == null || selected.Count <= 0 ||
                selected.Count > SliceCount || records.Count != selected.Count)
                return Fail("device Array runtime view requires one to four matching slice records", out error);

            PortableRuntimeV2CombinedModelsAtlasCatalog.Page sourcePage = sourceCatalog.Pages[pageIndex];
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[] remappedEntries =
                new PortableRuntimeV2CombinedModelsAtlasCatalog.Entry[selected.Count];
            List<string> pageHashParts = new List<string>(SliceCount * 3 + 2)
            {
                "DeviceGeneratedCombinedModelsArrayPage.v1",
                sourceCatalog.DatasetId ?? string.Empty,
                pageIndex.ToString(CultureInfo.InvariantCulture),
            };

            for (int i = 0; i < selected.Count; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = selected[i];
                SliceRecord record = records[i];
                ulong sourceHash = entry.SourceMipChainHash;
                if (record == null || sourceHash == 0 || record.SourceMipHash != sourceHash ||
                    record.Width != sourcePage.ArrayWidth || record.Height != sourcePage.ArrayHeight)
                    return Fail("device Array record identity or dimensions differ at selected slice=" + i, out error);
                entry.PageIndex = 0;
                entry.SliceIndex = i;
                remappedEntries[i] = entry;
                pageHashParts.Add(IdentityText(entry));
                pageHashParts.Add(sourceHash.ToString("X16", CultureInfo.InvariantCulture));
                pageHashParts.Add(record.PaddedMipHash.ToString("X16", CultureInfo.InvariantCulture));
            }

            if (!TryBuildArrayCandidate(sourcePage, records, out candidateArray, out candidateMaterial, out error))
                return false;

            PortableRuntimeV2CombinedModelsAtlasCatalog.Page runtimePage = sourcePage;
            runtimePage.Texture = null;
            runtimePage.TextureArray = candidateArray;
            runtimePage.Material = candidateMaterial;
            runtimePage.SliceCount = selected.Count;
            runtimePage.AtlasHash = HashParts(pageHashParts.ToArray());
            if (runtimePage.AtlasHash == 0)
                runtimePage.AtlasHash = sourcePage.AtlasHash;

            runtimeCatalog = ScriptableObject.CreateInstance<PortableRuntimeV2CombinedModelsAtlasCatalog>();
            runtimeCatalog.name = "DeviceGeneratedCombinedModelsArrayRuntimeView";
            runtimeCatalog.hideFlags = HideFlags.HideAndDontSave;
            runtimeCatalog.SetArrayCookedData(
                sourceCatalog.MaxArrayDimension,
                new[] { runtimePage },
                remappedEntries);

            for (int i = 0; i < remappedEntries.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry verifiedEntry;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page verifiedPage;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry expected = remappedEntries[i];
                if (!runtimeCatalog.TryFind(
                        expected.TextureArchive,
                        expected.TextureRecord,
                        expected.Frame,
                        expected.EffectiveVariantHash,
                        expected.CompatibilityHash,
                        out verifiedEntry,
                        out verifiedPage) ||
                    verifiedEntry.SliceIndex != i ||
                    !ReferenceEquals(verifiedPage.TextureArray, candidateArray) ||
                    !ReferenceEquals(verifiedPage.Material, candidateMaterial))
                    return Fail("device Array runtime view failed identity remap validation", out error);
            }

            candidateArray.hideFlags = HideFlags.HideAndDontSave;
            candidateMaterial.hideFlags = HideFlags.HideAndDontSave;
            return true;
        }

        internal static void NotifyArrayCacheMayHaveChanged()
        {
            // Cache records can be added after an earlier partial catalog was
            // assembled. Restore every loaded owner before invalidating shared
            // GPU resources, then reacquire only records that still validate
            // against the current metadata and device storage path.
            bool exteriorReleased =
                PortableRuntimeV2CombinedModelsAtlasTarget.RestoreAllForDeviceArrayCacheRefresh();
            PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreAllForDeviceArrayCacheRefresh();
            PortableRuntimeV2RdbActionModelVisual.RestoreAllForDeviceArrayCacheRefresh();

            if (exteriorReleased)
                ResetDeviceCacheArrayResources();
            else
                Debug.LogWarning("Portable Runtime V2 kept the current exterior Array pages because an active renderer still owns them; newly prepared pages will be available after those owners release.");

            PortableRuntimeV2CombinedModelsAtlasTarget.ReloadCatalogAndRefreshTargets();
            PortableRuntimeV2RdbCombinedModelsArrayOwner.RefreshForDeviceArrayCacheChange();
            PortableRuntimeV2RdbActionModelVisual.RefreshForDeviceArrayCacheChange();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDeviceCacheArrayResources()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ARRAY_FREEZE_ONE_SHOT
            ResetArrayRuntimeCacheDiagnostics();
#endif
            HashSet<int> destroyedResources = new HashSet<int>();
            if (deviceArrayCatalog != null && deviceArrayCatalog.Pages != null)
            {
                for (int i = 0; i < deviceArrayCatalog.Pages.Count; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page page = deviceArrayCatalog.Pages[i];
                    if (page.Material != null && destroyedResources.Add(page.Material.GetInstanceID()))
                        DestroyRuntimeCacheAsset(page.Material);
                    if (page.TextureArray != null && destroyedResources.Add(page.TextureArray.GetInstanceID()))
                        DestroyRuntimeCacheAsset(page.TextureArray);
                }
            }
            DestroyRuntimeCacheAsset(deviceArrayCatalog);
            deviceArrayCatalog = null;
            deviceArrayCacheRoot = null;
            deviceArrayCacheError = null;
            deviceArrayCacheAttempted = false;
        }

        private static void DestroyRuntimeCacheAsset(UnityEngine.Object asset)
        {
            if (asset == null)
                return;
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }

        private static bool TryEstimateArrayWorkingSetBytes(
            int width,
            int height,
            int mipCount,
            out long estimatedBytes,
            out string error)
        {
            return TryEstimateArrayWorkingSetBytes(
                width, height, mipCount, SliceCount, out estimatedBytes, out error);
        }

        private static bool TryEstimateArrayWorkingSetBytes(
            int width,
            int height,
            int mipCount,
            int sliceCount,
            out long estimatedBytes,
            out string error)
        {
            estimatedBytes = 0;
            error = null;
            if (width <= 0 || height <= 0 || width > MaximumArrayDimension ||
                height > MaximumArrayDimension || mipCount <= 0 ||
                sliceCount <= 0 || sliceCount > SliceCount)
                return Fail("The array page is outside the 128-pixel working-set bound.", out error);

            int maximumMips = 1;
            for (int dimension = Math.Max(width, height); dimension > 1; dimension /= 2)
                maximumMips++;
            if (mipCount > maximumMips)
                return Fail("The array page mip count exceeds its dimension-derived bound.", out error);

            long mipTexels = 0;
            int mipWidth = width;
            int mipHeight = height;
            for (int mip = 0; mip < mipCount; mip++)
            {
                mipTexels += (long)mipWidth * mipHeight;
                mipWidth = Math.Max(1, mipWidth / 2);
                mipHeight = Math.Max(1, mipHeight / 2);
            }

            long retainedSliceBytes = mipTexels * 4L * sliceCount;
            estimatedBytes = retainedSliceBytes * ArrayWorkingSetSafetyMultiplier;
            if (estimatedBytes > MaximumArrayWorkingSetBytes)
                return Fail("The estimated array working set exceeds the 8 MiB POC cap.", out error);
            return true;
        }

        private static bool SourceMatchesEntry(
            PortableRuntimeV2StageDSourcePixels source,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong actualSourceHash,
            out string error)
        {
            error = null;
            if (source == null || !source.IsValid)
                return Fail("source pixels are invalid", out error);
            if (source.Identity.TextureArchive != entry.TextureArchive ||
                source.Identity.TextureRecord != entry.TextureRecord || source.Identity.Frame != entry.Frame)
                return Fail("runtime source identity differs", out error);
            // The catalog hash identifies the archive/record/frame tuple. The
            // source-audit hash also includes decoded content and render mode;
            // validate those pixels below with the complete mip-chain hash.
            if (source.Width != entry.SourceWidth || source.Height != entry.SourceHeight ||
                source.SourceMipCount != entry.SourceMipCount || source.SourceMipCount != page.MipCount)
                return Fail("runtime dimensions/mip count differ", out error);
            if (actualSourceHash == 0 || actualSourceHash != entry.SourceMipChainHash)
                return Fail("runtime complete source mip hash differs", out error);
            if (source.SourceFilterMode != entry.FilterMode || source.SourceWrapModeU != entry.SourceWrapModeU ||
                source.SourceWrapModeV != entry.SourceWrapModeV || source.IsSrgb != entry.IsSrgb ||
                source.SourceFilterMode != FilterMode.Point ||
                source.SourceWrapModeU != TextureWrapMode.Repeat || source.SourceWrapModeV != TextureWrapMode.Repeat)
                return Fail("runtime sampling contract differs", out error);
            return true;
        }

        private static bool TryBuildArrayCandidate(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            List<SliceRecord> slices,
            out Texture2DArray array,
            out Material material,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(55, "Array.RuntimeTextureMaterialValidation"))
            {
#endif

            array = null;
            material = null;
            error = null;
            try
            {
                int sliceCount = slices == null ? 0 : slices.Count;
                if (sliceCount <= 0 || sliceCount > SliceCount)
                    return Fail("The bounded array build requires one to four validated slice records.", out error);

                if (!TryCreateArrayTexture(
                        page,
                        sliceCount,
                        "RuntimeCookerPoc_ArrayCandidate",
                        out array,
                        out error))
                    return false;

                ulong[] expectedPaddedMipHashes = new ulong[sliceCount];
                for (int slice = 0; slice < sliceCount; slice++)
                {
                    if (slices[slice] == null || slices[slice].Mips == null ||
                        slices[slice].Mips.Length != page.MipCount || slices[slice].PaddedMipHash == 0)
                        return Fail("A validated Array candidate slice has incomplete mip or hash data.", out error);
                    for (int mip = 0; mip < slices[slice].Mips.Length; mip++)
                        array.SetPixels32(slices[slice].Mips[mip], slice, mip);
                    expectedPaddedMipHashes[slice] = slices[slice].PaddedMipHash;
                }
                array.Apply(false, false);
                if (!TryCreateArrayMaterial(page, array, out material, out error))
                    return false;
                return TryValidateArrayReadback(page, array, expectedPaddedMipHashes, out error);
            }
            catch (Exception exception)
            {
                error = "Temporary Texture2DArray build/readback failed: " + exception.Message;
                return false;
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static byte[] SerializeSlice(SliceRecord record)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(56, "Array.SerializeSlice"))
            {
#endif

            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(record.Width);
                writer.Write(record.Height);
                writer.Write(record.SourceMipHash);
                writer.Write(record.PaddedMipHash);
                writer.Write(record.Mips.Length);
                for (int mip = 0; mip < record.Mips.Length; mip++)
                {
                    WriteColors(writer, record.Mips[mip]);
                }
                writer.Flush();
                return stream.ToArray();
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryDeserializeSlice(
            byte[] payload,
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong expectedSourceHash,
            out SliceRecord record,
            bool requireExactSourceHash = true)
        {
            record = null;
            try
            {
                using (MemoryStream stream = new MemoryStream(payload, false))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    int width = reader.ReadInt32();
                    int height = reader.ReadInt32();
                    ulong sourceHash = reader.ReadUInt64();
                    ulong paddedHash = reader.ReadUInt64();
                    int mipCount = reader.ReadInt32();
                    if (width != page.ArrayWidth || height != page.ArrayHeight ||
                        sourceHash == 0 || (requireExactSourceHash && sourceHash != expectedSourceHash) ||
                        mipCount != page.MipCount ||
                        mipCount <= 0 || mipCount > 16)
                        return false;
                    Color32[][] mips = new Color32[mipCount][];
                    for (int mip = 0; mip < mipCount; mip++)
                    {
                        int expectedCount = Math.Max(1, width >> mip) * Math.Max(1, height >> mip);
                        int count = reader.ReadInt32();
                        if (count != expectedCount)
                            return false;
                        mips[mip] = ReadColors(reader, count);
                    }
                    if (stream.Position != stream.Length ||
                        PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(width, height, mips) != paddedHash)
                        return false;
                    record = new SliceRecord
                    {
                        Width = width, Height = height, SourceMipHash = sourceHash,
                        PaddedMipHash = paddedHash, Mips = mips,
                    };
                    return true;
                }
            }
            catch { return false; }
        }

        private static FarRecord CaptureFarRecord(
            Mesh mesh, ulong inputMeshHash, int collapses,
            int boundaryCollapses, int targetTriangles, int overrun,
            float edgeScaleDenominator, float targetTriangleRatio)
        {
            return new FarRecord
            {
                VertexCount = mesh.vertexCount,
                TriangleCount = (int)mesh.GetIndexCount(0) / 3,
                EdgeCollapses = collapses,
                BoundaryEdgeCollapses = boundaryCollapses,
                TargetTriangles = targetTriangles,
                TargetTriangleOverrun = overrun,
                TargetTriangleRatio = targetTriangleRatio,
                EdgeScaleDenominator = edgeScaleDenominator,
                InputMeshHash = inputMeshHash,
                CandidateMeshHash = ComputeMeshHash(mesh),
                Vertices = mesh.vertices,
                Normals = mesh.normals,
                Colors = mesh.colors32,
                Indices = mesh.GetTriangles(0, true),
                Bounds = mesh.bounds,
            };
        }

        private static bool HasExactGeometryFarRecordMarker(FarRecord record)
        {
            return record != null && record.TargetTriangleRatio == 1f &&
                record.EdgeScaleDenominator == 0f && record.EdgeCollapses == 0 &&
                record.BoundaryEdgeCollapses == 0 && record.TargetTriangleOverrun == 0 &&
                record.TargetTriangles == record.TriangleCount;
        }

        private static byte[] SerializeFarRecord(FarRecord record)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(FarRecordSchema);
                writer.Write(record.VertexCount);
                writer.Write(record.TriangleCount);
                writer.Write(record.EdgeCollapses);
                writer.Write(record.BoundaryEdgeCollapses);
                writer.Write(record.TargetTriangles);
                writer.Write(record.TargetTriangleOverrun);
                writer.Write(record.TargetTriangleRatio);
                writer.Write(record.EdgeScaleDenominator);
                writer.Write(record.InputMeshHash);
                writer.Write(record.CandidateMeshHash);
                WriteVector3Array(writer, record.Vertices);
                WriteVector3Array(writer, record.Normals);
                WriteColors(writer, record.Colors);
                writer.Write(record.Indices.Length);
                for (int i = 0; i < record.Indices.Length; i++) writer.Write(record.Indices[i]);
                WriteVector3(writer, record.Bounds.center);
                WriteVector3(writer, record.Bounds.size);
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static bool TryDeserializeFarRecord(byte[] payload, out FarRecord record)
        {
            record = null;
            try
            {
                using (MemoryStream stream = new MemoryStream(payload, false))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != FarRecordSchema)
                        return false;
                    FarRecord result = new FarRecord();
                    result.VertexCount = reader.ReadInt32();
                    result.TriangleCount = reader.ReadInt32();
                    result.EdgeCollapses = reader.ReadInt32();
                    result.BoundaryEdgeCollapses = reader.ReadInt32();
                    result.TargetTriangles = reader.ReadInt32();
                    result.TargetTriangleOverrun = reader.ReadInt32();
                    result.TargetTriangleRatio = reader.ReadSingle();
                    result.EdgeScaleDenominator = reader.ReadSingle();
                    result.InputMeshHash = reader.ReadUInt64();
                    result.CandidateMeshHash = reader.ReadUInt64();
                    result.Vertices = ReadVector3Array(reader, 65535);
                    result.Normals = ReadVector3Array(reader, 65535);
                    int colorCount = reader.ReadInt32();
                    if (colorCount <= 0 || colorCount > 65535) return false;
                    result.Colors = ReadColors(reader, colorCount);
                    int indexCount = reader.ReadInt32();
                    if (indexCount <= 0 || indexCount > 196608 || indexCount % 3 != 0)
                        return false;
                    result.Indices = new int[indexCount];
                    for (int i = 0; i < indexCount; i++) result.Indices[i] = reader.ReadInt32();
                    Vector3 center = ReadVector3(reader);
                    Vector3 size = ReadVector3(reader);
                    result.Bounds = new Bounds(center, size);
                    bool reducedGeometryPolicy = result.TargetTriangleRatio > 0f &&
                        result.TargetTriangleRatio < 1f &&
                        IsAllowedFarEdgeScaleDenominator(result.EdgeScaleDenominator);
                    bool exactGeometryMarker = HasExactGeometryFarRecordMarker(result);
                    if (stream.Position != stream.Length || result.VertexCount <= 0 ||
                        result.Vertices.Length != result.VertexCount || result.Normals.Length != result.VertexCount ||
                        result.Colors.Length != result.VertexCount || result.TriangleCount != indexCount / 3 ||
                        result.InputMeshHash == 0 || result.CandidateMeshHash == 0 ||
                        result.EdgeCollapses < 0 || result.BoundaryEdgeCollapses < 0 ||
                        result.TargetTriangles <= 0 || result.TargetTriangleOverrun != 0 ||
                        float.IsNaN(result.TargetTriangleRatio) || float.IsInfinity(result.TargetTriangleRatio) ||
                        (!reducedGeometryPolicy && !exactGeometryMarker))
                        return false;
                    for (int i = 0; i < indexCount; i++)
                        if (result.Indices[i] < 0 || result.Indices[i] >= result.VertexCount) return false;
                    record = result;
                    return true;
                }
            }
            catch { return false; }
        }

        private static Mesh CreateMesh(FarRecord record)
        {
            Mesh mesh = new Mesh();
            mesh.name = "RuntimeCookerPoc_FarCandidate";
            if (record.Vertices.Length > 65535)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = record.Vertices;
            mesh.normals = record.Normals;
            mesh.colors32 = record.Colors;
            mesh.SetTriangles(record.Indices, 0, true);
            mesh.bounds = record.Bounds;
            return mesh;
        }

        private static bool TryGetSequentialMaterialColors(
            Material[] materials,
            int[] textureKeys,
            DaggerfallMesh daggerfallMesh,
            ulong genericWindowEmissionSlotMask,
            out Color32[] colors,
            out int maxConcurrentArchives,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.SourceColors))
            {
#endif

            colors = null;
            maxConcurrentArchives = 0;
            error = null;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || string.IsNullOrEmpty(dfUnity.Arena2Path) ||
                materials == null || textureKeys == null || daggerfallMesh == null ||
                materials.Length != textureKeys.Length)
                return Fail("validated DFU/slot references are unavailable", out error);

            Color32[] result = new Color32[materials.Length];
            for (int slot = 0; slot < materials.Length; slot++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                archive = ClimateSwaps.ApplyClimate(archive, record, daggerfallMesh.Climate, daggerfallMesh.Season);
                if (archive < 0 || record < 0 || frame != 0)
                    return Fail("unsupported texture identity at material slot " + slot, out error);
                bool isExteriorWindow = ClimateSwaps.IsExteriorWindow(archive, record);
                bool isEmissive = dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record);
                bool approvedWindowApproximation = slot < 63 &&
                    (genericWindowEmissionSlotMask & (1UL << slot)) != 0;
                if (approvedWindowApproximation && !isExteriorWindow)
                    return Fail("production-approved emission slot is not an exterior window at slot " + slot, out error);
                if (TextureFile.IsSpectralArchive(archive) ||
                    (isExteriorWindow && !approvedWindowApproximation) ||
                    (isEmissive && !approvedWindowApproximation) ||
                    TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame))
                    return Fail("texture semantics are outside the ordinary opaque FAR contract at slot " + slot, out error);

                Color32 average;
                if (!TryAverageTextureColorSequential(
                    dfUnity.Arena2Path, archive, record, out average, out error))
                    return false;
                Color tint = materials[slot] != null && materials[slot].HasProperty("_Color")
                    ? materials[slot].GetColor("_Color")
                    : Color.white;
                result[slot] = PortableRuntimeV2ExteriorFarProxyColor.ApplyMaterialTint(
                    average, tint, QualitySettings.activeColorSpace);
                if (result[slot].a != 255)
                    return Fail("material tint is not opaque at slot " + slot, out error);
                // TextureFile closes its managed file before returning. The
                // maximum simultaneously open archive count is therefore one.
                maxConcurrentArchives = Math.Max(maxConcurrentArchives, 1);
            }
            colors = result;
            return true;
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool TryAverageTextureColorSequential(
            string arena2Path, int archive, int record, out Color32 color, out string error)
        {
            color = new Color32(255, 255, 255, 255);
            error = null;
            TextureFile file = new TextureFile();
            try
            {
                string path = Path.Combine(arena2Path, TextureFile.IndexToFileName(archive));
                if (!file.Load(path, FileUsage.UseMemory, true) || record < 0 ||
                    record >= file.RecordCount || file.GetFrameCount(record) != 1)
                    return Fail("archive/record/frame could not be decoded: " + archive + "/" + record, out error);
                DFSize size = file.GetSize(record);
                if (size.Width <= 0 || size.Height <= 0 || size.Width > 1024 || size.Height > 1024)
                    return Fail("texture dimensions exceed the bounded FAR sampler", out error);
                DFBitmap bitmap = file.GetDFBitmap(record, 0);
                if (bitmap == null || bitmap.Data == null || bitmap.Palette == null ||
                    bitmap.Width != size.Width || bitmap.Height != size.Height)
                    return Fail("texture bitmap/palette is invalid", out error);

                byte[] palette = bitmap.Palette.PaletteBuffer;
                int paletteStart = bitmap.Palette.HeaderLength;
                PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator average =
                    new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(QualitySettings.activeColorSpace);
                int sampleWidth = Mathf.Min(16, bitmap.Width);
                int sampleHeight = Mathf.Min(16, bitmap.Height);
                for (int yIndex = 0; yIndex < sampleHeight; yIndex++)
                {
                    int y = Mathf.Min(bitmap.Height - 1, ((2 * yIndex + 1) * bitmap.Height) / (2 * sampleHeight));
                    for (int xIndex = 0; xIndex < sampleWidth; xIndex++)
                    {
                        int x = Mathf.Min(bitmap.Width - 1, ((2 * xIndex + 1) * bitmap.Width) / (2 * sampleWidth));
                        int sourceIndex = y * bitmap.Width + x;
                        if (sourceIndex < 0 || sourceIndex >= bitmap.Data.Length)
                            return Fail("bitmap sample index is invalid", out error);
                        int paletteOffset = paletteStart + bitmap.Data[sourceIndex] * 3;
                        if (paletteOffset < paletteStart || paletteOffset + 2 >= palette.Length)
                            return Fail("palette lookup is invalid", out error);
                        average.Add(palette[paletteOffset], palette[paletteOffset + 1], palette[paletteOffset + 2]);
                    }
                }
                if (!average.TryGetAverage(out color))
                    return Fail("texture color sampler returned no samples", out error);
                return true;
            }
            catch (Exception exception)
            {
                return Fail("texture color decode exception: " + exception.Message, out error);
            }
            finally
            {
                CloseTextureFile(file);
            }
        }

        private static void CloseTextureFile(TextureFile textureFile)
        {
            if (textureFile == null) return;
            FieldInfo field = typeof(BaseImageFile).GetField("managedFile", BindingFlags.Instance | BindingFlags.NonPublic);
            object managedFile = field == null ? null : field.GetValue(textureFile);
            if (managedFile == null) return;
            MethodInfo close = managedFile.GetType().GetMethod("Close", BindingFlags.Instance | BindingFlags.Public);
            if (close != null) close.Invoke(managedFile, null);
        }

        private static int CountClimateResolvedArchives(int[] textureKeys, DaggerfallMesh daggerfallMesh)
        {
            if (textureKeys == null || daggerfallMesh == null) return int.MaxValue;
            HashSet<int> archives = new HashSet<int>();
            for (int i = 0; i < textureKeys.Length; i++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[i], out archive, out record, out frame);
                archives.Add(ClimateSwaps.ApplyClimate(archive, record, daggerfallMesh.Climate, daggerfallMesh.Season));
            }
            return archives.Count;
        }

        private static bool IsAllowedFarEdgeScaleDenominator(float denominator)
        {
            for (int i = 0; i < FarEdgeScaleDenominators.Length; i++)
                if (FarEdgeScaleDenominators[i] == denominator)
                    return true;
            return false;
        }

        private static bool IsAllowedFarTargetTriangleRatio(float ratio, bool complexTarget)
        {
            if (float.IsNaN(ratio) || float.IsInfinity(ratio))
                return false;
            float[] allowedRatios = complexTarget
                ? ComplexFarTargetTriangleRatios
                : OrdinaryFarTargetTriangleRatios;
            for (int i = 0; i < allowedRatios.Length; i++)
                if (Mathf.Abs(allowedRatios[i] - ratio) < 0.00001f)
                    return true;
            return false;
        }

        private static bool CanUseExactGeometryFarMaterialMerge(
            Mesh source,
            Mesh proxy,
            Mesh acceptedPartialMesh,
            int archiveCount)
        {
            string ignoredReason;
            return TryCanUseExactGeometryFarMaterialMerge(
                source, proxy, acceptedPartialMesh, archiveCount, out ignoredReason);
        }

        private static bool TryCanUseExactGeometryFarMaterialMerge(
            Mesh source,
            Mesh proxy,
            Mesh acceptedPartialMesh,
            int archiveCount,
            out string rejectionReason)
        {
            rejectionReason = string.Empty;
            if (acceptedPartialMesh != null)
                rejectionReason = "partial-source-mesh-present";
            else if (source == null)
                rejectionReason = "source-mesh-missing";
            else if (proxy == null)
                rejectionReason = "proxy-mesh-missing";
            else if (archiveCount < 1)
                rejectionReason = "no-resolved-texture-archive";
            else if (source.subMeshCount <= 1)
                rejectionReason = "source-has-one-or-fewer-submeshes";
            else if (proxy.subMeshCount != 1)
                rejectionReason = "proxy-is-not-single-submesh";
            else if (proxy.GetTopology(0) != MeshTopology.Triangles)
                rejectionReason = "proxy-topology-is-not-triangles";
            if (!string.IsNullOrEmpty(rejectionReason))
                return false;

            int liveSourceSubmeshCount = 0;
            long sourceIndexCount = 0;
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                if (source.GetTopology(submesh) != MeshTopology.Triangles)
                {
                    rejectionReason = "source-submesh-" + submesh + "-topology-is-not-triangles";
                    return false;
                }
                long indexCount = source.GetIndexCount(submesh);
                sourceIndexCount += indexCount;
                if (indexCount > 0)
                    liveSourceSubmeshCount++;
            }

            long proxyIndexCount = proxy.GetIndexCount(0);
            long proxyTriangleCount = proxyIndexCount / 3;
            if (liveSourceSubmeshCount <= 1)
                rejectionReason = "source-has-one-or-fewer-nonempty-submeshes";
            else if (sourceIndexCount <= 0)
                rejectionReason = "source-has-no-indices";
            else if (sourceIndexCount != proxyIndexCount)
                rejectionReason = "source-proxy-index-count-mismatch";
            else if (proxyIndexCount % 3 != 0)
                rejectionReason = "proxy-index-count-not-divisible-by-three";
            else if (proxyTriangleCount > MaximumExactGeometryFarTriangles)
                rejectionReason = "proxy-triangle-count-exceeds-exact-merge-cap";
            else if (!BoundsApproximately(source.bounds, proxy.bounds))
                rejectionReason = "source-proxy-bounds-mismatch";

            return string.IsNullOrEmpty(rejectionReason);
        }

        private static bool IsExactGeometryFarMaterialMergeRecord(
            FarRecord record,
            Mesh source,
            Mesh proxy,
            Mesh acceptedPartialMesh,
            Mesh candidate,
            int archiveCount,
            ulong inputMeshHash,
            ulong candidateHash)
        {
            if (!CanUseExactGeometryFarMaterialMerge(source, proxy, acceptedPartialMesh, archiveCount))
                return false;
            return IsWholeSourceFarRecord(record, proxy, candidate, inputMeshHash, candidateHash);
        }

        /// <summary>
        /// True when the source proxy is too small for the bounded simplifier to
        /// reach any supported target ratio, so the proxy itself is the only
        /// possible payload. See <see cref="FarSourceSimplifyFloorTriangles"/>.
        /// </summary>
        private static bool IsBelowFarSimplifyFloor(int proxyTriangles)
        {
            return proxyTriangles > 0 && proxyTriangles <= FarSourceSimplifyFloorTriangles;
        }

        /// <summary>
        /// A source-below-floor payload is only valid when the proxy is a single
        /// triangle submesh, because the FAR record stores one index stream and
        /// one submesh.
        /// </summary>
        private static bool CanAcceptSourceAsFarPayload(Mesh proxy)
        {
            return proxy != null && proxy.vertexCount > 0 && proxy.subMeshCount == 1 &&
                proxy.GetTopology(0) == MeshTopology.Triangles &&
                proxy.GetIndexCount(0) > 0 && proxy.GetIndexCount(0) % 3 == 0;
        }

        /// <summary>
        /// Identity test for a FAR record that carries the source proxy
        /// unchanged: same vertex/triangle counts, no collapses, ratio 1, no
        /// edge-scale search, and the candidate hash equal to the input hash.
        /// </summary>
        private static bool IsWholeSourceFarRecord(
            FarRecord record,
            Mesh proxy,
            Mesh candidate,
            ulong inputMeshHash,
            ulong candidateHash)
        {
            if (record == null || proxy == null || candidate == null)
                return false;
            if (candidate.subMeshCount != 1 || candidate.GetTopology(0) != MeshTopology.Triangles)
                return false;
            int proxyTriangles = (int)(proxy.GetIndexCount(0) / 3);
            return record.VertexCount == proxy.vertexCount &&
                record.TriangleCount == proxyTriangles &&
                record.EdgeCollapses == 0 && record.BoundaryEdgeCollapses == 0 &&
                record.TargetTriangles == proxyTriangles && record.TargetTriangleOverrun == 0 &&
                record.TargetTriangleRatio == 1f && record.EdgeScaleDenominator == 0f &&
                record.InputMeshHash == inputMeshHash &&
                record.CandidateMeshHash == inputMeshHash &&
                candidateHash == inputMeshHash &&
                candidate.vertexCount == proxy.vertexCount &&
                candidate.GetIndexCount(0) == proxy.GetIndexCount(0) &&
                BoundsApproximately(proxy.bounds, candidate.bounds);
        }

        /// <summary>
        /// True when the record is a source-below-floor payload: the whole
        /// source proxy, accepted because no supported simplify ratio can apply.
        /// </summary>
        private static bool IsSourceFloorFarRecord(
            FarRecord record,
            Mesh proxy,
            Mesh candidate,
            ulong inputMeshHash,
            ulong candidateHash)
        {
            if (proxy == null || !IsBelowFarSimplifyFloor((int)(proxy.GetIndexCount(0) / 3)))
                return false;
            return IsWholeSourceFarRecord(record, proxy, candidate, inputMeshHash, candidateHash);
        }

        private static ulong ComputeFarCacheInputHash(
            string blockName,
            ulong inputMeshHash,
            Bounds sourceBounds,
            int archiveCount,
            string targetRatioSearchSemantic,
            string cacheScope)
        {
            List<string> identityParts = new List<string>
            {
                FarSimplifierSemantic,
                FarRecordSchema.ToString(CultureInfo.InvariantCulture),
                blockName ?? string.Empty,
                inputMeshHash.ToString("X16", CultureInfo.InvariantCulture),
                sourceBounds.ToString(),
                targetRatioSearchSemantic,
                FarEdgeScaleSearchSemantic,
                MaximumFarSimplifierInputTriangles.ToString(CultureInfo.InvariantCulture),
                MaximumFarSimplifierIterations.ToString(CultureInfo.InvariantCulture),
                MaximumFarSimplifierAttempts.ToString(CultureInfo.InvariantCulture),
                MinimumSilhouetteIou.ToString("R", CultureInfo.InvariantCulture),
                archiveCount.ToString(CultureInfo.InvariantCulture),
                QualitySettings.activeColorSpace.ToString(),
            };
            if (!string.IsNullOrEmpty(cacheScope))
            {
                identityParts.Add("disposable-cache-scope");
                identityParts.Add(cacheScope);
            }
            return HashParts(identityParts.ToArray());
        }

        private static bool TryReadFarCacheRecord(
            string cacheKey,
            ulong currentInputHash,
            ulong legacyInputHash,
            ulong expectedInputMeshHash,
            out byte[] cachedBytes,
            out FarRecord record,
            out bool usedLegacyInputHash,
            out string error)
        {
            cachedBytes = null;
            record = null;
            usedLegacyInputHash = false;
            error = null;

            string currentError;
            if (TryReadFarCacheRecordAtHash(
                cacheKey, currentInputHash, expectedInputMeshHash,
                out cachedBytes, out record, out currentError))
                return true;

            if (legacyInputHash != currentInputHash)
            {
                string legacyError;
                if (TryReadFarCacheRecordAtHash(
                    cacheKey, legacyInputHash, expectedInputMeshHash,
                    out cachedBytes, out record, out legacyError))
                {
                    usedLegacyInputHash = true;
                    return true;
                }
                error = "current FAR cache record rejected=" + currentError +
                    "; legacy v1 record rejected=" + legacyError;
                return false;
            }

            error = currentError;
            return false;
        }

        private static bool TryReadFarCacheRecordAtHash(
            string cacheKey,
            ulong inputHash,
            ulong expectedInputMeshHash,
            out byte[] cachedBytes,
            out FarRecord record,
            out string error)
        {
            cachedBytes = null;
            record = null;
            error = null;
            bool envelopeHit;
            if (!PocCache.TryRead("far", cacheKey, inputHash,
                out cachedBytes, out envelopeHit, out error) || !envelopeHit)
                return false;
            if (!TryDeserializeFarRecord(cachedBytes, out record))
            {
                error = "FAR payload failed structural deserialization";
                return false;
            }
            if (record.InputMeshHash != expectedInputMeshHash)
            {
                record = null;
                error = "FAR payload source mesh hash mismatch";
                return false;
            }
            return true;
        }

        private static bool TryCompareOrthographicSilhouettes(
            Mesh source,
            Mesh candidate,
            out double minimumIou,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Silhouette))
            {
#endif

            if (!IsValidSilhouetteMesh(source) || !IsValidSilhouetteMesh(candidate))
            {
                minimumIou = 1.0;
                return Fail("source/candidate does not meet readable single-submesh silhouette requirements", out error);
            }
            MeshCpuData sourceData = CaptureMeshCpuData(source);
            MeshCpuData candidateData = CaptureMeshCpuData(candidate);
            return TryCompareOrthographicSilhouettesData(
                sourceData, candidateData, out minimumIou, out error, null);
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static MeshCpuData CaptureMeshCpuData(Mesh mesh)
        {
            return CaptureMeshCpuData(mesh, false);
        }

        private static MeshCpuData CaptureMeshCpuData(Mesh mesh, bool includeSimplifierAttributes)
        {
            MeshCpuData data = new MeshCpuData
            {
                Vertices = mesh.vertices,
                Indices = mesh.GetTriangles(0, true),
                Bounds = mesh.bounds,
            };
            if (includeSimplifierAttributes)
            {
                data.Normals = mesh.normals;
                data.Colors = mesh.colors32;
            }
            return data;
        }

        private static void Report(Action<string, int, int> checkpoint, string stage, int completed, int total)
        {
            if (checkpoint != null)
                checkpoint(stage, completed, total);
        }

        private static bool CompareFarSearchSilhouettes(MeshCpuData source, MeshCpuData candidate,
            out double minimumIou, out string error, Action<string, int, int> checkpoint
#if UNITY_EDITOR
            , FarSourceSilhouettes cached
#endif
            )
        {
#if UNITY_EDITOR
            return cached == null
                ? TryCompareOrthographicSilhouettesData(source, candidate, out minimumIou, out error, checkpoint)
                : cached.Compare(candidate, out minimumIou, out error, checkpoint);
#else
            return TryCompareOrthographicSilhouettesData(source, candidate, out minimumIou, out error, checkpoint);
#endif
        }

        private static bool TryCompareOrthographicSilhouettesData(
            MeshCpuData source,
            MeshCpuData candidate,
            out double minimumIou,
            out string error,
            Action<string, int, int> checkpoint)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(9,"TryCompareOrthographicSilhouettesData"))
            {
#endif

            minimumIou = 1.0;
            error = null;
            if (!IsValidSilhouetteData(source) || !IsValidSilhouetteData(candidate))
                return Fail("source/candidate does not meet readable single-submesh silhouette requirements", out error);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int view = 0; view < axes.Length; view++)
            {
                bool[] sourceMask;
                bool[] candidateMask;
                string rasterError;
                if (!TryRasterizeSilhouetteData(source, axes[view], "source view " + view,
                        out sourceMask, out rasterError, checkpoint) ||
                    !TryRasterizeSilhouetteData(candidate, axes[view], "candidate view " + view,
                        out candidateMask, out rasterError, checkpoint))
                    return Fail("orthographic silhouette view " + view + ": " + rasterError, out error);
                int intersection = 0;
                int union = 0;
                for (int i = 0; i < sourceMask.Length; i++)
                {
                    if (sourceMask[i] && candidateMask[i]) intersection++;
                    if (sourceMask[i] || candidateMask[i]) union++;
                    if ((i & 255) == 255 || i + 1 == sourceMask.Length)
                        Report(checkpoint, "comparing silhouette pixels view " + view, i + 1, sourceMask.Length);
                }
                if (union == 0)
                    return Fail("orthographic silhouette view " + view + " is empty", out error);
                double iou = intersection / (double)union;
                minimumIou = Math.Min(minimumIou, iou);
                if (iou < MinimumSilhouetteIou)
                    return Fail("view " + view + " IoU=" + iou.ToString("F4", CultureInfo.InvariantCulture) +
                        " is below " + MinimumSilhouetteIou.ToString("F2", CultureInfo.InvariantCulture), out error);
            }
            return true;
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool IsValidSilhouetteMesh(Mesh mesh)
        {
            return mesh != null && mesh.isReadable && mesh.vertexCount > 0 &&
                mesh.subMeshCount == 1 && mesh.GetTopology(0) == MeshTopology.Triangles &&
                mesh.GetIndexCount(0) > 0 && mesh.GetIndexCount(0) % 3 == 0;
        }

        private static bool IsValidSilhouetteData(MeshCpuData mesh)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Vertices.Length == 0 ||
                mesh.Indices == null || mesh.Indices.Length == 0 || mesh.Indices.Length % 3 != 0)
                return false;
            for (int i = 0; i < mesh.Indices.Length; i++)
                if (mesh.Indices[i] < 0 || mesh.Indices[i] >= mesh.Vertices.Length)
                    return false;
            return true;
        }

        private static bool TryRasterizeSilhouette(Mesh mesh, Vector3 viewAxis, out bool[] mask, out string error)
        {
            if (!IsValidSilhouetteMesh(mesh))
            {
                mask = null;
                return Fail("mesh does not meet readable single-submesh silhouette requirements", out error);
            }
            return TryRasterizeSilhouetteData(CaptureMeshCpuData(mesh), viewAxis, "mesh",
                out mask, out error, null);
        }

        private static bool TryRasterizeSilhouetteData(
            MeshCpuData mesh,
            Vector3 viewAxis,
            string stage,
            out bool[] mask,
            out string error,
            Action<string, int, int> checkpoint)
        {
            mask = new bool[SilhouetteDimension * SilhouetteDimension];
            error = null;
            try
            {
                Vector3[] vertices = mesh.Vertices;
                int[] indices = mesh.Indices;
                Bounds bounds = mesh.Bounds;
                int axisX = viewAxis == Vector3.right ? 2 : 0;
                int axisY = viewAxis == Vector3.up ? 2 : 1;
                if (viewAxis == Vector3.right) axisY = 1;
                if (viewAxis == Vector3.forward) axisY = 1;
                float extentX = Mathf.Max(Component(bounds.extents, axisX), 0.0001f);
                float extentY = Mathf.Max(Component(bounds.extents, axisY), 0.0001f);
                float centerX = Component(bounds.center, axisX);
                float centerY = Component(bounds.center, axisY);
                string rasterStage = "rasterizing " + stage;
                long work = 0;
                Report(checkpoint, rasterStage, 0, (int)SilhouetteRasterWorkLimit);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = Project(vertices[indices[i]], axisX, axisY, centerX, centerY, extentX, extentY);
                    Vector3 b = Project(vertices[indices[i + 1]], axisX, axisY, centerX, centerY, extentX, extentY);
                    Vector3 c = Project(vertices[indices[i + 2]], axisX, axisY, centerX, centerY, extentX, extentY);
                    int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), 0, SilhouetteDimension - 1);
                    int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))), 0, SilhouetteDimension - 1);
                    int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), 0, SilhouetteDimension - 1);
                    int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))), 0, SilhouetteDimension - 1);
                    long area = (long)(maxX - minX + 1) * (maxY - minY + 1);
                    work += area;
                    if (work > SilhouetteRasterWorkLimit)
                        return Fail("bounded raster work limit exceeded", out error);
                    float area2 = Edge(a.x, a.y, b.x, b.y, c.x, c.y);
                    if (Mathf.Abs(area2) >= 0.000001f)
                    {
                        for (int y = minY; y <= maxY; y++)
                        {
                            float py = y + 0.5f;
                            for (int x = minX; x <= maxX; x++)
                            {
                                float px = x + 0.5f;
                                float w0 = Edge(b.x, b.y, c.x, c.y, px, py);
                                float w1 = Edge(c.x, c.y, a.x, a.y, px, py);
                                float w2 = Edge(a.x, a.y, b.x, b.y, px, py);
                                if (area2 < 0f ? w0 <= 0f && w1 <= 0f && w2 <= 0f : w0 >= 0f && w1 >= 0f && w2 >= 0f)
                                    mask[y * SilhouetteDimension + x] = true;
                            }
                        }
                    }
                    // `work` is the real cumulative bounded raster workload;
                    // the fixed denominator is the existing safety ceiling.
                    Report(checkpoint, rasterStage, (int)work, (int)SilhouetteRasterWorkLimit);
                }
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                return Fail("mesh projection failed: " + exception.Message, out error);
            }
        }

        private static Vector3 Project(Vector3 value, int axisX, int axisY, float centerX, float centerY, float extentX, float extentY)
        {
            float x = (Component(value, axisX) - centerX) / extentX;
            float y = (Component(value, axisY) - centerY) / extentY;
            return new Vector3((x * 0.5f + 0.5f) * (SilhouetteDimension - 1),
                (y * 0.5f + 0.5f) * (SilhouetteDimension - 1), 0f);
        }

        private static float Component(Vector3 value, int axis)
        {
            return axis == 0 ? value.x : axis == 1 ? value.y : value.z;
        }

        private static float Edge(float ax, float ay, float bx, float by, float px, float py)
        {
            return (px - ax) * (by - ay) - (py - ay) * (bx - ax);
        }

        private static bool BoundsApproximately(Bounds a, Bounds b)
        {
            return (a.center - b.center).sqrMagnitude <= 0.00000001f &&
                (a.size - b.size).sqrMagnitude <= 0.00000001f;
        }

        private static ulong ComputeMeshHash(Mesh mesh)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.MeshHash))
            {
#endif

            return ComputeMeshHashStreams(mesh.vertices, mesh.normals, mesh.colors32, mesh.GetTriangles(0, true));
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static ulong ComputeMeshHashStreams(Vector3[] vertices, Vector3[] normals, Color32[] colors, int[] indices)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(0,"ComputeMeshHashStreams"))
            {
#endif

            ulong hash = HashBytes(Encoding.UTF8.GetBytes("PRV2RuntimeCookerMesh.v1"));
            HashInt(ref hash, vertices.Length);
            HashInt(ref hash, indices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                HashMeshFloat(ref hash, vertices[i].x); HashMeshFloat(ref hash, vertices[i].y); HashMeshFloat(ref hash, vertices[i].z);
                if (normals.Length == vertices.Length)
                {
                    HashMeshFloat(ref hash, normals[i].x); HashMeshFloat(ref hash, normals[i].y); HashMeshFloat(ref hash, normals[i].z);
                }
                if (colors.Length == vertices.Length)
                {
                    HashByte(ref hash, colors[i].r); HashByte(ref hash, colors[i].g);
                    HashByte(ref hash, colors[i].b); HashByte(ref hash, colors[i].a);
                }
            }
            for (int i = 0; i < indices.Length; i++) HashInt(ref hash, indices[i]);
            return hash == 0 ? 1UL : hash;
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryCreateFarSharedContext(
            string blockName,
            Mesh source,
            Material[] materials,
            int[] textureKeys,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            DaggerfallMesh daggerfallMesh,
            Mesh baseProxy,
            float[] targetRatios,
            ulong inputMeshHash,
            out FarSharedContext context,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.Identity))
            {
#endif

            return TryCreateFarSharedContextCore(blockName, source, materials, textureKeys, archiveCount,
                archiveCapOnly, genericWindowEmissionSlotMask, daggerfallMesh, baseProxy, targetRatios,
                inputMeshHash, out context, out error, null);
        
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool TryCreateFarSharedContextCore(
            string blockName,
            Mesh source,
            Material[] materials,
            int[] textureKeys,
            int archiveCount,
            bool archiveCapOnly,
            ulong genericWindowEmissionSlotMask,
            DaggerfallMesh daggerfallMesh,
            Mesh baseProxy,
            float[] targetRatios,
            ulong inputMeshHash,
            out FarSharedContext context,
            out string error, FarPreparationContext prepared)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(1,"TryCreateFarSharedContextCore"))
            {
#endif

            context = null;
            error = null;
            if (string.IsNullOrEmpty(blockName) || source == null || baseProxy == null ||
                materials == null || textureKeys == null || materials.Length != textureKeys.Length ||
                daggerfallMesh == null || targetRatios == null || targetRatios.Length == 0)
                return Fail("FAR shared-resource identity inputs are incomplete", out error);

            try
            {
                Vector3[] vertices = prepared != null && prepared.Proxy == baseProxy ? prepared.ProxyVertices : baseProxy.vertices;
                Vector3[] normals = prepared != null && prepared.Proxy == baseProxy ? prepared.ProxyNormals : baseProxy.normals;
                int[] indices = prepared != null && prepared.Proxy == baseProxy ? prepared.ProxyIndices : baseProxy.GetTriangles(0, true);
                Color32[] colors = baseProxy.colors32;
                if (baseProxy.subMeshCount != 1 || vertices == null || vertices.Length == 0 ||
                    normals == null || normals.Length != vertices.Length || colors == null ||
                    colors.Length != vertices.Length || indices == null || indices.Length == 0 ||
                    indices.Length % 3 != 0)
                    return Fail("FAR shared-resource input proxy has invalid single-submesh geometry or color streams", out error);

                string inputGeometryFingerprint = prepared != null && prepared.Proxy == baseProxy ? prepared.InputGeometry : null;
                if (inputGeometryFingerprint == null)
                    inputGeometryFingerprint = PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(
                        vertices, normals, indices, baseProxy.bounds, null, baseProxy.subMeshCount);
                string inputColorFingerprint = PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(colors);
                if (string.IsNullOrEmpty(inputGeometryFingerprint) || string.IsNullOrEmpty(inputColorFingerprint))
                    return Fail("FAR shared-resource input fingerprints could not be computed", out error);

                // The geometry key is intentionally independent of climate-resolved archive,
                // material, and texture identities. Exact source identity remains below for
                // condition mappings; this key only describes the RMB and proxy geometry that
                // the bounded simplifier actually consumes.
                string geometryDependency = archiveCapOnly + "/" + genericWindowEmissionSlotMask.ToString("X16", CultureInfo.InvariantCulture);
                string geometrySourceFingerprint = prepared != null && prepared.Proxy == baseProxy &&
                    prepared.GeometrySourceDependency == geometryDependency ? prepared.GeometrySource : null;
                if (geometrySourceFingerprint == null) geometrySourceFingerprint = ComputeFarFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write("PRV2.FAR.GeometrySource.v3");
                    writer.Write(blockName.ToUpperInvariant());
                    writer.Write(inputGeometryFingerprint);
                    // The search consumes the original source bounds, and exact
                    // material-merge eligibility consumes its submesh layout.
                    // Neither invariant may be inferred from the proxy alone.
                    WriteVector3(writer, source.bounds.center);
                    WriteVector3(writer, source.bounds.size);
                    writer.Write(source.vertexCount);
                    writer.Write(source.subMeshCount);
                    writer.Write(archiveCapOnly);
                    writer.Write(genericWindowEmissionSlotMask);
                    for (int i = 0; i < source.subMeshCount; i++)
                    {
                        writer.Write((int)source.GetTopology(i));
                        writer.Write((long)source.GetIndexCount(i));
                    }
                });

                if (prepared != null && prepared.Proxy == baseProxy)
                {
                    prepared.InputGeometry = inputGeometryFingerprint;
                    prepared.GeometrySource = geometrySourceFingerprint;
                    prepared.GeometrySourceDependency = geometryDependency;
                }

                string sourceFingerprint = ComputeFarFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write("PRV2.FAR.Source.v1");
                    writer.Write(blockName.ToUpperInvariant());
                    writer.Write(inputGeometryFingerprint);
                    WriteVector3(writer, source.bounds.center);
                    WriteVector3(writer, source.bounds.size);
                    writer.Write(source.vertexCount);
                    writer.Write(source.subMeshCount);
                    writer.Write(archiveCount);
                    writer.Write(archiveCapOnly);
                    writer.Write(genericWindowEmissionSlotMask);
                    writer.Write(textureKeys.Length);
                    for (int i = 0; i < textureKeys.Length; i++)
                        writer.Write(textureKeys[i]);
                    writer.Write(materials.Length);
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material material = materials[i];
                        writer.Write(material == null ? string.Empty : material.name ?? string.Empty);
                        writer.Write(material == null || material.shader == null
                            ? string.Empty
                            : material.shader.name ?? string.Empty);
                    }
                    for (int i = 0; i < source.subMeshCount; i++)
                    {
                        writer.Write((int)source.GetTopology(i));
                        writer.Write((long)source.GetIndexCount(i));
                    }
                });

                string policyFingerprint = ComputeFarFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write("PRV2.FAR.Policy.SharedGeometry.v1");
                    writer.Write(FarSimplifierSemantic);
                    writer.Write(FarTargetRatioSearchSemantic);
                    writer.Write(FarEdgeScaleSearchSemantic);
                    writer.Write(MaximumFarSimplifierInputTriangles);
                    writer.Write(MaximumFarSimplifierIterations);
                    writer.Write(MaximumFarSimplifierAttempts);
                    writer.Write(MaximumFarAlternateEdgeCandidates);
                    writer.Write(MaximumExactGeometryFarTriangles);
                    writer.Write(MaximumFarTextureArchives);
                    writer.Write(MinimumSilhouetteIou);
                    writer.Write(archiveCount > 8);
                    writer.Write(targetRatios.Length);
                    for (int i = 0; i < targetRatios.Length; i++)
                        writer.Write(targetRatios[i]);
                    writer.Write(FarEdgeScaleDenominators.Length);
                    for (int i = 0; i < FarEdgeScaleDenominators.Length; i++)
                        writer.Write(FarEdgeScaleDenominators[i]);
                });
                if (string.IsNullOrEmpty(geometrySourceFingerprint) ||
                    string.IsNullOrEmpty(sourceFingerprint) || string.IsNullOrEmpty(policyFingerprint))
                    return Fail("FAR shared-resource geometry source, exact source, or policy fingerprint could not be computed", out error);

                string geometryIdentity = ComputeFarFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write("PRV2.FAR.GeometryIdentity.v2");
                    writer.Write(geometrySourceFingerprint);
                    writer.Write(policyFingerprint);
                });
                int climate = (int)daggerfallMesh.Climate;
                int season = (int)daggerfallMesh.Season;
                int windowStyle = (int)daggerfallMesh.WindowStyle;
                if (!IsSha256Fingerprint(geometryIdentity) || inputMeshHash == 0 ||
                    climate < 0 || climate >= 4 || season < 0 || season >= 3 ||
                    windowStyle < 0 || windowStyle >= 5)
                    return Fail("FAR shared-resource geometry or exact condition identity is outside its supported bounds", out error);
                ulong sourceKeyA = ComputeFarSourceKeyHash(source);
                ulong sourceKeyB = ComputeFarSourceKeyAux(
                    textureKeys, archiveCount, archiveCapOnly,
                    genericWindowEmissionSlotMask, climate, season, windowStyle);

                string mappingId = ComputeFarFingerprint(delegate(BinaryWriter writer)
                {
                    writer.Write("PRV2.FAR.ConditionMapping.v1");
                    writer.Write(geometryIdentity);
                    writer.Write(sourceFingerprint);
                    writer.Write(policyFingerprint);
                    writer.Write(climate);
                    writer.Write(season);
                    writer.Write(windowStyle);
                    writer.Write(inputColorFingerprint);
                    writer.Write(inputMeshHash);
                });
                context = new FarSharedContext
                {
                    GeometryIdentity = geometryIdentity,
                    GeometrySourceFingerprint = geometrySourceFingerprint,
                    SourceFingerprint = sourceFingerprint,
                    PolicyFingerprint = policyFingerprint,
                    InputGeometryFingerprint = inputGeometryFingerprint,
                    InputColorFingerprint = inputColorFingerprint,
                    MappingId = mappingId,
                    Climate = climate,
                    Season = season,
                    WindowStyle = windowStyle,
                    InputMeshHash = inputMeshHash,
                    SourceKeyA = sourceKeyA,
                    SourceKeyB = sourceKeyB,
                };
                return true;
            }
            catch (Exception exception)
            {
                return Fail("FAR shared-resource identity failed: " + exception.GetType().Name + ": " + exception.Message, out error);
            }
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryReadFarSharedCandidate(
            FarSharedContext context,
            Mesh baseProxy,
            bool allowGeometryReuse,
            out FarRecord record,
            out Mesh candidate,
            out PortableRuntimeV2FarSharedGeometryPayload geometry,
            out string geometryPayloadId,
            out bool exactMappingHit,
            out string error)
        {
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            using (PortableRuntimeV2FpsBottleneckDiagnostics.Enter(PortableRuntimeV2FpsStage.SharedRead))
            {
#endif

#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(3,"TryReadFarSharedCandidate"))
            {
#endif

            record = null;
            candidate = null;
            geometry = null;
            geometryPayloadId = null;
            exactMappingHit = false;
            error = null;
            if (context == null || baseProxy == null)
                return Fail("FAR shared-resource read has no exact input context", out error);

            string root = context.CacheRoot ?? PocCache.FarSharedRoot;
            PortableRuntimeV2FarPackStore.ConditionMapping mapping;
            string mappingError;
            bool hasMapping = PortableRuntimeV2FarPackStore.TryReadMapping(
                root,
                context.MappingId,
                context.SourceFingerprint,
                context.PolicyFingerprint,
                context.InputColorFingerprint,
                context.Climate,
                context.Season,
                context.WindowStyle,
                context.InputMeshHash,
                out mapping,
                out mappingError);

            if (hasMapping && mapping != null)
            {
                string geometryError;
                if (TryReadFarSharedGeometryPayload(
                        root, mapping.GeometryPayloadId, context, baseProxy.vertexCount,
                        out geometry, out geometryError))
                {
                    byte[] colorBytes;
                    bool colorHit;
                    string colorError;
                    Color32[] colors = null;
                    if (PortableRuntimeV2FarPackStore.TryReadPayload(
                            root, mapping.ColorPayloadId,
                            PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                            out colorBytes, out colorHit, out colorError) && colorHit &&
                        PortableRuntimeV2FarSharedResourceCodec.TryDeserializeColors(
                            colorBytes, geometry.VertexCount, out colors, out colorError))
                    {
                        candidate = PortableRuntimeV2FarSharedResourceCodec.CreateMesh(
                            geometry, colors, "FarShared_" + context.GeometryIdentity.Substring(0, 12));
                        if (ComputeMeshHash(candidate) == mapping.CandidateMeshHash)
                        {
                            record = CaptureFarRecord(
                                candidate, context.InputMeshHash, geometry.EdgeCollapses,
                                geometry.BoundaryEdgeCollapses, geometry.TargetTriangles,
                                geometry.TargetTriangleOverrun, geometry.EdgeScaleDenominator,
                                geometry.TargetTriangleRatio);
                            record.ColorSourceIndices = geometry.ColorSourceIndices;
                            geometryPayloadId = mapping.GeometryPayloadId;
                            exactMappingHit = true;
                            return true;
                        }
                        Destroy(candidate);
                        candidate = null;
                        geometryError = "exact FAR condition colors do not reproduce the indexed candidate mesh hash";
                    }
                    else if (string.IsNullOrEmpty(colorError))
                    {
                        colorError = "exact FAR condition color payload is missing";
                    }
                    error = colorError ?? geometryError;
                    geometryPayloadId = mapping.GeometryPayloadId;
                }
                else
                {
                    error = geometryError;
                    geometryPayloadId = mapping.GeometryPayloadId;
                }
            }
            else if (!string.IsNullOrEmpty(mappingError))
            {
                error = mappingError;
            }

            if (!allowGeometryReuse)
                return false;

            if (string.IsNullOrEmpty(geometryPayloadId))
            {
                string referenceError;
                if (!PortableRuntimeV2FarPackStore.TryReadGeometryReference(
                        root, context.GeometryIdentity, context.GeometrySourceFingerprint,
                        context.PolicyFingerprint, out geometryPayloadId, out referenceError))
                {
                    if (string.IsNullOrEmpty(error)) error = referenceError;
                    return false;
                }
            }

            string sharedGeometryError;
            if (!TryReadFarSharedGeometryPayload(
                    root, geometryPayloadId, context, baseProxy.vertexCount,
                    out geometry, out sharedGeometryError))
            {
                if (string.IsNullOrEmpty(error)) error = sharedGeometryError;
                return false;
            }

            Color32[] recolored;
            if (!PortableRuntimeV2FarSharedResourceCodec.TryRecolor(
                    geometry, baseProxy.colors32, out recolored, out sharedGeometryError))
            {
                error = sharedGeometryError;
                return false;
            }

            candidate = PortableRuntimeV2FarSharedResourceCodec.CreateMesh(
                geometry, recolored, "FarShared_" + context.GeometryIdentity.Substring(0, 12));
            record = CaptureFarRecord(
                candidate, context.InputMeshHash, geometry.EdgeCollapses,
                geometry.BoundaryEdgeCollapses, geometry.TargetTriangles,
                geometry.TargetTriangleOverrun, geometry.EdgeScaleDenominator,
                geometry.TargetTriangleRatio);
            record.ColorSourceIndices = geometry.ColorSourceIndices;
            error = null;
            return true;
        
#if UNITY_EDITOR
            }
#endif

#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            }
#endif
}

        private static bool TryReadFarSharedGeometryPayload(
            string root,
            string payloadId,
            FarSharedContext context,
            int expectedSourceColorCount,
            out PortableRuntimeV2FarSharedGeometryPayload geometry,
            out string error)
        {
            geometry = null;
            byte[] bytes;
            bool cacheHit;
            if (!PortableRuntimeV2FarPackStore.TryReadPayload(
                    root, payloadId,
                    PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                    out bytes, out cacheHit, out error) || !cacheHit)
            {
                if (string.IsNullOrEmpty(error)) error = "shared FAR geometry payload is missing";
                return false;
            }
            return PortableRuntimeV2FarSharedResourceCodec.TryDeserializeGeometry(
                bytes,
                context.GeometryIdentity,
                context.GeometrySourceFingerprint,
                context.PolicyFingerprint,
                context.InputGeometryFingerprint,
                expectedSourceColorCount,
                out geometry,
                out error);
        }

        private static PortableRuntimeV2FarSharedGeometryPayload CreateFarSharedGeometryPayload(
            FarSharedContext context,
            FarRecord record,
            int[] colorSourceIndices,
            int sourceColorCount)
        {
            if (context == null || record == null || colorSourceIndices == null)
                return null;
            PortableRuntimeV2FarSharedGeometryPayload geometry = new PortableRuntimeV2FarSharedGeometryPayload
            {
                GeometryIdentity = context.GeometryIdentity,
                GeometrySourceFingerprint = context.GeometrySourceFingerprint,
                PolicyFingerprint = context.PolicyFingerprint,
                InputGeometryFingerprint = context.InputGeometryFingerprint,
                SourceColorCount = sourceColorCount,
                VertexCount = record.VertexCount,
                TriangleCount = record.TriangleCount,
                EdgeCollapses = record.EdgeCollapses,
                BoundaryEdgeCollapses = record.BoundaryEdgeCollapses,
                TargetTriangles = record.TargetTriangles,
                TargetTriangleOverrun = record.TargetTriangleOverrun,
                TargetTriangleRatio = record.TargetTriangleRatio,
                EdgeScaleDenominator = record.EdgeScaleDenominator,
                Vertices = record.Vertices,
                Normals = record.Normals,
                ColorSourceIndices = colorSourceIndices,
                Indices = record.Indices,
                Bounds = record.Bounds,
            };
            geometry.CandidateGeometryFingerprint =
                PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(
                    geometry.Vertices, geometry.Normals, geometry.Indices,
                    geometry.Bounds, geometry.ColorSourceIndices, 1);
            return geometry;
        }

        private static bool TryPersistFarSharedCandidate(
            FarSharedContext context,
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Mesh candidate,
            out bool geometryPayloadReused,
            out bool colorPayloadReused,
            out long bytesWritten,
            out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(4,"TryPersistFarSharedCandidate"))
            {
#endif

            geometryPayloadReused = false;
            colorPayloadReused = false;
            bytesWritten = 0;
            error = null;
            if (context == null || geometry == null || candidate == null)
                return Fail("FAR shared-resource write is missing its validated geometry or candidate", out error);

            byte[] colorBytes;
            if (!PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(
                    candidate.colors32, out colorBytes, out error))
                return false;

            context.Trace?.Mark(ConditionBoundary.PayloadStarted);
            string root = context.CacheRoot ?? PocCache.FarSharedRoot;
            string geometryPayloadId = null;
            long payloadBytes;
            string existingGeometryPayloadId;
            string referenceError;
            if (PortableRuntimeV2FarPackStore.TryReadGeometryReference(
                    root, context.GeometryIdentity, context.GeometrySourceFingerprint,
                    context.PolicyFingerprint, out existingGeometryPayloadId, out referenceError))
            {
                PortableRuntimeV2FarSharedGeometryPayload existingGeometry;
                string existingGeometryError;
                bool readableGeometry = TryReadFarSharedGeometryPayload(
                        root, existingGeometryPayloadId, context, geometry.SourceColorCount,
                        out existingGeometry, out existingGeometryError);
                if (readableGeometry && !string.Equals(existingGeometry.CandidateGeometryFingerprint,
                        geometry.CandidateGeometryFingerprint, StringComparison.Ordinal))
                    return Fail("a validated FAR geometry identity already points to a different geometry payload; the new candidate was not published", out error);
                geometryPayloadId = existingGeometryPayloadId;
                geometryPayloadReused = true;
                payloadBytes = 0;
                if (!readableGeometry)
                {
                    // Explicit Prepare may append a deterministic repair of a
                    // damaged record, but must never repoint an immutable
                    // identity to different content. Runtime reads never enter
                    // this publication method; damaged bytes remain untouched.
                    byte[] repairBytes;
                    if (!PortableRuntimeV2FarSharedResourceCodec.TrySerializeGeometry(
                            geometry, out repairBytes, out error))
                        return false;
                    if (!string.Equals(existingGeometryPayloadId,
                            PortableRuntimeV2FarPackStore.ComputePayloadId(
                                PortableRuntimeV2FarPackStore.GeometryPayloadKind, repairBytes),
                            StringComparison.Ordinal))
                        return Fail("unreadable FAR geometry could not be reproduced with its original content identity; the new candidate was not published", out error);
                    if (!PortableRuntimeV2FarPackStore.TryWritePayload(
                            root, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                            repairBytes, PocCache.CheckFarPackWriteBudget,
                            out geometryPayloadId, out geometryPayloadReused, out payloadBytes, out error))
                        return false;
                    bytesWritten += payloadBytes;
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(referenceError))
                    return Fail("FAR geometry reference could not be checked before append: " + referenceError, out error);
                // A color-only condition does not need another full geometry
                // serialization and transient copy. Existing geometry was
                // strictly read and fingerprint-validated in the branch above.
                byte[] geometryBytes;
                if (!PortableRuntimeV2FarSharedResourceCodec.TrySerializeGeometry(
                        geometry, out geometryBytes, out error))
                    return false;
                if (!PortableRuntimeV2FarPackStore.TryWritePayload(
                        root, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                        geometryBytes, PocCache.CheckFarPackWriteBudget,
                        out geometryPayloadId, out geometryPayloadReused, out payloadBytes, out error))
                    return false;
                bytesWritten += payloadBytes;
            }

            long indexBytes;
            if (!PortableRuntimeV2FarPackStore.TryWriteGeometryReference(
                    root, context.GeometryIdentity, geometryPayloadId,
                    context.GeometrySourceFingerprint, context.PolicyFingerprint,
                    PocCache.CheckFarPackWriteBudget, out indexBytes, out error))
                return false;
            bytesWritten += indexBytes;

            string colorPayloadId;
            if (!PortableRuntimeV2FarPackStore.TryWritePayload(
                    root, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                    colorBytes, PocCache.CheckFarPackWriteBudget,
                    out colorPayloadId, out colorPayloadReused, out payloadBytes, out error))
                return false;
            bytesWritten += payloadBytes;

            context.Trace?.Mark(ConditionBoundary.PayloadDone);
            if (!PortableRuntimeV2FarPackStore.TryWriteMapping(
                    root, context.MappingId, geometryPayloadId, colorPayloadId,
                    context.SourceFingerprint, context.PolicyFingerprint,
                    context.InputColorFingerprint, context.Climate, context.Season,
                    context.WindowStyle, context.InputMeshHash, ComputeMeshHash(candidate),
                    PocCache.CheckFarPackWriteBudget, out indexBytes, out error))
                return false;
            bytesWritten += indexBytes;
            return true;
        
#if UNITY_EDITOR
            }
#endif
}

        private static string ComputeFarFingerprint(Action<BinaryWriter> writeData)
        {
            try
            {
                using (MemoryStream stream = new MemoryStream())
                using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
                {
                    writeData(writer);
                    writer.Flush();
                    return PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(stream.ToArray());
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool IsSha256Fingerprint(string value)
        {
            if (value == null || value.Length != 64)
                return false;
            for (int i = 0; i < value.Length; i++)
                if (!Uri.IsHexDigit(value[i]))
                    return false;
            return true;
        }

        private static ulong HashParts(params string[] parts)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < parts.Length; i++)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(parts[i] ?? string.Empty);
                for (int j = 0; j < bytes.Length; j++) HashByte(ref hash, bytes[j]);
                HashByte(ref hash, 0xff);
            }
            return hash == 0 ? 1UL : hash;
        }

        private static ulong HashBytes(byte[] bytes)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < bytes.Length; i++) HashByte(ref hash, bytes[i]);
            return hash;
        }

        private static void HashByte(ref ulong hash, byte value)
        {
            hash ^= value;
            hash *= 1099511628211UL;
        }

        private static void HashInt(ref ulong hash, int value)
        {
            HashByte(ref hash, (byte)value); HashByte(ref hash, (byte)(value >> 8));
            HashByte(ref hash, (byte)(value >> 16)); HashByte(ref hash, (byte)(value >> 24));
        }

        private static void HashFloat(ref ulong hash, float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            for (int i = 0; i < bytes.Length; i++) HashByte(ref hash, bytes[i]);
        }

        private static RunMetrics BeginMetrics(string job, string target, string cacheScope = null)
        {
            return new RunMetrics
            {
                Job = job,
                Target = target,
                CacheScope = cacheScope,
                Outcome = "running",
                AllocatedBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                ReservedBefore = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong(),
                MonoBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(),
                CacheBytesBefore = PocCache.TotalBytes(),
                Detail = string.Empty,
                ElapsedMilliseconds = Stopwatch.GetTimestamp(),
                DurableStart = owner == null ? 0 : owner.durableCheckpointCalls,
                DurableTicksStart = owner == null ? 0 : owner.durableCheckpointTicks,
                ResumeStart = owner == null ? 0 : owner.resumeWriteCalls,
                ResumeTicksStart = owner == null ? 0 : owner.resumeWriteTicks,
                JournalStart = owner == null ? 0 : owner.journalWriteCalls,
                JournalTicksStart = owner == null ? 0 : owner.journalWriteTicks,
                SetClimateStart = owner == null ? 0 : owner.setClimateCalls,
                SetClimateTicksStart = owner == null ? 0 : owner.setClimateTicks,
                ValidateStart = owner == null ? 0 : owner.validateSourceCalls,
                ValidateTicksStart = owner == null ? 0 : owner.validateSourceTicks,
                ClimateResolveStart = DaggerfallMesh.ClimateResolveTicks,
                ClimateApplyStart = DaggerfallMesh.ClimateApplyTicks,
                MaterialHitStart = MaterialReader.MaterialCacheHits,
                MaterialMissStart = MaterialReader.MaterialCacheMisses,
                MemorySampleStart = owner == null ? 0 : owner.mainMemorySampleCalls,
                MemorySampleTicksStart = owner == null ? 0 : owner.mainMemorySampleTicks,
                WorkerWaitStart = owner == null ? 0 : owner.workerWaitFrames,
                WorkerWaitTicksStart = owner == null ? 0 : owner.workerWaitTicks,
                YieldStart = owner == null ? 0 : owner.checkpointYieldCount,
                YieldWaitStart = owner == null ? 0 : owner.checkpointYieldWaitTicks,
            };
        }

        private static void AppendDetail(RunMetrics metrics, string detail)
        {
            if (metrics == null || string.IsNullOrEmpty(detail)) return;
            if (metrics.Detail.Length > 6000) return;
            if (metrics.Detail.Length != 0) metrics.Detail += " | ";
            metrics.Detail += detail;
            if (owner != null && ReferenceEquals(owner.activeMetrics, metrics))
                owner.latestDetail = metrics.Detail;
        }

        private static void UpdateFarProgressStatus(RunMetrics metrics)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(8,"UpdateFarProgressStatus"))
            {
#endif

            if (metrics == null || owner == null || !ReferenceEquals(owner.activeMetrics, metrics))
                return;
            string status = "FAR mappings=" + metrics.FarMappingsProcessed.ToString(CultureInfo.InvariantCulture) +
                " new/reused=" + metrics.FarMappingsCreated.ToString(CultureInfo.InvariantCulture) +
                "/" + metrics.FarMappingsReused.ToString(CultureInfo.InvariantCulture) +
                " geometry payloads generated/reused=" + metrics.FarGeometryPayloadsGenerated.ToString(CultureInfo.InvariantCulture) +
                "/" + metrics.FarGeometryPayloadsReused.ToString(CultureInfo.InvariantCulture) +
                " colors generated/reused=" + metrics.FarColorPayloadsGenerated.ToString(CultureInfo.InvariantCulture) +
                "/" + metrics.FarColorPayloadsReused.ToString(CultureInfo.InvariantCulture) +
                " cache hit/miss/failure=" + metrics.FarCacheHits.ToString(CultureInfo.InvariantCulture) +
                "/" + metrics.FarCacheMisses.ToString(CultureInfo.InvariantCulture) +
                "/" + metrics.FarCacheFailures.ToString(CultureInfo.InvariantCulture) +
                " pack bytes written=" + metrics.FarPackedBytes.ToString(CultureInfo.InvariantCulture) +
                " bytes saved estimate=" + metrics.FarBytesSavedEstimate.ToString(CultureInfo.InvariantCulture);
            lock (owner.statusGate)
                owner.currentCacheStatus = status;
        
#if UNITY_EDITOR
            }
#endif
}

        private void FailJob(RunMetrics metrics, string outcome, string detail)
        {
            lock (statusGate)
            {
                // Count the failing current item for the UI, but leave the
                // checkpoint index unchanged so a later Prepare retries it.
                if (completedItems < totalItems && failedItems == 0)
                    failedItems++;
            }
            metrics.Outcome = outcome;
            AppendDetail(metrics, detail);
            latestStatus = metrics.Job + " fallback: " + detail;
        }

        private void FinishMetrics(RunMetrics metrics)
        {
            if (metrics == null) return;
            EndMeasuredStage();
            FlushMeasuredStages(metrics);
            long started = metrics.ElapsedMilliseconds;
            metrics.ElapsedMilliseconds = (long)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            metrics.AllocatedAfter = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            metrics.ReservedAfter = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            metrics.MonoAfter = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            metrics.CacheBytesAfter = PocCache.TotalBytes();
            if (owner != null)
            {
                lock (owner.statusGate)
                    owner.lastCacheBytes = metrics.CacheBytesAfter;
            }
            latestDetail = metrics.StageDetails.Count == 0
                ? metrics.Detail
                : metrics.Detail + "\n" + string.Join("\n", metrics.StageDetails.ToArray());
            currentCacheStatus = "persisted cache=" + metrics.CacheBytesAfter.ToString(CultureInfo.InvariantCulture) + " bytes";
            if (metrics.Outcome == "running")
            {
                metrics.Outcome = "terminated-without-result";
                latestStatus = "job ended without a validated result";
            }
            if (owner != null && metrics.Job == "far" && activeOperation == JobOperation.Prepare &&
                string.IsNullOrEmpty(metrics.CacheScope) && metrics.Outcome != null &&
                metrics.Outcome.StartsWith("completed", StringComparison.Ordinal))
            {
                string fingerprint;
                string dependencyError;
                if (PortableRuntimeV2PreparationDependency.TryComputeFileSetFingerprint(
                        PocCache.FarSharedRoot, out fingerprint, out dependencyError) &&
                    PortableRuntimeV2PreparationDependency.TryRecordFar(
                        PocCache.Root, fingerprint, out dependencyError))
                    AppendDetail(metrics, "FAR dependency recorded: generation=" + fingerprint);
                else
                    AppendDetail(metrics, "FAR dependency record failed: " + dependencyError);
            }
#if UNITY_EDITOR
            editorPhase124Finished?.Invoke(metrics);
#endif
            PocCache.WriteSummary(metrics);
            Debug.Log("[PRV2 COOKER POC] job=" + metrics.Job + " outcome=" + metrics.Outcome +
                " elapsedMs=" + metrics.ElapsedMilliseconds +
                " allocatedDelta=" + (metrics.AllocatedAfter - metrics.AllocatedBefore) +
                " reservedDelta=" + (metrics.ReservedAfter - metrics.ReservedBefore) +
                " monoDelta=" + (metrics.MonoAfter - metrics.MonoBefore) +
                " outputBytes=" + metrics.OutputBytes + " cacheBytes=" + metrics.CacheBytesAfter +
                " workerCpuMs=" + workerActiveMilliseconds +
                " cacheScope=" + (string.IsNullOrEmpty(metrics.CacheScope) ? "default" : metrics.CacheScope) +
                " detail=" + metrics.Detail +
                " stageDetails=" + string.Join(" || ", metrics.StageDetails.ToArray()));
        }

        private static long EstimateArrayBytes(List<SliceRecord> slices)
        {
            long total = 0;
            for (int i = 0; i < slices.Count; i++)
                for (int mip = 0; mip < slices[i].Mips.Length; mip++)
                    total += (long)slices[i].Mips[mip].Length * 4;
            return total;
        }

        private static long EstimateMeshPayloadBytes(Mesh mesh)
        {
            return (long)mesh.vertexCount * (12 + 12 + 4) + (long)mesh.GetIndexCount(0) * 4;
        }

        private static string IdentityText(PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry)
        {
            return entry.TextureArchive.ToString(CultureInfo.InvariantCulture) + "/" +
                entry.TextureRecord.ToString(CultureInfo.InvariantCulture) + "/" +
                entry.Frame.ToString(CultureInfo.InvariantCulture) + "#" +
                entry.EffectiveVariantHash.ToString("X16", CultureInfo.InvariantCulture);
        }

        private static int CompareTargets(
            PortableRuntimeV2StockCombinedModelsTierTarget a,
            PortableRuntimeV2StockCombinedModelsTierTarget b)
        {
            string left = a == null ? string.Empty : a.name;
            string right = b == null ? string.Empty : b.name;
            int compare = StringComparer.Ordinal.Compare(left, right);
            return compare != 0 ? compare : (a == null ? 0 : a.GetInstanceID()).CompareTo(b == null ? 0 : b.GetInstanceID());
        }

        private static string MakeSafeBlockKey(string blockName)
        {
            if (string.IsNullOrEmpty(blockName)) return "unknown";
            StringBuilder result = new StringBuilder(Math.Min(48, blockName.Length));
            for (int i = 0; i < blockName.Length && result.Length < 48; i++)
            {
                char ch = blockName[i];
                result.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
            }
            return result.Length == 0 ? "unknown" : result.ToString();
        }

#if UNITY_EDITOR
        public static bool RunLocalContractChecksAtConfiguredStorageRoot(string storageRoot, out string detail)
        {
            detail = null;
            if (string.IsNullOrWhiteSpace(storageRoot))
                return Fail("configured storage-contract root is empty", out detail);

            string previousRoot = PocCache.ExchangeEditorRootForContractTesting(null);
            string previousStorageRoot = PortableRuntimeV2DeviceOptimizationSettings.ExchangeEditorStorageRootForContractTesting(
                Path.GetFullPath(storageRoot));
            try
            {
                bool succeeded = RunLocalContractChecks(out detail);
                string configuredCacheRoot = Path.Combine(
                    PortableRuntimeV2DeviceOptimizationSettings.CacheRoot, "RuntimeCookerPoc", CacheVersion);
                string legacyCacheRoot = Path.Combine(
                    PortableRuntimeV2DeviceOptimizationSettings.CacheRoot, "RuntimeCookerPoc", LegacyCacheVersion);
                detail = "configuredCacheRoot=" + Path.GetFullPath(configuredCacheRoot) +
                    "; legacyCacheRoot=" + Path.GetFullPath(legacyCacheRoot) + "; " + (detail ?? string.Empty);
                return succeeded;
            }
            finally
            {
                PocCache.ExchangeEditorRootForContractTesting(previousRoot);
                PortableRuntimeV2DeviceOptimizationSettings.ExchangeEditorStorageRootForContractTesting(
                    previousStorageRoot);
            }
        }

        public static bool RunLocalContractChecks(out string detail)
        {
            List<string> passed = new List<string>();
            try
            {
                Color32[] pixels =
                {
                    new Color32(10, 20, 30, 255), new Color32(40, 50, 60, 255),
                    new Color32(70, 80, 90, 255), new Color32(100, 110, 120, 255),
                    new Color32(130, 140, 150, 255), new Color32(160, 170, 180, 255),
                    new Color32(190, 200, 210, 255), new Color32(220, 230, 240, 255),
                };
                PortableRuntimeV2StageDSourcePixels source = new PortableRuntimeV2StageDSourcePixels
                {
                    Identity = new PortableRuntimeV2StageDSourceIdentity
                    {
                        TextureArchive = 1, TextureRecord = 2, Frame = 0, EffectiveVariantHash = 3,
                    },
                    Width = 2,
                    Height = 4,
                    Pixels = pixels,
                    SourceMipPixels = new[]
                    {
                        pixels,
                        new[] { new Color32(25, 35, 45, 255), new Color32(55, 65, 75, 255) },
                        new[] { new Color32(85, 95, 105, 255) },
                    },
                    SourceFilterMode = FilterMode.Point,
                    SourceWrapModeU = TextureWrapMode.Repeat,
                    SourceWrapModeV = TextureWrapMode.Repeat,
                    SourceMipCount = 3,
                    IsSrgb = true,
                };
                Color32[][] padded;
                ulong sourceHash;
                ulong paddedHash;
                string error;
                if (!PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(
                    source, 4, 4, out padded, out sourceHash, out paddedHash, out error) ||
                    padded[0].Length != 16 || padded[0][0].r != 10 || padded[0][2].r != 10 ||
                    padded[0][1].r != 40 || padded[1].Length != 4 ||
                    padded[2].Length != 1 || paddedHash == 0)
                    return Fail("array-padding: " + error, out detail);
                SliceRecord slice = new SliceRecord
                {
                    Width = 4, Height = 4, SourceMipHash = sourceHash,
                    PaddedMipHash = paddedHash, Mips = padded,
                };
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page page =
                    new PortableRuntimeV2CombinedModelsAtlasCatalog.Page
                    {
                        ArrayWidth = 4, ArrayHeight = 4, MipCount = 3,
                    };
                SliceRecord sliceReloaded;
                if (!TryDeserializeSlice(SerializeSlice(slice), page, sourceHash, out sliceReloaded) ||
                    sliceReloaded.PaddedMipHash != paddedHash)
                    return Fail("array-slice-cache-serialization failed", out detail);
                passed.Add("array-pad/hash/serialize/roundtrip");

                string arrayCacheDetail;
                if (!RunArrayDeviceCacheHitContract(out arrayCacheDetail))
                    return Fail("array-device-cache-hit: " + arrayCacheDetail, out detail);
                passed.Add("array-catalog-batch-coverage " + arrayCacheDetail);
                passed.Add("array-device-cache-file/readback/deserialize/Texture2DArray-binding/catalog-remap");

                string rdbArrayCacheDetail;
                if (!RunRdbArrayDeviceCacheHitContract(out rdbArrayCacheDetail))
                    return Fail("rdb-array-device-cache-hit: " + rdbArrayCacheDetail, out detail);
                passed.Add("rdb-array-device-cache-page " + rdbArrayCacheDetail);

                PortableRuntimeV2RdbActionVisualCatalog actionCatalog =
                    Resources.Load<PortableRuntimeV2RdbActionVisualCatalog>(RdbActionCatalogPath);
                List<ActionArrayFamilyBatch> actionBatches;
                string actionCoverageError;
                if (!TryBuildActionArrayCacheBatches(actionCatalog, out actionBatches, out actionCoverageError))
                    return Fail("rdb-action-array-catalog-coverage: " + actionCoverageError, out detail);
                int actionEntries = 0;
                long actionRawBytes = 0;
                for (int i = 0; i < actionBatches.Count; i++)
                {
                    actionEntries += actionBatches[i].Entries.Count;
                    PortableRuntimeV2RdbActionVisualCatalog.Family family =
                        actionCatalog.Families[actionBatches[i].FamilyIndex];
                    actionRawBytes += EstimateArrayPageBytes(
                        family.Width, family.Height, family.Mips, family.Depth);
                }
                if (actionEntries != actionCatalog.Entries.Length || actionRawBytes <= 0)
                    return Fail("RDB Action Array catalog coverage count or payload estimate is invalid", out detail);
                passed.Add("action-array-catalog-coverage families=" + actionBatches.Count +
                    " identities=" + actionEntries + " rawBytes=" + actionRawBytes);

                string actionCacheDetail;
                if (!RunActionArrayDeviceCacheHitContract(out actionCacheDetail))
                    return Fail("action-array-device-cache-hit: " + actionCacheDetail, out detail);
                passed.Add("action-array-device-cache-family " + actionCacheDetail);

                long estimatedArrayWorkingSetBytes;
                string workingSetError;
                if (!TryEstimateArrayWorkingSetBytes(
                        128, 128, 8, out estimatedArrayWorkingSetBytes, out workingSetError) ||
                    estimatedArrayWorkingSetBytes > MaximumArrayWorkingSetBytes ||
                    TryEstimateArrayWorkingSetBytes(129, 129, 8, out estimatedArrayWorkingSetBytes, out workingSetError))
                    return Fail("array-working-set-bound: " + (workingSetError ?? "unexpected estimate"), out detail);
                passed.Add("array-working-set-bound");

                Mesh triangle = new Mesh();
                Mesh simplifiedMesh = null;
                Mesh farReloadedMesh = null;
                Mesh cube = null;
                Mesh cubeCopy = null;
                try
                {
                    triangle.vertices = new[]
                    {
                        new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0),
                    };
                    triangle.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
                    triangle.colors32 = new[]
                    {
                        new Color32(200, 200, 200, 255), new Color32(200, 200, 200, 255), new Color32(200, 200, 200, 255),
                    };
                    triangle.triangles = new[] { 0, 1, 2 };
                    triangle.RecalculateBounds();
                    PortableRuntimeV2FarMeshSimplificationResult simplified =
                        PortableRuntimeV2FarMeshSimplifier.SimplifyConservatively(
                            triangle, triangle, FarContractTargetTriangleRatio, "POC_TEST",
                            FarMaximumEdgeScaleDenominator, 0);
                    simplifiedMesh = simplified == null ? null : simplified.Mesh;
                    if (simplifiedMesh == null || simplified.BoundaryEdgeCollapses != 0 ||
                        simplified.TargetTriangleOverrun != 0 || simplifiedMesh.GetIndexCount(0) != 3 ||
                        !BoundsApproximately(triangle.bounds, simplifiedMesh.bounds))
                        return Fail("far-simplifier topology/target/bounds contract failed", out detail);

                    FarRecord farRoundTrip = CaptureFarRecord(
                        simplifiedMesh, 0x1122334455667788UL, simplified.EdgeCollapses,
                        simplified.BoundaryEdgeCollapses, simplified.TargetTriangles,
                        simplified.TargetTriangleOverrun, FarMaximumEdgeScaleDenominator,
                        FarContractTargetTriangleRatio);
                    farRoundTrip.EdgeCollapses = Math.Max(1, farRoundTrip.EdgeCollapses);
                    farRoundTrip.BoundaryEdgeCollapses = 1;
                    FarRecord parsedFarRoundTrip;
                    if (!TryDeserializeFarRecord(SerializeFarRecord(farRoundTrip), out parsedFarRoundTrip) ||
                        parsedFarRoundTrip.VertexCount != simplifiedMesh.vertexCount ||
                        parsedFarRoundTrip.TriangleCount != 1 || parsedFarRoundTrip.BoundaryEdgeCollapses != 1)
                        return Fail("FAR mesh serialization/boundary-metric contract failed", out detail);
                    farReloadedMesh = CreateMesh(parsedFarRoundTrip);
                    if (farReloadedMesh.GetIndexCount(0) != simplifiedMesh.GetIndexCount(0) ||
                        !BoundsApproximately(farReloadedMesh.bounds, simplifiedMesh.bounds))
                        return Fail("FAR mesh cache reload changed topology or bounds", out detail);

                    if (!RunFarDeviceCacheHitContract(simplifiedMesh, simplified, out error))
                        return Fail("far-device-cache-hit: " + error, out detail);
                    passed.Add("FAR-device-cache-file/readback/deserialize/Mesh-reconstruction");

                    cube = CreateUnitCubeForContractCheck();
                    cubeCopy = CreateUnitCubeForContractCheck();
                    double iou;
                    if (!TryCompareOrthographicSilhouettes(cube, cubeCopy, out iou, out error) ||
                        Math.Abs(iou - 1.0) > 0.000001)
                        return Fail("far-silhouette 3-view contract failed: " + error, out detail);
                    passed.Add("far-simplifier/topology/bounds/serialize/reload/3-view-silhouette");
                }
                finally
                {
                    if (triangle != null) DestroyImmediate(triangle);
                    if (simplifiedMesh != null) DestroyImmediate(simplifiedMesh);
                    if (farReloadedMesh != null) DestroyImmediate(farReloadedMesh);
                    if (cube != null) DestroyImmediate(cube);
                    if (cubeCopy != null) DestroyImmediate(cubeCopy);
                }

                string cacheResult;
                if (!PocCache.RunChecksumAndResumeContract(out cacheResult))
                    return Fail("cache-resume-checksum: " + cacheResult, out detail);
                passed.Add("cache-resume-checksum/interrupted-write-recovery " + cacheResult);

                string cacheSummaryDetail;
                if (!PocCache.RunJobClassificationSummaryContract(out cacheSummaryDetail))
                    return Fail("cache-summary-job-classification: " + cacheSummaryDetail, out detail);
                passed.Add("cache-summary-job-classification " + cacheSummaryDetail);

                detail = string.Join(", ", passed);
                return true;
            }
            catch (Exception exception)
            {
                detail = "exception: " + exception.GetType().Name + ":" + exception.Message;
                return false;
            }
        }

        private static bool RunRdbArrayDeviceCacheHitContract(out string detail)
        {
            detail = null;
            PortableRuntimeV2RdbArrayResourceManifest manifest =
                Resources.Load<PortableRuntimeV2RdbArrayResourceManifest>(
                    PortableRuntimeV2CombinedModelsAtlasTarget.RdbManifestResourcePath);
            List<ArrayCacheBatch> batches;
            string error;
            if (!TryBuildRdbArrayCacheBatches(manifest, out batches, out error))
                return Fail("RDB manifest coverage unavailable: " + error, out detail);

            ArrayCacheBatch selected = null;
            for (int i = 0; i < batches.Count; i++)
            {
                PortableRuntimeV2RdbArrayResourceManifest.Page descriptor = manifest.Pages[batches[i].PageIndex];
                if (batches[i].Entries.Count <= 4 &&
                    (descriptor.ArrayWidth & (descriptor.ArrayWidth - 1)) == 0 &&
                    (descriptor.ArrayHeight & (descriptor.ArrayHeight - 1)) == 0)
                {
                    selected = batches[i];
                    break;
                }
            }
            if (selected == null)
                return Fail("RDB manifest has no small power-of-two page suitable for a bounded cache contract", out detail);

            PortableRuntimeV2RdbArrayResourceManifest.Page page = manifest.Pages[selected.PageIndex];
            List<string> keys = new List<string>(selected.Entries.Count);
            List<ulong> hashes = new List<ulong>(selected.Entries.Count);
            Texture2DArray array = null;
            Material material = null;
            bool previousArraySetting = PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
            try
            {
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(true, null);
                for (int i = 0; i < selected.Entries.Count; i++)
                {
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = selected.Entries[i];
                    string cacheKey = BuildRdbArrayCacheKey(selected.PageIndex, entry.SliceIndex);
                    ulong inputHash = ComputeRdbArrayCacheInputHash(manifest, entry, page, entry.SourceMipChainHash);
                    Color32[][] mips = new Color32[page.MipCount][];
                    int width = page.ArrayWidth;
                    int height = page.ArrayHeight;
                    for (int mip = 0; mip < mips.Length; mip++)
                    {
                        mips[mip] = new Color32[Math.Max(1, width) * Math.Max(1, height)];
                        Color32 color = new Color32(
                            (byte)(20 + selected.PageIndex),
                            (byte)(30 + entry.SliceIndex),
                            (byte)(40 + mip),
                            255);
                        for (int pixel = 0; pixel < mips[mip].Length; pixel++)
                            mips[mip][pixel] = color;
                        width = Math.Max(1, width >> 1);
                        height = Math.Max(1, height >> 1);
                    }

                    SliceRecord record = new SliceRecord
                    {
                        Width = page.ArrayWidth,
                        Height = page.ArrayHeight,
                        SourceMipHash = entry.SourceMipChainHash,
                        PaddedMipHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                            page.ArrayWidth, page.ArrayHeight, mips),
                        Mips = mips,
                    };
                    if (record.PaddedMipHash == 0 ||
                        !PocCache.TryWrite("rdbarray", cacheKey, inputHash, SerializeSlice(record), out error))
                        return Fail("RDB synthetic persisted slice write failed: " + error, out detail);
                    keys.Add(cacheKey);
                    hashes.Add(inputHash);
                }

                if (!TryCreateDeviceCacheRdbPage(
                        manifest, selected.PageIndex, out array, out material, out error) ||
                    array == null || material == null || array.depth != page.SliceCount ||
                    material.GetTexture("_AtlasArray") != array ||
                    material.shader == null || material.shader.name != PortableRuntimeV2CombinedModelsAtlasCatalog.ArrayShaderName)
                    return Fail("RDB generated page did not assemble from persisted device slices: " + error, out detail);

                DestroyRuntimeCacheAsset(material);
                DestroyRuntimeCacheAsset(array);
                material = null;
                array = null;

                int missingIndex = selected.Entries.Count - 1;
                PocCache.DeleteContractRecord("rdbarray", keys[missingIndex], hashes[missingIndex]);
                if (TryCreateDeviceCacheRdbPage(
                        manifest, selected.PageIndex, out array, out material, out error) ||
                    array != null || material != null)
                    return Fail("RDB page provider accepted a cache page with a missing slice", out detail);

                detail = "page=" + selected.PageIndex + " slices=" + selected.Entries.Count +
                    " persisted-cache-hit=assembled missing-slice=rejected";
                return true;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out detail);
            }
            finally
            {
                DestroyRuntimeCacheAsset(material);
                DestroyRuntimeCacheAsset(array);
                for (int i = 0; i < keys.Count; i++)
                    PocCache.DeleteContractRecord("rdbarray", keys[i], hashes[i]);
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(
                    previousArraySetting, null);
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, null);
            }
        }

        private static bool RunActionArrayDeviceCacheHitContract(out string detail)
        {
            detail = null;
            PortableRuntimeV2RdbActionVisualCatalog catalog =
                ScriptableObject.CreateInstance<PortableRuntimeV2RdbActionVisualCatalog>();
            Texture2DArray expectedArray = null;
            Texture2DArray generatedArray = null;
            Material generatedMaterial = null;
            List<string> cacheKeys = new List<string>();
            List<ulong> inputHashes = new List<ulong>();
            bool previousArraySetting = PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
            try
            {
                expectedArray = new Texture2DArray(2, 2, 2, TextureFormat.RGBA32, true, false);
                Color32[][][] pixels =
                {
                    new[]
                    {
                        new[] { new Color32(10, 20, 30, 255), new Color32(20, 30, 40, 255),
                            new Color32(30, 40, 50, 255), new Color32(40, 50, 60, 255) },
                        new[] { new Color32(25, 35, 45, 255) },
                    },
                    new[]
                    {
                        new[] { new Color32(50, 60, 70, 255), new Color32(60, 70, 80, 255),
                            new Color32(70, 80, 90, 255), new Color32(80, 90, 100, 255) },
                        new[] { new Color32(65, 75, 85, 255) },
                    },
                };
                for (int slice = 0; slice < pixels.Length; slice++)
                    for (int mip = 0; mip < pixels[slice].Length; mip++)
                        expectedArray.SetPixels32(pixels[slice][mip], slice, mip);
                expectedArray.Apply(false, false);

                PortableRuntimeV2RdbActionVisualCatalog.Family family =
                    new PortableRuntimeV2RdbActionVisualCatalog.Family
                    {
                        ResourcePath = "PortableRuntimeV2/RdbActionModels/ContractOnly_0",
                        PayloadDigest = PortableRuntimeV2RdbActionModelVisual.PayloadDigest(expectedArray),
                        Width = 2,
                        Height = 2,
                        Depth = 2,
                        Mips = 2,
                    };
                int firstKey = MaterialReader.MakeTextureKey(1, 1, 0);
                int secondKey = MaterialReader.MakeTextureKey(1, 2, 0);
                catalog.Schema = 1;
                catalog.Sharpen = false;
                catalog.Families = new[] { family };
                catalog.Entries = new[]
                {
                    new PortableRuntimeV2RdbActionVisualCatalog.Entry { Key = firstKey, Family = 0, Slice = 0 },
                    new PortableRuntimeV2RdbActionVisualCatalog.Entry { Key = secondKey, Family = 0, Slice = 1 },
                };
                catalog.Models = new[]
                {
                    new PortableRuntimeV2RdbActionVisualCatalog.Model { ID = 1, Digest = "0123456789ABCDEF" },
                };

                List<ActionArrayFamilyBatch> batches;
                string error;
                if (!TryBuildActionArrayCacheBatches(catalog, out batches, out error) || batches.Count != 1 ||
                    batches[0].Entries.Count != 2)
                    return Fail("synthetic Action catalog coverage failed: " + error, out detail);

                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(false, null);
                string disabledError;
                if (TryCreateDeviceCacheActionFamily(
                        catalog, 0, out generatedArray, out generatedMaterial, out disabledError) ||
                    generatedArray != null || generatedMaterial != null)
                    return Fail("Action family activated while Array was OFF", out detail);
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(true, null);
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page familyPage = CreateActionArrayPage(family);
                for (int slice = 0; slice < batches[0].Entries.Count; slice++)
                {
                    PortableRuntimeV2RdbActionVisualCatalog.Entry entry = batches[0].Entries[slice];
                    Color32[][] mips = new Color32[family.Mips][];
                    for (int mip = 0; mip < family.Mips; mip++)
                        mips[mip] = expectedArray.GetPixels32(slice, mip);
                    SliceRecord record = new SliceRecord
                    {
                        Width = family.Width,
                        Height = family.Height,
                        SourceMipHash = (ulong)(0x1000 + slice),
                        PaddedMipHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                            family.Width, family.Height, mips),
                        Mips = mips,
                    };
                    ulong inputHash = ComputeActionArrayCacheInputHash(catalog, family, entry);
                    string cacheKey = BuildActionArrayCacheKey(0, entry.Slice);
                    if (record.PaddedMipHash == 0 ||
                        !PocCache.TryWrite("actionarray", cacheKey, inputHash, SerializeSlice(record), out error))
                        return Fail("synthetic Action persisted slice write failed: " + error, out detail);
                    cacheKeys.Add(cacheKey);
                    inputHashes.Add(inputHash);
                }

                if (!TryCreateDeviceCacheActionFamily(
                        catalog, 0, out generatedArray, out generatedMaterial, out error) ||
                    generatedArray == null || generatedMaterial == null || generatedArray.depth != family.Depth ||
                    generatedMaterial.GetTexture("_MainTexArray") != generatedArray ||
                    !string.Equals(
                        PortableRuntimeV2RdbActionModelVisual.PayloadDigest(generatedArray),
                        family.PayloadDigest,
                        StringComparison.OrdinalIgnoreCase))
                    return Fail("Action family did not assemble from persisted device slices: " + error, out detail);

                DestroyRuntimeCacheAsset(generatedMaterial);
                DestroyRuntimeCacheAsset(generatedArray);
                generatedMaterial = null;
                generatedArray = null;
                PocCache.DeleteContractRecord("actionarray", cacheKeys[1], inputHashes[1]);
                if (TryCreateDeviceCacheActionFamily(
                        catalog, 0, out generatedArray, out generatedMaterial, out error) ||
                    generatedArray != null || generatedMaterial != null)
                    return Fail("Action family accepted a cache with a missing slice", out detail);

                detail = "family=0 slices=2 off=rejected persisted-cache-hit=assembled missing-slice=rejected";
                return true;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out detail);
            }
            finally
            {
                DestroyRuntimeCacheAsset(generatedMaterial);
                DestroyRuntimeCacheAsset(generatedArray);
                DestroyRuntimeCacheAsset(expectedArray);
                for (int i = 0; i < cacheKeys.Count; i++)
                    PocCache.DeleteContractRecord("actionarray", cacheKeys[i], inputHashes[i]);
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(
                    previousArraySetting, null);
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, null);
                DestroyImmediate(catalog);
            }
        }

        private static bool RunArrayDeviceCacheHitContract(out string detail)
        {
            detail = null;
            if (Application.isPlaying)
                return Fail("Array cache refresh contract must run outside Play Mode", out detail);
            if (deviceArrayCatalog != null)
                return Fail("Array cache refresh contract cannot replace pages owned by a live runtime catalog", out detail);

            PortableRuntimeV2CombinedModelsAtlasCatalog sourceCatalog =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(ArrayRuntimeMetadataCatalogPath);
            string catalogError = null;
            if (sourceCatalog == null || !sourceCatalog.ValidateDeviceRuntimeMetadataCatalog(out catalogError))
                return Fail("device runtime Array metadata is unavailable: " + (catalogError ?? "catalog missing"), out detail);

            List<ArrayCacheBatch> catalogBatches;
            string coverageError;
            if (!TryBuildArrayCacheBatches(sourceCatalog, out catalogBatches, out coverageError))
                return Fail("catalog identities could not be partitioned into bounded batches: " + coverageError, out detail);
            int coveredIdentities = 0;
            for (int i = 0; i < catalogBatches.Count; i++)
                coveredIdentities += catalogBatches[i].Entries.Count;
            if (coveredIdentities != sourceCatalog.Entries.Count)
                return Fail("bounded Array batches do not cover every catalog identity", out detail);

            if (sourceCatalog.PageCount < 2 || sourceCatalog.Pages[1].SliceCount <= SliceCount)
                return Fail("source metadata has no multi-batch family for the runtime page consolidation contract", out detail);

            List<int> batchesToWrite = new List<int>();
            int expectedTestIdentities = 0;
            for (int pageIndex = 0; pageIndex < 2; pageIndex++)
            {
                expectedTestIdentities += sourceCatalog.Pages[pageIndex].SliceCount;
                for (int batchIndex = 0; batchIndex < catalogBatches.Count; batchIndex++)
                    if (catalogBatches[batchIndex].PageIndex == pageIndex)
                        batchesToWrite.Add(batchIndex);
            }

            List<string> cacheKeys = new List<string>();
            List<ulong> cacheInputHashes = new List<ulong>();
            PortableRuntimeV2CombinedModelsAtlasCatalog runtimeCatalog = null;
            bool previousCacheAttempted = deviceArrayCacheAttempted;
            string previousCacheRoot = deviceArrayCacheRoot;
            string previousCacheError = deviceArrayCacheError;
            ResetDeviceCacheArrayResources();
            try
            {
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(false, null);
                string readerError;
                if (TryGetDeviceCacheArrayCatalog(out runtimeCatalog, out readerError) || runtimeCatalog != null ||
                    !string.Equals(readerError, "device-array-setting-off", StringComparison.Ordinal))
                    return Fail("production Array cache reader did not reject the OFF setting", out detail);

                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(true, null);
                if (TryGetDeviceCacheArrayCatalog(out runtimeCatalog, out readerError) || runtimeCatalog != null)
                    return Fail("production Array cache reader did not reject an initially missing cache", out detail);

                for (int batchSlot = 0; batchSlot < batchesToWrite.Count; batchSlot++)
                {
                    ArrayCacheBatch batch = catalogBatches[batchesToWrite[batchSlot]];
                    PortableRuntimeV2CombinedModelsAtlasCatalog.Page sourcePage =
                        sourceCatalog.Pages[batch.PageIndex];
                    for (int i = 0; i < batch.Entries.Count; i++)
                    {
                        PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = batch.Entries[i];
                        ulong sourceHash = entry.SourceMipChainHash;
                        if (sourceHash == 0)
                            return Fail("selected source metadata has no source mip hash", out detail);

                        SliceRecord generated = CreateCacheContractSlice(sourcePage, sourceHash, i + batchSlot * 7 + 1);
                        ulong inputHash = ComputeArrayCacheInputHash(sourceCatalog, entry, sourcePage, sourceHash);
                        string cacheKey = BuildArrayCacheKey(batch.PageIndex, entry.SliceIndex);
                        cacheKeys.Add(cacheKey);
                        cacheInputHashes.Add(inputHash);

                        byte[] payload = SerializeSlice(generated);
                        string cacheError;
                        if (!PocCache.TryWrite("array", cacheKey, inputHash, payload, out cacheError))
                            return Fail("slice write rejected for " + IdentityText(entry) + ": " + cacheError, out detail);
                    }
                }

                // Prepare writes records without installing them. Its normal
                // refresh hook clears the memoized miss before the production
                // reader compacts multiple bounded cache batches into each
                // source-family Array page.
                NotifyArrayCacheMayHaveChanged();
                if (!TryGetDeviceCacheArrayCatalog(out runtimeCatalog, out string arrayError) ||
                    runtimeCatalog == null)
                    return Fail("production reader did not assemble newly persisted batches after refresh: " + arrayError, out detail);

                if (runtimeCatalog.PageCount != 2 || runtimeCatalog.EntryCount != expectedTestIdentities ||
                    runtimeCatalog.Pages[0].SliceCount != sourceCatalog.Pages[0].SliceCount ||
                    runtimeCatalog.Pages[1].SliceCount != sourceCatalog.Pages[1].SliceCount ||
                    runtimeCatalog.Pages[1].TextureArray == null ||
                    runtimeCatalog.Pages[1].TextureArray.depth != sourceCatalog.Pages[1].SliceCount ||
                    runtimeCatalog.Pages[0].TextureArray == null ||
                    runtimeCatalog.Pages[0].TextureArray.isReadable ||
                    runtimeCatalog.Pages[1].TextureArray.isReadable)
                    return Fail("runtime catalog did not consolidate all first-family cache batches into one full-depth page", out detail);
                if (diagnosticArrayCachePagesBuilt != runtimeCatalog.PageCount ||
                    diagnosticArrayCacheCompleteBatches != batchesToWrite.Count ||
                    diagnosticArrayCacheExpectedBatches != catalogBatches.Count ||
                    diagnosticArrayCacheState != "partial")
                    return Fail("runtime Array diagnostics confused built family pages with bounded cache batches", out detail);

                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry resolvedEntry;
                PortableRuntimeV2CombinedModelsAtlasCatalog.Page resolvedPage;
                for (int batchSlot = 0; batchSlot < batchesToWrite.Count; batchSlot++)
                {
                    ArrayCacheBatch validBatch = catalogBatches[batchesToWrite[batchSlot]];
                    for (int i = 0; i < validBatch.Entries.Count; i++)
                    {
                        PortableRuntimeV2CombinedModelsAtlasCatalog.Entry expected = validBatch.Entries[i];
                        if (!runtimeCatalog.TryFind(
                                expected.TextureArchive,
                                expected.TextureRecord,
                                expected.Frame,
                                expected.EffectiveVariantHash,
                                expected.CompatibilityHash,
                                out resolvedEntry,
                                out resolvedPage) ||
                            resolvedPage.TextureArray == null || resolvedPage.Material == null ||
                            resolvedPage.TextureArray.depth != sourceCatalog.Pages[expected.PageIndex].SliceCount ||
                            resolvedEntry.SliceIndex != expected.SliceIndex)
                            return Fail("a valid persisted cache identity was not remapped into its full source-family Array page", out detail);
                    }
                }

                ArrayCacheBatch damagedBatch = catalogBatches[batchesToWrite.Find(delegate(int batchIndex)
                {
                    return catalogBatches[batchIndex].PageIndex == 1;
                })];
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry damagedEntry = damagedBatch.Entries[0];
                ulong damagedInputHash = ComputeArrayCacheInputHash(
                    sourceCatalog,
                    damagedEntry,
                    sourceCatalog.Pages[damagedBatch.PageIndex],
                    damagedEntry.SourceMipChainHash);
                string damagedCacheKey = BuildArrayCacheKey(damagedBatch.PageIndex, damagedEntry.SliceIndex);
                PocCache.DeleteContractRecord("array", damagedCacheKey, damagedInputHash);
                SliceRecord corrupt = CreateCacheContractSlice(
                    sourceCatalog.Pages[damagedBatch.PageIndex],
                    damagedEntry.SourceMipChainHash,
                    177);
                corrupt.SourceMipHash ^= 1UL;
                if (!PocCache.TryWrite("array", damagedCacheKey, damagedInputHash, SerializeSlice(corrupt), out string corruptWriteError))
                    return Fail("test could not persist its synthetic corrupt record: " + corruptWriteError, out detail);

                NotifyArrayCacheMayHaveChanged();
                if (!TryGetDeviceCacheArrayCatalog(out runtimeCatalog, out arrayError) ||
                    runtimeCatalog == null || runtimeCatalog.PageCount != 1 || runtimeCatalog.EntryCount != 1)
                    return Fail("a corrupt family slice did not retain the complete first family while falling back on the affected family", out detail);
                if (runtimeCatalog.TryFind(
                        damagedEntry.TextureArchive,
                        damagedEntry.TextureRecord,
                        damagedEntry.Frame,
                        damagedEntry.EffectiveVariantHash,
                        damagedEntry.CompatibilityHash,
                        out resolvedEntry,
                        out resolvedPage))
                    return Fail("a semantically invalid family slice was exposed to the runtime catalog", out detail);

                detail = "off=rejected initial-miss=rejected prepare-refresh=cache-hit catalog coverage=" +
                    coveredIdentities + " identities across " + catalogBatches.Count +
                    " bounded batches; runtime cache consolidated the first 2 source families/" +
                    expectedTestIdentities + " identities from " + batchesToWrite.Count +
                    " bounded batches into 2 full-depth pages; a corrupt slice rejected its complete source family and retained stock fallback";
                return true;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out detail);
            }
            finally
            {
                ResetDeviceCacheArrayResources();
                for (int i = 0; i < cacheKeys.Count; i++)
                    PocCache.DeleteContractRecord("array", cacheKeys[i], cacheInputHashes[i]);
                deviceArrayCacheAttempted = previousCacheAttempted;
                deviceArrayCacheRoot = previousCacheRoot;
                deviceArrayCacheError = previousCacheError;
                PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, null);
            }
        }

        private static SliceRecord CreateCacheContractSlice(
            PortableRuntimeV2CombinedModelsAtlasCatalog.Page page,
            ulong sourceHash,
            int seed)
        {
            Color32[][] mips = new Color32[page.MipCount][];
            int width = page.ArrayWidth;
            int height = page.ArrayHeight;
            for (int mip = 0; mip < page.MipCount; mip++)
            {
                int count = Math.Max(1, width) * Math.Max(1, height);
                mips[mip] = new Color32[count];
                for (int pixel = 0; pixel < count; pixel++)
                {
                    byte value = (byte)((seed * 37 + mip * 19 + pixel) & 255);
                    mips[mip][pixel] = new Color32(value, (byte)(value ^ 0x55), (byte)(value ^ 0xAA), 255);
                }
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
            }

            return new SliceRecord
            {
                Width = page.ArrayWidth,
                Height = page.ArrayHeight,
                SourceMipHash = sourceHash,
                PaddedMipHash = PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeMipChainHash(
                    page.ArrayWidth, page.ArrayHeight, mips),
                Mips = mips,
            };
        }

        private static bool RunFarDeviceCacheHitContract(
            Mesh sourceMesh,
            PortableRuntimeV2FarMeshSimplificationResult simplified,
            out string detail)
        {
            detail = null;
            if (!IsAllowedFarTargetTriangleRatio(0.975f, false) ||
                IsAllowedFarTargetTriangleRatio(0.98f, false) ||
                MinimumSilhouetteIou < 0.98)
                return Fail("ordinary FAR ratio extension changed its strict silhouette/ratio policy", out detail);

            FarRecord generated = CaptureFarRecord(
                sourceMesh,
                0x1122334455667788UL,
                simplified.EdgeCollapses,
                simplified.BoundaryEdgeCollapses,
                simplified.TargetTriangles,
                simplified.TargetTriangleOverrun,
                FarMaximumEdgeScaleDenominator,
                FarContractTargetTriangleRatio);
            string key = "far_cachehit_" + Guid.NewGuid().ToString("N");
            ulong inputHash = ComputeFarCacheInputHash(
                "POC_TEST", generated.InputMeshHash, sourceMesh.bounds, 1,
                FarTargetRatioSearchSemantic, null);
            ulong legacyInputHash = ComputeFarCacheInputHash(
                "POC_TEST", generated.InputMeshHash, sourceMesh.bounds, 1,
                LegacyFarTargetRatioSearchSemanticV1, null);
            Mesh reconstructed = null;
            try
            {
                byte[] payload = SerializeFarRecord(generated);
                string cacheError;
                if (!PocCache.TryWrite("far", key, legacyInputHash, payload, out cacheError))
                    return Fail("legacy FAR record write rejected: " + cacheError, out detail);

                byte[] persisted;
                FarRecord restored;
                bool usedLegacyInputHash;
                if (!TryReadFarCacheRecord(
                    key, inputHash, legacyInputHash, generated.InputMeshHash,
                    out persisted, out restored, out usedLegacyInputHash, out cacheError) ||
                    !usedLegacyInputHash)
                    return Fail("previous-semantic FAR record did not remain readable: " +
                        (cacheError ?? "invalid payload"), out detail);

                reconstructed = CreateMesh(restored);
                if (ComputeMeshHash(reconstructed) != generated.CandidateMeshHash ||
                    !BoundsApproximately(reconstructed.bounds, generated.Bounds))
                    return Fail("persisted FAR cache changed mesh identity or bounds", out detail);

                if (!PocCache.TryWrite("far", key, inputHash, payload, out cacheError))
                    return Fail("current FAR record write rejected: " + cacheError, out detail);
                if (!TryReadFarCacheRecord(
                    key, inputHash, legacyInputHash, generated.InputMeshHash,
                    out persisted, out restored, out usedLegacyInputHash, out cacheError) ||
                    usedLegacyInputHash)
                    return Fail("current-semantic FAR record did not take precedence: " +
                        (cacheError ?? "legacy record unexpectedly selected"), out detail);

                detail = "legacy/current search-policy hashes reconstruct the same mesh; ordinary target cap=0.975 and silhouette IoU remains 0.98";
                return true;
            }
            catch (Exception exception)
            {
                return Fail(exception.GetType().Name + ": " + exception.Message, out detail);
            }
            finally
            {
                PocCache.DeleteContractRecord("far", key, inputHash);
                PocCache.DeleteContractRecord("far", key, legacyInputHash);
                if (reconstructed != null) DestroyImmediate(reconstructed);
            }
        }

        private static Mesh CreateUnitCubeForContractCheck()
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-1,-1,-1), new Vector3(1,-1,-1), new Vector3(1,1,-1), new Vector3(-1,1,-1),
                new Vector3(-1,-1,1), new Vector3(1,-1,1), new Vector3(1,1,1), new Vector3(-1,1,1),
            };
            mesh.triangles = new[]
            {
                0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4,
                1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7,
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
#endif

        private static void WriteColors(BinaryWriter writer, Color32[] colors)
        {
            writer.Write(colors.Length);
            for (int i = 0; i < colors.Length; i++)
            {
                writer.Write(colors[i].r); writer.Write(colors[i].g);
                writer.Write(colors[i].b); writer.Write(colors[i].a);
            }
        }

        private static Color32[] ReadColors(BinaryReader reader, int count)
        {
            if (count < 0 || count > 1024 * 1024) throw new InvalidDataException("Color count exceeds cache bound.");
            Color32[] result = new Color32[count];
            for (int i = 0; i < count; i++)
                result[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            return result;
        }

        private static void WriteVector3Array(BinaryWriter writer, Vector3[] values)
        {
            writer.Write(values.Length);
            for (int i = 0; i < values.Length; i++) WriteVector3(writer, values[i]);
        }

        private static Vector3[] ReadVector3Array(BinaryReader reader, int maxCount)
        {
            int count = reader.ReadInt32();
            if (count <= 0 || count > maxCount) throw new InvalidDataException("Vector count exceeds cache bound.");
            Vector3[] result = new Vector3[count];
            for (int i = 0; i < count; i++) result[i] = ReadVector3(reader);
            return result;
        }

        private static void WriteVector3(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x); writer.Write(value.y); writer.Write(value.z);
        }

        private static Vector3 ReadVector3(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static partial class PocCache
        {
            private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PRV2RCP");
#if UNITY_EDITOR
            private static string editorRootOverride;
            private static Func<string, long> editorAvailableBytesOverride;
#endif
            public static string Root
            {
                get
                {
#if UNITY_EDITOR
                    if (!string.IsNullOrWhiteSpace(editorRootOverride))
                        return editorRootOverride;
#endif
                    string cacheRoot = PortableRuntimeV2DeviceOptimizationSettings.CacheRoot;
                    if (string.IsNullOrEmpty(cacheRoot))
                        throw new InvalidOperationException("The configured game data path is unavailable for device cache storage.");
                    return Path.Combine(cacheRoot, "RuntimeCookerPoc", CacheVersion);
                }
            }

            public static string FarSharedRoot
            {
                get { return Path.Combine(Root, "far-shared-v1"); }
            }

            private static string LegacyRoot
            {
                get
                {
#if UNITY_EDITOR
                    // An explicit test root is isolated: never inspect an unrelated sibling cache.
                    if (!string.IsNullOrWhiteSpace(editorRootOverride))
                        return null;
#endif
                    string cacheRoot = PortableRuntimeV2DeviceOptimizationSettings.CacheRoot;
                    if (string.IsNullOrEmpty(cacheRoot))
                        throw new InvalidOperationException("The configured game data path is unavailable for legacy device cache storage.");
                    return Path.Combine(cacheRoot, "RuntimeCookerPoc", LegacyCacheVersion);
                }
            }

            private static string[] GetReadRoots()
            {
                string current = Root;
                string legacy = LegacyRoot;
                if (string.IsNullOrEmpty(legacy) ||
                    string.Equals(Path.GetFullPath(current), Path.GetFullPath(legacy), StringComparison.OrdinalIgnoreCase))
                    return new[] { current };
                return new[] { current, legacy };
            }

#if UNITY_EDITOR
            public static string ExchangeEditorRootForContractTesting(string root)
            {
                string previous = editorRootOverride;
                editorRootOverride = string.IsNullOrWhiteSpace(root) ? null : Path.GetFullPath(root);
                return previous;
            }

            public static Func<string, long> ExchangeEditorAvailableBytesForContractTesting(
                Func<string, long> provider)
            {
                Func<string, long> previous = editorAvailableBytesOverride;
                editorAvailableBytesOverride = provider;
                return previous;
            }

            public static void DeleteContractRecord(string job, string key, ulong inputHash)
            {
                try
                {
                    string[] roots = GetReadRoots();
                    for (int i = 0; i < roots.Length; i++)
                    {
                        string path = GetPathInRoot(roots[i], job, key, inputHash);
                        if (File.Exists(path)) File.Delete(path);
                        if (i == 0 && File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                        string legacyPath = GetLegacyPathInRoot(roots[i], job, key, inputHash);
                        if (File.Exists(legacyPath) && RecordIdentityMatches(legacyPath, job, key, inputHash))
                            File.Delete(legacyPath);
                    }
                }
                catch { }
            }
#endif

            /// <summary>
            /// Removes the obsolete per-slice dungeon Array records that the
            /// RMB-only generator no longer produces. Dungeon pages are built
            /// at runtime now, so these flat records are dead weight. Only
            /// files with the exact legacy job prefixes are touched.
            /// </summary>
            public static string PurgeObsoleteRdbArrayRecords()
            {
                int removed = 0;
                long bytes = 0;
                try
                {
                    string[] roots = GetReadRoots();
                    string[] patterns = { "rdbarray_*", "rdbarray_*.tmp", "actionarray_*", "actionarray_*.tmp" };
                    for (int i = 0; i < roots.Length; i++)
                    {
                        for (int p = 0; p < patterns.Length; p++)
                        {
                            string[] files = Directory.GetFiles(roots[i], patterns[p]);
                            for (int f = 0; f < files.Length; f++)
                            {
                                try
                                {
                                    bytes += new FileInfo(files[f]).Length;
                                    File.Delete(files[f]);
                                    removed++;
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch { }
                return "obsoleteRdbRecordsRemoved=" + removed + " bytes=" + bytes;
            }

            public static string BuildDetails()
            {
                StringBuilder builder = new StringBuilder(1024);
                builder.AppendLine("Cache version: ").Append(CacheVersion);
                string root;
                try
                {
                    root = Root;
                }
                catch (Exception exception)
                {
                    builder.Append("Cache unavailable: ").Append(exception.GetType().Name)
                        .Append(": ").Append(exception.Message);
                    return builder.ToString();
                }

                builder.Append("Cache root: ").AppendLine(root);
                string[] readRoots;
                try
                {
                    readRoots = GetReadRoots();
                }
                catch (Exception exception)
                {
                    builder.Append("Legacy cache root unavailable: ").Append(exception.GetType().Name)
                        .Append(": ").Append(exception.Message);
                    return builder.ToString();
                }
                if (readRoots.Length > 1)
                    builder.Append("Backward-compatible cache root: ").AppendLine(readRoots[1]);
                bool anyCacheRootExists = false;
                for (int i = 0; i < readRoots.Length; i++)
                    anyCacheRootExists |= Directory.Exists(readRoots[i]);
                if (!anyCacheRootExists)
                {
                    builder.AppendLine("Status: no cache directory; no cooker output has been generated.");
                    return builder.ToString();
                }

                try
                {
                    List<string> recordPaths = new List<string>();
                    List<string> temporaryPaths = new List<string>();
                    for (int rootIndex = 0; rootIndex < readRoots.Length; rootIndex++)
                    {
                        if (!Directory.Exists(readRoots[rootIndex]))
                            continue;
                        recordPaths.AddRange(Directory.GetFiles(readRoots[rootIndex], "*.bin", SearchOption.TopDirectoryOnly));
                        temporaryPaths.AddRange(Directory.GetFiles(readRoots[rootIndex], "*.tmp", SearchOption.TopDirectoryOnly));
                    }
                    string[] records = recordPaths.ToArray();
                    string[] temporary = temporaryPaths.ToArray();
                    long arrayBytes = 0;
                    long rdbArrayBytes = 0;
                    long actionArrayBytes = 0;
                    long farBytes = 0;
                    int arrayCount = 0;
                    int rdbArrayCount = 0;
                    int actionArrayCount = 0;
                    int farCount = 0;
                    long unclassifiedBytes = 0;
                    int unclassifiedCount = 0;
                    for (int i = 0; i < records.Length; i++)
                    {
                        FileInfo info = new FileInfo(records[i]);
                        string job;
                        if (!TryReadRecordJobName(info.FullName, out job))
                        {
                            unclassifiedCount++;
                            unclassifiedBytes += info.Length;
                        }
                        else if (string.Equals(job, "array", StringComparison.Ordinal))
                        {
                            arrayCount++;
                            arrayBytes += info.Length;
                        }
                        else if (string.Equals(job, "rdbarray", StringComparison.Ordinal))
                        {
                            rdbArrayCount++;
                            rdbArrayBytes += info.Length;
                        }
                        else if (string.Equals(job, "actionarray", StringComparison.Ordinal))
                        {
                            actionArrayCount++;
                            actionArrayBytes += info.Length;
                        }
                        else if (string.Equals(job, "far", StringComparison.Ordinal))
                        {
                            farCount++;
                            farBytes += info.Length;
                        }
                        else
                        {
                            unclassifiedCount++;
                            unclassifiedBytes += info.Length;
                        }
                    }

                    builder.Append("Total persisted records: ").AppendLine(records.Length.ToString(CultureInfo.InvariantCulture));
                    builder.Append("Exterior Array: ").Append(arrayCount.ToString(CultureInfo.InvariantCulture))
                        .Append(" records, ").Append(arrayBytes.ToString(CultureInfo.InvariantCulture)).AppendLine(" bytes");
                    builder.Append("RDB CombinedModels Array: ").Append(rdbArrayCount.ToString(CultureInfo.InvariantCulture))
                        .Append(" records, ").Append(rdbArrayBytes.ToString(CultureInfo.InvariantCulture)).AppendLine(" bytes");
                    builder.Append("RDB Action Array: ").Append(actionArrayCount.ToString(CultureInfo.InvariantCulture))
                        .Append(" records, ").Append(actionArrayBytes.ToString(CultureInfo.InvariantCulture)).AppendLine(" bytes");
                    builder.AppendLine(ArrayPhysicalDetails());
                    builder.Append("FAR: ").Append(farCount.ToString(CultureInfo.InvariantCulture))
                        .Append(" records, ").Append(farBytes.ToString(CultureInfo.InvariantCulture)).AppendLine(" bytes");
                    PortableRuntimeV2FarPackStore.Statistics farPackStats;
                    string farPackError;
                    if (PortableRuntimeV2FarPackStore.TryGetStatistics(
                            FarSharedRoot, out farPackStats, out farPackError))
                    {
                        builder.Append("FAR shared pack: ")
                            .Append(farPackStats.GeometryPayloadCount.ToString(CultureInfo.InvariantCulture))
                            .Append(" geometries, ")
                            .Append(farPackStats.ColorPayloadCount.ToString(CultureInfo.InvariantCulture))
                            .Append(" color payloads, ")
                            .Append(farPackStats.ConditionMappingCount.ToString(CultureInfo.InvariantCulture))
                            .Append(" condition mappings, ")
                            .Append(farPackStats.PhysicalFileCount.ToString(CultureInfo.InvariantCulture))
                            .Append(" files, ")
                            .Append(farPackStats.PhysicalBytes.ToString(CultureInfo.InvariantCulture))
                            .AppendLine(" bytes");
                        builder.Append("FAR shared geometry references: ")
                            .Append(farPackStats.GeometryReferenceCount.ToString(CultureInfo.InvariantCulture))
                            .Append("; segments: ")
                            .Append(farPackStats.PackSegmentCount.ToString(CultureInfo.InvariantCulture))
                            .Append(" pack, ")
                            .Append(farPackStats.IndexSegmentCount.ToString(CultureInfo.InvariantCulture))
                            .AppendLine(" index");
                        if (!string.IsNullOrEmpty(farPackStats.LoadError))
                            builder.Append("FAR shared pack read-only warning: ").AppendLine(farPackStats.LoadError);
                    }
                    else if (!string.IsNullOrEmpty(farPackError))
                    {
                        builder.Append("FAR shared pack statistics unavailable: ").AppendLine(farPackError);
                    }
                    builder.Append("Unclassified/invalid: ").Append(unclassifiedCount.ToString(CultureInfo.InvariantCulture))
                        .Append(" records, ").Append(unclassifiedBytes.ToString(CultureInfo.InvariantCulture)).AppendLine(" bytes");
                    builder.Append("Pending temporary writes: ").AppendLine(temporary.Length.ToString(CultureInfo.InvariantCulture));
                    builder.Append("Total cache bytes: ").Append(TotalBytes().ToString(CultureInfo.InvariantCulture)).AppendLine();
#if UNITY_EDITOR
                    lock(phase128StateReplacementGate)
#endif
                    {
                    string resumeState = Path.Combine(root, "resume-state.txt");
                    string resumeBackup = resumeState + ".bak";
                    string resumePath = File.Exists(resumeState) ? resumeState : resumeBackup;
                    if (File.Exists(resumePath))
                    {
                        builder.AppendLine("Last safe resume checkpoint:");
                        string text = File.ReadAllText(resumePath, Encoding.UTF8);
                        if (text.Length > 1200) text = text.Substring(0, 1200) + "…";
                        builder.AppendLine(text);
                        if (!File.Exists(resumeState))
                            builder.AppendLine("The latest checkpoint replacement was interrupted; the prior checkpoint is preserved.");
                    }
                    }
                    string summary = Path.Combine(root, "latest-summary.txt");
                    if (File.Exists(summary))
                    {
                        builder.AppendLine("Latest job summary:");
                        string text = File.ReadAllText(summary, Encoding.UTF8);
                        if (text.Length > 1800) text = text.Substring(0, 1800) + "…";
                        builder.AppendLine(text);
                    }
                }
                catch (Exception exception)
                {
                    builder.Append("Cache status could not be read: ").Append(exception.GetType().Name)
                        .Append(": ").Append(exception.Message);
                }
                return builder.ToString();
            }

            private static bool TryReadRecordJobName(string path, out string job)
            {
                job = null;
                try
                {
                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (BinaryReader reader = new BinaryReader(file))
                    {
                        if (file.Length < Magic.Length + sizeof(int) + 1 ||
                            !BytesEqual(reader.ReadBytes(Magic.Length), Magic) ||
                            !IsSupportedCacheSchema(reader.ReadInt32()))
                            return false;

                        int byteCount = 0;
                        int shift = 0;
                        bool hasLength = false;
                        for (int i = 0; i < 5; i++)
                        {
                            byte value = reader.ReadByte();
                            if (i == 4 && (value & 0xF0) != 0)
                                return false;
                            byteCount |= (value & 0x7F) << shift;
                            if ((value & 0x80) == 0)
                            {
                                hasLength = true;
                                break;
                            }
                            shift += 7;
                        }

                        if (!hasLength || byteCount <= 0 || byteCount > 16 ||
                            byteCount > file.Length - file.Position)
                            return false;

                        byte[] jobBytes = reader.ReadBytes(byteCount);
                        if (jobBytes.Length != byteCount)
                            return false;

                        string candidate = Encoding.UTF8.GetString(jobBytes);
                        if (!string.Equals(candidate, "array", StringComparison.Ordinal) &&
                            !string.Equals(candidate, "rdbarray", StringComparison.Ordinal) &&
                            !string.Equals(candidate, "actionarray", StringComparison.Ordinal) &&
                            !string.Equals(candidate, "far", StringComparison.Ordinal))
                            return false;

                        job = candidate;
                        return true;
                    }
                }
                catch
                {
                    return false;
                }
            }

#if UNITY_EDITOR
            public static bool RunJobClassificationSummaryContract(out string detail)
            {
                detail = null;
                string[] jobs = { "array", "rdbarray", "actionarray", "far" };
                string keyPrefix = "cache_summary_contract_" + Guid.NewGuid().ToString("N");
                ulong inputHash = 0xC45E5A771234ABCDUL;
                List<KeyValuePair<string, ulong>> written = new List<KeyValuePair<string, ulong>>(jobs.Length);
                try
                {
                    string sharedKey = keyPrefix + "_shared";
                    for (int i = 0; i < jobs.Length; i++)
                    {
                        string writeError;
                        if (!TryWrite(jobs[i], sharedKey, inputHash, new[] { (byte)(i + 1) }, out writeError))
                            return Fail("could not write " + jobs[i] + " summary probe: " + writeError, out detail);
                        written.Add(new KeyValuePair<string, ulong>(jobs[i] + "\n" + sharedKey, inputHash));
                    }

                    for (int i = 0; i < jobs.Length; i++)
                    {
                        byte[] payload;
                        bool cacheHit;
                        string readError;
                        if (!TryRead(jobs[i], sharedKey, inputHash, out payload, out cacheHit, out readError) ||
                            !cacheHit || !BytesEqual(payload, new[] { (byte)(i + 1) }))
                            return Fail("cache namespace collision or readback failure for " + jobs[i] +
                                ": " + (readError ?? "payload mismatch"), out detail);
                    }

                    string[] legacyJobs = { "array", "rdbarray", "actionarray", "far" };
                    for (int i = 0; i < legacyJobs.Length; i++)
                    {
                        string legacyJob = legacyJobs[i];
                        string legacyKey = keyPrefix + "_legacy_" + legacyJob;
                        ulong legacyHash = inputHash + 17UL + (ulong)i;
                        byte[] legacyPayload = { (byte)(0x5A + i) };
                        string legacyWriteError;
                        if (!TryWrite(legacyJob, legacyKey, legacyHash, legacyPayload, out legacyWriteError))
                            return Fail("could not write legacy " + legacyJob + " probe: " + legacyWriteError, out detail);
                        written.Add(new KeyValuePair<string, ulong>(legacyJob + "\n" + legacyKey, legacyHash));

                        string currentPath = GetPath(legacyJob, legacyKey, legacyHash);
                        string legacyPath = GetLegacyPath(legacyJob, legacyKey, legacyHash);
                        File.Copy(currentPath, legacyPath, true);
                        File.Delete(currentPath);

                        byte[] legacyReadback;
                        bool legacyHit;
                        string legacyReadError;
                        if (!TryRead(legacyJob, legacyKey, legacyHash,
                                out legacyReadback, out legacyHit, out legacyReadError) ||
                            !legacyHit || !BytesEqual(legacyReadback, legacyPayload))
                            return Fail("valid legacy " + legacyJob + " record was not readable: " +
                                (legacyReadError ?? "payload mismatch"), out detail);

                        string wrongJob = legacyJob == "far" ? "actionarray" : "far";
                        byte[] wrongCategoryPayload;
                        bool wrongCategoryHit;
                        string wrongCategoryError;
                        if (TryRead(wrongJob, legacyKey, legacyHash,
                                out wrongCategoryPayload, out wrongCategoryHit, out wrongCategoryError) ||
                            wrongCategoryHit)
                            return Fail("legacy " + legacyJob + " record was returned as a " +
                                wrongJob + " cache hit", out detail);
                        if (!TryRead(legacyJob, legacyKey, legacyHash,
                                out legacyReadback, out legacyHit, out legacyReadError) ||
                            !legacyHit || !BytesEqual(legacyReadback, legacyPayload))
                            return Fail("wrong-category lookup removed the valid legacy " +
                                legacyJob + " record", out detail);
                    }

                    string summary = BuildDetails();
                    string[] expectedLabels =
                    {
                        "Exterior Array: ",
                        "RDB CombinedModels Array: ",
                        "RDB Action Array: ",
                        "FAR: ",
                    };
                    for (int i = 0; i < expectedLabels.Length; i++)
                    {
                        if (summary.IndexOf(expectedLabels[i], StringComparison.Ordinal) < 0)
                            return Fail("cache summary omitted job category " + expectedLabels[i], out detail);
                    }

                    detail = "cache job namespaces stay isolated, all four legacy record classes remain readable, and all categories are classified";
                    return true;
                }
                catch (Exception exception)
                {
                    return Fail(exception.GetType().Name + ": " + exception.Message, out detail);
                }
                finally
                {
                    for (int i = 0; i < written.Count; i++)
                    {
                        string[] parts = written[i].Key.Split('\n');
                        if (parts.Length == 2)
                        {
                            string ignored;
                            TryDeleteRecord(parts[0], parts[1], written[i].Value, out ignored);
                        }
                    }
                }
            }
#endif

            public static void WriteResumeState(
                string job,
                string operation,
                int completed,
                int total,
                string resource,
                string stage,
                string cacheStatus,
                string state,
                string cacheScope = null)
            {
                string temporary = null;
                try
                {
                    Directory.CreateDirectory(Root);
                    string path = Path.Combine(Root, job=="array" ? "array-resume-state.txt" : "resume-state.txt");
                    string backup = path + ".bak";
                    temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    string body =
                        "schema=1\n" +
                        "job=" + SafeStateValue(job) + "\n" +
                        "operation=" + SafeStateValue(operation) + "\n" +
                        "state=" + SafeStateValue(state) + "\n" +
                        "completed=" + Mathf.Max(0, completed).ToString(CultureInfo.InvariantCulture) + "\n" +
                        "total=" + Mathf.Max(0, total).ToString(CultureInfo.InvariantCulture) + "\n" +
                        "resource=" + SafeStateValue(resource) + "\n" +
                        "stage=" + SafeStateValue(stage) + "\n" +
                        "cache=" + SafeStateValue(cacheStatus) + "\n" +
                        "cacheScope=" + SafeStateValue(string.IsNullOrEmpty(cacheScope) ? "default" : cacheScope) + "\n" +
                        "updatedUtc=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n";
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        file.Write(bytes, 0, bytes.Length);
                        file.Flush(true);
                    }

                    if (!File.Exists(path))
                    {
                        File.Move(temporary, path);
                    }
                    else
                    {
                        try
                        {
                            File.Replace(temporary, path, null);
                        }
                        catch
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Move(path, backup);
                            try
                            {
                                File.Move(temporary, path);
                                File.Delete(backup);
                            }
                            catch
                            {
                                if (!File.Exists(path) && File.Exists(backup))
                                    File.Move(backup, path);
                                throw;
                            }
                        }
                    }
                    if (File.Exists(backup)) File.Delete(backup);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[PRV2 COOKER POC] resume-state write failed: " + exception.GetType().Name + ": " + exception.Message);
                    try { if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary)) File.Delete(temporary); } catch { }
                }
            }

            public static bool TryWriteFarPrepareAllCheckpoint(FarPrepareAllCheckpointState checkpoint, out string error)
            { return TryWriteFarPrepareAllCheckpointScoped(checkpoint, null, out error); }

            public static bool TryWriteFarPrepareAllCheckpointScoped(
                FarPrepareAllCheckpointState checkpoint, string scope, out string error)
            {
                error = null;
                string temporary = null;
                try
                {
                    if (checkpoint == null)
                    {
                        error = "Prepare All FAR checkpoint is null.";
                        return false;
                    }

                    Directory.CreateDirectory(ScopeRoot(scope));
                    string path = Path.Combine(ScopeRoot(scope), "far-prepare-all-state.txt");
                    string backup = path + ".bak";
                    temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    string body =
                        "schema=2\n" +
                        "traversal=rmb-major\n" +
                        "activeSeconds=" + checkpoint.ActiveSeconds.ToString("R", CultureInfo.InvariantCulture) + "\n" +
                        "sourceEpoch=" + SafeStateValue(checkpoint.SourceEpoch) + "\n" +
                        "arrayGeneration=" + SafeStateValue(checkpoint.ArrayGeneration) + "\n" +
                        "arrayVariant=" + SafeStateValue(checkpoint.ArrayVariant) + "\n" +
                        "planHash=" + SafeStateValue(checkpoint.PlanHash) + "\n" +
                        "inventoryHash=" + SafeStateValue(checkpoint.InventoryHash) + "\n" +
                        "inventoryCount=" + checkpoint.InventoryCount.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchSize=" + checkpoint.BatchSize.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "conditionIndex=" + checkpoint.ConditionIndex.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchStart=" + checkpoint.BatchStart.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchOffset=" + checkpoint.BatchOffset.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "completed=" + checkpoint.Completed.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "succeeded=" + checkpoint.Succeeded.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "skipped=" + checkpoint.Skipped.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "failed=" + checkpoint.Failed.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "state=" + SafeStateValue(checkpoint.State) + "\n" +
                        "updatedUtc=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n";
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        file.Write(bytes, 0, bytes.Length);
                        file.Flush(true);
                    }

                    if (!File.Exists(path))
                    {
                        File.Move(temporary, path);
                    }
                    else
                    {
                        try
                        {
                            File.Replace(temporary, path, null);
                        }
                        catch
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Move(path, backup);
                            try
                            {
                                File.Move(temporary, path);
                                File.Delete(backup);
                            }
                            catch
                            {
                                if (!File.Exists(path) && File.Exists(backup))
                                    File.Move(backup, path);
                                throw;
                            }
                        }
                    }
                    if (File.Exists(backup)) File.Delete(backup);
                    return true;
                }
                catch (Exception exception)
                {
                    error = "Prepare All FAR resume checkpoint write failed: " +
                        exception.GetType().Name + ": " + exception.Message;
                    try { if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary)) File.Delete(temporary); } catch { }
                    return false;
                }
            }

            public static bool TryReadFarPrepareAllCheckpoint(out FarPrepareAllCheckpointState checkpoint, out bool found, out string error)
            { return TryReadFarPrepareAllCheckpointScoped(null, out checkpoint, out found, out error); }

            public static bool TryReadFarPrepareAllCheckpointScoped(string scope,
                out FarPrepareAllCheckpointState checkpoint, out bool found, out string error)
            {
#if UNITY_EDITOR
                lock(phase128StateReplacementGate)
#endif
                {
                checkpoint = null;
                found = false;
                error = null;
                try
                {
                    string path = Path.Combine(ScopeRoot(scope), "far-prepare-all-state.txt");
                    string backup = path + ".bak";
                    bool hasPrimary = File.Exists(path);
                    bool hasBackup = File.Exists(backup);
                    if (!hasPrimary && !hasBackup)
                        return true;

                    found = true;
                    string primaryError = null;
                    if (hasPrimary && TryReadFarPrepareAllCheckpointFile(path, out checkpoint, out primaryError))
                        return true;

                    string backupError = null;
                    FarPrepareAllCheckpointState backupState;
                    if (hasBackup && TryReadFarPrepareAllCheckpointFile(backup, out backupState, out backupError))
                    {
                        checkpoint = backupState;
                        return true;
                    }

                    error = "Prepare All FAR checkpoint is unreadable; existing checkpoint and cache records were preserved. " +
                        (primaryError ?? string.Empty) + (backupError == null ? string.Empty : " backup=" + backupError);
                    return false;
                }
                catch (Exception exception)
                {
                    error = "Prepare All FAR checkpoint read failed: " + exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
                }
            }

            private static bool TryReadFarPrepareAllCheckpointFile(
                string path,
                out FarPrepareAllCheckpointState checkpoint,
                out string error)
            {
                checkpoint = null;
                error = null;
                try
                {
                    FileInfo info = new FileInfo(path);
                    if (!info.Exists || info.Length <= 0 || info.Length > 4096)
                    {
                        error = "checkpoint file is missing, empty, or exceeds 4 KiB";
                        return false;
                    }

                    Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        int separator = lines[i].IndexOf('=');
                        if (separator <= 0 || separator == lines[i].Length - 1)
                            continue;
                        string key = lines[i].Substring(0, separator);
                        string value = lines[i].Substring(separator + 1);
                        if (!values.ContainsKey(key))
                            values.Add(key, value);
                        else
                        {
                            error = "checkpoint contains a duplicate " + key + " field";
                            return false;
                        }
                    }

                    string schema;
                    string planHash;
                    string inventoryHash;
                    string state;
                    int inventoryCount;
                    int batchSize;
                    int conditionIndex;
                    int batchStart;
                    int batchOffset;
                    int completed;
                    int succeeded;
                    int skipped;
                    int failed;
                    if (!values.TryGetValue("schema", out schema) || (schema != "1" && schema != "2") ||
                        !values.TryGetValue("planHash", out planHash) || planHash.Length != 16 ||
                        !values.TryGetValue("inventoryHash", out inventoryHash) || inventoryHash.Length != 16 ||
                        !values.TryGetValue("state", out state) || string.IsNullOrEmpty(state) ||
                        !TryReadNonNegativeInt(values, "inventoryCount", out inventoryCount) ||
                        !TryReadNonNegativeInt(values, "batchSize", out batchSize) ||
                        !TryReadNonNegativeInt(values, "conditionIndex", out conditionIndex) ||
                        !TryReadNonNegativeInt(values, "batchStart", out batchStart) ||
                        !TryReadNonNegativeInt(values, "batchOffset", out batchOffset) ||
                        !TryReadNonNegativeInt(values, "completed", out completed) ||
                        !TryReadNonNegativeInt(values, "succeeded", out succeeded) ||
                        !TryReadNonNegativeInt(values, "skipped", out skipped) ||
                        !TryReadNonNegativeInt(values, "failed", out failed))
                    {
                        error = "checkpoint is missing a required field or uses an unsupported schema";
                        return false;
                    }
                    if (!string.Equals(state, "running", StringComparison.Ordinal) &&
                        !string.Equals(state, "cancelled", StringComparison.Ordinal) &&
                        !string.Equals(state, "interrupted", StringComparison.Ordinal) &&
                        !string.Equals(state, "complete", StringComparison.Ordinal))
                    {
                        error = "checkpoint state is not recognized";
                        return false;
                    }

                    double activeSeconds = 0;
                    if (schema == "2" && (!values.TryGetValue("traversal", out string traversal) || traversal != "rmb-major" ||
                        !values.TryGetValue("activeSeconds", out string duration) ||
                        !double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out activeSeconds) ||
                        double.IsNaN(activeSeconds) || double.IsInfinity(activeSeconds) || activeSeconds < 0))
                    { error = "Invalid RMB-major traversal or active duration"; return false; }
                    checkpoint = new FarPrepareAllCheckpointState
                    {
                        Schema = int.Parse(schema, CultureInfo.InvariantCulture),
                        ActiveSeconds = activeSeconds,
                        SourceEpoch = values.TryGetValue("sourceEpoch", out string sourceEpoch) ? sourceEpoch : null,
                        ArrayGeneration = values.TryGetValue("arrayGeneration", out string arrayGeneration) ? arrayGeneration : null,
                        ArrayVariant = values.TryGetValue("arrayVariant", out string arrayVariant) ? arrayVariant : null,
                        PlanHash = planHash,
                        InventoryHash = inventoryHash,
                        InventoryCount = inventoryCount,
                        BatchSize = batchSize,
                        ConditionIndex = conditionIndex,
                        BatchStart = batchStart,
                        BatchOffset = batchOffset,
                        Completed = completed,
                        Succeeded = succeeded,
                        Skipped = skipped,
                        Failed = failed,
                        State = state,
                    };
                    return true;
                }
                catch (Exception exception)
                {
                    error = exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
            }

            private static bool TryReadNonNegativeInt(
                Dictionary<string, string> values,
                string key,
                out int value)
            {
                value = 0;
                string text;
                return values.TryGetValue(key, out text) &&
                    int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                    value >= 0;
            }

            private static string SafeStateValue(string value)
            {
                return (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            }

            public static int RecoverInterruptedWrites()
            {
                try
                {
                    Directory.CreateDirectory(Root);
                    string[] files = Directory.GetFiles(Root, "*.tmp", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < files.Length; i++)
                        if (files[i].StartsWith(Root, StringComparison.OrdinalIgnoreCase)) File.Delete(files[i]);
                    return files.Length;
                }
                catch { return 0; }
            }

            public static long TotalBytes()
            {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(33,"TotalBytes"))
            {
#endif

                try
                {
                    long total = 0;
                    string[] roots = GetReadRoots();
                    for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                    {
                        if (!Directory.Exists(roots[rootIndex]))
                            continue;
                        string[] files = Directory.GetFiles(roots[rootIndex], "*.bin", SearchOption.TopDirectoryOnly);
                        for (int i = 0; i < files.Length; i++)
                            total += new FileInfo(files[i]).Length;
                    }
                    string arrayRoot=Path.Combine(Root,"array-v2");if(Directory.Exists(arrayRoot))foreach(string file in Directory.GetFiles(arrayRoot,"*",SearchOption.AllDirectories))total+=new FileInfo(file).Length;
                    string farRoot = FarSharedRoot;
                    if (Directory.Exists(farRoot))
                    {
                        string[] packedFiles = Directory.GetFiles(farRoot, "*.pak", SearchOption.TopDirectoryOnly);
                        string[] indexFiles = Directory.GetFiles(farRoot, "*.idx", SearchOption.TopDirectoryOnly);
                        for (int i = 0; i < packedFiles.Length; i++)
                            total += new FileInfo(packedFiles[i]).Length;
                        for (int i = 0; i < indexFiles.Length; i++)
                            total += new FileInfo(indexFiles[i]).Length;
                    }
                    return total;
                }
                catch { return 0; }
            
#if UNITY_EDITOR
            }
#endif
}

            public static bool TryRead(
                string job, string key, ulong inputHash,
                out byte[] payload, out bool cacheHit, out string error)
            {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(57, "Cache.ReadAndValidate"))
            {
#endif

                payload = null;
                cacheHit = false;
                error = null;
                if(PortableRuntimeV2ArrayPackStore.IsArray(job) && !LegacyArrayMode)
                {
                    byte[] envelope; string compactError=null;
                    if(arrayJobRead && owner!=null && owner.arraySession!=null)
                    {
                        if(owner.arraySession.TryRead(job,key,inputHash,out envelope) && TryDecodeArrayEnvelope(envelope,job,key,inputHash,out payload,out compactError)){cacheHit=true;return true;}
                        if(owner.arraySessionFresh){error=compactError;return false;}
                    }
                    if(PortableRuntimeV2ArrayPackStore.TryRead(Root,job,key,inputHash,out envelope,out compactError) && TryDecodeArrayEnvelope(envelope,job,key,inputHash,out payload,out compactError)){cacheHit=true;return true;}
                }
                string path = GetPath(job, key, inputHash);
                if (TryReadAtPath(path, job, key, inputHash, out payload, out cacheHit, out error))
                    return true;

                string currentError = error;
                string legacyPath = GetLegacyPath(job, key, inputHash);
                if (!string.IsNullOrEmpty(legacyPath) && File.Exists(legacyPath) &&
                    RecordIdentityMatches(legacyPath, job, key, inputHash))
                {
                    string legacyError;
                    if (TryReadAtPath(legacyPath, job, key, inputHash,
                            out payload, out cacheHit, out legacyError))
                    {
                        error = null;
                        return true;
                    }
                    error = legacyError;
                    return false;
                }

                string[] readRoots = GetReadRoots();
                for (int rootIndex = 1; rootIndex < readRoots.Length; rootIndex++)
                {
                    string[] compatiblePaths =
                    {
                        GetPathInRoot(readRoots[rootIndex], job, key, inputHash),
                        GetLegacyPathInRoot(readRoots[rootIndex], job, key, inputHash),
                    };
                    for (int pathIndex = 0; pathIndex < compatiblePaths.Length; pathIndex++)
                    {
                        string compatiblePath = compatiblePaths[pathIndex];
                        if (!File.Exists(compatiblePath) ||
                            !RecordIdentityMatches(compatiblePath, job, key, inputHash))
                            continue;
                        string compatibleError;
                        if (TryReadAtPath(compatiblePath, job, key, inputHash,
                                out payload, out cacheHit, out compatibleError))
                        {
                            error = null;
                            return true;
                        }
                        error = compatibleError;
                        return false;
                    }
                }

                error = currentError;
                return false;
            
#if UNITY_EDITOR
            }
#endif
}

            private static bool TryReadAtPath(
                string path, string job, string key, ulong inputHash,
                out byte[] payload, out bool cacheHit, out string error)
            {
                payload = null;
                cacheHit = false;
                error = null;
                if (!File.Exists(path)) return false;
                try
                {
                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (BinaryReader reader = new BinaryReader(file))
                    {
                        return ReadEnvelope(reader,job,key,inputHash,out payload,out cacheHit);
                    }
                }
                catch (Exception exception)
                {
                    error = "invalid-resume-record-recomputed:" + exception.Message;
                    // Legacy FAR records are retained for read-only recovery and
                    // forensic validation; a failed read must never purge them.
                    if (!string.Equals(job, "far", StringComparison.Ordinal) && !PortableRuntimeV2ArrayPackStore.IsArray(job))
                    {
                        try { File.Delete(path); } catch { }
                    }
                    return false;
                }
            }
            private static bool ReadEnvelope(BinaryReader reader,string job,string key,ulong inputHash,out byte[] payload,out bool cacheHit)
            {
                payload=null;cacheHit=false;
                        byte[] magic = reader.ReadBytes(Magic.Length);
                        int schema = reader.ReadInt32();
                        if (!BytesEqual(magic, Magic) || !IsSupportedCacheSchema(schema) ||
                            (PortableRuntimeV2ArrayPackStore.IsArray(job) ? ReadArrayString(reader,16) : reader.ReadString()) != job ||
                            (PortableRuntimeV2ArrayPackStore.IsArray(job) ? ReadArrayString(reader,96) : reader.ReadString()) != key || reader.ReadUInt64() != inputHash)
                            throw new InvalidDataException("Cache envelope identity/version mismatch.");
                        int length = reader.ReadInt32();
                        int uncompressedLength = schema == LegacyCacheSchema ? length : reader.ReadInt32();
                        byte encoding = schema == LegacyCacheSchema ? (byte)0 : reader.ReadByte();
                        int digestLength = reader.ReadInt32();
                        if (length < 0 || length > MaximumRecordBytes ||
                            uncompressedLength < 0 || uncompressedLength > MaximumRecordBytes ||
                            (encoding != 0 && (schema != CacheSchema || encoding != 1)) ||
                            (encoding == 0 && length != uncompressedLength) || digestLength != 32 ||
                            reader.BaseStream.Length - reader.BaseStream.Position != digestLength + length)
                            throw new InvalidDataException("Cache envelope length exceeds its bound.");
                        byte[] digest = reader.ReadBytes(digestLength);
                        byte[] encoded = reader.ReadBytes(length);
                        byte[] actual = ComputeSha256(encoded);
                        if (!BytesEqual(digest, actual)) throw new InvalidDataException("Cache payload checksum mismatch.");
                        payload = encoding == 0
                            ? encoded
                            : DecompressPayload(encoded, uncompressedLength);
                        cacheHit = true;
                        return true;
            }
            private static string ReadArrayString(BinaryReader reader,int bound)
            {
                int size=0;for(int shift=0;shift<=28;shift+=7){byte part=reader.ReadByte();if(shift==28&&(part&0xf0)!=0)throw new InvalidDataException("Array string length overflow");size|=(part&127)<<shift;if(size<0||size>bound)throw new InvalidDataException("Array envelope string bound");if((part&128)==0){byte[] bytes=reader.ReadBytes(size);if(bytes.Length!=size)throw new EndOfStreamException();return Encoding.UTF8.GetString(bytes);}}throw new InvalidDataException("Array string prefix");
            }
            private static byte[] EncodeArrayEnvelope(string job,string key,ulong inputHash,byte[] payload)
            {
                byte encoding;byte[] encoded=CompressPayload(payload,out encoding);
                using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory))
                {writer.Write(Magic);writer.Write(CacheSchema);writer.Write(job);writer.Write(key);writer.Write(inputHash);writer.Write(encoded.Length);writer.Write(payload.Length);writer.Write(encoding);writer.Write(32);writer.Write(ComputeSha256(encoded));writer.Write(encoded);writer.Flush();return memory.ToArray();}
            }
            private static bool TryDecodeArrayEnvelope(byte[] envelope,string job,string key,ulong input,out byte[] payload,out string error)
            {
                payload=null;error=null;try{using(var memory=new MemoryStream(envelope,false))using(var reader=new BinaryReader(memory)){bool hit;return ReadEnvelope(reader,job,key,input,out payload,out hit);}}catch(Exception ex){error=ex.Message;return false;}
            }
            public static bool ValidateArrayEnvelope(string job,string key,ulong input,byte[] envelope,out string error)
            {byte[] payload;return TryDecodeArrayEnvelope(envelope,job,key,input,out payload,out error);}
                        public static string ArrayPhysicalDetails()
            {
                int legacy=0,metadata=0;
                foreach(string path in Directory.GetFiles(Root,"*",SearchOption.TopDirectoryOnly))
                {
                    string name=Path.GetFileName(path);string job;
                    if(name.EndsWith(".bin",StringComparison.OrdinalIgnoreCase) &&
                       (name.StartsWith("array_",StringComparison.Ordinal)||name.StartsWith("rdbarray_",StringComparison.Ordinal)||name.StartsWith("actionarray_",StringComparison.Ordinal)||TryReadRecordJobName(path,out job)&&PortableRuntimeV2ArrayPackStore.IsArray(job)))legacy++;
                    else if(name.StartsWith("array-resume-state.txt",StringComparison.Ordinal)||name.StartsWith("latest-array-summary.txt",StringComparison.Ordinal))metadata++;
                }
                string basis=Path.Combine(Root,"array-v2");int physical=Directory.Exists(basis)?Directory.GetFiles(basis,"*",SearchOption.AllDirectories).Length:0;
                var stats=PortableRuntimeV2ArrayPackStore.GetStatistics(Root);
                return "Array storage: "+stats.LogicalRecords+" logical / "+stats.CanonicalDataFiles+" selected data files / "+stats.Bytes+" selected bytes; total physical Array files="+(physical+legacy+metadata)+" (includes "+legacy+" retained legacy files, staging/rollback and metadata).";
            }


            private static bool IsSupportedCacheSchema(int schema)
            {
                return schema == LegacyCacheSchema || schema == CacheSchema;
            }

            private static byte[] CompressPayload(byte[] payload, out byte encoding)
            {
                encoding = 0;
                if (payload.Length < 64)
                    return payload;

                using (MemoryStream stream = new MemoryStream())
                {
                    using (GZipStream compressor = new GZipStream(
                        stream, System.IO.Compression.CompressionLevel.Fastest, true))
                        compressor.Write(payload, 0, payload.Length);

                    byte[] compressed = stream.ToArray();
                    if (compressed.Length >= payload.Length)
                        return payload;

                    encoding = 1;
                    return compressed;
                }
            }

            private static byte[] DecompressPayload(byte[] encoded, int expectedLength)
            {
                byte[] payload = new byte[expectedLength];
                using (MemoryStream source = new MemoryStream(encoded, false))
                using (GZipStream decompressor = new GZipStream(source, CompressionMode.Decompress))
                {
                    int offset = 0;
                    while (offset < payload.Length)
                    {
                        int read = decompressor.Read(payload, offset, payload.Length - offset);
                        if (read <= 0)
                            throw new InvalidDataException("Compressed cache payload ended before its declared size.");
                        offset += read;
                    }

                    if (decompressor.ReadByte() != -1)
                        throw new InvalidDataException("Compressed cache payload exceeded its declared size.");
                }
                return payload;
            }

            private static bool RecordIdentityMatches(string path, string job, string key, ulong inputHash)
            {
                try
                {
                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (BinaryReader reader = new BinaryReader(file))
                    {
                        return BytesEqual(reader.ReadBytes(Magic.Length), Magic) &&
                            IsSupportedCacheSchema(reader.ReadInt32()) &&
                            (PortableRuntimeV2ArrayPackStore.IsArray(job)?ReadArrayString(reader,16):reader.ReadString()) == job &&
                            (PortableRuntimeV2ArrayPackStore.IsArray(job)?ReadArrayString(reader,96):reader.ReadString()) == key &&
                            reader.ReadUInt64() == inputHash;
                    }
                }
                catch
                {
                    return false;
                }
            }

            private static long GetPersistentStorageReserveBytes(long totalBytes)
            {
                long proportionalReserve = totalBytes > 0
                    ? totalBytes / PersistentStorageReserveFractionDenominator
                    : MaximumPersistentStorageReserveBytes;
                return Math.Min(
                    MaximumPersistentStorageReserveBytes,
                    Math.Max(MinimumPersistentStorageReserveBytes, proportionalReserve));
            }

            private static bool HasDiskWriteHeadroom(
                long availableBytes,
                long totalBytes,
                long requestedBytes,
                out long reservedBytes)
            {
                reservedBytes = GetPersistentStorageReserveBytes(totalBytes);
                if (availableBytes < 0 || totalBytes <= 0 || requestedBytes < 0 ||
                    availableBytes < reservedBytes)
                    return false;

                return requestedBytes <= availableBytes - reservedBytes;
            }

            private static string BuildInvalidFreeSpaceMessage(
                string path,
                long availableBytes,
                long totalBytes)
            {
                string diagnosticPath;
                try
                {
                    diagnosticPath = string.IsNullOrWhiteSpace(path)
                        ? "<empty>"
                        : Path.GetFullPath(path);
                }
                catch
                {
                    diagnosticPath = path ?? "<null>";
                }
                return "persistent cache volume returned invalid free-space information; path=" +
                    diagnosticPath + " availableBytes=" + availableBytes.ToString(CultureInfo.InvariantCulture) +
                    " totalBytes=" + totalBytes.ToString(CultureInfo.InvariantCulture);
            }

            private static bool TryGetPersistentStorageSpace(
                string path,
                out long availableBytes,
                out long totalBytes,
                out string error)
            {
                availableBytes = 0;
                totalBytes = 0;
                error = null;
                try
                {
#if UNITY_EDITOR
                    if (editorAvailableBytesOverride != null)
                    {
                        string editorVolumeRoot = Path.GetPathRoot(Path.GetFullPath(path));
                        if (string.IsNullOrEmpty(editorVolumeRoot))
                            return Fail("persistent cache volume could not be resolved", out error);

                        DriveInfo editorDrive = new DriveInfo(editorVolumeRoot);
                        if (!editorDrive.IsReady)
                            return Fail("persistent cache volume is not ready: " + editorVolumeRoot, out error);

                        availableBytes = editorAvailableBytesOverride(path);
                        totalBytes = editorDrive.TotalSize;
                    }
                    else
                    {
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
                        using (UnityEngine.AndroidJavaObject statFs = new UnityEngine.AndroidJavaObject(
                            "android.os.StatFs", Path.GetFullPath(path)))
                        {
                            // AvailableBytes excludes storage blocks reserved from ordinary app writes.
                            availableBytes = statFs.Call<long>("getAvailableBytes");
                            totalBytes = statFs.Call<long>("getTotalBytes");
                        }
#else
                        string volumeRoot = Path.GetPathRoot(Path.GetFullPath(path));
                        if (string.IsNullOrEmpty(volumeRoot))
                            return Fail("persistent cache volume could not be resolved", out error);

                        DriveInfo drive = new DriveInfo(volumeRoot);
                        if (!drive.IsReady)
                            return Fail("persistent cache volume is not ready: " + volumeRoot, out error);

                        availableBytes = drive.AvailableFreeSpace;
                        totalBytes = drive.TotalSize;
#endif
#if UNITY_EDITOR
                    }
#endif
                    if (availableBytes < 0 || totalBytes <= 0)
                    {
                        return Fail(BuildInvalidFreeSpaceMessage(path, availableBytes, totalBytes), out error);
                    }

                    return true;
                }
                catch (Exception exception)
                {
                    return Fail("persistent cache free-space query failed: " + exception.Message, out error);
                }
            }

            public static bool CheckFarPackWriteBudget(string path, long requestedBytes, out string error)
            {
                error = null;
                if (requestedBytes < 0)
                    return Fail("FAR pack write request is negative", out error);
                long availableBytes;
                long totalBytes;
                if (!TryGetPersistentStorageSpace(
                        string.IsNullOrWhiteSpace(path) ? FarSharedRoot : path,
                        out availableBytes, out totalBytes, out error))
                    return false;
                long reservedBytes;
                if (!HasDiskWriteHeadroom(availableBytes, totalBytes, requestedBytes, out reservedBytes))
                    return Fail(
                        "FAR pack write denied to preserve the existing persistent-storage reserve; requested=" +
                        requestedBytes.ToString(CultureInfo.InvariantCulture) +
                        " available=" + availableBytes.ToString(CultureInfo.InvariantCulture) +
                        " reserve=" + reservedBytes.ToString(CultureInfo.InvariantCulture),
                        out error);
                return true;
            }

            public static bool TryDeleteRecord(string job, string key, ulong inputHash, out string error)
            {
                if(PortableRuntimeV2ArrayPackStore.IsArray(job)){error="Legacy Array record retained for rollback";return false;}

                error = null;
                try
                {
                    string[] roots = GetReadRoots();
                    for (int i = 0; i < roots.Length; i++)
                    {
                        string path = GetPathInRoot(roots[i], job, key, inputHash);
                        if (File.Exists(path)) File.Delete(path);
                        if (i == 0 && File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                        string legacyPath = GetLegacyPathInRoot(roots[i], job, key, inputHash);
                        if (File.Exists(legacyPath) && RecordIdentityMatches(legacyPath, job, key, inputHash))
                            File.Delete(legacyPath);
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    return Fail("cache record removal failed: " + exception.Message, out error);
                }
            }

            public static bool TryWrite(string job, string key, ulong inputHash, byte[] payload, out string error)
            {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(58, "Cache.EncodeAndPublish"))
            {
#endif

                error = null;
                if (payload == null || payload.Length > MaximumRecordBytes)
                    return Fail("record exceeds " + MaximumRecordBytes + " bytes", out error);
                try
                {
                    if(PortableRuntimeV2ArrayPackStore.IsArray(job) && owner!=null && owner.arraySession!=null && !LegacyArrayMode)
                    {
                        byte[] envelope=EncodeArrayEnvelope(job,key,inputHash,payload);
                        if(!CheckFarPackWriteBudget(Root,envelope.Length+2048,out error))return false;
                        owner.arraySession.Append(job,key,inputHash,envelope);return true;
                    }
                    Directory.CreateDirectory(Root);
                    string path = GetPath(job, key, inputHash);
                    byte[] existing;
                    bool hit;
                    string readError;
                    if (TryRead(job, key, inputHash, out existing, out hit, out readError))
                        return true;

                    byte encoding;
                    byte[] encoded = CompressPayload(payload, out encoding);
                    long estimate = Magic.Length + sizeof(int) +
                        GetBinaryWriterStringSize(job) + GetBinaryWriterStringSize(key) + sizeof(ulong) +
                        sizeof(int) + sizeof(int) + sizeof(byte) + sizeof(int) + 32L + encoded.Length;
                    long availableBeforeWrite;
                    long totalStorageBytes;
                    if (!TryGetPersistentStorageSpace(
                        Root, out availableBeforeWrite, out totalStorageBytes, out error))
                        return false;

                    long reservedBeforeWrite;
                    if (!HasDiskWriteHeadroom(
                        availableBeforeWrite, totalStorageBytes, estimate, out reservedBeforeWrite))
                    {
                        return Fail(
                            "persistent cache write denied to preserve free-space reserve; requested=" +
                            estimate.ToString(CultureInfo.InvariantCulture) +
                            " available=" + availableBeforeWrite.ToString(CultureInfo.InvariantCulture) +
                            " reserve=" + reservedBeforeWrite.ToString(CultureInfo.InvariantCulture) +
                            "; existing cache records were retained",
                            out error);
                    }

                    string temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (BinaryWriter writer = new BinaryWriter(file))
                    {
                        writer.Write(Magic);
                        writer.Write(CacheSchema);
                        writer.Write(job);
                        writer.Write(key);
                        writer.Write(inputHash);
                        writer.Write(encoded.Length);
                        writer.Write(payload.Length);
                        writer.Write(encoding);
                        writer.Write(32);
                        writer.Write(ComputeSha256(encoded));
                        writer.Write(encoded);
                        writer.Flush();
                        file.Flush(true);
                    }
                    long availableAfterWrite;
                    long totalStorageAfterWrite;
                    if (!TryGetPersistentStorageSpace(
                        Root, out availableAfterWrite, out totalStorageAfterWrite, out error))
                    {
                        File.Delete(temporary);
                        return false;
                    }

                    long reservedAfterWrite;
                    if (!HasDiskWriteHeadroom(
                        availableAfterWrite, totalStorageAfterWrite, 0, out reservedAfterWrite))
                    {
                        File.Delete(temporary);
                        return Fail(
                            "persistent cache write reached the free-space reserve; temporary record discarded; " +
                            "existing cache records were retained; available=" +
                            availableAfterWrite.ToString(CultureInfo.InvariantCulture) +
                            " reserve=" + reservedAfterWrite.ToString(CultureInfo.InvariantCulture),
                            out error);
                    }
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(temporary, path);
                    byte[] verify;
                    bool verifiedHit;
                    if (!TryRead(job, key, inputHash, out verify, out verifiedHit, out error) ||
                        !BytesEqual(verify, payload))
                        return Fail("write/readback verification failed", out error);
                    return true;
                }
                catch (Exception exception)
                {
                    return Fail("cache write failed: " + exception.Message, out error);
                }
            
#if UNITY_EDITOR
            }
#endif
}

            public static void WriteSummary(RunMetrics metrics)
            {
                try
                {
                    Directory.CreateDirectory(Root);
                    string path = Path.Combine(Root, metrics.Job=="array"&&!LegacyArrayMode ? "latest-array-summary.txt" : "latest-summary.txt");
                    string temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    string body = "schema=" + CacheSchema + "\n" +
                        "job=" + metrics.Job + "\n" + "target=" + metrics.Target + "\n" +
                        "cacheScope=" + (string.IsNullOrEmpty(metrics.CacheScope) ? "default" : metrics.CacheScope) + "\n" +
                        "outcome=" + metrics.Outcome + "\n" +
                        "elapsedMs=" + metrics.ElapsedMilliseconds + "\n" +
                        "allocatedBefore=" + metrics.AllocatedBefore + "\n" +
                        "allocatedAfter=" + metrics.AllocatedAfter + "\n" +
                        "reservedBefore=" + metrics.ReservedBefore + "\n" +
                        "reservedAfter=" + metrics.ReservedAfter + "\n" +
                        "monoBefore=" + metrics.MonoBefore + "\n" + "monoAfter=" + metrics.MonoAfter + "\n" +
                        "cacheBytesBefore=" + metrics.CacheBytesBefore + "\n" +
                        "cacheBytesAfter=" + metrics.CacheBytesAfter + "\n" +
                        "outputBytes=" + metrics.OutputBytes + "\n" +
                        "farMappingsProcessed=" + metrics.FarMappingsProcessed + "\n" +
                        "farMappingsCreated=" + metrics.FarMappingsCreated + "\n" +
                        "farMappingsReused=" + metrics.FarMappingsReused + "\n" +
                        "farGeometryPayloadsGenerated=" + metrics.FarGeometryPayloadsGenerated + "\n" +
                        "farGeometryPayloadsReused=" + metrics.FarGeometryPayloadsReused + "\n" +
                        "farColorPayloadsGenerated=" + metrics.FarColorPayloadsGenerated + "\n" +
                        "farColorPayloadsReused=" + metrics.FarColorPayloadsReused + "\n" +
                        "farBytesSavedEstimate=" + metrics.FarBytesSavedEstimate + "\n" +
                        "farPackedBytes=" + metrics.FarPackedBytes + "\n" +
                        "farCacheHits=" + metrics.FarCacheHits + "\n" +
                        "farCacheMisses=" + metrics.FarCacheMisses + "\n" +
                        "farCacheFailures=" + metrics.FarCacheFailures + "\n" +
                        "farSimplificationMs=" + metrics.FarSimplificationMilliseconds + "\n" +
                        "detail=" + metrics.Detail;
                    if (metrics.StageDetails != null)
                    {
                        for (int i = 0; i < metrics.StageDetails.Count; i++)
                            body += "\nstageDetail=" + metrics.StageDetails[i];
                    }
                    File.WriteAllText(temporary, body, Encoding.UTF8);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(temporary, path);

                    // Keep the last all-inventory result separate from the
                    // rotating latest-job summary. Targeted cache checks often
                    // run after a long FAR pass; they must not erase its
                    // per-RMB outcomes needed to resume coverage work.
                    if (string.Equals(metrics.Job, "far", StringComparison.Ordinal) &&
                        string.Equals(metrics.Target, "all indexed Arena2 RMB sources", StringComparison.Ordinal))
                    {
                        string inventoryPath = Path.Combine(Root, "latest-far-inventory-summary.txt");
                        string inventoryTemporary = inventoryPath + ".tmp";
                        if (File.Exists(inventoryTemporary)) File.Delete(inventoryTemporary);
                        StringBuilder inventoryBody = new StringBuilder(body);
                        inventoryBody.Append("\nfarItemSchema=1\nfarItemCount=")
                            .Append(metrics.FarInventoryOutcomes.Count.ToString(CultureInfo.InvariantCulture));
                        for (int i = 0; i < metrics.FarInventoryOutcomes.Count; i++)
                            inventoryBody.Append("\nfarItem=").Append(i.ToString(CultureInfo.InvariantCulture))
                                .Append(';').Append(metrics.FarInventoryOutcomes[i]);
                        File.WriteAllText(inventoryTemporary, inventoryBody.ToString(), Encoding.UTF8);
                        if (File.Exists(inventoryPath)) File.Delete(inventoryPath);
                        File.Move(inventoryTemporary, inventoryPath);
                    }
                }
                catch { }
            }

#if UNITY_EDITOR
            public static bool RunChecksumAndResumeContract(out string detail)
            {
                detail = null;
                string key = "selftest_" + Guid.NewGuid().ToString("N");
                ulong inputHash = 0x1020304050607080UL;
                string path = GetPath("far", key, inputHash);
                string interrupted = Path.Combine(Root, key + ".tmp");
                string rawKey = key + "_raw";
                string legacyKey = key + "_legacy";
                ulong rawHash = inputHash + 1;
                ulong legacyHash = inputHash + 2;
                string rawPath = GetPath("array", rawKey, rawHash);
                string legacyRoot = LegacyRoot;
                string legacyPath = GetPathInRoot(
                    string.IsNullOrEmpty(legacyRoot) ? Root : legacyRoot,
                    "array", legacyKey, legacyHash);
                byte[] payload = new byte[256 * 1024];
                for (int i = 0; i < payload.Length; i++)
                    payload[i] = (byte)(i & 7);
                byte[] rawPayload = { 3, 9, 17, 33, 65, 129, 255 };
                byte[] legacyPayload = { 4, 8, 16, 32, 64 };
                try
                {
                    if (!TryWrite("far", key, inputHash, payload, out detail))
                        return false;

                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (BinaryReader reader = new BinaryReader(file))
                    {
                        if (!BytesEqual(reader.ReadBytes(Magic.Length), Magic) ||
                            reader.ReadInt32() != CacheSchema || reader.ReadString() != "far" ||
                            reader.ReadString() != key || reader.ReadUInt64() != inputHash)
                        {
                            detail = "new record did not use the current cache envelope";
                            return false;
                        }
                        int storedLength = reader.ReadInt32();
                        int originalLength = reader.ReadInt32();
                        byte encoding = reader.ReadByte();
                        if (encoding != 1 || storedLength >= originalLength || originalLength != payload.Length)
                        {
                            detail = "compressible cache payload was not stored with bounded compression";
                            return false;
                        }
                    }

                    byte[] resumed;
                    bool hit;
                    if (!TryRead("far", key, inputHash, out resumed, out hit, out detail) ||
                        !hit || !BytesEqual(payload, resumed))
                    {
                        detail = "completed record did not resume with the same payload";
                        return false;
                    }

                    if (!TryWrite("array", rawKey, rawHash, rawPayload, out detail) ||
                        !TryRead("array", rawKey, rawHash, out resumed, out hit, out detail) ||
                        !hit || !BytesEqual(rawPayload, resumed))
                    {
                        detail = "uncompressed cache payload did not round-trip";
                        return false;
                    }

                    using (FileStream file = new FileStream(rawPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (BinaryReader reader = new BinaryReader(file))
                    {
                        if (!BytesEqual(reader.ReadBytes(Magic.Length), Magic) ||
                            reader.ReadInt32() != CacheSchema || reader.ReadString() != "array" ||
                            reader.ReadString() != rawKey || reader.ReadUInt64() != rawHash)
                        {
                            detail = "small record did not use the current cache envelope";
                            return false;
                        }
                        int storedLength = reader.ReadInt32();
                        int originalLength = reader.ReadInt32();
                        byte encoding = reader.ReadByte();
                        if (encoding != 0 || storedLength != originalLength)
                        {
                            detail = "small cache payload was needlessly compressed";
                            return false;
                        }
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(legacyPath));
                    using (FileStream file = new FileStream(legacyPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (BinaryWriter writer = new BinaryWriter(file))
                    {
                        writer.Write(Magic);
                        writer.Write(LegacyCacheSchema);
                        writer.Write("array");
                        writer.Write(legacyKey);
                        writer.Write(legacyHash);
                        writer.Write(legacyPayload.Length);
                        writer.Write(32);
                        writer.Write(ComputeSha256(legacyPayload));
                        writer.Write(legacyPayload);
                        writer.Flush();
                        file.Flush(true);
                    }
                    if (!TryRead("array", legacyKey, legacyHash, out resumed, out hit, out detail) ||
                        !hit || !BytesEqual(legacyPayload, resumed))
                    {
                        detail = "legacy schema 1 cache record was not readable";
                        return false;
                    }
                    string legacyJob;
                    if (!TryReadRecordJobName(legacyPath, out legacyJob) || legacyJob != "array")
                    {
                        detail = "legacy schema 1 cache record was not classified";
                        return false;
                    }

                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        file.Position = file.Length - 1;
                        int last = file.ReadByte();
                        file.Position = file.Length - 1;
                        file.WriteByte((byte)(last ^ 0x40));
                        file.Flush(true);
                    }
                    if (TryRead("far", key, inputHash, out resumed, out hit, out detail) || hit ||
                        string.IsNullOrEmpty(detail) || detail.IndexOf("checksum", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        detail = "corrupt cache record was not rejected by its checksum";
                        return false;
                    }
                    Directory.CreateDirectory(Root);
                    File.WriteAllBytes(interrupted, new byte[] { 1, 2, 3 });
                    int recovered = RecoverInterruptedWrites();
                    if (recovered <= 0 || File.Exists(interrupted))
                    {
                        detail = "interrupted temporary record was not recovered";
                        return false;
                    }
                    detail = "compressed/raw round-trip, legacy schema 1 read/classification, checksum rejection, and interrupted-write recovery passed";
                    return true;
                }
                catch (Exception exception)
                {
                    detail = exception.GetType().Name + ":" + exception.Message;
                    return false;
                }
                finally
                {
                    try { if (File.Exists(path)) File.Delete(path); } catch { }
                    try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
                    try { if (File.Exists(rawPath)) File.Delete(rawPath); } catch { }
                    try { if (File.Exists(rawPath + ".tmp")) File.Delete(rawPath + ".tmp"); } catch { }
                    try { if (File.Exists(legacyPath)) File.Delete(legacyPath); } catch { }
                    try { if (File.Exists(legacyPath + ".tmp")) File.Delete(legacyPath + ".tmp"); } catch { }
                    try { if (File.Exists(interrupted)) File.Delete(interrupted); } catch { }
                }
            }
#endif

            private static long GetBinaryWriterStringSize(string value)
            {
                int byteCount = Encoding.UTF8.GetByteCount(value);
                long prefixBytes = 1;
                int remaining = byteCount;
                while (remaining >= 0x80)
                {
                    prefixBytes++;
                    remaining >>= 7;
                }
                return prefixBytes + byteCount;
            }

            private static string GetPath(string job, string key, ulong inputHash)
            {
                return GetPathInRoot(Root, job, key, inputHash);
            }

            private static string GetPathInRoot(string root, string job, string key, ulong inputHash)
            {
                if (job != "array" && job != "rdbarray" && job != "actionarray" && job != "far")
                    throw new ArgumentException("Unknown device cache job namespace.", "job");
                string safeJob = job + "_v2";
                string safeKey = MakeSafeBlockKey(key);
                return Path.Combine(root, safeJob + "_" + safeKey + "_" + inputHash.ToString("X16", CultureInfo.InvariantCulture) + ".bin");
            }

            private static string GetLegacyPath(string job, string key, ulong inputHash)
            {
                return GetLegacyPathInRoot(Root, job, key, inputHash);
            }

            private static string GetLegacyPathInRoot(string root, string job, string key, ulong inputHash)
            {
                if (job != "array" && job != "rdbarray" && job != "actionarray" && job != "far")
                    throw new ArgumentException("Unknown device cache job namespace.", "job");
                string legacyJob = job == "array" ? "array" : "far";
                string safeKey = MakeSafeBlockKey(key);
                return Path.Combine(root, legacyJob + "_" + safeKey + "_" +
                    inputHash.ToString("X16", CultureInfo.InvariantCulture) + ".bin");
            }

            private static byte[] ComputeSha256(byte[] value)
            {
                using (SHA256 sha = SHA256.Create()) return sha.ComputeHash(value);
            }

            private static bool BytesEqual(byte[] left, byte[] right)
            {
                if (left == null || right == null || left.Length != right.Length) return false;
                int difference = 0;
                for (int i = 0; i < left.Length; i++) difference |= left[i] ^ right[i];
                return difference == 0;
            }
        }
    }
}
#endif
