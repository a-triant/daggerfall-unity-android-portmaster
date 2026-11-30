#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>Qualification-only A/B switch for ordinary gameplay RDB submission.</summary>
    [InitializeOnLoad]
    internal static class PortableRuntimeV2RdbCombinedModelsArrayMenu
    {
        private const string ToggleMenuPath =
            "Daggerfall Tools/Portable Runtime V2/Diagnostics/Toggle Ordinary RDB CombinedModels Arrays A-B";

        static PortableRuntimeV2RdbCombinedModelsArrayMenu()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= RestoreBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += RestoreBeforeAssemblyReload;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void RestoreBeforeAssemblyReload()
        {
            PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreAllForEditorDomainReload();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreAllForEditorDomainReload();
        }

        [MenuItem(ToggleMenuPath)]
        private static void Toggle()
        {
            bool enabled = PortableRuntimeV2RdbCombinedModelsArrayOwner.ToggleQualificationOverride();
            Debug.Log("Ordinary RDB CombinedModels array qualification " +
                (enabled ? "ON" : "OFF/restored") + ". " +
                PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary());
        }
    }
}
#endif
