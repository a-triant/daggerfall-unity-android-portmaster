#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using DaggerfallWorkshop.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public static class PortableRuntimeV2Phase111SchedulerQualification
    {
        private static readonly Type Cooker = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private const BindingFlags S = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags I = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        private static readonly Queue<IEnumerator> pending = new Queue<IEnumerator>();
        private static PortableRuntimeV2RuntimeCookerPoc driver;
        private static GameObject host;
        private static string root;
        private static string singleBlock, sharedBeforeMigration;
        private static int pass;
        private static bool running, pauseRequested, resumeRequested;
        private static double pausedAt, heldTime, deadline;
        private static long simplifierAtMigration;
        private static readonly Type Cache = Cooker.GetNestedType("PocCache", BindingFlags.NonPublic);
        public static string Status { get; private set; }
        private static object Get(string name) => Cooker.GetField(name, I).GetValue(driver);
        private static void Set(string name, object value) => Cooker.GetField(name, I).SetValue(driver, value);
        private static string Exchange(string path) => (string)Cache.GetMethod("ExchangeEditorRootForContractTesting", S).Invoke(null, new object[] { path });

        public static string Start(string outputRoot, string noRendererBlock = null)
        {
            if (running || !EditorApplication.isPlaying || EditorApplication.isCompiling ||
                !DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated || GameManager.Instance.PlayerEntity == null)
                throw new InvalidOperationException("Requires clean qualified gameplay and idle driver");
            root = Path.GetFullPath(outputRoot);
            singleBlock = noRendererBlock;
            string allowed = Path.GetFullPath("reports/Phase111") + Path.DirectorySeparatorChar;
            if (!root.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) || Directory.Exists(root))
                throw new InvalidOperationException("Use a fresh reports/Phase111 subdirectory");
            Directory.CreateDirectory(root);
            host = new GameObject("Phase111 isolated scheduler driver");
            host.SetActive(false);
            driver = host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            pass = 0; pauseRequested = resumeRequested = false;
            pausedAt = heldTime = 0;
            deadline = EditorApplication.timeSinceStartup + 600;
            running = true;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Reload;
            return Status = "Starting actual RMB-major scheduler in isolated cache";
        }

        private static void Check(string name, bool passed, string detail)
        {
            File.AppendAllText(Path.Combine(root, "checks.tsv"), name + "\t" + passed + "\t" + detail + "\n");
            if (!passed) throw new InvalidDataException(name + ": " + detail);
        }

        private static void BeginPass()
        {
            if (singleBlock != null)
            {
                Check("start-no-renderer", false, "single-block FAR start was removed with the isolated rebuild");
                return;
            }
            if (pass == 4)
            {
                string checkpoint = Path.Combine(root, "cache/far-prepare-all-state.txt");
                var lines = File.ReadAllLines(checkpoint);
                for (int i = 0; i < lines.Length; i++)
                    if (lines[i].StartsWith("sourceEpoch=", StringComparison.Ordinal)) lines[i] = "sourceEpoch=" + new string('0', 64);
                File.WriteAllLines(checkpoint, lines);
                sharedBeforeMigration = PortableRuntimeV2FarRealDataQualification.Fingerprint(Path.Combine(root, "cache/far-shared-v1"));
                simplifierAtMigration = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
            }
            if (pass == 1)
            {
                sharedBeforeMigration = PortableRuntimeV2FarRealDataQualification.Fingerprint(Path.Combine(root, "cache/far-shared-v1"));
                // Eight mappings are durable beyond this valid stale legacy
                // aggregate cursor. Its unknown skipped identity is not trusted.
                string plan = Convert.ToString(Get("farPrepareAllPlanHash"));
                string inventory = Convert.ToString(Get("farPrepareAllInventoryHash"));
                int count = (int)Get("farPrepareAllInventoryCount");
                File.WriteAllText(Path.Combine(root, "cache/far-prepare-all-state.txt"),
                    "schema=1\nplanHash=" + plan + "\ninventoryHash=" + inventory + "\ninventoryCount=" + count +
                    "\nbatchSize=16\nconditionIndex=0\nbatchStart=0\nbatchOffset=0\ncompleted=0\nsucceeded=0\nskipped=0\nfailed=0\nstate=running\n");
                simplifierAtMigration = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
            }
            Check("start-pass-" + pass, PortableRuntimeV2RuntimeCookerPoc.TryStartFarPrepareAll(out string error), error ?? "started");
        }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup > deadline)
            { Finish("INVALID: Editor/session changed or timeout"); return; }
            object previousOwner = Cooker.GetField("owner", S).GetValue(null);
            string previousRoot = Exchange(Path.Combine(root, "cache"));
            Cooker.GetField("owner", S).SetValue(null, driver);
            Cooker.GetField("editorJobScheduler", S).SetValue(null, new Action<IEnumerator>(job => pending.Enqueue(job)));
            try
            {
                if (!(bool)Get("busy") && pending.Count == 0 && stack.Count == 0)
                {
                    if (singleBlock != null && pass > 0) { Finish("COMPLETE: no-renderer outcome is skipped, never failed or published"); return; }
                    if (pass >= 0 && pass <= 4) BeginPass();
                    else { Finish("COMPLETE: pause, cancel, legacy reconciliation, inside/between-RMB resume"); return; }
                }
                var status = PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                Status = "pass=" + pass + " complete=" + status.Completed + " rmb=" + status.CompletedRmbs +
                    " conditions=" + status.CurrentRmbConditions + " stage=" + status.CurrentStage;
                if (singleBlock == null && pass == 0 && !pauseRequested && status.Completed >= 2)
                { PortableRuntimeV2RuntimeCookerPoc.RequestPause(); pauseRequested = true; }
                if (pass == 0 && pauseRequested && status.IsPaused && !resumeRequested)
                {
                    if (pausedAt == 0) { pausedAt = EditorApplication.timeSinceStartup; heldTime = status.ElapsedSeconds; }
                    if (EditorApplication.timeSinceStartup - pausedAt > 0.7)
                    {
                        Check("acknowledged-pause-freezes-active-timer", Math.Abs(status.ElapsedSeconds - heldTime) < 0.005, "held=" + heldTime + " now=" + status.ElapsedSeconds);
                        PortableRuntimeV2RuntimeCookerPoc.Resume(); resumeRequested = true;
                    }
                }
                int stopAt = singleBlock != null ? 1 : pass == 0 || pass == 1 || pass == 4 ? 8 : pass == 2 ? 60 : 61;
                if (status.Completed >= stopAt && !status.CancelRequested) PortableRuntimeV2RuntimeCookerPoc.RequestCancel();
                if (stack.Count == 0 && pending.Count > 0) stack.Push(pending.Dequeue());
                Stopwatch slice = Stopwatch.StartNew();
                for (int n = 0; n < 4096 && slice.ElapsedMilliseconds < 8 && stack.Count > 0; n++)
                {
                    IEnumerator frame = stack.Peek();
                    if (!frame.MoveNext()) { (frame as IDisposable)?.Dispose(); stack.Pop(); continue; }
                    if (PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().Completed >= stopAt &&
                        !PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().CancelRequested)
                        PortableRuntimeV2RuntimeCookerPoc.RequestCancel();
                    if (frame.Current is IEnumerator nested) stack.Push(nested); else break;
                }
                if (!(bool)Get("busy") && stack.Count == 0 && pending.Count == 0)
                {
                    var done = PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
                    if (singleBlock != null)
                    {
                        Check("no-renderer-exact-skip", done.Completed == 1 && done.Skipped == 1 && done.Succeeded == 0 && done.Failed == 0,
                            "block=" + singleBlock + " completed=" + done.Completed + " skipped=" + done.Skipped + " failed=" + done.Failed);
                        Check("no-renderer-no-payload", !Directory.Exists(Path.Combine(root, "cache/far-shared-v1")), "no shared payload published");
                        pass++; return;
                    }
                    Check("exact-outcomes-pass-" + pass, done.Completed == stopAt && done.Failed == 0, JsonUtility.ToJson(done));
                    Check("rmb-progress-pass-" + pass, done.CompletedRmbs == stopAt / 60 && done.CurrentRmbConditions == stopAt % 60, "fully completed RMBs only");
                    if (pass == 1)
                    {
                        Check("legacy-preserved", File.Exists(Path.Combine(root, "cache/far-prepare-all-state.txt.condition-major-v1")), "legacy cursor archived");
                        Check("eight-mappings-beyond-legacy-cursor-reused", PortableRuntimeV2FarMeshSimplifier.ExecutionCount == simplifierAtMigration, "no simplifier executions");
                        Check("legacy-reconciliation-idempotent", sharedBeforeMigration == PortableRuntimeV2FarRealDataQualification.Fingerprint(Path.Combine(root, "cache/far-shared-v1")), "pack/index bytes and timestamps unchanged");
                    }
                    if (pass == 4)
                    {
                        Check("changed-source-epoch-retained", Directory.GetFiles(Path.Combine(root, "cache"), "far-prepare-all-state.txt.previous-source-*").Length > 0, "old cursor retained");
                        Check("changed-source-reconciliation-idempotent", sharedBeforeMigration == PortableRuntimeV2FarRealDataQualification.Fingerprint(Path.Combine(root, "cache/far-shared-v1")) &&
                            PortableRuntimeV2FarMeshSimplifier.ExecutionCount == simplifierAtMigration, "exact compatible mappings reused after source-epoch mismatch");
                    }
                    File.Copy(Path.Combine(root, "cache/far-prepare-all-state.txt"), Path.Combine(root, "pass-" + pass + "-checkpoint.txt"));
                    File.Copy(Path.Combine(root, "cache/latest-summary.txt"), Path.Combine(root, "pass-" + pass + "-summary.txt"));
                    pass++;
                }
            }
            catch (Exception exception) { Finish("FAILED: " + exception); }
            finally
            {
                Cooker.GetField("editorJobScheduler", S).SetValue(null, null);
                Cooker.GetField("owner", S).SetValue(null, previousOwner);
                Exchange(previousRoot);
            }
        }

        private static void Reload() { if (running) Finish("INVALID: domain reload"); }
        private static void Finish(string message)
        {
            running = false;
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= Reload;
            Set("cancelRequested", true);
            while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose();
            pending.Clear();
            if (host != null) Object.Destroy(host);
            File.WriteAllText(Path.Combine(root, "status.txt"), message);
            Status = message;
        }
    }
}
#endif
