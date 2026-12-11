using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Changes only this source's visual mesh/material representation. Unity still owns its
    /// transform, renderer, lighting, culling, collisions, actions and save registration.
    /// </summary>
    public sealed class PortableRuntimeV2RdbActionModelVisual : MonoBehaviour
    {
        sealed class SharedFamily
        {
            public Material Material;
            public Texture2DArray Array;
            public string Signature;
            public int Owners;
            public bool DeviceGenerated;
        }
        static readonly Dictionary<string, SharedFamily> families = new Dictionary<string, SharedFamily>();
        static readonly List<PortableRuntimeV2RdbActionModelVisual> LiveOwners =
            new List<PortableRuntimeV2RdbActionModelVisual>(64);
        const int MaximumFamilies = 64;
        const long MaximumGeneratedActionArrayBytes = 4L * 1024 * 1024;
        readonly List<string> acquired = new List<string>();
        readonly List<Material> currentMaterials = new List<Material>(16);
        MeshFilter filter;
        MeshRenderer source;
        Mesh stockMesh, visualMesh;
        Material[] stockMaterials, visualMaterials;
        MeshCollider sourceCollider;
        Mesh colliderMesh;
        uint modelID;
        bool initialized;
        public bool IsApplied { get { return visualMesh != null && filter != null && filter.sharedMesh == visualMesh; } }
#if UNITY_EDITOR
        public static bool DiagnosticsLegacyOnly;
        string editorApplyOutcome;
        public string EditorApplyOutcome { get { return editorApplyOutcome ?? "not-attempted"; } }

        public static string BuildEditorDiagnosticsSummary()
        {
            var owners = LiveOwners.Where(owner => owner != null && owner.initialized).ToArray();
            string outcomes = string.Join(", ", owners.GroupBy(owner => owner.EditorApplyOutcome)
                .OrderBy(group => group.Key)
                .Select(group => group.Key + "=" + group.Count()));
            return "owners=" + owners.Length + ", applied=" + owners.Count(owner => owner.IsApplied) +
                ", outcomes={" + outcomes + "}";
        }
#endif

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        void SetEditorApplyOutcome(string outcome)
        {
#if UNITY_EDITOR
            editorApplyOutcome = outcome;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLiveOwnerRegistry()
        {
            LiveOwners.Clear();
        }

        public static bool IsScopedSource(GameObject go)
        {
            return IsStockActionObject(go) && go.GetComponentInParent<DaggerfallDungeon>() != null;
        }

        static bool IsStockActionObject(GameObject go)
        {
            return go != null && go.GetComponent<DaggerfallAction>() != null &&
                go.GetComponent<DaggerfallMesh>() != null && go.GetComponent<SerializableActionObject>() != null &&
                go.GetComponent<DaggerfallActionDoor>() == null && go.GetComponent<DaggerfallActionDoorSpecial>() == null &&
                go.GetComponent<AutomapModel>() == null && go.GetComponent<AnimatedMaterial>() == null &&
                go.GetComponent<DaggerfallLoot>() == null && go.GetComponent<DaggerfallWorkshop.Game.Questing.QuestResourceBehaviour>() == null &&
                go.GetComponentInParent<DaggerfallRDBBlock>() != null;
        }

        // Called exclusively for stock standalone HasAction records by RDBLayout, after its
        // dungeon remap and action/special-door construction have finished.
        public static void TryAttach(GameObject go, uint id)
        {
            if (!IsStockActionObject(go) || id == 70300 || PlayerActivate.HasCustomActivation(id)) return;
            var owner = go.AddComponent<PortableRuntimeV2RdbActionModelVisual>();
            owner.modelID = id;
            owner.filter = go.GetComponent<MeshFilter>();
            owner.source = go.GetComponent<MeshRenderer>();
            owner.initialized = true;
            RegisterOwner(owner);
            // RDBLayout returns a block before its caller parents it into the dungeon.
            // Apply after normal hierarchy/save reconstruction, never during that gap.
        }

        public void BeforeSourceMaterialsChange() { Retire(); }
        public void AfterSourceMaterialsChange() { if (initialized && isActiveAndEnabled) ApplyFromStock(); }
        void OnEnable() { if (initialized) { RegisterOwner(this); ApplyFromStock(); } }
        void Start() { if (initialized) ApplyFromStock(); }
        void OnDisable() { Retire(); UnregisterOwner(this); }
        void OnDestroy() { Retire(); UnregisterOwner(this); }

        internal static void RestoreAllForDeviceArrayCacheRefresh()
        {
            for (int i = LiveOwners.Count - 1; i >= 0; i--)
            {
                PortableRuntimeV2RdbActionModelVisual owner = LiveOwners[i];
                if (owner == null)
                {
                    LiveOwners.RemoveAt(i);
                    continue;
                }
                owner.Retire();
            }
        }

        internal static void RefreshForDeviceArrayCacheChange()
        {
            bool enabled = PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
#if UNITY_EDITOR
            if (DiagnosticsLegacyOnly)
                enabled = false;
#endif
            for (int i = LiveOwners.Count - 1; i >= 0; i--)
            {
                PortableRuntimeV2RdbActionModelVisual owner = LiveOwners[i];
                if (owner == null)
                {
                    LiveOwners.RemoveAt(i);
                    continue;
                }
                if (!owner.isActiveAndEnabled || !owner.initialized)
                    continue;
                if (enabled)
                    owner.ApplyFromStock();
                else
                    owner.Retire();
            }
        }

        static void RegisterOwner(PortableRuntimeV2RdbActionModelVisual owner)
        {
            if (owner != null && !LiveOwners.Contains(owner))
                LiveOwners.Add(owner);
        }

        static void UnregisterOwner(PortableRuntimeV2RdbActionModelVisual owner)
        {
            if (owner != null)
                LiveOwners.Remove(owner);
        }

        // No transform synchronization, uploads or per-frame rebuilds. This guard only
        // retires on external representation/property mutations; stock rebuilds use hooks.
        void LateUpdate()
        {
            if (visualMesh == null) return;
            source.GetSharedMaterials(currentMaterials);
            bool changed = filter.sharedMesh != visualMesh || source.HasPropertyBlock() ||
                currentMaterials.Count != visualMaterials.Length || !IsScopedSource(gameObject) ||
                (sourceCollider != null && sourceCollider.sharedMesh != colliderMesh);
            for (int i = 0; !changed && i < currentMaterials.Count; i++) changed = currentMaterials[i] != visualMaterials[i];
            if (changed) Retire();
        }

        static Material Acquire(
            PortableRuntimeV2RdbActionVisualCatalog catalog,
            int familyIndex,
            PortableRuntimeV2RdbActionVisualCatalog.Family family)
        {
            SharedFamily shared;
            string signature = family.Width + ":" + family.Height + ":" + family.Depth + ":" + family.Mips + ":" + family.PayloadDigest;
            if (families.TryGetValue(family.ResourcePath, out shared))
            {
                // An already-loaded resource must not bypass a conflicting catalog entry.
                if (shared.Signature != signature || (Application.isPlaying && !shared.DeviceGenerated)) return null;
                shared.Owners++; return shared.Material;
            }
            if (families.Count >= MaximumFamilies) return null;
            Material material = null;
            Texture2DArray array = null;
            bool deviceGenerated = Application.isPlaying;
            if (deviceGenerated)
            {
                long familyBytes = EstimateFamilyBytes(family);
                if (familyBytes <= 0 || familyBytes > MaximumGeneratedActionArrayBytes -
                    GetActiveGeneratedFamilyBytes())
                    return null;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
                string cacheError;
                if (!PortableRuntimeV2RuntimeCookerPoc.TryCreateDeviceCacheActionFamily(
                        catalog, familyIndex, out array, out material, out cacheError))
                {
                    DestroyCandidate(material);
                    DestroyCandidate(array);
                    return null;
                }
#else
                return null;
#endif
            }
            else
            {
                material = Resources.Load<Material>(family.ResourcePath);
                array = material != null ? material.GetTexture("_MainTexArray") as Texture2DArray : null;
            }
            if (array == null || material == null)
            {
                if (deviceGenerated)
                {
                    DestroyCandidate(material);
                    DestroyCandidate(array);
                }
                return null;
            }
            if (material.shader == null || !material.shader.isSupported ||
                material.shader.name != PortableRuntimeV2RdbActionVisualCatalog.ShaderName ||
                material.renderQueue != 2000 || material.GetColor("_Color") != Color.white ||
                array.width != family.Width || array.height != family.Height || array.depth != family.Depth ||
                array.mipmapCount != family.Mips || !array.isDataSRGB || array.filterMode != FilterMode.Point ||
                array.wrapModeU != TextureWrapMode.Repeat || array.wrapModeV != TextureWrapMode.Repeat ||
                array.anisoLevel != 1 || array.mipMapBias != 0 ||
                !array.isReadable || (!deviceGenerated && !string.Equals(
                    PayloadDigest(array), family.PayloadDigest, StringComparison.OrdinalIgnoreCase)) ||
                !PortableRuntimeV2CombinedModelsAtlasCatalog.SupportsArrayCapabilities(SystemInfo.supports2DArrayTextures,
                    SystemInfo.maxTextureArraySlices, SystemInfo.maxTextureSize, array.width, array.height, array.depth))
            {
                if (deviceGenerated)
                {
                    DestroyCandidate(material);
                    DestroyCandidate(array);
                }
                return null;
            }
            families.Add(family.ResourcePath, new SharedFamily
            {
                Material = material, Array = array, Signature = signature, Owners = 1,
                DeviceGenerated = deviceGenerated,
            });
            return material;
        }

        static long EstimateFamilyBytes(PortableRuntimeV2RdbActionVisualCatalog.Family family)
        {
            if (family.Width <= 0 || family.Height <= 0 || family.Depth <= 0 || family.Mips <= 0)
                return 0;
            long pixels = 0;
            for (int mip = 0; mip < family.Mips; mip++)
                pixels += (long)Math.Max(1, family.Width >> mip) * Math.Max(1, family.Height >> mip);
            return pixels * family.Depth * 4L;
        }

        static long GetActiveGeneratedFamilyBytes()
        {
            long total = 0;
            foreach (var family in families.Values)
                if (family != null && family.DeviceGenerated)
                    total += EstimateFamilyBytes(new PortableRuntimeV2RdbActionVisualCatalog.Family
                    {
                        Width = family.Array != null ? family.Array.width : 0,
                        Height = family.Array != null ? family.Array.height : 0,
                        Depth = family.Array != null ? family.Array.depth : 0,
                        Mips = family.Array != null ? family.Array.mipmapCount : 0,
                    });
            return total;
        }

        static void DestroyCandidate(UnityEngine.Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
        }

        static void Release(string path)
        {
            SharedFamily shared;
            if (!families.TryGetValue(path, out shared) || --shared.Owners > 0) return;
            families.Remove(path);
            if (shared.DeviceGenerated)
            {
                DestroyCandidate(shared.Material);
                DestroyCandidate(shared.Array);
            }
            else
            {
                Resources.UnloadAsset(shared.Material);
                Resources.UnloadAsset(shared.Array);
            }
        }

        public void Retire()
        {
            // Preserve any externally supplied replacement reference. Restore only owned B.
            if (filter != null && visualMesh != null && filter.sharedMesh == visualMesh) filter.sharedMesh = stockMesh;
            if (source != null && visualMaterials != null)
            {
                source.GetSharedMaterials(currentMaterials);
                // A partial external mutation must never strand an owned material after its
                // payload is retired. Recover the complete stock representation in that case.
                if (currentMaterials.Any(m => visualMaterials.Contains(m))) source.sharedMaterials = stockMaterials;
            }
            if (visualMesh != null)
            {
                if (Application.isPlaying) Destroy(visualMesh); else DestroyImmediate(visualMesh);
                visualMesh = null;
            }
            foreach (var path in acquired) Release(path);
            acquired.Clear(); visualMaterials = null;
        }

        void RejectApply()
        {
            Retire();
        }

        void ApplyFromStock()
        {
            SetEditorApplyOutcome("evaluating");
#if UNITY_EDITOR
            if (DiagnosticsLegacyOnly) { SetEditorApplyOutcome("legacy-only-diagnostic"); return; }
#endif
            if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)
            {
                SetEditorApplyOutcome("setting-off");
                Retire();
                return;
            }
            if (visualMesh != null) { SetEditorApplyOutcome("already-applied"); return; }
            if (!IsScopedSource(gameObject)) { SetEditorApplyOutcome("source-not-scoped"); return; }
            if (source == null) { SetEditorApplyOutcome("missing-renderer"); return; }
            if (filter == null) { SetEditorApplyOutcome("missing-mesh-filter"); return; }
            if (source.HasPropertyBlock()) { SetEditorApplyOutcome("renderer-property-block"); return; }
            var dfu = DaggerfallUnity.Instance;
            var mods = DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance;
            if (dfu == null || !dfu.IsReady) { SetEditorApplyOutcome("game-not-ready"); return; }
            if (mods != null && mods.LoadedModCount != 0) { SetEditorApplyOutcome("mods-loaded"); return; }
            var catalog = Resources.Load<PortableRuntimeV2RdbActionVisualCatalog>(PortableRuntimeV2RdbActionVisualCatalog.ResourcePath);
            if (catalog == null) { SetEditorApplyOutcome("catalog-missing"); return; }
            if (catalog.Schema != 1 || catalog.Families == null || catalog.Entries == null || catalog.Models == null ||
                catalog.Families.Length > MaximumFamilies || catalog.Entries.Length > 1024 || catalog.Models.Length > 256)
            { SetEditorApplyOutcome("catalog-invalid-or-over-limit"); return; }
            if (catalog.Sharpen != dfu.MaterialReader.Sharpen) { SetEditorApplyOutcome("catalog-sharpen-mismatch"); return; }
            stockMesh = filter.sharedMesh; stockMaterials = source.sharedMaterials;
            var model = catalog.Models.FirstOrDefault(m => m.ID == modelID);
            if (stockMesh == null) { SetEditorApplyOutcome("source-mesh-missing"); return; }
            if (stockMesh.subMeshCount < 2) { SetEditorApplyOutcome("source-has-fewer-than-two-submeshes"); return; }
            if (model.Digest == null) { SetEditorApplyOutcome("model-not-in-catalog"); return; }
            if (Digest(stockMesh) != model.Digest) { SetEditorApplyOutcome("source-mesh-digest-mismatch"); return; }
            if (stockMaterials.Length != stockMesh.subMeshCount) { SetEditorApplyOutcome("source-material-slot-mismatch"); return; }
            var occupied = new List<Vector4>(); stockMesh.GetUVs(1, occupied);
            if (occupied.Count != 0) { SetEditorApplyOutcome("source-uv1-present"); return; }
            sourceCollider = GetComponent<MeshCollider>(); colliderMesh = sourceCollider != null ? sourceCollider.sharedMesh : null;
            var daggerfallMesh = GetComponent<DaggerfallMesh>();
            if (daggerfallMesh == null) { SetEditorApplyOutcome("missing-daggerfall-mesh"); return; }
            var raw = daggerfallMesh.GetDefaultTextures();
            if (raw.Length != stockMaterials.Length) { SetEditorApplyOutcome("texture-slot-count-mismatch"); return; }
            var dungeon = GetComponentInParent<DaggerfallDungeon>();
            var mapping = new int[raw.Length]; var slices = new int[raw.Length];
            var groupMaterials = new List<Material>(); var groupKeys = new List<int>();
            try
            {
                for (int s = 0; s < raw.Length; s++)
                {
                    int archive, record, frame; MaterialReader.ReverseTextureKey(raw[s], out archive, out record, out frame);
                    archive = DungeonTextureTables.ApplyTextureTable(archive, dungeon.DungeonTextureTable, GameManager.Instance.PlayerGPS.ClimateSettings.ClimateType);
                    if (TextureReplacement.TextureExistsAmongLooseFiles(archive, record, frame))
                    { SetEditorApplyOutcome("loose-texture-replacement"); RejectApply(); return; }
                    int key = MaterialReader.MakeTextureKey((short)archive, (byte)record, (byte)frame);
                    int entryIndex = Array.FindIndex(catalog.Entries, e => e.Key == key);
                    if (entryIndex < 0) { SetEditorApplyOutcome("texture-key-not-in-catalog"); RejectApply(); return; }
                    var entry = catalog.Entries[entryIndex];
                    var material = stockMaterials[s]; var texture = material != null ? material.mainTexture as Texture2D : null;
                    if (material == null) { SetEditorApplyOutcome("source-material-missing"); RejectApply(); return; }
                    if (texture == null) { SetEditorApplyOutcome("source-texture-missing"); RejectApply(); return; }
                    if (material.shader.name != "Portable Runtime V2/RK3326/Default")
                    { SetEditorApplyOutcome("source-shader-ineligible"); RejectApply(); return; }
                    if (material != dfu.MaterialReader.GetMaterial(archive, record, frame))
                    { SetEditorApplyOutcome("source-material-identity-mismatch"); RejectApply(); return; }
                    if (material.IsKeywordEnabled("_EMISSION") || material.GetColor("_Color") != Color.white ||
                        material.mainTextureScale != Vector2.one || material.mainTextureOffset != Vector2.zero || material.renderQueue != 2000)
                    { SetEditorApplyOutcome("source-material-state-ineligible"); RejectApply(); return; }
                    if (entry.Key != key) { SetEditorApplyOutcome("catalog-entry-key-mismatch"); RejectApply(); return; }
                    if (entry.Family < 0 || entry.Family >= catalog.Families.Length)
                    { SetEditorApplyOutcome("catalog-family-index-invalid"); RejectApply(); return; }
                    var family = catalog.Families[entry.Family];
                    if (texture.width != family.Width || texture.height != family.Height || texture.mipmapCount != family.Mips)
                    { SetEditorApplyOutcome("source-texture-shape-mismatch"); RejectApply(); return; }
                    if (!texture.isDataSRGB || texture.filterMode != FilterMode.Point || texture.wrapModeU != TextureWrapMode.Repeat ||
                        texture.wrapModeV != TextureWrapMode.Repeat || texture.anisoLevel != 1 || texture.mipMapBias != 0)
                    { SetEditorApplyOutcome("source-texture-sampler-ineligible"); RejectApply(); return; }
                    if (entry.Slice < 0 || entry.Slice >= family.Depth)
                    { SetEditorApplyOutcome("catalog-slice-out-of-range"); RejectApply(); return; }
                    int group = groupKeys.IndexOf(entry.Family);
                    if (group < 0)
                    {
                        var arrayMaterial = Acquire(catalog, entry.Family, family);
                        if (arrayMaterial == null)
                        { SetEditorApplyOutcome("device-cache-family-acquisition-failed"); RejectApply(); return; }
                        acquired.Add(family.ResourcePath); group = groupKeys.Count; groupKeys.Add(entry.Family); groupMaterials.Add(arrayMaterial);
                    }
                    mapping[s] = group; slices[s] = entry.Slice;
                }
                if (groupKeys.Count >= stockMaterials.Length)
                { SetEditorApplyOutcome("no-material-reduction"); RejectApply(); return; }
                Mesh result;
                if (!TryBuildMesh(stockMesh, mapping, slices, groupKeys.Count, out result))
                { SetEditorApplyOutcome("mesh-rebuild-rejected"); RejectApply(); return; }
                visualMesh = result; visualMaterials = groupMaterials.ToArray();
                Bounds originalBounds = source.bounds;
                filter.sharedMesh = visualMesh; source.sharedMaterials = visualMaterials;
                if (source.bounds != originalBounds || (sourceCollider != null && sourceCollider.sharedMesh != colliderMesh))
                { SetEditorApplyOutcome("renderer-or-collider-ownership-check-failed"); RejectApply(); }
                else
                    SetEditorApplyOutcome("applied");
            }
            catch { SetEditorApplyOutcome("exception"); RejectApply(); } // Transaction fails closed, leaving the original gameplay object.
        }

        public static bool TryBuildMesh(Mesh original, int[] groups, int[] slices, int groupCount, out Mesh result)
        {
            result = null;
            if (original == null || groups == null || slices == null || groups.Length != original.subMeshCount ||
                slices.Length != groups.Length || groupCount < 1 || groupCount >= original.subMeshCount ||
                groups.Any(g => g < 0 || g >= groupCount) || slices.Any(s => s < 0)) return false;
            var v = original.vertices.ToList(); var n = original.normals.ToList(); var uv = original.uv.ToList();
            if (v.Count == 0 || n.Count != v.Count || uv.Count != v.Count) return false;
            var selectors = Enumerable.Repeat(Vector4.zero, v.Count).ToList();
            var assignments = new Dictionary<int, int>(); var duplicates = new Dictionary<long, int>();
            var indices = Enumerable.Range(0, groupCount).Select(i => new List<int>()).ToArray();
            for (int s = 0; s < groups.Length; s++)
            {
                if (original.GetTopology(s) != MeshTopology.Triangles) return false;
                foreach (int index in original.GetTriangles(s))
                {
                    if (index < 0 || index >= original.vertexCount) return false;
                    int target = index, previous;
                    if (assignments.TryGetValue(index, out previous) && previous != slices[s])
                    {
                        long key = ((long)index << 32) | (uint)slices[s];
                        if (!duplicates.TryGetValue(key, out target))
                        {
                            target = v.Count; duplicates[key] = target;
                            v.Add(original.vertices[index]); n.Add(original.normals[index]); uv.Add(original.uv[index]); selectors.Add(Vector4.zero);
                        }
                    }
                    else assignments[index] = slices[s];
                    selectors[target] = new Vector4(slices[s], 0, 0, 0); indices[groups[s]].Add(target);
                }
            }
            if (v.Count > 65535 && original.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16) return false;
            result = new Mesh { name = "V2 RDB action visual " + original.name, indexFormat = original.indexFormat };
            result.SetVertices(v); result.SetNormals(n); result.SetUVs(0, uv); result.SetUVs(1, selectors);
            result.subMeshCount = groupCount;
            for (int g = 0; g < groupCount; g++) result.SetTriangles(indices[g], g, false);
            result.bounds = original.bounds;
            return true;
        }

        public static string Digest(Mesh mesh)
        {
            ulong hash = 14695981039346656037UL;
            Action<uint> add = value => { unchecked { for (int b = 0; b < 4; b++) { hash ^= (byte)(value >> (b * 8)); hash *= 1099511628211UL; } } };
            Action<float> scalar = value => add(BitConverter.ToUInt32(BitConverter.GetBytes(value), 0));
            add((uint)mesh.vertexCount); add((uint)mesh.subMeshCount);
            foreach (var p in mesh.vertices) { scalar(p.x); scalar(p.y); scalar(p.z); }
            foreach (var p in mesh.normals) { scalar(p.x); scalar(p.y); scalar(p.z); }
            foreach (var p in mesh.uv) { scalar(p.x); scalar(p.y); }
            for (int s = 0; s < mesh.subMeshCount; s++) { var indices = mesh.GetTriangles(s); add((uint)indices.Length); foreach (int i in indices) add((uint)i); }
            return hash.ToString("X16");
        }

        public static string PayloadDigest(Texture2DArray array)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                for (int slice = 0; slice < array.depth; slice++)
                    for (int mip = 0; mip < array.mipmapCount; mip++)
                    {
                        var pixels = array.GetPixels32(slice, mip);
                        var bytes = new byte[pixels.Length * 4];
                        for (int i = 0; i < pixels.Length; i++)
                        { bytes[i * 4] = pixels[i].r; bytes[i * 4 + 1] = pixels[i].g; bytes[i * 4 + 2] = pixels[i].b; bytes[i * 4 + 3] = pixels[i].a; }
                        sha.TransformBlock(bytes, 0, bytes.Length, bytes, 0);
                    }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }
    }
}
