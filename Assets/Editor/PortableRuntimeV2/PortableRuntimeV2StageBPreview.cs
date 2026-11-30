#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Disposable Stage B geometry-only proof view. It draws the current transient
    /// V2 page directly through PreviewRenderUtility: no scene object, renderer,
    /// collider, asset, stock material, or gameplay state is created or changed.
    /// </summary>
    public sealed class PortableRuntimeV2StageBPreview : EditorWindow
    {
        private const string WindowTitle = "Stage B Geometry Preview";
        private const string RegistryFieldName = "registry";

        private PreviewRenderUtility preview;
        private Material debugMaterial;
        private float yaw = 35f;
        private float pitch = 22f;
        private float distanceScale = 1f;

        [MenuItem("Portable Runtime V2/Stage B/Open Geometry Preview")]
        public static void OpenGeometryPreview()
        {
            PortableRuntimeV2StageBPreview window = GetWindow<PortableRuntimeV2StageBPreview>(WindowTitle);
            window.minSize = new Vector2(520f, 420f);
            window.Show();
            window.Repaint();
        }

        [MenuItem("Portable Runtime V2/Stage B/Close Geometry Preview")]
        public static void CloseGeometryPreview()
        {
            PortableRuntimeV2StageBPreview window = GetWindow<PortableRuntimeV2StageBPreview>(WindowTitle, false);
            if (window != null)
                window.Close();
        }

        [MenuItem("Portable Runtime V2/Stage B/Capture Geometry Preview (Temp PNG)")]
        public static void CaptureGeometryPreviewToTempPng()
        {
            PortableRuntimeV2Page page = GetCurrentPage();
            if (!IsRenderable(page))
            {
                Debug.LogWarning("Portable Runtime V2 Stage B preview: build the transient proof page first.");
                return;
            }

            PortableRuntimeV2StageBPreview window = GetWindow<PortableRuntimeV2StageBPreview>(WindowTitle);
            window.minSize = new Vector2(520f, 420f);
            window.Show();
            string path = window.CaptureTemporaryPng(page, 960, 640);
            if (!string.IsNullOrEmpty(path))
                Debug.Log("Portable Runtime V2 Stage B preview raster written outside Assets for inspection: " + path);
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

            PortableRuntimeV2Page page = GetCurrentPage();
            if (!IsRenderable(page))
            {
                EditorGUILayout.HelpBox(
                    "No live Stage B proof page is available. Build the selected loaded RMB proof page first.",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("V2 geometry only; fallback records are not represented.", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Target", page.Manifest.TargetIdentity);
            EditorGUILayout.LabelField(
                "Candidates / triangles / vertices",
                string.Format(
                    "{0} / {1} / {2}",
                    page.Manifest.CandidateRecordCount,
                    page.Manifest.OutputTriangleCount,
                    page.Manifest.OutputUniqueVertexCount));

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

            if (debugMaterial == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                    shader = Shader.Find("Hidden/Internal-Colored");
                if (shader != null)
                {
                    debugMaterial = new Material(shader)
                    {
                        name = "StageB_TransientGeometryDebugMaterial",
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    if (debugMaterial.HasProperty("_Color"))
                        debugMaterial.SetColor("_Color", new Color(0.34f, 0.72f, 1f, 1f));
                    if (debugMaterial.HasProperty("_Metallic"))
                        debugMaterial.SetFloat("_Metallic", 0f);
                    if (debugMaterial.HasProperty("_Glossiness"))
                        debugMaterial.SetFloat("_Glossiness", 0.18f);
                }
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

        private Texture RenderPreview(PortableRuntimeV2Page page, Rect rect)
        {
            if (!IsRenderable(page) || preview == null || debugMaterial == null)
                return null;

            Bounds bounds = page.Manifest.PageLocalBounds.ToUnityBounds();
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
            preview.DrawMesh(page.UnityMesh, Matrix4x4.Translate(-center), debugMaterial, 0);
            preview.Render(false, true);
            return preview.EndPreview();
        }

        private string CaptureTemporaryPng(PortableRuntimeV2Page page, int width, int height)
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
                    "PortableRuntimeV2_StageB_ProofPreview.png");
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
            if (debugMaterial != null)
            {
                DestroyImmediate(debugMaterial);
                debugMaterial = null;
            }

            if (preview != null)
            {
                preview.Cleanup();
                preview = null;
            }
        }

        private static PortableRuntimeV2Page GetCurrentPage()
        {
            FieldInfo registryField = typeof(PortableRuntimeV2StageBEditor).GetField(
                RegistryFieldName,
                BindingFlags.Static | BindingFlags.NonPublic);
            if (registryField == null)
                return null;

            PortableRuntimeV2PageRegistry registry = registryField.GetValue(null) as PortableRuntimeV2PageRegistry;
            return registry == null ? null : registry.CurrentPage;
        }

        private static bool IsRenderable(PortableRuntimeV2Page page)
        {
            return page != null && !page.IsDisposed && page.UnityMesh != null && page.Manifest != null;
        }
    }
}
#endif
