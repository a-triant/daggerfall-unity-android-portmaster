using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated memory counter logger.
    ///
    /// The component is created only when the process environment contains
    /// DFU_MEMORY_COUNTERS=1. Any other value, a missing variable, or an
    /// unreadable environment leaves the runtime completely untouched: no
    /// GameObject, no Update callback, no allocation and no log output.
    ///
    /// When active it survives scene transitions and logs one line at startup
    /// and one line about every five seconds for the whole process lifetime,
    /// including the startup/setup wizard screens and the title menu.
    ///
    /// This is diagnostics only. It reads counters and never writes game
    /// state, transforms, saves, settings, or renderer ownership.
    /// </summary>
    public sealed class PortableRuntimeV2MemoryCountersDiagnostics : MonoBehaviour
    {
        public const string ActivationEnvironmentVariable = "DFU_MEMORY_COUNTERS";
        public const string LogPrefix = "[DFU_MEMORY_COUNTERS]";

        private const string ActivationValue = "1";
        private const double LogIntervalSeconds = 5.0;
        private const int LineCapacity = 512;
        private const int FrameSampleCapacity = 1024;

        private static PortableRuntimeV2MemoryCountersDiagnostics activeInstance;
        private static StringBuilder line;

        private readonly float[] frameDeltas = new float[FrameSampleCapacity];
        private readonly float[] frameSort = new float[FrameSampleCapacity];
        private int frameSamples;
        private double frameTotal;
        private float frameMax;
        private double nextLogTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // A live instance already owns logging for this process.
            if (activeInstance != null)
                return;

            if (!IsActivationRequested())
                return;

            var host = new GameObject("PortableRuntimeV2MemoryCountersDiagnostics");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<PortableRuntimeV2MemoryCountersDiagnostics>();
        }

        /// <summary>
        /// True only for an explicit DFU_MEMORY_COUNTERS=1 request. Off by
        /// default; a missing, empty, other, or unreadable value is off.
        /// </summary>
        public static bool IsActivationRequested()
        {
            string value;
            try
            {
                value = Environment.GetEnvironmentVariable(ActivationEnvironmentVariable);
            }
            catch (Exception)
            {
                return false;
            }

            return value != null && value.Trim() == ActivationValue;
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            activeInstance = this;

            if (line == null)
                line = new StringBuilder(LineCapacity, LineCapacity);

            WriteLine();

            nextLogTime = Time.realtimeSinceStartupAsDouble + LogIntervalSeconds;
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            if (frameSamples < frameDeltas.Length)
            {
                frameDeltas[frameSamples++] = delta;
                frameTotal += delta;
                if (delta > frameMax)
                    frameMax = delta;
            }

            // Per-frame path: a few float operations and one double compare.
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextLogTime)
                return;

            nextLogTime = now + LogIntervalSeconds;
            WriteLine();
            frameSamples = 0;
            frameTotal = 0;
            frameMax = 0f;
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
                activeInstance = null;
        }

        private void WriteLine()
        {
            if (line == null)
                line = new StringBuilder(LineCapacity, LineCapacity);

            string sceneName;
            try
            {
                sceneName = SceneManager.GetActiveScene().name;
            }
            catch (Exception)
            {
                sceneName = "?";
            }

            line.Length = 0;
            line.Append(LogPrefix);
            line.Append(" t=").Append(FormatDouble(Time.realtimeSinceStartup));
            line.Append(" frame=").Append(Time.frameCount);
            line.Append(" scene=").Append(string.IsNullOrEmpty(sceneName) ? "?" : sceneName);
            line.Append(" allocated=").Append(Profiler.GetTotalAllocatedMemoryLong());
            line.Append(" reserved=").Append(Profiler.GetTotalReservedMemoryLong());
            line.Append(" monoUsed=").Append(Profiler.GetMonoUsedSizeLong());
            line.Append(" monoHeap=").Append(Profiler.GetMonoHeapSizeLong());
            line.Append(" gfxDriver=").Append(Profiler.GetAllocatedMemoryForGraphicsDriver());
            line.Append(" texture=").Append(Texture.currentTextureMemory);
            line.Append(" gcTotal=").Append(GC.GetTotalMemory(false));
            line.Append(" gc0=").Append(GC.CollectionCount(0));
            line.Append(" gc1=").Append(GC.CollectionCount(1));
            line.Append(" gc2=").Append(GC.CollectionCount(2));
            if (frameSamples > 0)
            {
                Array.Copy(frameDeltas, frameSort, frameSamples);
                Array.Sort(frameSort, 0, frameSamples);
                int p95Index = (int)((frameSamples - 1) * 0.95f);
                line.Append(" dtAvgMs=").Append(FormatDouble(1000.0 * frameTotal / frameSamples));
                line.Append(" dtP95Ms=").Append(FormatDouble(1000.0 * frameSort[p95Index]));
                line.Append(" dtMaxMs=").Append(FormatDouble(1000.0 * frameMax));
                line.Append(" dtFrames=").Append(frameSamples);
            }
            else
            {
                line.Append(" dtAvgMs=0.000 dtP95Ms=0.000 dtMaxMs=0.000 dtFrames=0");
            }

            Debug.Log(line.ToString());
        }

        private static string FormatDouble(double value)
        {
            return value.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
