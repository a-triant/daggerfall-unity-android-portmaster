#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // One context per privately owned, inactive RMB. Never used by runtime
        // renderer acquisition or Verify/Reload. SetClimate changes materials;
        // source eligibility and exact condition identity are still checked.
        private sealed partial class FarPreparationContext : IDisposable
        {
            public GameObject Block;
            public string BlockName;
            // Renderer presence is a property of the stock block layout, not of
            // climate, season or window. Once a block is proven to contain no
            // Renderer at all, the remaining conditions can skip the decode and
            // the hierarchy scan entirely.
            public bool NoRenderersProven;
            public Mesh Source, Proxy, Candidate;
            public Mesh OwnedCombinedMesh;
            public Vector3[] ProxyVertices, ProxyNormals;
            public int[] ProxyIndices;
            public int[][] Slots;
            public string InputGeometry, GeometrySource, GeometrySourceDependency;
            public readonly Dictionary<string, string> PublishedColors = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly FarTextureAverageCache TextureAverages = new FarTextureAverageCache();
            public string ValidatedIdentity, GeometryPayloadId;
            public PortableRuntimeV2FarSharedGeometryPayload Geometry;
            public double MinimumIou;
            public long SourceBuilds, ProxyBuilds, SilhouetteChecks, WarmGeometryHits;

            public bool TryRecolor(Mesh source, Color32[] colors, out Mesh proxy, out string error)
            {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(11,"TryRecolor"))
            {
#endif

                proxy = null;
                error = null;
                if (Proxy == null || Source != source || Slots == null || Slots.Length != colors.Length)
                    return false;
                Color32[] output = new Color32[Proxy.vertexCount];
                bool[] assigned = new bool[output.Length];
                for (int slot = 0; slot < Slots.Length; slot++)
                {
                    if (colors[slot].a != 255) { error = "non-opaque FAR slot"; return false; }
                    foreach (int index in Slots[slot])
                    {
                        if (assigned[index] && !output[index].Equals(colors[slot]))
                        { error = "conflicting FAR colors on a shared vertex"; return false; }
                        output[index] = colors[slot];
                        assigned[index] = true;
                    }
                }
                for (int i = 0; i < output.Length; i++)
                    if (!assigned[i]) output[i] = new Color32(255, 255, 255, 255);
                Proxy.colors32 = output;
                proxy = Proxy;
                return true;
            
#if UNITY_EDITOR
            }
#endif
}

            public void KeepProxy(Mesh source, Mesh proxy)
            {
                ClearPhase128Geometries();
                ClearGeometry();
                if (Proxy != null) Release(Proxy);
                Source = source;
                Proxy = proxy;
                ProxyVertices = proxy.vertices;
                ProxyNormals = proxy.normals;
                ProxyIndices = proxy.GetTriangles(0, true);
                Slots = new int[source.subMeshCount][];
                for (int i = 0; i < Slots.Length; i++) Slots[i] = source.GetTriangles(i, true);
                InputGeometry = GeometrySource = GeometrySourceDependency = null;
                ProxyBuilds++;
            }

            public void ClearGeometry()
            {
                if (Candidate != null) Release(Candidate);
                Candidate = null;
                Geometry = null;
                ValidatedIdentity = GeometryPayloadId = null;
            }

            public void Dispose()
            {
                ClearPhase128Geometries();
                ClearGeometry();
                if (Proxy != null) Release(Proxy);
                if (Block != null) Release(Block);
                // MeshReader.GetCombinedMesh creates a new Mesh for this
                // private block. Cached model meshes/materials are never owned.
                if (OwnedCombinedMesh != null) Release(OwnedCombinedMesh);
                Proxy = null;
                Block = null;
                Source = null;
                OwnedCombinedMesh = null;
                ProxyVertices = ProxyNormals = null;
                ProxyIndices = null;
                PublishedColors.Clear();
                Slots = null;
            }

            private static void Release(Object item)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) { Object.DestroyImmediate(item); return; }
#endif
                Object.Destroy(item);
            }
        }

        private FarPreparationContext farPreparation;
