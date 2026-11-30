using System;
using System.Collections.Generic;
using System.IO;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2RdbTapestryBatchTests
    {
        private const int CaptureSize = 512;

        private sealed class ViewCapture
        {
            public string Name;
            public Color32[] Pixels;
            public int NonBackgroundPixels;
        }

        private sealed class SourceSnapshot
        {
            public MeshRenderer Renderer;
            public bool Enabled;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 LocalScale;
        }

        [TestCase(42500, false, true)]
        [TestCase(42571, false, true)]
        [TestCase(42499, false, false)]
        [TestCase(42572, false, false)]
        [TestCase(42500, true, false)]
        public void PassiveRecordEligibilityIsExact(int modelId, bool hasAction, bool expected)
        {
            Assert.AreEqual(
                expected,
                PortableRuntimeV2RdbTapestryBatch.IsEligibleSourceRecord(modelId, hasAction));
        }

        [Test]
        public void WayrestW0000029PassiveTapestriesHaveIdenticalSixViewRaster()
        {
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode, "Raster proof requires Edit Mode.");
            Assert.IsFalse(EditorApplication.isCompiling, "Raster proof requires completed compilation.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.IsNotNull(dfUnity, "Daggerfall Unity singleton is unavailable.");
            Assert.IsTrue(dfUnity.IsReady, "Daggerfall Unity content is not ready.");
            Assert.IsTrue(dfUnity.IsPathValidated, "Daggerfall content path is not validated.");

            Scene originalActiveScene = SceneManager.GetActiveScene();
            RenderTexture previousActiveRenderTexture = RenderTexture.active;
            RenderSettingsSnapshot renderSettings = new RenderSettingsSnapshot();
            Camera proofCamera = null;
            Light proofLight = null;
            RenderTexture target = null;
            Texture2D readback = null;
            PortableRuntimeV2RdbTapestryBatch manager = null;
            GameObject blockGameObject = null;
            List<ViewCapture> legacyA1 = null;
            List<ViewCapture> batched = null;
            List<ViewCapture> legacyA2 = null;
            string batchedSummary = null;
            string proofDirectory = Path.Combine(
                Path.GetDirectoryName(Application.dataPath),
                "Assets/Editor/PortableRuntimeV2/Experiments/RDBTapestryBatchRasterProof");

            try
            {
                Assert.IsTrue(originalActiveScene.IsValid() && originalActiveScene.isLoaded,
                    "The current EditMode test scene is unavailable.");

                DFBlock blockData = dfUnity.ContentReader.BlockFileReader.GetBlock("W0000029.RDB");
                int selectedRecordCount = RetainOnlyPassiveTapestries(ref blockData);
                Assert.AreEqual(16, selectedRecordCount, "W0000029 source selection changed from the offline census.");

                Dictionary<int, RDBLayout.ActionLink> actionLinks =
                    new Dictionary<int, RDBLayout.ActionLink>();
                blockGameObject = RDBLayout.CreateBaseGameObject(
                    ref blockData,
                    actionLinks,
                    null,
                    false,
                    null,
                    false,
                    false);
                Assert.IsNotNull(blockGameObject, "RDBLayout failed to build the isolated W0000029 block.");

                manager = blockGameObject.GetComponentInChildren<PortableRuntimeV2RdbTapestryBatch>(true);
                Assert.IsNotNull(manager, "The passive tapestry batch manager was not attached.");
                Assert.AreEqual(selectedRecordCount, manager.CandidateCount);
                Assert.IsFalse(manager.IsBatchingActive, "Runtime construction must begin in legacy mode.");

                MeshRenderer[] sourceRenderers = blockGameObject.GetComponentsInChildren<MeshRenderer>(true);
                Assert.AreEqual(selectedRecordCount, sourceRenderers.Length);
                Assert.AreEqual(0, blockGameObject.GetComponentsInChildren<Collider>(true).Length,
                    "The no-collider source path changed.");
                SourceSnapshot[] sourceSnapshots = CaptureSourceSnapshots(sourceRenderers);
                SetLayerRecursively(blockGameObject.transform, 31);

                proofCamera = new GameObject("RDB Tapestry Proof Camera").AddComponent<Camera>();
                proofCamera.enabled = false;
                proofCamera.clearFlags = CameraClearFlags.SolidColor;
                proofCamera.backgroundColor = new Color(1f, 0f, 1f, 1f);
                proofCamera.orthographic = true;
                proofCamera.nearClipPlane = 0.01f;
                proofCamera.cullingMask = 1 << 31;
                proofCamera.allowHDR = false;
                proofCamera.allowMSAA = false;

                GameObject lightObject = new GameObject("RDB Tapestry Proof Light");
                proofLight = lightObject.AddComponent<Light>();
                proofLight.type = LightType.Directional;
                proofLight.intensity = 1f;
                proofLight.shadows = LightShadows.None;
                lightObject.transform.rotation = Quaternion.Euler(36f, -27f, 0f);

                target = new RenderTexture(CaptureSize, CaptureSize, 24, RenderTextureFormat.ARGB32);
                target.name = "RDB Tapestry Proof Target";
                target.antiAliasing = 1;
                target.filterMode = FilterMode.Point;
                target.Create();
                proofCamera.targetTexture = target;
                readback = new Texture2D(CaptureSize, CaptureSize, TextureFormat.RGBA32, false, false);
                readback.filterMode = FilterMode.Point;

                Bounds allBounds = GetCombinedBounds(sourceRenderers);
                legacyA1 = CaptureSixViews(proofCamera, target, readback, allBounds);
                int visibleLegacyViews = legacyA1.FindAll(view => view.NonBackgroundPixels > 0).Count;
                Assert.Greater(visibleLegacyViews, 0,
                    "Legacy raster capture did not show source geometry in any proof view.");

                Assert.IsTrue(manager.SetDiagnosticBatching(true), manager.GetDiagnosticSummary());
                Assert.IsTrue(manager.IsBatchingActive, manager.GetDiagnosticSummary());
                Assert.AreEqual(selectedRecordCount, manager.BatchedSourceCount, manager.GetDiagnosticSummary());
                Assert.AreEqual(0, manager.FallbackCount, manager.GetDiagnosticSummary());
                Assert.Greater(manager.PageCount, 0, manager.GetDiagnosticSummary());
                Assert.LessOrEqual(manager.PageCount, PortableRuntimeV2RdbTapestryBatch.MaxPagesPerBlock);
                Assert.AreEqual(0, blockGameObject.GetComponentsInChildren<Collider>(true).Length,
                    "Batch pages must not add colliders.");
                batchedSummary = manager.GetDiagnosticSummary();
                AssertSourcesRestoredOrDisabled(sourceSnapshots, false, "batched");
                batched = CaptureSixViews(proofCamera, target, readback, allBounds);

                Assert.IsTrue(manager.SetDiagnosticBatching(false), manager.GetDiagnosticSummary());
                Assert.IsFalse(manager.IsBatchingActive, manager.GetDiagnosticSummary());
                AssertSourcesRestoredOrDisabled(sourceSnapshots, true, "A2");
                Assert.AreEqual(0, blockGameObject.GetComponentsInChildren<Collider>(true).Length,
                    "A2 changed the source collider population.");
                legacyA2 = CaptureSixViews(proofCamera, target, readback, allBounds);

                Directory.CreateDirectory(proofDirectory);
                WriteContactSheet(Path.Combine(proofDirectory, "W0000029_A1_Legacy.png"), legacyA1);
                WriteContactSheet(Path.Combine(proofDirectory, "W0000029_B_Batched.png"), batched);
                WriteContactSheet(Path.Combine(proofDirectory, "W0000029_A2_Legacy.png"), legacyA2);
                string comparison = BuildComparisonReport(batchedSummary, legacyA1, batched, legacyA2);
                File.WriteAllText(Path.Combine(proofDirectory, "W0000029_RasterComparison.txt"), comparison);
                TestContext.WriteLine(comparison);

                AssertRasterParity(legacyA1, batched, "A1/B");
                AssertRasterParity(legacyA1, legacyA2, "A1/A2");
            }
            finally
            {
                if (manager != null)
                    manager.SetDiagnosticBatching(false);

                if (proofCamera != null)
                    proofCamera.targetTexture = null;
                RenderTexture.active = previousActiveRenderTexture;
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }

                if (blockGameObject != null)
                    UnityEngine.Object.DestroyImmediate(blockGameObject);
                if (proofLight != null)
                    UnityEngine.Object.DestroyImmediate(proofLight.gameObject);
                if (proofCamera != null)
                    UnityEngine.Object.DestroyImmediate(proofCamera.gameObject);
                renderSettings.Restore();
                if (originalActiveScene.IsValid() && originalActiveScene.isLoaded &&
                    SceneManager.GetActiveScene() != originalActiveScene)
                    SceneManager.SetActiveScene(originalActiveScene);
            }
        }

        [Test]
        public void WayrestSixBlockTemplatesToggleAll104SourcesAndRestoreA2()
        {
            Assert.IsFalse(EditorApplication.isPlayingOrWillChangePlaymode, "Wayrest source check requires Edit Mode.");
            Assert.IsFalse(EditorApplication.isCompiling, "Wayrest source check requires completed compilation.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.IsNotNull(dfUnity, "Daggerfall Unity singleton is unavailable.");
            Assert.IsTrue(dfUnity.IsReady, "Daggerfall Unity content is not ready.");
            Assert.IsTrue(dfUnity.IsPathValidated, "Daggerfall content path is not validated.");

            string[] blockNames = { "S0000080", "S0000081", "S0000082", "N0000038", "N0000089", "W0000007" };
            int[] expectedCounts = { 51, 41, 4, 2, 2, 4 };
            List<GameObject> temporaryBlocks = new List<GameObject>(blockNames.Length);
            List<PortableRuntimeV2RdbTapestryBatch> managers =
                new List<PortableRuntimeV2RdbTapestryBatch>(blockNames.Length);
            List<MeshRenderer> sources = new List<MeshRenderer>();

            try
            {
                int selectedTotal = 0;
                for (int i = 0; i < blockNames.Length; i++)
                {
                    DFBlock blockData = dfUnity.ContentReader.BlockFileReader.GetBlock(blockNames[i] + ".RDB");
                    int selected = RetainOnlyPassiveTapestries(ref blockData);
                    Assert.AreEqual(expectedCounts[i], selected, blockNames[i] + " passive source census changed.");
                    selectedTotal += selected;

                    GameObject block = RDBLayout.CreateBaseGameObject(
                        ref blockData,
                        new Dictionary<int, RDBLayout.ActionLink>(),
                        null,
                        false,
                        null,
                        false,
                        false);
                    Assert.IsNotNull(block, "RDBLayout failed to build " + blockNames[i] + ".");
                    temporaryBlocks.Add(block);
                    block.transform.position = new Vector3(i * 2500f, 0f, 0f);

                    PortableRuntimeV2RdbTapestryBatch manager =
                        block.GetComponentInChildren<PortableRuntimeV2RdbTapestryBatch>(true);
                    Assert.IsNotNull(manager, blockNames[i] + " has no batch manager.");
                    Assert.AreEqual(selected, manager.CandidateCount, blockNames[i]);
                    Assert.IsFalse(manager.IsBatchingActive, blockNames[i] + " did not begin in legacy mode.");
                    managers.Add(manager);

                    MeshRenderer[] blockSources = block.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.AreEqual(selected, blockSources.Length, blockNames[i] + " source renderer count changed.");
                    sources.AddRange(blockSources);
                    Assert.AreEqual(0, block.GetComponentsInChildren<Collider>(true).Length,
                        blockNames[i] + " source construction added a collider.");
                }

                Assert.AreEqual(104, selectedTotal, "The selected Wayrest population changed.");
                Assert.AreEqual(104, sources.Count);
                SourceSnapshot[] snapshots = CaptureSourceSnapshots(sources.ToArray());
                for (int i = 0; i < snapshots.Length; i++)
                    Assert.IsTrue(snapshots[i].Enabled, "Wayrest A1 source renderer was not enabled.");
                int[] pageCounts = new int[managers.Count];
                int[] batchedSourceCounts = new int[managers.Count];
                int[] fallbackCounts = new int[managers.Count];

                for (int i = 0; i < managers.Count; i++)
                {
                    PortableRuntimeV2RdbTapestryBatch manager = managers[i];
                    Assert.IsTrue(manager.SetDiagnosticBatching(true), manager.GetDiagnosticSummary());
                    Assert.IsTrue(manager.IsBatchingActive, manager.GetDiagnosticSummary());
                    Assert.AreEqual(manager.CandidateCount, manager.BatchedSourceCount,
                        manager.GetDiagnosticSummary());
                    Assert.AreEqual(0, manager.FallbackCount, manager.GetDiagnosticSummary());
                    Assert.Greater(manager.PageCount, 0, manager.GetDiagnosticSummary());
                    Assert.LessOrEqual(manager.PageCount, PortableRuntimeV2RdbTapestryBatch.MaxPagesPerBlock);
                    pageCounts[i] = manager.PageCount;
                    batchedSourceCounts[i] = manager.BatchedSourceCount;
                    fallbackCounts[i] = manager.FallbackCount;
                }

                AssertSourcesRestoredOrDisabled(snapshots, false, "Wayrest B");
                for (int i = 0; i < temporaryBlocks.Count; i++)
                    Assert.AreEqual(0, temporaryBlocks[i].GetComponentsInChildren<Collider>(true).Length,
                        "Wayrest B added a collider to " + blockNames[i] + ".");

                for (int i = 0; i < managers.Count; i++)
                    Assert.IsTrue(managers[i].SetDiagnosticBatching(false), managers[i].GetDiagnosticSummary());

                AssertSourcesRestoredOrDisabled(snapshots, true, "Wayrest A2");
                for (int i = 0; i < temporaryBlocks.Count; i++)
                    Assert.AreEqual(0, temporaryBlocks[i].GetComponentsInChildren<Collider>(true).Length,
                        "Wayrest A2 changed colliders on " + blockNames[i] + ".");

                StringWriter evidence = new StringWriter();
                evidence.WriteLine("EditMode offline Wayrest A1/B/A2 structural check; live Play Mode measurements were not taken.");
                evidence.WriteLine("Template | passive records | candidates | batched source renderers | pages | fallback sources | colliders");
                for (int i = 0; i < managers.Count; i++)
                {
                    evidence.WriteLine(string.Format(
                        "{0}.RDB | {1} | {2} | {3} | {4} | {5} | 0",
                        blockNames[i], expectedCounts[i], managers[i].CandidateCount,
                        batchedSourceCounts[i], pageCounts[i], fallbackCounts[i]));
                }
                evidence.WriteLine("A1 started with all 104 source renderers enabled. B disabled the 104 eligible source renderers and enabled only generated material pages. A2 restored every original source renderer state and transform. The isolated blocks and all batch meshes were destroyed after capture.");
                string proofDirectory = Path.Combine(
                    Path.GetDirectoryName(Application.dataPath),
                    "Assets/Editor/PortableRuntimeV2/Experiments/RDBTapestryBatchRasterProof");
                Directory.CreateDirectory(proofDirectory);
                File.WriteAllText(Path.Combine(proofDirectory, "WayrestSixBlockOfflineStructure.txt"), evidence.ToString());
                TestContext.WriteLine(
                    "EditMode offline Wayrest A1/B/A2: templates=" + blockNames.Length +
                    ", passive sources=" + selectedTotal +
                    ", all sources batched in B, zero page-build fallbacks, source transforms and renderer states restored in A2.");
            }
            finally
            {
                for (int i = 0; i < managers.Count; i++)
                {
                    if (managers[i] != null)
                        managers[i].SetDiagnosticBatching(false);
                }
                for (int i = 0; i < temporaryBlocks.Count; i++)
                {
                    if (temporaryBlocks[i] != null)
                        UnityEngine.Object.DestroyImmediate(temporaryBlocks[i]);
                }
            }
        }

        private static int RetainOnlyPassiveTapestries(ref DFBlock blockData)
        {
            DFBlock.RdbBlockDesc rdb = blockData.RdbBlock;
            DFBlock.RdbObjectRoot[] roots = rdb.ObjectRootList;
            List<DFBlock.RdbObjectRoot> selectedRoots = new List<DFBlock.RdbObjectRoot>();
            int selectedCount = 0;

            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                DFBlock.RdbObjectRoot root = roots[rootIndex];
                if (root.RdbObjects == null)
                    continue;

                List<DFBlock.RdbObject> selectedObjects = new List<DFBlock.RdbObject>();
                for (int objectIndex = 0; objectIndex < root.RdbObjects.Length; objectIndex++)
                {
                    DFBlock.RdbObject obj = root.RdbObjects[objectIndex];
                    if (obj.Type != DFBlock.RdbResourceTypes.Model)
                        continue;

                    int modelReference = obj.Resources.ModelResource.ModelIndex;
                    if (modelReference < 0 || modelReference >= rdb.ModelReferenceList.Length)
                        continue;

                    int modelId = (int)rdb.ModelReferenceList[modelReference].ModelIdNum;
                    bool hasAction = obj.Resources.ModelResource.ActionResource.Flags != 0;
                    if (!PortableRuntimeV2RdbTapestryBatch.IsEligibleSourceRecord(modelId, hasAction))
                        continue;

                    selectedObjects.Add(obj);
                    selectedCount++;
                }

                if (selectedObjects.Count > 0)
                {
                    root.RdbObjects = selectedObjects.ToArray();
                    selectedRoots.Add(root);
                }
            }

            rdb.ObjectRootList = selectedRoots.ToArray();
            blockData.RdbBlock = rdb;
            return selectedCount;
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
                SetLayerRecursively(root.GetChild(i), layer);
        }

        private static SourceSnapshot[] CaptureSourceSnapshots(MeshRenderer[] renderers)
        {
            SourceSnapshot[] snapshots = new SourceSnapshot[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                snapshots[i] = new SourceSnapshot
                {
                    Renderer = renderers[i],
                    Enabled = renderers[i].enabled,
                    Position = renderers[i].transform.position,
                    Rotation = renderers[i].transform.rotation,
                    LocalScale = renderers[i].transform.localScale,
                };
            }

            return snapshots;
        }

        private static void AssertSourcesRestoredOrDisabled(
            SourceSnapshot[] snapshots,
            bool expectOriginalState,
            string phase)
        {
            for (int i = 0; i < snapshots.Length; i++)
            {
                SourceSnapshot snapshot = snapshots[i];
                Assert.IsNotNull(snapshot.Renderer, phase + " destroyed a source renderer.");
                Assert.AreEqual(
                    expectOriginalState ? snapshot.Enabled : false,
                    snapshot.Renderer.enabled,
                    phase + " source enabled state differs at index " + i);
                Assert.AreEqual(snapshot.Position, snapshot.Renderer.transform.position,
                    phase + " changed a source world position at index " + i);
                Assert.AreEqual(snapshot.Rotation, snapshot.Renderer.transform.rotation,
                    phase + " changed a source world rotation at index " + i);
                Assert.AreEqual(snapshot.LocalScale, snapshot.Renderer.transform.localScale,
                    phase + " changed a source local scale at index " + i);
            }
        }

        private static Bounds GetCombinedBounds(MeshRenderer[] renderers)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static List<ViewCapture> CaptureSixViews(
            Camera camera,
            RenderTexture target,
            Texture2D readback,
            Bounds bounds)
        {
            Vector3[] directions =
            {
                Vector3.forward,
                Vector3.back,
                Vector3.right,
                Vector3.left,
                Vector3.up,
                Vector3.down,
            };
            string[] names = { "front", "back", "right", "left", "top", "bottom" };
            List<ViewCapture> captures = new List<ViewCapture>(directions.Length);
            float radius = Mathf.Max(bounds.extents.magnitude, 0.1f);
            float distance = radius * 3f + 2f;
            float orthographicSize = radius * 1.15f;

            camera.targetTexture = target;
            camera.aspect = 1f;
            camera.orthographicSize = orthographicSize;
            camera.farClipPlane = distance + radius * 2f;

            for (int i = 0; i < directions.Length; i++)
            {
                Vector3 direction = directions[i].normalized;
                Vector3 up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.95f
                    ? Vector3.forward
                    : Vector3.up;
                camera.transform.position = bounds.center - direction * distance;
                camera.transform.rotation = Quaternion.LookRotation(direction, up);
                camera.Render();

                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, CaptureSize, CaptureSize), 0, 0, false);
                readback.Apply(false, false);
                Color32[] pixels = readback.GetPixels32();
                int nonBackgroundPixels = CountNonBackgroundPixels(pixels, (Color32)camera.backgroundColor);
                captures.Add(new ViewCapture
                {
                    Name = names[i],
                    Pixels = pixels,
                    NonBackgroundPixels = nonBackgroundPixels,
                });
            }

            return captures;
        }

        private static int CountNonBackgroundPixels(Color32[] pixels, Color32 background)
        {
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!SameColor(pixels[i], background))
                    count++;
            }
            return count;
        }

        private static void AssertRasterParity(
            List<ViewCapture> reference,
            List<ViewCapture> candidate,
            string comparison)
        {
            Assert.AreEqual(reference.Count, candidate.Count);
            for (int viewIndex = 0; viewIndex < reference.Count; viewIndex++)
            {
                int changedPixels;
                int maximumChannelDelta;
                ComparePixels(reference[viewIndex].Pixels, candidate[viewIndex].Pixels,
                    out changedPixels, out maximumChannelDelta);
                Assert.AreEqual(
                    0,
                    changedPixels,
                    comparison + " raster mismatch in " + reference[viewIndex].Name +
                    " view; changedPixels=" + changedPixels +
                    ", maxChannelDelta=" + maximumChannelDelta);
            }
        }

        private static void ComparePixels(
            Color32[] left,
            Color32[] right,
            out int changedPixels,
            out int maximumChannelDelta)
        {
            changedPixels = 0;
            maximumChannelDelta = 0;
            for (int i = 0; i < left.Length; i++)
            {
                int delta = Mathf.Max(
                    Mathf.Abs(left[i].r - right[i].r),
                    Mathf.Abs(left[i].g - right[i].g),
                    Mathf.Abs(left[i].b - right[i].b),
                    Mathf.Abs(left[i].a - right[i].a));
                if (delta != 0)
                    changedPixels++;
                maximumChannelDelta = Mathf.Max(maximumChannelDelta, delta);
            }
        }

        private static bool SameColor(Color32 left, Color32 right)
        {
            return left.r == right.r && left.g == right.g &&
                   left.b == right.b && left.a == right.a;
        }

        private static void WriteContactSheet(string path, List<ViewCapture> captures)
        {
            Texture2D sheet = new Texture2D(CaptureSize * 3, CaptureSize * 2, TextureFormat.RGBA32, false, false);
            sheet.filterMode = FilterMode.Point;
            for (int i = 0; i < captures.Count; i++)
            {
                Color[] colors = new Color[captures[i].Pixels.Length];
                for (int pixel = 0; pixel < colors.Length; pixel++)
                    colors[pixel] = captures[i].Pixels[pixel];
                sheet.SetPixels((i % 3) * CaptureSize, (i / 3) * CaptureSize,
                    CaptureSize, CaptureSize, colors);
            }

            sheet.Apply(false, false);
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        private static string BuildComparisonReport(
            string batchedSummary,
            List<ViewCapture> legacyA1,
            List<ViewCapture> batched,
            List<ViewCapture> legacyA2)
        {
            StringWriter writer = new StringWriter();
            writer.WriteLine(batchedSummary);
            writer.WriteLine("View | A1 non-background | B non-background | A1/B changed pixels | A1/A2 changed pixels");
            for (int i = 0; i < legacyA1.Count; i++)
            {
                int abChanged;
                int abMaximum;
                int aaChanged;
                int aaMaximum;
                ComparePixels(legacyA1[i].Pixels, batched[i].Pixels, out abChanged, out abMaximum);
                ComparePixels(legacyA1[i].Pixels, legacyA2[i].Pixels, out aaChanged, out aaMaximum);
                writer.WriteLine(string.Format(
                    "{0} | {1} | {2} | {3} (max {4}) | {5} (max {6})",
                    legacyA1[i].Name,
                    legacyA1[i].NonBackgroundPixels,
                    batched[i].NonBackgroundPixels,
                    abChanged,
                    abMaximum,
                    aaChanged,
                    aaMaximum));
            }

            writer.WriteLine("Source candidate raster proof uses Edit Mode and isolated temporary objects; no save or gameplay state is written.");
            return writer.ToString();
        }

        private sealed class RenderSettingsSnapshot
        {
            private readonly AmbientMode ambientMode = RenderSettings.ambientMode;
            private readonly Color ambientLight = RenderSettings.ambientLight;
            private readonly Color ambientSkyColor = RenderSettings.ambientSkyColor;
            private readonly Color ambientEquatorColor = RenderSettings.ambientEquatorColor;
            private readonly Color ambientGroundColor = RenderSettings.ambientGroundColor;
            private readonly float ambientIntensity = RenderSettings.ambientIntensity;
            private readonly Material skybox = RenderSettings.skybox;
            private readonly Light sun = RenderSettings.sun;

            public void Restore()
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                RenderSettings.ambientSkyColor = ambientSkyColor;
                RenderSettings.ambientEquatorColor = ambientEquatorColor;
                RenderSettings.ambientGroundColor = ambientGroundColor;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.skybox = skybox;
                RenderSettings.sun = sun;
            }
        }
    }
}
