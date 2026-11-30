#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    // The bundled Unity Test Framework does not expose NonParallelizable.
    public sealed class PortableRuntimeV2StageDR4AFingerprintSafetyTests
    {
        private Scene fixtureScene;
        private string prefix;

        [SetUp]
        public void SetUp()
        {
            Assert.IsFalse(EditorApplication.isPlaying);
            prefix = "DR4C-Fingerprint-" + Guid.NewGuid().ToString("N") + "-";
            fixtureScene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void TearDown()
        {
            if (fixtureScene.IsValid())
                EditorSceneManager.ClosePreviewScene(fixtureScene);
            // Includes accidental fixture-local clones on assertion failure.
            // Never destroy unrelated scene objects/assets.
            foreach (Object value in FixtureResources())
                Object.DestroyImmediate(value);
        }

        [Test]
        public void SharedPhysicsMaterialRemainsSharedAcrossRepeatedCaptures()
        {
            PhysicMaterial material = PhysicsMaterial("shared");
            BoxCollider a = Box("a", material);
            BoxCollider b = Box("b", material);
            int id = material.GetInstanceID();
            AssertNoOpCaptures(a.gameObject, b.gameObject);
            Assert.AreSame(material, a.sharedMaterial);
            Assert.AreSame(material, b.sharedMaterial);
            Assert.AreSame(a.sharedMaterial, b.sharedMaterial);
            Assert.AreEqual(id, a.sharedMaterial.GetInstanceID());
            Assert.AreEqual(id, b.sharedMaterial.GetInstanceID());
            Assert.AreEqual(1, FixtureResources().OfType<PhysicMaterial>().Count());
        }

        [Test]
        public void NullPhysicsMaterialRemainsNullAndDeterministic()
        {
            BoxCollider a = Box("a", null);
            BoxCollider b = Box("b", null);
            AssertNoOpCaptures(a.gameObject, b.gameObject);
            Assert.IsNull(a.sharedMaterial);
            Assert.IsNull(b.sharedMaterial);
            Assert.AreEqual(0, FixtureResources().OfType<PhysicMaterial>().Count());
            StringAssert.Contains("sharedMaterial=<null>", Capture(a.gameObject, "a").ColliderState);
        }

        [Test]
        public void DistinctAssignedPhysicsMaterialsAreNotReplaced()
        {
            PhysicMaterial first = PhysicsMaterial("first");
            PhysicMaterial second = PhysicsMaterial("second");
            BoxCollider a = Box("a", first);
            BoxCollider b = Box("b", second);
            AssertNoOpCaptures(a.gameObject, b.gameObject);
            Assert.AreSame(first, a.sharedMaterial);
            Assert.AreSame(second, b.sharedMaterial);
            Assert.AreNotSame(a.sharedMaterial, b.sharedMaterial);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IntentionalColliderStateChangeStillChangesDigest(bool changeTrigger)
        {
            BoxCollider collider = Box("a", null);
            string before = Digest(Capture(collider.gameObject, "a"));
            if (changeTrigger)
                collider.isTrigger = true;
            else
                collider.enabled = false;
            string after = Digest(Capture(collider.gameObject, "a"));
            Assert.AreNotEqual(before, after);
            AssertNoOpCaptures(collider.gameObject);
        }

        [Test]
        public void AssignedPhysicsMaterialIdentityRemainsObservable()
        {
            PhysicMaterial first = PhysicsMaterial("first");
            PhysicMaterial second = PhysicsMaterial("second");
            // Same transform, stable identity and all other observed fields.
            BoxCollider a = Box("a", first);
            BoxCollider b = Box("b", second);
            var left = Capture(a.gameObject, "same-identity");
            var right = Capture(b.gameObject, "same-identity");
            Assert.AreNotEqual(Digest(left), Digest(right));
            StringAssert.Contains(first.GetInstanceID().ToString(CultureInfo.InvariantCulture), left.ColliderState);
            StringAssert.Contains(second.GetInstanceID().ToString(CultureInfo.InvariantCulture), right.ColliderState);
            right.ColliderState = left.ColliderState;
            Assert.AreEqual(Digest(left), Digest(right), "Only the assigned physics reference should differ.");
            b.sharedMaterial = null;
            Assert.AreNotEqual(Digest(left), Digest(Capture(b.gameObject, "same-identity")));
            Assert.AreSame(first, a.sharedMaterial);
            Assert.IsNull(b.sharedMaterial);
        }

        [Test]
        public void SharedRenderMaterialsAndMeshesAreNotInstantiatedOrAssigned()
        {
            Shader shader = Shader.Find("Daggerfall/Default");
            Assert.IsNotNull(shader);
            Material material = new Material(shader) { name = prefix + "render" };
            Mesh mesh = new Mesh { name = prefix + "mesh" };
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            GameObject a = RenderObject("a", material, mesh);
            GameObject b = RenderObject("b", material, mesh);
            AssertNoOpCaptures(a, b);
            foreach (GameObject go in new[] { a, b })
            {
                Assert.AreSame(material, go.GetComponent<MeshRenderer>().sharedMaterials[0]);
                Assert.AreSame(mesh, go.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreSame(mesh, go.GetComponent<MeshCollider>().sharedMesh);
            }
            Assert.AreEqual(1, FixtureResources().OfType<Material>().Count());
            Assert.AreEqual(1, FixtureResources().OfType<Mesh>().Count());
        }

        [Test]
        public void ExistingStoppedFingerprintSelfCheckStillPassesWithoutRasterProof()
        {
            // Invoke ONLY the existing pure-record self-check, not RunProof or
            // LastResult (which describes an earlier measured raster proof).
            MethodInfo method = typeof(PortableRuntimeV2StageDR4AEquivalence).GetMethod(
                "RunFingerprintSelfCheck", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method);
            var result = new PortableRuntimeV2StageDR4AResult();
            Assert.IsTrue((bool)method.Invoke(null, new object[] { result }));
            Assert.AreEqual("b5dc0d24047d38f767442ddc2a46f0268d6482ea235c4a7c7e2f625300fc218e",
                result.StockFingerprint);
            TestContext.WriteLine("Stopped fingerprint self-check: " + result.StockFingerprint);
        }

        private GameObject NewObject(string suffix)
        {
            var go = new GameObject(prefix + suffix);
            SceneManager.MoveGameObjectToScene(go, fixtureScene);
            return go;
        }

        private PhysicMaterial PhysicsMaterial(string suffix)
        {
            return new PhysicMaterial(prefix + suffix);
        }

        private BoxCollider Box(string suffix, PhysicMaterial material)
        {
            BoxCollider collider = NewObject(suffix).AddComponent<BoxCollider>();
            collider.sharedMaterial = material;
            collider.center = new Vector3(1, 2, 3);
            collider.size = new Vector3(2, 3, 4);
            collider.contactOffset = 0.02f;
            return collider;
        }

        private GameObject RenderObject(string suffix, Material material, Mesh mesh)
        {
            GameObject go = NewObject(suffix);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { material };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        private Object[] FixtureResources()
        {
            if (prefix == null)
                return new Object[0];
            return Resources.FindObjectsOfTypeAll<PhysicMaterial>().Cast<Object>()
                .Concat(Resources.FindObjectsOfTypeAll<Material>())
                .Concat(Resources.FindObjectsOfTypeAll<Mesh>())
                .Where(value => value.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        }

        private static PortableRuntimeV2StageDR4AStockFingerprintRecord Capture(GameObject go, string identity)
        {
            return PortableRuntimeV2StageDR4AStockFingerprint.Capture(identity, go, "fixture");
        }

        private static string Digest(params PortableRuntimeV2StageDR4AStockFingerprintRecord[] records)
        {
            return PortableRuntimeV2StageDR4AStockFingerprint.BuildDigest(records);
        }

        private void AssertNoOpCaptures(params GameObject[] objects)
        {
            // Read-only serialization observes every serialized component field,
            // not only the fields that happen to be included in the digest.
            Object[] observed = objects.Cast<Object>()
                .Concat(objects.SelectMany(go => go.GetComponents<Component>()).Cast<Object>())
                .Concat(FixtureResources()).ToArray();
            string[] before = observed.Select(value => EditorJsonUtility.ToJson(value)).ToArray();
            int[] resourceIds = FixtureResources().Select(value => value.GetInstanceID()).OrderBy(id => id).ToArray();
            PortableRuntimeV2StageDR4AStockFingerprintCapture first = null;
            for (int iteration = 0; iteration < 2; iteration++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintCapture current =
                    PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(objects.Select((go, index) =>
                    Capture(go, "fixture/" + index)).ToArray());
                if (iteration == 0)
                    first = current;
                else
                {
                    PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference difference =
                        PortableRuntimeV2StageDR4AStockFingerprint.CompareCaptures(first, current);
                    Assert.IsTrue(difference.IsEqual, "Repeated diagnostic capture changed.");
                    CollectionAssert.AreEqual(first.Records, current.Records,
                        "Repeated diagnostic capture records changed.");
                }
                CollectionAssert.AreEqual(before, observed.Select(value => EditorJsonUtility.ToJson(value)).ToArray(),
                    "Capture changed a component, transform, hierarchy or resource.");
                CollectionAssert.AreEqual(resourceIds,
                    FixtureResources().Select(value => value.GetInstanceID()).OrderBy(id => id).ToArray(),
                    "Capture instantiated a fixture-local material or mesh.");
            }
        }
    }
}
#endif
