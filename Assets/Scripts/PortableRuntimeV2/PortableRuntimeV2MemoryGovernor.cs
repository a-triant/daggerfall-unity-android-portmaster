using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;
using UnityEngine.Profiling;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded memory governor for 1 GiB-class devices.
    ///
    /// It samples the process anonymous footprint, prunes the DFU asset cache
    /// while above a threshold, and performs a full unused-asset unload plus a
    /// glibc arena trim at most once per cooldown. Transitioning between the
    /// exterior and an interior schedules one trim after the transition
    /// settles, and the FAR mesh cache is dropped when no proxy is alive.
    /// </summary>
    public sealed class PortableRuntimeV2MemoryGovernor : MonoBehaviour
    {
        private const string LogPrefix = "[PRV2 MEM] ";
        private const string FpsPrefix = "[PRV2 FPS] ";
        private const int FpsWindowCapacity = 512;
        private const float FpsLogSeconds = 5f;
        private const float SampleSeconds = 5f;
        private const float SettleSeconds = 4f;
        private const float IdlePruneCooldownSeconds = 120f;
        private const float MaxIdlePruneCooldownSeconds = 900f;
        private const int MinUsefulEvictions = 5;
        private const float CriticalTrimCooldownSeconds = 600f;
        private const float WindowPollSeconds = 0.5f;
        private const float MenuOpenSampleSeconds = 4f;
        private const float MenuCloseSampleSeconds = 8f;
        private const float SaveLoadSampleSeconds = 10f;
        private const float ReleaseCooldownSeconds = 45f;
        private const float MenuReleaseDelaySeconds = 6f;
        private const long PressureFloorKilobytes = 200L * 1024L;
        private const long IdlePruneFloorKilobytes = 400L * 1024L;
        private const long CriticalFloorKilobytes = 100L * 1024L;
        private const long CriticalSwapFreeKilobytes = 100L * 1024L;
        private const string AvailableOverrideVariable = "DFU_MEMORY_AVAILABLE_OVERRIDE_MB";
        private static long availableOverrideKilobytes = -1L;
        private static bool availableOverrideLoaded;
        private static int meshUploadState = -1;
        private static bool installed;
        private static bool nativeTrimUnavailable;
        private static bool pruneDisabled;
        private static bool routinePruneEnabled;
        private static bool largeMemoryDevice;
        private static long pruneThresholdKilobytes;
        private static long trimThresholdKilobytes;
        private static PortableRuntimeV2MemoryGovernor instance;
        private static int exitDrainState = -1;

        [DllImport("libc.so.6", EntryPoint = "malloc_trim")]
        private static extern int NativeMallocTrim(UIntPtr pad);

        private float nextSample;
        private float lastPrune = -1000f;
        private float lastTrim = -1000f;
        private float pruneDelaySeconds = IdlePruneCooldownSeconds;
        private float lastRelease = -1000f;
        private float nextWindowPoll;
        private string windowTopName = string.Empty;
        private bool inside;
        private bool initialized;
        private bool splitLogged;
        private bool draining;
        private static int menuReleaseState = -1;
        private static int loadReleaseState = -1;
        private static float frameMaxMs;
        private static readonly float[] fpsWindow = new float[FpsWindowCapacity];
        private static readonly float[] fpsScratch = new float[FpsWindowCapacity];
        private int fpsWindowCount;
        private float fpsWindowSum;
        private float fpsWindowMax;
        private float fpsWindowStart;
        private float fpsNextLog;
        private int fpsLogCount;

        /// <summary>
        /// Worst frame observed since the previous call, in milliseconds.
        /// </summary>
        internal static float TakeFrameMaxMs()
        {
            float value = frameMaxMs;
            frameMaxMs = 0f;
            return value;
        }

        public static PortableRuntimeV2MemoryGovernor Instance
        {
            get { return instance; }
        }

        /// <summary>
        /// Covered-transition drain. On by default: the pressure trim is gated by
        /// available memory that a large device never reaches, so without this the
        /// dungeon's high-water reservation survives the exit. DFU_EXIT_TRIM=0
        /// disables it for A/B work.
        /// </summary>
        public static bool ExitDrainEnabled
        {
            get
            {
                if (exitDrainState < 0)
                {
                    string value = null;
                    try
                    {
                        value = Environment.GetEnvironmentVariable("DFU_EXIT_TRIM");
                    }
                    catch (Exception)
                    {
                    }
                    exitDrainState = value == "0" ? 0 : 1;
                }
                return exitDrainState == 1;
            }
        }

        private void Awake()
        {
            instance = this;
            SaveLoadManager.OnStartLoad += HandleSaveLoadStarted;
            SaveLoadManager.OnLoad += HandleSaveLoadCompleted;
            // One process-lifetime driver for right-stick scrolling in the
            // windows that opt in (journal paging, dialogue history).
            PortableRuntimeV2StickScrollDriver.Install(transform);
            // The first FAR build in a session otherwise pays a ~400 ms parse
            // of the packed index on the game thread; warm it off-thread while
            // the session is still starting.
            PortableRuntimeV2FarPackStore.Prewarm(
                PortableRuntimeV2RuntimeCookerPoc.FarSharedCacheRoot);
            // Lab-only: names the renderers behind a flapping draw count.
            PortableRuntimeV2DrawFlipLogger.Install(transform);
            // Lab-only: cycles measurement stages on a timer.
            PortableRuntimeV2LabAbScheduler.Install(transform);
            // Draw-call reduction: merges the dungeon's static props per block.
            PortableRuntimeV2DungeonPropMerge.Install(transform);
            // Draw-call reduction: merges the dungeon's static flats per block.
            PortableRuntimeV2DungeonFlatsBatch.Install(transform);
            // Draw-call reduction: hides action props that are out of reading range.
            PortableRuntimeV2DungeonActionDistance.Install(transform);
            // Lab-only: one line per second with the frame budget.
            PortableRuntimeV2SecondLogger.Install(transform);
            // Lab-only: measures what dungeon lights cost by switching them off.
            PortableRuntimeV2DungeonLightsOff.Install(transform);
        }

        private void OnDestroy()
        {
            SaveLoadManager.OnStartLoad -= HandleSaveLoadStarted;
            SaveLoadManager.OnLoad -= HandleSaveLoadCompleted;
            if (instance == this)
                instance = null;
        }

        /// <summary>
        /// Full unload/GC/trim under a covered screen (LOADING card at dungeon
        /// entry, black exit screen at dungeon exit). The cache prune is part
        /// of it: everything the retired world held that no live renderer still
        /// draws is dropped here, where nobody can see the cost.
        /// </summary>
        public IEnumerator DrainBarrier(string reason)
        {
            if (draining)
                yield break;
            draining = true;
            try
            {
                // 10 s: everything requested before the transition belongs to
                // the world that was just retired.
                yield return Trim("barrier-" + reason, true, 10f);
            }
            finally
            {
                draining = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (installed)
                return;
            installed = true;
            var host = new GameObject("PortableRuntimeV2MemoryGovernor");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<PortableRuntimeV2MemoryGovernor>();
        }

        // GameManager.PlayerObject resolves through GetGameObjectWithTag, and
        // that helper logs an error and throws when no object carries the tag.
        // The main menu, the load screens and location transitions all have no
        // player, so every sample there used to raise an exception.  Unity's own
        // lookup returns null instead of throwing, which lets the governor skip
        // those moments quietly and keeps the memory work running.
        private static GameObject FindPlayerObject()
        {
            return GameObject.FindGameObjectWithTag("Player");
        }

        private void Update()
        {
            // Frame-time watchdog for the pressure qualification: the worst
            // frame since the previous census sample, so a policy-induced stall
            // is measured instead of described.
            float frameMs = Time.unscaledDeltaTime * 1000f;
            if (frameMs > frameMaxMs)
                frameMaxMs = frameMs;

            float now = Time.realtimeSinceStartup;

            // Machine frame statistics. Owner-reported FPS is a useful sanity
            // check but it cannot resolve a two-frame difference, and the
            // dormancy A/B needs paired windows at the same spot. This meter
            // stays behind the census switch so normal play is unaffected.
            if (PortableRuntimeV2MemoryCensus.Enabled)
            {
                if (fpsWindowCount < fpsWindow.Length)
                {
                    fpsWindow[fpsWindowCount++] = frameMs;
                    fpsWindowSum += frameMs;
                    if (frameMs > fpsWindowMax)
                        fpsWindowMax = frameMs;
                }
                if (now >= fpsNextLog)
                    LogFrameWindow(now);

                // Named census samples at the two owner-visible boundaries that
                // the periodic timer cannot label: a user-interface window
                // opening or closing (the menu open/close cycle) and a save
                // load completing. Both only schedule a sample; they change no
                // game state.
                if (now >= nextWindowPoll)
                {
                    nextWindowPoll = now + WindowPollSeconds;
                    WatchUserInterfaceWindow(now);
                }
            }

            PortableRuntimeV2DungeonBlockDormancy.Tick();
            RK3326WeatherParticlePartition.AbTick(now);

            if (now < nextSample)
                return;
            nextSample = now + SampleSeconds;

            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
                return;

            // The menu and startup scenes have no player; skip quietly instead
            // of letting the tag lookup log an error every sample.
            if (FindPlayerObject() == null)
                return;

            bool nowInside;
            try
            {
                nowInside = gameManager.IsPlayerInside;
            }
            catch
            {
                return;
            }

            if (!initialized)
            {
                initialized = true;
                inside = nowInside;
                ResolveThresholds();
                StartCoroutine(LogRssSplitOnce());
                PortableRuntimeV2MemoryCensus.Schedule(this, "startup", 30f);
                StartCoroutine(CensusLoop());
                return;
            }

            if (nowInside != inside)
            {
                inside = nowInside;
                PortableRuntimeV2MemoryCensus.Schedule(this, nowInside ? "interior" : "exterior", 3f);
                StartCoroutine(TrimAfterTransition(nowInside ? "interior" : "exterior"));
                return;
            }

            // Pressure policy for a device that may live below the floor for its
            // whole session:
            //   - the routine action is the cheap, reference-checked cache
            //     prune, and it backs off by itself when it finds nothing to
            //     reclaim (2 -> 4 -> 8 -> 15 min). A full device therefore does
            //     not pay for a scan every two minutes;
            //   - the expensive unload/GC/trim never runs on a schedule. It
            //     normally runs only in covered windows (DrainBarrier on dungeon
            //     transitions, the LOADING card on save load). It is kept here
            //     only as a true last resort, within 100 MB of the OOM line and
            //     at most every 10 minutes.
            long availableKb = EffectiveAvailableKilobytes();
            long swapFreeKb = ReadSwapFreeKilobytes();
            if (!pruneDisabled && availableKb < IdlePruneFloorKilobytes &&
                now - lastPrune >= pruneDelaySeconds)
            {
                lastPrune = now;
                int evicted = PruneAssetCache(true, MeshReader.DefaultPruneThresholdSeconds);
                if (evicted < MinUsefulEvictions)
                    pruneDelaySeconds = Mathf.Min(pruneDelaySeconds * 2f, MaxIdlePruneCooldownSeconds);
                else
                    pruneDelaySeconds = IdlePruneCooldownSeconds;
            }

            if (availableKb < CriticalFloorKilobytes &&
                swapFreeKb < CriticalSwapFreeKilobytes &&
                now - lastTrim >= CriticalTrimCooldownSeconds)
            {
                lastTrim = now;
                StartCoroutine(Trim("critical", true, 60f));
            }
        }

        private void LogFrameWindow(float now)
        {
            if (fpsWindowStart <= 0f)
            {
                fpsWindowStart = now;
                fpsNextLog = now + FpsLogSeconds;
                fpsWindowCount = 0;
                fpsWindowSum = 0f;
                fpsWindowMax = 0f;
                return;
            }

            fpsNextLog = now + FpsLogSeconds;
            float elapsed = now - fpsWindowStart;
            int count = fpsWindowCount;
            float sum = fpsWindowSum;
            float worst = fpsWindowMax;
            fpsWindowCount = 0;
            fpsWindowSum = 0f;
            fpsWindowMax = 0f;
            fpsWindowStart = now;

            if (count <= 0 || elapsed <= 0.01f)
                return;

            Array.Copy(fpsWindow, fpsScratch, count);
            Array.Sort(fpsScratch, 0, count);
            int p95Index = (int)(count * 0.95f);
            if (p95Index >= count)
                p95Index = count - 1;
            float p95 = fpsScratch[p95Index];
            float average = sum / count;
            float fps = count / elapsed;

            string where = "none";
            int mobs = -1;
            int billboards = -1;
            string census = string.Empty;
            float px = 0f;
            float pz = 0f;

            GameManager gameManager = GameManager.Instance;
            GameObject playerObject = FindPlayerObject();
            if (gameManager != null && playerObject != null)
            {
                try
                {
                    where = gameManager.IsPlayerInside ? "dungeon" : "city";
                }
                catch
                {
                    where = "unknown";
                }
                Vector3 position = playerObject.transform.position;
                px = position.x;
                pz = position.z;
                mobs = UnityEngine.Object.FindObjectsOfType<DaggerfallMobileUnit>().Length;
                if ((fpsLogCount % 3) == 0)
                {
                    billboards = UnityEngine.Object.FindObjectsOfType<DaggerfallBillboard>().Length;
                    census = ShaderVertexCensus();
                }
            }
            fpsLogCount++;

            Debug.Log(FpsPrefix + "fps=" + fps.ToString("F1", CultureInfo.InvariantCulture) +
                " frames=" + count.ToString(CultureInfo.InvariantCulture) +
                " win=" + elapsed.ToString("F1", CultureInfo.InvariantCulture) +
                " avgMs=" + average.ToString("F1", CultureInfo.InvariantCulture) +
                " p95Ms=" + p95.ToString("F1", CultureInfo.InvariantCulture) +
                " maxMs=" + worst.ToString("F0", CultureInfo.InvariantCulture) +
                " where=" + where +
                " phase=" + PortableRuntimeV2DungeonBlockDormancy.PhaseTag +
                " blocks=" + PortableRuntimeV2DungeonBlockDormancy.TrackedBlockCount.ToString(CultureInfo.InvariantCulture) +
                " dormant=" + PortableRuntimeV2DungeonBlockDormancy.DormantBlockCount.ToString(CultureInfo.InvariantCulture) +
                " mobs=" + mobs.ToString(CultureInfo.InvariantCulture) +
                " bb=" + billboards.ToString(CultureInfo.InvariantCulture) +
                " wq=" + RK3326WeatherParticlePartition.CurrentModeName +
                " snow=" + RK3326WeatherParticlePartition.LiveParticleCount.ToString(CultureInfo.InvariantCulture) +
                " sph=" + RK3326WeatherParticlePartition.LiveSystemCount.ToString(CultureInfo.InvariantCulture) +
                " px=" + px.ToString("F0", CultureInfo.InvariantCulture) +
                " pz=" + pz.ToString("F0", CultureInfo.InvariantCulture) +
                " census=" + census +
                " " + PortableRuntimeV2ExteriorStreetLightModes.DiagnosticSummary);
        }

        private static string ShaderVertexCensus()
        {
            const int MaxEntries = 5;
            var totals = new System.Collections.Generic.Dictionary<string, long>();
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.isVisible)
                    continue;

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;

                Material material = renderer.sharedMaterial;
                string name = material != null && material.shader != null
                    ? material.shader.name
                    : "none";
                long count;
                totals.TryGetValue(name, out count);
                totals[name] = count + filter.sharedMesh.vertexCount;
            }

            Terrain[] terrains = Terrain.activeTerrains;
            long terrainVertices = 0;
            for (int i = 0; i < terrains.Length; i++)
            {
                if (terrains[i] == null || terrains[i].terrainData == null)
                    continue;
                int resolution = terrains[i].terrainData.heightmapResolution;
                terrainVertices += (long)resolution * resolution;
            }
            if (terrainVertices > 0)
                totals["terrain*"] = terrainVertices;

            var ordered = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long>>(totals);
            ordered.Sort((left, right) => right.Value.CompareTo(left.Value));
            var builder = new System.Text.StringBuilder();
            for (int i = 0; i < ordered.Count && i < MaxEntries; i++)
            {
                if (i > 0)
                    builder.Append('|');
                builder.Append(ordered[i].Key).Append(':').Append(ordered[i].Value);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Diagnostic trigger: the owner-visible user-interface window stack is
        /// the only boundary that separates "menu open" from "menu closed".
        /// A change in the top window schedules one named census sample so the
        /// log says which step the numbers belong to. Read-only.
        /// </summary>
        private void WatchUserInterfaceWindow(float now)
        {
            string topName = "none";
            try
            {
                DaggerfallUI ui = DaggerfallUI.Instance;
                if (ui != null && ui.UserInterfaceManager != null &&
                    ui.UserInterfaceManager.TopWindow != null)
                    topName = ui.UserInterfaceManager.TopWindow.GetType().Name;
            }
            catch (Exception)
            {
                return;
            }

            string previous = string.IsNullOrEmpty(windowTopName) ? "none" : windowTopName;
            if (string.Equals(previous, topName, StringComparison.Ordinal))
                return;
            windowTopName = topName;

            // The HUD is pushed as a window during gameplay, so "at the world"
            // means the top window is the HUD (or nothing at all). Anything
            // else is a menu or a popup above it.
            bool wasWorld = IsWorldWindow(previous);
            bool isWorld = IsWorldWindow(topName);
            if (wasWorld && !isWorld)
            {
                Debug.Log(LogPrefix + "window open=" + topName +
                    " t=" + now.ToString("F1", CultureInfo.InvariantCulture));
                PortableRuntimeV2MemoryCensus.Schedule(this, "menu-open", MenuOpenSampleSeconds);
                return;
            }
            if (!wasWorld && isWorld)
            {
                Debug.Log(LogPrefix + "window closed previous=" + previous +
                    " t=" + now.ToString("F1", CultureInfo.InvariantCulture));
                PortableRuntimeV2MemoryCensus.Schedule(this, "menu-close", MenuCloseSampleSeconds);
                if (MenuReleaseEnabled &&
                    now - lastRelease >= ReleaseCooldownSeconds)
                    StartCoroutine(ReleaseAfterMenuClose());
            }
        }

        private static bool IsWorldWindow(string name)
        {
            return string.IsNullOrEmpty(name) ||
                name == "none" ||
                name == "DaggerfallHUD";
        }

        private void HandleSaveLoadStarted(SaveData_v1 saveData)
        {
            Debug.Log(LogPrefix + "save-load start t=" +
                Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture));
        }

        private void HandleSaveLoadCompleted(SaveData_v1 saveData)
        {
            Debug.Log(LogPrefix + "save-load complete t=" +
                Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture));
            PortableRuntimeV2MemoryCensus.Schedule(this, "save-load", SaveLoadSampleSeconds);
            if (LoadReleaseEnabled &&
                Time.realtimeSinceStartup - lastRelease >= ReleaseCooldownSeconds)
            {
                BeginSaveLoadRelease();
                StartCoroutine(ReleaseAfterSaveLoad());
            }
        }

        private static string ReadEnvironmentString(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Asks the host loader to deliver UnityPlayer.nativeLowMemory() on the
        /// next native frame. That is the only call that can make Unity's own
        /// allocator release unused reserve, and in this port it was never
        /// reachable: the native policy thresholds are zeroed, so the delivery
        /// never fired. Off unless the launcher exports
        /// DFU_LOW_MEMORY_REQUEST_FILE, which the loader watches for the same
        /// path and removes when it delivers.
        /// </summary>
        private IEnumerator RequestUnityLowMemory(string reason)
        {
            string path = ReadEnvironmentString("DFU_LOW_MEMORY_REQUEST_FILE");
            if (string.IsNullOrEmpty(path))
                yield break;

            long reservedBefore = Profiler.GetTotalReservedMemoryLong();
            long unusedBefore = Profiler.GetTotalUnusedReservedMemoryLong();
            bool requested = false;
            try
            {
                File.WriteAllText(path, "1");
                requested = true;
            }
            catch (Exception)
            {
            }
            if (!requested)
                yield break;

            // The loader delivers on its next render frame and unlinks the file.
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < 0.5f)
                yield return null;

            long reservedAfter = Profiler.GetTotalReservedMemoryLong();
            long unusedAfter = Profiler.GetTotalUnusedReservedMemoryLong();
            Debug.Log(LogPrefix + "low-memory request reason=" + reason +
                " reservedMb=" + (reservedBefore / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                "->" + (reservedAfter / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " unusedMb=" + (unusedBefore / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                "->" + (unusedAfter / (1024 * 1024)).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Called by SaveLoadManager after the LOADING card is up and before the
        /// new world is restored. Frees the location being left first, so the
        /// allocator never has to hold both worlds at once: with both resident
        /// the reserve grows to their sum, and Unity never shrinks it back.
        /// DFU_SAVE_SHED=0 disables it.
        /// </summary>
        public static IEnumerator ShedBeforeLoad()
        {
            // The contract is default-on: only an explicit "0" disables it.
            // ReadEnvironmentValue compares against its expected value and
            // returns false when the variable is unset, which silently disabled
            // the pre-load shed whenever the launcher did not export it.
            string saveShedValue = null;
            try
            {
                saveShedValue = System.Environment.GetEnvironmentVariable("DFU_SAVE_SHED");
            }
            catch (System.Exception)
            {
            }
            if (saveShedValue == "0")
                yield break;

            StreamingWorld streaming = GameManager.Instance != null
                ? GameManager.Instance.StreamingWorld : null;
            if (streaming == null)
                yield break;

            bool shed = false;
            try
            {
                shed = streaming.ShedPlayerLocation();
            }
            catch (Exception)
            {
            }

            Debug.Log(LogPrefix + "save-load shed=" + (shed ? 1 : 0));
            if (!shed)
                yield break;

            // Let Destroy() take effect before walking the scene.
            yield return null;

            // The location is gone but its materials and textures are still
            // cached. MaterialReader.PruneCache keeps everything touched in the
            // last minute, which is exactly the city just left, so it never
            // releases it here. Clearing the material cache now, while the new
            // world does not exist yet, lets UnloadUnusedAssets destroy those
            // textures instead of carrying them into the next location.
            try
            {
                DaggerfallUnity unity = DaggerfallUnity.Instance;
                if (unity != null && unity.MaterialReader != null)
                {
                    int before = unity.MaterialReader.CachedMaterialCount;
                    unity.MaterialReader.ClearCache();
                    Debug.Log(LogPrefix + "save-load materials cleared=" +
                        before.ToString(CultureInfo.InvariantCulture));
                }
            }
            catch (Exception)
            {
            }

            if (instance != null)
                yield return instance.DrainBarrier("save-load-shed");
        }

        /// <summary>
        /// Enabled by default: after a save load, while the LOADING card still
        /// covers the screen, prune cache entries of the location that was just
        /// left, unload unreferenced assets, collect and trim. DFU cannot do
        /// this itself because a save load is the one transition with no
        /// stock unload call. Set DFU_MEMORY_LOAD_RELEASE=0 to turn it off.
        /// </summary>
        private IEnumerator ReleaseAfterSaveLoad()
        {
            try
            {
                yield return new WaitForSecondsRealtime(0.25f);
                PortableRuntimeV2LoadingOverlay.Hold();
                lastRelease = Time.realtimeSinceStartup;
                // 10 s: anything requested before the load started belongs to the
                // location that was just left. Meshes the rebuilt world draws are
                // protected by the live-renderer check, not by this age filter.
                yield return Trim("save-load-release", true, 10f);
            }
            finally
            {
                // A throw inside Trim must not leave the overlay held forever or
                // the load tail waiting on the flag for its full 15 s deadline.
                PortableRuntimeV2LoadingOverlay.Release();
                saveLoadReleaseDone = true;
            }
        }

        private static bool saveLoadReleaseDone = true;

        /// <summary>
        /// The save-load coroutine waits for this while the load cover is still
        /// up: the release runs UnloadUnusedAssets plus a full collection and was
        /// measured at ~2.9 s on device, so it must not land on the first visible
        /// frame.  Bounded so a stuck release cannot keep the cover forever.
        /// </summary>
        public static IEnumerator WaitForSaveLoadRelease()
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!saveLoadReleaseDone && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        public static void BeginSaveLoadRelease()
        {
            saveLoadReleaseDone = false;
        }

        /// <summary>
        /// Opt-in (DFU_MEMORY_MENU_RELEASE=1): unload, collect and trim a few
        /// seconds after the last user-interface window closes. Unlike the
        /// covered save-load drain this runs on a visible gameplay frame, so
        /// its measured cost is logged and it is never enabled implicitly.
        /// </summary>
        private IEnumerator ReleaseAfterMenuClose()
        {
            yield return new WaitForSecondsRealtime(MenuReleaseDelaySeconds);
            lastRelease = Time.realtimeSinceStartup;
            yield return Trim("menu-close-release");
        }

        private static bool LoadReleaseEnabled
        {
            get
            {
                if (loadReleaseState < 0)
                    loadReleaseState = ReadEnvironmentValue("DFU_MEMORY_LOAD_RELEASE", "0") ? 0 : 1;
                return loadReleaseState == 1;
            }
        }

        private static bool MenuReleaseEnabled
        {
            get
            {
                if (menuReleaseState < 0)
                    menuReleaseState = ReadEnvironmentFlag("DFU_MEMORY_MENU_RELEASE") ? 1 : 0;
                return menuReleaseState == 1;
            }
        }

        private IEnumerator TrimAfterTransition(string reason)
        {
            yield return new WaitForSecondsRealtime(SettleSeconds);

            if (reason == "interior" && ReadEnvironmentFlag("DFU_DUNGEON_SHED_BLOCKS"))
                yield return ProbeShedDungeonBlocks();

            if (MeshUploadEnabled)
            {
                int uploaded = UploadInstanceMeshes();
                Debug.Log(LogPrefix + "mesh-upload reason=" + reason +
                    " meshes=" + uploaded.ToString(CultureInfo.InvariantCulture));
            }

            if (reason == "interior")
            {
                try { PortableRuntimeV2RuntimeCookerPoc.DropFarMeshCacheIfUnused(); }
                catch { }
            }
            else if (reason == "exterior")
            {
                // The dungeon owners have retired by now. Drop the runtime
                // Array manifest and the source slices it pins so the exterior
                // does not retain the dungeon texture set until the next one.
                try
                {
                    int pages;
                    int slices;
                    if (PortableRuntimeV2RdbRuntimeArrayProvider.TryClearWhenUnused(out pages, out slices))
                    {
                        Debug.Log(LogPrefix + "rdb-runtime cleared pages=" +
                            pages.ToString(CultureInfo.InvariantCulture) +
                            " slices=" + slices.ToString(CultureInfo.InvariantCulture));
                    }
                }
                catch
                {
                }
            }

            // Nothing is pruned, trimmed or unloaded here. This coroutine runs
            // four seconds after a transition, on a frame the player can see;
            // the old settle path froze that frame for 614 ms. The retired
            // world is cleaned inside the covered windows instead: DrainBarrier
            // (LOADING card at dungeon entry, black screen at dungeon exit) and
            // ReleaseAfterSaveLoad (card on save load). The adaptive pressure
            // prune in Update() is the only uncovered fallback and it never
            // unloads.
        }

        /// <summary>
        /// Diagnostic only: destroys every dungeon block except the one nearest
        /// the player and reports the memory delta. It answers the ceiling
        /// question for per-block streaming before any of that work is written.
        /// The dungeon is unplayable afterwards, so the session ends inside it.
        /// </summary>
        private IEnumerator ProbeShedDungeonBlocks()
        {
            // Same rule as everywhere else in this class: the GameManager
            // player properties throw while no player exists, so resolve the
            // component from the object the tag lookup found.
            GameObject probePlayer = FindPlayerObject();
            PlayerEnterExit enterExit = probePlayer != null
                ? probePlayer.GetComponent<PlayerEnterExit>() : null;
            DaggerfallDungeon dungeon = enterExit != null ? enterExit.Dungeon : null;
            if (dungeon == null)
                yield break;

            DaggerfallRDBBlock[] blocks =
                dungeon.GetComponentsInChildren<DaggerfallRDBBlock>(true);
            if (blocks.Length < 2)
                yield break;

            GameObject playerObject = FindPlayerObject();
            Vector3 player = playerObject != null
                ? playerObject.transform.position
                : Vector3.zero;

            int keepIndex = 0;
            float best = float.MaxValue;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (blocks[i] == null)
                    continue;
                float distance = (blocks[i].transform.position - player).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    keepIndex = i;
                }
            }

            long beforeRss = ReadStatusKilobytes("VmRSS:");
            long beforeAlloc = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();

            int destroyed = 0;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (i == keepIndex || blocks[i] == null)
                    continue;
                UnityEngine.Object.Destroy(blocks[i].gameObject);
                destroyed++;
            }

            yield return null;
            yield return Resources.UnloadUnusedAssets();
            yield return null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            yield return null;

            long afterRss = ReadStatusKilobytes("VmRSS:");
            long afterAlloc = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            Debug.Log(LogPrefix + "shed-blocks blocks=" + blocks.Length.ToString() +
                " destroyed=" + destroyed.ToString() +
                " allocMbBefore=" + (beforeAlloc / (1024 * 1024)).ToString() +
                " allocMbAfter=" + (afterAlloc / (1024 * 1024)).ToString() +
                " rssMbBefore=" + (beforeRss / 1024).ToString() +
                " rssMbAfter=" + (afterRss / 1024).ToString());
        }

        private static bool trimActive;
        private static float trimActiveSince;

        private IEnumerator Trim(string reason, bool allowPrune = false,
            float meshThresholdSeconds = MeshReader.DefaultPruneThresholdSeconds)
        {
            if (trimActive)
            {
                /* A caller in a covered window (save-load, barrier) depends on
                 * this release having run; silently yielding here released the
                 * load cover without doing the work.  Wait for the in-flight
                 * trim instead, bounded, and only drop if it never finishes. */
                float waitDeadline = Time.realtimeSinceStartup + 10f;
                while (trimActive && Time.realtimeSinceStartup < waitDeadline)
                    yield return null;
                if (trimActive)
                {
                    if (Time.realtimeSinceStartup - trimActiveSince < 30f)
                    {
                        Debug.Log(LogPrefix + "trim-skip reason=" + reason +
                            " state=still-active-after-wait");
                        yield break;
                    }
                    /* An iterator abandoned without Dispose would otherwise
                     * disable every later trim, including the critical one. */
                    Debug.Log(LogPrefix + "trim-reclaim reason=" + reason +
                        " state=stale-guard");
                }
            }
            trimActive = true;
            trimActiveSince = Time.realtimeSinceStartup;
            try
            {
            // Free memory above which the heavy second collection pass is skipped.
            // A 1 GiB device never reaches 512 MB free, so the floor is capped by
            // installed memory to keep the light path reachable there.
            long totalMb = ReadMemTotalKilobytes() / 1024L;
            long ComfortableAvailableMb = totalMb > 0 && totalMb / 2 < 512L
                ? totalMb / 2
                : 512L;
            // Texture memory above which a save-load release is worth reclaiming.
            const long ReclaimableTextureMb = 96L;
            // Object-count probes walk every scene object three times per trim
            // and cost over a second on this device, so they are opt-in.
            bool ObjectCountsEnabled =
                System.Environment.GetEnvironmentVariable("DFU_MEMORY_OBJECT_COUNTS") == "1";
            float trimStarted = Time.realtimeSinceStartup;
            long before = ReadStatusKilobytes("VmRSS:");
            // Ask Unity's own allocator to release unused reserve before we
            // unload anything. This is the only path that can shrink the
            // reserved pool (`unityReserved`), and it is delivered on the next
            // native frame by UnityPlayer.nativeLowMemory().
            if (allowPrune)
                yield return RequestUnityLowMemory(reason);

            // Where does the release actually stop? Object counts at three
            // points: before the cache prune, after it, and after
            // UnloadUnusedAssets + GC. A count that only drops at the last point
            // means Unity frees it; a count that never drops means a live
            // reference still holds it.
            string objectsBefore = allowPrune && ObjectCountsEnabled ? ObjectCounts() : null;
            if (allowPrune)
            {
                // A transition releases everything the retired location built,
                // so the age filter is short; the opportunistic pressure path
                // keeps the generous default.
                PortableRuntimeV2WorldScope.MeshPruneSeconds = meshThresholdSeconds;
                PortableRuntimeV2WorldScope.ReleaseAll(reason);
            }
            string objectsAfterPrune = allowPrune && ObjectCountsEnabled ? ObjectCounts() : null;
            // A save load runs this whole sequence behind the loading card, and
            // the device measured ~2.9 s of it with the RSS unchanged before and
            // after (822 -> 822 MB) while 836 MB was free. The second unload and
            // the finalizer wait only pay off under real pressure, so they are
            // skipped when memory is comfortably above the floor.
            long availableKb = ReadMemAvailableKilobytes();
            bool comfortable = availableKb > ComfortableAvailableMb * 1024L;
            // Even a single UnloadUnusedAssets costs ~2.2 s on this device. If
            // nothing is reclaimable, paying that on every save load is pure
            // loss: the release above only frees cache entries, and those are
            // worth reclaiming when texture memory has actually grown.
            long textureMb = (long)(Texture.currentTextureMemory / (1024UL * 1024UL));
            bool reclaimable = !comfortable || textureMb > ReclaimableTextureMb;
            AsyncOperation unload = reclaimable ? Resources.UnloadUnusedAssets() : null;
            float unloadDeadline = Time.realtimeSinceStartup + 15f;
            while (unload != null && !unload.isDone)
            {
                if (Time.realtimeSinceStartup >= unloadDeadline)
                {
                    Debug.LogWarning("[PRV2 MEM] unload-wait deadline reason=" + reason +
                        " pass=1 ms=15000");
                    break;
                }
                yield return null;
            }
            if (reclaimable)
            {
                yield return null;
                GC.Collect();
                if (!comfortable)
                {
                    GC.WaitForPendingFinalizers();
                    yield return null;
                    // A second unload collects what the first pass released
                    // indirectly (a destroyed cache entry frees its texture only
                    // now).
                    AsyncOperation unloadAgain = Resources.UnloadUnusedAssets();
                    float unloadAgainDeadline = Time.realtimeSinceStartup + 15f;
                    while (unloadAgain != null && !unloadAgain.isDone)
                    {
                        if (Time.realtimeSinceStartup >= unloadAgainDeadline)
                        {
                            Debug.LogWarning("[PRV2 MEM] unload-wait deadline reason=" + reason +
                                " pass=2 ms=15000");
                            break;
                        }
                        yield return null;
                    }
                    yield return null;
                    GC.Collect();
                    yield return null;
                }
            }
            int trimResult = reclaimable ? CallNativeTrim() : 0;
            yield return null;

            // Level geometry is the largest resident family and Unity keeps a
            // CPU copy of every readable mesh next to the GPU copy. The
            // interior/exterior transition path is not reached by a save load,
            // so the release belongs here, in the drain every covered window
            // runs. Shared per-model cache meshes are skipped inside
            // UploadInstanceMeshes, and the whole call is lab-gated.
            int meshUploaded = 0;
            if (allowPrune && MeshUploadEnabled)
                meshUploaded = UploadInstanceMeshes();
            yield return null;

            long after = ReadStatusKilobytes("VmRSS:");
            string objectsAfterUnload = allowPrune && ObjectCountsEnabled ? ObjectCounts() : null;
            Debug.Log(LogPrefix + "trim reason=" + reason +
                " ms=" + ((Time.realtimeSinceStartup - trimStarted) * 1000f).ToString("F0", CultureInfo.InvariantCulture) +
                " beforeMb=" + (before / 1024).ToString(CultureInfo.InvariantCulture) +
                " afterMb=" + (after / 1024).ToString(CultureInfo.InvariantCulture) +
                " nativeTrim=" + trimResult.ToString(CultureInfo.InvariantCulture) +
                " light=" + (comfortable ? 1 : 0).ToString(CultureInfo.InvariantCulture) +
                " reclaim=" + (reclaimable ? 1 : 0).ToString(CultureInfo.InvariantCulture) +
                " meshUpload=" + meshUploaded.ToString(CultureInfo.InvariantCulture) +
                " textureMb=" + (Texture.currentTextureMemory / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " monoMb=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " allocMb=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)).ToString(CultureInfo.InvariantCulture));
            if (allowPrune)
                Debug.Log(LogPrefix + "drain objects reason=" + reason +
                    " before=" + objectsBefore +
                    " afterPrune=" + objectsAfterPrune +
                    " afterUnload=" + objectsAfterUnload);
            if (allowPrune)
                LogSurvivors(reason);

            PortableRuntimeV2MemoryCensus.Schedule(this, "post-trim-" + reason, 2f);
            }
            finally
            {
                trimActive = false;
            }
        }

        /// <summary>
        /// Names what survived a covered drain. If UnloadUnusedAssets dropped
        /// the counts but some materials remain, these names say which creator
        /// owns them; no reflection involved.
        /// </summary>
        private static void LogSurvivors(string reason)
        {
            try
            {
                Material[] materials = Resources.FindObjectsOfTypeAll<Material>();
                var counts = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                        continue;
                    string name = string.IsNullOrEmpty(material.name) ? "unnamed" : material.name;
                    string shader = material.shader != null ? material.shader.name : "?";
                    string key = name + "|" + shader;
                    int count;
                    counts.TryGetValue(key, out count);
                    counts[key] = count + 1;
                }
                var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>(counts);
                list.Sort((a, b) => b.Value.CompareTo(a.Value));
                var text = new System.Text.StringBuilder(320);
                for (int i = 0; i < list.Count && i < 30; i++)
                {
                    if (i > 0)
                        text.Append(';');
                    text.Append(list[i].Key).Append('x').Append(list[i].Value);
                }
                Debug.Log(LogPrefix + "survivors reason=" + reason +
                    " materials=" + materials.Length.ToString(CultureInfo.InvariantCulture) +
                    " top=" + text.ToString());

                Texture2D[] textures = Resources.FindObjectsOfTypeAll<Texture2D>();
                var texCounts = new System.Collections.Generic.Dictionary<string, int>();
                for (int i = 0; i < textures.Length; i++)
                {
                    Texture2D texture = textures[i];
                    if (texture == null)
                        continue;
                    string name = string.IsNullOrEmpty(texture.name) ? "unnamed" : texture.name;
                    string key = name + "|" + texture.format + "|" + texture.width + "x" + texture.height;
                    int count;
                    texCounts.TryGetValue(key, out count);
                    texCounts[key] = count + 1;
                }
                var texList = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>(texCounts);
                texList.Sort((a, b) => b.Value.CompareTo(a.Value));
                var texText = new System.Text.StringBuilder(320);
                for (int i = 0; i < texList.Count && i < 30; i++)
                {
                    if (i > 0)
                        texText.Append(';');
                    texText.Append(texList[i].Key).Append('x').Append(texList[i].Value);
                }
                Debug.Log(LogPrefix + "survivors textures=" + textures.Length.ToString(CultureInfo.InvariantCulture) +
                    " top=" + texText.ToString());
            }
            catch (Exception)
            {
            }
        }

        private static string ObjectCounts()        {
            try
            {
                return "m=" + Resources.FindObjectsOfTypeAll<Material>().Length.ToString(CultureInfo.InvariantCulture) +
                    ",t=" + Resources.FindObjectsOfTypeAll<Texture2D>().Length.ToString(CultureInfo.InvariantCulture) +
                    ",n=" + Resources.FindObjectsOfTypeAll<Mesh>().Length.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return "?";
            }
        }

        private static int PruneAssetCache(bool includeMeshCache,
            float meshThresholdSeconds = MeshReader.DefaultPruneThresholdSeconds)
        {
            int evicted = 0;
            try
            {
                DaggerfallUnity unity = DaggerfallUnity.Instance;
                if (unity != null)
                {
                    unity.PruneCache(1f);
                    if (includeMeshCache)
                    {
                        // The ARCH3D model dictionary holds every parsed model
                        // of every visited location. PruneInactive drops only
                        // entries that are old AND not referenced by a live
                        // renderer, so the current location is never touched
                        // and no duplicate mesh can be created.
                        MeshReader meshReader = unity.MeshReader;
                        if (meshReader != null)
                        {
                            float pruneStarted = Time.realtimeSinceStartup;
                            evicted = meshReader.PruneInactive(meshThresholdSeconds);
                            float pruneMs = (Time.realtimeSinceStartup - pruneStarted) * 1000f;
                            Debug.Log(LogPrefix + "cache prune models=" + evicted.ToString(CultureInfo.InvariantCulture) +
                                " remaining=" + meshReader.CachedModelCount.ToString(CultureInfo.InvariantCulture) +
                                " meshes=" + meshReader.CachedMeshCount.ToString(CultureInfo.InvariantCulture) +
                                " ms=" + pruneMs.ToString("F1", CultureInfo.InvariantCulture));
                        }

                        // The FAR tier target caches per-material validation
                        // facts with direct Material references; those pin the
                        // retired location's materials and textures. The facts
                        // are rebuilt on demand, so dropping them here is safe
                        // and only happens in a covered window.
                        try
                        {
                            PortableRuntimeV2StockCombinedModelsTierTarget.DropCachedMaterialFacts();
                        }
                        catch (Exception)
                        {
                        }

                        // P187-246: the archive-keyed atlas cache keeps finished
                        // textures so a pruned material does not re-pack and
                        // re-compress its archive.  Under memory pressure its
                        // references go too; live materials keep their surfaces.
                        try
                        {
                            PortableRuntimeV2AtlasCache.DropCachedAtlases();
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            return evicted;
        }

        private static int CallNativeTrim()
        {
            if (nativeTrimUnavailable)
                return -1;
            try
            {
                return NativeMallocTrim(UIntPtr.Zero);
            }
            catch (Exception)
            {
                nativeTrimUnavailable = true;
                return -2;
            }
        }

        private IEnumerator CensusLoop()
        {
            if (!PortableRuntimeV2MemoryCensus.Enabled)
                yield break;
            while (true)
            {
                yield return new WaitForSecondsRealtime(30f);
                PortableRuntimeV2MemoryCensus.SampleNow("periodic");
            }
        }

        private IEnumerator LogRssSplitOnce()
        {
            if (splitLogged)
                yield break;
            splitLogged = true;
            yield return new WaitForSecondsRealtime(20f);

            long rss = 0;
            long anonymous = 0;
            long fileBacked = 0;
            try
            {
                foreach (string line in File.ReadAllLines("/proc/self/smaps"))
                {
                    if (line.StartsWith("Rss:", StringComparison.Ordinal) &&
                        TryReadSmapsKilobytes(line, out long value))
                        rss += value;
                    else if (line.StartsWith("Anonymous:", StringComparison.Ordinal) &&
                        TryReadSmapsKilobytes(line, out value))
                        anonymous += value;
                    else if (line.StartsWith("Shared_Clean:", StringComparison.Ordinal) &&
                        TryReadSmapsKilobytes(line, out value))
                        fileBacked += value;
                }
            }
            catch
            {
                yield break;
            }

            Debug.Log(LogPrefix + "rss-split totalMb=" + (rss / 1024).ToString(CultureInfo.InvariantCulture) +
                " anonymousMb=" + (anonymous / 1024).ToString(CultureInfo.InvariantCulture) +
                " sharedCleanMb=" + (fileBacked / 1024).ToString(CultureInfo.InvariantCulture) +
                " textureMb=" + (Texture.currentTextureMemory / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " monoMb=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " allocMb=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) +
                " reservedMb=" + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / (1024 * 1024)).ToString(CultureInfo.InvariantCulture));

            LogMappingBreakdown();
        }

        /// <summary>
        /// Groups resident memory by mapping so the next optimisation targets
        /// the region that actually holds the pages. One bounded line per run.
        /// </summary>
        private static void LogMappingBreakdown()
        {
            var totals = new System.Collections.Generic.Dictionary<string, long>(StringComparer.Ordinal);
            string current = null;
            try
            {
                foreach (string line in File.ReadAllLines("/proc/self/smaps"))
                {
                    if (!line.StartsWith("Rss:", StringComparison.Ordinal))
                    {
                        if (!line.StartsWith("Size:", StringComparison.Ordinal) &&
                            !line.StartsWith("/", StringComparison.Ordinal) &&
                            line.Length > 0 && line[0] != ' ')
                        {
                            current = ClassifyMapping(line);
                        }
                        continue;
                    }
                    if (current == null || !TryReadSmapsKilobytes(line, out long value))
                        continue;
                    long existing;
                    totals.TryGetValue(current, out existing);
                    totals[current] = existing + value;
                    current = null;
                }
            }
            catch
            {
                return;
            }

            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long>>(totals);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count && i < 8; i++)
            {
                if (i > 0)
                    text.Append("; ");
                text.Append(list[i].Key).Append('=')
                    .Append((list[i].Value / 1024).ToString(CultureInfo.InvariantCulture)).Append("MB");
            }
            Debug.Log(LogPrefix + "maps top=" + text.ToString());
        }

        private static string ClassifyMapping(string header)
        {
            int pathStart = header.IndexOf('/');
            if (pathStart >= 0)
            {
                string path = header.Substring(pathStart).Trim();
                int slash = path.LastIndexOf('/');
                return slash >= 0 ? path.Substring(slash + 1) : path;
            }
            if (header.IndexOf("[heap]", StringComparison.Ordinal) >= 0)
                return "[heap]";
            if (header.IndexOf("[stack", StringComparison.Ordinal) >= 0)
                return "[stack]";
            int anon = header.IndexOf("[anon:", StringComparison.Ordinal);
            if (anon >= 0)
                return "[anon]";
            return header.IndexOf(" rw", StringComparison.Ordinal) >= 0 ? "[anon-rw]" : "[anon]";
        }

        private static bool TryReadSmapsKilobytes(string line, out long kilobytes)
        {
            kilobytes = 0;
            string value = line.Substring(line.IndexOf(':') + 1).Trim();
            int space = value.IndexOf(' ');
            if (space > 0)
                value = value.Substring(0, space);
            return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out kilobytes);
        }

        private long ReadAnonymousKilobytes()
        {
            long value = ReadStatusKilobytes("RssAnon:");
            if (value > 0)
                return value;
            return 0;
        }

        /// <summary>
        /// Scales the prune/trim thresholds to the installed RAM. The 1 GiB
        /// class keeps the conservative 45% ladder; a >= 1500 MB device gets a
        /// routine prune above its measured city footprint so the governor stops
        /// evicting assets that are still in use. One line is logged at init.
        /// </summary>
        private static void ResolveThresholds()
        {
            long totalKilobytes = ReadMemTotalKilobytes();
            if (totalKilobytes <= 0)
                totalKilobytes = 1024L * 1024;

            long prune;
            long trim;
            bool large;
            PortableRuntimeV2MemoryGovernorPolicy.ComputeThresholds(
                totalKilobytes, out prune, out trim, out large);

            pruneThresholdKilobytes = prune;
            trimThresholdKilobytes = trim;
            largeMemoryDevice = large;
            pruneDisabled = ReadPruneDisabled();
            routinePruneEnabled = ReadRoutinePruneEnabled();

            Debug.Log(LogPrefix + "policy class=" + (large ? "large" : "small") +
                " totalMb=" + (totalKilobytes / 1024).ToString(CultureInfo.InvariantCulture) +
                " pruneMb=" + (prune / 1024).ToString(CultureInfo.InvariantCulture) +
                " trimMb=" + (trim / 1024).ToString(CultureInfo.InvariantCulture) +
                " availFloorMb=" + (PressureFloorKilobytes / 1024).ToString(CultureInfo.InvariantCulture) +
                " routinePrune=" + (routinePruneEnabled ? "on" : "off") +
                " swapFreeMb=" + (ReadSwapFreeKilobytes() / 1024).ToString(CultureInfo.InvariantCulture) +
                " criticalFloorMb=" + (CriticalFloorKilobytes / 1024).ToString(CultureInfo.InvariantCulture) +
                " routineMeshClear=false");

            if (pruneDisabled)
                Debug.Log(LogPrefix + "prune disabled by DFU_MEMORY_PRUNE=0");
        }

        private static bool ReadEnvironmentFlag(string name)
        {
            return ReadEnvironmentValue(name, "1");
        }

        /// <summary>
        /// Free swap in kilobytes (zram on this platform). Zero when no swap is
        /// configured. Used only to tell "RAM is low but the kernel can still
        /// compress pages" apart from "RAM and swap are both exhausted", which
        /// is the only state where freezing a visible frame is justified.
        /// </summary>
        internal static long ReadSwapFreeKilobytes()
        {
            try
            {
                foreach (string line in File.ReadAllLines("/proc/meminfo"))
                {
                    if (line.StartsWith("SwapFree:", StringComparison.Ordinal))
                    {
                        string value = line.Substring("SwapFree:".Length).Trim();
                        int space = value.IndexOf(' ');
                        if (space > 0)
                            value = value.Substring(0, space);
                        long kilobytes;
                        if (long.TryParse(value, NumberStyles.None,
                            CultureInfo.InvariantCulture, out kilobytes))
                            return kilobytes;
                    }
                }
            }
            catch
            {
            }
            return 0L;
        }

        private static bool ReadEnvironmentValue(string name, string expected)
        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable(name),
                    expected,
                    StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static bool ReadRoutinePruneEnabled()        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable("DFU_MEMORY_ROUTINE_PRUNE"),
                    "1",
                    StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static bool ReadPruneDisabled()
        {
            try
            {
                return string.Equals(
                    Environment.GetEnvironmentVariable("DFU_MEMORY_PRUNE"),
                    "0",
                    StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static long ReadMemTotalKilobytes()
        {
            try
            {
                foreach (string line in File.ReadAllLines("/proc/meminfo"))
                {
                    if (!line.StartsWith("MemTotal:", StringComparison.Ordinal))
                        continue;
                    string value = line.Substring("MemTotal:".Length).Trim();
                    int space = value.IndexOf(' ');
                    if (space > 0)
                        value = value.Substring(0, space);
                    long kilobytes;
                    if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out kilobytes))
                        return kilobytes;
                }
            }
            catch
            {
            }
            return 0;
        }

        /// <summary>
        /// Free memory the kernel believes is available right now. Every device
        /// uses the same floor, so a 1 GiB handheld and the larger test bench run
        /// the identical policy; only the pressure differs.
        /// </summary>
        /// <summary>
        /// Available kilobytes the policy acts on. Identical on every device;
        /// the lab override exists only because a 1 GiB target cannot be
        /// attached, so the bench must be able to present the same pressure.
        /// </summary>
        internal static long EffectiveAvailableKilobytes()
        {
            if (!availableOverrideLoaded)
            {
                availableOverrideLoaded = true;
                try
                {
                    string value = Environment.GetEnvironmentVariable(AvailableOverrideVariable);
                    long megabytes;
                    if (!string.IsNullOrEmpty(value) &&
                        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture,
                            out megabytes) &&
                        megabytes >= 0L)
                    {
                        availableOverrideKilobytes = megabytes * 1024L;
                        Debug.Log(LogPrefix + "available override active mb=" +
                            megabytes.ToString(CultureInfo.InvariantCulture));
                    }
                }
                catch (Exception)
                {
                }
            }
            return availableOverrideKilobytes >= 0L
                ? availableOverrideKilobytes
                : ReadMemAvailableKilobytes();
        }

        internal static bool IsUnderPressure
        {
            get { return EffectiveAvailableKilobytes() < PressureFloorKilobytes; }
        }

        /// <summary>
        /// Lab switch for the mesh CPU-copy qualification. Unity keeps a system
        /// copy of every script-created mesh until UploadMeshData(true), which
        /// doubles its footprint. Meshes in the shared per-model cache are
        /// skipped: later blocks and cookers read them.
        /// </summary>
        private static bool MeshUploadEnabled
        {
            get
            {
                if (meshUploadState < 0)
                    meshUploadState = ReadEnvironmentFlag("DFU_MESH_UPLOAD") ? 1 : 0;
                return meshUploadState == 1;
            }
        }

        internal static int UploadInstanceMeshes()
        {
            int uploaded = 0;
            try
            {
                DaggerfallUnity unity = DaggerfallUnity.Instance;
                MeshReader reader = unity != null ? unity.MeshReader : null;
                MeshFilter[] filters = Resources.FindObjectsOfTypeAll<MeshFilter>();
                System.Collections.Generic.HashSet<int> seen =
                    new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < filters.Length; i++)
                {
                    MeshFilter filter = filters[i];
                    if (filter == null)
                        continue;
                    // Level geometry only. Mobile units and person billboards
                    // rewrite their shared mesh UVs every animation frame, so a
                    // GPU-only mesh throws on each write and collapses the
                    // frame rate (measured in family 172).
                    if (filter.GetComponent<DaggerfallMesh>() == null)
                        continue;
                    Mesh mesh = filter.sharedMesh;
                    if (mesh == null || !mesh.isReadable)
                        continue;
                    if (reader != null && reader.IsSharedMesh(mesh))
                        continue;
                    if (!seen.Add(mesh.GetInstanceID()))
                        continue;
                    mesh.UploadMeshData(true);
                    uploaded++;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + "mesh-upload failed: " + exception.GetType().Name);
            }
            return uploaded;
        }

        internal static long ReadMemAvailableKilobytes()
        {
            try
            {
                foreach (string line in File.ReadAllLines("/proc/meminfo"))
                {
                    if (!line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                        continue;
                    string value = line.Substring("MemAvailable:".Length).Trim();
                    int space = value.IndexOf(' ');
                    if (space > 0)
                        value = value.Substring(0, space);
                    long kilobytes;
                    if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out kilobytes))
                        return kilobytes;
                }
            }
            catch
            {
            }
            return long.MaxValue;
        }

        internal static long ReadStatusKilobytes(string key)
        {
            try
            {
                foreach (string line in File.ReadAllLines("/proc/self/status"))
                {
                    if (!line.StartsWith(key, StringComparison.Ordinal))
                        continue;
                    string value = line.Substring(key.Length).Trim();
                    int space = value.IndexOf(' ');
                    if (space > 0)
                        value = value.Substring(0, space);
                    long kilobytes;
                    if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out kilobytes))
                        return kilobytes;
                }
            }
            catch
            {
            }
            return 0;
        }
    }
}

