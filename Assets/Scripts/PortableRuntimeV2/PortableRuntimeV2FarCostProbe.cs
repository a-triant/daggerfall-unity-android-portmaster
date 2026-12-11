#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    // Synchronous scopes only: coroutine waits are measured separately by the
    // coordinator. No string formatting, locks or allocations on repeated entry.
    public static class PortableRuntimeV2FarCostProbe
    {
        public sealed class Row
        {
            public string Stage;
            public int Thread, Id;
            public bool Main;
            public long Calls, InclusiveTicks, ExclusiveTicks, MaxTicks;
            public double CpuMs, ExclusiveCpuMs;
        }
        // Optional numeric timeline. Allocated only for a requested Editor
        // profile, bounded per lane, and never included in the player.
        public struct Sample
        {
            public int Id, Thread, Depth;
            public bool Main;
            public long Start, End, ExclusiveTicks;
            public double CpuMs, ExclusiveCpuMs;
        }
        public const int MaximumSamplesPerLane=16384;
        public static bool CaptureSamples;
        private sealed class Lane
        {
            public readonly Row[] Rows = new Row[64];
            public Sample[] Samples;
            public int SampleCount, Dropped;
            public readonly long[] ChildTicks = new long[32];
            public readonly double[] ChildCpu = new double[32];
            public int Generation, Depth;
        }
        private static readonly object gate = new object();
        private static readonly List<Lane> lanes = new List<Lane>();
        [ThreadStatic] private static Lane lane;
        private static int generation, mainThread;
        private static volatile bool enabled;
        public static long SourceBytes {get;private set;}
        public static int SourceFiles {get;private set;}
        public static void SetSourceFiles(int count){if(enabled)SourceFiles=count;}
        public static void CountSourceBytes(int count){if(enabled)SourceBytes+=count;}
        public static void Begin(bool active)
        {
            enabled = false;SourceBytes=0;SourceFiles=0;
            lock(gate) { lanes.Clear(); generation++; mainThread = Thread.CurrentThread.ManagedThreadId; }
            enabled = active;
        }
        public static void Stop() { enabled = false; }
        public readonly struct Scope : IDisposable
        {
            private readonly Lane owner;
            private readonly Row row;
            private readonly int depth;
            private readonly long started;
            private readonly double cpu;
            private Scope(Lane lane,Row row)
            {
                owner=lane;this.row=row;depth=lane.Depth++;lane.ChildTicks[depth]=0;lane.ChildCpu[depth]=0;
                cpu=PortableRuntimeV2RuntimeCookerPoc.Phase124ThreadCpuMs();started=Stopwatch.GetTimestamp();
            }
            public void Dispose()
            {
                if(owner==null)return;
                long ended=Stopwatch.GetTimestamp();
                long elapsed=ended-started;
                double used=PortableRuntimeV2RuntimeCookerPoc.Phase124ThreadCpuMs()-cpu;
                owner.Depth--;row.Calls++;row.InclusiveTicks+=elapsed;row.ExclusiveTicks+=Math.Max(0,elapsed-owner.ChildTicks[depth]);
                row.CpuMs+=used;row.ExclusiveCpuMs+=Math.Max(0,used-owner.ChildCpu[depth]);row.MaxTicks=Math.Max(row.MaxTicks,elapsed);
                if(owner.Samples!=null)
                {
                    if(owner.SampleCount<owner.Samples.Length)
                        owner.Samples[owner.SampleCount++]=new Sample{Id=row.Id,Thread=row.Thread,Main=row.Main,Depth=depth,Start=started,End=ended,ExclusiveTicks=Math.Max(0,elapsed-owner.ChildTicks[depth]),CpuMs=used,ExclusiveCpuMs=Math.Max(0,used-owner.ChildCpu[depth])};
                    else owner.Dropped++;
                }
                if(depth>0){owner.ChildTicks[depth-1]+=elapsed;owner.ChildCpu[depth-1]+=used;}
            }
            internal static Scope Create(int id,string name)
            {
                if(!enabled)return default;
                if(lane==null||lane.Generation!=generation)
                { lane=new Lane{Generation=generation,Samples=CaptureSamples?new Sample[MaximumSamplesPerLane]:null};lock(gate)lanes.Add(lane); }
                if(lane.Depth>=32)throw new InvalidOperationException("Cost probe nesting exceeds bound");
                Row row=lane.Rows[id];
                if(row==null)lane.Rows[id]=row=new Row{Id=id,Stage=name,Thread=Thread.CurrentThread.ManagedThreadId,Main=Thread.CurrentThread.ManagedThreadId==mainThread};
                return new Scope(lane,row);
            }
        }
        public static Scope Enter(int id,string name) { return Scope.Create(id,name); }
        public static Sample[] SnapshotSamples()
        {
            var result=new List<Sample>();lock(gate)foreach(var item in lanes)
                if(item.Samples!=null)for(int i=0;i<item.SampleCount;i++)result.Add(item.Samples[i]);
            return result.ToArray();
        }
        public static int DroppedSamples {get{int value=0;lock(gate)foreach(var item in lanes)value+=item.Dropped;return value;}}
        public static Row[] Snapshot()
        {
            var rows=new List<Row>();lock(gate)foreach(var lane in lanes)foreach(var row in lane.Rows)if(row!=null)rows.Add(row);
            return rows.ToArray();
        }
    }
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        internal static double Phase124ThreadCpuMs(){return EditorThreadCpuMilliseconds();}
        private static Action<object> editorPhase124Finished;
        private static Action<object> editorPhase124Preparation;
    }
}
#endif
