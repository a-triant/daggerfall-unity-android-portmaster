#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2OptimizationManager
    {
        private static string[] ArrayActions136() => new[]
        {
            "Array Prepare / Resume",
            "Array Verify",
            "Array Reload",
            "Fresh Array Generation...",
            "Back",
        };

        private void DrawArrayFreshPage()
        {
            bool confirm = page == Page.ConfirmFreshArray;
            string[] rows = confirm
                ? new[] { "Generate new Array cache from source", "Back" }
                : new[] { "Start new source generation...", "Resume source generation", "Back" };
            DrawRows(rows, BodyLeft, 70f, BodyWidth, 34f);
            TextBlock[] blocks =
            {
                TextBlock.Body("Fresh rebuilds exterior RMB Array records from original source data.\n" +
                    "Dungeon (RDB) and Action arrays are built at runtime from live block textures and are not part of this generator.\n" +
                    "The active cache and legacy files remain safe. A complete validated pack/index is selected only after success.\n" +
                    "Pause/Cancel retains staging. Resume revalidates completed staging records before reuse. No FAR data is changed.").First(),
            };
            float bottom = 70f + rows.Length * 34f + 6f;
            DrawTextStack(blocks, bottom, BodyBottom);
        }

        private bool ActivateArrayFreshPage()
        {
            if (page == Page.ArrayFreshActions)
            {
                if (selectedRow == 0) { page = Page.ConfirmFreshArray; selectedRow = 1; }
                else if (selectedRow == 1) StartArrayFresh(true); else GoBack();
                return true;
            }
            if (page == Page.ConfirmFreshArray) { if (selectedRow == 0) StartArrayFresh(false); else GoBack(); return true; }
            return false;
        }

        private void StartArrayFresh(bool resume)
        {
            if (!PortableRuntimeV2RuntimeCookerPoc.TryStartFreshArrayGeneration(resume, out string error))
            {
                uiNotice = "Fresh Array rejected: " + error;
                return;
            }
            uiNotice = string.Empty;
            ResetActivity(resume ? "fresh Array resume started" : "fresh Array generation started");
            jobReturnPage = Page.ArrayFreshActions;
            page = Page.JobStatus;
            selectedRow = 0;
        }
    }
}
#endif
