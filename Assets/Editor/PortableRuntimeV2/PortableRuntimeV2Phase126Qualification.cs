#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class Phase126CoroutineHost : MonoBehaviour { }
    public static class PortableRuntimeV2Phase126Qualification
    {
        private const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,I=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
        private static GameObject rootObject,driverObject;
        private static PortableRuntimeV2RuntimeCookerPoc driver;
        private static Phase126CoroutineHost host;
        private static object previousOwner;
        private static string root,previousRoot,firstBlock;
        private static int revisionUsed;
        private static int mode,limit,startCompleted=-1,sourceJobs,conditionPeak,oldFrameRate,oldVsync,startFrame;
        private static bool seedCursor,running,finishing,legacyUsed;
        private static float oldTimeScale;
        private static double deadline,processCpuStart,mainCpuMs;
        private static long mainTicks,peakManaged,peakUnity,startAttempts,baseManaged,baseUnity,baseRss,peakRss;
        private static int[] gcStart;
        private static string failure;
        private static Vector3 initialPose;
        private static string initialControl;
        private static Vector3 controlPlayerPosition,controlCameraPosition;
        private static Quaternion controlPlayerRotation,controlCameraRotation;
        private static string controlActors,controlScene,controlTop;
        private static int controlWidth,controlHeight;
        private static readonly List<object> jobRows=new List<object>(), preparationRows=new List<object>();
        private static double initializationWallMs;
        private static Stopwatch watch;
        private static string controlledStage;
        private static int controlledEntered,controlledOrdinal,admissionThread,expectedFailures,controlledCompletedAtRequest;
        private static bool controlledCancel,controlledFault;
        private static long frameTick,lastObservedFrame;
        private static int frameSamplesDropped;
        private static string startedUtc;
        private static readonly List<long[]> framePeriods=new List<long[]>();
        private static ManualResetEventSlim pauseBarrier;
        private static int probeEntered,pausedCompleted;
        private static bool sourceProbe,probePause,probeCancel,probeRequested,probeSeen,probeReleased,probePassed;
        private static double probePausedAt,probeClock;

        public static string Status {get;private set;}
        private static object Get(string name){return C.GetField(name,I).GetValue(driver);}
        private static void Set(string name,object value){C.GetField(name,I).SetValue(driver,value);}
        private static string Exchange(string path){return(string)Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{path});}
        private static string Serialize(object value){return(string)Type.GetType("Newtonsoft.Json.JsonConvert, Newtonsoft.Json").GetMethod("SerializeObject",new[]{typeof(object)}).Invoke(null,new[]{value});}
        public static string Start(string output,int workers,string block,int conditions=60,string warmCache=null,bool legacy=false,string resumeCache=null,bool pauseProbe=false,bool cancelPaused=false,bool fresh=false,string templateCache=null,bool profile=true,int revision=0,bool epochProbe=false,bool asyncPublication=false,int queueCapacity=0,string stageProbe=null,bool directCancel=false,int allowedFailures=0)
        {
            if(running||!EditorApplication.isPlaying||EditorApplication.isCompiling||!DaggerfallUnity.Instance.IsReady||!DaggerfallUnity.Instance.IsPathValidated||!Game.GameManager.Instance.PlayerEntity.GodMode)
                throw new InvalidOperationException("Requires idle qualified gameplay with GodMode");
            if(legacy)throw new InvalidOperationException("Phase126 baseline is qualified family56; older legacy switches are forbidden");
            root=Path.GetFullPath(output);string allowed=Path.GetFullPath("reports/Phase126")+Path.DirectorySeparatorChar;
            if(!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||Directory.Exists(root))throw new InvalidOperationException("Fresh isolated Phase126 output required");
            controlledStage=stageProbe;controlledCancel=directCancel;controlledFault=stageProbe!=null&&stageProbe.StartsWith("fault-",StringComparison.Ordinal);controlledEntered=0;controlledOrdinal=-1;expectedFailures=allowedFailures;controlledCompletedAtRequest=-1;admissionThread=Thread.CurrentThread.ManagedThreadId;
            failure=null;sourceProbe=epochProbe;probePause=pauseProbe||(stageProbe!=null&&!directCancel&&!controlledFault);probeCancel=cancelPaused||directCancel||controlledFault;probeRequested=probeSeen=probeReleased=probePassed=false;probeEntered=0;
            initialPose=GameObject.FindGameObjectWithTag("Player").transform.position;initialControl=ControlFingerprint();CaptureControl();
            Directory.CreateDirectory(root);Directory.CreateDirectory(Path.Combine(root,"cache"));
            if(templateCache!=null)CopyTree(templateCache,Path.Combine(root,"cache"));
            if(warmCache!=null)CopyTree(warmCache,Path.Combine(root,"cache/far-shared-v1"));
            if(resumeCache!=null)CopyTree(resumeCache,Path.Combine(root,"cache"));
            typeof(PortableRuntimeV2FarSharedResourceCodec).GetField("editorPhase124BufferedFingerprints",S).SetValue(null,(revision&1)!=0);
            typeof(PortableRuntimeV2FarMeshSimplifier).GetField("editorPhase124ReuseScratch",S).SetValue(null,(revision&2)!=0);
            typeof(PortableRuntimeV2FarMeshSimplifier).GetField("Phase124CandidateCollections",S).SetValue(null,0L);
            C.GetField("editorPhase124WorkerEpoch",S).SetValue(null,(revision&4)!=0);
            C.GetField("editorPhase126AsyncPublication",S).SetValue(null,asyncPublication);
            C.GetField("editorPhase126Capacity",S).SetValue(null,queueCapacity);
            revisionUsed=revision;mode=workers;legacyUsed=legacy;limit=conditions;firstBlock=block.EndsWith(".RMB",StringComparison.OrdinalIgnoreCase)?block.Substring(0,block.Length-4):block;startCompleted=-1;sourceJobs=0;conditionPeak=0;seedCursor=resumeCache==null||fresh;
            rootObject=new GameObject("Phase126 actual coroutine host");rootObject.hideFlags=HideFlags.HideAndDontSave;host=rootObject.AddComponent<Phase126CoroutineHost>();
            driverObject=new GameObject("Phase126 isolated coordinator");driverObject.SetActive(false);driverObject.hideFlags=HideFlags.HideAndDontSave;driver=driverObject.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            previousOwner=C.GetField("owner",S).GetValue(null);previousRoot=Exchange(Path.Combine(root,"cache"));C.GetField("owner",S).SetValue(null,driver);
            C.GetField("editorFarConditionWorkers",S).SetValue(null,workers);C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,legacy);C.GetField("editorLegacyMeshHashAllocations",S).SetValue(null,legacy);C.GetField("editorTraceConditions",S).SetValue(null,true);
            C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,true);C.GetField("editorFarSilhouetteMode",S).SetValue(null,4);
            ((IList)C.GetField("editorConditionTraceRuns",S).GetValue(null)).Clear();((IList)C.GetField("editorConditionPipelineRuns",S).GetValue(null)).Clear();
            C.GetField("editorJobScheduler",S).SetValue(null,new Action<IEnumerator>(Schedule));
            C.GetField("editorConditionOutcome",S).SetValue(null,new Action(()=>{if(startCompleted>=0&&(int)Get("farPrepareAllCompleted")-startCompleted>=limit)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();}));
            if(probePause && controlledStage==null && (sourceProbe || mode>1))
            {
                pauseBarrier=new ManualResetEventSlim(false);
                Action<int> barrier = ordinal=>{if(Interlocked.Increment(ref probeEntered)<=(sourceProbe?1:mode)&&!pauseBarrier.Wait(10000))throw new TimeoutException("pause probe worker barrier");};
                C.GetField(sourceProbe ? "editorPhase124EpochTestCheckpoint" : "editorConditionWorkerTestCheckpoint",S).SetValue(null,barrier);
            }
            if(controlledStage!=null)
            {
                pauseBarrier=new ManualResetEventSlim(false);
                C.GetField("editorPhase126StageCheckpoint",S).SetValue(null,new Action<string,int>(ControlledStage));
            }
            jobRows.Clear();preparationRows.Clear();initializationWallMs=0;
            C.GetField("editorPhase124Finished",S).SetValue(null,new Action<object>(CaptureJob));
            C.GetField("editorPhase124Preparation",S).SetValue(null,new Action<object>(value=>{if(preparationRows.Count<128)preparationRows.Add(SimpleFields(value));}));
            PortableRuntimeV2FarCostProbe.Begin(profile);
            oldTimeScale=Time.timeScale;oldFrameRate=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;
            Time.timeScale=0;Application.targetFrameRate=30;QualitySettings.vSyncCount=0;EditorApplication.isPaused=false;
            baseManaged=peakManaged=GC.GetTotalMemory(false);baseUnity=peakUnity=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();baseRss=peakRss=Process.GetCurrentProcess().WorkingSet64;gcStart=new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};mainTicks=0;mainCpuMs=0;startFrame=Time.frameCount;
            startAttempts=PortableRuntimeV2FarMeshSimplifier.ExecutionCount;PortableRuntimeV2FarPackStore.ResetEditorIoCounters(true);
            processCpuStart=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;startedUtc=DateTime.UtcNow.ToString("O");framePeriods.Clear();frameSamplesDropped=0;lastObservedFrame=Time.frameCount;frameTick=Stopwatch.GetTimestamp();watch=Stopwatch.StartNew();deadline=EditorApplication.timeSinceStartup+900;running=true;finishing=false;
            EditorApplication.update+=Observe;
            if (fresh) { Finish("FAILED: isolated fresh rebuild was removed"); return Status; }
            string error;bool started=PortableRuntimeV2RuntimeCookerPoc.TryStartFarPrepareAll(out error);
            if(!started){Finish("FAILED: "+error);return Status;}
            return Status="RUNNING workers="+workers+" legacy="+legacy+" block="+block+" conditions="+conditions;
        }
        public static string StartFrameProbe(string output)
        {
            if(running||!EditorApplication.isPlaying)throw new InvalidOperationException();
            var go=new GameObject("Phase124 frame probe");var h=go.AddComponent<Phase126CoroutineHost>();
            float scale=Time.timeScale;Time.timeScale=0;EditorApplication.isPaused=false;
            int remaining=2;var rows=new List<string>();
            foreach(bool legacy in new[]{false,true})
            {
                int start=Time.frameCount;C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,legacy);
                IEnumerator routine=FrameProbeRoutine(()=>{rows.Add("legacy="+legacy+" frames="+(Time.frameCount-start));if(--remaining==0){File.WriteAllLines(output,rows);Time.timeScale=scale;EditorApplication.isPaused=true;Object.Destroy(go);}});
                h.StartCoroutine((IEnumerator)C.GetMethod("WrapFarJobForScheduling",S).Invoke(null,new object[]{"far",routine}));
            }
            C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,false);return "started actual engine frame probe";
        }
        private static IEnumerator EmptyChild(){yield break;}
        private static IEnumerator FrameProbeRoutine(Action done)
        {for(int i=0;i<32;i++)yield return EmptyChild();yield return null;done();}
        private static string ActorIds()
        {var actors=Object.FindObjectsOfType<Game.Entity.DaggerfallEntityBehaviour>();int[] ids=new int[actors.Length];for(int i=0;i<ids.Length;i++)ids[i]=actors[i].GetInstanceID();Array.Sort(ids);return string.Join(",",ids);}
        private static void CaptureControl()
        {
            var player=GameObject.FindGameObjectWithTag("Player").transform;var camera=Camera.main.transform;
            controlPlayerPosition=player.position;controlPlayerRotation=player.rotation;controlCameraPosition=camera.position;controlCameraRotation=camera.rotation;
            controlActors=ActorIds();controlScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;controlTop=Game.DaggerfallUI.UIManager.TopWindow.GetType().FullName;controlWidth=Screen.width;controlHeight=Screen.height;
        }
        private static bool NearRotation(Quaternion a,Quaternion b)
        {return Math.Abs(a.x-b.x)<=0.00001f&&Math.Abs(a.y-b.y)<=0.00001f&&Math.Abs(a.z-b.z)<=0.00001f&&Math.Abs(a.w-b.w)<=0.00001f;}
        private static bool ControlMatches()
        {
            var player=GameObject.FindGameObjectWithTag("Player").transform;var camera=Camera.main.transform;
            return (player.position-controlPlayerPosition).sqrMagnitude<=1e-10f&&(camera.position-controlCameraPosition).sqrMagnitude<=1e-10f&&NearRotation(player.rotation,controlPlayerRotation)&&NearRotation(camera.rotation,controlCameraRotation)&&ActorIds()==controlActors&&UnityEngine.SceneManagement.SceneManager.GetActiveScene().name==controlScene&&Game.DaggerfallUI.UIManager.TopWindow.GetType().FullName==controlTop&&Screen.width==controlWidth&&Screen.height==controlHeight;
        }
        private static string ControlFingerprint()
        {
            var player=GameObject.FindGameObjectWithTag("Player").transform;var camera=Camera.main.transform;
            var actors=Object.FindObjectsOfType<Game.Entity.DaggerfallEntityBehaviour>();int[] ids=new int[actors.Length];for(int i=0;i<ids.Length;i++)ids[i]=actors[i].GetInstanceID();Array.Sort(ids);
            return Serialize(new{scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,top=Game.DaggerfallUI.UIManager.TopWindow.GetType().FullName,
                width=Screen.width,height=Screen.height,playerPosition=player.position.ToString("R"),playerRotation=player.rotation.ToString("R"),cameraPosition=camera.position.ToString("R"),cameraRotation=camera.rotation.ToString("R"),actorIds=string.Join(",",ids)});
        }
        private static Dictionary<string,object> SimpleFields(object value)
        {
            var fields=new Dictionary<string,object>();
            foreach(var field in value.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public))
                if(field.FieldType.IsPrimitive||field.FieldType==typeof(string))fields[field.Name]=field.GetValue(value);
            return fields;
        }
        private static void CaptureJob(object metrics)
        {
            if(jobRows.Count>=128)return;
            var fields=SimpleFields(metrics);var stages=new Dictionary<string,object>();
            foreach(DictionaryEntry entry in (IDictionary)metrics.GetType().GetField("MainStages").GetValue(metrics))stages[(string)entry.Key]=SimpleFields(entry.Value);
            fields["MainStages"]=stages;fields["FinishedAtJobMs"]=watch.Elapsed.TotalMilliseconds;
            foreach(string name in new[]{"durableCheckpointCalls","durableCheckpointTicks","resumeWriteCalls","resumeWriteTicks","journalWriteCalls","journalWriteTicks","checkpointYieldCount","checkpointYieldWaitTicks","workerWaitFrames","workerWaitTicks"})fields[name]=Get(name);
            jobRows.Add(fields);
        }
        private static void CopyTree(string source,string target)
        {
            source=Path.GetFullPath(source);Directory.CreateDirectory(target);
            foreach(string f in Directory.GetFiles(source,"*",SearchOption.AllDirectories))
            {string t=Path.Combine(target,f.Substring(source.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(t));File.Copy(f,t);}
        }
        private static void Schedule(IEnumerator job)
        {
            if(job.GetType().Name.Contains("RunFarJob"))
            {
                sourceJobs++;if(sourceJobs==1)initializationWallMs=watch.Elapsed.TotalMilliseconds;
                if(seedCursor)
                {
                    string[] names=(string[])Get("farPrepareAllBlockNames");int index=Array.FindIndex(names,n=>string.Equals(n,firstBlock,StringComparison.OrdinalIgnoreCase));
                    if(index<0)throw new InvalidDataException("Production inventory lacks "+firstBlock);
                    Set("farPrepareAllBatchStart",index);Set("farPrepareAllConditionIndex",0);Set("farPrepareAllBatchOffset",0);Set("farPrepareAllCompleted",index*60);Set("farPrepareAllSucceeded",index*60);Set("farPrepareAllSkipped",0);Set("farPrepareAllFailed",0);
                    // A bounded range fixture uses the actual inventory ordinal. No files before that ordinal are generated or claimed.
                    job=(IEnumerator)C.GetMethod("RunFarJob",I,null,new[]{typeof(string),typeof(PortableRuntimeV2RuntimeCookerPoc.JobOperation),typeof(string),C.GetNestedType("FarPrepareClimateSample",BindingFlags.NonPublic)},null).Invoke(driver,new object[]{firstBlock,PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare,Get("farPrepareAllCacheScope"),null});
                    seedCursor=false;
                }
                if(startCompleted<0)startCompleted=(int)Get("farPrepareAllCompleted");
            }
            var wrapped=(IEnumerator)C.GetMethod("WrapFarJobForScheduling",S).Invoke(null,new object[]{"far",job});host.StartCoroutine(Advance(wrapped));
        }
        private sealed class MeasuredEnumerator : IEnumerator,IDisposable
        {
            private readonly IEnumerator inner;
            public object Current {get;private set;}
            public MeasuredEnumerator(IEnumerator value){inner=value;}
            public bool MoveNext()
            {
                long started=Stopwatch.GetTimestamp();double cpu=(double)C.GetMethod("EditorThreadCpuMilliseconds",S).Invoke(null,null);
                bool more;
                try{more=inner.MoveNext();object next=more?inner.Current:null;Current=next is IEnumerator nested?new MeasuredEnumerator(nested):next;}
                catch(Exception ex){failure=ex.ToString();PortableRuntimeV2RuntimeCookerPoc.RequestCancel();(inner as IDisposable)?.Dispose();more=false;Current=null;}
                finally{mainTicks+=Stopwatch.GetTimestamp()-started;mainCpuMs+=(double)C.GetMethod("EditorThreadCpuMilliseconds",S).Invoke(null,null)-cpu;}
                return more;
            }
            public void Reset(){throw new NotSupportedException();}
            public void Dispose(){(inner as IDisposable)?.Dispose();}
        }
        private static IEnumerator Advance(IEnumerator job)
        {return new MeasuredEnumerator(job);}
        private static void ControlledStage(string stage,int ordinal)
        {
            string match=controlledStage=="ordered-wait"?"compute":controlledStage=="fault-mapping"?"mapping-durable":controlledStage=="fault-checkpoint"?"checkpoint-durable":controlledStage;
            if(stage!=match||ordinal<(stage=="preparing"?5:stage=="rmb-drained"?0:1)||Interlocked.CompareExchange(ref controlledEntered,1,0)!=0)return;
            controlledOrdinal=ordinal;
            if(controlledFault)throw new System.IO.IOException("Phase126 isolated "+controlledStage+" injection");
            if(Thread.CurrentThread.ManagedThreadId==admissionThread)
            {
                controlledCompletedAtRequest=(int)Get("farPrepareAllCompleted")-startCompleted;
                if(controlledCancel)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();else PortableRuntimeV2RuntimeCookerPoc.RequestPause();
                probeRequested=true;
            }
            else if(!pauseBarrier.Wait(10000))throw new TimeoutException("Phase126 isolated stage barrier");
        }
        private static void Observe()
        {
            if(!running)return;
            if(Time.frameCount!=lastObservedFrame)
            {
                long now=Stopwatch.GetTimestamp();if(framePeriods.Count<4096)framePeriods.Add(new[]{now,now-frameTick});else frameSamplesDropped++;
                frameTick=now;lastObservedFrame=Time.frameCount;
            }
            peakRss=Math.Max(peakRss,Process.GetCurrentProcess().WorkingSet64);peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));peakUnity=Math.Max(peakUnity,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
            var traces=(IList)C.GetField("editorConditionTraceRuns",S).GetValue(null);conditionPeak=Math.Max(conditionPeak,traces.Count);
            if(controlledStage!=null&&!controlledFault&&Volatile.Read(ref controlledEntered)>0&&!probeRequested)
            {
                var pool=C.GetField("editorConditionPipeline",I).GetValue(driver);
                if(controlledStage!="ordered-wait"||pool!=null&&(int)pool.GetType().GetField("Finished",I).GetValue(pool)>0)
                {
                    controlledCompletedAtRequest=(int)Get("farPrepareAllCompleted")-startCompleted;
                    if(controlledCancel)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();else PortableRuntimeV2RuntimeCookerPoc.RequestPause();
                    probeRequested=true;pauseBarrier?.Set();
                }
            }
            if(probePause)
            {
                if(controlledStage==null&&!probeRequested&&(sourceProbe||mode>1?Volatile.Read(ref probeEntered)>=(sourceProbe?1:mode):startCompleted>=0&&(int)Get("farPrepareAllCompleted")-startCompleted>=5)){PortableRuntimeV2RuntimeCookerPoc.RequestPause();pauseBarrier?.Set();probeRequested=true;}
                if(probeRequested&&!probeSeen&&(bool)Get("paused")){probeSeen=true;probePausedAt=EditorApplication.timeSinceStartup;probeClock=PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().ElapsedSeconds;pausedCompleted=(int)Get("farPrepareAllCompleted");}
                if(probeSeen&&!probeReleased&&EditorApplication.timeSinceStartup-probePausedAt>=0.3)
                {
                    var pool=C.GetField("editorConditionPipeline",I).GetValue(driver);
                    probePassed=(int)Get("farPrepareAllCompleted")==pausedCompleted&&Math.Abs(PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().ElapsedSeconds-probeClock)<0.005&&(sourceProbe?Get("activeWorker")!=null:pool!=null?(bool)pool.GetType().GetProperty("IsQuiescent").GetValue(pool):Get("activeWorker")==null);
                    if(!probePassed)failure="Pause acknowledgement changed committed progress or active time";
                    if(probeCancel)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();else PortableRuntimeV2RuntimeCookerPoc.Resume();probeReleased=true;
                }
            }
            if(EditorApplication.timeSinceStartup>deadline){PortableRuntimeV2RuntimeCookerPoc.RequestCancel();pauseBarrier?.Set();finishing=true;Status="INVALID timeout; draining";}
            if(startCompleted<0&&!(bool)Get("busy")){Finish(sourceProbe&&probeCancel&&probePassed&&Get("activeWorker")==null&&Get("quarantinedFarWorkerTask")==null?"COMPLETE":"INVALID initialization: "+Get("latestStatus"));return;}
            if(startCompleted>=0&&!(bool)Get("busy")&&!(bool)Get("farPrepareAllActive"))
            {
                if(controlledStage!=null&&(controlledCancel||controlledFault))probePassed=controlledEntered==1&&(int)C.GetField("editorPhase126LiveComputeThreads",S).GetValue(null)==0&&(int)C.GetField("editorPhase126LiveWriterThreads",S).GetValue(null)==0;
                Finish(((int)Get("farPrepareAllCompleted")-startCompleted==limit||probeCancel&&probePassed)&& (int)Get("farPrepareAllFailed")==expectedFailures&&!finishing&&failure==null&&(!probePause||probePassed)?"COMPLETE":"FAILED: unexpected outcome");
            }
        }
        private static void Finish(string message)
        {
            if(!ControlMatches())message="INVALID: player/camera/scene/UI/actor control changed";
            running=false;EditorApplication.update-=Observe;watch.Stop();
            var traces=(IList)C.GetField("editorConditionTraceRuns",S).GetValue(null);var lines=new List<string>{"rmbJob\tordinal\tworkerThread\tworkerCpuMs\tticksSelected,apply,extract,immutable,queue,workerStart,workerDone,validated,lookup,payloadStart,payloadDone,commit,checkpoint,ui,next"};int jobIndex=0;
            foreach(Array plan in traces){foreach(object trace in plan)if(trace!=null){var t=trace.GetType();lines.Add(jobIndex+"\t"+t.GetField("Ordinal").GetValue(trace)+"\t"+t.GetField("WorkerThread").GetValue(trace)+"\t"+Convert.ToString(t.GetField("WorkerCpuMs").GetValue(trace),CultureInfo.InvariantCulture)+"\t"+string.Join(",",(long[])t.GetField("Ticks").GetValue(trace)));}jobIndex++;}
            File.WriteAllLines(Path.Combine(root,"conditions.tsv"),lines);
            var frameLines=new List<string>{"frameEndTicks\tperiodTicks"};foreach(var row in framePeriods)frameLines.Add(row[0]+"\t"+row[1]);File.WriteAllLines(Path.Combine(root,"frame-periods.tsv"),frameLines);
            PortableRuntimeV2FarCostProbe.Stop();
            File.WriteAllText(Path.Combine(root,"costs.json"),Serialize(new{frequency=Stopwatch.Frequency,initializationWallMs,sourceFiles=PortableRuntimeV2FarCostProbe.SourceFiles,sourceBytes=PortableRuntimeV2FarCostProbe.SourceBytes,rows=PortableRuntimeV2FarCostProbe.Snapshot(),jobs=jobRows,preparation=preparationRows}));
            var pools=(IList)C.GetField("editorConditionPipelineRuns",S).GetValue(null);var poolRows=new List<long[]>();foreach(long[] row in pools)poolRows.Add(row);
            File.WriteAllText(Path.Combine(root,"metrics.json"),Serialize(new{status=message,controlledStage,controlledOrdinal,controlledEntered,controlledCancel,controlledCompletedAtRequest,expectedFailures,startedUtc,frameSamplesDropped,revision=revisionUsed,sourceProbe,workerDrained=Get("activeWorker")==null&&Get("quarantinedFarWorkerTask")==null&&(int)C.GetField("editorPhase126LiveComputeThreads",S).GetValue(null)==0&&(int)C.GetField("editorPhase126LiveWriterThreads",S).GetValue(null)==0,scratchCollections=typeof(PortableRuntimeV2FarMeshSimplifier).GetField("Phase124CandidateCollections",S).GetValue(null),bufferedFingerprints=typeof(PortableRuntimeV2FarSharedResourceCodec).GetField("editorPhase124BufferedFingerprints",S).GetValue(null),initialControl,finalControl=ControlFingerprint(),initializationWallMs,mode,cacheScope=Get("farPrepareAllCacheScope"),legacy=legacyUsed,block=firstBlock,completed=startCompleted<0?0:(int)Get("farPrepareAllCompleted")-startCompleted,failed=Get("farPrepareAllFailed"),inventory=Get("farPrepareAllInventoryCount"),wallMs=watch.Elapsed.TotalMilliseconds,processCpuMs=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds-processCpuStart,mainCpuMs,mainAdvanceWallMs=mainTicks*1000.0/Stopwatch.Frequency,peakSampledManaged=peakManaged,peakUnityAllocated=peakUnity,baseManaged,baseUnity,baseRss,peakRss,gcCollections=new[]{GC.CollectionCount(0)-gcStart[0],GC.CollectionCount(1)-gcStart[1],GC.CollectionCount(2)-gcStart[2]},failure,probePause,probeCancel,probePassed,pausedCompleted,poseUnchanged=GameObject.FindGameObjectWithTag("Player").transform.position==initialPose,sourceJobs,attempts=PortableRuntimeV2FarMeshSimplifier.ExecutionCount-startAttempts,io=PortableRuntimeV2FarPackStore.ReadEditorIoCounters(),frames=Time.frameCount-startFrame,frequency=Stopwatch.Frequency,pools=poolRows,pose=UnityEngine.GameObject.FindGameObjectWithTag("Player").transform.position.ToString("R")}));
            File.WriteAllText(Path.Combine(root,"status.txt"),message);
            typeof(PortableRuntimeV2FarSharedResourceCodec).GetField("editorPhase124BufferedFingerprints",S).SetValue(null,false);
            typeof(PortableRuntimeV2FarMeshSimplifier).GetField("editorPhase124ReuseScratch",S).SetValue(null,false);
            C.GetField("editorPhase124EpochTestCheckpoint",S).SetValue(null,null);
            C.GetField("editorPhase124WorkerEpoch",S).SetValue(null,false);
            C.GetField("editorPhase124Finished",S).SetValue(null,null);C.GetField("editorPhase124Preparation",S).SetValue(null,null);
            C.GetField("editorPhase126StageCheckpoint",S).SetValue(null,null);
            C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,null);pauseBarrier?.Dispose();pauseBarrier=null;
            C.GetField("editorConditionOutcome",S).SetValue(null,null);C.GetField("editorJobScheduler",S).SetValue(null,null);C.GetField("owner",S).SetValue(null,previousOwner);Exchange(previousRoot);
            C.GetField("editorPhase126AsyncPublication",S).SetValue(null,false);
            C.GetField("editorPhase126Capacity",S).SetValue(null,0);
            C.GetField("editorFarConditionWorkers",S).SetValue(null,0);C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,false);C.GetField("editorLegacyMeshHashAllocations",S).SetValue(null,false);C.GetField("editorTraceConditions",S).SetValue(null,false);C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,false);
            PortableRuntimeV2FarPackStore.ResetEditorIoCounters(false);Time.timeScale=oldTimeScale;Application.targetFrameRate=oldFrameRate;QualitySettings.vSyncCount=oldVsync;EditorApplication.isPaused=true;
            Object.Destroy(driverObject);Object.Destroy(rootObject);driverObject=rootObject=null;Status=message;
        }
    }
}
#endif
