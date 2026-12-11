#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // Research controls are excluded from the Android player. Each benchmark
        // explicitly resets them; family 57 remains the all-false reference.
        private static bool editorPhase128WaitBudget, editorPhase128ReuseComputation, editorPhase128ExtendedQueue;
        private static bool editorPhase128GeometryVariants;
        private static long editorPhase128ContextMisses,editorPhase128GeometryHits,editorPhase128GeometryBytes;
        private static long editorPhase128WaitResumes, editorPhase128MemoHits, editorPhase128MemoMisses, editorPhase128MemoBytes;
        private static bool Phase128CapacityFits(int vertices,int capacity)
        {return vertices>0&&capacity>=2&&capacity<=8&&(long)vertices*48*capacity<=4*1024*1024;}
        private static bool editorPhase128BackupPublication;
        private static Action<string,string> editorPhase128BackupStep;
        private static Action<string,string> editorPhase128CanonicalStep;
        // Research uses the exact existing backup-aware replacement fallback.
        // No checkpoint is batched or acknowledged before its own file flush.
        private static readonly object phase128StateReplacementGate=new object();
        private static void Phase128ReplaceByBackup(string temporary,string path,string backup,out bool published)
        {
            published=false;
            lock(phase128StateReplacementGate)
            {
                if(!System.IO.File.Exists(path))
                {System.IO.File.Move(temporary,path);published=true;editorPhase128BackupStep?.Invoke(path,"installed");return;}
                if(System.IO.File.Exists(backup))System.IO.File.Delete(backup);
                System.IO.File.Move(path,backup);
                try
                {
                    editorPhase128BackupStep?.Invoke(path,"backed-up");
                    System.IO.File.Move(temporary,path);published=true;editorPhase128BackupStep?.Invoke(path,"installed");
                    System.IO.File.Delete(backup);editorPhase128BackupStep?.Invoke(path,"cleaned");
                }
                catch
                {
                    if(!System.IO.File.Exists(path)&&System.IO.File.Exists(backup))System.IO.File.Move(backup,path);
                    throw;
                }
            }
        }
        private static bool editorPhase128GroupedTextureIdentity,editorPhase128MeasurePublication;
        private static long editorPhase128IdentityReads;
        private static readonly long[] editorPhase128PublicationTicks=new long[16],editorPhase128PublicationCalls=new long[16];
        private static long Phase128PublicationStart(){return editorPhase128MeasurePublication?System.Diagnostics.Stopwatch.GetTimestamp():0;}
        private static void Phase128PublicationMark(int phase,ref long at)
        {
            if(at==0)return;long now=System.Diagnostics.Stopwatch.GetTimestamp();
            Interlocked.Add(ref editorPhase128PublicationTicks[phase],now-at);Interlocked.Increment(ref editorPhase128PublicationCalls[phase]);at=now;
        }
    }
}
#endif
