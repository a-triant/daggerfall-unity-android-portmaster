#if UNITY_EDITOR
using UnityEditor;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Explicit opt-in for the steady-state isolation overlay in Editor Play
    /// Mode. The default is off; a player build uses the explicit isolation
    /// scripting define instead.
    /// </summary>
    [InitializeOnLoad]
    internal static class PortableRuntimeV2SteadyStateIsolationEditorToggle
    {
        private const string MenuPath =
            "Portable Runtime V2/Diagnostics/Toggle Steady-State Isolation Overlay";
        private const string EditorPrefsKey =
            "DaggerfallUnity.PortableRuntimeV2.SteadyStateIsolationEnabled";

        static PortableRuntimeV2SteadyStateIsolationEditorToggle()
        {
#if PORTABLE_RUNTIME_V2_ISOLATION
            PortableRuntimeV2Config.IsolationInstrumentationEnabled = true;
#else
            PortableRuntimeV2SteadyStateIsolationController.SetEditorDiagnosticsEnabled(
                EditorPrefs.GetBool(EditorPrefsKey, false));
#endif
        }

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            bool enabled = !PortableRuntimeV2Config.IsolationInstrumentationEnabled;
            EditorPrefs.SetBool(EditorPrefsKey, enabled);
            PortableRuntimeV2SteadyStateIsolationController.SetEditorDiagnosticsEnabled(
                enabled);
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateToggle()
        {
            Menu.SetChecked(
                MenuPath,
                PortableRuntimeV2Config.IsolationInstrumentationEnabled);
            return true;
        }
    }
}
#endif
