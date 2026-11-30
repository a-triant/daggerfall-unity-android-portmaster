#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
using System;
using System.IO;
using System.Text;
using System.Globalization;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2RuntimeCookerPoc
    {
        // Same bound as the schema-2 checkpoint reader. Publication descriptors
        // capture both roots and all Unity/JNI-dependent storage facts on main.
        private const int MaximumPublicationStateBytes = 4096;
        private sealed class PublicationWriteBudget
        {
            private readonly string root;
            private long remaining;
            public readonly long Reservation;
            public PublicationWriteBudget(string root,long maximumRequestBytes)
            {
                if(string.IsNullOrEmpty(root)||maximumRequestBytes<0)throw new ArgumentOutOfRangeException();
                this.root=root;remaining=maximumRequestBytes;
                Reservation=checked(maximumRequestBytes+2L*MaximumPublicationStateBytes);
            }
            // Single ordered writer owns this mutable counter. No Unity or JNI.
            public bool Check(string path,long requested,out string error)
            {
                error=null;
                if(!string.Equals(root,path,StringComparison.Ordinal)||requested<0||requested>remaining)
                {error="FAR publication exceeded its captured root/growth budget";return false;}
                remaining-=requested;return true;
            }
        }
        private static partial class PocCache
        {
            // Called only by main-thread admission, before a managed job is queued.
            public static bool TryCaptureFarPublicationBudget(string path,long reserved,long requested,out string error)
            {
#if UNITY_EDITOR
                using(PortableRuntimeV2FarCostProbe.Enter(33,"CapturePublicationBudget"))
                {
#endif

                error=null;
                if(reserved<0||requested<0){error="Invalid FAR reservation";return false;}
                if(!TryGetPersistentStorageSpace(path,out long available,out long total,out error))return false;
                if(available<reserved||!HasDiskWriteHeadroom(available-reserved,total,requested,out _))
                {error="FAR publication denied by the existing persistent-storage reserve";return false;}
                return true;
            
#if UNITY_EDITOR
                }
#endif
            }
            public static bool TryWriteResumeStateAtRoot(
                string root,
                string job,
                string operation,
                int completed,
                int total,
                string resource,
                string stage,
                string cacheStatus,
                string state,
                string cacheScope, out string error)
            {
#if UNITY_EDITOR
                using(PortableRuntimeV2FarCostProbe.Enter(35,"WriterResumeState"))
                {
#endif

#if UNITY_EDITOR
                long phase128=Phase128PublicationStart();
#endif
                error = null;
                string temporary = null;
                try
                {
                    Directory.CreateDirectory(root);
                    string path = Path.Combine(root, "resume-state.txt");
                    string backup = path + ".bak";
                    temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    string body =
                        "schema=1\n" +
                        "job=" + SafeStateValue(job) + "\n" +
                        "operation=" + SafeStateValue(operation) + "\n" +
                        "state=" + SafeStateValue(state) + "\n" +
                        "completed=" + Math.Max(0, completed).ToString(CultureInfo.InvariantCulture) + "\n" +
                        "total=" + Math.Max(0, total).ToString(CultureInfo.InvariantCulture) + "\n" +
                        "resource=" + SafeStateValue(resource) + "\n" +
                        "stage=" + SafeStateValue(stage) + "\n" +
                        "cache=" + SafeStateValue(cacheStatus) + "\n" +
                        "cacheScope=" + SafeStateValue(string.IsNullOrEmpty(cacheScope) ? "default" : cacheScope) + "\n" +
                        "updatedUtc=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n";
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    if (bytes.Length > MaximumPublicationStateBytes)
                    { error = "FAR publication state exceeds the existing checkpoint reader bound"; return false; }

#if UNITY_EDITOR
                    Phase128PublicationMark(0,ref phase128);
#endif
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {

#if UNITY_EDITOR
                    Phase128PublicationMark(1,ref phase128);
#endif
                        file.Write(bytes, 0, bytes.Length);
#if UNITY_EDITOR
                    Phase128PublicationMark(2,ref phase128);
#endif
                        file.Flush(true);
#if UNITY_EDITOR
                    Phase128PublicationMark(3,ref phase128);
#endif
                    }

#if UNITY_EDITOR
                    Phase128PublicationMark(4,ref phase128);
#endif

#if UNITY_EDITOR
                    editorPhase128CanonicalStep?.Invoke(path,"before-install");
#endif
#if UNITY_EDITOR
                    if(editorPhase128BackupPublication)Phase128ReplaceByBackup(temporary,path,backup,out _);
                    else
#endif
                    {
                    if (!File.Exists(path))
                    {
                        File.Move(temporary, path);
                    }
                    else
                    {
                        try
                        {
                            File.Replace(temporary, path, null);
                        }
                        catch
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Move(path, backup);
                            try
                            {
                                File.Move(temporary, path);
                                File.Delete(backup);
                            }
                            catch
                            {
                                if (!File.Exists(path) && File.Exists(backup))
                                    File.Move(backup, path);
                                throw;
                            }
                        }
                    }
#if UNITY_EDITOR
                    editorPhase128CanonicalStep?.Invoke(path,"installed");
#endif
                    if (File.Exists(backup)) File.Delete(backup);
                    }
#if UNITY_EDITOR
                    Phase128PublicationMark(5,ref phase128);
#endif
                    return true;
                }
                catch (Exception exception)
                {
                    error = "resume-state write failed: " + exception.GetType().Name + ": " + exception.Message;
                    try { if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary)) File.Delete(temporary); } catch { }
                    return false;
                }
            
#if UNITY_EDITOR
                }
