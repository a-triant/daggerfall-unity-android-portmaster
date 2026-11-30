#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    // Immutable production snapshots, production search and exact output fingerprints.
    // No cache mutation or player/camera transform writes. Only isolated report output.
    public static class PortableRuntimeV2Phase121CpuQualification
    {
        private static readonly Type Cooker = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Type Worker = Cooker.GetNestedType("FarWorkerControl", BindingFlags.NonPublic);
        private static readonly Type Snapshot = Cooker.GetNestedType("MeshCpuData", BindingFlags.NonPublic);
        private static GameObject hostObject;
        private static PortableRuntimeV2RuntimeCookerPoc host;
        private static object worker, data;
        private static Bounds bounds;
        private static float[] ratios;
        private static Task<object> task;
        private static string root;
        private static string[] names;
        private static int resource, iteration, repeat, mode;
        private static bool pairs;
        private static int[] requestedModes;
        private static Unity.Profiling.ProfilerRecorder allocations;
        private static int gcStart;
        private static long peakManaged, peakUnity, mainAlloc, sampleStartAlloc, attemptStart;
        private static double processStart;
        private static Stopwatch watch;
        private static readonly Dictionary<string,string> fingerprints = new Dictionary<string,string>();
        public static string Status { get; private set; }
        public static string Start(string outputRoot, string[] rmbNames, int repeats = 3, bool compareAttemptPairs = false, int[] modesToTest = null)
        {
            if (hostObject != null || !EditorApplication.isPlaying || !EditorApplication.isPaused || EditorApplication.isCompiling)
                throw new InvalidOperationException("Requires qualified paused gameplay and idle harness.");
            if (!DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated)
                throw new InvalidOperationException("Validated real Arena2 required.");
            root = Path.GetFullPath(outputRoot);
            string allowed = Path.GetFullPath("reports/Phase121") + Path.DirectorySeparatorChar;
            if (!root.StartsWith(allowed,StringComparison.OrdinalIgnoreCase) || Directory.Exists(root))
                throw new InvalidOperationException("Use a fresh isolated reports/Phase121 child.");
            Cooker.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,true);
            Directory.CreateDirectory(root); names=rmbNames; repeat=repeats; resource=iteration=0;pairs=compareAttemptPairs;requestedModes=modesToTest;
            fingerprints.Clear();
            File.WriteAllText(Path.Combine(root,"searches.tsv"),"rmb\trepeat\tmode\tvertices\ttriangles\twallMs\tprocessCpuMs\tworkerMetrics\tsimplifierExecutions\tpeakSampledManaged\tpeakUnityAllocated\tmainAllocatedBytes\toutputSha256\tequivalent\tresult\n");
            hostObject=new GameObject("Phase121 immutable CPU qualification"); hostObject.SetActive(false);hostObject.hideFlags=HideFlags.HideAndDontSave;
            host=hostObject.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            EditorApplication.update+=Tick;
            return Status="STARTED "+root;
        }
        private static object F(object value,string name) {return value.GetType().GetField(name,I).GetValue(value);}
        private static void Capture()
        {
            long begin=Stopwatch.GetTimestamp(); long allocated=GC.GetAllocatedBytesForCurrentThread();
            if(!RMBLayout.GetBlockData(names[resource]+".RMB",out DFBlock blockData)) throw new InvalidDataException(names[resource]);
            GameObject block=RMBLayout.CreateBaseGameObject(ref blockData,0,0);block.SetActive(false);
            object input=null;
            try
            {
                Transform combined=block.transform.Find("Models/CombinedModels");
                input=typeof(PortableRuntimeV2FarRealDataQualification).GetMethod("Capture",S).Invoke(null,new object[]{combined,0,0,0});
                Mesh proxy=(Mesh)F(input,"Proxy");
                data=Cooker.GetMethod("CaptureMeshCpuData",S,null,new[]{typeof(Mesh),typeof(bool)},null).Invoke(null,new object[]{proxy,true});
                bounds=((Mesh)F(input,"Source")).bounds;
                ratios=(float[])Cooker.GetField((int)F(input,"Archives")>8?"ComplexFarTargetTriangleRatios":"OrdinaryFarTargetTriangleRatios",S).GetValue(null);
                File.AppendAllText(Path.Combine(root,"sources.tsv"),names[resource]+"\t"+F(input,"Archives")+"\t"+proxy.vertexCount+"\t"+proxy.GetIndexCount(0)/3+"\t"+((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency)+"\t"+(GC.GetAllocatedBytesForCurrentThread()-allocated)+"\n");
            }
            finally { (input as IDisposable)?.Dispose();Object.Destroy(block); }
        }
        private static void Launch()
        {
            // Counterbalanced ordering, no geometry/cache state change between modes.
            int[][] order=pairs?new[]{new[]{0,3},new[]{3,0},new[]{0,3}}:new[]{new[]{0,2,1},new[]{1,0,2},new[]{2,1,0}};
            int modes=requestedModes==null?(requestedModes==null?(pairs?2:3):requestedModes.Length):requestedModes.Length; mode=requestedModes==null?order[(iteration/modes)%3][iteration%modes]:requestedModes[(iteration%modes+iteration/modes)%modes];
            Cooker.GetField("editorFarSilhouetteMode",S).SetValue(null,mode);
            Cooker.GetField("cancelRequested",I).SetValue(host,false);Cooker.GetField("pauseRequested",I).SetValue(host,false);
            worker=Activator.CreateInstance(Worker,I,null,new object[]{host},null);
            peakManaged=GC.GetTotalMemory(false);peakUnity=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            allocations=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",10000);
            gcStart=GC.CollectionCount(0);
            mainAlloc=0;attemptStart=PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
            processStart=Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;watch=Stopwatch.StartNew();
            int triangles=((int[])F(data,"Indices")).Length/3;
            task=Task.Factory.StartNew(()=>Cooker.GetMethod("RunFarCpuSearch",S).Invoke(null,new object[]{data,bounds,triangles,ratios,names[resource],worker}),System.Threading.CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            Status=names[resource]+" repetition="+(iteration/(requestedModes==null?(pairs?2:3):requestedModes.Length))+" mode="+mode;
        }
        private static void WriteValue(BinaryWriter writer, object value)
        {
            writer.Write(value != null); if(value==null)return;
            if(value is string text){writer.Write(text);return;}
            if(value is int number){writer.Write(number);return;}
            if(value is float single){writer.Write(single);return;}
            if(value is double real){writer.Write(real);return;}
            if(value is bool boolean){writer.Write(boolean);return;}
            if(value is byte octet){writer.Write(octet);return;}
            if(value is Bounds box){WriteValue(writer,box.center);WriteValue(writer,box.size);return;}
            if(value is Array array){writer.Write(array.Length);foreach(object element in array)WriteValue(writer,element);return;}
            if(value is UnityEngine.Object)throw new InvalidDataException("CPU search unexpectedly retained a Unity object");
            FieldInfo[] fields=value.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance);
            Array.Sort(fields,(a,b)=>string.CompareOrdinal(a.Name,b.Name));
            writer.Write(fields.Length);foreach(var field in fields){writer.Write(field.Name);WriteValue(writer,field.GetValue(value));}
        }
        private static string Fingerprint(object result)
        {
            using(var bytes=new MemoryStream())
            {
                using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true))WriteValue(writer,result);
                using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }
        private static void Tick()
        {
            sampleStartAlloc=GC.GetAllocatedBytesForCurrentThread();
            try
            {
                if(!EditorApplication.isPlaying || EditorApplication.isCompiling) throw new InvalidOperationException("Session invalidated");
                if(data==null) Capture();
                if(task==null) {Launch();return;}
                peakManaged=Math.Max(peakManaged,GC.GetTotalMemory(false));peakUnity=Math.Max(peakUnity,UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
                if(!task.IsCompleted)return;
                watch.Stop();object result=task.GetAwaiter().GetResult();
                var allocationSamples=allocations.ToArray();allocations.Dispose();long allocationVolume=0;foreach(var sample in allocationSamples)allocationVolume+=sample.Value;
                File.AppendAllText(Path.Combine(root,"allocation-frame-counter.tsv"),names[resource]+"\t"+mode+"\t"+allocationVolume+"\t"+allocationSamples.Length+"\t"+(GC.CollectionCount(0)-gcStart)+"\n");
                File.AppendAllText(Path.Combine(root,"diagnostics.tsv"),names[resource]+"\t"+mode+"\t"+F(worker,"editorDiagnosticSamples")+"\t"+((long)F(worker,"editorDiagnosticMemoryTicks")*1000.0/Stopwatch.Frequency)+"\t"+((long)F(worker,"editorDiagnosticSummaryTicks")*1000.0/Stopwatch.Frequency)+"\n");
                string hash=Fingerprint(result);if(!fingerprints.ContainsKey(names[resource]))fingerprints.Add(names[resource],hash);
                bool equivalent=hash==fingerprints[names[resource]];
                var rows=(List<string>)Cooker.GetField("editorFarCpuMeasurements",S).GetValue(null);
                string metrics;lock(rows){metrics=rows[rows.Count-1];}
                File.AppendAllText(Path.Combine(root,"searches.tsv"),string.Join("\t",new object[]{names[resource],iteration/(requestedModes==null?(pairs?2:3):requestedModes.Length),mode,((Vector3[])F(data,"Vertices")).Length,((int[])F(data,"Indices")).Length/3,watch.Elapsed.TotalMilliseconds,Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds-processStart,metrics.Replace('\t','|'),PortableRuntimeV2FarMeshSimplifier.ExecutionCount-attemptStart,peakManaged,peakUnity,mainAlloc,hash,equivalent,"attempts="+F(result,"AttemptCount")+" iou="+F(result,"MinimumSilhouetteIou")+" cancelled="+F(result,"Cancelled")+" error="+F(result,"Error")+" failure="+F(result,"Failure")})+"\n");
                ((IDisposable)worker).Dispose();worker=null;task=null;
                if(!equivalent) throw new InvalidDataException("Mode output changed: "+names[resource]);
                iteration++; if(iteration>=repeat*(requestedModes==null?(pairs?2:3):requestedModes.Length)) {resource++;iteration=0;data=null;}
                if(resource>=names.Length) Finish("COMPLETE; exact output equivalence for "+names.Length+" resources x "+repeat+" repetitions x "+(requestedModes==null?(pairs?2:3):requestedModes.Length)+" modes");
            }
            catch(Exception ex) {Finish("FAILED: "+ex);}
            finally {mainAlloc+=GC.GetAllocatedBytesForCurrentThread()-sampleStartAlloc;}
        }
        private static void Finish(string status)
        {
            if(task!=null && !task.IsCompleted) {Worker.GetMethod("Cancel").Invoke(worker,null);Status="Cancellation draining: "+status;return;}
            EditorApplication.update-=Tick;
            if(worker!=null)((IDisposable)worker).Dispose();
            Cooker.GetField("editorFarSilhouetteMode",S).SetValue(null,4);
            Cooker.GetField("editorFarCpuMeasurementsEnabled",S).SetValue(null,false);
            Object.Destroy(hostObject);hostObject=null;host=null;data=null;task=null;worker=null;
            File.WriteAllText(Path.Combine(root,"status.txt"),status);Status=status;
        }
    }
}
#endif
