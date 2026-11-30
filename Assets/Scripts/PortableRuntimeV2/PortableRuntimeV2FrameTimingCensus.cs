using System;
using System.Globalization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded, opt-in CPU/GPU frame-time census for the city FPS work.
    ///
    /// It is dormant unless DFU_FRAME_TIMING=1. Once enabled it captures the
    /// Unity frame timing once per frame and emits one aggregate line every
    /// 30 seconds: CPU frame, CPU main thread, render thread and GPU time.
    /// That separates a CPU-bound city from a fill-rate/GPU-bound one without
    /// changing rendering, quality or user settings.
    /// </summary>
    public sealed class PortableRuntimeV2FrameTimingCensus : MonoBehaviour
    {
        private const string LogPrefix = "[PRV2 FT] ";
        private const string EnableVariable = "DFU_FRAME_TIMING";
        private const float ReportSeconds = 30f;

        private static bool installed;
        private static readonly bool enabled = EnableVariableValue();

        private readonly FrameTiming[] buffer = new FrameTiming[1];
        private float nextReport;
        private int samples;
        private double cpuSum;
        private double mainSum;
        private double renderSum;
        private double gpuSum;
        private double cpuMax;
        private double mainMax;
        private double renderMax;
        private double gpuMax;
        private bool unavailable;
        private bool unavailableLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!enabled || installed)
                return;
            installed = true;
            var host = new GameObject("PortableRuntimeV2FrameTimingCensus");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<PortableRuntimeV2FrameTimingCensus>();
        }

        private void Update()
        {
            if (unavailable)
                return;

            float now = Time.realtimeSinceStartup;
            if (nextReport <= 0f)
                nextReport = now + ReportSeconds;
            else if (now >= nextReport)
            {
                Report();
                nextReport = now + ReportSeconds;
            }

            try
            {
                FrameTimingManager.CaptureFrameTimings();
                uint count = FrameTimingManager.GetLatestTimings(1, buffer);
                if (count == 0)
                    return;

                FrameTiming timing = buffer[0];
                samples++;
                cpuSum += timing.cpuFrameTime;
                mainSum += timing.cpuMainThreadFrameTime;
                renderSum += timing.cpuRenderThreadFrameTime;
                gpuSum += timing.gpuFrameTime;
                cpuMax = Math.Max(cpuMax, timing.cpuFrameTime);
                mainMax = Math.Max(mainMax, timing.cpuMainThreadFrameTime);
                renderMax = Math.Max(renderMax, timing.cpuRenderThreadFrameTime);
                gpuMax = Math.Max(gpuMax, timing.gpuFrameTime);
            }
            catch (Exception)
            {
                unavailable = true;
            }
        }

        private void Report()
        {
            if (samples == 0)
            {
                if (!unavailableLogged)
                {
                    unavailableLogged = true;
                    Debug.Log(LogPrefix + "unavailable feature=" +
                        FeatureEnabled().ToString(CultureInfo.InvariantCulture) +
                        " samples=0");
                }
                return;
            }

            int count = samples;
            Debug.Log(LogPrefix +
                "samples=" + count.ToString(CultureInfo.InvariantCulture) +
                " feature=" + FeatureEnabled().ToString(CultureInfo.InvariantCulture) +
                " cpuAvg=" + Avg(cpuSum, count) +
                " cpuMax=" + Ms(cpuMax) +
                " mainAvg=" + Avg(mainSum, count) +
                " mainMax=" + Ms(mainMax) +
                " renderAvg=" + Avg(renderSum, count) +
                " renderMax=" + Ms(renderMax) +
                " gpuAvg=" + Avg(gpuSum, count) +
                " gpuMax=" + Ms(gpuMax));

            samples = 0;
            cpuSum = 0;
            mainSum = 0;
            renderSum = 0;
            gpuSum = 0;
            cpuMax = 0;
            mainMax = 0;
            renderMax = 0;
            gpuMax = 0;
        }

        private static string Avg(double sum, int count)
        {
            return (sum / count).ToString("F2", CultureInfo.InvariantCulture);
        }

        private static string Ms(double value)
        {
            return value.ToString("F2", CultureInfo.InvariantCulture);
        }

        private static int FeatureEnabled()
        {
            try
            {
                return FrameTimingManager.IsFeatureEnabled() ? 1 : 0;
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
