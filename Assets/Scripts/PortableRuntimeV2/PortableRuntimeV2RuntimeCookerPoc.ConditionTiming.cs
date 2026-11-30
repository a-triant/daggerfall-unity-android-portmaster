#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        private enum ConditionBoundary { Selected, ApplyStarted, ExtractionDone, InputReady, Queued, WorkerStarted, WorkerDone,
            Validated, LookupDone, PayloadStarted, PayloadDone, MappingCommitted, CheckpointDone, UiPublished, NextAdmitted, Count }
        private sealed class ConditionTrace
        {
            public int Ordinal, WorkerThread;
#if UNITY_EDITOR
            public int EditorClimate=-1, EditorSeason=-1, EditorWindow=-1;
            public int EditorGeometryReuse, EditorMemoReuse;
            public string EditorGeometryPolicy;
            public int EditorYieldCount;
            public long EditorYieldTicks, EditorTextureDecodes, EditorTextureHits;
            public long EditorTextureDecodeStart, EditorTextureHitStart;
#endif
            public readonly long[] Ticks = new long[(int)ConditionBoundary.Count];
            public double WorkerCpuMs;
            public void Mark(ConditionBoundary boundary)
            { if(boundary==ConditionBoundary.WorkerDone) Interlocked.Exchange(ref Ticks[(int)boundary],Stopwatch.GetTimestamp());
              else Interlocked.CompareExchange(ref Ticks[(int)boundary], Stopwatch.GetTimestamp(), 0); }
        }
        private ConditionTrace[] conditionTrace;
        private ConditionTrace activeConditionTrace;
#if UNITY_EDITOR
        private static bool editorLegacyFarOuterSteps, editorLegacyMeshHashAllocations, editorTraceConditions;
        private static readonly List<ConditionTrace[]> editorConditionTraceRuns = new List<ConditionTrace[]>();
#endif
        private static IEnumerator WrapFarJobForScheduling(string kind, IEnumerator job)
        {
            if (kind != "far") return job;
#if UNITY_EDITOR
            if (editorLegacyFarOuterSteps) return job;
#endif
            return new FarCoroutineStepper(job);
        }
        [StructLayout(LayoutKind.Explicit)] private struct MeshFloatBits
        {
            [FieldOffset(0)] public float Float;
            [FieldOffset(0)] public int Integer;
        }
        private static void HashMeshFloat(ref ulong hash, float value)
        {
#if UNITY_EDITOR
            if (editorLegacyMeshHashAllocations) { HashFloat(ref hash,value); return; }
#endif
            int bits = new MeshFloatBits { Float = value }.Integer;
            if (BitConverter.IsLittleEndian) HashInt(ref hash, bits);
            else { HashByte(ref hash,(byte)(bits>>24));HashByte(ref hash,(byte)(bits>>16));HashByte(ref hash,(byte)(bits>>8));HashByte(ref hash,(byte)bits); }
        }
        private void BeginConditionTrace(int count)
        {
            bool enabled = string.Equals(Environment.GetEnvironmentVariable("DFU_FAR_CONDITION_TIMINGS"),"1",StringComparison.Ordinal);
#if UNITY_EDITOR
            enabled |= editorTraceConditions;
#endif
            conditionTrace = enabled ? new ConditionTrace[Math.Min(60,count)] : null;
            activeConditionTrace = null;
        }
        private void TraceConditionSelected(int ordinal)
        {
            if(conditionTrace==null || ordinal>=conditionTrace.Length) {activeConditionTrace=null;return;}
            activeConditionTrace?.Mark(ConditionBoundary.NextAdmitted);
            activeConditionTrace=new ConditionTrace{Ordinal=ordinal};conditionTrace[ordinal]=activeConditionTrace;
            activeConditionTrace.Mark(ConditionBoundary.Selected);
#if UNITY_EDITOR
            if(farPreparation!=null){activeConditionTrace.EditorTextureDecodeStart=farPreparation.TextureAverages.Decodes;activeConditionTrace.EditorTextureHitStart=farPreparation.TextureAverages.Hits;}
#endif
        }
        private void TraceConditionBoundary(ConditionBoundary boundary)
        {
            activeConditionTrace?.Mark(boundary);
#if UNITY_EDITOR
            if(boundary==ConditionBoundary.InputReady&&activeConditionTrace!=null&&farPreparation!=null){activeConditionTrace.EditorTextureDecodes=farPreparation.TextureAverages.Decodes-activeConditionTrace.EditorTextureDecodeStart;activeConditionTrace.EditorTextureHits=farPreparation.TextureAverages.Hits-activeConditionTrace.EditorTextureHitStart;}
#endif
        }
        private void EndConditionTrace()
        {
            if(conditionTrace==null)return;
#if UNITY_EDITOR
            if(editorTraceConditions)lock(editorConditionTraceRuns)if(editorConditionTraceRuns.Count<128)editorConditionTraceRuns.Add(conditionTrace);
#endif
            // Numeric capture is bounded to one plan. Formatting is opt-in and once per job.
            if(string.Equals(Environment.GetEnvironmentVariable("DFU_FAR_CONDITION_TIMINGS"),"1",StringComparison.Ordinal))
            {
                var lines=new List<string>();
                foreach(var trace in conditionTrace)
                    if(trace!=null)lines.Add(trace.Ordinal+":"+string.Join(",",Array.ConvertAll(trace.Ticks,x=>x.ToString(System.Globalization.CultureInfo.InvariantCulture))));
                UnityEngine.Debug.Log("[PRV2 FAR CONDITIONS] frequency="+Stopwatch.Frequency+" numeric="+string.Join(";",lines));
            }
            conditionTrace=null;activeConditionTrace=null;
        }
    }
}
#endif
