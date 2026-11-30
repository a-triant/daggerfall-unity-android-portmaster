#if UNITY_EDITOR
using UnityEditor;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Explicit Editor action for the development-only bounded terrain
    /// transition recorder.
    /// </summary>
    internal static class PortableRuntimeV2TerrainTransitionDiagnosticMenu
    {
        private const string MenuPath =
            "Portable Runtime V2/Terrain/ARM NEXT TERRAIN TRANSITION";

        [MenuItem(MenuPath)]
        private static void ArmNextTerrainTransition()
        {
            PortableRuntimeV2TerrainTransitionDiagnostic.ArmNextTransition();
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateArmNextTerrainTransition()
        {
            return EditorApplication.isPlaying;
        }
    }
}
#endif
