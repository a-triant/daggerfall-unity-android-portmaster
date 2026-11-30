using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using DaggerfallWorkshop.Utility.AssetInjection;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded, opt-in runtime memory census.
    ///
    /// It answers one question: which owner holds the city and dungeon
    /// footprint? Each sample is a single log line with process, Unity,
    /// scene-object, asset and PortableRuntimeV2 cache counts. Nothing is
    /// allocated until DFU_MEMORY_CENSUS=1, no asset paths or names are
    /// logged, and the scan runs once per game transition instead of per
    /// frame.
    ///
    /// Triggers come from PortableRuntimeV2MemoryGovernor: one sample 30 s
    /// after startup, one 3 s after every exterior/interior transition, and
    /// one after a completed trim so the actual release can be measured.
    /// </summary>
    public static class PortableRuntimeV2MemoryCensus
    {
        private const string LogPrefix = "[PRV2 MEMC] ";
        private const string EnableVariable = "DFU_MEMORY_CENSUS";

        private static readonly bool enabled = EnableVariableValue();

        public static bool Enabled { get { return enabled; } }

        /// <summary>
        /// Short stable key for a renderer's object name: "DaggerfallMesh
        /// [ID=55000]" and "DaggerfallMesh [ID=55001]" are the same kind of
        /// draw, and the census only cares about kinds.
        /// </summary>
        private static string GroupKey(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
                return "?";
            int cut = objectName.IndexOfAny(NameSeparators);
            if (cut <= 0)
                cut = objectName.Length;
            if (cut > 24)
                cut = 24;
            return objectName.Substring(0, cut);
        }

        /// <summary>
        /// Kind of a visible renderer as "parent/name": the same DaggerfallMesh
        /// class is used both for the block's combined model node and for the
        /// individual props inside it, and only the parent tells them apart.
        /// </summary>
        private static string GroupPath(Transform transform)
        {
            if (transform == null)
                return "?";
            string own = GroupKey(transform.gameObject.name);
            Transform parent = transform.parent;
            if (parent == null)
                return own;
            return GroupKey(parent.gameObject.name) + "/" + own;
        }

        private static readonly char[] NameSeparators = { ' ', '(', '[', '<' };

        /// <summary>Top visible renderer kinds, "name:count" separated by commas.</summary>
        private static string DescribeVisibleGroups()
        {
            if (visibleGroupCounts == null || visibleGroupCounts.Count == 0)
                return "none";

            List<KeyValuePair<string, int>> ordered =
                new List<KeyValuePair<string, int>>(visibleGroupCounts);
            ordered.Sort(delegate(KeyValuePair<string, int> left, KeyValuePair<string, int> right)
            {
                int byCount = right.Value.CompareTo(left.Value);
                return byCount != 0 ? byCount : string.CompareOrdinal(left.Key, right.Key);
            });

            StringBuilder builder = new StringBuilder(96);
            int limit = Mathf.Min(VisibleGroupCount, ordered.Count);
            for (int i = 0; i < limit; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(ordered[i].Key).Append(':').Append(ordered[i].Value);
            }
            return builder.ToString();
        }

        private const int MaximumSamples = 200;
        private const int TopTextureCount = 8;
        private const int VisibleGroupCount = 8;
        private static Dictionary<string, int> visibleGroupCounts;
        private static int sampleCount;
        private static long cachedProcessId = -1L;

        internal static void SampleNow(string where)
        {
            if (!enabled)
                return;
            Sample(where);
        }

        public static void Schedule(MonoBehaviour host, string where, float delaySeconds)
        {
            if (!enabled || host == null || !host.isActiveAndEnabled)
                return;
            host.StartCoroutine(SampleAfter(where, delaySeconds));
        }

        private static IEnumerator SampleAfter(string where, float delaySeconds)
        {
            if (delaySeconds > 0f)
                yield return new WaitForSecondsRealtime(delaySeconds);
            // Let the transition frame finish before walking the scene.
            yield return null;
            try
            {
                Sample(where);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + "failed where=" + (where ?? "?") +
                    " error=" + exception.GetType().Name);
            }
        }

        private static void Sample(string where)
        {
            if (sampleCount >= MaximumSamples)
                return;
            sampleCount++;

            long rssKb = PortableRuntimeV2MemoryGovernor.ReadStatusKilobytes("VmRSS:");
            long hwmKb = PortableRuntimeV2MemoryGovernor.ReadStatusKilobytes("VmHWM:");
            // This device kernel is 4.4.189: /proc/self/status has no
            // RssAnon/RssFile fields at all, which is why the old counter
            // always reported anonMb=0. The anonymous share is therefore
            // summed from /proc/self/smaps (Anonymous per mapping) and the
            // file-backed share is the remainder of the same walk. VmRSS
            // minus that walk is the page block the 4.4 smaps code cannot
            // traverse (GPU/dma-buf), reported as invisMb.
            long smapsKb;
            long anonKb;
            ReadSmapsSplit(out smapsKb, out anonKb);
            long fileKb = smapsKb > anonKb ? smapsKb - anonKb : 0L;
            long invisKb = rssKb > smapsKb ? rssKb - smapsKb : 0L;
            long threads = PortableRuntimeV2MemoryGovernor.ReadStatusKilobytes("Threads:");
            long swapKb = PortableRuntimeV2MemoryGovernor.ReadStatusKilobytes("VmSwap:");
            long availableKb = PortableRuntimeV2MemoryGovernor.ReadMemAvailableKilobytes();
            float maxFrameMs = PortableRuntimeV2MemoryGovernor.TakeFrameMaxMs();

            Renderer[] allRenderers = Resources.FindObjectsOfTypeAll<Renderer>();
            int renderers = allRenderers.Length;
            int visibleRenderers = 0;
            int enabledRenderers = 0;
            int visibleDraws = 0;
            int distLt100 = 0;
            int dist100To300 = 0;
            int dist300To650 = 0;
            int distGt650 = 0;
            Camera mainCamera = Camera.main;
            Vector3 cameraPosition = mainCamera != null ? mainCamera.transform.position : Vector3.zero;
            // What the visible renderers actually are, grouped by object name.
            // The dungeon is draw-call bound, so the only useful question is
            // which objects make up the calls; a bare count cannot say that.
            if (visibleGroupCounts == null)
                visibleGroupCounts = new Dictionary<string, int>(32);
            else
                visibleGroupCounts.Clear();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer renderer = allRenderers[i];
                if (renderer == null)
                    continue;
                if (renderer.enabled)
                {
                    enabledRenderers++;
                    if (mainCamera != null)
                    {
                        float distance = Vector3.Distance(cameraPosition, renderer.bounds.center);
                        if (distance < 100f)
                            distLt100++;
                        else if (distance < 300f)
                            dist100To300++;
                        else if (distance < 650f)
                            dist300To650++;
                        else
                            distGt650++;
                    }
                }
                if (renderer.isVisible)
                {
                    visibleRenderers++;
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    Mesh mesh = filter != null ? filter.sharedMesh : null;
                    visibleDraws += mesh != null ? Mathf.Max(1, mesh.subMeshCount) : 1;
                    string key = GroupPath(renderer.transform);
                    int count;
                    visibleGroupCounts.TryGetValue(key, out count);
                    visibleGroupCounts[key] = count + 1;
                }
            }
            string visibleGroups = DescribeVisibleGroups();

            int cullOn = 0;
            int cullEligible = 0;
            int cullCulled = 0;
            int cullNear = 0;
            try
            {
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus cull =
                    PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.GetStatus();
                cullOn = cull.FeatureEnabled ? 1 : 0;
                cullEligible = cull.EligibleResidentRendererCount;
                cullCulled = cull.CurrentlyCulledCount;
                cullNear = cull.CurrentlyNearNotCulledCount;
            }
            catch
            {
            }

            int meshFilters = Resources.FindObjectsOfTypeAll<MeshFilter>().Length;
            int lights = 0;
            Light[] allLights = UnityEngine.Object.FindObjectsOfType<Light>();
            for (int i = 0; i < allLights.Length; i++)
            {
                Light light = allLights[i];
                if (light != null && light.enabled && light.isActiveAndEnabled)
                    lights++;
            }            int billboards = Resources.FindObjectsOfTypeAll<DaggerfallBillboard>().Length;
            int billboardBatches = Resources.FindObjectsOfTypeAll<DaggerfallBillboardBatch>().Length;
            int locations = Resources.FindObjectsOfTypeAll<DaggerfallLocation>().Length;
            Texture2D[] allTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
            int textures = allTextures.Length;
            PortableRuntimeV2TextureByteEstimator.Buckets textureBuckets =
                default(PortableRuntimeV2TextureByteEstimator.Buckets);
            for (int i = 0; i < allTextures.Length; i++)
                textureBuckets.Add(PortableRuntimeV2TextureByteEstimator.Estimate(allTextures[i]));
            StringBuilder topTextures = new StringBuilder(360);
            AppendTopTextures(topTextures, allTextures, TopTextureCount);
            if (string.Equals(where, "startup", StringComparison.Ordinal) && OwnersProbeEnabled)
                ProbeTopTextureOwners(allTextures);
            Mesh[] allMeshes = Resources.FindObjectsOfTypeAll<Mesh>();
            int meshes = allMeshes.Length;
            long meshVertices = 0L;
            long meshBytes = 0L;
            long meshNoTangentBytes = 0L;
            int meshReadable = 0;
            long meshReadableBytes = 0L;
            for (int i = 0; i < allMeshes.Length; i++)
            {
                Mesh mesh = allMeshes[i];
                if (mesh == null)
                    continue;
                long vertices;
                long bytes = EstimateMeshBytes(mesh, true, out vertices);
                meshBytes += bytes;
                meshVertices += vertices;
                meshNoTangentBytes += EstimateMeshBytes(mesh, false, out vertices);
                if (mesh.isReadable)
                {
                    meshReadable++;
                    meshReadableBytes += bytes;
                }
            }

            TerrainData[] allTerrains = Resources.FindObjectsOfTypeAll<TerrainData>();
            int terrainCount = allTerrains.Length;
            long terrainBytes = EstimateTerrainBytes(allTerrains);

            AudioClip[] allAudioClips = Resources.FindObjectsOfTypeAll<AudioClip>();
            int audioClips = allAudioClips.Length;
            long audioBytes = EstimateAudioBytes(allAudioClips);

            RenderTexture[] allRenderTextures = Resources.FindObjectsOfTypeAll<RenderTexture>();
            int renderTextures = allRenderTextures.Length;
            long renderTextureBytes = EstimateRenderTextureBytes(allRenderTextures);

            long graphicsDriverBytes = ReadGraphicsDriverBytes();
            long gcBytes = ReadManagedGcBytes();

            Material[] allMaterials = Resources.FindObjectsOfTypeAll<Material>();
            int materials = allMaterials.Length;

            // Name what each load leaves behind. The DFU caches are already
            // emptied at that point, so anything new here is created outside
            // them and survives UnloadUnusedAssets; without a name the next
            // change would be a guess.
            LogNewObjects(where, allMaterials, allTextures, allMeshes, allRenderers);

            // Cached user-interface windows: the HUD is always one window, so a
            // value that stays at one after a menu closes means the window was
            // released rather than kept on the stack.
            int uiWindows = 0;
            try
            {
                DaggerfallWorkshop.Game.DaggerfallUI ui =
                    DaggerfallWorkshop.Game.DaggerfallUI.Instance;
                if (ui != null && ui.UserInterfaceManager != null)
                    uiWindows = ui.UserInterfaceManager.WindowCount;
            }
            catch
            {
            }

            int bundles = 0;
            try
            {
                foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
                    if (bundle != null)
                        bundles++;
            }
            catch
            {
            }

            int matCache = 0;
            int atlasMats = 0;
            int meshCache = 0;
            int meshCacheMeshes = 0;
            long atlasTextureBytes = 0;
            long meshCacheBytes = 0;
            try
            {
                DaggerfallUnity unity = DaggerfallUnity.Instance;
                if (unity != null)
                {
                    if (unity.MaterialReader != null)
                    {
                        matCache = unity.MaterialReader.CachedMaterialCount;
                        atlasMats = unity.MaterialReader.CachedAtlasMaterialCount;
                        atlasTextureBytes = unity.MaterialReader.EstimatedAtlasTextureBytes;
                    }
                    if (unity.MeshReader != null)
                    {
                        meshCache = unity.MeshReader.CachedModelCount;
                        meshCacheBytes = unity.MeshReader.EstimatedModelDataBytes;
                        meshCacheMeshes = unity.MeshReader.CachedMeshCount;
                    }
                }
            }
            catch
            {
            }

            int farMeshes = 0;
            long farMeshBytes = 0;
            long farManagedBytes = 0;
            int farPackLoaded = 0;
            int farPayloads = 0;
            int farValidated = 0;
            int farGeometries = 0;
            int farMappings = 0;
            int farSourceMap = 0;
            int farDecoded = 0;
            int farMappingCache = 0;
            int farIndexStreams = 0;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES
            try
            {
                farMeshes = PortableRuntimeV2RuntimeCookerPoc.FarMeshCacheCount;
                farMeshBytes = PortableRuntimeV2RuntimeCookerPoc.FarMeshCacheBytes;
                string farRoot = PortableRuntimeV2RuntimeCookerPoc.FarSharedCacheRoot;
                PortableRuntimeV2FarPackStore.FarPackCensus pack;
                if (PortableRuntimeV2FarPackStore.TryPeekCensus(farRoot, out pack))
                {
                    farPackLoaded = 1;
                    farPayloads = pack.Payloads;
                    farValidated = pack.Validated;
                    farGeometries = pack.Geometries;
                    farMappings = pack.Mappings;
                    farSourceMap = pack.SourceMap;
                    farDecoded = pack.Decoded;
                    farMappingCache = pack.MappingCache;
                    farIndexStreams = pack.IndexStreams;
                    farManagedBytes = pack.EstimatedManagedBytes;
                }
            }
            catch
            {
            }