#if UNITY_EDITOR
        // Editor qualification can advance the same production coroutine with
        // an isolated cache root and deterministic pause/cancel boundaries.
        private static Action<System.Collections.IEnumerator> editorJobScheduler;
#endif
        private string[] farPrepareAllBlockNames;
#if UNITY_EDITOR
        private static bool editorPhase124WorkerEpoch;
        private static Action<int> editorPhase124EpochTestCheckpoint;
#endif
        private string farPreparationSourceEpoch;
        private bool farPreparationInitializing;
        private readonly ActiveJobClock activeClock = new ActiveJobClock();
        private string geometryStatus = "waiting";
        private string latestOutcomeDetail = string.Empty;
        private readonly Dictionary<string, OperationJournal> operationJournals = new Dictionary<string, OperationJournal>(StringComparer.Ordinal);
        private string farPrepareAllCacheScope;
        private int journalSession;
        private string journalPath;

        public static bool TryStartFarPrepareAll(out string error)
        {
            if(owner!=null&&owner.busy){error="Another runtime cooker job is already running.";return false;}
            return TryStartFarPrepareAllInScope(null,out error);
        }

        private static bool TryStartFarPrepareAllInScope(string scope, out string error)
        {
            error = null;
            if (!Application.isPlaying) { error = "Runtime cooker jobs can only run in Play Mode or a Player."; return false; }
            if (owner == null) Install();
            if (owner == null || owner.busy) { error = "Another runtime cooker job is already running."; return false; }
            owner.ReapQuarantinedFarWorker();
            if (Interlocked.CompareExchange(ref owner.quarantinedFarWorkerTask, null, null) != null)
            { error = "A prior FAR worker has not stopped; source verification remains blocked."; return false; }
            if (!DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated)
            { error = "Validated Arena2 readers are required."; return false; }
            owner.busy = true;
            owner.farPreparationInitializing = true;
            owner.farPrepareAllCacheScope = scope;
            owner.activeCacheScope = scope;
            owner.activeJobKind = "far";
            owner.activeOperation = JobOperation.Prepare;
            owner.farPrepareAllTracked = false;
            owner.completedItems = owner.totalItems = owner.succeededItems = owner.skippedItems = owner.failedItems = 0;
            owner.latestOutcomeDetail = string.Empty;
            owner.latestStatus = "Validating FAR resume inputs";
            owner.currentResource = "Shared FAR preparation";
            owner.pauseRequested = owner.paused = owner.cancelRequested = false;
            owner.currentStage = "checking source files for safe resume";
            owner.activeClock.Start();
            owner.BeginJournalSession();
            IEnumerator initialization = owner.GuardFarPreparationInitialization();
#if UNITY_EDITOR
            if (editorJobScheduler != null) editorJobScheduler(initialization);
            else
#endif
                owner.StartCoroutine(WrapFarJobForScheduling("far", initialization));
            return true;
        }

        private IEnumerator GuardFarPreparationInitialization()
        {
            IEnumerator initialization = InitializeFarPreparationEpoch();
            try
            {
                while (true)
                {
                    bool more = false;
                    string error = null;
                    object next = null;
                    try { more = initialization.MoveNext(); if (more) next = initialization.Current; }
                    catch (Exception exception) { error = "Preparation source verification failed: " + exception.Message; }
                    if (error != null) { EndInitialization(error); yield break; }
                    if (!more) yield break;
                    yield return next;
                }
            }
            finally { (initialization as IDisposable)?.Dispose(); }
        }

        private IEnumerator InitializeFarPreparationEpoch()
        {
            // A durable RMB cursor is valid only for these exact source bytes,
            // the build, source options, and the existing policy/condition plan.
            // Stream one 64 KiB buffer and yield bounded slices for input.
            var files = new List<string>();
            string setupError = null;
            string arena2 = DaggerfallUnity.Instance.Arena2Path;
            Stopwatch slice = Stopwatch.StartNew();
            SetStage("Shared FAR preparation", "enumerating bounded resume sources");
            foreach (string path in Directory.EnumerateFiles(arena2))
            {
                string name = Path.GetFileName(path).ToUpperInvariant();
                if (name == "BLOCKS.BSA" || name == "ARCH3D.BSA" || name == "ART_PAL.COL" || name.StartsWith("TEXTURE.", StringComparison.Ordinal))
                    AddFarPreparationSource(files, path);
                if (slice.ElapsedMilliseconds >= 4 || pauseRequested || cancelRequested)
                {
                    yield return SafeCheckpoint();
                    slice.Restart();
                    if (cancelRequested) { EndInitialization("Preparation cancelled during source enumeration; prior checkpoint preserved."); yield break; }
                }
            }
            string[] optionalRoots = {
                DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement.TexturesPath,
                Path.Combine(DaggerfallWorkshop.Paths.StreamingAssetsPath, "Mods") };
            foreach (string directory in optionalRoots)
            {
                if (!Directory.Exists(directory)) continue;
                foreach (string path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
                {
                    AddFarPreparationSource(files, path);
                    if (slice.ElapsedMilliseconds >= 4 || pauseRequested || cancelRequested)
                    {
                        yield return SafeCheckpoint();
                        slice.Restart();
                        if (cancelRequested) { EndInitialization("Preparation cancelled during source enumeration; prior checkpoint preserved."); yield break; }
                    }
                }
            }
            files.Sort(StringComparer.Ordinal);
            if (files.Count == 0) { EndInitialization("Source identity inventory is empty"); yield break; }
#if UNITY_EDITOR
            PortableRuntimeV2FarCostProbe.SetSourceFiles(files.Count);
#endif
#if UNITY_EDITOR
            if (!editorPhase124WorkerEpoch)
            {
            byte[] buffer = new byte[65536];
            slice.Restart();
            using (var hash = SHA256.Create())
            {
                byte[] options = Encoding.UTF8.GetBytes("PRV2.RmbPreparation.SourceEpoch.v1|" + Application.buildGUID + "|" +
                    DaggerfallUnity.Instance.Option_CombineRMB + "|" + DaggerfallUnity.Instance.MeshReader.AddMeshTangents + "|" +
                    DaggerfallUnity.Instance.MeshReader.AddMeshLightmapUVs + "|" + QualitySettings.activeColorSpace);
                hash.TransformBlock(options, 0, options.Length, options, 0);
                for (int i = 0; i < files.Count; i++)
                {
                    SetStage(Path.GetFileName(files[i]), "checking resume source " + (i + 1) + "/" + files.Count);
                    stageCompleted = i;
                    stageTotal = files.Count;
                    FileStream stream = null;
                    try { stream = File.OpenRead(files[i]); }
                    catch (Exception exception) { setupError = exception.Message; }
                    if (stream == null) { EndInitialization("Source identity read failed: " + setupError); yield break; }
                    using (stream)
                    {
                        byte[] identity = Encoding.UTF8.GetBytes(files[i] + "|" + stream.Length + "|");
                        hash.TransformBlock(identity, 0, identity.Length, identity, 0);
                        int read;
                        do
                        {
                            read = 0;
#if UNITY_EDITOR
                            using(PortableRuntimeV2FarCostProbe.Enter(32,"SourceReadHashChunk"))
                            {
#endif
                            try { read = stream.Read(buffer, 0, buffer.Length); }
                            catch (Exception exception) { setupError = exception.Message; }
                            if (setupError != null) { EndInitialization("Source identity read failed: " + setupError); yield break; }
                            if (read > 0) hash.TransformBlock(buffer, 0, read, buffer, 0);
#if UNITY_EDITOR
                            PortableRuntimeV2FarCostProbe.CountSourceBytes(read);
                            }
#endif
                            if (slice.ElapsedMilliseconds >= 4 || pauseRequested || cancelRequested)
                            {
                                yield return SafeCheckpoint();
                                slice.Restart();
                                if (cancelRequested) { EndInitialization("Preparation cancelled during source verification; prior checkpoint preserved."); yield break; }
                            }
                        } while (read > 0);
                    }
                }
                hash.TransformFinalBlock(new byte[0], 0, 0);
                farPreparationSourceEpoch = BitConverter.ToString(hash.Hash).Replace("-", string.Empty);
            }
            }
            else
#endif
            {
                // Capture all Unity state before entering the single file/hash worker.
                byte[] options = Encoding.UTF8.GetBytes("PRV2.RmbPreparation.SourceEpoch.v1|" + Application.buildGUID + "|" +
                    DaggerfallUnity.Instance.Option_CombineRMB + "|" + DaggerfallUnity.Instance.MeshReader.AddMeshTangents + "|" +
                    DaggerfallUnity.Instance.MeshReader.AddMeshLightmapUVs + "|" + QualitySettings.activeColorSpace);
                var progress = new FarEpochProgress();
                var worker = new FarWorkerControl(this);
                lock (statusGate) activeWorker = worker;
                Task<string> task = null;
                string failure = null;
                try
                {
                    task = PortableRuntimeV2FarWorkerSignal.StartDedicated(() =>
                    {
                        try
                        {
                            return ComputeFarSourceEpoch(files, options, index =>
                            {
                                worker.Report("checking resume source bytes", index, files.Count);
                                Volatile.Write(ref progress.FileIndex, index);
                            });
                        }
                        finally { worker.Finish(); }
                    });
                }
                catch (Exception exception) { failure = "Source identity worker start failed: " + exception.Message; }
                bool quarantined = false;
                bool pausedStateSaved = false;
                try
                {
                    if (task != null)
                    {
                        bool stalled = false;
                        long cancelStarted = 0;
                        while (!task.IsCompleted)
                        {
                            if (!stalled) stalled = worker.TryCancelIfStalled();
                            if (cancelRequested && cancelStarted == 0) cancelStarted = Stopwatch.GetTimestamp();
                            bool cancellationExpired = cancelStarted != 0 &&
                                (Stopwatch.GetTimestamp() - cancelStarted) * 1000.0 / Stopwatch.Frequency >= FarWorkerCancelGraceMilliseconds;
                            if ((stalled && worker.IsStallCancellationExpired) || cancellationExpired)
                            {
                                failure = "Source identity worker did not drain after cancellation; prior checkpoint preserved.";
                                QuarantineFarWorker(task, worker, failure);
                                quarantined = true;
                                break;
                            }
                            int index = Math.Min(files.Count - 1, Math.Max(0, Volatile.Read(ref progress.FileIndex)));
                            currentResource = Path.GetFileName(files[index]);
                            if (paused && pauseRequested && !pausedStateSaved)
                            { WriteResumeCheckpoint("paused"); pausedStateSaved = true; }
                            if (!pauseRequested) pausedStateSaved = false;
                            yield return null;
                        }
                        if (!quarantined)
                        {
                            try { farPreparationSourceEpoch = task.GetAwaiter().GetResult(); }
                            catch (Exception exception) { failure = "Source identity read failed: " + exception.Message; }
                        }
                    }
                }
                finally
                {
                    if (!quarantined && task != null && !task.IsCompleted)
                    {
                        worker.Cancel();
                        QuarantineFarWorker(task, worker, "Source verification coroutine disposed; waiting for worker drain");
                        quarantined = true;
                    }
                    if (!quarantined)
                    {
                        lock (statusGate) if (ReferenceEquals(activeWorker, worker)) activeWorker = null;
                        worker.Dispose();
                    }
                }
                if (failure != null || cancelRequested)
                { EndInitialization(failure ?? "Preparation cancelled during source verification; prior checkpoint preserved."); yield break; }
                // Polling already cooperated with the engine. Only pending input
                // requires another yield; never charge worker wait as main work.
                checkpointBudget.Resume(Stopwatch.GetTimestamp());
                yield return SafeCheckpoint();
                if (cancelRequested)
                { EndInitialization("Preparation cancelled after source verification; prior checkpoint preserved."); yield break; }
            }
            double initializationSeconds = activeClock.Seconds;
            farPreparationInitializing = false;
            busy = false;
            if (!TryStartFarPrepareAllWithSourceEpoch(initializationSeconds, out string error))
                EndInitialization(error);
        }

        private sealed class FarEpochProgress { public int FileIndex; }

        // Pure managed I/O: one 64 KiB buffer, identical ordered path/length/data
        // bytes and options to the original main-thread SourceEpoch contract.
        private static string ComputeFarSourceEpoch(IList<string> files, byte[] options, Action<int> checkpoint)
        {
            byte[] buffer = new byte[65536];
            using (var hash = SHA256.Create())
            {
                hash.TransformBlock(options, 0, options.Length, options, 0);
                for (int i = 0; i < files.Count; i++)
                {
                    checkpoint?.Invoke(i);
                    using (FileStream stream = File.OpenRead(files[i]))
                    {
                        byte[] identity = Encoding.UTF8.GetBytes(files[i] + "|" + stream.Length + "|");
                        hash.TransformBlock(identity, 0, identity.Length, identity, 0);
                        int read;
                        do
                        {
#if UNITY_EDITOR
                            editorPhase124EpochTestCheckpoint?.Invoke(i);
#endif
                            checkpoint?.Invoke(i);
#if UNITY_EDITOR
                            using (PortableRuntimeV2FarCostProbe.Enter(32, "SourceReadHashChunk"))
                            {
#endif
                            read = stream.Read(buffer, 0, buffer.Length);
                            if (read > 0) hash.TransformBlock(buffer, 0, read, buffer, 0);
#if UNITY_EDITOR
                            PortableRuntimeV2FarCostProbe.CountSourceBytes(read);
                            }
#endif
                        } while (read > 0);
                    }
                }
                checkpoint?.Invoke(files.Count);
                hash.TransformFinalBlock(new byte[0], 0, 0);
                return BitConverter.ToString(hash.Hash).Replace("-", string.Empty);
            }
        }

        private void EndInitialization(string error)
        {
            activeClock.Stop();
            farPreparationInitializing = false;
            busy = false;
            paused = pauseRequested = false;
            currentStage = "preparation stopped before traversal";
            latestStatus = error;
            latestOutcomeDetail = error;
            AddJournal(error);
        }

        private static void AddFarPreparationSource(List<string> files, string path)
        {
            if (files.Count >= 10000)
                throw new InvalidOperationException("Source identity inventory exceeds its 10,000-file bound");
            files.Add(path);
        }

        private sealed partial class FarTextureAverageCache
        {
            private sealed class FileIdentity
            {
                public long Length, Written;
                public string Fingerprint;
            }
            // Texture files are immutable during a session; the (length, mtime)
            // pair still detects a replacement. Sharing the fingerprints and
            // averages across RMB contexts avoids re-hashing the same texture
            // and palette once per block. Bounds keep the working set small.
            private const int MaximumSharedIdentities = 1024;
            private const int MaximumSharedAverages = 8192;
            private static readonly object SharedGate = new object();
            private static readonly Dictionary<string, FileIdentity> sharedFiles =
                new Dictionary<string, FileIdentity>(StringComparer.Ordinal);
            private static readonly Dictionary<string, Color32> sharedAverages =
                new Dictionary<string, Color32>(StringComparer.Ordinal);
            public long Decodes, Hits;
            private string Identify(string path)
            {
#if UNITY_EDITOR
                using(PortableRuntimeV2FarCostProbe.Enter(43,"Condition.TextureFileIdentity"))
                {
#endif
#if UNITY_EDITOR
                Interlocked.Increment(ref editorPhase128IdentityReads);
#endif
                FileInfo file = new FileInfo(path);
                bool exists = file.Exists;
                long length = exists ? file.Length : -1, written = exists ? file.LastWriteTimeUtc.Ticks : 0;
                lock (SharedGate)
                {
                    if (sharedFiles.TryGetValue(path, out FileIdentity known) &&
                        known.Length == length && known.Written == written)
                        return known.Fingerprint;
                }
                string fingerprint = "missing";
                if (exists)
                    using (var stream = File.OpenRead(path))
                    using (var sha = SHA256.Create()) fingerprint = BitConverter.ToString(sha.ComputeHash(stream));
                lock (SharedGate)
                {
                    if (sharedFiles.Count < MaximumSharedIdentities)
                        sharedFiles[path] = new FileIdentity { Length = length, Written = written, Fingerprint = fingerprint };
                }
                return fingerprint;
#if UNITY_EDITOR
                }
#endif
            }
            public bool TryAverage(string arena2, int archive, int record, out Color32 color, out bool reused, out string error)
            {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(12,"TryAverage"))
            {
#endif

                reused = false; color = default(Color32); error = null;
                string key;
                try
                {
                    string texture = Path.Combine(arena2, DaggerfallConnect.Arena2.TextureFile.IndexToFileName(archive));
                    string palette = Path.Combine(arena2, "ART_PAL.COL");
                    if(GroupFarTextureIdentity&&conditionIdentities!=null)
                        key=texture+"|"+IdentifyForCondition(texture)+"|"+IdentifyForCondition(palette)+"|"+record+"|"+QualitySettings.activeColorSpace;
                    else
                    key = texture + "|" + Identify(texture) + "|" + Identify(palette) + "|" + record + "|" + QualitySettings.activeColorSpace;
                }
                catch (Exception exception) { error = "FAR texture identity: " + exception.Message; return false; }
                lock (SharedGate)
                {
                    if (sharedAverages.TryGetValue(key, out color)) { reused = true; Hits++; return true; }
                }
                Decodes++;
                if (!TryAverageTextureColorSequential(arena2, archive, record, out color, out error)) return false;
                lock (SharedGate)
                {
                    if (sharedAverages.Count < MaximumSharedAverages) sharedAverages[key] = color;
                }
                return true;
            
#if UNITY_EDITOR
            }
#endif
}
        }

        // Stopwatch is monotonic and safe at worker acknowledgement boundaries.
        // The lock makes Resume/cancel and worker pause acknowledgement idempotent.
        internal sealed class ActiveJobClock
        {
            private readonly object gate = new object();
            private long started, pausedAt, pausedTicks;
            private double accumulated;
            private bool running, isPaused;
            public void Start(double savedSeconds = 0)
            {
                lock (gate)
                {
                    accumulated = Math.Max(0, savedSeconds);
                    started = Stopwatch.GetTimestamp();
                    pausedAt = pausedTicks = 0;
                    running = true;
                    isPaused = false;
                }
            }
            public void Pause()
            {
                lock (gate) if (running && !isPaused)
                { pausedAt = Stopwatch.GetTimestamp(); isPaused = true; }
            }
            public void Resume()
            {
                lock (gate) if (running && isPaused)
                { pausedTicks += Stopwatch.GetTimestamp() - pausedAt; isPaused = false; }
            }
            public double Seconds
            {
                get { lock (gate) return accumulated + (running
                    ? Math.Max(0L, (isPaused ? pausedAt : Stopwatch.GetTimestamp()) - started - pausedTicks) / (double)Stopwatch.Frequency : 0); }
            }
            public void Stop()
            {
                lock (gate) { accumulated = Seconds; running = false; isPaused = false; }
            }
        }

        private void AddJournal(string message)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(15,"AddJournal"))
            {
#endif

            string key = OperationJournalKey(activeJobKind, activeOperation.ToString(), activeCacheScope);
            OperationJournal journal = GetOperationJournal(key);
            string line = DateTime.Now.ToString("HH:mm:ss") + "  [" + key + " #" + journalSession + "] " + message;
            journal.Add(line);
            long writeStarted = Stopwatch.GetTimestamp();
            try
            {
                if (journalPath == null)
                {
                    Directory.CreateDirectory(PocCache.Root);
                    journalPath = Path.Combine(PocCache.Root, "preparation-journal-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".log");
                }
                File.AppendAllText(journalPath, line + "\n", Encoding.UTF8);
            }
            catch (Exception exception) { latestDetail = "Journal write failed: " + exception.Message; }
            finally { journalWriteCalls++; journalWriteTicks += Stopwatch.GetTimestamp() - writeStarted; }
        
#if UNITY_EDITOR
            }
#endif
}

        public static string GetPreparationJournal(out int version, out int dropped)
        {
            return GetPreparationJournal(owner == null ? null : owner.activeJobKind,
                owner == null ? null : owner.activeOperation.ToString(), owner == null ? null : owner.activeCacheScope,
                out version, out dropped);
        }

        public static string GetPreparationJournal(string kind, string operation, string scope, out int version, out int dropped)
        {
            version = dropped = 0;
            if (owner == null || !owner.operationJournals.TryGetValue(OperationJournalKey(kind, operation, scope), out OperationJournal journal))
                return string.Empty;
            version = journal.Version; dropped = journal.Dropped;
            return journal.Text;
        }

        private bool TryUsePreparedCandidate(FarSharedContext context, Mesh proxy,
            out FarRecord record, out Mesh candidate, out PortableRuntimeV2FarSharedGeometryPayload geometry)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(13,"TryUsePreparedCandidate"))
            {
#endif

            record = null; candidate = null; geometry = null;
            var prepared = farPreparation;
            if (prepared == null || prepared.Candidate == null || prepared.Geometry == null ||
                prepared.ValidatedIdentity != context.GeometryIdentity || prepared.GeometryPayloadId == null)
                return false;
            if (!PortableRuntimeV2FarSharedResourceCodec.TryRecolor(prepared.Geometry, proxy.colors32, out Color32[] colors, out string error))
                return false;
            // Geometry is retained, private, immutable, and already passed every
            // gate. Only the exact Color32 stream and its hash change here.
            candidate = prepared.Candidate;
            candidate.colors32 = colors;
            geometry = prepared.Geometry;
            record = new FarRecord { InputMeshHash = context.InputMeshHash,
                CandidateMeshHash = ComputeMeshHashStreams(geometry.Vertices, geometry.Normals, colors, geometry.Indices),
                VertexCount = geometry.VertexCount, TriangleCount = geometry.TriangleCount,
                Vertices = geometry.Vertices, Normals = geometry.Normals, Colors = colors, Indices = geometry.Indices,
                Bounds = geometry.Bounds, ColorSourceIndices = geometry.ColorSourceIndices,
                EdgeCollapses = geometry.EdgeCollapses, BoundaryEdgeCollapses = geometry.BoundaryEdgeCollapses,
                TargetTriangles = geometry.TargetTriangles, TargetTriangleOverrun = geometry.TargetTriangleOverrun,
                EdgeScaleDenominator = geometry.EdgeScaleDenominator, TargetTriangleRatio = geometry.TargetTriangleRatio };
            prepared.WarmGeometryHits++;
            return true;
        
#if UNITY_EDITOR
            }
