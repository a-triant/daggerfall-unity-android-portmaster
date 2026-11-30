#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
using System;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using DaggerfallWorkshop.Game;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2FpsStage
    {
        Owner, Visibility, PreCull, Registration, Evaluation, Scheduler, Projection, Distance, Switch,
        BuildQueue, ProxyBuild, Candidate, CacheConsume, SourceColors, BaseProxy,
        Identity, SharedRead, Mapping, IndexLoad, PayloadRead, Decompress, Crc,
        PayloadHash, MeshHash, Silhouette, MeshCreate, Material, ProxyInstall,
        ProxyRelease, Observer, FramePeriod, MainMarker, RenderMarker,
        ParticleMarker, GcAllocatedBytes, Count
    }
    public enum PortableRuntimeV2FpsEvent
    {
        EvaluationTicks, TargetEvaluations, Transitions, Reapplications,
        MappingFound, MappingAbsent, MappingMismatch, PayloadRejected,
        SharedCandidateAccepted, LegacyCandidateAccepted, ProxyInstalled, Count
    }
    public enum PortableRuntimeV2FpsMode { Normal, FreezeTiers, SnowRenderOff, SnowPauseSimulation }
    public struct PortableRuntimeV2FpsCensus
    {
        public int Loaded, Requested, Active, Shared, Legacy, UnknownOrGeneric,
            Suppressed, ArraySuppressed, ArraySource, StockSource, VisibilitySuppressed, Pending, Unavailable;
    }

    /// <summary>Fixed-memory histogram. Percentiles are explicitly upper bounds, never exact quantiles.</summary>
    public sealed class PortableRuntimeV2FpsAggregate
    {
        // 0..1 us, 1..2 us, ... up to 2^31 us, then overflow.
        readonly long[] bins = new long[33];
        public long Count { get; private set; }
        public double Sum { get; private set; }
        public double Maximum { get; private set; }
        public void Add(double microseconds)
        {
            if (double.IsNaN(microseconds) || double.IsInfinity(microseconds) || microseconds < 0) return;
            Count++; Sum += microseconds; Maximum = Math.Max(Maximum, microseconds);
            int i = 0; double ceiling = 1;
            while (i < bins.Length - 1 && microseconds > ceiling) { i++; ceiling *= 2; }
            bins[i]++;
        }
        public double P95Upper
        {
            get
            {
                if (Count == 0) return double.NaN;
                long rank = (long)Math.Ceiling(Count * .95), seen = 0;
                for (int i = 0; i < bins.Length; i++)
                { seen += bins[i]; if (seen >= rank) return i == bins.Length - 1 ? double.PositiveInfinity : Math.Pow(2, i); }
                return double.NaN;
            }
        }
    }

    public static class PortableRuntimeV2FpsBottleneckDiagnostics
    {
        public struct Scope : IDisposable
        {
            readonly PortableRuntimeV2FpsStage stage;
            readonly long ticks;
            readonly int epoch;
            readonly int phase;
            internal Scope(PortableRuntimeV2FpsStage stage, long ticks, int epoch)
            { this.stage = stage; this.ticks = ticks; this.epoch = epoch; this.phase = Phase; }
            public void Dispose()
            {
                if (ticks != 0 && Active && epoch == captureEpoch)
                    stages[phase, (int)stage].Add((Stopwatch.GetTimestamp() - ticks) * (1000000d / Stopwatch.Frequency));
            }
        }
        const int MaximumRows = 512;
        static PortableRuntimeV2FpsAggregate[,] stages;
        static long[,] events;
        static ProfilerRecorder[] recorders;
        static string[] recorderNames;
        static readonly string[][] markerNames = {
            new[] { "CPU Main Thread Frame Time", "Main Thread" },
            new[] { "CPU Render Thread Frame Time", "Render Thread" },
            new[] { "ParticleSystem.Update", "ParticleSystem.UpdateAll" },
            new[] { "GC Allocated In Frame" }
        };
        static readonly PortableRuntimeV2FpsStage[] markerStages = {
            PortableRuntimeV2FpsStage.MainMarker, PortableRuntimeV2FpsStage.RenderMarker,
            PortableRuntimeV2FpsStage.ParticleMarker, PortableRuntimeV2FpsStage.GcAllocatedBytes
        };
        static float start, stableSince, measuringSince, previousTick, lastTransition;
        static float firstGameplay, queuesDrained;
        static int revision, tracked, captureEpoch, frameSamples;
        static bool measuring, haveControl;
        static PortableRuntimeV2ScreenSpaceTierManager manager;
        static Camera camera;
        static Vector3 position;
        static Quaternion rotation;
        static Matrix4x4 projection;
        static Rect pixelRect;
        static int mapX, mapY, weather, width, height;
        static PlayerWeather playerWeather;
        static PortableRuntimeV2FpsCensus lastCensus;
        static int lastCensusOmitted, cullingMask;
        static bool farEnabled;
        static int[] gcStart;
        static ParticleSystem[] snow;
        static bool[] snowPlaying, snowPaused;
        static ParticleSystemRenderer[] snowRenderers;
        static bool[] snowRendererEnabled;
        public static bool Active { get; private set; }
        public static PortableRuntimeV2FpsMode Mode { get; private set; }
        public static bool FreezeEvaluation { get { return Active && measuring && Mode == PortableRuntimeV2FpsMode.FreezeTiers; } }
        public static string Status { get; private set; } = "Idle. Explicit capture only.";
        public static string LastReport { get; private set; }

        public static Scope Enter(PortableRuntimeV2FpsStage stage)
        { return Active ? new Scope(stage, Stopwatch.GetTimestamp(), captureEpoch) : default(Scope); }
        static int Phase { get { return measuring ? 1 : 0; } }
        static void Add(PortableRuntimeV2FpsStage stage, double value) { stages[Phase, (int)stage].Add(value); }
        public static void Count(PortableRuntimeV2FpsEvent kind) { if (Active) events[Phase, (int)kind]++; }
        public static void NoteTierApplication(bool changed, bool reapplication)
        {
            if (!Active) return;
            if (changed) { Count(PortableRuntimeV2FpsEvent.Transitions); lastTransition = Time.unscaledTime; }
            if (reapplication) { Count(PortableRuntimeV2FpsEvent.Reapplications); lastTransition = Time.unscaledTime; }
        }

        public static void Start(PortableRuntimeV2FpsMode mode)
        {
            if (Active) Stop("replaced");
            Mode = mode; captureEpoch++; measuring = false; haveControl = false;
            start = Time.unscaledTime; previousTick = start; stableSince = start; lastTransition = start;
            firstGameplay = queuesDrained = -1; frameSamples = 0; manager = null; camera = null;
            stages = new PortableRuntimeV2FpsAggregate[2, (int)PortableRuntimeV2FpsStage.Count];
            for (int p = 0; p < 2; p++) for (int s = 0; s < (int)PortableRuntimeV2FpsStage.Count; s++)
                stages[p, s] = new PortableRuntimeV2FpsAggregate();
            events = new long[2, (int)PortableRuntimeV2FpsEvent.Count];
            gcStart = new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };
            StartRecorders(); Active = true; Status = "Armed: close menu; wait for stable exterior and drained queues.";
            Debug.Log("[Phase137] armed mode=" + mode + " observerTicks=" + Stopwatch.GetTimestamp() + " observerFrequency=" + Stopwatch.Frequency + " bounded=120s-arm+30s-sample");
        }

        static void StartRecorders()
        {
            recorders = new ProfilerRecorder[markerNames.Length]; recorderNames = new string[markerNames.Length];
            for (int i = 0; i < markerNames.Length; i++)
            {
                var categories = i == 3 ? new[] { ProfilerCategory.Memory, ProfilerCategory.Internal }
                    : new[] { ProfilerCategory.Internal, ProfilerCategory.Scripts };
                foreach (var category in categories)
                {
                    foreach (string name in markerNames[i])
                    {
                        try
                        {
                            var r = ProfilerRecorder.StartNew(category, name, 1);
                            if (r.Valid) { recorders[i] = r; recorderNames[i] = name; break; }
                            r.Dispose();
                        }
                        catch (Exception) { /* Unsupported in release: report N/A. */ }
                    }
                    if (recorderNames[i] != null) break;
                }
            }
        }

        public static void Tick(float now, PortableRuntimeV2ScreenSpaceTierManager currentManager, int registrationPending, int trackedCount)
        {
            if (!Active) return;
            using (Enter(PortableRuntimeV2FpsStage.Observer))
            {
                try
                {
                    if (now < previousTick || now - start > 150f) { Stop("clock-reset-or-timeout"); return; }
                    Camera currentCamera = Camera.main;
                    GameManager game = GameManager.HasInstance ? GameManager.Instance : null;
                    bool ready = game != null && game.IsPlayingGame() && game.StreamingWorld != null &&
                        game.StreamingWorld.IsInit && !game.StreamingWorld.IsRepositioningPlayer &&
                        game.PlayerEnterExit != null && !game.PlayerEnterExit.IsPlayerInside;
                    if (ready && firstGameplay < 0) firstGameplay = now - start;
                    bool drained = registrationPending == 0 && PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount == 0;
                    if (drained && ready && queuesDrained < 0) queuesDrained = now - start;
                    bool eligible = ready && drained && currentManager != null && currentCamera != null &&
                        !PortableRuntimeV2OptimizationManager.OwnsStartupInterface;
                    bool matches = eligible && Matches(currentManager, currentCamera, trackedCount, game);
                    if (measuring && !matches) { Stop("INVALID-control-or-queue-change"); return; }
                    if (!measuring)
                    {
                        if (now - start > 120f) { Stop("no-settled-control-within-120s"); return; }
                        if (!eligible || !matches || now - lastTransition < 5f || !currentManager.DiagnosticAllSampled)
                        {
                            stableSince = now;
                            if (eligible) Remember(currentManager, currentCamera, trackedCount, game);
                            else haveControl = false;
                            previousTick = now; return;
                        }
                        if (now - stableSince < 5f) { previousTick = now; return; }
                        // This is an explicit readiness predicate, not proof of every possible asynchronous job being idle.
                        // Census and particle discovery happen before the sample boundary.
                        string census = Census();
                        if (Mode == PortableRuntimeV2FpsMode.FreezeTiers &&
                            (!farEnabled || lastCensus.Active == 0 || lastCensusOmitted != 0 || lastCensus.Loaded != trackedCount || currentManager.RegisteredTargetCount != trackedCount))
                            throw new InvalidOperationException("Incomplete FAR scene cannot be frozen");
                        ApplySnowIsolation(game);
                        Debug.Log("[Phase137] sample-begin mode=" + Mode + " sinceArm=" + (now-start).ToString("F3", CultureInfo.InvariantCulture) + " observerTicks=" + Stopwatch.GetTimestamp() + "\n" + ControlMetadata() + "\n" + census);
                        measuring = true; measuringSince = now; previousTick = now;
                        gcStart = new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };
                        Status = "Sampling 30 seconds. Moving, opening UI, or queue changes invalidate.";
                        return;
                    }
                    Add(PortableRuntimeV2FpsStage.FramePeriod, (now - previousTick) * 1000000d);
                    frameSamples++;
                    for (int i = 0; i < recorders.Length; i++)
                        if (recorders[i].Valid && recorders[i].Count > 0)
                            Add(markerStages[i], recorders[i].LastValue / (i == 3 ? 1d : 1000d));
                    previousTick = now;
                    if (now - measuringSince >= 30f) Stop("complete");
                }
                catch (Exception e) { Stop("INVALID-observer-" + e.GetType().Name); }
            }
        }

        static bool Matches(PortableRuntimeV2ScreenSpaceTierManager m, Camera c, int n, GameManager g)
        {
            return haveControl && ReferenceEquals(manager, m) && camera == c && revision == m.DiagnosticRevision && tracked == n &&
                (c.transform.position - position).sqrMagnitude < .000001f && Quaternion.Angle(c.transform.rotation, rotation) < .01f &&
                c.cullingMask == cullingMask && c.projectionMatrix == projection && c.pixelRect == pixelRect && Screen.width == width && Screen.height == height &&
                g.StreamingWorld.MapPixelX == mapX && g.StreamingWorld.MapPixelY == mapY &&
                (playerWeather == null ? -1 : (int)playerWeather.WeatherType) == weather &&
                PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled == farEnabled;
        }
        static void Remember(PortableRuntimeV2ScreenSpaceTierManager m, Camera c, int n, GameManager g)
        {
            haveControl = true; manager = m; camera = c; revision = m.DiagnosticRevision; tracked = n;
            position = c.transform.position; rotation = c.transform.rotation; projection = c.projectionMatrix; pixelRect = c.pixelRect; cullingMask = c.cullingMask;
            mapX = g.StreamingWorld.MapPixelX; mapY = g.StreamingWorld.MapPixelY;
            playerWeather = g.PlayerObject == null ? null : g.PlayerObject.GetComponent<PlayerWeather>();
            weather = playerWeather == null ? -1 : (int)playerWeather.WeatherType;
            width = Screen.width; height = Screen.height; farEnabled = PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled;
        }

        static void ApplySnowIsolation(GameManager g)
        {
            if (Mode != PortableRuntimeV2FpsMode.SnowRenderOff && Mode != PortableRuntimeV2FpsMode.SnowPauseSimulation) return;
            var root = playerWeather == null ? null : playerWeather.SnowParticles;
            ApplySnowRoot(root);
        }
        static void ApplySnowRoot(GameObject root)
        {
            if (root == null || !root.activeInHierarchy) throw new InvalidOperationException("Snow is not active");
            if (Mode == PortableRuntimeV2FpsMode.SnowRenderOff)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.isPlaying && ps.gameObject.activeInHierarchy && ps.main.cullingMode != ParticleSystemCullingMode.AlwaysSimulate)
                        throw new InvalidOperationException("Renderer-only isolation requires AlwaysSimulate on running snow systems");
                snowRenderers = root.GetComponentsInChildren<ParticleSystemRenderer>(true);
                snowRendererEnabled = new bool[snowRenderers.Length];
                for (int i = 0; i < snowRenderers.Length; i++) { snowRendererEnabled[i] = snowRenderers[i].enabled; snowRenderers[i].enabled = false; }
            }
            else
            {
                snow = root.GetComponentsInChildren<ParticleSystem>(true);
                snowPlaying = new bool[snow.Length]; snowPaused = new bool[snow.Length];
                for (int i = 0; i < snow.Length; i++) { snowPlaying[i] = snow[i].isPlaying; snowPaused[i] = snow[i].isPaused; }
                for (int i = 0; i < snow.Length; i++) if (snowPlaying[i]) snow[i].Pause(false);
            }
        }
        static void RestoreSnow()
        {
            if (snowRenderers != null) for (int i = 0; i < snowRenderers.Length; i++)
                if (snowRenderers[i] != null) snowRenderers[i].enabled = snowRendererEnabled[i];
            if (snow != null) for (int i = 0; i < snow.Length; i++)
                if (snow[i] != null && snowPlaying[i] && !snowPaused[i]) snow[i].Play(false);
            snowRenderers = null; snowRendererEnabled = null; snow = null; snowPlaying = snowPaused = null;
        }

        public static string Census()
        {
            var c = new PortableRuntimeV2FpsCensus(); var rows = new StringBuilder();
            var targets = Resources.FindObjectsOfTypeAll<PortableRuntimeV2StockCombinedModelsTierTarget>();
            int omitted = 0;
            foreach (var t in targets)
            {
                if (t == null || !t.gameObject.scene.IsValid() || !t.gameObject.scene.isLoaded) continue;
                if (c.Loaded >= MaximumRows) { omitted++; continue; }
                t.AppendFpsCensus(rows, ref c);
            }
            lastCensus = c; lastCensusOmitted = omitted;
            return "census " + JsonUtility.ToJson(c) + " omitted=" + omitted + " rowsAreRepresentationStateNotSubmittedDraws=true\n" + rows;
        }

        static string ControlMetadata()
        {
            var dt = DaggerfallUnity.Instance.WorldTime.Now;
            return "control map=" + mapX + "," + mapY + " camera=" + position.ToString("F4") + " rotation=" + rotation.ToString("F4") +
                " cullingMask=" + cullingMask + " pixels=" + width + "x" + height + " rect=" + pixelRect + " weather=" + weather + " far=" + farEnabled +
                " targetFps=" + Application.targetFrameRate + " vsync=" + QualitySettings.vSyncCount +
                " quality=" + QualitySettings.GetQualityLevel() + " date=" + dt.Year + "/" + dt.Month + "/" + dt.Day +
                " time=" + dt.Hour + ":" + dt.Minute + " snowSystems=" + (snow == null ? 0 : snow.Length) +
                " snowRenderers=" + (snowRenderers == null ? 0 : snowRenderers.Length);
        }

        public static string Stop(string reason)
        {
            if (!Active) return LastReport ?? Status;
            float now = Time.unscaledTime;
            Active = false; // Unfreeze before any report formatting or potentially failing cleanup.
            bool wasMeasuring = measuring; measuring = false;
            try { RestoreSnow(); }
            finally { if (recorders != null) for (int i = 0; i < recorders.Length; i++) recorders[i].Dispose(); }
            var report = new StringBuilder("[Phase137] end reason=").Append(reason).Append(" mode=").Append(Mode)
                .Append(" frames=").Append(frameSamples).Append(" sampleSeconds=").Append(wasMeasuring ? now-measuringSince : 0)
                .Append(" armSeconds=").Append(now-start).Append(" firstGameplayStateSeconds=").Append(firstGameplay)
                .Append(" firstQueuesDrainedSeconds=").Append(queuesDrained)
                .Append(" sampleStartSeconds=").Append(wasMeasuring ? measuringSince-start : -1)
                .Append(" observerTicks=").Append(Stopwatch.GetTimestamp())
                .Append("\nTimings are inclusive WALL upper bounds on CPU work, overlapping; GC metric is bytes; p95 is histogram upper bound.\n");
            for (int p = 0; p < 2; p++)
            {
                double seconds = Math.Max(.000001, p == 0 ? (wasMeasuring ? measuringSince-start : now-start) : (wasMeasuring ? now-measuringSince : 0));
                for (int s = 0; s < (int)PortableRuntimeV2FpsStage.Count; s++)
                {
                    var a = stages[p,s]; if (a.Count == 0) continue;
                    report.AppendFormat(CultureInfo.InvariantCulture,
                        "phase={0} stage={1} calls={2} perSec={3:F3} mean={4:F3} p95Upper={5:F3} max={6:F3} sum={7:F3} unit={8}\n",
                        p == 0 ? "arming" : "stable", (PortableRuntimeV2FpsStage)s, a.Count, a.Count/seconds,
                        a.Sum/a.Count, a.P95Upper, a.Maximum, a.Sum, s == (int)PortableRuntimeV2FpsStage.GcAllocatedBytes ? "bytes" : "us");
                }
                for (int e = 0; e < (int)PortableRuntimeV2FpsEvent.Count; e++) report.Append("phase=").Append(p)
                    .Append(" event=").Append((PortableRuntimeV2FpsEvent)e).Append(" count=").Append(events[p,e]).Append('\n');
            }
            for (int i = 0; i < recorderNames.Length; i++) report.Append("recorder=").Append(markerStages[i])
                .Append(" name=").Append(recorderNames[i] ?? "N/A").Append(" samples=").Append(stages[1,(int)markerStages[i]].Count).Append('\n');
            report.Append("GC collections during stable or arming: ");
            for (int i = 0; i < 3; i++) report.Append(GC.CollectionCount(i)-gcStart[i]).Append(' ');
            report.Append("\n").Append(Census());
            Status = reason; LastReport = report.ToString(); Debug.Log(LastReport); return LastReport;
        }
    }
}
#endif
