#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // One bounded compute lane overlaps main-thread preparation and a single
        // ordered pure-I/O publisher. Editor retains the measured comparison modes.
#if UNITY_EDITOR
        private static readonly List<long[]> editorConditionPipelineRuns=new List<long[]>();
        private static int editorFarConditionWorkers;
        private static Action editorConditionOutcome;
        private static Action<int> editorConditionWorkerTestCheckpoint;
        private static bool editorPhase126AsyncPublication;
        private static int editorPhase126Capacity;
        private static Action<string,int> editorPhase126StageCheckpoint;
#else
        private const int editorFarConditionWorkers=1;
        private const bool editorPhase126AsyncPublication=true;
        private const int editorPhase126Capacity=4;
#endif
        private static int FarConditionWorkersForCurrentJob
        {
            get
            {
#if UNITY_EDITOR
                return Math.Max(1,editorFarConditionWorkers);
#else
                return 1;
#endif
            }
        }
        private ConditionPipeline editorConditionPipeline;
        private static int editorPhase126LiveComputeThreads, editorPhase126LiveWriterThreads;
        private bool editorPhase126WriterAcknowledging, editorPhase126ForegroundResume;
        private static bool UseFarConditionPipeline
        {
            get
            {
#if UNITY_EDITOR
                return editorFarConditionWorkers>=2||editorPhase126AsyncPublication;
#else
                return ProductionFarPipelineEnabled(Environment.GetEnvironmentVariable("DFU_FAR_SERIAL"));
#endif
            }
        }
        private static bool ProductionFarPipelineEnabled(string serialOverride)
        {return !string.Equals(serialOverride,"1",StringComparison.Ordinal);}
        private static double ConditionThreadCpuMilliseconds()
        {
#if UNITY_EDITOR
            return EditorThreadCpuMilliseconds();
#else
            return 0d;
#endif
        }
        private sealed class ConditionSnapshot
        {
            public string Block;
            public FarSharedContext Context;
            public PortableRuntimeV2FarSharedGeometryPayload Geometry;
            public Vector3[] Vertices, Normals;
            public int[] Indices;
            public int[][] Slots;
            public Color32[] MaterialColors;
            public ConditionTrace Trace;
            public ConditionPublication Publication;
            public string GeometryPayloadId;
        }
        private sealed class ConditionResult
        {
            public ConditionSnapshot Input;
            public byte[] ColorBytes;
            public string ColorFingerprint, Error;
            public ulong CandidateHash;
            public bool DurablePublished, StopAfterAcknowledgement, ReusedColor;
            public long WrittenBytes;
            public string PublicationWarning;
            public long CompletedAt;
        }
        private sealed class ConditionPublication
        {
            public FarPrepareAllCheckpointState Checkpoint;
            public ActiveJobClock Clock;
            public string Root, ScopedRoot, SharedRoot, Scope, GeometryId;
            public PublicationWriteBudget Budget;
            public int ItemCompleted, ItemTotal;
        }
        private sealed class ConditionPipeline : IDisposable
        {
            private readonly PortableRuntimeV2RuntimeCookerPoc host;
            private readonly object gate=new object();
            private readonly int admissionThread=Thread.CurrentThread.ManagedThreadId;
            private readonly Queue<ConditionSnapshot> queue=new Queue<ConditionSnapshot>();
            private readonly Queue<ConditionSnapshot> order=new Queue<ConditionSnapshot>();
            private readonly Queue<ConditionSnapshot> publicationOrder=new Queue<ConditionSnapshot>();
            private readonly Dictionary<ConditionSnapshot,ConditionResult> done=new Dictionary<ConditionSnapshot,ConditionResult>();
            private readonly Dictionary<ConditionSnapshot,ConditionResult> published=new Dictionary<ConditionSnapshot,ConditionResult>();
            private readonly Dictionary<string,string> publishedColors=new Dictionary<string,string>(StringComparer.Ordinal);
            private readonly List<Task> workers=new List<Task>();
            private readonly ConditionMemoStore phase128Memo=new ConditionMemoStore();
            private Task writer;
            private readonly int count;
            public readonly Action<ConditionResult> Committed;
            public readonly bool AsyncPublication;
            private bool stopped, paused, disposed, publishing;
            private int active, parked;
            private long workerIdleTicks,writerIdleTicks,writerTicks,workerCpuMicroseconds,writerCpuMicroseconds,orderedWaitTicks;
            private int writerJobs,peakQueue;
            public int PeakActive, PeakOutstanding, Finished;
            public int Capacity {get{int maximum=4;
#if UNITY_EDITOR
                if(editorPhase128ExtendedQueue)maximum=8;
#endif
                return AsyncPublication&&editorPhase126Capacity>=2?Math.Min(maximum,editorPhase126Capacity):count+1;}}
            public int Outstanding {get{lock(gate)return order.Count;}}
            public bool IsQuiescent {get{lock(gate)return active==parked&&!publishing;}}
            public ConditionPipeline(PortableRuntimeV2RuntimeCookerPoc host,int count,Action<ConditionResult> committed)
            {
                if(count<1||count>3||(count==1&&!editorPhase126AsyncPublication))throw new ArgumentOutOfRangeException("count");
                this.host=host;this.count=count;Committed=committed;AsyncPublication=host!=null&&editorPhase126AsyncPublication;
#if UNITY_EDITOR
                if(AsyncPublication)
                {
                    string root=Path.GetFullPath(PocCache.Root),allowed=Path.GetFullPath("reports/Phase126")+Path.DirectorySeparatorChar;
                    if(!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Phase126 writer requires an isolated PC qualification root");
                }
#endif
            }
            public void Enqueue(ConditionSnapshot input)
            {if(!TryEnqueue(input,out string error))throw new IOException(error);}
            public bool TryEnqueue(ConditionSnapshot input,out string error)
            {
                error=null;
                if(Thread.CurrentThread.ManagedThreadId!=admissionThread)throw new InvalidOperationException("FAR admission must remain on its Unity thread");
                lock(gate)
                {
                    if(stopped||paused){error=stopped?"Condition pipeline is stopping":"Condition pipeline is paused";return false;}
                    if(order.Count>=Capacity)throw new InvalidOperationException("Condition pipeline admission refused");
                    if(AsyncPublication)
                    {
                        var publication=host.CaptureConditionPublication(order.Count);
                        publication.SharedRoot=input.Context.CacheRoot;
                        publication.GeometryId=input.GeometryPayloadId??publication.GeometryId;
                        long maximumRequests=PortableRuntimeV2FarPackStore.MaximumColorPublicationBudget(checked(8+input.Geometry.VertexCount*4));
                        publication.Budget=new PublicationWriteBudget(publication.SharedRoot,maximumRequests);
                        long reserved=0;foreach(var pending in order)reserved=checked(reserved+pending.Publication.Budget.Reservation);
                        if(!PocCache.TryCaptureFarPublicationBudget(publication.SharedRoot,reserved,publication.Budget.Reservation,out error))return false;
                        input.Publication=publication;
                        if(workers.Count==0)foreach(var color in host.farPreparation.PublishedColors)publishedColors[color.Key]=color.Value;
                        publicationOrder.Enqueue(input);
                    }
                    input.Trace?.Mark(ConditionBoundary.InputReady);input.Trace?.Mark(ConditionBoundary.Queued);
                    queue.Enqueue(input);order.Enqueue(input);PeakOutstanding=Math.Max(PeakOutstanding,order.Count);peakQueue=Math.Max(peakQueue,queue.Count);
                    if(workers.Count==0)
                    {
                        for(int i=0;i<count;i++)workers.Add(Task.Factory.StartNew(Loop,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default));
                        if(AsyncPublication)writer=Task.Factory.StartNew(PublishLoop,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                    }
                    Monitor.PulseAll(gate);
                }
                return true;
            }
            public void RequestPause(){lock(gate){paused=true;Monitor.PulseAll(gate);}}
            public void Resume(){lock(gate){paused=false;Monitor.PulseAll(gate);}}
            public void Cancel(){lock(gate){stopped=true;paused=false;Monitor.PulseAll(gate);}}
            private void Checkpoint()
            {
                lock(gate)
                {
                    if(stopped)throw new OperationCanceledException();
                    if(!paused)return;
                    parked++;
                    try {while(paused&&!stopped)Monitor.Wait(gate);}
                    finally {parked--;}
                    if(stopped)throw new OperationCanceledException();
                }
            }
            private void Loop()
            {
                Interlocked.Increment(ref editorPhase126LiveComputeThreads);
                try
                {

                while(true)
                {
                    ConditionSnapshot input;
                    lock(gate)
                    {
                        long wait=Stopwatch.GetTimestamp();
                        while(!stopped&&(paused||queue.Count==0))Monitor.Wait(gate);
                        workerIdleTicks+=Stopwatch.GetTimestamp()-wait;
                        if(stopped)return;
                        input=queue.Dequeue();active++;PeakActive=Math.Max(PeakActive,active);
                    }
                    var result=new ConditionResult{Input=input};double cpu=ConditionThreadCpuMilliseconds();
                    input.Trace?.Mark(ConditionBoundary.WorkerStarted);
                    if(input.Trace!=null)input.Trace.WorkerThread=Thread.CurrentThread.ManagedThreadId;
                    try
                    {
#if UNITY_EDITOR
                        editorConditionWorkerTestCheckpoint?.Invoke(input.Context.Climate);
#endif
#if UNITY_EDITOR
                        editorPhase126StageCheckpoint?.Invoke("compute",input.Trace==null?-1:input.Trace.Ordinal);
#endif
                        if(ReuseFarConditionComputation)ComputeConditionWithReuse(result,Checkpoint,phase128Memo);
                        else
                        ComputeCondition(result,Checkpoint);
                    }
                    catch(OperationCanceledException){result.Error="cancelled";}
                    catch(Exception ex){result.Error=ex.GetType().Name+": "+ex.Message;}
                    finally
                    {
                        input.Trace?.Mark(ConditionBoundary.WorkerDone);
                        double usedCpu=Math.Max(0d,ConditionThreadCpuMilliseconds()-cpu);
                        if(input.Trace!=null)input.Trace.WorkerCpuMs=usedCpu;
                        Interlocked.Add(ref workerCpuMicroseconds,(long)(usedCpu*1000d));
                        result.CompletedAt=Stopwatch.GetTimestamp();
                        lock(gate){active--;done.Add(input,result);Finished++;Monitor.PulseAll(gate);}
                    }
                }
            
                }
                finally { Interlocked.Decrement(ref editorPhase126LiveComputeThreads); }
            }
            private void PublishLoop()
            {
                Interlocked.Increment(ref editorPhase126LiveWriterThreads);
                try
                {

                while(true)
                {
                    ConditionResult result;
                    lock(gate)
                    {
                        long wait=Stopwatch.GetTimestamp();
                        while(!stopped&&(paused||publicationOrder.Count==0||!done.ContainsKey(publicationOrder.Peek())))Monitor.Wait(gate);
                        writerIdleTicks+=Stopwatch.GetTimestamp()-wait;
                        if(stopped)return;
                        var input=publicationOrder.Dequeue();result=done[input];done.Remove(input);publishing=true;
                    }
                    long start=Stopwatch.GetTimestamp();double cpu=ConditionThreadCpuMilliseconds();bool discard=false;
                    try
                    {
#if UNITY_EDITOR
                        editorPhase126StageCheckpoint?.Invoke("pending-publication",result.Input.Trace==null?-1:result.Input.Trace.Ordinal);
#endif
                        lock(gate){if(stopped){discard=true;return;}orderedWaitTicks+=Math.Max(0,start-result.CompletedAt);}
                        if(result.Error==null)PublishConditionResult(result,publishedColors);
                    }
                    catch(Exception ex)
                    {
                        string error=ex.GetType().Name+": "+ex.Message;
                        // A durable checkpoint cannot be retracted by a later diagnostic/IO failure.
                        if(result.DurablePublished){result.PublicationWarning=error;result.StopAfterAcknowledgement=true;}
                        else result.Error=error;
                    }
                    finally
                    {
                        lock(gate)
                        {
                            publishing=false;writerJobs++;writerTicks+=Stopwatch.GetTimestamp()-start;
                            writerCpuMicroseconds+=(long)((ConditionThreadCpuMilliseconds()-cpu)*1000);
                            if(!discard)published[result.Input]=result;
                            if(result.Error!=null||result.StopAfterAcknowledgement){stopped=true;paused=false;}
                            Monitor.PulseAll(gate);
                        }
                    }
                }
            
                }
                finally { Interlocked.Decrement(ref editorPhase126LiveWriterThreads); }
            }
            public bool TryTake(out ConditionResult result)
            {
                lock(gate)
                {
                    result=null;var completed=AsyncPublication?published:done;
                    if(order.Count==0||!completed.TryGetValue(order.Peek(),out result))return false;
                    completed.Remove(order.Dequeue());return true;
                }
            }
            public void DrainAcknowledgements()
            {if(AsyncPublication)while(TryTake(out var result))Committed(result);}
            public void ForegroundResume(Action write)
            {
                lock(gate)
                {
                    // Main-thread status writes share the writer's ownership lock.
                    // If an atomic write is in flight, its acknowledgement/final teardown
                    // will publish the accurate durable state instead of racing its .tmp.
                    if(publishing)return;
                    DrainAcknowledgements();write();
                }
            }
            public void Dispose()
            {
                if(disposed)return;disposed=true;Cancel();Task.WaitAll(workers.ToArray());writer?.Wait();
                // Include the atomic publication already in flight when Cancel was requested.
                DrainAcknowledgements();
#if UNITY_EDITOR
                lock(editorConditionPipelineRuns)if(editorConditionPipelineRuns.Count<128)editorConditionPipelineRuns.Add(new long[]{count,PeakActive,PeakOutstanding,Finished,AsyncPublication?1:0,peakQueue,writerJobs,writerTicks,writerCpuMicroseconds,writerIdleTicks,workerIdleTicks,orderedWaitTicks});
#endif
                lock(gate){queue.Clear();order.Clear();done.Clear();published.Clear();publicationOrder.Clear();}
            }
        }
        private ConditionPublication CaptureConditionPublication(int pending)
        {
            if(!farPrepareAllActive||!farPrepareAllTracked||farPrepareAllConditions==null)throw new InvalidOperationException("Ordered publication requires the tracked RMB-major coordinator");
            int next=farPrepareAllConditionIndex+pending+1;
            return new ConditionPublication
            {
                Root=PocCache.Root,ScopedRoot=PocCache.ScopeRoot(farPrepareAllCacheScope),Scope=farPrepareAllCacheScope,GeometryId=farPreparation.GeometryPayloadId,Clock=activeClock,
                ItemCompleted=completedItems+pending+1,ItemTotal=totalItems,
                Checkpoint=new FarPrepareAllCheckpointState
                {
                    Schema=2,SourceEpoch=farPreparationSourceEpoch,PlanHash=farPrepareAllPlanHash,InventoryHash=farPrepareAllInventoryHash,
                    ArrayGeneration=farPrepareAllArrayGeneration,ArrayVariant=farPrepareAllArrayVariant,
                    InventoryCount=farPrepareAllInventoryCount,BatchSize=farPrepareAllBatchSize,
                    ConditionIndex=next%farPrepareAllConditions.Count,BatchStart=farPrepareAllBatchStart+next/farPrepareAllConditions.Count,
                    BatchOffset=farPrepareAllBatchOffset,Completed=farPrepareAllCompleted+pending+1,Succeeded=farPrepareAllSucceeded+pending+1,
                    Skipped=farPrepareAllSkipped,Failed=farPrepareAllFailed,State="running"
                }
            };
        }
        private static void PublishConditionResult(ConditionResult result,Dictionary<string,string> colors)
        {
            var input=result.Input;var context=input.Context;var publication=input.Publication;
            if(!string.Equals(context.CacheRoot,publication.SharedRoot,StringComparison.Ordinal))throw new InvalidOperationException("Publication root ownership changed");
            input.Trace?.Mark(ConditionBoundary.LookupDone);input.Trace?.Mark(ConditionBoundary.PayloadStarted);
            if(!colors.TryGetValue(result.ColorFingerprint,out string colorId))
            {
                if(!PortableRuntimeV2FarPackStore.TryWritePayload(context.CacheRoot,PortableRuntimeV2FarPackStore.ColorsPayloadKind,result.ColorBytes,publication.Budget.Check,out colorId,out result.ReusedColor,out long bytes,out string error))throw new IOException(error);
                result.WrittenBytes+=bytes;if(colors.Count<60)colors[result.ColorFingerprint]=colorId;
            }
            else result.ReusedColor=true;
            input.Trace?.Mark(ConditionBoundary.PayloadDone);
            if(!PortableRuntimeV2FarPackStore.TryWriteMapping(context.CacheRoot,context.MappingId,publication.GeometryId,colorId,context.SourceFingerprint,context.PolicyFingerprint,context.InputColorFingerprint,
                context.Climate,context.Season,context.WindowStyle,context.InputMeshHash,result.CandidateHash,publication.Budget.Check,out long indexBytes,out string mappingError))throw new IOException(mappingError);
            /* Publish the source-map shortcut with the mapping.  Without this
             * the runtime fast path can only resolve blocks whose mapping was
             * already hit once, so a full cook leaves most blocks stock. */
            try
            {
                PortableRuntimeV2FarPackStore.AppendSourceMapping(
                    context.CacheRoot, context.SourceKeyA, context.SourceKeyB,
                    context.MappingId);
            }
            catch { }
            result.WrittenBytes+=indexBytes;input.Trace?.Mark(ConditionBoundary.MappingCommitted);
#if UNITY_EDITOR
            editorPhase126StageCheckpoint?.Invoke("mapping-durable",input.Trace==null?-1:input.Trace.Ordinal);
#endif
            publication.Checkpoint.ActiveSeconds=publication.Clock.Seconds;
            bool checkpointWritten=PocCache.TryPublishFarPrepareAllCheckpointAtRoot(publication.Checkpoint,publication.ScopedRoot,out bool checkpointPublished,out string checkpointError);
            result.DurablePublished=checkpointPublished;
            if(checkpointPublished)input.Trace?.Mark(ConditionBoundary.CheckpointDone);
            if(!checkpointWritten)throw new IOException(checkpointError);
#if UNITY_EDITOR
            editorPhase126StageCheckpoint?.Invoke("checkpoint-durable",input.Trace==null?-1:input.Trace.Ordinal);
#endif
            if(!PocCache.TryWriteResumeStateAtRoot(publication.Root,"far","Prepare",publication.ItemCompleted,publication.ItemTotal,input.Block+".RMB","candidate validation complete","candidate cache record checksum and runtime validation passed","running",publication.Scope,out string resumeError))throw new IOException(resumeError);
            // Existing resume writes warn rather than return errors; detect a stale acknowledgement here.
#if UNITY_EDITOR
            long phase128Readback=Phase128PublicationStart();
#endif
            string state=File.ReadAllText(Path.Combine(publication.Root,"resume-state.txt"));
            if(state.IndexOf("completed="+publication.ItemCompleted.ToString(CultureInfo.InvariantCulture)+"\n",StringComparison.Ordinal)<0||state.IndexOf("resource="+input.Block+".RMB\n",StringComparison.Ordinal)<0)throw new IOException("Global resume acknowledgement did not match durable publication");
#if UNITY_EDITOR
            Phase128PublicationMark(12,ref phase128Readback);
#endif
        }
        private static bool ConditionSnapshotsFit(int vertices,int workers)
        {return vertices>0&&workers>=2&&workers<=3&&(long)vertices*48*(workers+1)<=4*1024*1024;}
        private bool TryCaptureConditionSnapshot(string block,Mesh source,Material[] materials,int[] keys,DaggerfallMesh mesh,
            int archives,bool archiveCap,ulong windowMask,Color32[] colors,string scope,out ConditionSnapshot snapshot)
        {
            if(ReuseValidatedFarGeometry)return TryCapturePhase128Variant(block,source,materials,keys,mesh,archives,archiveCap,windowMask,colors,scope,out snapshot);
            snapshot=null;var prepared=farPreparation;
            if(prepared==null||prepared.Source!=source||prepared.Proxy==null||prepared.Geometry==null||prepared.Slots==null||prepared.Slots.Length!=colors.Length)return false;
            // This bound includes all in-flight transient/output color arrays, not just snapshots.
#if UNITY_EDITOR
            if(editorPhase128ExtendedQueue)
            {
                int vertices=Math.Max(prepared.ProxyVertices.Length,prepared.Geometry.VertexCount);
                if(!Phase128CapacityFits(vertices,editorConditionPipeline.Capacity))return false;
            }
            else
#endif
            if(!ConditionSnapshotsFit(Math.Max(prepared.ProxyVertices.Length,prepared.Geometry.VertexCount),Math.Max(2,editorPhase126AsyncPublication&&editorPhase126Capacity>=2?Math.Min(3,editorPhase126Capacity-1):FarConditionWorkersForCurrentJob)))return false;
            float[] ratios=archives>8?ComplexFarTargetTriangleRatios:OrdinaryFarTargetTriangleRatios;
            if(!TryCreateFarSharedContextCore(block,source,materials,keys,archives,archiveCap,windowMask,mesh,prepared.Proxy,ratios,1,out var context,out _,prepared)||
                context.GeometryIdentity!=prepared.ValidatedIdentity||prepared.GeometryPayloadId==null)
            {
#if UNITY_EDITOR
                Interlocked.Increment(ref editorPhase128ContextMisses);
#endif
                return false;
            }
            context.CacheRoot=PocCache.GetFarSharedRoot(scope);
            snapshot=new ConditionSnapshot{Block=block,Context=context,Geometry=prepared.Geometry,GeometryPayloadId=prepared.GeometryPayloadId,Vertices=prepared.ProxyVertices,Normals=prepared.ProxyNormals,
                Indices=prepared.ProxyIndices,Slots=prepared.Slots,MaterialColors=colors};return true;
        }
        private static void ComputeCondition(ConditionResult result,Action checkpoint)
        {
            var input=result.Input;checkpoint();var proxyColors=new Color32[input.Vertices.Length];var assigned=new bool[proxyColors.Length];
            for(int slot=0;slot<input.Slots.Length;slot++)
            {
                Color32 color=input.MaterialColors[slot];if(color.a!=255)throw new InvalidOperationException("non-opaque FAR slot");
                foreach(int index in input.Slots[slot])
                {
                    if(assigned[index]&&!proxyColors[index].Equals(color))throw new InvalidOperationException("conflicting FAR colors on a shared vertex");
                    assigned[index]=true;proxyColors[index]=color;if((index&255)==0)checkpoint();
                }
            }
            for(int i=0;i<proxyColors.Length;i++)if(!assigned[i])proxyColors[i]=new Color32(255,255,255,255);
            input.Context.InputMeshHash=ComputeConditionMeshHash(input.Vertices,input.Normals,proxyColors,input.Indices,checkpoint);
            input.Context.InputColorFingerprint=PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(proxyColors);checkpoint();
            if(!PortableRuntimeV2FarSharedResourceCodec.TryRecolor(input.Geometry,proxyColors,out var colors,out string error))throw new InvalidOperationException(error);
            checkpoint();result.CandidateHash=ComputeConditionMeshHash(input.Geometry.Vertices,input.Geometry.Normals,colors,input.Geometry.Indices,checkpoint);
            result.ColorFingerprint=PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(colors);checkpoint();
            if(!PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(colors,out result.ColorBytes,out error))throw new InvalidOperationException(error);
            var c=input.Context;
            c.MappingId=ComputeFarFingerprint(writer=>{writer.Write("PRV2.FAR.ConditionMapping.v1");writer.Write(c.GeometryIdentity);writer.Write(c.SourceFingerprint);writer.Write(c.PolicyFingerprint);writer.Write(c.Climate);writer.Write(c.Season);writer.Write(c.WindowStyle);writer.Write(c.InputColorFingerprint);writer.Write(c.InputMeshHash);});
#if UNITY_EDITOR
            editorPhase126StageCheckpoint?.Invoke("validated",input.Trace==null?-1:input.Trace.Ordinal);
#endif
            input.Trace?.Mark(ConditionBoundary.Validated);checkpoint();
        }
        private static ulong ComputeConditionMeshHash(Vector3[] vertices,Vector3[] normals,Color32[] colors,int[] indices,Action checkpoint)
        {
            ulong hash=HashBytes(System.Text.Encoding.UTF8.GetBytes("PRV2RuntimeCookerMesh.v1"));HashInt(ref hash,vertices.Length);HashInt(ref hash,indices.Length);
            for(int i=0;i<vertices.Length;i++)
            {
                if((i&255)==0)checkpoint();HashMeshFloat(ref hash,vertices[i].x);HashMeshFloat(ref hash,vertices[i].y);HashMeshFloat(ref hash,vertices[i].z);
                if(normals.Length==vertices.Length){HashMeshFloat(ref hash,normals[i].x);HashMeshFloat(ref hash,normals[i].y);HashMeshFloat(ref hash,normals[i].z);}
                if(colors.Length==vertices.Length){HashByte(ref hash,colors[i].r);HashByte(ref hash,colors[i].g);HashByte(ref hash,colors[i].b);HashByte(ref hash,colors[i].a);}
            }
            for(int i=0;i<indices.Length;i++){if((i&1023)==0)checkpoint();HashInt(ref hash,indices[i]);}return hash==0?1UL:hash;
        }
        private IEnumerator PumpConditionPipeline(bool all)
        {
            var pipeline=editorConditionPipeline;int committed=0;
            while(pipeline!=null&&pipeline.Outstanding>0)
            {
                if(cancelRequested){pipeline.Cancel();yield break;}
                yield return SafeCheckpoint();
                if(cancelRequested){pipeline.Cancel();yield break;}
                if(pipeline.TryTake(out var result))
                {
                    pipeline.Committed(result);committed++;
                    if(cancelRequested)yield break;
                    if(!all&&committed>0)yield break;
                }
                else
                {
                    yield return null;
#if UNITY_EDITOR
                    if(editorPhase128WaitBudget)
                    {
                        checkpointBudget.Resume(Stopwatch.GetTimestamp());
                        Interlocked.Increment(ref editorPhase128WaitResumes);
                    }
#endif
                }
            }
        }
        private void CommitConditionResult(ConditionResult result,RunMetrics metrics)
        {
            var input=result.Input;var context=input.Context;var prepared=farPreparation;var trace=input.Trace;
            if(!result.DurablePublished)trace?.Mark(ConditionBoundary.LookupDone);
            bool reused=result.ReusedColor;long bytes=result.WrittenBytes;
            if(result.Error==null&&!result.DurablePublished)
            {
                trace?.Mark(ConditionBoundary.PayloadStarted);
                if(!prepared.PublishedColors.TryGetValue(result.ColorFingerprint,out string colorId))
                {
                    if(!PortableRuntimeV2FarPackStore.TryWritePayload(context.CacheRoot,PortableRuntimeV2FarPackStore.ColorsPayloadKind,result.ColorBytes,PocCache.CheckFarPackWriteBudget,out colorId,out reused,out long payloadBytes,out string error))result.Error=error;
                    else{bytes+=payloadBytes;if(prepared.PublishedColors.Count<60)prepared.PublishedColors[result.ColorFingerprint]=colorId;}
                }
                else reused=true;
                trace?.Mark(ConditionBoundary.PayloadDone);
                if(result.Error==null)
                {
                    if(!PortableRuntimeV2FarPackStore.TryWriteMapping(context.CacheRoot,context.MappingId,prepared.GeometryPayloadId,colorId,context.SourceFingerprint,context.PolicyFingerprint,
                        context.InputColorFingerprint,context.Climate,context.Season,context.WindowStyle,context.InputMeshHash,result.CandidateHash,PocCache.CheckFarPackWriteBudget,out long indexBytes,out string error))result.Error=error;
                    else
                    {
                        bytes+=indexBytes;
                        try
                        {
                            PortableRuntimeV2FarPackStore.AppendSourceMapping(
                                context.CacheRoot, context.SourceKeyA,
                                context.SourceKeyB, context.MappingId);
                        }
                        catch { }
                    }
                }
            }
            bool success=result.Error==null;
            currentResource=input.Block+".RMB";geometryStatus=success?"reused / validated":"rejected; Stock retained";
            if(success)
            {
                trace?.Mark(ConditionBoundary.MappingCommitted);prepared.WarmGeometryHits++;
                metrics.FarMappingsProcessed++;metrics.FarCacheHits++;metrics.FarGeometryPayloadsReused++;metrics.FarPackedBytes+=bytes;
                if(bytes==0)metrics.FarMappingsReused++;else metrics.FarMappingsCreated++;
                if(reused)metrics.FarColorPayloadsReused++;else metrics.FarColorPayloadsGenerated++;
                metrics.OutputBytes+=(long)input.Geometry.VertexCount*28+(long)input.Geometry.Indices.Length*4;
            }
            editorPhase126WriterAcknowledging=result.DurablePublished;
            try { RecordItemOutcome(success,false); }
            finally { editorPhase126WriterAcknowledging=false; }
            if(!result.DurablePublished)trace?.Mark(ConditionBoundary.CheckpointDone);
            AddJournal(currentResource+" "+(ClimateBases)context.Climate+"/"+(ClimateSeason)context.Season+"/"+(WindowStyle)context.WindowStyle+(success?" OK: "+geometryStatus:" FAILED: "+result.Error));
            AppendDetail(metrics,"source=Arena2 block="+currentResource+" condition="+context.Climate+"/"+context.Season+"/"+context.WindowStyle+" orderedConditionPipeline="+(success?"committed":"failed")+" farPackBytesWritten="+bytes);
            currentCacheStatus=success?"candidate cache record checksum and runtime validation passed":"Stock retained: "+result.Error;
            SetStage(currentResource,success?"candidate validation complete":"candidate rejected; production rendering retained",currentCacheStatus);
            if(!result.DurablePublished)WriteResumeCheckpoint("running");
            trace?.Mark(ConditionBoundary.UiPublished);
#if UNITY_EDITOR
            editorPhase126StageCheckpoint?.Invoke("acknowledged",trace==null?-1:trace.Ordinal);
#endif
            if(result.PublicationWarning!=null)
            {
                latestDetail=result.PublicationWarning;
                AddJournal("publication stopped after durable acknowledgement: "+result.PublicationWarning);
                AppendDetail(metrics,"durable publication warning="+result.PublicationWarning);
            }
            if(!success||result.StopAfterAcknowledgement)cancelRequested=true;
        }
    }
}
#endif
