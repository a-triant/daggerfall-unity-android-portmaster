#if UNITY_EDITOR
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    internal static class PortableRuntimeV2FarMeshStageTraceMenu
    {
        private const string ArmMenuPath =
            "Daggerfall Tools/Portable Runtime V2/Diagnostics/Arm FAR Mesh Stage Trace before Away load";

        [MenuItem(ArmMenuPath)]
        private static void ArmForNextAwayLoad()
        {
            PortableRuntimeV2FarMeshStageTrace.ArmForNextEditorCapture();
            Debug.Log("farMeshStageTrace.armed nextEditorCapture=Away-save load targets=6");
        }
    }
}
#endif
