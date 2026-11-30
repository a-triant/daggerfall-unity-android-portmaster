#if UNITY_EDITOR
using System.Globalization;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Editor/development-only controls for the first 650/600 live
    /// qualification. These commands do not start or stop Play Mode and do
    /// not move the player or camera.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingEditor
    {
        private const string Root =
            "Portable Runtime V2/Steady State/Exterior Distance Culling/";
        private const string EnablePath = Root + "Enable Qualification 650/600";
        private const string DisablePath = Root + "Disable And Restore";
        private const string StatusPath = Root + "Status";

        static PortableRuntimeV2ExteriorCombinedModelsDistanceCullingEditor()
        {
        }

        [MenuItem(EnablePath)]
        public static void EnableQualification650600()
        {
            string error;
            if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.EnableQualification(out error))
                Debug.LogError("Exterior CombinedModels distance culling qualification failed closed: " + error);
            else
                Debug.Log("Exterior CombinedModels distance culling qualification enabled at 650/600 scene units.");
        }

        [MenuItem(EnablePath, true)]
        private static bool ValidateEnableQualification650600()
        {
            return EditorApplication.isPlaying && !EditorApplication.isPaused;
        }

        [MenuItem(DisablePath)]
        public static void DisableAndRestore()
        {
            string error;
            if (!PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.DisableAndRestore(out error))
                Debug.LogError("Exterior CombinedModels distance culling restore failed: " + error);
            else
                Debug.Log("Exterior CombinedModels distance culling disabled; manager-owned renderer states restored.");
        }

        [MenuItem(DisablePath, true)]
        private static bool ValidateDisableAndRestore()
        {
            return EditorApplication.isPlaying && !EditorApplication.isPaused;
        }

        [MenuItem(StatusPath)]
        public static void Status()
        {
            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus status =
                PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.GetStatus();
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "Exterior CombinedModels distance culling: enabled={0} thresholds={1:0.###}/{2:0.###} reference={3} eligible={4} culled={5} near={6} ownedDisabled={7} externalOrIgnored={8} culledMesh={9} submeshes/{10} vertices/{11} triangles refreshes={12} lastCause={13} restore={14} error={15}",
                status.FeatureEnabled,
                status.CullThreshold,
                status.RestoreThreshold,
                status.HasReferencePosition ? status.ReferencePosition.ToString("F2", CultureInfo.InvariantCulture) : "unavailable",
                status.EligibleResidentRendererCount,
                status.CurrentlyCulledCount,
                status.CurrentlyNearNotCulledCount,
                status.ManagerOwnedDisabledCount,
                status.ExternallyDisabledOrIgnoredCount,
                status.ApproximateCulledSubmeshCount,
                status.ApproximateCulledVertexCount,
                status.ApproximateCulledTriangleCount,
                status.RefreshCount,
                status.LastRefreshCause ?? "none",
                status.RestoreState ?? "unknown",
                status.LastError ?? "none"));
        }
    }
}
#endif
