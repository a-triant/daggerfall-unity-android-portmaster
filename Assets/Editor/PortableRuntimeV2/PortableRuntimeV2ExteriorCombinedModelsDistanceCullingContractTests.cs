#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2ExteriorCombinedModelsDistanceCullingContractTests
    {
        private GameObject root;
        private GameObject locationObject;
        private GameObject blockObject;
        private GameObject modelsObject;
        private GameObject combinedObject;
        private Mesh combinedMesh;
        private MeshFilter combinedFilter;
        private MeshRenderer combinedRenderer;
        private MeshCollider combinedCollider;
        private DaggerfallMesh combinedDaggerfallMesh;
        private PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager manager;

        [SetUp]
        public void SetUp()
        {
            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ResetForTests();
            manager = new PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager();

            root = new GameObject("DistanceCullingTestRoot");
            locationObject = new GameObject("DaggerfallLocation [Region=Test, Name=Test]");
            locationObject.transform.SetParent(root.transform, false);
            locationObject.AddComponent<DaggerfallLocation>();

            blockObject = new GameObject("DaggerfallBlock [TEST.RMB]");
            blockObject.transform.SetParent(locationObject.transform, false);
            blockObject.AddComponent<DaggerfallRMBBlock>();

            modelsObject = new GameObject("Models");
            modelsObject.transform.SetParent(blockObject.transform, false);

            combinedObject = new GameObject("CombinedModels");
            combinedObject.transform.SetParent(modelsObject.transform, false);
            combinedDaggerfallMesh = combinedObject.AddComponent<DaggerfallMesh>();
            combinedFilter = combinedObject.GetComponent<MeshFilter>();
            combinedRenderer = combinedObject.GetComponent<MeshRenderer>();
            combinedCollider = combinedObject.AddComponent<MeshCollider>();
            combinedMesh = CreateTestMesh();
            combinedFilter.sharedMesh = combinedMesh;
            combinedCollider.sharedMesh = combinedMesh;
        }

        [TearDown]
        public void TearDown()
        {
            if (manager != null)
            {
                string ignored;
                manager.ClearAndRestore(out ignored);
                manager.Dispose();
                manager = null;
            }

            if (root != null)
                Object.DestroyImmediate(root);
            if (combinedMesh != null)
                Object.DestroyImmediate(combinedMesh);
            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ResetForTests();
        }

        [Test]
        public void EligibleRendererRequiresTheStockExteriorHierarchy()
        {
            Assert.IsTrue(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    combinedRenderer));

            string error;
            manager.Enable();
            Assert.IsTrue(manager.TryRegisterRenderer(combinedRenderer, out error), error);
            Assert.AreEqual(1, manager.TrackedRendererCount);
        }

        [Test]
        public void FarEligibleRendererChangesOnlyRendererEnabled()
        {
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            bool originalActive = combinedObject.activeSelf;
            Mesh originalMesh = combinedFilter.sharedMesh;
            MeshCollider originalCollider = combinedCollider;
            DaggerfallMesh originalDaggerfallMesh = combinedDaggerfallMesh;

            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-far", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);
            Assert.AreEqual(originalActive, combinedObject.activeSelf);
            Assert.AreSame(originalMesh, combinedFilter.sharedMesh);
            Assert.AreSame(originalCollider, combinedObject.GetComponent<MeshCollider>());
            Assert.AreSame(originalDaggerfallMesh, combinedObject.GetComponent<DaggerfallMesh>());
            Assert.IsTrue(combinedCollider.enabled);
        }

        [Test]
        public void StockTierPresentationClaimExcludesQualificationDistanceCuller()
        {
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            int tierOwner = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
            int cullerOwner = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
            Assert.IsTrue(PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                combinedRenderer,
                tierOwner,
                PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation));

            Assert.IsFalse(PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimDistanceCulling(
                combinedRenderer,
                cullerOwner),
                "The qualification culler must not write Renderer.enabled behind the tier compositor.");
            Assert.AreEqual(PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation,
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(combinedRenderer));

            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                combinedRenderer,
                tierOwner,
                PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation);
            Assert.IsTrue(PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimDistanceCulling(
                combinedRenderer,
                cullerOwner),
                "The qualification culler may claim the renderer again after tier ownership ends.");
            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseDistanceCulling(
                combinedRenderer,
                cullerOwner);

            Assert.IsTrue(PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                combinedRenderer,
                tierOwner,
                PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation));
            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-tier-owner-keeps-enabled-state", out error), error);
            Assert.IsTrue(combinedRenderer.enabled,
                "The culler must not transiently suppress a renderer owned by the stock tier presenter.");
            Assert.AreEqual(PortableRuntimeV2ExteriorRendererAuthorityKind.StockTierPresentation,
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(combinedRenderer));
        }

        [Test]
        public void NearEligibleRendererRemainsUnchanged()
        {
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(100f, 0f, 0f);
            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-near", out error), error);
            Assert.IsTrue(combinedRenderer.enabled);
            Assert.AreEqual(0, manager.GetStatus().CurrentlyCulledCount);
        }

        [Test]
        public void UsesBoundsSurfaceDistanceRatherThanTransformCenter()
        {
            float distanceSqr;
            Assert.IsTrue(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.TryGetBoundsSurfaceDistanceSqr(
                    combinedRenderer,
                    Vector3.zero,
                    out distanceSqr));

            combinedObject.transform.position = new Vector3(680f, 0f, 0f);
            Assert.IsTrue(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.TryGetBoundsSurfaceDistanceSqr(
                    combinedRenderer,
                    Vector3.zero,
                    out distanceSqr));
            Assert.That(distanceSqr, Is.EqualTo(630f * 630f).Within(0.01f));

            RegisterAndEnable();
            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-surface", out error), error);
            Assert.IsTrue(combinedRenderer.enabled,
                "A center-distance test would cull this renderer; bounds surface distance must keep it near.");
        }

        [Test]
        public void HysteresisCullsKeepsOwnedStateAndRestoresBelowRestoreThreshold()
        {
            RegisterAndEnable();
            string error;

            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-cull", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);

            combinedObject.transform.position = new Vector3(675f, 0f, 0f);
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-hysteresis", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);

            combinedObject.transform.position = new Vector3(649f, 0f, 0f);
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-restore", out error), error);
            Assert.IsTrue(combinedRenderer.enabled);
        }

        [Test]
        public void OriginallyDisabledRendererIsNeverEnabled()
        {
            combinedRenderer.enabled = false;
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(701f, 0f, 0f);

            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-originally-disabled", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);
            Assert.AreEqual(0, manager.GetStatus().ManagerOwnedDisabledCount);

            Assert.IsTrue(manager.DisableAndRestore(out error), error);
            Assert.IsFalse(combinedRenderer.enabled);
        }

        [Test]
        public void DisableRestoresOnlyManagerOwnedRenderer()
        {
            RegisterAndEnable();
            GameObject externallyDisabledObject;
            MeshRenderer externallyDisabledRenderer = CreateAdditionalEligibleRenderer(
                "CombinedModels", 701f, out externallyDisabledObject);
            externallyDisabledRenderer.enabled = false;
            string error;
            Assert.IsTrue(manager.TryRegisterRenderer(externallyDisabledRenderer, out error), error);

            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-owned-only", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);
            Assert.IsFalse(externallyDisabledRenderer.enabled);

            Assert.IsTrue(manager.DisableAndRestore(out error), error);
            Assert.IsTrue(combinedRenderer.enabled);
            Assert.IsFalse(externallyDisabledRenderer.enabled);
            Object.DestroyImmediate(externallyDisabledObject);
        }

        [Test]
        public void DestroyedRendererIsRemovedWithoutReenablingStaleState()
        {
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-destroy", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);

            Object.DestroyImmediate(combinedObject);
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-stale-cleanup", out error), error);
            PortableRuntimeV2ExteriorCombinedModelsDistanceCullingStatus status = manager.GetStatus();
            Assert.AreEqual(0, status.EligibleResidentRendererCount);
            Assert.AreEqual(0, status.ManagerOwnedDisabledCount);
        }

        [Test]
        public void IneligibleStandaloneInteriorDungeonAndV2RenderersAreRejected()
        {
            GameObject standalone = new GameObject("CombinedModels");
            DaggerfallMesh standaloneMesh = standalone.AddComponent<DaggerfallMesh>();
            standaloneMesh.GetComponent<MeshFilter>().sharedMesh = combinedMesh;
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    standalone.GetComponent<MeshRenderer>()));

            DaggerfallInterior interior = locationObject.AddComponent<DaggerfallInterior>();
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    combinedRenderer));
            Object.DestroyImmediate(interior);

            DaggerfallDungeon dungeon = locationObject.AddComponent<DaggerfallDungeon>();
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    combinedRenderer));
            Object.DestroyImmediate(dungeon);

            GameObject candidate = new GameObject("PortableRuntimeV2.Partial.Candidate.Test");
            candidate.transform.SetParent(modelsObject.transform, false);
            MeshRenderer candidateRenderer = candidate.AddComponent<MeshRenderer>();
            candidate.AddComponent<MeshFilter>().sharedMesh = combinedMesh;
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    candidateRenderer));

            GameObject fallback = new GameObject("PortableRuntimeV2.Partial.LegacyFallback.Test");
            fallback.transform.SetParent(modelsObject.transform, false);
            MeshRenderer fallbackRenderer = fallback.AddComponent<MeshRenderer>();
            fallback.AddComponent<MeshFilter>().sharedMesh = combinedMesh;
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    fallbackRenderer));

            GameObject preview = new GameObject("PortableRuntimeV2.StageD.Preview");
            preview.transform.SetParent(modelsObject.transform, false);
            DaggerfallMesh previewMesh = preview.AddComponent<DaggerfallMesh>();
            previewMesh.GetComponent<MeshFilter>().sharedMesh = combinedMesh;
            Assert.IsFalse(
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingManager.IsEligibleNormalExteriorCombinedModels(
                    preview.GetComponent<MeshRenderer>()));

            Object.DestroyImmediate(standalone);
            Object.DestroyImmediate(candidate);
            Object.DestroyImmediate(fallback);
            Object.DestroyImmediate(preview);
        }

        [Test]
        public void ExternalVisualAuthorityTakeoverPreventsBlindRestore()
        {
            RegisterAndEnable();
            combinedObject.transform.position = new Vector3(701f, 0f, 0f);
            string error;
            Assert.IsTrue(manager.Refresh(Vector3.zero, "test-takeover", out error), error);
            Assert.IsFalse(combinedRenderer.enabled);

            int externalOwner = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
            Assert.IsTrue(PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                combinedRenderer,
                externalOwner,
                PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2));

            Assert.IsTrue(manager.DisableAndRestore(out error), error);
            Assert.IsFalse(combinedRenderer.enabled);
            Assert.AreEqual(0, manager.GetStatus().ManagerOwnedDisabledCount);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2,
                PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(combinedRenderer));
            PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                combinedRenderer,
                externalOwner,
                PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2);
        }

        private void RegisterAndEnable()
        {
            manager.Enable();
            string error;
            Assert.IsTrue(manager.TryRegisterRenderer(combinedRenderer, out error), error);
        }

        private MeshRenderer CreateAdditionalEligibleRenderer(
            string name,
            float x,
            out GameObject gameObject)
        {
            gameObject = new GameObject(name);
            gameObject.transform.SetParent(modelsObject.transform, false);
            gameObject.transform.position = new Vector3(x, 0f, 0f);
            DaggerfallMesh daggerfallMesh = gameObject.AddComponent<DaggerfallMesh>();
            gameObject.GetComponent<MeshFilter>().sharedMesh = combinedMesh;
            return gameObject.GetComponent<MeshRenderer>();
        }

        private static Mesh CreateTestMesh()
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(-50f, 0f, 0f),
                new Vector3(50f, 0f, 0f),
                new Vector3(50f, 1f, 0f),
                new Vector3(-50f, 1f, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
#endif