#endif

            var line = new StringBuilder(512);
            line.Append(LogPrefix)
                .Append("where=").Append(where ?? "?")
                .Append(" t=").Append(Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture))
                .Append(" frame=").Append(Time.frameCount.ToString(CultureInfo.InvariantCulture))
                .Append(" pid=").Append(ProcessId.ToString(CultureInfo.InvariantCulture))
                .Append(" rssMb=").Append(MbFromKb(rssKb))
                .Append(" hwmMb=").Append(MbFromKb(hwmKb))
                .Append(" availMb=").Append(MbFromKb(availableKb))
                .Append(" pressure=").Append(PortableRuntimeV2MemoryGovernor.IsUnderPressure ? "1" : "0")
                .Append(" maxFrameMs=").Append(maxFrameMs.ToString("F0", CultureInfo.InvariantCulture))
                .Append(" anonMb=").Append(MbFromKb(anonKb))
                .Append(" fileMb=").Append(MbFromKb(fileKb))
                .Append(" smapsMb=").Append(MbFromKb(smapsKb))
                .Append(" invisMb=").Append(MbFromKb(invisKb))
                .Append(" swapMb=").Append(MbFromKb(swapKb))
                .Append(" swapFreeMb=").Append(MbFromKb(
                    PortableRuntimeV2MemoryGovernor.ReadSwapFreeKilobytes()))
                .Append(" threads=").Append(threads.ToString(CultureInfo.InvariantCulture))
                .Append(" unityAllocMb=").Append(Mb(Profiler.GetTotalAllocatedMemoryLong()))
                .Append(" unityReservedMb=").Append(Mb(Profiler.GetTotalReservedMemoryLong()))
                .Append(" unityUnusedMb=").Append(Mb(Profiler.GetTotalUnusedReservedMemoryLong()))
                .Append(" texMb=").Append(Mb((long)Texture.currentTextureMemory))
                .Append(" texDesiredMb=").Append(Mb((long)Texture.desiredTextureMemory))
                .Append(" monoUsedMb=").Append(Mb(Profiler.GetMonoUsedSizeLong()))
                .Append(" monoHeapMb=").Append(Mb(Profiler.GetMonoHeapSizeLong()))
                .Append(" renderers=").Append(renderers.ToString(CultureInfo.InvariantCulture))
                .Append(" visibleRenderers=").Append(visibleRenderers.ToString(CultureInfo.InvariantCulture))
                .Append(" visibleDraws=").Append(visibleDraws.ToString(CultureInfo.InvariantCulture))
                .Append(" visibleGroups=").Append(visibleGroups)
                .Append(" enabledRenderers=").Append(enabledRenderers.ToString(CultureInfo.InvariantCulture))
                .Append(" distLt100=").Append(distLt100.ToString(CultureInfo.InvariantCulture))
                .Append(" dist100To300=").Append(dist100To300.ToString(CultureInfo.InvariantCulture))
                .Append(" dist300To650=").Append(dist300To650.ToString(CultureInfo.InvariantCulture))
                .Append(" distGt650=").Append(distGt650.ToString(CultureInfo.InvariantCulture))
                .Append(" cullOn=").Append(cullOn.ToString(CultureInfo.InvariantCulture))
                .Append(" cullEligible=").Append(cullEligible.ToString(CultureInfo.InvariantCulture))
                .Append(" cullCulled=").Append(cullCulled.ToString(CultureInfo.InvariantCulture))
                .Append(" cullNear=").Append(cullNear.ToString(CultureInfo.InvariantCulture))
                .Append(" meshFilters=").Append(meshFilters.ToString(CultureInfo.InvariantCulture))
                .Append(" lights=").Append(lights.ToString(CultureInfo.InvariantCulture))
                .Append(" billboards=").Append(billboards.ToString(CultureInfo.InvariantCulture))
                .Append(" billboardBatches=").Append(billboardBatches.ToString(CultureInfo.InvariantCulture))
                .Append(" locations=").Append(locations.ToString(CultureInfo.InvariantCulture))
                .Append(" uiWindows=").Append(uiWindows.ToString(CultureInfo.InvariantCulture))
                .Append(" textures=").Append(textures.ToString(CultureInfo.InvariantCulture))
                .Append(" meshes=").Append(meshes.ToString(CultureInfo.InvariantCulture))
                .Append(" materials=").Append(materials.ToString(CultureInfo.InvariantCulture))
                .Append(" bbMatShared=").Append(TextureReplacement.BillboardMaterialSharedCount.ToString(CultureInfo.InvariantCulture))
                .Append(" bbMatHits=").Append(TextureReplacement.BillboardMaterialHits.ToString(CultureInfo.InvariantCulture))
                .Append(" bbMatNew=").Append(TextureReplacement.BillboardMaterialMisses.ToString(CultureInfo.InvariantCulture))
                .Append(" bundles=").Append(bundles.ToString(CultureInfo.InvariantCulture))
                .Append(" matCache=").Append(matCache.ToString(CultureInfo.InvariantCulture))
                .Append(" matMiss=").Append(MaterialReader.MaterialCacheMisses.ToString(CultureInfo.InvariantCulture))
                .Append(" atlasMats=").Append(atlasMats.ToString(CultureInfo.InvariantCulture))
                .Append(" meshCache=").Append(meshCache.ToString(CultureInfo.InvariantCulture))
                .Append(" meshCacheMeshes=").Append(meshCacheMeshes.ToString(CultureInfo.InvariantCulture))
                .Append(" astcBlobs=").Append(PortableRuntimeV2AstcProbe.CachedBlobCount.ToString(CultureInfo.InvariantCulture))
                .Append(" astcBlobKb=").Append(Kb(PortableRuntimeV2AstcProbe.CachedBlobBytes))
                .Append(" farMeshes=").Append(farMeshes.ToString(CultureInfo.InvariantCulture))
                .Append(" farMeshKb=").Append(Kb(farMeshBytes))
                .Append(" farPack=").Append(farPackLoaded.ToString(CultureInfo.InvariantCulture))
                .Append(" farPayloads=").Append(farPayloads.ToString(CultureInfo.InvariantCulture))
                .Append(" farValidated=").Append(farValidated.ToString(CultureInfo.InvariantCulture))
                .Append(" farGeoms=").Append(farGeometries.ToString(CultureInfo.InvariantCulture))
                .Append(" farMappings=").Append(farMappings.ToString(CultureInfo.InvariantCulture))
                .Append(" farSource=").Append(farSourceMap.ToString(CultureInfo.InvariantCulture))
                .Append(" farDecoded=").Append(farDecoded.ToString(CultureInfo.InvariantCulture))
                .Append(" farMapCache=").Append(farMappingCache.ToString(CultureInfo.InvariantCulture))
                .Append(" farIndexStreams=").Append(farIndexStreams.ToString(CultureInfo.InvariantCulture))
                .Append(" arrayPages=").Append(PortableRuntimeV2RdbArrayPageResourceCache.ActivePageCount.ToString(CultureInfo.InvariantCulture))
                .Append(" arrayOwners=").Append(PortableRuntimeV2RdbArrayPageResourceCache.ActiveOwnerCount.ToString(CultureInfo.InvariantCulture))
                .Append(" arrayKb=").Append(Kb(PortableRuntimeV2RdbArrayPageResourceCache.ActiveEstimatedBytes))
                .Append(" rdbPages=").Append(PortableRuntimeV2RdbRuntimeArrayProvider.ActivePageCount.ToString(CultureInfo.InvariantCulture))
                .Append(" rdbSlices=").Append(PortableRuntimeV2RdbRuntimeArrayProvider.ActiveSliceCount.ToString(CultureInfo.InvariantCulture))
                .Append(" farPending=").Append(PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount.ToString(CultureInfo.InvariantCulture))
                .Append(" farLive=").Append(PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount.ToString(CultureInfo.InvariantCulture))
                .Append(" atlasTexMb=").Append(Mb(atlasTextureBytes))
                .Append(" meshCacheMb=").Append(Mb(meshCacheBytes))
                .Append(" farManagedMb=").Append(Mb(farManagedBytes))
                .Append(" texSmall=").Append(textureBuckets.Small.ToString(CultureInfo.InvariantCulture))
                .Append(" tex1To4=").Append(textureBuckets.OneToFour.ToString(CultureInfo.InvariantCulture))
                .Append(" tex4To16=").Append(textureBuckets.FourToSixteen.ToString(CultureInfo.InvariantCulture))
                .Append(" texLarge=").Append(textureBuckets.Large.ToString(CultureInfo.InvariantCulture))
                .Append(" texSmallKb=").Append(Kb(textureBuckets.SmallBytes))
                .Append(" tex1To4Kb=").Append(Kb(textureBuckets.OneToFourBytes))
                .Append(" tex4To16Kb=").Append(Kb(textureBuckets.FourToSixteenBytes))
                .Append(" texLargeKb=").Append(Kb(textureBuckets.LargeBytes))
                .Append(" texBytesTotal=").Append(textureBuckets.TotalBytes.ToString(CultureInfo.InvariantCulture))
                .Append(" meshMb=").Append(Mb(meshBytes))
                .Append(" meshNoTangentMb=").Append(Mb(meshNoTangentBytes))
                .Append(" meshVerts=").Append(meshVertices.ToString(CultureInfo.InvariantCulture))
                .Append(" meshReadable=").Append(meshReadable.ToString(CultureInfo.InvariantCulture))
                .Append(" meshReadableMb=").Append(Mb(meshReadableBytes))
                .Append(" terrainCount=").Append(terrainCount.ToString(CultureInfo.InvariantCulture))
                .Append(" terrainMb=").Append(Mb(terrainBytes))
                .Append(" audioClips=").Append(audioClips.ToString(CultureInfo.InvariantCulture))
                .Append(" audioMb=").Append(Mb(audioBytes))
                .Append(" renderTextures=").Append(renderTextures.ToString(CultureInfo.InvariantCulture))
                .Append(" renderTexMb=").Append(Mb(renderTextureBytes))
                .Append(" gfxDriverMb=").Append(Mb(graphicsDriverBytes))
                .Append(" gcMb=").Append(Mb(gcBytes));

            Debug.Log(line.ToString());

            Debug.Log("[PRV2 MEMC TOP] where=" + (where ?? "?") + " t=" +
                Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) +
                " " + topTextures.ToString());

            if (allRenderTextures.Length > 0)
            {
                StringBuilder rtList = new StringBuilder(240);
                AppendTopRenderTextures(rtList, allRenderTextures, TopTextureCount);
                Debug.Log("[PRV2 MEMC RT] where=" + (where ?? "?") + " t=" +
                    Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) +
                    " " + rtList.ToString());
            }
        }

        /// <summary>
        /// Bounded top-N list by estimated surface bytes. The main census only
        /// reports buckets, which cannot say whose 5 MB surfaces they are; this
        /// names the largest ones so an atlas, a light map or a render target
        /// can be told apart without guessing. Names are set by the atlas
        /// builder; runtime textures without a name stay "unnamed".
        /// </summary>
        private const int MaxNewObjectLog = 10;
        private static HashSet<int> knownMaterialIds;
        private static HashSet<int> knownTextureIds;
        private static HashSet<int> knownMeshIds;

        /// <summary>
        /// Bounded diff of Unity objects between census samples. The DFU caches
        /// are emptied at every load, so an object that appears after a load and
        /// is still present at the next sample is held by something outside
        /// those caches. Logging its name (and the renderer that uses a
        /// material) is what turns "memory grows" into a named owner.
        /// </summary>
        private static void LogNewObjects(string where, Material[] materials,
            Texture2D[] textures, Mesh[] meshes, Renderer[] renderers)
        {            if (materials == null)
                return;

            bool baseline = knownMaterialIds != null;
            if (!baseline)
            {
                knownMaterialIds = new HashSet<int>();
                knownTextureIds = new HashSet<int>();
                knownMeshIds = new HashSet<int>();
            }

            Dictionary<int, string> owners = null;
            if (baseline && renderers != null)
            {
                owners = new Dictionary<int, string>(renderers.Length);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                        continue;
                    // sharedMaterials allocates a copy per call; the singular
                    // property does not and covers the first submesh, which is
                    // enough to name the owner of a material.
                    Material material = renderer.sharedMaterial;
                    if (material == null)
                        continue;
                    int id = material.GetInstanceID();
                    if (!owners.ContainsKey(id))
                        owners[id] = renderer.gameObject != null ? renderer.gameObject.name : "?";
                }
            }

            int newMaterials = 0;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                    continue;
                int id = material.GetInstanceID();
                if (!knownMaterialIds.Add(id) || !baseline)
                    continue;
                newMaterials++;
                if (newMaterials > MaxNewObjectLog)
                    continue;
                string owner = "none";
                if (owners != null)
                {
                    string found;
                    if (owners.TryGetValue(id, out found))
                        owner = found;
                }
                if (owner == "none" && OwnersProbeEnabled && !materialHolderProbeDone)
                {
                    /* Latch on the first probe.  The per-sample counter used
                     * to re-run the all-assembly reflection walk until three
                     * new materials appeared in one sample, so a steady trickle
                     * repeated it for the whole census window. */
                    owner = FindMaterialHolder(material);
                    materialHolderProbeDone = true;
                }
                string shaderName = material.shader != null ? material.shader.name : "?";
                int shaderCount;
                newMaterialByShader.TryGetValue(shaderName, out shaderCount);
                newMaterialByShader[shaderName] = shaderCount + 1;
                Debug.Log("[PRV2 MEMC NEW] where=" + where + " kind=material name=" +
                    (string.IsNullOrEmpty(material.name) ? "unnamed" : material.name) +
                    " shader=" + (material.shader != null ? material.shader.name : "?") +
                    " owner=" + owner);
            }

            int newTextures = 0;
            for (int i = 0; i < textures.Length; i++)
            {
                Texture2D texture = textures[i];
                if (texture == null)
                    continue;
                int id = texture.GetInstanceID();
                if (!knownTextureIds.Add(id) || !baseline)
                    continue;
                newTextures++;
                if (newTextures <= MaxNewObjectLog)
                {
                    string textureName = string.IsNullOrEmpty(texture.name) ? "unnamed" : texture.name;
                    int textureCount;
                    string textureKey = textureName + ":" + texture.format + ":" + texture.width + "x" + texture.height;
                    newTextureByKey.TryGetValue(textureKey, out textureCount);
                    newTextureByKey[textureKey] = textureCount + 1;
                }
                if (newTextures > MaxNewObjectLog)
                    continue;
                string textureOwner = "unowned";
                if (!textureHolderProbeDone)
                {
                    textureOwner = FindTextureMaterialOwner(texture);
                    textureHolderProbeDone = true;
                }
                Debug.Log("[PRV2 MEMC NEW] where=" + where + " kind=texture name=" +
                    (string.IsNullOrEmpty(texture.name) ? "unnamed" : texture.name) +
                    " size=" + texture.width + "x" + texture.height +
                    " fmt=" + texture.format +
                    " kb=" + Kb(PortableRuntimeV2TextureByteEstimator.Estimate(texture)) +
                    " owner=" + textureOwner);
            }

            int newMeshes = 0;
            for (int i = 0; i < meshes.Length; i++)
            {
                Mesh mesh = meshes[i];
                if (mesh == null)
                    continue;
                int id = mesh.GetInstanceID();
                if (!knownMeshIds.Add(id) || !baseline)
                    continue;
                newMeshes++;
                if (newMeshes > MaxNewObjectLog)
                    continue;
                long vertices;
                long bytes = EstimateMeshBytes(mesh, true, out vertices);
                string meshOwner = "unowned";
                if (OwnersProbeEnabled && !meshHolderProbeDone)
                {
                    /* One reflection walk, then latch; see the material probe. */
                    meshOwner = FindObjectHolder(mesh, "mesh");
                    meshHolderProbeDone = true;
                }
                Debug.Log("[PRV2 MEMC NEW] where=" + where + " kind=mesh name=" +
                    (string.IsNullOrEmpty(mesh.name) ? "unnamed" : mesh.name) +
                    " verts=" + vertices + " kb=" + Kb(bytes) +
                    " owner=" + meshOwner);
                string meshKey = string.IsNullOrEmpty(mesh.name) ? "unnamed" : mesh.name;
                int meshCount;
                newMeshByName.TryGetValue(meshKey, out meshCount);
                newMeshByName[meshKey] = meshCount + 1;
            }

            if (baseline)
                Debug.Log("[PRV2 MEMC NEWSUM] where=" + where +
                    " materials=" + newMaterials +
                    " textures=" + newTextures +
                    " meshes=" + newMeshes +
                    " | shaders=" + TopCounts(newMaterialByShader, 4) +
                    " | tex=" + TopCounts(newTextureByKey, 4) +
                    " | meshNames=" + TopCounts(newMeshByName, 4));
        }

        private static void AppendTopTextures(StringBuilder builder, Texture2D[] textures, int count)
        {
            if (builder == null || textures == null || textures.Length == 0 || count <= 0)
                return;

            int[] bestIndex = new int[count];
            long[] bestBytes = new long[count];
            for (int slot = 0; slot < count; slot++)
            {
                bestIndex[slot] = -1;
                bestBytes[slot] = -1L;
            }

            for (int i = 0; i < textures.Length; i++)
            {
                Texture2D texture = textures[i];
                if (texture == null)
                    continue;
                long bytes = PortableRuntimeV2TextureByteEstimator.Estimate(texture);
                if (bytes <= 0L)
                    continue;

                for (int slot = 0; slot < count; slot++)
                {
                    if (bytes <= bestBytes[slot])
                        continue;
                    for (int move = count - 1; move > slot; move--)
                    {
                        bestIndex[move] = bestIndex[move - 1];
                        bestBytes[move] = bestBytes[move - 1];
                    }
                    bestIndex[slot] = i;
                    bestBytes[slot] = bytes;
                    break;
                }
            }

            for (int slot = 0; slot < count; slot++)
            {
                if (bestIndex[slot] < 0)
                    break;
                Texture2D texture = textures[bestIndex[slot]];
                if (slot > 0)
                    builder.Append(',');
                builder.Append(string.IsNullOrEmpty(texture.name) ? "unnamed" : texture.name);
                builder.Append(':').Append(texture.width).Append('x').Append(texture.height);
                builder.Append(':').Append(texture.format.ToString());
                builder.Append(':').Append(Kb(bestBytes[slot])).Append("kb");
                if (string.IsNullOrEmpty(texture.name))
                    builder.Append(":h=").Append(texture.hideFlags.ToString());
            }
        }

        private static bool ownerProbeDone;
        private static int ownersProbeState = -1;
        private static bool materialHolderProbeDone;
        private static bool textureHolderProbeDone;
        private static bool meshHolderProbeDone;
        private static readonly Dictionary<string, int> newMaterialByShader = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> newTextureByKey = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> newMeshByName = new Dictionary<string, int>();

        /// <summary>
        /// Owner attribution allocates reflection caches and forces Unity to
        /// walk every material and behaviour, which measurably inflates the
        /// managed heap (about 30 MB in ). It is therefore a separate
        /// opt-in on top of the census: DFU_MEMC_OWNERS=1.
        /// </summary>
        private static bool OwnersProbeEnabled
        {
            get
            {
                if (ownersProbeState < 0)
                {
                    try
                    {
                        ownersProbeState = string.Equals(
                            Environment.GetEnvironmentVariable("DFU_MEMC_OWNERS"),
                            "1",
                            StringComparison.Ordinal) ? 1 : 0;
                    }
                    catch (Exception)
                    {
                        ownersProbeState = 0;
                    }
                }
                return ownersProbeState == 1;
            }
        }

        /// <summary>
        /// One-shot attribution for the largest unnamed textures: who keeps
        /// them alive. Materials are checked first; anything not referenced by
        /// a material is looked up through Texture/Texture2D fields of live
        /// MonoBehaviours. Diagnostic only, runs once, bounded to four targets.
        /// </summary>
        private static void ProbeTopTextureOwners(Texture2D[] textures)
        {
            if (ownerProbeDone || textures == null || textures.Length == 0)
                return;
            ownerProbeDone = true;

            try
            {
                int[] bestIndex = new int[4];
                long[] bestBytes = new long[4];
                for (int slot = 0; slot < bestIndex.Length; slot++)
                {
                    bestIndex[slot] = -1;
                    bestBytes[slot] = -1L;
                }

                for (int i = 0; i < textures.Length; i++)
                {
                    Texture2D texture = textures[i];
                    if (texture == null || !string.IsNullOrEmpty(texture.name))
                        continue;
                    long bytes = PortableRuntimeV2TextureByteEstimator.Estimate(texture);
                    if (bytes < (1024L * 1024L))
                        continue;
                    for (int slot = 0; slot < bestIndex.Length; slot++)
                    {
                        if (bytes <= bestBytes[slot])
                            continue;
                        for (int move = bestIndex.Length - 1; move > slot; move--)
                        {
                            bestIndex[move] = bestIndex[move - 1];
                            bestBytes[move] = bestBytes[move - 1];
                        }
                        bestIndex[slot] = i;
                        bestBytes[slot] = bytes;
                        break;
                    }
                }

                Material[] materials = null;
                MonoBehaviour[] behaviours = null;
                Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>(64);

                for (int slot = 0; slot < bestIndex.Length; slot++)
                {
                    if (bestIndex[slot] < 0)
                        break;
                    Texture2D target = textures[bestIndex[slot]];
                    string owner = "unowned";

                    if (materials == null)
                        materials = Resources.FindObjectsOfTypeAll<Material>();
                    for (int i = 0; i < materials.Length && owner == "unowned"; i++)
                    {
                        Material material = materials[i];
                        if (material == null)
                            continue;
                        if (!ReferenceEquals(material.mainTexture, target))
                            continue;
                        owner = "material=" + material.name + FindMaterialOwner(material);
                    }

                    if (owner == "unowned")
                        owner = FindImageOwner(target);

                    if (owner == "unowned")
                    {
                        if (behaviours == null)
                            behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
                        owner = FindFieldOwner(behaviours, target, fieldCache);
                    }

                    Debug.Log("[PRV2 MEMC OWN] " + target.width.ToString() + "x" +
                        target.height.ToString() + " " + target.format.ToString() +
                        " kb=" + Kb(bestBytes[slot]).ToString() + " " + owner);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PRV2 MEMC OWN] probe failed: " + exception.GetType().Name);
            }
        }

        private static string FindMaterialOwner(Material material)
        {
            try
            {
                Renderer[] renderers = Resources.FindObjectsOfTypeAll<Renderer>();
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                        continue;
                    Material[] shared = renderer.sharedMaterials;
                    for (int m = 0; m < shared.Length; m++)
                    {
                        if (ReferenceEquals(shared[m], material))
                            return " renderer=" + renderer.gameObject.name;
                    }
                }
            }
            catch (Exception)
            {
            }
            return string.Empty;
        }

        private static string FindImageOwner(Texture2D target)
        {
            try
            {
                UnityEngine.UI.Image[] images = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Image>();
                for (int i = 0; i < images.Length; i++)
                {
                    UnityEngine.UI.Image image = images[i];
                    if (image == null || image.sprite == null || image.sprite.texture == null)
                        continue;
                    if (!ReferenceEquals(image.sprite.texture, target))
                        continue;
                    return "image=" + image.sprite.name + " obj=" + image.gameObject.name;
                }
            }
            catch (Exception)
            {
            }
            return "unowned";
        }

        /// <summary>
        /// Names the owner of a Material that no renderer uses. Instance fields
        /// of live behaviours are checked first (a component that keeps the
        /// material in a field), then static fields of every loaded type (a
        /// cache or registry that survives the load). Opt-in behind
        /// DFU_MEMC_OWNERS because reflection over all types is not free.
        /// </summary>
        /// <summary>
        /// Names the material that uses a texture as its main map. Cheap and
        /// safe: it walks the loaded materials once per target, no reflection.
        /// A texture with no material is held somewhere else and says so.
        /// </summary>
        private static string FindTextureMaterialOwner(Texture texture)
        {
            try
            {
                Material[] materials = Resources.FindObjectsOfTypeAll<Material>();
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                        continue;
                    Texture main = material.mainTexture;
                    if (!ReferenceEquals(main, texture))
                        continue;
                    string name = string.IsNullOrEmpty(material.name) ? "unnamed" : material.name;
                    string shader = material.shader != null ? material.shader.name : "?";
                    return "material=" + name + " shader=" + shader;
                }
            }
            catch (Exception)
            {
            }
            return "no-material";
        }

        private static string FindMaterialHolder(Material target)
        {
            return FindObjectHolder(target, "material");
        }

        private static string FindObjectHolder(UnityEngine.Object target, string kind)
        {
            try
            {
                MonoBehaviour[] behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length && i < 2500; i++)
                {
                    MonoBehaviour behaviour = behaviours[i];
                    if (behaviour == null)
                        continue;
                    FieldInfo[] fields = behaviour.GetType().GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    for (int f = 0; f < fields.Length; f++)
                    {
                        object value;
                        try { value = fields[f].GetValue(behaviour); }
                        catch (Exception) { continue; }
                        string nested = FindInContainer(value, target);
                        if (nested != null)
                            return "field=" + behaviour.GetType().Name + "." + fields[f].Name +
                                nested + " obj=" + behaviour.gameObject.name;
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int a = 0; a < assemblies.Length; a++)
                {
                    Type[] types;
                    try { types = assemblies[a].GetTypes(); }
                    catch (Exception) { continue; }
                    for (int t = 0; t < types.Length; t++)
                    {
                        FieldInfo[] fields;
                        try
                        {
                            fields = types[t].GetFields(
                                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        }
                        catch (Exception) { continue; }
                        for (int f = 0; f < fields.Length; f++)
                        {
                            object value;
                            try { value = fields[f].GetValue(null); }
                            catch (Exception) { continue; }
                            string nested = FindInContainer(value, target);
                            if (nested != null)
                                return "static=" + types[t].Name + "." + fields[f].Name + nested;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return "unowned";
        }

        private static string TopCounts(Dictionary<string, int> counts, int take)
        {
            if (counts == null || counts.Count == 0)
                return "-";
            var list = new List<KeyValuePair<string, int>>(counts);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var text = new StringBuilder(160);
            for (int i = 0; i < list.Count && i < take; i++)
            {
                if (i > 0)
                    text.Append(',');
                text.Append(list[i].Key).Append(':').Append(list[i].Value);
            }
            return text.ToString();
        }

        private static string FindInContainer(object value, UnityEngine.Object target)
        {            if (value == null)
                return null;
            if (ReferenceEquals(value, target))
                return "";

            try
            {
                Array array = value as Array;
                if (array != null)
                {
                    int limit = array.Length < 512 ? array.Length : 512;
                    for (int i = 0; i < limit; i++)
                        if (ReferenceEquals(array.GetValue(i), target))
                            return "[" + i + "]";
                    return null;
                }

                System.Collections.IDictionary dictionary = value as System.Collections.IDictionary;
                if (dictionary != null)
                {
                    int seen = 0;
                    foreach (System.Collections.DictionaryEntry entry in dictionary)
                    {
                        if (++seen > 512)
                            break;
                        if (ReferenceEquals(entry.Value, target))
                            return "[key=" + entry.Key + "]";
                    }
                    return null;
                }

                string text = value as string;
                if (text != null)
                    return null;

                System.Collections.IEnumerable sequence = value as System.Collections.IEnumerable;
                if (sequence != null)
                {
                    int seen = 0;
                    foreach (object item in sequence)
                    {
                        int index = seen++;
                        if (index > 512)
                            break;
                        if (ReferenceEquals(item, target))
                            return "[" + index + "]";
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static string FindFieldOwner(
            MonoBehaviour[] behaviours, Texture2D target, Dictionary<Type, FieldInfo[]> cache)        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null)
                    continue;

                Type type = behaviour.GetType();
                FieldInfo[] fields;
                if (!cache.TryGetValue(type, out fields))
                {
                    FieldInfo[] all = type.GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    List<FieldInfo> textureFields = new List<FieldInfo>(2);
                    for (int f = 0; f < all.Length; f++)
                    {
                        if (typeof(Texture).IsAssignableFrom(all[f].FieldType) ||
                            typeof(Sprite).IsAssignableFrom(all[f].FieldType))
                            textureFields.Add(all[f]);
                    }
                    fields = textureFields.ToArray();
                    cache[type] = fields;
                }

                for (int f = 0; f < fields.Length; f++)
                {
                    object value;
                    try
                    {
                        value = fields[f].GetValue(behaviour);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (value is Sprite)
                    {
                        Sprite sprite = (Sprite)value;
                        if (ReferenceEquals(sprite.texture, target))
                            return "sprite=" + type.Name + "." + fields[f].Name +
                                " obj=" + behaviour.gameObject.name;
                        continue;
                    }
                    if (ReferenceEquals(value, target))
                        return "field=" + type.Name + "." + fields[f].Name +
                            " obj=" + behaviour.gameObject.name;
                }
            }
            return "unowned";
        }

        private static void AppendTopRenderTextures(
            StringBuilder builder, RenderTexture[] textures, int count)
        {
            if (builder == null || textures == null || textures.Length == 0 || count <= 0)
                return;

            int written = 0;
            for (int i = 0; i < textures.Length && written < count; i++)
            {
                RenderTexture texture = textures[i];
                if (texture == null)
                    continue;
                long pixels = (long)texture.width * texture.height *
                    Math.Max(1, texture.volumeDepth);
                long bytes = pixels * 4L;
                if (texture.depth > 0)
                    bytes += pixels * (texture.depth / 8);
                if (bytes <= 0L)
                    continue;
                if (written > 0)
                    builder.Append(',');
                builder.Append(string.IsNullOrEmpty(texture.name) ? "unnamed" : texture.name);
                builder.Append(':').Append(texture.width).Append('x').Append(texture.height);
                builder.Append(':').Append(texture.format.ToString());
                builder.Append(':').Append(Kb(bytes)).Append("kb");
                written++;
            }
        }

        /// <summary>
        /// One /proc/self/smaps pass: total resident kilobytes and the
        /// anonymous share. File.ReadAllLines is the path this build already
        /// proved on the device (the governor's mapping breakdown uses it),
        /// so the counter reuses it instead of a second file API.
        /// </summary>
        private static void ReadSmapsSplit(out long residentKb, out long anonymousKb)
        {
            residentKb = 0L;
            anonymousKb = 0L;
            try
            {
                string[] lines = System.IO.File.ReadAllLines("/proc/self/smaps");
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.StartsWith("Rss:", StringComparison.Ordinal))
                        residentKb += SmapsKilobytes(line);
                    else if (line.StartsWith("Anonymous:", StringComparison.Ordinal))
                        anonymousKb += SmapsKilobytes(line);
                }
            }
            catch (Exception)
            {
                residentKb = 0L;
                anonymousKb = 0L;
            }
        }

        private static long SmapsKilobytes(string line)
        {
            int colon = line.IndexOf(':');
            if (colon < 0)
                return 0L;
            int start = colon + 1;
            int end = start;
            while (end < line.Length && (line[end] == ' ' || line[end] == '\t'))
                end++;
            start = end;
            while (end < line.Length && line[end] >= '0' && line[end] <= '9')
                end++;
            long value;
            if (end == start)
                return 0L;
            return long.TryParse(line.Substring(start, end - start),
                NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : 0L;
        }

        private static long ProcessId
        {
            get
            {
                if (cachedProcessId < 0L)
                {
                    try
                    {
                        cachedProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;
                    }
                    catch (Exception)
                    {
                        cachedProcessId = 0L;
                    }
                }
                return cachedProcessId;
            }
        }

        private static long Mb(long bytes)
        {            return bytes / (1024 * 1024);
        }

        private static long MbFromKb(long kilobytes)
        {
            return kilobytes / 1024;
        }

        private static long Kb(long bytes)
        {
            return bytes / 1024;
        }

        private static long EstimateMeshBytes(Mesh[] meshes)
        {
            long total = 0;
            long vertices;
            if (meshes == null)
                return 0;
            for (int i = 0; i < meshes.Length; i++)
                total += EstimateMeshBytes(meshes[i], true, out vertices);
            return total;
        }

        /// <summary>
        /// Estimated GPU bytes for one mesh. When includeTangents is false the
        /// tangent stream is skipped, which is exactly the saving obtained by
        /// building meshes without tangents.
        /// </summary>
        private static long EstimateMeshBytes(Mesh mesh, bool includeTangents, out long vertices)
        {
            vertices = 0L;
            if (mesh == null)
                return 0L;

            try
            {
                int stride = EstimateVertexStride(mesh, includeTangents);
                vertices = mesh.vertexCount;
                long indices = 0L;
                int indexBytes = mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2;
                int subMeshes = mesh.subMeshCount;
                for (int subMesh = 0; subMesh < subMeshes; subMesh++)
                    indices += (long)mesh.GetIndexCount(subMesh) * indexBytes;
                return vertices * stride + indices;
            }
            catch
            {
                return 0L;
            }
        }

        private static int EstimateVertexStride(Mesh mesh, bool includeTangents)
        {
            try
            {
                VertexAttributeDescriptor[] attributes = mesh.GetVertexAttributes();
                int stride = 0;
                for (int i = 0; i < attributes.Length; i++)
                {
                    if (!includeTangents && attributes[i].attribute == VertexAttribute.Tangent)
                        continue;
                    stride += VertexFormatBytes(attributes[i].format) * attributes[i].dimension;
                }
                return stride > 0 ? stride : 36;
            }
            catch
            {
                return 36;
            }
        }

        private static int VertexFormatBytes(VertexAttributeFormat format)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                case VertexAttributeFormat.UInt32:
                case VertexAttributeFormat.SInt32:
                    return 4;
                case VertexAttributeFormat.Float16:
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.UInt16:
                case VertexAttributeFormat.SInt16:
                    return 2;
                default:
                    return 1;
            }
        }

        private static long EstimateTerrainBytes(TerrainData[] terrains)
        {
            long total = 0;
            if (terrains == null)
                return 0;
            for (int i = 0; i < terrains.Length; i++)
            {
                TerrainData terrain = terrains[i];
                if (terrain == null)
                    continue;
                try
                {
                    int heightmap = terrain.heightmapResolution;
                    if (heightmap > 0)
                        total += (long)heightmap * heightmap * 4L;
                    int alphamap = terrain.alphamapResolution;
                    int alphamapTextures = Math.Max(1, terrain.alphamapTextureCount);
                    if (alphamap > 0)
                        total += (long)alphamap * alphamap * 4L * alphamapTextures;
                    int baseMap = terrain.baseMapResolution;
                    if (baseMap > 0)
                        total += (long)baseMap * baseMap * 4L;
                }
                catch
                {
                }
            }
            return total;
        }

        private static long EstimateAudioBytes(AudioClip[] clips)
        {
            long total = 0;
            if (clips == null)
                return 0;
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip clip = clips[i];
                if (clip == null)
                    continue;
                try
                {
                    total += (long)clip.samples * clip.channels * 2L;
                }
                catch
                {
                }
            }
            return total;
        }

        private static long EstimateRenderTextureBytes(RenderTexture[] renderTextures)
        {
            long total = 0;
            if (renderTextures == null)
                return 0;
            for (int i = 0; i < renderTextures.Length; i++)
            {
                RenderTexture texture = renderTextures[i];
                if (texture == null)
                    continue;
                try
                {
                    long pixels = (long)texture.width * texture.height *
                        Math.Max(1, texture.volumeDepth);
                    total += pixels * 4L;
                    if (texture.depth > 0)
                        total += pixels * (texture.depth / 8);
                }
                catch
                {
                }
            }
            return total;
        }

        private static long ReadGraphicsDriverBytes()
        {
            try
            {
                return Profiler.GetAllocatedMemoryForGraphicsDriver();
            }
            catch
            {
                return 0;
            }
        }

        private static long ReadManagedGcBytes()
        {
            try
            {
                return System.GC.GetTotalMemory(false);
            }
            catch
            {
                return 0;
            }
        }

        private static bool EnableVariableValue()
        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable(EnableVariable),
                    "1",
                    StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }
    }
}
