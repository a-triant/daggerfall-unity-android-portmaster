#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public static partial class PortableRuntimeV2FarRealDataQualification
    {
        public static string StartPersistenceProofs(string outputRoot, string matrixRoot)
        {
            Start(outputRoot, new string[0]);
            Frames.Clear();
            Frames.Push(PersistenceProofs(Path.GetFullPath(matrixRoot)));
            return Status = "Independent fresh cooks and real-payload fault injection started";
        }

        public static string StartSafetyProofs(string outputRoot, string matrixRoot)
        {
            Start(outputRoot, new string[0]);
            Frames.Clear();
            Frames.Push(PersistenceProofs(Path.GetFullPath(matrixRoot), false));
            return Status = "Real-payload safety, policy and cancellation checks started";
        }

        private static void SwitchCache(string path)
        {
            stepCacheRoot = Path.GetFullPath(path);
            Exchange(stepCacheRoot);
        }

        private static Transform MakeBlock(string name)
        {
            if (block != null) Object.Destroy(block);
            if (!Utility.RMBLayout.GetBlockData(name + ".RMB", out DaggerfallConnect.DFBlock data))
                throw new InvalidDataException("Source RMB missing: " + name);
            block = Utility.RMBLayout.CreateBaseGameObject(ref data, 0, 0);
            block.SetActive(false);
            return block.transform.Find("Models/CombinedModels");
        }

        private static void CopyPack(string matrixRoot, string destination)
        {
            string from = Path.Combine(matrixRoot, "cache/far-shared-v1");
            string to = Path.Combine(destination, "far-shared-v1");
            Directory.CreateDirectory(to);
            foreach (string path in Directory.GetFiles(from)) File.Copy(path, Path.Combine(to, Path.GetFileName(path)), false);
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(to);
        }

        private static PortableRuntimeV2FarPackStore.ConditionMapping Mapping(Input input)
        {
            bool found = PortableRuntimeV2FarPackStore.TryReadMapping(Path.Combine(stepCacheRoot, "far-shared-v1"),
                (string)Field(input.Context, "MappingId"), (string)Field(input.Context, "SourceFingerprint"),
                (string)Field(input.Context, "PolicyFingerprint"), (string)Field(input.Context, "InputColorFingerprint"),
                (int)Field(input.Context, "Climate"), (int)Field(input.Context, "Season"), (int)Field(input.Context, "WindowStyle"),
                input.Hash, out var mapping, out string error);
            Check("exact-mapping", found, error ?? "exact source/condition match");
            return mapping;
        }

        private static bool RuntimeAcquire(Input input, out string detail)
        {
            object[] args = { input.Target, null, null };
            long before = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
            bool accepted = (bool)Call("TryCreateDeviceCacheFarCandidate", args);
            Mesh candidate = args[1] as Mesh;
            if (candidate != null) Object.Destroy(candidate);
            detail = Clean(args[2]);
            Check("runtime-acquisition-never-simplifies", before == PortableRuntimeV2FarMeshSimplifier.ExecutionCount, detail);
            Check("stock-still-visible", input.Target.GetComponent<MeshRenderer>().enabled, "No replacement renderer was installed by acquisition");
            foreach (Collider collider in block.GetComponentsInChildren<Collider>(true))
                Check("collision-retained", collider.enabled, collider.name);
            return accepted;
        }

        private static void CorruptPayload(string cacheRoot, string id)
        {
            string path = Path.Combine(cacheRoot, "far-shared-v1");
            bool changed = false;
            foreach (string file in Directory.GetFiles(path, "*.pak"))
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                using (var reader = new BinaryReader(stream))
                {
                    while (stream.Length - stream.Position >= 52)
                    {
                        long position = stream.Position;
                        byte[] header = reader.ReadBytes(52);
                        int stored = BitConverter.ToInt32(header, 12);
                        string key = BitConverter.ToString(header, 16, 32).Replace("-", "");
                        if (key == id)
                        {
                            byte value = reader.ReadByte();
                            stream.Position--;
                            stream.WriteByte((byte)(value ^ 0x40));
                            stream.Flush(true);
                            changed = true;
                            break;
                        }
                        stream.Position = position + 52 + stored;
                    }
                }
                if (changed) break;
            }
            Check("fault-injection-target-found", changed, id);
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(path);
        }

        private static void Persist(Input input, PortableRuntimeV2FarSharedGeometryPayload geometry, Mesh candidate)
        {
            object[] args = { input.Context, geometry, candidate, false, false, 0L, null };
            Check("publish-real-payload", (bool)Call("TryPersistFarSharedCandidate", args), Clean(args[6]));
        }

        private static IEnumerator PersistenceProofs(string matrixRoot, bool includeFresh = true)
        {
            // Independently rebuild stock source and search from a second color
            // condition, rather than assuming a shared lineage equals a fresh cook.
            foreach (string name in includeFresh ? DefaultNames : new string[0])
            {
                Status = "Independent fresh-cook equivalence: " + name;
                using (Input input = Capture(MakeBlock(name), 3, 1, 2))
                {
                    SwitchCache(Path.Combine(matrixRoot, "cache"));
                    Readback(input, out Mesh baseline, out var original);
                    string expectedColors = PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(baseline.colors32);
                    Object.Destroy(baseline);
                    SwitchCache(Path.Combine(root, "fresh-" + name));
                    object metrics = New("RunMetrics"), result = New("FarTargetResult");
                    long before = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                    var watch = Stopwatch.StartNew();
                    yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, metrics, result);
                    watch.Stop();
                    Check("fresh-prepare-" + name, (bool)Field(result, "Succeeded"), Clean(Field(result, "Detail")));
                    Readback(input, out Mesh fresh, out var rebuilt);
                    try
                    {
                        Check("fresh-geometry-and-color-equivalence-" + name,
                            original.CandidateGeometryFingerprint == rebuilt.CandidateGeometryFingerprint &&
                            expectedColors == PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(fresh.colors32),
                            "Independent Swamp/Winter/Night vs matrix reuse; ms=" + watch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture) +
                            "; simplifierExecutions=" + (PortableRuntimeV2FarMeshSimplifier.ExecutionCount - before));
                    }
                    finally { Object.Destroy(fresh); }
                }
                completed++;
            }

            using (Input input = Capture(MakeBlock("RESIAL00"), 0, 0, 0))
            {
                SwitchCache(Path.Combine(matrixRoot, "cache"));
                var mapping = Mapping(input);
                Readback(input, out Mesh baseline, out var geometry);
                try
                {
                    // An exact source change must not reuse a runtime mapping,
                    // even when a separate invariant geometry identity exists.
                    FieldInfo sourceField = input.Context.GetType().GetField("SourceFingerprint");
                    object originalSource = sourceField.GetValue(input.Context);
                    sourceField.SetValue(input.Context, PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(new byte[] { 1, 7, 9 }));
                    object[] staleRead = { input.Context, input.Proxy, false, null, null, null, null, false, null };
                    Check("different-source-rejects-runtime-mapping", !(bool)Call("TryReadFarSharedCandidate", staleRead), Clean(staleRead[8]));
                    sourceField.SetValue(input.Context, originalSource);

                    // Store an intentionally old policy identity with real
                    // geometry, then prepare the current policy alongside it.
                    SwitchCache(Path.Combine(root, "stale-policy"));
                    string oldIdentity = geometry.GeometryIdentity, oldPolicy = geometry.PolicyFingerprint;
                    object originalContext = input.Context;
                    object older = New("FarSharedContext");
                    foreach (FieldInfo field in older.GetType().GetFields()) field.SetValue(older, field.GetValue(originalContext));
                    string staleIdentity = PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(new byte[] { 9, 4, 1 });
                    string stalePolicy = PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(new byte[] { 9, 4, 2 });
                    older.GetType().GetField("GeometryIdentity").SetValue(older, staleIdentity);
                    older.GetType().GetField("PolicyFingerprint").SetValue(older, stalePolicy);
                    older.GetType().GetField("MappingId").SetValue(older, PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(new byte[] { 9, 4, 3 }));
                    geometry.GeometryIdentity = staleIdentity;
                    geometry.PolicyFingerprint = stalePolicy;
                    input.Context = older;
                    try { Persist(input, geometry, baseline); }
                    finally { input.Context = originalContext; geometry.GeometryIdentity = oldIdentity; geometry.PolicyFingerprint = oldPolicy; }
                    string priorPolicyFiles = Fingerprint(stepCacheRoot);
                    Check("different-policy-runtime-fallback", !RuntimeAcquire(input, out string policyDetail), policyDetail);
                    Check("different-policy-runtime-read-only", priorPolicyFiles == Fingerprint(stepCacheRoot), "Runtime did not generate or migrate the stale record");
                    long policyBefore = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                    object policyResult = New("FarTargetResult");
                    yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, New("RunMetrics"), policyResult);
                    Check("explicit-prepare-regenerates-current-policy", (bool)Field(policyResult, "Succeeded") && PortableRuntimeV2FarMeshSimplifier.ExecutionCount > policyBefore,
                        Clean(Field(policyResult, "Detail")));
                    Check("previous-policy-reference-retained", PortableRuntimeV2FarPackStore.TryReadGeometryReference(Path.Combine(stepCacheRoot, "far-shared-v1"),
                        staleIdentity, geometry.GeometrySourceFingerprint, stalePolicy, out string retained, out string staleError), staleError ?? retained);
                    Check("current-policy-runtime-acquisition", RuntimeAcquire(input, out string currentDetail), currentDetail);

                    foreach (string mode in new[] { "missing", "geometry", "colors", "index" })
                    {
                        Status = "Fault injection: " + mode;
                        string target = Path.Combine(root, "fault-" + mode);
                        if (mode != "missing") CopyPack(matrixRoot, target);
                        SwitchCache(target);
                        if (mode == "geometry" || mode == "colors")
                            CorruptPayload(target, mode == "geometry" ? mapping.GeometryPayloadId : mapping.ColorPayloadId);
                        if (mode == "index")
                        {
                            string index = Path.Combine(target, "far-shared-v1/index-00.idx");
                            byte[] bytes = File.ReadAllBytes(index);
                            bytes[8] ^= 0x40; // First geometry payload's index CRC fails.
                            File.WriteAllBytes(index, bytes);
                            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(Path.GetDirectoryName(index));
                        }
                        string before = Fingerprint(target);
                        Check("runtime-fallback-" + mode, !RuntimeAcquire(input, out string detail), detail);
                        Check("fault-read-only-" + mode, before == Fingerprint(target), "No repair, purge, or generation during runtime acquisition");
                        if (mode != "missing")
                        {
                            // The last geometry is unrelated to the corrupted RESIAL00 resources.
                            var other = FindUnrelatedGeometry(target, mapping.GeometryPayloadId);
                            Check("unrelated-payload-survives-" + mode,
                                PortableRuntimeV2FarPackStore.TryReadPayload(Path.Combine(target, "far-shared-v1"), other, 1,
                                    out byte[] ignored, out bool hit, out string error) && hit, error);
                        }
                        if (mode == "geometry" || mode == "colors")
                        {
                            object repairResult = New("FarTargetResult");
                            long repairBefore = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                            yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, New("RunMetrics"), repairResult);
                            Check("explicit-prepare-repairs-" + mode, (bool)Field(repairResult, "Succeeded"), Clean(Field(repairResult, "Detail")));
                            Check("repair-runtime-acquisition-" + mode, RuntimeAcquire(input, out string repairedDetail), repairedDetail);
                            Check("color-repair-reuses-geometry-" + mode, mode != "colors" || repairBefore == PortableRuntimeV2FarMeshSimplifier.ExecutionCount,
                                "Color corruption must not trigger geometry simplification");
                        }
                        yield return null;
                    }

                    // A previously complete payload/reference/color and a torn
                    // final mapping model interruption before publication.
                    string resume = Path.Combine(root, "resume");
                    SwitchCache(resume);
                    Persist(input, geometry, baseline);
                    string idx = Path.Combine(resume, "far-shared-v1/index-00.idx");
                    byte[] indexBytes = File.ReadAllBytes(idx);
                    Array.Resize(ref indexBytes, indexBytes.Length - 256 + 13);
                    File.WriteAllBytes(idx, indexBytes);
                    using (var stream = new FileStream(Path.Combine(resume, "far-shared-v1/pack-0000.pak"), FileMode.Append)) stream.Write(new byte[13], 0, 13);
                    PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(Path.GetDirectoryName(idx));
                    Check("unpublished-condition-rejected", !RuntimeAcquire(input, out string absent), absent);
                    long count = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                    object metrics = New("RunMetrics"), result = New("FarTargetResult");
                    yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, metrics, result);
                    Check("interrupted-mapping-resume-reuses-geometry", (bool)Field(result, "Succeeded") && count == PortableRuntimeV2FarMeshSimplifier.ExecutionCount,
                        Clean(Field(result, "Detail")));
                    Check("resumed-runtime-acquisition", RuntimeAcquire(input, out string restored), restored);
                    string files = Fingerprint(resume);
                    PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(Path.GetDirectoryName(idx));
                    result = New("FarTargetResult");
                    yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, New("RunMetrics"), result);
                    Check("restart-repeat-is-read-only", (bool)Field(result, "Succeeded") && files == Fingerprint(resume), Clean(Field(result, "Detail")));

                    // Seed a valid real record, cancel another RMB during actual
                    // simplification, then restart the same target normally.
                    string cancelled = Path.Combine(root, "cancel-resume");
                    SwitchCache(cancelled);
                    Persist(input, geometry, baseline);
                }
                finally { Object.Destroy(baseline); }
            }
            using (Input input = Capture(MakeBlock("BOOKAL02"), 3, 1, 2))
            {
                string beforeFiles = Fingerprint(stepCacheRoot);
                cancelBaseline = PortableRuntimeV2FarMeshSimplifier.ExecutionCount;
                cancelOnSimplifier = true;
                object metrics = New("RunMetrics"), result = New("FarTargetResult");
                yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, metrics, result);
                Check("cancel-during-real-simplification", (bool)Field(result, "Cancelled") && beforeFiles == Fingerprint(stepCacheRoot), Clean(Field(result, "Detail")));
                Cooker.GetField("cancelRequested", Instance).SetValue(driver, false);
                cancelOnSimplifier = false;
                result = New("FarTargetResult");
                yield return Process(input, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare, New("RunMetrics"), result);
                Check("cancelled-target-resumes", (bool)Field(result, "Succeeded"), Clean(Field(result, "Detail")));
                Check("resumed-target-runtime-acquisition", RuntimeAcquire(input, out string detail), detail);
            }
        }

        private static string FindUnrelatedGeometry(string cacheRoot, string excluded)
        {
            foreach (string file in Directory.GetFiles(Path.Combine(cacheRoot, "far-shared-v1"), "*.idx"))
            {
                byte[] bytes = File.ReadAllBytes(file);
                for (int offset = bytes.Length - 256; offset >= 0; offset -= 256)
                    if (bytes[offset + 6] == 1 && bytes[offset + 7] == 1)
                    {
                        string id = BitConverter.ToString(bytes, offset + 8, 32).Replace("-", "");
                        if (id != excluded) return id;
                    }
            }
            throw new InvalidDataException("No unrelated geometry in real-data pack");
        }
    }
}
#endif
