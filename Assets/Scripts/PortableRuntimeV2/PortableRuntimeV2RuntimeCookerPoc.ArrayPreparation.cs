#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Diagnostics;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
#if UNITY_EDITOR
        private static bool editorArrayLegacyMode;
#endif
        private PortableRuntimeV2ArrayPackStore.Builder arraySession;
        private bool arraySessionFresh,arrayCommitted;
        private string arrayCategory="Exterior CombinedModels";
        private static bool nextArrayFresh,nextArrayResume;
        [ThreadStatic] private static bool arrayJobRead;
        private static bool LegacyArrayMode
        {
            get {
#if UNITY_EDITOR
                return editorArrayLegacyMode;
#else
                return false;
#endif
            }
        }
        private readonly struct ArrayReadScope : IDisposable
        {
            readonly bool previous;
            public ArrayReadScope(bool active){previous=arrayJobRead;arrayJobRead=active;}
            public void Dispose(){arrayJobRead=previous;}
        }
        private static ArrayReadScope EnterArrayJobRead(){return new ArrayReadScope(true);}
        public static bool TryStartFreshArrayGeneration(bool resume,out string error)
        {
            if(owner!=null&&owner.busy){error="Another preparation job is running.";return false;}
            nextArrayFresh=true;nextArrayResume=resume;
            try{return TryStartArrayJob(JobOperation.Prepare,out error);}
            finally{nextArrayFresh=false;nextArrayResume=false;}
        }
        private bool BeginArrayGeneration(JobOperation operation,RunMetrics metrics)
        {
            arrayCommitted=false;
            if(operation!=JobOperation.Prepare||LegacyArrayMode)return true;
            try {
            if(!PocCache.CheckFarPackWriteBudget(PocCache.Root,4096,out string error))throw new IOException(error);
            arraySession=new PortableRuntimeV2ArrayPackStore.Builder(PocCache.Root,arraySessionFresh,arraySessionFresh?arrayResumeRequested:true);
            activeClock.Start(arraySession.PriorActiveSeconds+activeClock.Seconds);
            checkpointBudget.Resume(Stopwatch.GetTimestamp());return true;
            } catch(Exception e){FailJob(metrics,"array-staging-open-rejected",e.Message);return false;}
        }
        private bool arrayResumeRequested;
        public static bool IsFreshArrayGeneration => owner!=null && owner.activeJobKind=="array" && owner.arraySessionFresh;
        private bool StageValidatedArray(string job,string key,ulong input,SliceRecord record,RunMetrics metrics)
        {
            if(arraySession==null||arraySession.WasTouched(job,key,input))return true;
            try{byte[] payload=SerializeSlice(record);if(!PocCache.TryWrite(job,key,input,payload,out string error))throw new IOException(error);return true;}
            catch(Exception e){FailJob(metrics,"array-staging-rejected",e.Message);return false;}
        }
                private IEnumerator CommitArrayGeneration(RunMetrics metrics)
        {
            if(arraySession==null)yield break;
            if(!PocCache.CheckFarPackWriteBudget(PocCache.Root,arraySession.StoredBytes+4096,out string headroom))
            {FailJob(metrics,"array-promotion-storage-refused",headroom);yield break;}
            using(var steps=arraySession.Seal(totalItems,PocCache.ValidateArrayEnvelope,activeClock.Seconds,()=>cancelRequested))
            {
                while(true)
                {
                    bool more=false;string error=null;
                    try{more=steps.MoveNext();}catch(Exception ex){error=ex.Message;}
                    if(error!=null){if(cancelRequested){metrics.Outcome="cancelled-at-safe-checkpoint";latestStatus="Array staging retained; committed cache unchanged";}else FailJob(metrics,"array-promotion-rejected",error);yield break;}
                    if(!more)break;
                    SetStage("Array compact record "+steps.Current+"/"+totalItems,"validating and sealing compact generation");
                    yield return SafeCheckpoint();if(StopForCancellation(metrics))yield break;
                }
            }
            var stats=arraySession.Completion;
            if(stats==null){FailJob(metrics,"array-promotion-incomplete","No committed generation receipt");yield break;}
            arrayCommitted=true;currentCacheStatus=PocCache.ArrayPhysicalDetails();
            AppendDetail(metrics,PocCache.PurgeObsoleteRdbArrayRecords());
            if (!string.IsNullOrEmpty(stats.Generation))
            {
                string dependencyError;
                if (PortableRuntimeV2PreparationDependency.TryRecordArray(
                        PocCache.Root, stats.Generation, out dependencyError))
                    AppendDetail(metrics, "Array dependency recorded: generation=" + stats.Generation);
                else
                    AppendDetail(metrics, "Array dependency record failed: " + dependencyError);
            }
            AppendDetail(metrics,"Compact Array committed: "+stats.LogicalRecords+" logical records, "+stats.CanonicalDataFiles+" canonical data files, "+stats.Bytes+" bytes; legacy files retained. "+currentCacheStatus+(stats.Error==null?"":" Warning: "+stats.Error));
        }

        private static bool TryLoadArraySource(DaggerfallUnity dfu, int archive, int record, int frame,
            out PortableRuntimeV2StageDSourcePixels source, out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(52,"Array.SourceMaterialLoad"))
#endif
                return PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(dfu,archive,record,frame,out source,out error);
        }
        private static ulong HashArraySourceMips(PortableRuntimeV2StageDSourcePixels source)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(54,"Array.SourceMipHash"))
#endif
                return PortableRuntimeV2CombinedModelsAtlasArrayData.ComputeSourceMipChainHash(source);
        }
        private static bool TryBuildArrayPaddedSlice(PortableRuntimeV2StageDSourcePixels source,int width,int height,
            out Color32[][] mips,out ulong sourceHash,out ulong paddedHash,out string error)
        {
#if UNITY_EDITOR
            using (PortableRuntimeV2FarCostProbe.Enter(53,"Array.TexturePaddingAndMips"))
#endif
                return PortableRuntimeV2CombinedModelsAtlasArrayData.TryBuildPaddedRepeatSlice(source,width,height,out mips,out sourceHash,out paddedHash,out error);
        }
    }
}
#endif
