#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        private struct FarAttemptSpec { public float Ratio, Edge; public int Alternate; }
        private static FarCpuSearchResult EvaluateFarAttempt(MeshCpuData proxy, Bounds bounds, int triangles,
            FarAttemptSpec spec, Action<string,int,int> checkpoint)
        {
            var result=new FarCpuSearchResult {MinimumSilhouetteIou=1.0,Failure="simplifier returned no candidate"};
            int target=Mathf.CeilToInt(triangles*spec.Ratio);
            string prefix=spec.Alternate==0 ? "targetRatio="+spec.Ratio.ToString("R",CultureInfo.InvariantCulture)+" edgeScaleDenominator="+spec.Edge.ToString("F0",CultureInfo.InvariantCulture) :
                "alternateFirstCollapse="+spec.Alternate.ToString(CultureInfo.InvariantCulture)+" targetRatio="+spec.Ratio.ToString("R",CultureInfo.InvariantCulture)+" edgeScaleDenominator="+spec.Edge.ToString("F0",CultureInfo.InvariantCulture);
            PortableRuntimeV2FarMeshSimplificationResult simplified;
            try
            {
                simplified=PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(proxy.Vertices,proxy.Normals,proxy.Colors,proxy.Indices,bounds,
                    spec.Ratio,spec.Edge,0,Mathf.Min(MaximumFarSimplifierIterations,Mathf.Max(1,triangles-target)),checkpoint,spec.Alternate,spec.Alternate==0?0:1);
            }
            catch(InvalidOperationException ex){result.Failure=prefix+" "+ex.Message;return result;}
            int candidateTriangles=simplified==null||simplified.Indices==null?0:simplified.Indices.Length/3;
            if(simplified==null||simplified.TargetTriangleOverrun!=0||simplified.TargetTriangles!=target||candidateTriangles>=triangles||candidateTriangles>target)
            {
                result.Failure=spec.Alternate!=0 ? "alternateFirstCollapse="+spec.Alternate.ToString(CultureInfo.InvariantCulture)+" failed triangle-count validation" :
                    prefix+" target gate failed candidateTriangles="+candidateTriangles+" targetTriangles="+target+" boundaryCollapses="+(simplified==null?-1:simplified.BoundaryEdgeCollapses)+" overrun="+(simplified==null?-1:simplified.TargetTriangleOverrun);
                return result;
            }
            var candidate=new MeshCpuData{Vertices=simplified.Vertices,Indices=simplified.Indices,Bounds=simplified.Bounds};
            if(!TryCompareOrthographicSilhouettesData(proxy,candidate,out double minimumIou,out string error,checkpoint))
            {
                result.Failure=spec.Alternate==0 ? prefix+" silhouette fallback="+error : "alternateFirstCollapse="+spec.Alternate.ToString(CultureInfo.InvariantCulture)+" silhouette fallback="+error;
                return result;
            }
            result.Simplification=simplified;result.MinimumSilhouetteIou=minimumIou;result.EdgeScaleDenominator=spec.Edge;return result;
        }
        private static FarCpuSearchResult RunFarParallelAttemptSearch(MeshCpuData proxy,Bounds bounds,int triangles,float[] ratios,string name,FarWorkerControl worker)
        {
            var result=new FarCpuSearchResult{MinimumSilhouetteIou=1.0,Failure="simplifier returned no candidate"};
            int attempts=0;long start=Stopwatch.GetTimestamp();double cpuStart=EditorThreadCpuMilliseconds(),childCpu=0,childWall=0;
            try
            {
                for(int phase=0;phase<2&&result.Simplification==null;phase++)
                {
                    var specs=new List<FarAttemptSpec>();
                    if(phase==0)
                    {
                        foreach(float edge in FarEdgeScaleDenominators)
                        foreach(float ratio in ratios)
                            if(specs.Count<MaximumFarSimplifierAttempts)specs.Add(new FarAttemptSpec{Ratio=ratio,Edge=edge});
                    }
                    else if(triangles<=MaximumExactGeometryFarTriangles&&ratios!=null&&ratios.Length>0&&Mathf.CeilToInt(triangles*ratios[ratios.Length-1])<=triangles)
                        for(int alternate=1;alternate<=MaximumFarAlternateEdgeCandidates;alternate++)specs.Add(new FarAttemptSpec{Ratio=ratios[ratios.Length-1],Edge=FarEdgeScaleDenominators[FarEdgeScaleDenominators.Length-1],Alternate=alternate});
                    bool rasterLimit=false;
                    for(int next=0;next<specs.Count&&result.Simplification==null&&!rasterLimit;next+=2)
                    {
                        Task<FarCpuSearchResult> second=null;FarCpuSearchResult first=null,later=null;
                        if(next+1<specs.Count)
                        {
                            FarAttemptSpec childSpec=specs[next+1];worker.BeginSourceChild();Interlocked.Increment(ref editorFarSourceChildren);
                            try { second=PortableRuntimeV2FarWorkerSignal.StartDedicated(()=>
                            {
                                double c=EditorThreadCpuMilliseconds();long w=Stopwatch.GetTimestamp();
                                try { return EvaluateFarAttempt(proxy,bounds,triangles,childSpec,worker.SourceChildCheckpoint); }
                                finally {childCpu+=EditorThreadCpuMilliseconds()-c;childWall+=(Stopwatch.GetTimestamp()-w)*1000.0/Stopwatch.Frequency;worker.EndSourceChild();Interlocked.Decrement(ref editorFarSourceChildren);}
                            }); }
                            catch {worker.EndSourceChild();Interlocked.Decrement(ref editorFarSourceChildren);throw;}
                        }
                        try
                        {
                            first=EvaluateFarAttempt(proxy,bounds,triangles,specs[next],worker.Report);
                            if(second!=null){worker.WaitForSourceChild(second);later=second.GetAwaiter().GetResult();}
                        }
                        finally
                        {
                            if(second!=null&&!second.IsCompleted){worker.Cancel();try{second.GetAwaiter().GetResult();}catch(OperationCanceledException){}}
                        }
                        // Publication/search admission is ordered by the original attempt ordinal.
                        foreach(var candidate in later==null?new[]{first}:new[]{first,later})
                        {
                            if(candidate.Simplification!=null)candidate.Failure=result.Failure;
                            result=candidate;attempts++;result.AttemptCount=attempts;
                            if(result.Simplification!=null)break;
                            if(result.Failure!=null&&result.Failure.IndexOf("bounded raster work limit",StringComparison.OrdinalIgnoreCase)>=0)
                            {if(phase==0){attempts=MaximumFarSimplifierAttempts;result.AttemptCount=attempts;}rasterLimit=true;break;}
                        }
                    }
                }
            }
            catch(OperationCanceledException){result.Cancelled=true;}
            catch(Exception ex){result.Error=ex.GetType().Name+": "+ex.Message;}
            finally
            {
                worker.Finish();var ci=CultureInfo.InvariantCulture;
                string row=name+"\t"+editorFarSilhouetteMode+"\t"+((Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency).ToString("R",ci)+"\t"+(EditorThreadCpuMilliseconds()-cpuStart).ToString("R",ci)+"\t"+childCpu.ToString("R",ci)+"\t"+childWall.ToString("R",ci)+"\t-1\t-1\t-1\t0\t0";
                RecordEditorFarCpuMeasurement(row);
            }
            return result;
        }
    }
}
#endif