#endif
            }
            public static bool TryWriteFarPrepareAllCheckpointAtRoot(
                FarPrepareAllCheckpointState checkpoint, string root, out string error)
            {return TryPublishFarPrepareAllCheckpointAtRoot(checkpoint,root,out _,out error);}
            public static bool TryPublishFarPrepareAllCheckpointAtRoot(
                FarPrepareAllCheckpointState checkpoint,string root,out bool published,out string error)
            {
                published=false;
#if UNITY_EDITOR
                using(PortableRuntimeV2FarCostProbe.Enter(34,"WriterFarCheckpoint"))
                {
#endif

#if UNITY_EDITOR
                long phase128=Phase128PublicationStart();
#endif
                error = null;
                string temporary = null;
                try
                {
                    if (checkpoint == null)
                    {
                        error = "Prepare All FAR checkpoint is null.";
                        return false;
                    }

                    Directory.CreateDirectory(root);
                    string path = Path.Combine(root, "far-prepare-all-state.txt");
                    string backup = path + ".bak";
                    temporary = path + ".tmp";
                    if (File.Exists(temporary)) File.Delete(temporary);
                    string body =
                        "schema=2\n" +
                        "traversal=rmb-major\n" +
                        "activeSeconds=" + checkpoint.ActiveSeconds.ToString("R", CultureInfo.InvariantCulture) + "\n" +
                        "sourceEpoch=" + SafeStateValue(checkpoint.SourceEpoch) + "\n" +
                        "planHash=" + SafeStateValue(checkpoint.PlanHash) + "\n" +
                        "inventoryHash=" + SafeStateValue(checkpoint.InventoryHash) + "\n" +
                        "inventoryCount=" + checkpoint.InventoryCount.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchSize=" + checkpoint.BatchSize.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "conditionIndex=" + checkpoint.ConditionIndex.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchStart=" + checkpoint.BatchStart.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "batchOffset=" + checkpoint.BatchOffset.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "completed=" + checkpoint.Completed.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "succeeded=" + checkpoint.Succeeded.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "skipped=" + checkpoint.Skipped.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "failed=" + checkpoint.Failed.ToString(CultureInfo.InvariantCulture) + "\n" +
                        "state=" + SafeStateValue(checkpoint.State) + "\n" +
                        "updatedUtc=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + "\n";
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    if (bytes.Length > MaximumPublicationStateBytes)
                    { error = "FAR publication state exceeds the existing checkpoint reader bound"; return false; }

#if UNITY_EDITOR
                    Phase128PublicationMark(6,ref phase128);
#endif
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {

#if UNITY_EDITOR
                    Phase128PublicationMark(7,ref phase128);
#endif
                        file.Write(bytes, 0, bytes.Length);
#if UNITY_EDITOR
                    Phase128PublicationMark(8,ref phase128);
#endif
                        file.Flush(true);
#if UNITY_EDITOR
                    Phase128PublicationMark(9,ref phase128);
#endif
                    }

#if UNITY_EDITOR
                    Phase128PublicationMark(10,ref phase128);
#endif

#if UNITY_EDITOR
                    editorPhase128CanonicalStep?.Invoke(path,"before-install");
#endif
#if UNITY_EDITOR
                    if(editorPhase128BackupPublication)Phase128ReplaceByBackup(temporary,path,backup,out published);
                    else
#endif
                    {
                    if (!File.Exists(path))
                    {
                        File.Move(temporary, path);published=true;
#if UNITY_EDITOR
                            editorPhase128CanonicalStep?.Invoke(path,"installed");
#endif
                    }
                    else
                    {
                        try
                        {
                            File.Replace(temporary, path, null);published=true;
#if UNITY_EDITOR
                            editorPhase128CanonicalStep?.Invoke(path,"installed");
#endif
                        }
                        catch
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Move(path, backup);
                            try
                            {
                                File.Move(temporary, path);published=true;
#if UNITY_EDITOR
                            editorPhase128CanonicalStep?.Invoke(path,"installed");
#endif
                                File.Delete(backup);
                            }
                            catch
                            {
                                if (!File.Exists(path) && File.Exists(backup))
                                    File.Move(backup, path);
                                throw;
                            }
                        }
                    }
                    if (File.Exists(backup)) File.Delete(backup);
                    }
#if UNITY_EDITOR
                    Phase128PublicationMark(11,ref phase128);
#endif
                    return true;
                }
                catch (Exception exception)
                {
                    error = "Prepare All FAR resume checkpoint write failed: " +
                        exception.GetType().Name + ": " + exception.Message;
                    try { if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary)) File.Delete(temporary); } catch { }
                    return false;
                }
            
#if UNITY_EDITOR
                }
#endif
            }
        }
    }
}
#endif
