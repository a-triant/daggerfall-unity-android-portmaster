using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lazily leases the versioned Windows Universal RMB candidate package.
    /// Windows Player activation is controlled by the Universal RMB settings;
    /// the default remains stock-only. Callers keep stock unless this service
    /// returns a fully validated lease.
    /// </summary>
    public static class PortableRuntimeV2UniversalRmbRuntimePackage
    {
        public const uint ExpectedBundleCrc = 1365649788u;
        public const string BundleFileName = "universal-rmb-global-near-candidate-win64-v4";
        public const string CatalogBundleAssetName =
            "assets/editor/portableruntimev2/experiments/universalrmbglobaltexturededup/runtimecandidate_20261019_nearexpansion_v4/universalrmbglobalnearruntimecatalog_v4.asset";

        private const uint AndroidBundleCrc = 3154884428u;
        private const string AndroidBundleFileName = "universal-rmb-global-candidate-win64-v2";
        private const string AndroidCatalogBundleAssetName =
            "assets/editor/portableruntimev2/experiments/universalrmbglobaltexturededup/runtimecandidate_20261016/universalrmbglobalruntimecatalog_v2.asset";
        private const string BundleRelativeDirectory = "PortableRuntimeV2/UniversalRmb";

        private static AssetBundle bundle;
        private static PortableRuntimeV2UniversalRmbRuntimeCatalog catalog;
        private static HashSet<string> bundleAssetNames;
        private static string loadedBundlePath;
        private static int activeLeaseCount;
        private static bool runtimeOptInEnabled;
        private static bool pcRuntimeConfigurationActive;
#if UNITY_EDITOR
        private static bool editorBenchmarkTargetProvisioningEnabled;
#endif

        

#if UNITY_EDITOR
        /// <summary>
        /// Fixed-capacity, in-memory diagnostics for Editor-only bundle cache/load
        /// attribution. This type and all call sites are excluded from player builds.
        /// </summary>
        public static class EditorBundleLoadTrace
        {
            public const int Capacity = 128;
            private const int MaxPathCharacters = 1024;
            private const int MaxOutcomeCharacters = 80;
            private static readonly Entry[] entries = new Entry[Capacity];
            private static int nextIndex;
            private static int entryCount;
            private static long nextSequence;

            public sealed class Entry
            {
                public readonly long Sequence;
                public readonly string BundlePath;
                public readonly bool PathNormalized;
                public readonly string CacheOutcome;
                public readonly string Outcome;
                public readonly double EnsureBundleLoadedMilliseconds;
                public readonly double AssetBundleLoadFromFileMilliseconds;

                internal Entry(
                    long sequence,
                    string bundlePath,
                    bool pathNormalized,
                    string cacheOutcome,
                    string outcome,
                    double ensureMilliseconds,
                    double loadFromFileMilliseconds)
                {
                    Sequence = sequence;
                    BundlePath = bundlePath;
                    PathNormalized = pathNormalized;
                    CacheOutcome = cacheOutcome;
                    Outcome = outcome;
                    EnsureBundleLoadedMilliseconds = ensureMilliseconds;
                    AssetBundleLoadFromFileMilliseconds = loadFromFileMilliseconds;
                }
            }

            public static void Clear()
            {
                Array.Clear(entries, 0, entries.Length);
                nextIndex = 0;
                entryCount = 0;
                nextSequence = 0;
            }

            public static Entry[] Snapshot()
            {
                Entry[] result = new Entry[entryCount];
                int firstIndex = (nextIndex - entryCount + Capacity) % Capacity;
                for (int i = 0; i < entryCount; i++)
                    result[i] = entries[(firstIndex + i) % Capacity];
                return result;
            }

            public static void Record(
                string bundlePath,
                bool pathNormalized,
                string cacheOutcome,
                string outcome,
                double ensureMilliseconds,
                double loadFromFileMilliseconds)
            {
                entries[nextIndex] = new Entry(
                    ++nextSequence,
                    Bound(bundlePath, MaxPathCharacters),
                    pathNormalized,
                    Bound(cacheOutcome, MaxOutcomeCharacters),
                    Bound(outcome, MaxOutcomeCharacters),
                    SanitizeMilliseconds(ensureMilliseconds),
                    SanitizeMilliseconds(loadFromFileMilliseconds));
                nextIndex = (nextIndex + 1) % Capacity;
                if (entryCount < Capacity)
                    entryCount++;
            }

            private static string Bound(string value, int limit)
            {
                if (string.IsNullOrEmpty(value))
                    return string.Empty;
                if (value.Length <= limit)
                    return value;
                return value.Substring(0, limit - 1) + "\u2026";
            }

            private static double SanitizeMilliseconds(double value)
            {
                return double.IsNaN(value) || double.IsInfinity(value) || value < 0.0
                    ? -1.0
                    : value;
            }
        }
#endif
public static event Action<bool> RuntimeOptInChanged;

        /// <summary>
        /// Must be explicitly enabled by a development/configuration owner.
        /// The default remains stock-only for every new process.
        /// </summary>
        public static bool RuntimeOptInEnabled
        {
            get { return runtimeOptInEnabled; }
        }

        public static bool IsPcRuntimeConfigurationActive
        {
            get { return pcRuntimeConfigurationActive && runtimeOptInEnabled; }
        }

        public static bool ShouldEnablePcRuntimeConfiguration(
            RuntimePlatform platform,
            bool isPlaying,
            bool runtimeEnabled,
            bool applyInEditor)
        {
            if (!isPlaying)
                return false;

            if (platform == RuntimePlatform.WindowsPlayer)
                return runtimeEnabled;
#if UNITY_EDITOR
            if (platform == RuntimePlatform.WindowsEditor)
                return applyInEditor;
#endif
            return false;
        }

        public static void InitializeRuntimeConfiguration()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            pcRuntimeConfigurationActive = ShouldEnablePcRuntimeConfiguration(
                Application.platform,
                Application.isPlaying,
                settings.UniversalRmbRuntimeEnabled,
                settings.UniversalRmbApplyInEditor);
            SetRuntimeOptIn(pcRuntimeConfigurationActive);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Test-harness-only provisioning for the qualified Solid-Wall benchmark.
        /// This creates target components while runtime Hybrid remains opted out.
        /// The flag is excluded from Player builds and defaults to false.
        /// </summary>
        public static bool EditorBenchmarkTargetProvisioningEnabled
        {
            get { return editorBenchmarkTargetProvisioningEnabled; }
            set { editorBenchmarkTargetProvisioningEnabled = value; }
        }
#endif

        public static bool ShouldProvisionRuntimeTargets
        {
            get
            {
                return runtimeOptInEnabled
#if UNITY_EDITOR
                    || editorBenchmarkTargetProvisioningEnabled
#endif
                    ;
            }
        }

        public static int ActiveLeaseCount
        {
            get { return activeLeaseCount; }
        }

        public static bool IsBundleLoaded
        {
            get { return bundle != null; }
        }

        public static void SetRuntimeOptIn(bool enabled)
        {
            bool changed = runtimeOptInEnabled != enabled;
            runtimeOptInEnabled = enabled;
            if (!enabled)
                pcRuntimeConfigurationActive = false;
            if (changed && RuntimeOptInChanged != null)
                RuntimeOptInChanged(enabled);
            if (!enabled)
                UnloadWhenUnused();
        }

#if UNITY_EDITOR
        /// <summary>
        /// Restores Stock ownership and retires the candidate package before
        /// an Editor assembly reload invalidates this type's static bundle
        /// reference. A retained lease keeps the package loaded and reports
        /// an incomplete cleanup instead of overriding another renderer owner.
        /// </summary>
        public static bool PrepareForEditorAssemblyReload()
        {
            editorBenchmarkTargetProvisioningEnabled = false;
            runtimeOptInEnabled = false;
            pcRuntimeConfigurationActive = false;

            // Notify even if opt-in was already false: a previous fail-closed
            // release may have been waiting for renderer ownership to return.
            if (RuntimeOptInChanged != null)
                RuntimeOptInChanged(false);

            UnloadWhenUnused();
            return activeLeaseCount == 0 && bundle == null;
        }
#endif

        public static string GetDefaultBundlePath()
        {
            string fileName = Application.platform == RuntimePlatform.Android
                ? AndroidBundleFileName
                : BundleFileName;
            return Path.Combine(Application.streamingAssetsPath, BundleRelativeDirectory, fileName);
        }

        /// <summary>
        /// Resolves the live stock RMB identity and loads only the accepted
        /// static/window meshes selected for its exact climate and season.
        /// False always means the caller must keep stock presentation.
        /// </summary>
        public static bool TryAcquireForSource(
            DFBlock sourceBlock,
            string sourceArchive,
            Mesh sourceMesh,
            int[] sourceTextureKeys,
            ClimateBases climate,
            ClimateSeason season,
            out Lease lease,
            out string stockFallbackReason)
        {
            return TryAcquireForSource(
                sourceBlock,
                sourceArchive,
                sourceMesh,
                sourceTextureKeys,
                climate.ToString(),
                season.ToString(),
                GetDefaultBundlePath(),
                out lease,
                out stockFallbackReason);
        }

        private static bool TryAcquireForSource(
            DFBlock sourceBlock,
            string sourceArchive,
            Mesh sourceMesh,
            int[] sourceTextureKeys,
            string climate,
            string season,
            string bundlePath,
            out Lease lease,
            out string stockFallbackReason)
        {
            lease = null;
            stockFallbackReason = null;
            if (!runtimeOptInEnabled)
            {
                stockFallbackReason = "runtime-opt-in-disabled";
                return false;
            }
            if (Application.platform != RuntimePlatform.WindowsEditor &&
                Application.platform != RuntimePlatform.WindowsPlayer)
            {
                stockFallbackReason = "windows-candidate-package-platform-mismatch";
                return false;
            }
            if (sourceBlock.Type != DFBlock.BlockTypes.Rmb || sourceBlock.Index < 0 ||
                sourceBlock.Position < 0 || string.IsNullOrEmpty(sourceBlock.Name) ||
                sourceMesh == null || sourceTextureKeys == null ||
                sourceMesh.subMeshCount <= 0 || sourceMesh.subMeshCount != sourceTextureKeys.Length)
            {
                stockFallbackReason = "live-source-prerequisite-mismatch";
                return false;
            }

            string loadError;
            if (!EnsureBundleLoaded(bundlePath, out loadError))
            {
                stockFallbackReason = loadError;
                return false;
            }

            string sourceMeshSha256;
            try
            {
                sourceMeshSha256 = ComputeSourceMeshFingerprint(sourceMesh, sourceTextureKeys);
            }
            catch (Exception)
            {
                stockFallbackReason = "live-source-fingerprint-failed";
                UnloadWhenUnused();
                return false;
            }

            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry;
            if (!catalog.TryResolve(
                    sourceArchive,
                    sourceBlock.Name,
                    sourceBlock.Index,
                    sourceBlock.Position,
                    sourceMeshSha256,
                    climate,
                    season,
                    DependenciesAreAvailable,
                    out entry,
                    out stockFallbackReason))
            {
                UnloadWhenUnused();
                return false;
            }

            return TryCreateLease(entry, out lease, out stockFallbackReason);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Bounded Editor validation seam for the retained package. This does
        /// not bypass the runtime selector and is excluded from Player builds.
        /// </summary>
        public static bool TryAcquireAcceptedCellForEditorValidation(
            string bundlePath,
            string block,
            string climate,
            string season,
            out Lease lease,
            out string reason)
        {
            lease = null;
            reason = null;
            if (!runtimeOptInEnabled)
            {
                reason = "runtime-opt-in-disabled";
                return false;
            }
            if (!EnsureBundleLoaded(bundlePath, out reason))
                return false;

            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry = null;
            foreach (PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry item in catalog.Entries)
            {
                if (item != null && item.Block == block &&
                    item.Climate == climate && item.Season == season)
                {
                    entry = item;
                    break;
                }
            }

            if (entry == null)
            {
                reason = "exact-condition-not-listed";
                UnloadWhenUnused();
                return false;
            }
            if (!entry.IsAcceptedHybrid || entry.FallbackRequired)
            {
                reason = entry.FallbackReason ?? "catalog-requires-stock-fallback";
                UnloadWhenUnused();
                return false;
            }
            return TryCreateLease(entry, out lease, out reason);
        }
#endif

        public sealed class Lease : IDisposable
        {
            private bool disposed;

            public PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry Entry { get; private set; }
            public Mesh StaticMesh { get; private set; }
            public Mesh StockWindowMesh { get; private set; }
            public Material SharedStaticMaterial { get; private set; }
            public IReadOnlyList<PortableRuntimeV2UniversalRmbRuntimeCatalog.TexturePage> TexturePages
            {
                get { return catalog == null ? null : catalog.TexturePages; }
            }

            internal Lease(
                PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
                Mesh staticMesh,
                Mesh stockWindowMesh,
                Material sharedStaticMaterial)
            {
                Entry = entry;
                StaticMesh = staticMesh;
                StockWindowMesh = stockWindowMesh;
                SharedStaticMaterial = sharedStaticMaterial;
                activeLeaseCount++;
            }

            /// <summary>
            /// Builds the stock-window material subset in the exact slot order
            /// pinned by the catalog. The source renderer remains authoritative.
            /// </summary>
            public bool TryBuildStockWindowMaterials(
                Material[] sourceMaterials,
                out Material[] windowMaterials)
            {
                windowMaterials = null;
                if (disposed || Entry == null || sourceMaterials == null ||
                    Entry.DynamicWindowSourceSlots == null)
                    return false;

                int[] slots = Entry.DynamicWindowSourceSlots;
                Material[] result = new Material[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = slots[i];
                    if (slot < 0 || slot >= sourceMaterials.Length || sourceMaterials[slot] == null)
                        return false;
                    result[i] = sourceMaterials[slot];
                }
                windowMaterials = result;
                return true;
            }

            /// <summary>
            /// Call only after all renderer references to these assets have
            /// been retired or restored to stock.
            /// </summary>
            public void Dispose()
            {
                if (disposed)
                    return;
                disposed = true;
                Entry = null;
                StaticMesh = null;
                StockWindowMesh = null;
                SharedStaticMaterial = null;
                ReleaseLease();
            }
        }

        private static bool EnsureBundleLoaded(string path, out string error)
        {
#if UNITY_EDITOR
            string tracePath = path;
            bool tracePathNormalized = false;
            string traceCacheOutcome = "not-checked";
            string traceOutcome = "checking";
            long traceStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            long loadStarted = 0L;
            double loadMilliseconds = -1.0;
            try
            {
#endif
                error = null;
                if (string.IsNullOrWhiteSpace(path))
                {
#if UNITY_EDITOR
                    traceOutcome = "path-missing";
#endif
                    error = "candidate-bundle-path-missing";
                    return false;
                }

                string fullPath;
                try
                {
                    fullPath = Path.GetFullPath(path);
#if UNITY_EDITOR
                    tracePath = fullPath;
                    tracePathNormalized = true;
#endif
                }
                catch (Exception)
                {
#if UNITY_EDITOR
                    traceOutcome = "path-invalid";
#endif
                    error = "candidate-bundle-path-invalid";
                    return false;
                }

                uint expectedBundleCrc;
                string catalogBundleAssetName;
                string requestedBundleName = Path.GetFileName(fullPath);
                if (string.Equals(requestedBundleName, BundleFileName, StringComparison.Ordinal))
                {
                    expectedBundleCrc = ExpectedBundleCrc;
                    catalogBundleAssetName = CatalogBundleAssetName;
                }
                else if (string.Equals(requestedBundleName, AndroidBundleFileName, StringComparison.Ordinal))
                {
                    expectedBundleCrc = AndroidBundleCrc;
                    catalogBundleAssetName = AndroidCatalogBundleAssetName;
                }
                else
                {
#if UNITY_EDITOR
                    traceOutcome = "bundle-name-unsupported";
#endif
                    error = "candidate-bundle-name-unsupported";
                    return false;
                }

#if UNITY_EDITOR
                traceCacheOutcome = bundle == null ? "miss" : "bundle-present";
#endif
                if (bundle != null)
                {
                    if (!string.Equals(loadedBundlePath, fullPath, StringComparison.Ordinal))
                    {
                        if (activeLeaseCount != 0)
                        {
#if UNITY_EDITOR
                            traceCacheOutcome = "different-path-live-leases";
                            traceOutcome = "lease-protected-path-mismatch";
#endif
                            error = "another-candidate-bundle-has-live-leases";
                            return false;
                        }
#if UNITY_EDITOR
                        traceCacheOutcome = "path-switch-unloaded";
#endif
                        UnloadBundle();
                    }
                    else if (catalog != null)
                    {
#if UNITY_EDITOR
                        traceCacheOutcome = "hit";
                        traceOutcome = "cache-hit";
#endif
                        return true;
                    }
#if UNITY_EDITOR
                    else
                    {
                        traceCacheOutcome = "same-path-catalog-missing";
                    }
#endif
                }

                if (!File.Exists(fullPath))
                {
#if UNITY_EDITOR
                    traceOutcome = "file-missing";
#endif
                    error = "candidate-bundle-missing";
                    return false;
                }

                try
                {
#if UNITY_EDITOR
                    loadStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                    traceOutcome = "bundle-load-started";
                    try
                    {
                        bundle = AssetBundle.LoadFromFile(fullPath, expectedBundleCrc);
                    }
                    finally
                    {
                        loadMilliseconds = GetEditorElapsedMilliseconds(loadStarted);
                    }
                    traceOutcome = bundle == null ? "bundle-load-failed" : "bundle-loaded";
#else
                    bundle = AssetBundle.LoadFromFile(fullPath, expectedBundleCrc);
#endif
                    if (bundle == null)
                    {
                        error = "candidate-bundle-crc-or-load-mismatch";
                        return false;
                    }

                    loadedBundlePath = fullPath;
                    string[] names = bundle.GetAllAssetNames();
                    bundleAssetNames = new HashSet<string>(names, StringComparer.Ordinal);
                    if (!bundleAssetNames.Contains(catalogBundleAssetName))
                    {
#if UNITY_EDITOR
                        traceOutcome = "catalog-asset-missing";
#endif
                        error = "candidate-catalog-asset-missing";
                        UnloadBundle();
                        return false;
                    }

                    catalog = bundle.LoadAsset<PortableRuntimeV2UniversalRmbRuntimeCatalog>(
                        catalogBundleAssetName);
                    if (catalog == null || !catalog.Validate(out error))
                    {
#if UNITY_EDITOR
                        traceOutcome = "catalog-invalid";
#endif
                        if (string.IsNullOrEmpty(error))
                            error = "candidate-catalog-missing";
                        UnloadBundle();
                        return false;
                    }

#if UNITY_EDITOR
                    traceOutcome = "catalog-validated";
#endif
                    return true;
                }
                catch (Exception)
                {
#if UNITY_EDITOR
                    traceOutcome = "bundle-validation-exception";
#endif
                    error = "candidate-bundle-validation-failed";
                    UnloadBundle();
                    return false;
                }
#if UNITY_EDITOR
            }
            finally
            {
                EditorBundleLoadTrace.Record(
                    tracePath,
                    tracePathNormalized,
                    traceCacheOutcome,
                    traceOutcome,
                    GetEditorElapsedMilliseconds(traceStarted),
                    loadMilliseconds);
            }
#endif
        }

#if UNITY_EDITOR
        private static double GetEditorElapsedMilliseconds(long startedTimestamp)
        {
            if (startedTimestamp <= 0L)
                return -1.0;
            long elapsedTicks = System.Diagnostics.Stopwatch.GetTimestamp() - startedTimestamp;
            return elapsedTicks < 0L
                ? -1.0
                : elapsedTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }
#endif

        private static bool DependenciesAreAvailable(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry)
        {
            return entry != null &&
                entry.SourceMeshAsset != null && entry.SourceMeshAsset.IsPinned &&
                IsIncluded(entry.StaticMesh) &&
                IsIncluded(entry.StockWindowMesh) &&
                entry.GlobalTexturePages != null && entry.GlobalTexturePages.Length > 0;
        }

        private static bool IsIncluded(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.AssetDependency dependency)
        {
            return dependency != null && dependency.IsPinned &&
                !string.IsNullOrEmpty(dependency.AssetBundleName) &&
                bundleAssetNames != null &&
                bundleAssetNames.Contains(dependency.AssetBundleName);
        }

        private static bool TryCreateLease(
            PortableRuntimeV2UniversalRmbRuntimeCatalog.Entry entry,
            out Lease lease,
            out string error)
        {
            lease = null;
            error = null;
            if (entry == null || !entry.IsAcceptedHybrid || entry.FallbackRequired ||
                !DependenciesAreAvailable(entry) || catalog == null || bundle == null)
            {
                error = "candidate-dependency-missing-or-mismatched";
                UnloadWhenUnused();
                return false;
            }

            try
            {
                Mesh staticMesh = bundle.LoadAsset<Mesh>(entry.StaticMesh.AssetBundleName);
                Mesh windowsMesh = bundle.LoadAsset<Mesh>(entry.StockWindowMesh.AssetBundleName);
                Material staticMaterial = catalog.SharedMaterial;
                if (staticMesh == null || windowsMesh == null || staticMaterial == null ||
                    staticMaterial.shader == null || !staticMaterial.shader.isSupported ||
                    staticMaterial.shader.name != PortableRuntimeV2UniversalRmbRuntimeCatalog.ExpectedShaderName ||
                    staticMesh.subMeshCount != 1 || staticMesh.vertexCount <= 0 ||
                    entry.DynamicWindowSourceSlots == null ||
                    windowsMesh.subMeshCount != entry.DynamicWindowSourceSlots.Length ||
                    !BoundsMatch(staticMesh.bounds, windowsMesh.bounds))
                {
                    error = "candidate-mesh-or-material-mismatch";
                    UnloadWhenUnused();
                    return false;
                }

                lease = new Lease(entry, staticMesh, windowsMesh, staticMaterial);
                return true;
            }
            catch (Exception)
            {
                error = "candidate-asset-load-failed";
                UnloadWhenUnused();
                return false;
            }
        }

        private static bool BoundsMatch(Bounds left, Bounds right)
        {
            const float epsilon = 0.00001f;
            return (left.center - right.center).sqrMagnitude <= epsilon * epsilon &&
                (left.extents - right.extents).sqrMagnitude <= epsilon * epsilon;
        }

        private static string ComputeSourceMeshFingerprint(Mesh mesh, int[] keys)
        {
            if (mesh == null || keys == null || mesh.subMeshCount != keys.Length)
                throw new InvalidDataException("Source mesh and texture-key slot counts differ.");

            StringBuilder value = new StringBuilder();
            value.Append(mesh.vertexCount).Append('|').Append(mesh.subMeshCount).Append('|');
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            for (int i = 0; i < vertices.Length; i++)
            {
                value.Append(vertices[i].ToString("R")).Append(':');
                if (i < normals.Length) value.Append(normals[i].ToString("R"));
                value.Append(':');
                if (i < tangents.Length) value.Append(tangents[i].ToString("R"));
                value.Append('|');
            }
            for (int channel = 0; channel < 4; channel++)
            {
                List<Vector4> uvs = new List<Vector4>();
                mesh.GetUVs(channel, uvs);
                value.Append("uv").Append(channel).Append(':').Append(uvs.Count).Append(':');
                foreach (Vector4 uv in uvs)
                    value.Append(uv.ToString("R")).Append('|');
            }
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                value.Append("slot=").Append(slot).Append(";key=").Append(keys[slot]).Append(':');
                foreach (int index in mesh.GetTriangles(slot, true))
                    value.Append(index).Append(',');
                value.Append('|');
            }

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToString()));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static void ReleaseLease()
        {
            if (activeLeaseCount > 0)
                activeLeaseCount--;
            UnloadWhenUnused();
        }

        private static void UnloadWhenUnused()
        {
            // Keep the validated package cache warm while hybrid use is opted in.
            // Explicit opt-out still retires it as soon as the final lease is released.
            if (activeLeaseCount == 0 && !runtimeOptInEnabled)
                UnloadBundle();
        }

        private static void UnloadBundle()
        {
            AssetBundle oldBundle = bundle;
            bundle = null;
            catalog = null;
            bundleAssetNames = null;
            loadedBundlePath = null;
            if (oldBundle != null)
                oldBundle.Unload(true);
        }
    }
}
