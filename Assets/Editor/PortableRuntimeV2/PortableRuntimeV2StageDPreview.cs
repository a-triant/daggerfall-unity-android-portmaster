#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Disposable Stage D A/B view. The V2 side uses one atlas material and one
    /// submesh; the reference side uses the per-source stock-style materials
    /// created by the isolated proof page. Neither side changes scene objects.
    /// </summary>
    public sealed class PortableRuntimeV2StageDPreview : EditorWindow
    {
        private const string WindowTitle = "Stage D Atlas A-B Preview";

        private PreviewRenderUtility preview;
        private bool showReference;
        private float yaw = 35f;
        private float pitch = 22f;
        private float distanceScale = 1f;

        [MenuItem("Portable Runtime V2/Stage D/Open Atlas A-B Preview")]
        public static void OpenAtlasPreview()
        {
            PortableRuntimeV2StageDPreview window = GetWindow<PortableRuntimeV2StageDPreview>(WindowTitle);
            window.minSize = new Vector2(560f, 460f);
            window.Show();
            window.Repaint();
        }

        [MenuItem("Portable Runtime V2/Stage D/Close Atlas A-B Preview")]
        public static void CloseAtlasPreview()
        {
            PortableRuntimeV2StageDPreview window = GetWindow<PortableRuntimeV2StageDPreview>(WindowTitle, false);
            if (window != null)
                window.Close();
        }

        [MenuItem("Portable Runtime V2/Stage D/Capture Atlas A-B Preview (Temp PNG)")]
        public static void CaptureAtlasPreviewToTempPng()
        {
            PortableRuntimeV2StageDPage page = PortableRuntimeV2StageDEditor.CurrentTransientPage;
            if (!IsRenderable(page))
            {
                Debug.LogWarning("Portable Runtime V2 Stage D preview: build the isolated atlas proof page first.");
                return;
            }

            PortableRuntimeV2StageDPreview window = GetWindow<PortableRuntimeV2StageDPreview>(WindowTitle);
            window.minSize = new Vector2(560f, 460f);
            window.Show();
            string path = window.CaptureTemporaryPng(page, 960, 640);
            if (!string.IsNullOrEmpty(path))
                Debug.Log("Portable Runtime V2 Stage D preview raster written outside Assets for inspection: " + path);
        }

        private void OnEnable()
        {
            hideFlags = HideFlags.DontSave;
            EnsurePreview();
        }

        private void OnDisable()
        {
            CleanupPreview();
        }

        private void OnDestroy()
        {
            CleanupPreview();
        }

        private void OnGUI()
        {
            EnsurePreview();

            PortableRuntimeV2StageDPage page = PortableRuntimeV2StageDEditor.CurrentTransientPage;
            if (!IsRenderable(page))
            {
                EditorGUILayout.HelpBox(
                    "No live Stage D isolated atlas page is available. Build the Stage B/C proof first, then build Stage D.",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(
                "Isolated A/B only; no scene renderer or suppression state is changed.",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Target", PortableRuntimeV2StageBEditor.CurrentTransientPage.Manifest.TargetIdentity);
            EditorGUILayout.LabelField(
                "Atlas / source textures",
                string.Format(
                    "{0}x{1} / {2}",
                    page.Manifest.Atlas.Width,
                    page.Manifest.Atlas.Height,
                    page.Manifest.Atlas.SourceTextureCount));
            EditorGUILayout.LabelField(
                "V2 geometry / material",
                string.Format(
                    "{0} vertices / {1} indices / 1 material / 1 submesh",
                    page.Manifest.OutputVertexCount,
                    page.Manifest.IndexCount));
            EditorGUILayout.LabelField(
                "Reference geometry / materials",
                string.Format(
                    "{0} source vertices / {1} materials / {2} submeshes",
                    page.Manifest.SourceVertexCount,
                    page.Manifest.ReferenceMaterialCount,
                    page.Manifest.ReferenceSubmeshCount));

            bool nextShowReference = EditorGUILayout.ToggleLeft(
                "Show stock-style per-source reference representation",
                showReference);
            if (nextShowReference != showReference)
            {
                showReference = nextShowReference;
                Repaint();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset view", GUILayout.Width(100f)))
            {
                yaw = 35f;
                pitch = 22f;
                distanceScale = 1f;
                Repaint();
            }
            GUILayout.Label("Drag: orbit   Wheel: zoom", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            Rect previewRect = GUILayoutUtility.GetRect(
                10f,
                360f,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));
            HandlePreviewInput(previewRect);

            if (Event.current.type == EventType.Repaint)
            {
                Texture texture = RenderPreview(page, previewRect);
                if (texture != null)
                    EditorGUI.DrawPreviewTexture(previewRect, texture, null, ScaleMode.ScaleToFit);
                else
                    EditorGUI.HelpBox(previewRect, "Preview rendering failed.", MessageType.Error);
            }

            if (GUI.Button(new Rect(previewRect.x, previewRect.y, previewRect.width, previewRect.height), GUIContent.none, GUIStyle.none))
                Repaint();
        }

        private void HandlePreviewInput(Rect previewRect)
        {
            Event current = Event.current;
            if (!previewRect.Contains(current.mousePosition))
                return;

            if (current.type == EventType.MouseDrag && current.button == 0)
            {
                yaw += current.delta.x;
                pitch = Mathf.Clamp(pitch - current.delta.y, -80f, 80f);
                Repaint();
                current.Use();
            }
            else if (current.type == EventType.ScrollWheel)
            {
                distanceScale = Mathf.Clamp(distanceScale * Mathf.Exp(current.delta.y * 0.05f), 0.35f, 4f);
                Repaint();
                current.Use();
            }
        }

        private void EnsurePreview()
        {
            if (preview == null)
            {
                preview = new PreviewRenderUtility();
                preview.cameraFieldOfView = 30f;
                preview.ambientColor = new Color(0.18f, 0.18f, 0.18f, 1f);
                ConfigureLights();
            }
        }

        private void ConfigureLights()
        {
            if (preview == null || preview.lights == null)
                return;

            if (preview.lights.Length > 0 && preview.lights[0] != null)
            {
                preview.lights[0].intensity = 1.15f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            }
            if (preview.lights.Length > 1 && preview.lights[1] != null)
            {
                preview.lights[1].intensity = 0.55f;
                preview.lights[1].transform.rotation = Quaternion.Euler(20f, 145f, 0f);
            }
        }

        private Texture RenderPreview(PortableRuntimeV2StageDPage page, Rect rect)
        {
            if (!IsRenderable(page) || preview == null)
                return null;

            Bounds bounds = page.UnityMesh.bounds;
            Vector3 center = bounds.center;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.5f);
            float distance = Mathf.Max(8f, radius * 2.6f * distanceScale);
            Vector3 cameraDirection = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            Camera camera = preview.camera;
            camera.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1f);
            camera.clearFlags = CameraClearFlags.Color;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + radius * 4f;
            camera.transform.position = cameraDirection * distance;
            camera.transform.rotation = Quaternion.LookRotation(-cameraDirection, Vector3.up);

            preview.BeginPreview(rect, GUIStyle.none);
            Matrix4x4 matrix = Matrix4x4.Translate(-center);
            if (!showReference)
            {
                preview.DrawMesh(page.UnityMesh, matrix, page.Material, 0);
            }
            else if (page.ReferenceMesh != null && page.ReferenceMaterials != null)
            {
                for (int i = 0; i < page.ReferenceMaterials.Length; i++)
                    preview.DrawMesh(page.ReferenceMesh, matrix, page.ReferenceMaterials[i], i);
            }
            preview.Render(false, true);
            return preview.EndPreview();
        }

        private string CaptureTemporaryPng(PortableRuntimeV2StageDPage page, int width, int height)
        {
            EnsurePreview();
            Rect rect = new Rect(0f, 0f, width, height);
            Texture source = RenderPreview(page, rect);
            if (source == null)
                return null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                copy.Apply(false, false);

                string path = Path.Combine(
                    Path.GetTempPath(),
                    "PortableRuntimeV2_StageD_AtlasABPreview.png");
                File.WriteAllBytes(path, copy.EncodeToPNG());
                return path;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(copy);
            }
        }

        private void CleanupPreview()
        {
            if (preview != null)
            {
                preview.Cleanup();
                preview = null;
            }
        }

        private static bool IsRenderable(PortableRuntimeV2StageDPage page)
        {
            return page != null && !page.IsDisposed && page.Manifest != null &&
                page.UnityMesh != null && page.Material != null;
        }
    }
}
#endif
