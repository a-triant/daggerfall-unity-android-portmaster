#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed class Phase136CoroutineHost:MonoBehaviour {}
    public static class PortableRuntimeV2Phase136Qualification
    {
        const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Cache=C.GetNestedType("PocCache",BindingFlags.NonPublic);
        static PortableRuntimeV2RuntimeCookerPoc driver;static GameObject go,hostGo;static Phase136CoroutineHost host;
        static object previousOwner;static string root,previousRoot;static bool running;static int oldRate,oldVsync,leaves,completed;static float oldScale;static Stopwatch watch;
        static long mainTicks,peakManaged,peakUnity;static int[] gc;static long lastFrame;static readonly List<double> periods=new List<double>();static long lastTicks;
        static bool requestPause,requestCancel,pauseSeen,pausePassed;static double pausedAt,pausedClock;static int pauseAt,cancelAt,pausedCompleted;static string mode;
        public static string Status {get;private set;}
        static object Get(string field)=>C.GetField(field,I).GetValue(driver);
        static string Serialize(object value)=>(string)Type.GetType("Newtonsoft.Json.JsonConvert, Newtonsoft.Json").GetMethod("SerializeObject",new[]{typeof(object)}).Invoke(null,new[]{value});
        static string Exchange(string value)=>(string)Cache.GetMethod("ExchangeEditorRootForContractTesting",S).Invoke(null,new object[]{value});
        public static string Start(string output,string selectedMode="legacy",string template=null,int pauseAfter=-1,int cancelAfter=-1,bool resume=false)
        {
            if(running||!EditorApplication.isPlaying||EditorApplication.isCompiling||!DaggerfallUnity.Instance.IsReady||!DaggerfallUnity.Instance.IsPathValidated||!Game.GameManager.Instance.PlayerEntity.GodMode)throw new InvalidOperationException("Qualified idle PC gameplay required");
            root=Path.GetFullPath(output);string allowed=Path.GetFullPath("reports/Phase136")+Path.DirectorySeparatorChar;
            if(!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase)||(!resume&&Directory.Exists(root)))throw new InvalidOperationException("New isolated Phase136 root required");
            Directory.CreateDirectory(root);Directory.CreateDirectory(Path.Combine(root,"cache"));
            if(template!=null){string sourceRoot=Path.GetFullPath(template);foreach(string f in Directory.GetFiles(sourceRoot,"*",SearchOption.AllDirectories)){string dest=Path.Combine(root,"cache",f.Substring(sourceRoot.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(f,dest,false);}}
            mode=selectedMode;pauseAt=pauseAfter;cancelAt=cancelAfter;pauseSeen=pausePassed=requestPause=requestCancel=false;
            go=new GameObject("Phase136 isolated Array owner");go.SetActive(false);driver=go.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();previousOwner=C.GetField("owner",S).GetValue(null);previousRoot=Exchange(Path.Combine(root,"cache"));C.GetField("owner",S).SetValue(null,driver);
            C.GetField("editorArrayLegacyMode",S).SetValue(null,mode=="legacy");C.GetField("editorJobScheduler",S).SetValue(null,new Action<IEnumerator>(Schedule));
            hostGo=new GameObject("Phase136 real engine driver");host=hostGo.AddComponent<Phase136CoroutineHost>();
            oldScale=Time.timeScale;oldRate=Application.targetFrameRate;oldVsync=QualitySettings.vSyncCount;Time.timeScale=0;Application.targetFrameRate=30;QualitySettings.vSyncCount=0;EditorApplication.isPaused=false;
            peakManaged=GC.GetTotalMemory(false);peakUnity=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();gc=new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};leaves=completed=0;mainTicks=0;periods.Clear();lastFrame=Time.frameCount;lastTicks=Stopwatch.GetTimestamp();PortableRuntimeV2FarCostProbe.Begin(true);watch=Stopwatch.StartNew();running=true;EditorApplication.update+=Observe;
            bool started;string error;
            if(mode=="fresh") {var method=C.GetMethod("TryStartFreshArrayGeneration",S);if(method==null)throw new InvalidOperationException("Fresh implementation not installed");object[] args={resume,null};started=(bool)method.Invoke(null,args);error=(string)args[1];}
            else started=PortableRuntimeV2RuntimeCookerPoc.TryStartArrayJob(mode=="verify"?PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify:mode=="reload"?PortableRuntimeV2RuntimeCookerPoc.JobOperation.Reload:PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare,out error);
            if(!started){Finish("FAILED "+error);return Status;}return Status="RUNNING "+mode;
        }
        public static string Lookup(string output,string legacyRoot,string compactRoot,int passes=3)
        {
            if(EditorApplication.isPlaying||running)throw new InvalidOperationException("Stopped PC Editor required for lookup timing");
            output=Path.GetFullPath(output);if(!output.StartsWith(Path.GetFullPath("reports/Phase136")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Isolated result path required");
            var identities=new List<object[]>();
            foreach(string path in Directory.GetFiles(legacyRoot,"*.bin"))using(var f=File.OpenRead(path))using(var r=new BinaryReader(f)){r.ReadBytes(((byte[])Cache.GetField("Magic",S).GetValue(null)).Length);r.ReadInt32();string job=r.ReadString(),key=r.ReadString();ulong hash=r.ReadUInt64();if(PortableRuntimeV2ArrayPackStore.IsArray(job))identities.Add(new object[]{job,key,hash});}
            var rows=new List<object>();string old=Exchange(null);
            try{foreach(string source in new[]{legacyRoot,compactRoot}){Exchange(source);C.GetField("editorArrayLegacyMode",S).SetValue(null,source==legacyRoot);PortableRuntimeV2ArrayPackStore.InvalidateReadCache();long indexBefore=PortableRuntimeV2ArrayPackStore.IndexLoads;
                for(int pass=0;pass<passes;pass++){long bytes=0;var clock=Stopwatch.StartNew();foreach(var id in identities){object[] args={id[0],id[1],id[2],null,false,null};if(!(bool)Cache.GetMethod("TryRead",S).Invoke(null,args))throw new InvalidDataException("Array lookup failed: "+args[5]);bytes+=((byte[])args[3]).Length;}clock.Stop();rows.Add(new{source,pass,records=identities.Count,wallMs=clock.Elapsed.TotalMilliseconds,decodedBytes=bytes,indexLoads=PortableRuntimeV2ArrayPackStore.IndexLoads-indexBefore});}}
            }finally{Exchange(old);C.GetField("editorArrayLegacyMode",S).SetValue(null,false);}
            File.WriteAllText(output,Serialize(rows));return "Measured "+identities.Count+" identities in legacy and compact stores";
        }
        static void Schedule(IEnumerator routine)
        {
            if(mode!="legacy")routine=(IEnumerator)Activator.CreateInstance(C.GetNestedType("FarCoroutineStepper",BindingFlags.NonPublic),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{routine},null);
            host.StartCoroutine(new Measured(routine));
        }
        sealed class Measured:IEnumerator,IDisposable
        {
            readonly IEnumerator routine;public object Current{get;private set;}public Measured(IEnumerator value){routine=value;}
            public bool MoveNext(){long start=Stopwatch.GetTimestamp();try{bool more=routine.MoveNext();if(more){object current=routine.Current;Current=current is IEnumerator child?new Measured(child):current;if(!(current is IEnumerator))leaves++;}return more;}finally{mainTicks+=Stopwatch.GetTimestamp()-start;}}
            public void Reset(){throw new NotSupportedException();}public void Dispose(){(routine as IDisposable)?.Dispose();}
        }
        static void Observe()
        {
            if(!running)return;long now=Stopwatch.GetTimestamp();if(Time.frameCount!=lastFrame){if(periods.Count<16384)periods.Add((now-lastTicks)*1000.0/Stopwatch.Frequency);lastFrame=Time.frameCount;lastTicks=now;}
            peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));peakUnity=Math.Max(peakUnity,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());var s=PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();completed=s.Completed;
            if(pauseAt>=0&&!requestPause&&s.Completed>=pauseAt){requestPause=true;PortableRuntimeV2RuntimeCookerPoc.RequestPause();}
            if(requestPause&&!pauseSeen&&s.IsPaused){pauseSeen=true;pausedAt=EditorApplication.timeSinceStartup;pausedClock=s.ElapsedSeconds;pausedCompleted=s.Completed;}
            if(pauseSeen&&EditorApplication.timeSinceStartup-pausedAt>=0.3){pausePassed=s.Completed==pausedCompleted&&Math.Abs(s.ElapsedSeconds-pausedClock)<0.005;pauseSeen=false;pauseAt=-1;PortableRuntimeV2RuntimeCookerPoc.Resume();}
            if(cancelAt>=0&&!requestCancel&&s.Completed>=cancelAt){requestCancel=true;PortableRuntimeV2RuntimeCookerPoc.RequestCancel();}
            if(watch.Elapsed.TotalSeconds>600){PortableRuntimeV2RuntimeCookerPoc.RequestCancel();}
            if(!(bool)Get("busy"))Finish((int)Get("failedItems")==0&&((int)Get("completedItems")== (int)Get("totalItems")||requestCancel)?"COMPLETE":"FAILED "+Get("latestStatus"));
        }
        static void Finish(string status)
        {
            if(!running)return;watch.Stop();running=false;EditorApplication.update-=Observe;PortableRuntimeV2FarCostProbe.Stop();
            string suffix=File.Exists(Path.Combine(root,"metrics.json"))?"-resume":"";
            File.WriteAllText(Path.Combine(root,"metrics"+suffix+".json"),Serialize(new{status,mode,scheduler=mode=="legacy"?"legacy-engine":"bounded-stepper",wallMs=watch.Elapsed.TotalMilliseconds,completed=Get("completedItems"),total=Get("totalItems"),succeeded=Get("succeededItems"),skipped=Get("skippedItems"),failed=Get("failedItems"),pausePassed,requestPause,requestCancel,activeElapsed=Get("lastElapsedSeconds"),mainAdvanceMs=mainTicks*1000.0/Stopwatch.Frequency,leafYields=leaves,cooperativeYields=Get("checkpointYieldCount"),cooperativeWaitTicks=Get("checkpointYieldWaitTicks"),frequency=Stopwatch.Frequency,peakManaged,peakUnity,gc=new[]{GC.CollectionCount(0)-gc[0],GC.CollectionCount(1)-gc[1],GC.CollectionCount(2)-gc[2]},framePeriodsMs=periods,stages=PortableRuntimeV2FarCostProbe.Snapshot()}));
            File.WriteAllText(Path.Combine(root,"details"+suffix+".txt"),(string)Get("latestDetail"));
            C.GetField("editorJobScheduler",S).SetValue(null,null);C.GetField("owner",S).SetValue(null,previousOwner);Exchange(previousRoot);C.GetField("editorArrayLegacyMode",S).SetValue(null,false);Time.timeScale=oldScale;Application.targetFrameRate=oldRate;QualitySettings.vSyncCount=oldVsync;EditorApplication.isPaused=true;Object.Destroy(hostGo);Object.Destroy(go);Status=status;
        }
    }
}
#endif
