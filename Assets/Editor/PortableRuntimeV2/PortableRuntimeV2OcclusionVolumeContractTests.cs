#if UNITY_EDITOR
using System.Collections.Generic;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.Tests
{
    public sealed class PortableRuntimeV2OcclusionVolumeContractTests
    {
        private sealed class TestGroup : IPortableRuntimeV2StaticGeometryVisibilityGroup
        {
            public readonly GameObject GameObject;
            public readonly MeshRenderer Renderer;
            public readonly MeshFilter Filter;
            private readonly int id;

            public TestGroup(GameObject gameObject, int id)
            {
                GameObject = gameObject;
                this.id = id;
                Renderer = gameObject.GetComponent<MeshRenderer>();
                Filter = gameObject.GetComponent<MeshFilter>();
            }

            public bool IsAlive { get { return GameObject != null && Renderer != null; } }
            public int StaticGeometryVisibilityId { get { return id; } }
            public int VisibilitySuppressedRendererCount
            {
                get { return Renderer != null && !Renderer.enabled ? 1 : 0; }
            }

            public bool TryGetVisibilityBounds(out Bounds bounds)
            {
                bounds = Renderer != null ? Renderer.bounds : default(Bounds);
                return Renderer != null;
            }

            public bool TrySetVisibilitySuppressed(bool suppressed)
            {
                if (Renderer == null)
                    return false;
                Renderer.enabled = !suppressed;
                return true;
            }

            public bool TryGetStaticOccluderSource(
                out MeshRenderer renderer,
                out Mesh mesh,
                out Matrix4x4 localToWorld,
                out bool sourceCurrentlyRendered)
            {
                renderer = Renderer;
                mesh = Filter != null ? Filter.sharedMesh : null;
                localToWorld = GameObject != null
                    ? GameObject.transform.localToWorldMatrix
                    : default(Matrix4x4);
                sourceCurrentlyRendered = Renderer != null && Renderer.enabled &&
                    Renderer.gameObject.activeInHierarchy;
                return renderer != null && mesh != null;
            }
        }

        private readonly List<Object> owned = new List<Object>();
        private Camera camera;
        private PortableRuntimeV2VisibilityManager manager;
        private PortableRuntimeV2OcclusionVolumeProvider provider;

        private static readonly Vector3 WallA = new Vector3(-3f, -3f, 5f);
        private static readonly Vector3 WallB = new Vector3(0f, 3f, 5f);
        private static readonly Vector3 WallC = new Vector3(3f, -3f, 5f);

        [SetUp]
        public void SetUp()
        {
            GameObject go = new GameObject("Volume test camera");
            owned.Add(go);
            camera = go.AddComponent<Camera>();
            camera.transform.position = Vector3.zero;
            camera.transform.rotation = Quaternion.identity;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;
            camera.fieldOfView = 60f;
            camera.aspect = 4f / 3f;
        }

        [TearDown]
        public void TearDown()
        {
            if (manager != null && !manager.IsDisposed)
            {
                string ignored;
                manager.TryDispose(out ignored);
            }
            for (int i = owned.Count - 1; i >= 0; i--)
            {
                if (owned[i] != null)
                    Object.DestroyImmediate(owned[i]);
            }
            owned.Clear();
        }

        [Test]
        public void OpaqueRectangleTriangleFullyHidesBoxBehindIt()
        {
            Assert.IsTrue(Proves(new Bounds(
                new Vector3(0f, -1.5f, 8f), Vector3.one * 0.2f)));
        }

        [Test]
        public void BoxPartlyOutsideVolumeRemainsVisible()
        {
            Assert.IsFalse(Proves(new Bounds(
                new Vector3(3.8f, -1.5f, 8f), Vector3.one)));
        }

        [Test]
        public void TargetInFrontOfWallRemainsVisible()
        {
            Assert.IsFalse(Proves(new Bounds(
                new Vector3(0f, -1.5f, 4f), Vector3.one * 0.2f)));
        }

        [Test]
        public void TargetIntersectingWallPlaneRemainsVisible()
        {
            Assert.IsFalse(Proves(new Bounds(
                new Vector3(0f, -1.5f, 5f), Vector3.one)));
        }

        [Test]
        public void CameraBehindWallOrientationIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2OcclusionVolumeProvider.TryProveBoundsOccluded(
                new Vector3(0f, 0f, 10f), WallA, WallB, WallC,
                new Bounds(new Vector3(0f, -1.5f, 12f), Vector3.one * 0.2f),
                1, 2));
        }

        [Test]
        public void BackFacingOccluderIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2OcclusionVolumeProvider.TryProveBoundsOccluded(
                Vector3.zero, WallA, WallC, WallB,
                new Bounds(new Vector3(0f, -1.5f, 8f), Vector3.one * 0.2f),
                1, 2));
        }

        [Test]
        public void TargetTouchingSideBoundaryIsConservativelyVisible()
        {
            Vector3 boundary = WallA * (8f / 5f);
            Assert.IsFalse(Proves(new Bounds(boundary, Vector3.zero)));
        }

        [Test]
        public void SelfOcclusionIsRejected()
        {
            Assert.IsFalse(PortableRuntimeV2OcclusionVolumeProvider.TryProveBoundsOccluded(
                Vector3.zero, WallA, WallB, WallC,
                new Bounds(new Vector3(0f, -1.5f, 8f), Vector3.one * 0.2f),
                7, 7));
        }

        [Test]
        public void SecondSourceGroupCanOccludeTarget()
        {
            Assert.IsTrue(PortableRuntimeV2OcclusionVolumeProvider.TryProveBoundsOccluded(
                Vector3.zero, WallA, WallB, WallC,
                new Bounds(new Vector3(0f, -1.5f, 8f), Vector3.one * 0.2f),
                7, 8));
        }

        [Test]
        public void TransparentCutoutAndUnknownMaterialsCannotCertify()
        {
            Material transparent = CreateMaterial(true);
            transparent.renderQueue = 3000;
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider
                .IsCertifiedOpaqueMaterial(transparent));

            Material cutout = CreateMaterial(true);
            cutout.shaderKeywords = new[] { "_ALPHATEST_ON" };
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider
                .IsCertifiedOpaqueMaterial(cutout));

            Material unknown = CreateMaterial(false);
            Assert.IsFalse(PortableRuntimeV2SoftwareOcclusionProvider
                .IsCertifiedOpaqueMaterial(unknown));
        }

        [Test]
        public void CameraMovementRebuildsCurrentPlanesImmediately()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Tick(true, 0f);
            Assert.IsFalse(target.Renderer.enabled);

            camera.transform.position = new Vector3(0.1f, 0f, 0f);
            Tick(true, 0.01f);
            Assert.IsFalse(target.Renderer.enabled,
                "The moved camera must get a same-tick current volume proof.");
            Assert.IsTrue(provider.IsProofReady(camera));
        }

        [Test]
        public void StaleCameraPlanesNeverSuppress()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Tick(true, 0f);
            Assert.IsFalse(target.Renderer.enabled);

            camera.transform.position = new Vector3(20f, 0f, 0f);
            Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
            Assert.IsTrue(target.Renderer.enabled);
            Assert.IsFalse(provider.IsProofReady(camera));
        }

        [Test]
        public void StreamSourceRemovalRestoresVisible()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Tick(true, 0f);
            Assert.IsFalse(target.Renderer.enabled);

            Assert.IsTrue(manager.Unregister(wall));
            Assert.IsTrue(target.Renderer.enabled);
            Tick(true, 0.01f);
            Assert.IsTrue(target.Renderer.enabled);
        }

        [Test]
        public void TierRepresentationMeshChangeRestoresOwnershipSafely()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Tick(true, 0f);
            Assert.IsFalse(target.Renderer.enabled);

            Mesh replacement = CreateWallMesh("Replacement tier mesh");
            wall.Filter.sharedMesh = replacement;
            Assert.IsTrue(manager.ValidateCameraBeforeCull(camera, true));
            Assert.IsTrue(target.Renderer.enabled);
        }

        [Test]
        public void OffRestoresLeaseImmediately()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Tick(true, 0f);
            Assert.IsFalse(target.Renderer.enabled);

            Tick(false, 0.01f);
            Assert.IsTrue(target.Renderer.enabled);
        }

        [Test]
        public void SuppressionChangesRendererOnlyAndLeavesGameplayObjectAndColliderActive()
        {
            TestGroup wall;
            TestGroup target;
            CreateIntegratedPair(out wall, out target);
            Collider collider = target.GameObject.GetComponent<Collider>();
            Tick(true, 0f);

            Assert.IsFalse(target.Renderer.enabled);
            Assert.IsTrue(target.GameObject.activeSelf);
            Assert.IsNotNull(collider);
            Assert.IsTrue(collider.enabled);
        }

        private static bool Proves(Bounds bounds)
        {
            return PortableRuntimeV2OcclusionVolumeProvider.TryProveBoundsOccluded(
                Vector3.zero, WallA, WallB, WallC, bounds, 1, 2);
        }

        private void CreateIntegratedPair(out TestGroup wall, out TestGroup target)
        {
            wall = CreateWallGroup(101);
            target = CreateBoxGroup(102);
            provider = new PortableRuntimeV2OcclusionVolumeProvider();
            manager = new PortableRuntimeV2VisibilityManager(provider,
                new PortableRuntimeV2VisibilityManagerSettings(16, 8, 0.1f));
            Assert.IsTrue(manager.Register(wall));
            Assert.IsTrue(manager.Register(target));
        }

        private void Tick(bool enabled, float time)
        {
            manager.Tick(camera, time, enabled);
        }

        private TestGroup CreateWallGroup(int id)
        {
            GameObject go = new GameObject("Exact opaque wall");
            owned.Add(go);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = CreateWallMesh("Exact opaque wall mesh");
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CreateMaterial(true);
            return new TestGroup(go, id);
        }

        private Mesh CreateWallMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            owned.Add(mesh);
            mesh.vertices = new[]
            {
                new Vector3(-3f, -3f, 5f),
                new Vector3(0f, 3f, 5f),
                new Vector3(3f, -3f, 5f),
            };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private TestGroup CreateBoxGroup(int id)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            owned.Add(go);
            go.name = "Occluded render-only target";
            go.transform.position = new Vector3(0f, -1.5f, 8f);
            go.transform.localScale = Vector3.one * 0.2f;
            go.GetComponent<MeshRenderer>().sharedMaterial = CreateMaterial(true);
            return new TestGroup(go, id);
        }

        private Material CreateMaterial(bool knownShader)
        {
            Shader shader = Shader.Find(knownShader
                ? "Portable Runtime V2/RK3326/Default"
                : "Unlit/Texture");
            Assert.IsNotNull(shader);
            Material material = new Material(shader);
            owned.Add(material);
            if (material.HasProperty("_MainTex"))
                material.mainTexture = Texture2D.whiteTexture;
            return material;
        }
    }
}
#endif
