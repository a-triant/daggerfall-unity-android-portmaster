#if UNITY_EDITOR
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop
{
    public sealed class PortableRuntimeV2OcclusionVolumeDiagnosticsWindow : EditorWindow
    {
        [MenuItem("Portable Runtime V2/Diagnostics/Occlusion Volume Prototype")]
        private static void Open()
        {
            GetWindow<PortableRuntimeV2OcclusionVolumeDiagnosticsWindow>(
                "V2 Occlusion Volumes");
        }

        private void OnEnable()
        {
            EditorApplication.update += Repaint;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Repaint;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("§64.2 Current Camera Volume Prototype",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Editor only. OFF releases volume visibility leases immediately. " +
                "NEAR/MID/FAR presentation ownership remains active.",
                MessageType.Info);

            bool enabled =
                PortableRuntimeV2RK3326Profile.VisibilityOcclusionEnabledForDiagnostics;
            bool next = EditorGUILayout.ToggleLeft(
                enabled ? "Volume provider ON" : "Volume provider OFF",
                enabled);
            if (next != enabled)
                PortableRuntimeV2RK3326Profile.SetVisibilityOcclusionEnabledForDiagnostics(next);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button(enabled ? "Turn OFF and restore leases" : "Turn ON"))
                    PortableRuntimeV2RK3326Profile.SetVisibilityOcclusionEnabledForDiagnostics(!enabled);
            }

            PortableRuntimeV2OcclusionVolumeStatistics stats =
                PortableRuntimeV2RK3326Profile.VolumeOcclusionStatistics;
            PortableRuntimeV2VisibilityManagerStatus manager =
                PortableRuntimeV2RK3326Profile.VisibilityStatus;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Current frame", EditorStyles.boldLabel);
            Row("Registered groups", stats.RegisteredGroups);
            Row("Certified source groups", stats.CertifiedSourceGroups);
            Row("Opaque source triangles", stats.SourceOpaqueTriangles);
            Row("Derived exact polygons", stats.DerivedOccluderPolygons);
            Row("Camera candidates", stats.CurrentCameraCandidateOccluders);
            Row("Target groups", stats.CurrentCameraTargetGroups);
            Row("Containment tests", stats.VolumeContainmentTests);
            Row("Proven occluded groups", stats.ProvenOccludedGroups);
            Row("Rejected / ambiguous", stats.RejectedOrAmbiguousGroups);
            Row("Suppressed renderers", manager.SuppressedRenderers);
            Row("Candidate build ms", stats.CurrentCameraBuildMilliseconds, "F3");
            Row("Volume evaluation ms", stats.EvaluationMilliseconds, "F3");
            Row("Managed allocation bytes", stats.ManagedAllocationBytes);
            EditorGUILayout.LabelField("Current proof ready",
                stats.CurrentCameraProofReady ? "yes" : "no");
        }

        private static void Row(string label, int value)
        {
            EditorGUILayout.LabelField(label, value.ToString());
        }

        private static void Row(string label, long value)
        {
            EditorGUILayout.LabelField(label, value.ToString());
        }

        private static void Row(string label, float value, string format)
        {
            EditorGUILayout.LabelField(label, value.ToString(format));
        }
    }
}
#endif
