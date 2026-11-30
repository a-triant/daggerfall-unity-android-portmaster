#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR4CResolverContractTests
    {
        private readonly List<UnityEngine.Object> ownedObjects =
            new List<UnityEngine.Object>();
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            for (int i = ownedObjects.Count - 1; i >= 0; i--)
                if (ownedObjects[i] != null)
                    UnityEngine.Object.DestroyImmediate(ownedObjects[i]);
            ownedObjects.Clear();
            root = null;
        }

        [Test]
        public void CanonicalRmbBlockHierarchyMustExistBeforeCombinedModelsCanResolve()
        {
            root = new GameObject("DaggerfallBlock [TEST.RMB]");
            DaggerfallRMBBlock block = root.AddComponent<DaggerfallRMBBlock>();
            GameObject arbitraryCombinedModels = new GameObject("CombinedModels");
            arbitraryCombinedModels.transform.SetParent(root.transform, false);

            DaggerfallMesh selected;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                block, out selected, out error));
            StringAssert.Contains("Models", error);
            Assert.IsNull(selected);
        }

        [Test]
        public void ExactSharedCombinerOutputIsSelectedAndStandaloneVisualsAreNotAbsorbed()
        {
            BoundaryFixture fixture = CreateFixture();

            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);
            Assert.AreSame(fixture.Combined, selected);
            Assert.AreNotSame(fixture.Gate, selected);
            Assert.AreNotSame(fixture.BulletinBoard, selected);
            Assert.AreEqual("CombinedModels", selected.gameObject.name);
        }

        [Test]
        public void RecursiveDaggerfallMeshTraversalCannotBecomeTheBoundary()
        {
            BoundaryFixture fixture = CreateFixture();
            Assert.AreEqual(3, fixture.Block.GetComponentsInChildren<DaggerfallMesh>(true).Length);

            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);
            Assert.AreSame(fixture.Combined, selected);
            Assert.AreEqual(1, selected.GetComponentsInChildren<DaggerfallMesh>(true).Length);
        }

        [Test]
        public void StandaloneCityGateAndBulletinBoardRemainOutsideAuthoritativeBoundary()
        {
            BoundaryFixture fixture = CreateFixture();
            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);
            Assert.AreNotSame(fixture.Gate, selected);
            Assert.AreNotSame(fixture.BulletinBoard, selected);
            Assert.AreEqual("DaggerfallMesh [ID=446]", fixture.Gate.gameObject.name);
            Assert.AreEqual("DaggerfallMesh [ID=41739]", fixture.BulletinBoard.gameObject.name);
        }

        [Test]
        public void BillboardOutsideExactBoundaryDoesNotInvalidateCombinedModels()
        {
            BoundaryFixture fixture = CreateFixture();
            Assert.IsFalse(fixture.Billboard.GetComponent<MeshRenderer>().enabled);

            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);
            Assert.AreSame(fixture.Combined, selected);
        }

        [Test]
        public void UnknownExtraVisualOutsideBoundaryIsNotSilentlyAbsorbed()
        {
            BoundaryFixture fixture = CreateFixture();
            DaggerfallMesh unknown = CreateDaggerfallMesh(
                "UnexpectedLegacyVisual", fixture.Models.transform, 1, new[] { 123 });

            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);
            Assert.AreSame(fixture.Combined, selected);
            Assert.AreNotSame(unknown, selected);
            Assert.AreEqual(4, fixture.Block.GetComponentsInChildren<DaggerfallMesh>(true).Length);
        }

        [Test]
        public void UnexpectedContentInsideCombinedModelsFailsClosed()
        {
            BoundaryFixture fixture = CreateFixture();
            GameObject unexpectedChild = new GameObject("UnexpectedChild");
            unexpectedChild.transform.SetParent(fixture.Combined.transform, false);

            DaggerfallMesh selected;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error));
            StringAssert.Contains("unexpected child", error);
            Assert.IsNull(selected);
        }

        [Test]
        public void ZeroOrMultipleCombinedModelsFailClosed()
        {
            BoundaryFixture zeroFixture = CreateFixture();
            zeroFixture.Combined.gameObject.name = "CombinedModel";
            DaggerfallMesh selected;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                zeroFixture.Block, out selected, out error));
            StringAssert.Contains("exactly one", error);

            TearDown();
            BoundaryFixture multipleFixture = CreateFixture();
            GameObject duplicate = new GameObject("CombinedModels");
            duplicate.transform.SetParent(multipleFixture.Models.transform, false);
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                multipleFixture.Block, out selected, out error));
            StringAssert.Contains("exactly one", error);
        }

        [Test]
        public void MissingRequiredMeshComponentsAndNullSharedMeshFailClosed()
        {
            BoundaryFixture missingFilterFixture = CreateFixture();
            UnityEngine.Object.DestroyImmediate(missingFilterFixture.Combined.GetComponent<DaggerfallMesh>());
            DaggerfallMesh selected;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                missingFilterFixture.Block, out selected, out error));
            StringAssert.Contains("DaggerfallMesh", error);

            TearDown();
            BoundaryFixture nullMeshFixture = CreateFixture();
            nullMeshFixture.Combined.GetComponent<MeshFilter>().sharedMesh = null;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                nullMeshFixture.Block, out selected, out error));
            StringAssert.Contains("incomplete", error);
        }

        [Test]
        public void MeshMaterialArrayMismatchFailsClosed()
        {
            BoundaryFixture fixture = CreateFixture();
            fixture.Combined.GetComponent<MeshRenderer>().sharedMaterials =
                new[] { fixture.Combined.GetComponent<MeshRenderer>().sharedMaterials[0] };

            DaggerfallMesh selected;
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error));
            StringAssert.Contains("material", error);
        }

        [Test]
        public void CandidateCoverageUsesProvenanceAndTrianglesInsteadOfSlotToBindingEquality()
        {
            List<string> identities = new List<string> { "id/0", "id/1", "id/2", "id/3", "id/4" };
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryReconcileCandidateCoverage(
                "fixture/0",
                5,
                174,
                15,
                5,
                174,
                identities,
                new List<string>(identities),
                4,
                3,
                1,
                174,
                out error), error);
        }

        [Test]
        public void UnresolvedCandidateIdentityFailsClosed()
        {
            string error;
            Assert.IsFalse(PortableRuntimeV2StageDR4BEditorHarness.TryReconcileCandidateCoverage(
                "fixture/unresolved",
                5,
                174,
                15,
                5,
                174,
                new List<string> { "id/0", "id/unknown" },
                new List<string> { "id/0" },
                4,
                3,
                1,
                174,
                out error));
            StringAssert.Contains("not represented", error);
        }

        [Test]
        public void FourBlockStructuralFixturePreservesTheAuthoritativeGateMetrics()
        {
            for (int block = 0; block < 4; block++)
            {
                List<string> identities = new List<string>
                {
                    "block" + block + "/0",
                    "block" + block + "/1",
                    "block" + block + "/2",
                    "block" + block + "/3",
                    "block" + block + "/4",
                };
                string error;
                Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryReconcileCandidateCoverage(
                    "fixture/" + block,
                    5,
                    174,
                    15,
                    5,
                    174,
                    identities,
                    new List<string>(identities),
                    4,
                    3,
                    1,
                    174,
                    out error), error);
            }
        }

        [Test]
        public void ResolverDoesNotMutateStockObjects()
        {
            BoundaryFixture fixture = CreateFixture();
            MeshFilter filter = fixture.Combined.GetComponent<MeshFilter>();
            MeshRenderer renderer = fixture.Combined.GetComponent<MeshRenderer>();
            Mesh originalMesh = filter.sharedMesh;
            Material[] originalMaterials = renderer.sharedMaterials;
            bool originalEnabled = renderer.enabled;
            int[] originalDefaults = fixture.Combined.GetDefaultTextures();

            DaggerfallMesh selected;
            string error;
            Assert.IsTrue(PortableRuntimeV2StageDR4BEditorHarness.TryFindAuthoritativeCombinedModels(
                fixture.Block, out selected, out error), error);

            Assert.AreSame(originalMesh, filter.sharedMesh);
            CollectionAssert.AreEqual(originalMaterials, renderer.sharedMaterials);
            Assert.AreEqual(originalEnabled, renderer.enabled);
            CollectionAssert.AreEqual(originalDefaults, fixture.Combined.GetDefaultTextures());
        }

        private BoundaryFixture CreateFixture()
        {
            root = new GameObject("DaggerfallBlock [TEST.RMB]");
            DaggerfallRMBBlock block = root.AddComponent<DaggerfallRMBBlock>();
            GameObject models = new GameObject("Models");
            models.transform.SetParent(root.transform, false);
            DaggerfallMesh combined = CreateDaggerfallMesh(
                "CombinedModels", models.transform, 2, new[] { 101, 102 });
            DaggerfallMesh gate = CreateDaggerfallMesh(
                "DaggerfallMesh [ID=446]", models.transform, 1, new[] { 201 });
            DaggerfallMesh board = CreateDaggerfallMesh(
                "DaggerfallMesh [ID=41739]", models.transform, 1, new[] { 301 });

            GameObject billboard = new GameObject("DaggerfallBillboard");
            billboard.transform.SetParent(models.transform, false);
            billboard.AddComponent<DaggerfallBillboard>();
            Mesh billboardMesh = CreateMesh("BillboardMesh", 1);
            billboard.GetComponent<MeshFilter>().sharedMesh = billboardMesh;
            billboard.GetComponent<MeshRenderer>().sharedMaterials =
                new[] { CreateMaterial("BillboardMaterial") };
            billboard.GetComponent<MeshRenderer>().enabled = false;

            return new BoundaryFixture
            {
                Root = root,
                Block = block,
                Models = models,
                Combined = combined,
                Gate = gate,
                BulletinBoard = board,
                Billboard = billboard,
            };
        }

        private DaggerfallMesh CreateDaggerfallMesh(
            string name,
            Transform parent,
            int submeshCount,
            int[] textureKeys)
        {
            GameObject gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent, false);
            DaggerfallMesh daggerfallMesh = gameObject.AddComponent<DaggerfallMesh>();
            Mesh mesh = CreateMesh(name + "Mesh", submeshCount);
            gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
            Material[] materials = new Material[submeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = CreateMaterial(name + "Material" + i);
            gameObject.GetComponent<MeshRenderer>().sharedMaterials = materials;
            daggerfallMesh.SetDefaultTextures(textureKeys);
            return daggerfallMesh;
        }

        private Mesh CreateMesh(string name, int submeshCount)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            mesh.subMeshCount = submeshCount;
            for (int i = 0; i < submeshCount; i++)
                mesh.SetTriangles(new[] { 0, 1, 2 }, i, false);
            mesh.RecalculateBounds();
            ownedObjects.Add(mesh);
            return mesh;
        }

        private Material CreateMaterial(string name)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Standard");
            Assert.IsNotNull(shader, "The editor test fixture could not find a stock test shader.");
            Material material = new Material(shader) { name = name };
            ownedObjects.Add(material);
            return material;
        }

        private sealed class BoundaryFixture
        {
            public GameObject Root;
            public DaggerfallRMBBlock Block;
            public GameObject Models;
            public DaggerfallMesh Combined;
            public DaggerfallMesh Gate;
            public DaggerfallMesh BulletinBoard;
            public GameObject Billboard;
        }
    }
}
#endif