#endif
}

        private static bool TryPublishPreparedColors(FarSharedContext context,
            FarPreparationContext prepared, Mesh candidate, ulong candidateHash,
            out bool colorReused, out long bytesWritten, out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(14,"TryPublishPreparedColors"))
            {
#endif

            colorReused = false; bytesWritten = 0;
            context.Trace?.Mark(ConditionBoundary.PayloadStarted);
            string root = context.CacheRoot ?? PocCache.FarSharedRoot;
            Color32[] colors = candidate.colors32;
            string colorFingerprint = PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(colors);
            string colorId;
            error = null;
            if (prepared.PublishedColors.TryGetValue(colorFingerprint, out colorId)) colorReused = true;
            else
            {
                if (!PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(colors, out byte[] bytes, out error)) return false;
                if (!PortableRuntimeV2FarPackStore.TryWritePayload(root, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                    bytes, PocCache.CheckFarPackWriteBudget, out colorId, out colorReused, out long payloadBytes, out error)) return false;
                bytesWritten += payloadBytes;
                if (prepared.PublishedColors.Count < 60) prepared.PublishedColors[colorFingerprint] = colorId;
            }
            context.Trace?.Mark(ConditionBoundary.PayloadDone);
            if (!PortableRuntimeV2FarPackStore.TryWriteMapping(root, context.MappingId, prepared.GeometryPayloadId, colorId,
                context.SourceFingerprint, context.PolicyFingerprint, context.InputColorFingerprint,
                context.Climate, context.Season, context.WindowStyle, context.InputMeshHash, candidateHash,
                PocCache.CheckFarPackWriteBudget, out long indexBytes, out error)) return false;
            bytesWritten += indexBytes;
            return true;
        
#if UNITY_EDITOR
            }
#endif
}
    }
}
#endif
