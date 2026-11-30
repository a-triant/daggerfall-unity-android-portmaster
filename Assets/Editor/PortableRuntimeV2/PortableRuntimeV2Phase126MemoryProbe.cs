#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    // Read-only Windows Editor evidence. No stack contents are read or stored.
    public static class PortableRuntimeV2Phase126MemoryProbe
    {
        private const BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,I=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private static readonly Type C=typeof(PortableRuntimeV2RuntimeCookerPoc),Q=typeof(PortableRuntimeV2Phase126Qualification);
        private static readonly object gate=new object();
        private static readonly Dictionary<string,uint> ids=new Dictionary<string,uint>();
        private static string output;
        private static double deadline;
        private static object baseline;
        private static bool running;
        private static bool fillQueue;
        private static int holdEntered;
        private static ManualResetEventSlim publicationHold;
        public static string Status{get;private set;}
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access,bool inherit,uint id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern UIntPtr VirtualQuery(IntPtr address,out MemoryBasic information,UIntPtr bytes);
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationThread(IntPtr thread,int informationClass,out ThreadBasic information,uint bytes,out uint returned);
        [DllImport("psapi.dll")] private static extern bool GetProcessMemoryInfo(IntPtr process,out ProcessMemory counters,uint bytes);
        [StructLayout(LayoutKind.Sequential)] private struct ThreadBasic
        {public IntPtr ExitStatus,Teb,ProcessId,ThreadId,Affinity;public int Priority,BasePriority;}
        [StructLayout(LayoutKind.Sequential)] private struct MemoryBasic
        {public IntPtr BaseAddress,AllocationBase;public uint AllocationProtect;public UIntPtr RegionSize;public uint State,Protect,Type;}
        [StructLayout(LayoutKind.Sequential)] private struct ProcessMemory
        {public uint Size,PageFaults;public UIntPtr PeakWorkingSet,WorkingSet,PeakPagedPool,PagedPool,PeakNonPagedPool,NonPagedPool,Pagefile,PeakPagefile,PrivateBytes;}
        private static object Get(object value,string name){return value.GetType().GetField(name,I).GetValue(value);}
        private static object ProcessSample()
        {
            if(!GetProcessMemoryInfo(GetCurrentProcess(),out var counters,(uint)Marshal.SizeOf(typeof(ProcessMemory))))throw new InvalidOperationException("Process memory sample unavailable");
            return new{rssBytes=counters.WorkingSet.ToUInt64(),peakRssBytes=counters.PeakWorkingSet.ToUInt64(),privateBytes=counters.PrivateBytes.ToUInt64(),managedBytes=GC.GetTotalMemory(false),unityAllocated=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()};
        }
        public static string Start(string root,bool captureFullQueue=false)
        {
            if(running||Application.platform!=RuntimePlatform.WindowsEditor||IntPtr.Size!=8)throw new InvalidOperationException("Requires one idle 64-bit Windows Editor benchmark");
            output=Path.GetFullPath(root);baseline=ProcessSample();lock(gate)ids.Clear();fillQueue=captureFullQueue;holdEntered=0;publicationHold=fillQueue?new ManualResetEventSlim(false):null;
            string result=PortableRuntimeV2Phase126Qualification.Start(root,1,"CASTAA01",60,null,false,null,false,false,false,"C:/Users/a_tri/Downloads/DaggerfallUnity_R36S/artifacts/phase124/fixtures/array-cache",false,7,false,true,4,"checkpoint-durable",false,0);
            var field=C.GetField("editorPhase126StageCheckpoint",S);var previous=(Action<string,int>)field.GetValue(null);
            field.SetValue(null,new Action<string,int>((stage,ordinal)=>
            {
                string role=stage=="compute"?"compute":stage=="pending-publication"?"writer":stage=="preparing"?"main":null;
                if(role!=null)lock(gate)ids[role]=GetCurrentThreadId();
                if(fillQueue&&stage=="pending-publication"&&Interlocked.CompareExchange(ref holdEntered,1,0)==0&&!publicationHold.Wait(10000))throw new TimeoutException("Phase126 bounded queue retention sample");
                previous?.Invoke(stage,ordinal);
            }));
            running=true;deadline=EditorApplication.timeSinceStartup+60;EditorApplication.update+=Observe;return Status=result;
        }
        private static object StackSample(string role,uint id)
        {
            IntPtr handle=OpenThread(0x0040,false,id);
            if(handle==IntPtr.Zero)return new{role,id,error="OpenThread failed"};
            try
            {
                int status=NtQueryInformationThread(handle,0,out var info,(uint)Marshal.SizeOf(typeof(ThreadBasic)),out uint returned);
                if(status!=0||returned!=Marshal.SizeOf(typeof(ThreadBasic))||info.ThreadId.ToInt64()!=id||info.ProcessId.ToInt64()!=Process.GetCurrentProcess().Id)
                    return new{role,id,error="Thread metadata validation failed",status,returned};
                IntPtr top=Marshal.ReadIntPtr(info.Teb,IntPtr.Size),limit=Marshal.ReadIntPtr(info.Teb,2*IntPtr.Size);
                UIntPtr bytes=VirtualQuery(limit,out var region,(UIntPtr)Marshal.SizeOf(typeof(MemoryBasic)));
                long high=top.ToInt64(),low=limit.ToInt64(),allocation=region.AllocationBase.ToInt64();
                if(bytes.ToUInt64()!=(ulong)Marshal.SizeOf(typeof(MemoryBasic))||!(allocation<=low&&low<high)||region.State!=0x1000)
                    return new{role,id,error="Stack range validation failed"};
                return new{role,id,stackReservationBytes=high-allocation,committedStackRangeBytes=high-low,queryBytes=bytes.ToUInt64(),note="Committed range sampled while parked; neither exact stack use nor Android stack qualification"};
            }
            finally{CloseHandle(handle);}
        }
        private static void Observe()
        {
            if(!running)return;
            object driver=Q.GetField("driver",S).GetValue(null);
            if(driver==null||EditorApplication.timeSinceStartup>deadline)
            {running=false;EditorApplication.update-=Observe;Status="FAILED: memory acknowledgement unavailable";return;}
            object activePool=Get(driver,"editorConditionPipeline");
            bool full=fillQueue&&activePool!=null&&(int)activePool.GetType().GetProperty("Outstanding").GetValue(activePool)==4&&(int)Get(activePool,"Finished")>=4;
            if(!(bool)Get(driver,"paused")&&!full)return;
            try
            {
                // Hold the already acknowledged pause during this metadata-only sample.
                Q.GetField("probePausedAt",S).SetValue(null,EditorApplication.timeSinceStartup+120);
                if(full)PortableRuntimeV2RuntimeCookerPoc.RequestPause();
                object pool=Get(driver,"editorConditionPipeline");var arrays=new HashSet<Array>();var sources=new HashSet<Array>();var geometries=new HashSet<Array>();long bytes=0,reservedGrowth=0;int snapshots=0,sourceVertices=0,geometryVertices=0,materialSlots=0;
                foreach(object input in (IEnumerable)Get(pool,"order"))
                {
                    snapshots++;var colors=(Color32[])Get(input,"MaterialColors");if(arrays.Add(colors))bytes+=(long)colors.Length*4;
                    var vertices=(Vector3[])Get(input,"Vertices");sources.Add(vertices);sourceVertices=Math.Max(sourceVertices,vertices.Length);materialSlots=Math.Max(materialSlots,colors.Length);
                    var geometry=(PortableRuntimeV2FarSharedGeometryPayload)Get(input,"Geometry");geometries.Add(geometry.Vertices);geometryVertices=Math.Max(geometryVertices,geometry.VertexCount);
                    reservedGrowth+=(long)Get(Get(Get(input,"Publication"),"Budget"),"Reservation");
                }
                foreach(string name in new[]{"done","published"})foreach(DictionaryEntry entry in (IDictionary)Get(pool,name))
                {var payload=(byte[])Get(entry.Value,"ColorBytes");if(payload!=null&&arrays.Add(payload))bytes+=payload.Length;}
                var stacks=new List<object>();lock(gate)foreach(var row in ids)stacks.Add(StackSample(row.Key,row.Value));
                object receipt=new{status="CAPTURED",controlledFullQueue=full,baseline,paused=ProcessSample(),retainedConditionArraysBytes=bytes,outstandingSnapshots=snapshots,sourceVertices,geometryVertices,materialSlots,distinctSourceVertexArrays=sources.Count,distinctGeometryVertexArrays=geometries.Count,reservedFutureStorageBytes=reservedGrowth,stackSamples=stacks,scope="Whole Windows Editor process; known retained condition arrays exclude shared RMB geometry, the active writer's local payload and transient/native allocator buffers"};
                string text=(string)Type.GetType("Newtonsoft.Json.JsonConvert, Newtonsoft.Json").GetMethod("SerializeObject",new[]{typeof(object)}).Invoke(null,new[]{receipt});File.WriteAllText(Path.Combine(output,"memory.json"),text);Status="CAPTURED; resuming isolated job";
            }
            catch(Exception ex){Status="FAILED: "+ex.GetType().Name+": "+ex.Message;File.WriteAllText(Path.Combine(output,"memory-error.txt"),Status);}
            finally
            {publicationHold?.Set();Q.GetField("probePausedAt",S).SetValue(null,EditorApplication.timeSinceStartup-1);running=false;EditorApplication.update-=Observe;}
        }
    }
}
#endif
