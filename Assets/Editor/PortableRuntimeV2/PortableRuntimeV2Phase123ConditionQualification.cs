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
    public sealed class Phase123CoroutineHost : MonoBehaviour { }
    public static class PortableRuntimeV2Phase123ConditionQualification
    {
        private const BindingFlags S=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,I=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
        private static GameObject rootObject,driverObject;
        private static PortableRuntimeV2RuntimeCookerPoc driver;
        private static Phase123CoroutineHost host;
        private static object previousOwner;
        private static string root,previousRoot,firstBlock;
        private static int mode,limit,startCompleted=-1,sourceJobs,conditionPeak,oldFrameRate,oldVsync,startFrame;
        private static bool seedCursor,running,finishing,legacyUsed;
        private static float oldTimeScale;
        private static double deadline,processCpuStart,mainCpuMs;
        private static long mainTicks,peakManaged,peakUnity,startAttempts,baseManaged,baseUnity,baseRss,peakRss;
        private static int[] gcStart;
        private static string failure;
        private static Vector3 initialPose;
        private static Stopwatch watch;
        private static ManualResetEventSlim pauseBarrier;
        private static int probeEntered,pausedCompleted;
        private static bool probePause,probeCancel,probeRequested,probeSeen,probeReleased,probePassed;
        private static double probePausedAt,probeClock;

        public static string Status {get;private set;}
        private static object Get(string name){return C.GetField(name,I).GetValue(driver);}
        private static void Set(string name,object value){C.GetField(name,I).SetValue(driver,value);}
        private static string Exchange(string path){return(string)Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{path});}
        private static string Serialize(object value){return(string)Type.GetType("Newtonsoft.Json.JsonConvert, Newtonsoft.Json").GetMethod("SerializeObject",new[]{typeof(object)}).Invoke(null,new[]{value});}
        public static string Start(string output,int workers,string block,int conditions=60,string warmCache=null,bool legacy=false,string resumeCache=null,bool pauseProbe=false,bool cancelPaused=false,bool fresh=false)
        {
            if(running||!EditorApplication.isPlaying||EditorApplication.isCompiling||!DaggerfallUnity.Instance.IsReady||!DaggerfallUnity.Instance.IsPathValidated||!Game.GameManager.Instance.PlayerEntity.GodMode)
                throw new InvalidOperationException("Requires idle qualified gameplay with GodMode");
            root=Path.GetFullPath(output);string allowed=Path.GetFullPath("reports/Phase123")+Path.DirectorySeparatorChar;
            if(!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||Directory.Exists(root))throw new InvalidOperationException("Fresh isolated Phase123 output required");
            failure=null;probePause=pauseProbe;probeCancel=cancelPaused;probeRequested=probeSeen=probeReleased=probePassed=false;probeEntered=0;
            initialPose=GameObject.FindGameObjectWithTag("Player").transform.position;
            Directory.CreateDirectory(root);Directory.CreateDirectory(Path.Combine(root,"cache"));
            if(warmCache!=null)CopyTree(warmCache,Path.Combine(root,"cache/far-shared-v1"));
            if(resumeCache!=null)CopyTree(resumeCache,Path.Combine(root,"cache"));
            mode=workers;legacyUsed=legacy;limit=conditions;firstBlock=block.EndsWith(".RMB",StringComparison.OrdinalIgnoreCase)?block.Substring(0,block.Length-4):block;startCompleted=-1;sourceJobs=0;conditionPeak=0;seedCursor=resumeCache==null||fresh;
            rootObject=new GameObject("Phase123 actual coroutine host");rootObject.hideFlags=HideFlags.HideAndDontSave;host=rootObject.AddComponent<Phase123CoroutineHost>();
            driverObject=new GameObject("Phase123 isolated coordinator");driverObject.SetActive(false);driverObject.hideFlags=HideFlags.HideAndDontSave;driver=driverObject.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            previousOwner=C.GetField("owner",S).GetValue(null);previousRoot=Exchange(Path.Combine(root,"cache"));C.GetField("owner",S).SetValue(null,driver);
            C.GetField("editorFarConditionWorkers",S).SetValue(null,workers);C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,legacy);C.GetField("editorLegacyMeshHashAllocations",S).SetValue(null,legacy);C.GetField("editorTraceConditions",S).SetValue(null,true);
            C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,true);C.GetField("editorFarSilhouetteMode",S).SetValue(null,4);
            ((IList)C.GetField("editorConditionTraceRuns",S).GetValue(null)).Clear();((IList)C.GetField("editorConditionPipelineRuns",S).GetValue(null)).Clear();
            C.GetField("editorJobScheduler",S).SetValue(null,new Action<IEnumerator>(Schedule));
            C.GetField("editorConditionOutcome",S).SetValue(null,new Action(()=>{if(startCompleted>=0&&(int)Get("farPrepareAllCompleted")-startCompleted>=limit)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();}));
            if(probePause)
            {
                pauseBarrier=new ManualResetEventSlim(false);
                C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,new Action<int>(ordinal=>{if(Interlocked.Increment(ref probeEntered)<=mode&&!pauseBarrier.Wait(10000))throw new TimeoutException("pause probe worker barrier");}));
            }
            oldTimeScale=Time.timeScale;oldFrameRate=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;
            Time.timeScale=0;Application.targetFrameRate=30;QualitySettings.vSyncCount=0;EditorApplication.isPaused=false;
            baseManaged=peakManaged=GC.GetTotalMemory(false);baseUnity=peakUnity=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();baseRss=peakRss=Process.GetCurrentProcess().WorkingSet64;gcStart=new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};mainTicks=0;mainCpuMs=0;startFrame=Time.frameCount;
            startAttempts=PortableRuntimeV2FarMeshSimplifier.ExecutionCount;PortableRuntimeV2FarPackStore.ResetEditorIoCounters(true);
            processCpuStart=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;watch=Stopwatch.StartNew();deadline=EditorApplication.timeSinceStartup+900;running=true;finishing=false;
            EditorApplication.update+=Observe;
            if (fresh) { Finish("FAILED: isolated fresh rebuild was removed"); return Status; }
            string error;bool started=PortableRuntimeV2RuntimeCookerPoc.TryStartFarPrepareAll(out error);
            if(!started){Finish("FAILED: "+error);return Status;}
            return Status="RUNNING workers="+workers+" legacy="+legacy+" block="+block+" conditions="+conditions;
        }
        public static string StartFrameProbe(string output)
        {
            if(running||!EditorApplication.isPlaying)throw new InvalidOperationException();
            var go=new GameObject("Phase123 frame probe");var h=go.AddComponent<Phase123CoroutineHost>();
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
                sourceJobs++;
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
        private static void Observe()
        {
            if(!running)return;
            peakRss=Math.Max(peakRss,Process.GetCurrentProcess().WorkingSet64);peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));peakUnity=Math.Max(peakUnity,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
            var traces=(IList)C.GetField("editorConditionTraceRuns",S).GetValue(null);conditionPeak=Math.Max(conditionPeak,traces.Count);
            if(probePause)
            {
                if(!probeRequested&&Volatile.Read(ref probeEntered)>=mode){PortableRuntimeV2RuntimeCookerPoc.RequestPause();pauseBarrier.Set();probeRequested=true;}
                if(probeRequested&&!probeSeen&&(bool)Get("paused")){probeSeen=true;probePausedAt=EditorApplication.timeSinceStartup;probeClock=PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().ElapsedSeconds;pausedCompleted=(int)Get("farPrepareAllCompleted");}
                if(probeSeen&&!probeReleased&&EditorApplication.timeSinceStartup-probePausedAt>=0.3)
                {
                    var pool=C.GetField("editorConditionPipeline",I).GetValue(driver);
                    probePassed=(int)Get("farPrepareAllCompleted")==pausedCompleted&&Math.Abs(PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().ElapsedSeconds-probeClock)<0.005&&(bool)pool.GetType().GetProperty("IsQuiescent").GetValue(pool);
                    if(!probePassed)failure="Pause acknowledgement changed committed progress or active time";
                    if(probeCancel)PortableRuntimeV2RuntimeCookerPoc.RequestCancel();else PortableRuntimeV2RuntimeCookerPoc.Resume();probeReleased=true;
                }
            }
            if(EditorApplication.timeSinceStartup>deadline){PortableRuntimeV2RuntimeCookerPoc.RequestCancel();pauseBarrier?.Set();finishing=true;Status="INVALID timeout; draining";}
            if(startCompleted<0&&!(bool)Get("busy")){Finish("INVALID initialization: "+Get("latestStatus"));return;}
            if(startCompleted>=0&&!(bool)Get("busy")&&!(bool)Get("farPrepareAllActive"))
                Finish(((int)Get("farPrepareAllCompleted")-startCompleted==limit||probeCancel&&probePassed)&& (int)Get("farPrepareAllFailed")==0&&!finishing&&failure==null&&(!probePause||probePassed)?"COMPLETE":"FAILED: unexpected outcome");
        }
        private static void Finish(string message)
        {
            running=false;EditorApplication.update-=Observe;watch.Stop();
            var traces=(IList)C.GetField("editorConditionTraceRuns",S).GetValue(null);var lines=new List<string>{"rmbJob\tordinal\tworkerThread\tworkerCpuMs\tticksSelected,apply,extract,immutable,queue,workerStart,workerDone,validated,lookup,payloadStart,payloadDone,commit,checkpoint,ui,next"};int jobIndex=0;
            foreach(Array plan in traces){foreach(object trace in plan)if(trace!=null){var t=trace.GetType();lines.Add(jobIndex+"\t"+t.GetField("Ordinal").GetValue(trace)+"\t"+t.GetField("WorkerThread").GetValue(trace)+"\t"+Convert.ToString(t.GetField("WorkerCpuMs").GetValue(trace),CultureInfo.InvariantCulture)+"\t"+string.Join(",",(long[])t.GetField("Ticks").GetValue(trace)));}jobIndex++;}
            File.WriteAllLines(Path.Combine(root,"conditions.tsv"),lines);
            var pools=(IList)C.GetField("editorConditionPipelineRuns",S).GetValue(null);var poolRows=new List<long[]>();foreach(long[] row in pools)poolRows.Add(row);
            File.WriteAllText(Path.Combine(root,"metrics.json"),Serialize(new{status=message,mode,cacheScope=Get("farPrepareAllCacheScope"),legacy=legacyUsed,block=firstBlock,completed=startCompleted<0?0:(int)Get("farPrepareAllCompleted")-startCompleted,failed=Get("farPrepareAllFailed"),inventory=Get("farPrepareAllInventoryCount"),wallMs=watch.Elapsed.TotalMilliseconds,processCpuMs=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds-processCpuStart,mainCpuMs,mainAdvanceWallMs=mainTicks*1000.0/Stopwatch.Frequency,peakSampledManaged=peakManaged,peakUnityAllocated=peakUnity,baseManaged,baseUnity,baseRss,peakRss,gcCollections=new[]{GC.CollectionCount(0)-gcStart[0],GC.CollectionCount(1)-gcStart[1],GC.CollectionCount(2)-gcStart[2]},failure,probePause,probeCancel,probePassed,pausedCompleted,poseUnchanged=GameObject.FindGameObjectWithTag("Player").transform.position==initialPose,sourceJobs,attempts=PortableRuntimeV2FarMeshSimplifier.ExecutionCount-startAttempts,io=PortableRuntimeV2FarPackStore.ReadEditorIoCounters(),frames=Time.frameCount-startFrame,frequency=Stopwatch.Frequency,pools=poolRows,pose=UnityEngine.GameObject.FindGameObjectWithTag("Player").transform.position.ToString("R")}));
            File.WriteAllText(Path.Combine(root,"status.txt"),message);
            C.GetField("editorConditionWorkerTestCheckpoint",S).SetValue(null,null);pauseBarrier?.Dispose();pauseBarrier=null;
            C.GetField("editorConditionOutcome",S).SetValue(null,null);C.GetField("editorJobScheduler",S).SetValue(null,null);C.GetField("owner",S).SetValue(null,previousOwner);Exchange(previousRoot);
            C.GetField("editorFarConditionWorkers",S).SetValue(null,0);C.GetField("editorLegacyFarOuterSteps",S).SetValue(null,false);C.GetField("editorLegacyMeshHashAllocations",S).SetValue(null,false);C.GetField("editorTraceConditions",S).SetValue(null,false);C.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,false);
            PortableRuntimeV2FarPackStore.ResetEditorIoCounters(false);Time.timeScale=oldTimeScale;Application.targetFrameRate=oldFrameRate;QualitySettings.vSyncCount=oldVsync;EditorApplication.isPaused=true;
            Object.Destroy(driverObject);Object.Destroy(rootObject);driverObject=rootObject=null;Status=message;
        }
    }
}
#endif
