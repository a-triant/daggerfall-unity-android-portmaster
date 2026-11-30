#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Manual isolated Full-RMB A/B window. It draws stock references and V2
    /// packets through PreviewRenderUtility only; it never uses the gameplay
    /// camera, culling masks, scene renderers, command buffers, or input.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4BPreviewWindow : EditorWindow
    {
        private enum PreviewMode : byte
        {
            Stock = 0,
            V2 = 1,
            SideBySide = 2,
            Difference = 3,
        }

        private const string WindowTitle = "Stage D-R4B Full-RMB A-B Preview";
        private PreviewMode mode = PreviewMode.SideBySide;
        private int packetIndex;
        private float yaw = 35f;
        private float pitch = 22f;
        private float distanceScale = 1f;
        private Texture2D stockTexture;
        private Texture2D v2Texture;
        private Texture2D differenceTexture;
        private string lastRenderedIdentity;
        private int lastRenderedWidth;
        private int lastRenderedHeight;
        private float lastRenderedYaw = float.NaN;
        private float lastRenderedPitch = float.NaN;
        private float lastRenderedDistanceScale = float.NaN;

        public static void OpenWindow()
        {
            PortableRuntimeV2StageDR4BPreviewWindow window =
                GetWindow<PortableRuntimeV2StageDR4BPreviewWindow>(WindowTitle);
            window.minSize = new Vector2(680f, 520f);
            window.Show();
            window.Repaint();
        }

        private void OnEnable()
        {
            hideFlags = HideFlags.DontSave;
        }

        private void OnDisable()
        {
            CleanupTextures();
        }

        private void OnDestroy()
        {
            CleanupTextures();
        }

        private void OnGUI()
        {
            IReadOnlyList<PortableRuntimeV2ExteriorSubmissionPacket> packets =
                PortableRuntimeV2StageDR4BEditorHarness.CurrentPackets;
            IReadOnlyList<PortableRuntimeV2StageDR4BStockBoundaryRecord> stock =
                PortableRuntimeV2StageDR4BEditorHarness.CurrentStockBoundary;
            if (packets == null || stock == null || packets.Count == 0 || stock.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No isolated D-R4B Full-RMB packet set is available. Build the guarded live visual preview first.",
                    MessageType.Info);
                return;
            }

            packetIndex = Mathf.Clamp(packetIndex, 0, packets.Count - 1);
            PortableRuntimeV2ExteriorSubmissionPacket packet = packets[packetIndex];
            PortableRuntimeV2StageDR4BStockBoundaryRecord stockRecord = FindStock(stock, packet.RmbIdentity);
            if (stockRecord == null)
            {
                EditorGUILayout.HelpBox("The selected packet has no stock boundary record.", MessageType.Error);
                return;
            }

            EditorGUILayout.LabelField(
                "Isolated A/B only; no gameplay renderer, camera, culling, or command buffer is touched.",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("RMB", packet.RmbIdentity);
            EditorGUILayout.LabelField(
                "Layout / season / atlas-native",
                string.Format(
                    "({0},{1}) / {2} / {3}-{4}",
                    packet.LayoutX,
                    packet.LayoutY,
                    packet.Token.EffectiveSeason,
                    CountBindings(packet, PortableRuntimeV2H1BindingRepresentation.AtlasPage),
                    CountBindings(packet, PortableRuntimeV2H1BindingRepresentation.NativeNpot)));
            EditorGUILayout.LabelField(
                "Stock / V2 submeshes",
                string.Format("{0} / {1}", stockRecord.VisualSubmeshCount, packet.SubmeshCount));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous", GUILayout.Width(90f)))
                packetIndex = (packetIndex + packets.Count - 1) % packets.Count;
            if (GUILayout.Button("Next", GUILayout.Width(90f)))
                packetIndex = (packetIndex + 1) % packets.Count;
            mode = (PreviewMode)EditorGUILayout.EnumPopup("View", mode);
            if (GUILayout.Button("Reset view", GUILayout.Width(100f)))
            {
                yaw = 35f;
                pitch = 22f;
                distanceScale = 1f;
            }
            GUILayout.Label("Drag: orbit   Wheel: zoom", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            Rect previewRect = GUILayoutUtility.GetRect(
                10f,
                390f,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));
            HandlePreviewInput(previewRect);
            if (Event.current.type == EventType.Repaint)
            {
                RenderSelected(packet, stockRecord, previewRect);
                DrawSelected(previewRect);
            }
            else if (stockTexture != null || v2Texture != null)
            {
                DrawSelected(previewRect);
            }
        }

        private void HandlePreviewInput(Rect rect)
        {
            Event current = Event.current;
            if (!rect.Contains(current.mousePosition))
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

        private void RenderSelected(
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            Rect rect)
        {
            int width = Mathf.Max(64, Mathf.RoundToInt(rect.width));
            int height = Mathf.Max(64, Mathf.RoundToInt(rect.height));
            if (string.Equals(lastRenderedIdentity, packet.RmbIdentity, StringComparison.Ordinal) &&
                lastRenderedWidth == width && lastRenderedHeight == height &&
                Mathf.Approximately(lastRenderedYaw, yaw) &&
                Mathf.Approximately(lastRenderedPitch, pitch) &&
                Mathf.Approximately(lastRenderedDistanceScale, distanceScale) &&
                stockTexture != null && v2Texture != null)
                return;

            CleanupTextures();
            Bounds bounds = ComputeBounds(stock, packet);
            stockTexture = RenderStock(stock, bounds, width, height);
            v2Texture = RenderV2(packet, bounds, width, height);
            differenceTexture = BuildDifference(stockTexture, v2Texture);
            lastRenderedIdentity = packet.RmbIdentity;
            lastRenderedWidth = width;
            lastRenderedHeight = height;
            lastRenderedYaw = yaw;
            lastRenderedPitch = pitch;
            lastRenderedDistanceScale = distanceScale;
        }

        private void DrawSelected(Rect rect)
        {
            if (stockTexture == null || v2Texture == null)
                return;
            if (mode == PreviewMode.Stock)
                EditorGUI.DrawPreviewTexture(rect, stockTexture, null, ScaleMode.ScaleToFit);
            else if (mode == PreviewMode.V2)
                EditorGUI.DrawPreviewTexture(rect, v2Texture, null, ScaleMode.ScaleToFit);
            else if (mode == PreviewMode.Difference)
                EditorGUI.DrawPreviewTexture(rect, differenceTexture, null, ScaleMode.ScaleToFit);
            else
            {
                float half = rect.width * 0.5f;
                EditorGUI.DrawPreviewTexture(
                    new Rect(rect.x, rect.y, half - 2f, rect.height),
                    stockTexture,
                    null,
                    ScaleMode.ScaleToFit);
                EditorGUI.DrawPreviewTexture(
                    new Rect(rect.x + half + 2f, rect.y, half - 2f, rect.height),
                    v2Texture,
                    null,
                    ScaleMode.ScaleToFit);
                GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, 90f, 20f), "Stock", EditorStyles.whiteMiniLabel);
                GUI.Label(new Rect(rect.x + half + 8f, rect.y + 8f, 90f, 20f), "V2", EditorStyles.whiteMiniLabel);
            }
        }

        private Texture2D RenderStock(
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            Bounds bounds,
            int width,
            int height)
        {
            PreviewRenderUtility preview = CreatePreview(bounds);
            try
            {
                Matrix4x4 translation = Matrix4x4.Translate(-bounds.center);
                for (int i = 0; i < stock.Visuals.Count; i++)
                {
                    PortableRuntimeV2StageDR4BStockVisualRecord visual = stock.Visuals[i];
                    for (int submesh = 0; submesh < visual.Materials.Length; submesh++)
                        preview.DrawMesh(visual.Mesh, translation * visual.LocalToLocation,
                            visual.Materials[submesh], submesh);
                }
                return Capture(preview, width, height);
            }
            finally
            {
                preview.Cleanup();
            }
        }

        private Texture2D RenderV2(
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            Bounds bounds,
            int width,
            int height)
        {
            PreviewRenderUtility preview = CreatePreview(bounds);
            try
            {
                Matrix4x4 translation = Matrix4x4.Translate(-bounds.center);
                for (int i = 0; i < packet.Bindings.Count; i++)
                    preview.DrawMesh(packet.ShadowMesh, translation * packet.RmbLocalToLocationMatrix,
                        packet.Bindings[i].Material, i);
                return Capture(preview, width, height);
            }
            finally
            {
                preview.Cleanup();
            }
        }

        private PreviewRenderUtility CreatePreview(Bounds bounds)
        {
            PreviewRenderUtility preview = new PreviewRenderUtility();
            preview.cameraFieldOfView = 30f;
            preview.ambientColor = new Color(0.18f, 0.18f, 0.18f, 1f);
            if (preview.lights != null && preview.lights.Length > 0 && preview.lights[0] != null)
            {
                preview.lights[0].intensity = 1.15f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35f, -35f, 0f);
            }
            if (preview.lights != null && preview.lights.Length > 1 && preview.lights[1] != null)
            {
                preview.lights[1].intensity = 0.55f;
                preview.lights[1].transform.rotation = Quaternion.Euler(20f, 145f, 0f);
            }
            Camera camera = preview.camera;
            Vector3 direction = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.5f);
            float distance = Mathf.Max(8f, radius * 2.6f * distanceScale);
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = new Color(0.055f, 0.065f, 0.085f, 1f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + radius * 4f;
            camera.transform.position = direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
            return preview;
        }

        private static Texture2D Capture(PreviewRenderUtility preview, int width, int height)
        {
            preview.BeginPreview(new Rect(0f, 0f, width, height), GUIStyle.none);
            preview.Render(false, true);
            Texture source = preview.EndPreview();
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                copy.Apply(false, false);
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static Texture2D BuildDifference(Texture2D left, Texture2D right)
        {
            if (left == null || right == null || left.width != right.width || left.height != right.height)
                return null;
            Color32[] a = left.GetPixels32();
            Color32[] b = right.GetPixels32();
            Color32[] difference = new Color32[a.Length];
            for (int i = 0; i < difference.Length; i++)
                difference[i] = new Color32(
                    (byte)Mathf.Abs(a[i].r - b[i].r),
                    (byte)Mathf.Abs(a[i].g - b[i].g),
                    (byte)Mathf.Abs(a[i].b - b[i].b),
                    255);
            Texture2D result = new Texture2D(left.width, left.height, TextureFormat.RGBA32, false);
            result.SetPixels32(difference);
            result.Apply(false, false);
            return result;
        }

        private static Bounds ComputeBounds(
            PortableRuntimeV2StageDR4BStockBoundaryRecord stock,
            PortableRuntimeV2ExteriorSubmissionPacket packet)
        {
            Bounds bounds = TransformBounds(packet.ShadowMesh.bounds, packet.RmbLocalToLocationMatrix);
            for (int i = 0; i < stock.Visuals.Count; i++)
                bounds.Encapsulate(TransformBounds(stock.Visuals[i].Mesh.bounds, stock.Visuals[i].LocalToLocation));
            return bounds;
        }

        private static Bounds TransformBounds(Bounds source, Matrix4x4 matrix)
        {
            Vector3 center = source.center;
            Vector3 extents = source.extents;
            Vector3[] corners =
            {
                center + new Vector3(-extents.x, -extents.y, -extents.z),
                center + new Vector3(extents.x, -extents.y, -extents.z),
                center + new Vector3(-extents.x, extents.y, -extents.z),
                center + new Vector3(extents.x, extents.y, -extents.z),
                center + new Vector3(-extents.x, -extents.y, extents.z),
                center + new Vector3(extents.x, -extents.y, extents.z),
                center + new Vector3(-extents.x, extents.y, extents.z),
                center + new Vector3(extents.x, extents.y, extents.z),
            };
            Bounds result = new Bounds(matrix.MultiplyPoint3x4(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                result.Encapsulate(matrix.MultiplyPoint3x4(corners[i]));
            return result;
        }

        private static PortableRuntimeV2StageDR4BStockBoundaryRecord FindStock(
            IReadOnlyList<PortableRuntimeV2StageDR4BStockBoundaryRecord> records,
            string identity)
        {
            for (int i = 0; i < records.Count; i++)
                if (string.Equals(records[i].RmbIdentity, identity, StringComparison.Ordinal))
                    return records[i];
            return null;
        }

        private static int CountBindings(
            PortableRuntimeV2ExteriorSubmissionPacket packet,
            PortableRuntimeV2H1BindingRepresentation representation)
        {
            int count = 0;
            for (int i = 0; i < packet.Bindings.Count; i++)
                if (packet.Bindings[i].Representation == representation)
                    count++;
            return count;
        }

        private void CleanupTextures()
        {
            if (stockTexture != null)
                DestroyImmediate(stockTexture);
            if (v2Texture != null)
                DestroyImmediate(v2Texture);
            if (differenceTexture != null)
                DestroyImmediate(differenceTexture);
            stockTexture = null;
            v2Texture = null;
            differenceTexture = null;
            lastRenderedIdentity = null;
            lastRenderedWidth = 0;
            lastRenderedHeight = 0;
            lastRenderedYaw = float.NaN;
            lastRenderedPitch = float.NaN;
            lastRenderedDistanceScale = float.NaN;
        }
    }
}
#endif
