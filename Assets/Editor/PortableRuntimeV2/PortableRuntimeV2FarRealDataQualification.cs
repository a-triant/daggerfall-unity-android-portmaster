#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    // Development-only real-data driver. Calls the production coroutine, codec,
    // validator and legacy writer; it does not install renderers or alter saves.
    public static partial class PortableRuntimeV2FarRealDataQualification
    {
        private static readonly Type Cooker = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type Cache = Cooker.GetNestedType("PocCache", BindingFlags.NonPublic);
        private static readonly string[] DefaultNames = {
            "RESIAL00", "CUSTAA05", "BOOKAL02", "GRVEAL27", "ALCHAL01", "CASTAA05",
            "CLOTAS00", "DUNGAA01", "SHRIAA00", "WALLAA03", "WALLAA04", "FILLAA08"
        };
        private static readonly Stack<IEnumerator> Frames = new Stack<IEnumerator>();
        private static GameObject driverObject, block;
        private static PortableRuntimeV2RuntimeCookerPoc driver;
        private static string root, previousRoot, stepCacheRoot;
        private static bool cancelOnSimplifier;
        private static long cancelBaseline;
        private static double deadline;
        private static bool running;
        private static int completed;
        private static bool phase111Preparation;
        public static string Status { get; private set; }
        public static string Root { get { return root; } }

        public static string Start(string outputRoot, string[] names = null, bool useRmbPreparation = false)
        {
            if (running || !EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Requires idle, healthy Play session and no active qualification.");
            if (!DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated)
                throw new InvalidOperationException("Validated Arena2 reader required.");
            root = Path.GetFullPath(outputRoot);
            phase111Preparation = useRmbPreparation;
            string allowed = Path.GetFullPath(Path.Combine(Application.dataPath, "../reports/FarSharedQualification_20261027")) + Path.DirectorySeparatorChar;
            if (!root.StartsWith(allowed, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Qualification output must be inside its dedicated report directory.");
            Directory.CreateDirectory(root);
            stepCacheRoot = Path.Combine(root, "cache");
            if (File.Exists(Path.Combine(root, "matrix.tsv")))
                throw new InvalidOperationException("Use a fresh output directory; existing evidence is immutable.");
            File.WriteAllText(Path.Combine(root, "matrix.tsv"),
                "rmb\tclimate\tseason\twindow\taccepted\tgeometryIdentity\tinputGeometry\tinputColors\tcandidateGeometry\tcandidateColors\tsimplifierExecutions\tprepareMs\tgeometryGenerated\tgeometryReused\tcolorsGenerated\tcolorsReused\tpackedBytes\tlegacyBytes\tvertices\ttriangles\tmanagedBytes\tdetail\n");
            File.WriteAllText(Path.Combine(root, "checks.tsv"), "check\tpassed\tdetail\n");
            driverObject = new GameObject("FAR qualification driver");
            driverObject.SetActive(false);
            driverObject.hideFlags = HideFlags.HideAndDontSave;
            driver = driverObject.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            completed = 0;
            deadline = EditorApplication.timeSinceStartup + 5400;
            running = true;
            Frames.Push(Run(names ?? DefaultNames));
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            return Status = "Started isolated production FAR preparation: " + root;
        }

        public static void Stop()
        {
            if (!running) return;
            Cooker.GetField("cancelRequested", Instance).SetValue(driver, true);
            Status = "Cancellation requested; waiting for production worker checkpoint";
        }

        private static object Call(string name, params object[] args)
        {
            return Cooker.GetMethod(name, Static).Invoke(null, args);
        }
        private static object Field(object value, string name) { return value.GetType().GetField(name, Instance).GetValue(value); }
        private static object New(string name)
        {
            object value = Activator.CreateInstance(Cooker.GetNestedType(name, BindingFlags.NonPublic), true);
            if (name == "RunMetrics") value.GetType().GetField("Detail").SetValue(value, string.Empty);
            return value;
        }
        private static string Exchange(string value) { return (string)Cache.GetMethod("ExchangeEditorRootForContractTesting", Static).Invoke(null, new object[] { value }); }
        private static string Clean(object value) { return Convert.ToString(value, CultureInfo.InvariantCulture).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
        private static string Row(params object[] values) { return string.Join("\t", Array.ConvertAll(values, Clean)) + "\n"; }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup > deadline)
            {
                Finish("INVALID: session changed, compilation or 90 minute timeout");
                return;
            }
            previousRoot = Exchange(stepCacheRoot);
            try
            {
                if (cancelOnSimplifier && PortableRuntimeV2FarMeshSimplifier.ExecutionCount > cancelBaseline)
                {
                    Cooker.GetField("cancelRequested", Instance).SetValue(driver, true);
                    cancelOnSimplifier = false;
                }
                // A small number of coroutine steps keeps the Editor responsive.
                Stopwatch slice = Stopwatch.StartNew();
                for (int i = 0; i < 12 && slice.ElapsedMilliseconds < 8 && Frames.Count > 0; i++)
                {
                    IEnumerator current = Frames.Peek();
                    if (!current.MoveNext()) { (current as IDisposable)?.Dispose(); Frames.Pop(); continue; }
                    if (current.Current is IEnumerator nested) Frames.Push(nested);
                    else break;
                }
                if (Frames.Count == 0) Finish("COMPLETE; logical rows=" + completed);
            }
            catch (Exception exception)
            {
                Finish("FAILED: " + exception);
            }
            finally { Exchange(previousRoot); }
        }

        private static void Finish(string message)
        {
            running = false;
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            while (Frames.Count > 0) (Frames.Pop() as IDisposable)?.Dispose();
            if (block != null) Object.Destroy(block);
            if (driverObject != null) Object.Destroy(driverObject);
            File.WriteAllText(Path.Combine(root, "status.txt"), message + "\n" + DateTime.UtcNow.ToString("O"));
            Status = message;
        }

        private static void Check(string name, bool passed, string detail)
        {
            File.AppendAllText(Path.Combine(root, "checks.tsv"), Row(name, passed, detail));
            if (!passed) throw new InvalidDataException(name + ": " + detail);
        }

        private sealed class Input : IDisposable
        {
            public Mesh Source, Proxy;
            public Material[] Materials;
            public int[] Keys;
            public string Name;
            public bool ArchiveCap;
            public ulong WindowMask, Hash;
            public int Archives;
            public object Context;
            public DaggerfallMesh DaggerfallMesh;
            public PortableRuntimeV2StockCombinedModelsTierTarget Target;
            public void Dispose() { if (Proxy != null) Object.Destroy(Proxy); }
        }

        private static Input Capture(Transform combined, int climate, int season, int window)
        {
            Input input = new Input();
            input.DaggerfallMesh = combined.GetComponent<DaggerfallMesh>();
            input.DaggerfallMesh.SetClimate((ClimateBases)climate, (ClimateSeason)season, (WindowStyle)window);
            input.Target = combined.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            if (input.Target == null) input.Target = combined.gameObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            object[] sourceArgs = { null, null, null, null, false, 0UL, null };
            if (!(bool)input.Target.GetType().GetMethod("TryGetDeviceCacheFarSource", Instance).Invoke(input.Target, sourceArgs))
                throw new InvalidDataException("Production source eligibility: " + sourceArgs[6]);
            input.Source = (Mesh)sourceArgs[0];
            input.Materials = (Material[])sourceArgs[1];
            input.Keys = (int[])sourceArgs[2];
            input.Name = (string)sourceArgs[3];
            input.ArchiveCap = (bool)sourceArgs[4];
            input.WindowMask = (ulong)sourceArgs[5];
            input.Archives = (int)Call("CountClimateResolvedArchives", input.Keys, input.DaggerfallMesh);
            object[] colorArgs = { input.Materials, input.Keys, input.DaggerfallMesh, input.WindowMask, null, 0, null };
            if (!(bool)Call("TryGetSequentialMaterialColors", colorArgs))
                throw new InvalidDataException("Production color source: " + colorArgs[6]);
            var built = PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(input.Source, (Color32[])colorArgs[4], PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
            if (!built.Succeeded || built.Mesh == null) throw new InvalidDataException("Production proxy: " + built.FailureDetail);
            input.Proxy = built.Mesh;
            input.Hash = (ulong)Call("ComputeMeshHash", input.Proxy);
            float[] ratios = (float[])Cooker.GetField(input.Archives > 8 ? "ComplexFarTargetTriangleRatios" : "OrdinaryFarTargetTriangleRatios", Static).GetValue(null);
            object[] contextArgs = { input.Name, input.Source, input.Materials, input.Keys, input.Archives, input.ArchiveCap,
                input.WindowMask, input.DaggerfallMesh, input.Proxy, ratios, input.Hash, null, null };
            if (!(bool)Call("TryCreateFarSharedContext", contextArgs)) throw new InvalidDataException("Context: " + contextArgs[12]);
            input.Context = contextArgs[11];
            return input;
        }

        private static IEnumerator Process(Input input, PortableRuntimeV2RuntimeCookerPoc.JobOperation operation, object metrics, object result)
        {
            object[] args = { input.Target, input.DaggerfallMesh, input.Source, input.Materials, input.Keys,
                input.Name, input.Archives, input.ArchiveCap, input.WindowMask, null, operation, null, metrics, result };
            return (IEnumerator)Cooker.GetMethod("ProcessFarTargetRoutine", Instance).Invoke(driver, args);
        }

        private static object Readback(Input input, out Mesh candidate, out PortableRuntimeV2FarSharedGeometryPayload geometry)
        {
            string pack = Path.Combine(stepCacheRoot, "far-shared-v1");
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(pack);
            object[] args = { input.Context, input.Proxy, false, null, null, null, null, false, null };
            Check("cold-reader-" + input.Name, (bool)Call("TryReadFarSharedCandidate", args) && (bool)args[7], Clean(args[8]));
            candidate = (Mesh)args[4];
            geometry = (PortableRuntimeV2FarSharedGeometryPayload)args[5];
            Check("condition-colors-" + input.Name,
                PortableRuntimeV2FarSharedResourceCodec.TryRecolor(geometry, input.Proxy.colors32, out Color32[] expected, out string error) &&
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(expected) == PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(candidate.colors32), error ?? "Exact Color32 lineage matched");
            return args[3];
        }

        private static IEnumerator Run(string[] names)
        {
            foreach (string name in names)
            {
                object prepared = null;
                if (phase111Preparation)
                {
                    prepared = New("FarPreparationContext");
                    Cooker.GetField("farPreparation", Instance).SetValue(driver, prepared);
                }
                if (!RMBLayout.GetBlockData(name + ".RMB", out DFBlock data))
                    throw new InvalidDataException("Missing requested RMB " + name);
                block = RMBLayout.CreateBaseGameObject(ref data, 0, 0);
                block.SetActive(false);
                Transform combined = block.transform.Find("Models/CombinedModels");
                var rejected = new Dictionary<string, string>(StringComparer.Ordinal);
                bool anyAccepted = false;
                int firstAccepted = 0;
                for (int climate = 0; climate < 4; climate++)
                for (int season = 0; season < 3; season++)
                for (int window = 0; window < 5; window++)
                {
                    Status = name + " " + climate + "/" + season + "/" + window + "; completed=" + completed;
                    File.WriteAllText(Path.Combine(root, "progress.txt"), Status + "\n" + DateTime.UtcNow.ToString("O"));
                    if (combined == null)
                    {
                        File.AppendAllText(Path.Combine(root, "matrix.tsv"), Row(name, climate, season, window, false, "", "", "", "", "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, GC.GetTotalMemory(false), "No CombinedModels; stock fallback"));
                        completed++;
                        continue;
                    }
                    Input captured = null;
                    string captureError = null;
                    try { captured = Capture(combined, climate, season, window); }
                    catch (InvalidDataException exception) { captureError = exception.Message; }
                    if (captured == null)
                    {
                        File.AppendAllText(Path.Combine(root, "matrix.tsv"), Row(name, climate, season, window, false, "", "", "", "", "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, GC.GetTotalMemory(false), captureError));
                        completed++;
                        yield return null;
                        continue;
                    }
                    using (Input input = captured)
                    {
                        string identity = (string)Field(input.Context, "GeometryIdentity");
                        object metrics = New("RunMetrics");
                        object result = New("FarTargetResult");
                        long before = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                        Stopwatch watch = Stopwatch.StartNew();
                        if (!rejected.TryGetValue(identity, out string reason))
                            yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, metrics, result);
                        watch.Stop();
                        File.AppendAllText(Path.Combine(root, "stages.tsv"), name + "\t" + climate + "/" + season + "/" + window + "\t" +
                            string.Join(" | ", (List<string>)Field(metrics, "StageDetails")) + "\n");
                        bool accepted = (bool)Field(result, "Succeeded");
                        string detail = reason ?? Clean(Field(result, "Detail"));
                        long oldBytes = 0;
                        string candidateGeometry = "", candidateColors = "";
                        int vertices = 0, triangles = 0;
                        if (accepted)
                        {
                            if (!anyAccepted) firstAccepted = (climate * 3 + season) * 5 + window;
                            anyAccepted = true;
                            object record = Readback(input, out Mesh candidate, out var geometry);
                            try
                            {
                                vertices = candidate.vertexCount;
                                triangles = (int)candidate.GetIndexCount(0) / 3;
                                candidateGeometry = geometry.CandidateGeometryFingerprint;
                                candidateColors = PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(candidate.colors32);
                                // Exact old-format serialization of this same candidate, including its normal envelope.
                                byte[] bytes = (byte[])Call("SerializeFarRecord", record);
                                string prior = Exchange(Path.Combine(root, "legacy-reference"));
                                try
                                {
                                    object[] write = { "far", name + "_" + climate + "_" + season + "_" + window, input.Hash, bytes, null };
                                    Check("legacy-reference-write", (bool)Cache.GetMethod("TryWrite", Static).Invoke(null, write), Clean(write[4]));
                                }
                                finally { Exchange(prior); }
                                oldBytes = bytes.Length;
                            }
                            finally { Object.Destroy(candidate); }
                        }
                        else if (reason == null) rejected[identity] = detail;
                        File.AppendAllText(Path.Combine(root, "matrix.tsv"), Row(name, climate, season, window, accepted,
                            identity, Field(input.Context, "InputGeometryFingerprint"), Field(input.Context, "InputColorFingerprint"), candidateGeometry, candidateColors,
                            PortableRuntimeV2FarMeshSimplifier.ExecutionCount - before, watch.Elapsed.TotalMilliseconds,
                            Field(metrics, "FarGeometryPayloadsGenerated"), Field(metrics, "FarGeometryPayloadsReused"),
                            Field(metrics, "FarColorPayloadsGenerated"), Field(metrics, "FarColorPayloadsReused"), Field(metrics, "FarPackedBytes"),
                            oldBytes, vertices, triangles, GC.GetTotalMemory(false), reason == null ? detail : "Prepare skipped: same rejected geometry/policy; " + reason));
                        completed++;
                    }
                    yield return null;
                }
                if (anyAccepted)
                {
                    using (Input input = Capture(combined, firstAccepted / 15, (firstAccepted / 5) % 3, firstAccepted % 5))
                    {
                        foreach (var operation in new[] { PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare,
                            PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Reload })
                        {
                            string beforeFiles = Fingerprint(Path.Combine(root, "cache"));
                            long before = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                            object metrics = New("RunMetrics"), result = New("FarTargetResult");
                            var watch = Stopwatch.StartNew();
                            yield return Process(input, operation, metrics, result);
                            watch.Stop();
                            Check(operation + "-read-only-" + name, (bool)Field(result, "Succeeded") && beforeFiles == Fingerprint(Path.Combine(root, "cache")) &&
                                before == PortableRuntimeV2FarMeshSimplifier.ExecutionCount, "ms=" + watch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture) + "; " + Field(result, "Detail"));
                        }
                    }
                }
                Object.Destroy(block);
                block = null;
                if (prepared != null)
                {
                    File.AppendAllText(Path.Combine(root, "preparation.tsv"), Row(name,
                        Field(prepared, "ProxyBuilds"), Field(prepared, "SilhouetteChecks"), Field(prepared, "WarmGeometryHits"),
                        Field(Field(prepared, "TextureAverages"), "Decodes"), Field(Field(prepared, "TextureAverages"), "Hits")));
                    ((IDisposable)prepared).Dispose();
                    Cooker.GetField("farPreparation", Instance).SetValue(driver, null);
                }
                yield return null;
            }
            PortableRuntimeV2FarPackStore.TryGetStatistics(Path.Combine(root, "cache/far-shared-v1"), out var stats, out string statsError);
            File.WriteAllText(Path.Combine(root, "statistics.json"), JsonUtility.ToJson(stats, true) + "\n" + statsError);
        }

        public static string Fingerprint(string path)
        {
            if (!Directory.Exists(path)) return "missing";
            string[] files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            var text = new System.Text.StringBuilder();
            using (var sha = SHA256.Create())
                foreach (string file in files)
                    text.Append(file.Substring(path.Length)).Append('|').Append(File.GetLastWriteTimeUtc(file).Ticks).Append('|')
                        .Append(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file)))).Append('\n');
            return text.ToString();
        }
    }
}
#endif
