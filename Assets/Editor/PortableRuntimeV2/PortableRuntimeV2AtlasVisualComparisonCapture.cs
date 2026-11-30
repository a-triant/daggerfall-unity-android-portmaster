#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Captures atlas and stock views on separate rendered Game View frames without
    /// forcing a nested Camera.Render or changing player/camera transforms.
    /// </summary>
    internal static class PortableRuntimeV2AtlasVisualComparisonCapture
    {
        private const string MenuPath =
            "Daggerfall Tools/Portable Runtime V2/Global Atlas/Capture Atlas and Stock Main-Camera Views";

        private enum CapturePhase
        {
            AtlasBefore,
            Stock,
            AtlasRestored,
        }

        private sealed class CaptureState
        {
            public PortableRuntimeV2CombinedModelsAtlasTarget[] Targets;
            public string AtlasBeforePath;
            public string StockPath;
            public string AtlasRestoredPath;
            public Color32[] AtlasBefore;
            public Color32[] Stock;
            public Color32[] AtlasRestored;
            public int Width;
            public int Height;
            public int ResumeAtFrame;
            public double StartedAt;
            public CapturePhase Phase;
        }

        private static CaptureState activeCapture;

        [MenuItem(MenuPath)]
        private static void CaptureComparison()
        {
            if (!CanCapture())
            {
                Debug.LogWarning("ATLAS VISUAL COMPARE NOT STARTED: Editor or camera is not ready.");
                return;
            }
            if (activeCapture != null)
            {
                Debug.LogWarning("ATLAS VISUAL COMPARE NOT STARTED: another comparison is active.");
                return;
            }

            PortableRuntimeV2CombinedModelsAtlasTarget[] targets =
                UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            if (targets.Length == 0)
            {
                Debug.LogWarning("ATLAS VISUAL COMPARE NOT STARTED: no active atlas targets.");
                return;
            }
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null || !targets[i].IsExteriorSource || !targets[i].IsAtlasApplied)
                {
                    Debug.LogWarning("ATLAS VISUAL COMPARE NOT STARTED: all active targets must start atlas-applied.");
                    return;
                }
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture);
            string folder = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Temp", "PortableRuntimeV2AtlasCompare"));
            Directory.CreateDirectory(folder);

            activeCapture = new CaptureState
            {
                Targets = targets,
                AtlasBeforePath = Path.Combine(folder, stamp + "-atlas-before.png"),
                StockPath = Path.Combine(folder, stamp + "-stock.png"),
                AtlasRestoredPath = Path.Combine(folder, stamp + "-atlas-restored.png"),
                ResumeAtFrame = Time.frameCount + 2,
                StartedAt = EditorApplication.timeSinceStartup,
                Phase = CapturePhase.AtlasBefore,
            };
            EditorApplication.update += ContinueComparison;
            Debug.Log("ATLAS VISUAL COMPARE QUEUED: waiting for settled rendered frames.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateCaptureComparison()
        {
            return CanCapture() && activeCapture == null;
        }

        private static bool CanCapture()
        {
            return EditorApplication.isPlaying &&
                !EditorApplication.isPaused &&
                !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating &&
                Camera.main != null;
        }

        private static void ContinueComparison()
        {
            CaptureState state = activeCapture;
            if (state == null)
                return;
            if (!EditorApplication.isPlaying || EditorApplication.isPaused ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                FinishComparison("Editor state changed during capture.");
                return;
            }
            if (EditorApplication.timeSinceStartup - state.StartedAt > 30.0)
            {
                FinishComparison("Timed out waiting for rendered Game View frames.");
                return;
            }
            if (Time.frameCount < state.ResumeAtFrame)
                return;

            try
            {
                bool expectAtlas = state.Phase != CapturePhase.Stock;
                ValidateTargets(state.Targets, expectAtlas);
                if (state.Phase == CapturePhase.AtlasBefore)
                {
                    state.AtlasBefore = CaptureGameView(state.AtlasBeforePath, out state.Width, out state.Height);
                    RestoreStock(state.Targets);
                    state.Phase = CapturePhase.Stock;
                    state.ResumeAtFrame = Time.frameCount + 2;
                    return;
                }
                if (state.Phase == CapturePhase.Stock)
                {
                    int width;
                    int height;
                    state.Stock = CaptureGameView(state.StockPath, out width, out height);
                    if (width != state.Width || height != state.Height)
                        throw new InvalidOperationException("Game View resolution changed during comparison.");
                    ApplyAtlas(state.Targets);
                    state.Phase = CapturePhase.AtlasRestored;
                    state.ResumeAtFrame = Time.frameCount + 2;
                    return;
                }

                int restoredWidth;
                int restoredHeight;
                state.AtlasRestored = CaptureGameView(
                    state.AtlasRestoredPath, out restoredWidth, out restoredHeight);
                if (restoredWidth != state.Width || restoredHeight != state.Height)
                    throw new InvalidOperationException("Game View resolution changed during comparison.");
                ValidateTargets(state.Targets, true);
                FinishComparison(null);
            }
            catch (Exception exception)
            {
                FinishComparison(exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static void ValidateTargets(
            PortableRuntimeV2CombinedModelsAtlasTarget[] expectedTargets,
            bool expectAtlas)
        {
            PortableRuntimeV2CombinedModelsAtlasTarget[] current =
                UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2CombinedModelsAtlasTarget>();
            if (expectedTargets == null || current.Length != expectedTargets.Length)
                throw new InvalidOperationException("Active atlas target population changed during capture.");

            HashSet<int> currentIds = new HashSet<int>();
            for (int i = 0; i < current.Length; i++)
                if (current[i] != null)
                    currentIds.Add(current[i].GetInstanceID());

            for (int i = 0; i < expectedTargets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = expectedTargets[i];
                if (target == null || !currentIds.Contains(target.GetInstanceID()) ||
                    !target.IsExteriorSource || target.IsAtlasApplied != expectAtlas)
                    throw new InvalidOperationException("Atlas target ownership changed during capture.");
            }
        }

        private static void RestoreStock(PortableRuntimeV2CombinedModelsAtlasTarget[] targets)
        {
            int restored = 0;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null && targets[i].RestoreStockPresentation())
                    restored++;
            if (restored != targets.Length)
                throw new InvalidOperationException(
                    "Stock restore succeeded for " + restored + "/" + targets.Length + " targets.");
        }

        private static void ApplyAtlas(PortableRuntimeV2CombinedModelsAtlasTarget[] targets)
        {
            int applied = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasTarget target = targets[i];
                if (target != null && (target.IsAtlasApplied || target.TryApply()))
                    applied++;
            }
            if (applied != targets.Length)
                throw new InvalidOperationException(
                    "Atlas restore succeeded for " + applied + "/" + targets.Length + " targets.");
        }

        private static Color32[] CaptureGameView(string path, out int width, out int height)
        {
            Texture2D capture = ScreenCapture.CaptureScreenshotAsTexture();
            if (capture == null)
                throw new InvalidOperationException("Game View screen capture returned no image.");
            try
            {
                width = capture.width;
                height = capture.height;
                if (width <= 0 || height <= 0)
                    throw new InvalidOperationException("Game View screen capture has invalid dimensions.");
                File.WriteAllBytes(path, capture.EncodeToPNG());
                return capture.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.Destroy(capture);
            }
        }

        private static void FinishComparison(string failure)
        {
            CaptureState state = activeCapture;
            if (state == null)
                return;

            EditorApplication.update -= ContinueComparison;
            activeCapture = null;
            if (EditorApplication.isPlaying)
            {
                try { ApplyAtlas(state.Targets); }
                catch (Exception exception)
                {
                    failure = (failure == null ? string.Empty : failure + " | ") +
                        "Atlas restore failed: " + exception.GetType().Name + ": " + exception.Message;
                }
            }

            if (!string.IsNullOrEmpty(failure))
            {
                Debug.LogError("ATLAS VISUAL COMPARE FAILED: " + failure);
                return;
            }

            string pixelSummary = "pixel comparison unavailable";
            if (state.AtlasBefore != null && state.Stock != null && state.AtlasRestored != null)
            {
                pixelSummary =
                    "before-vs-stock " + ComparePixels(state.AtlasBefore, state.Stock) +
                    "; restored-vs-stock " + ComparePixels(state.AtlasRestored, state.Stock);
            }
            Debug.Log(
                "ATLAS VISUAL COMPARE PASS: targets=" + state.Targets.Length +
                "; resolution=" + state.Width + "x" + state.Height +
                "; " + pixelSummary +
                "; files=" + state.AtlasBeforePath + " | " + state.StockPath + " | " + state.AtlasRestoredPath);
        }

        private static string ComparePixels(Color32[] left, Color32[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
                return "size-mismatch";

            int changed = 0;
            int greaterThanOne = 0;
            int maximumDelta = 0;
            long absoluteDelta = 0;
            for (int i = 0; i < left.Length; i++)
            {
                int red = Math.Abs(left[i].r - right[i].r);
                int green = Math.Abs(left[i].g - right[i].g);
                int blue = Math.Abs(left[i].b - right[i].b);
                int delta = Math.Max(red, Math.Max(green, blue));
                if (delta > 0)
                    changed++;
                if (delta > 1)
                    greaterThanOne++;
                if (delta > maximumDelta)
                    maximumDelta = delta;
                absoluteDelta += red + green + blue;
            }

            return "changed=" + changed + "/" + left.Length +
                " >1=" + greaterThanOne +
                " max=" + maximumDelta +
                " meanAbsRGB=" +
                (absoluteDelta / (double)(left.Length * 3)).ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}
#endif