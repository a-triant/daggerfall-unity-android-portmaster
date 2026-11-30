#if UNITY_EDITOR
using UnityEditor;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Explicit Editor control for the same bounded recorder used by the
    /// development payload. The development payload also auto-arms after a
    /// stationary exterior state so the handheld needs no synthetic input.
    /// </summary>
    internal static class PortableRuntimeV2FrameWorkDiagnosticsMenu
    {
        private const string ArmMenuPath =
            "Portable Runtime V2/Frame Work/ARM NEXT PROFILE";
        private const string CancelMenuPath =
            "Portable Runtime V2/Frame Work/CANCEL PROFILE";

        [MenuItem(ArmMenuPath)]
        private static void ArmNextProfile()
        {
            if (PortableRuntimeV2FrameWorkDiagnostics.Arm(
                    reason: "Editor menu"))
            {
                PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(
                    "Editor menu");
            }
        }

        [MenuItem(ArmMenuPath, true)]
        private static bool ValidateArmNextProfile()
        {
            return EditorApplication.isPlaying &&
                !PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
        }

        [MenuItem(CancelMenuPath)]
        private static void CancelProfile()
        {
            PortableRuntimeV2FrameWorkDiagnostics.Cancel("Editor menu");
        }

        [MenuItem(CancelMenuPath, true)]
        private static bool ValidateCancelProfile()
        {
            return EditorApplication.isPlaying &&
                PortableRuntimeV2FrameWorkDiagnostics.IsCapturing;
        }
    }
}
#endif
