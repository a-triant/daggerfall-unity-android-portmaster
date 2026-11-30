#if UNITY_EDITOR
using System.Collections.Generic;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2SoftwareOcclusionContractTests
    {
        private sealed class TestGroup : IPortableRuntimeV2StaticGeometryVisibilityGroup
        {
            private readonly GameObject gameObject;
            private readonly int id;
            private bool suppressed;

            public TestGroup(GameObject gameObject, int id)
            {
                this.gameObject = gameObject;
                this.id = id;
            }

            public bool IsAlive { get { return gameObject != null && gameObject.activeInHierarchy; } }
            public int StaticGeometryVisibilityId { get { return id; } }
            public int VisibilitySuppressedRendererCount { get { return suppressed ? 1 : 0; } }
            public MeshRenderer Renderer { get { return gameObject != null ? gameObject.GetComponent<MeshRenderer>() : null; } }

            public bool TryGetVisibilityBounds(out Bounds bounds)
            {
                bounds = default(Bounds);
                if (!IsAlive || Renderer == null)
                    return false;
                bounds = Renderer.bounds;
                return true;
            }

            public bool TrySetVisibilitySuppressed(bool value)
            {
                if (!IsAlive || Renderer == null)
                    return !value;
                if (suppressed == value)
                    return Renderer.enabled == !suppressed;
                if (Renderer.enabled != !suppressed)
                    return false;
                Renderer.enabled = !value;
                suppressed = value;
                return true;
            }

            public bool TryGetStaticOccluderSource(
                out MeshRenderer renderer,
                out Mesh mesh,
                out Matrix4x4 localToWorld,
                out bool sourceCurrentlyRendered)
            {
                renderer = Renderer;
                MeshFilter filter = gameObject != null ? gameObject.GetComponent<MeshFilter>() : null;
                mesh = filter != null ? filter.sharedMesh : null;
                localToWorld = gameObject != null ? gameObject.transform.localToWorldMatrix : Matrix4x4.identity;
                sourceCurrentlyRendered = renderer != null && renderer.enabled && !suppressed;
                return renderer != null && mesh != null;
            }
        }

        private readonly List<GameObject> ownedObjects = new List<GameObject>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private PortableRuntimeV2VisibilityManager manager;
        private Camera camera;
        private float nextTime;

        [SetUp]
        public void SetUp()
        {
            GameObject cameraObject = new GameObject("Software occlusion test camera");
            ownedObjects.Add(cameraObject);
            camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4f;
            camera.aspect = 4f / 3f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;
            camera.transform.position = Vector3.zero;
            camera.transform.rotation = Quaternion.identity;
            nextTime = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            if (manager != null && !manager.IsDisposed)
            {
                string ignored;
                manager.TryDispose(out ignored);
            }
            for (int i = 0; i < ownedObjects.Count; i++)
            {
                if (ownedObjects[i] != null)
                    Object.DestroyImmediate(ownedObjects[i]);
            }
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null)
                    Object.DestroyImmediate(ownedMeshes[i]);
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null)
                    Object.DestroyImmediate(ownedMaterials[i]);
            }
            ownedObjects.Clear();
            ownedMeshes.Clear();
            ownedMaterials.Clear();
        }

        [Test]
        public void ProductionOpaqueMaterialIsAcceptedAndUnknownVariantsFailClosed()
        {
            Material known = CreateMaterial(true);
            Assert.IsTrue(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(known));

            Material transparent = CreateMaterial(true);
            transparent.renderQueue = 3000;
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(transparent));

            Material cutout = CreateMaterial(true);
            cutout.shaderKeywords = new[] { "_ALPHATEST_ON" };
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(cutout));

            Material unknown = CreateMaterial(false);
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(unknown));
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(null));
        }

        [Test]
        public void WallHidesBoxOnlyWhenEveryProjectedCellHasAnotherNearerProof()
        {
            TestGroup wall = CreateWall(1001, 5f);
            TestGroup box = CreateBox(1002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            manager = CreateManager();
            Assert.IsTrue(manager.Register(wall));
            Assert.IsTrue(manager.Register(box));

            TickUntil(box, true);

            Assert.IsTrue(box.Renderer.enabled == false);
            Assert.IsTrue(wall.Renderer.enabled);
            Assert.AreEqual(1, manager.GetStatus().OccludedGroups);
            Assert.AreEqual(2, providerForTests.Statistics.ActiveOccluderGroups, "The wall and box are both certified opaque groups.");
            Assert.Greater(providerForTests.Statistics.CertifiedOpaqueSubmeshes, 0);
            Assert.Greater(providerForTests.Statistics.SourceOccluderTriangles, 0);
        }

        [Test]
        public void PartialWallLeavesTheWholeBoundsVisible()
        {
            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Assert.IsTrue(buffer.RasterizeTriangle(
                camera,
                new Vector3(-3f, -3f, 5f),
                new Vector3(0f, 3f, 5f),
                new Vector3(3f, -3f, 5f),
                11,
                out int ignored));
            Bounds partiallyOutside = new Bounds(new Vector3(1.6f, -1.4f, 8f), new Vector3(0.8f, 0.8f, 0.2f));
            Assert.IsFalse(buffer.IsBoundsCompletelyOccluded(camera, partiallyOutside, 12, out ignored));
        }

        [Test]
        public void UncertifiedCutoutOrUnknownSurfaceCannotHideABox()
        {
            Material uncertain = CreateMaterial(true);
            uncertain.shaderKeywords = new[] { "_ALPHATEST_ON" };
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider.IsCertifiedOpaqueMaterial(uncertain));

            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Bounds target = new Bounds(new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            Assert.IsFalse(buffer.IsBoundsCompletelyOccluded(camera, target, 13, out int ignored));
        }

        [Test]
        public void WallBehindTargetCannotProvideDepthProof()
        {
            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Assert.IsTrue(buffer.RasterizeTriangle(
                camera,
                new Vector3(-3f, -3f, 8f),
                new Vector3(0f, 3f, 8f),
                new Vector3(3f, -3f, 8f),
                21,
                out int ignored));
            Bounds target = new Bounds(new Vector3(0f, -1.5f, 5f), new Vector3(0.3f, 0.3f, 0.4f));
            Assert.IsFalse(buffer.IsBoundsCompletelyOccluded(camera, target, 22, out ignored));
        }

        [Test]
        public void TriangleTouchingARegionWithoutCoveringItsWholeCellMarksNoCell()
        {
            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Assert.IsTrue(buffer.RasterizeTriangle(
                camera,
                new Vector3(-0.04f, -0.04f, 5f),
                new Vector3(0f, 0.06f, 5f),
                new Vector3(0.04f, -0.04f, 5f),
                31,
                out int ignored));
            Assert.AreEqual(0, buffer.CoveredCellCount);
        }

        [Test]
        public void TriangleCrossingNearPlaneIsIgnored()
        {
            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Assert.IsFalse(buffer.RasterizeTriangle(
                camera,
                new Vector3(-1f, -1f, 0.31f),
                new Vector3(0f, 1f, 1f),
                new Vector3(1f, -1f, 1f),
                41,
                out int ignored));
            Assert.AreEqual(0, buffer.CoveredCellCount);
        }

        [Test]
        public void TargetCannotUseItsOwnGroupIdentityAsProof()
        {
            PortableRuntimeV2SoftwareOcclusionBuffer buffer = new PortableRuntimeV2SoftwareOcclusionBuffer();
            Assert.IsTrue(buffer.RasterizeTriangle(
                camera,
                new Vector3(-3f, -3f, 5f),
                new Vector3(0f, 3f, 5f),
                new Vector3(3f, -3f, 5f),
                51,
                out int ignored));
            Bounds target = new Bounds(new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            Assert.IsFalse(buffer.IsBoundsCompletelyOccluded(camera, target, 51, out int selfRejects));
            Assert.Greater(selfRejects, 0);
        }

        [Test]
        public void TwoGroupProviderKeepsWallVisibleAndDoesNotUseSuppressedBoxAsOccluder()
        {
            TestGroup wall = CreateWall(6001, 5f);
            TestGroup box = CreateBox(6002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            manager = CreateManager();
            Assert.IsTrue(manager.Register(wall));
            Assert.IsTrue(manager.Register(box));
            TickUntil(box, true);

            Assert.IsTrue(wall.Renderer.enabled);
            Assert.IsFalse(box.Renderer.enabled);
            Assert.AreEqual(2, manager.RegisteredGroupCount);
        }

        [Test]
        public void CameraChangeRestoresSuppressionBeforeTheNextCull()
        {
            TestGroup wall = CreateWall(7001, 5f);
            TestGroup box = CreateBox(7002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            manager = CreateManager();
            manager.Register(wall);
            manager.Register(box);
            TickUntil(box, true);
            Assert.IsFalse(box.Renderer.enabled);

            camera.transform.position = new Vector3(0.001f, 0f, 0f);
            Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
            Assert.IsTrue(box.Renderer.enabled);
            Assert.AreEqual(2, manager.GetStatus().UnknownFailVisible);
        }

[Test]
public void CullingMaskChangeAndRestorationInvalidateBeforeCullAndRebuildEligibility()
{
    TestGroup wall = CreateWall(7101, 5f);
    wall.Renderer.gameObject.layer = 8;
    TestGroup box = CreateBox(7102, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
    manager = CreateManager();
    manager.Register(wall);
    manager.Register(box);
    TickUntil(box, true);
    Assert.IsFalse(box.Renderer.enabled);

    int originalMask = camera.cullingMask;
    camera.cullingMask = originalMask & ~(1 << 8);
    Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
    Assert.IsTrue(box.Renderer.enabled, "The old visibility lease must be restored before this camera culls.");
    TickUntil(box, false);

    camera.cullingMask = originalMask;
    Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
    Assert.IsTrue(box.Renderer.enabled, "Restoring the layer mask must invalidate the published epoch too.");
    TickUntil(box, true);
}

[Test]
public void ForceRenderingOffOccluderIsExcludedAtBuild()
{
    TestGroup wall = CreateWall(7201, 5f);
    wall.Renderer.forceRenderingOff = true;
    TestGroup box = CreateBox(7202, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
    manager = CreateManager();
    manager.Register(wall);
    manager.Register(box);

    TickUntil(box, false);

    Assert.IsTrue(wall.Renderer.forceRenderingOff);
    Assert.IsTrue(box.Renderer.enabled, "A renderer Unity will omit cannot provide software depth proof.");
}

[Test]
public void ForceRenderingOffChangeInvalidatesPublishedEpochBeforeCull()
{
    TestGroup wall = CreateWall(7301, 5f);
    TestGroup box = CreateBox(7302, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
    manager = CreateManager();
    manager.Register(wall);
    manager.Register(box);
    TickUntil(box, true);

    wall.Renderer.forceRenderingOff = true;
    Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
    Assert.IsTrue(box.Renderer.enabled, "The lease based on the now omitted wall must be restored before culling.");
    TickUntil(box, false);
}

[Test]
public void PublishedOpaqueMaterialBecomingTransparentInvalidatesProofBeforeCull()
{
    TestGroup wall = CreateWall(7401, 5f);
    TestGroup box = CreateBox(7402, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
    manager = CreateManager();
    manager.Register(wall);
    manager.Register(box);
    TickUntil(box, true);

    Material wallMaterial = wall.Renderer.sharedMaterial;
    wallMaterial.color = new Color(1f, 1f, 1f, 0.5f);
    Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
    Assert.IsTrue(box.Renderer.enabled, "A source whose alpha changed must no longer support the suppression lease.");
    TickUntil(box, false);
}

[Test]
public void PerspectiveWallCanProveABoxBehindIt()
{
    camera.orthographic = false;
    camera.fieldOfView = 60f;
    camera.aspect = 4f / 3f;
    TestGroup wall = CreateMeshGroup("Perspective proof wall", 7501, new[]
    {
        new Vector3(-3.5f, -2.7f, 0f),
        new Vector3(0f, 2.7f, 0f),
        new Vector3(3.5f, -2.7f, 0f),
    }, new[] { 0, 1, 2 }, new Vector3(0f, 0f, 5f), CreateMaterial(true));
    TestGroup box = CreateBox(7502, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
    manager = CreateManager();
    manager.Register(wall);
    manager.Register(box);

    TickUntil(box, true);

    Assert.IsTrue(wall.Renderer.enabled);
    Assert.IsFalse(box.Renderer.enabled);
}


        [Test]
        public void InvalidationDuringPartialBuildDiscardsTheUnpublishedEpoch()
        {
            TestGroup first = CreateWall(8001, 5f);
            TestGroup second = CreateBox(8002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            TestGroup third = CreateBox(8003, new Vector3(1f, -1.5f, 9f), new Vector3(0.2f, 0.2f, 0.2f));
            manager = CreateManager();
            manager.Register(first);
            manager.Register(second);
            manager.Register(third);

            manager.Tick(camera, nextTime, true);
            nextTime += 0.11f;
            Assert.IsFalse(providerForTests.HasPublishedProof);
            Assert.IsTrue(manager.InvalidateAll());
            Assert.IsTrue(first.Renderer.enabled);
            Assert.IsTrue(second.Renderer.enabled);
            Assert.IsTrue(third.Renderer.enabled);

            TickUntil(second, true);
        }

        [Test]
        public void StreamRemovalReleasesProofReferencesAndRestoresOtherGroups()
        {
            TestGroup wall = CreateWall(9001, 5f);
            TestGroup box = CreateBox(9002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            manager = CreateManager();
            manager.Register(wall);
            manager.Register(box);
            TickUntil(box, true);
            Assert.IsFalse(box.Renderer.enabled);

            Assert.IsTrue(manager.Unregister(wall));
            Assert.IsTrue(box.Renderer.enabled);
            Assert.AreEqual(1, providerForTests.RegisteredGroupCount);
            TickUntil(box, false);
        }

        [Test]
        public void MixedMaterialMeshOnlyContributesCertifiedSubmeshTriangles()
        {
            TestGroup mixed = CreateMixedMaterialGroup(10001);
            manager = CreateManager();
            Assert.IsTrue(manager.Register(mixed));
            TickUntilPublished();

            PortableRuntimeV2SoftwareOcclusionStatistics stats =
                providerForTests.Statistics;
            Assert.AreEqual(1, stats.CertifiedOpaqueSubmeshes);
            Assert.AreEqual(1, stats.SourceOccluderTriangles);
        }

        [Test]
        public void SuppressionChangesRendererOnlyAndLeavesGameObjectAndColliderActive()
        {
            TestGroup wall = CreateWall(11001, 5f);
            TestGroup box = CreateBox(11002, new Vector3(0f, -1.5f, 8f), new Vector3(0.3f, 0.3f, 0.4f));
            Collider collider = box.Renderer.GetComponent<Collider>();
            bool colliderEnabled = collider != null && collider.enabled;
            manager = CreateManager();
            manager.Register(wall);
            manager.Register(box);
            TickUntil(box, true);

            Assert.IsFalse(box.Renderer.enabled);
            Assert.IsTrue(box.Renderer.gameObject.activeSelf);
            Assert.AreEqual(colliderEnabled, collider != null && collider.enabled);
        }

        private PortableRuntimeV2VisibilityManager CreateManager()
        {
            providerForTests = new PortableRuntimeV2SoftwareOcclusionProvider();
            return new PortableRuntimeV2VisibilityManager(providerForTests,
                new PortableRuntimeV2VisibilityManagerSettings(32, 8, 0.1f));
        }

        private PortableRuntimeV2SoftwareOcclusionProvider providerForTests;

        private void TickUntil(TestGroup target, bool shouldBeSuppressed)
        {
            bool published = false;
            int ticksSincePublished = 0;
            for (int i = 0; i < 256; i++)
            {
                manager.Tick(camera, nextTime, true);
                nextTime += 0.11f;
                if (providerForTests.HasPublishedProof)
                {
                    published = true;
                    ticksSincePublished++;
                    PortableRuntimeV2VisibilityManagerStatus status = manager.GetStatus();
                    if (ticksSincePublished >= 4 && status.UnknownFailVisible == 0 &&
                        target.Renderer != null && target.Renderer.enabled == !shouldBeSuppressed)
                        return;
                }
            }
            Assert.IsTrue(published, "A complete immutable proof epoch was not published.");
            Assert.AreEqual(!shouldBeSuppressed, target.Renderer.enabled,
                "The bounded provider did not reach the expected visible state.");
        }

        private void TickUntilPublished()
        {
            for (int i = 0; i < 256; i++)
            {
                manager.Tick(camera, nextTime, true);
                nextTime += 0.11f;
                if (providerForTests.HasPublishedProof)
                    return;
            }
            Assert.Fail("The provider did not publish a complete proof epoch within its fixed group/source bounds.");
        }

        private TestGroup CreateWall(int id, float z)
        {
            return CreateMeshGroup("Opaque wall " + id, id, new[]
            {
                new Vector3(-3f, -3f, 0f),
                new Vector3(0f, 3f, 0f),
                new Vector3(3f, -3f, 0f),
            }, new[] { 0, 1, 2 }, new Vector3(0f, 0f, z), CreateMaterial(true));
        }

        private TestGroup CreateBox(int id, Vector3 position, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Occludee box " + id;
            go.transform.position = position;
            go.transform.localScale = scale;
            ownedObjects.Add(go);
            go.GetComponent<MeshRenderer>().sharedMaterial = CreateMaterial(true);
            return new TestGroup(go, id);
        }

        private TestGroup CreateMixedMaterialGroup(int id)
        {
            GameObject go = new GameObject("Mixed material source " + id);
            ownedObjects.Add(go);
            Mesh mesh = new Mesh { name = "Two-submesh test source" };
            ownedMeshes.Add(mesh);
            mesh.vertices = new[]
            {
                new Vector3(-2f, -2f, 5f), new Vector3(0f, 2f, 5f), new Vector3(2f, -2f, 5f),
                new Vector3(-1f, -1f, 6f), new Vector3(0f, 1f, 6f), new Vector3(1f, -1f, 6f),
            };
            mesh.subMeshCount = 2;
            mesh.SetIndices(new[] { 0, 1, 2 }, MeshTopology.Triangles, 0);
            mesh.SetIndices(new[] { 3, 4, 5 }, MeshTopology.Triangles, 1);
            mesh.RecalculateBounds();
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { CreateMaterial(true), CreateMaterial(false) };
            return new TestGroup(go, id);
        }

        private TestGroup CreateMeshGroup(
            string name,
            int id,
            Vector3[] vertices,
            int[] indices,
            Vector3 position,
            Material material)
        {
            GameObject go = new GameObject(name);
            ownedObjects.Add(go);
            go.transform.position = position;
            Mesh mesh = new Mesh { name = name + " mesh" };
            ownedMeshes.Add(mesh);
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return new TestGroup(go, id);
        }

        private Material CreateMaterial(bool knownShader)
        {
            Shader shader = Shader.Find(knownShader
                ? "Portable Runtime V2/RK3326/Default"
                : "Unlit/Texture");
            Assert.IsNotNull(shader, "The requested test shader must be available in the active project.");
            Material material = new Material(shader);
            ownedMaterials.Add(material);
            if (material.HasProperty("_MainTex"))
                material.mainTexture = Texture2D.whiteTexture;
            return material;
        }
    }
}
#endif
