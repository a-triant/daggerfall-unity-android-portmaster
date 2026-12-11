#if (UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS) && (UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC)
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2OptimizationManager
    {
        void OnDisable() { PortableRuntimeV2FpsBottleneckDiagnostics.Stop("owner-disabled"); }
        void OnApplicationQuit() { PortableRuntimeV2FpsBottleneckDiagnostics.Stop("application-quit"); }

        void DrawFpsDiagnostics()
        {
            string[] rows =
            {
                "Capture normal FAR (30 seconds)",
                "Capture frozen tier evaluation (30 seconds)",
                "Capture snow rendering OFF (30 seconds)",
                "Capture snow simulation PAUSED (30 seconds)",
                "Stop capture / restore",
                "Back",
            };
            DrawRows(rows, BodyLeft, BodyTop, BodyWidth, 34f);
            TextBlock[] blocks =
            {
                TextBlock.Body(PortableRuntimeV2FpsBottleneckDiagnostics.Status).First(),
                TextBlock.Small("No cache writes. Capture closes this menu; remain stationary. Results go to the bounded runtime log."),
            };
            DrawTextStack(blocks, BodyTop + rows.Length * 34f + 6f, BodyBottom);
        }

        bool ActivateFpsDiagnostics()
        {
            if (page != Page.FpsDiagnostics) return false;
            if (selectedRow < 4)
            {
                if (IsJobActive(GetDisplayedJobStatus())) { uiNotice = "Finish the active job before capture."; return true; }
                PortableRuntimeV2FpsBottleneckDiagnostics.Start((PortableRuntimeV2FpsMode)selectedRow);
                // Use the existing release barrier and modal ownership path.
                BeginContinue();
            }
            else if (selectedRow == 4) PortableRuntimeV2FpsBottleneckDiagnostics.Stop("owner-stop");
            else { page = Page.OptimizationSettings; selectedRow = 4; }
            return true;
        }
    }
}
#endif
