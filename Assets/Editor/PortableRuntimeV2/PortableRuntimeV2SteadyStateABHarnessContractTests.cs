#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2SteadyStateABHarnessContractTests
    {
        [Test]
        public void IsolationKindsAreExplicitAndNotCompound()
        {
            Assert.AreEqual(
                "Current View",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.CurrentView));
            Assert.AreEqual(
                "Terrain Visual Off",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff));
            Assert.AreEqual(
                "Terrain Nature Off",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff));
            Assert.AreEqual(
                "CombinedModels Visual Off",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff));
            Assert.AreEqual(
                "Terrain Solid Albedo",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo));
            Assert.AreEqual(
                "V2 Visual Off",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff));
            Assert.AreEqual(
                "Water Visual Off",
                PortableRuntimeV2SteadyStateABHarness.GetIsolationName(
                    PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff));
        }

        [Test]
        public void TerrainVisualStateRestoresOnlyDrawHeightmap()
        {
            GameObject gameObject = new GameObject("SteadyStateHarnessTerrain");
            Terrain terrain = gameObject.AddComponent<Terrain>();
            TerrainCollider collider =
                gameObject.AddComponent<TerrainCollider>();
            TerrainData data = new TerrainData();
            terrain.terrainData = data;
            collider.terrainData = data;
            collider.enabled = false;
            bool originalDrawHeightmap = terrain.drawHeightmap;

            TerrainDrawHeightmapState state =
                new TerrainDrawHeightmapState(terrain);
            state.ApplyOff();

            Assert.IsFalse(terrain.drawHeightmap);
            Assert.IsFalse(collider.enabled);
            Assert.AreSame(data, terrain.terrainData);
            Assert.AreSame(data, collider.terrainData);

            Assert.IsTrue(state.Restore());
            Assert.AreEqual(originalDrawHeightmap, terrain.drawHeightmap);
            Assert.IsFalse(collider.enabled);
            Assert.AreSame(data, terrain.terrainData);
            Assert.AreSame(data, collider.terrainData);

            Object.DestroyImmediate(gameObject);
            Object.DestroyImmediate(data);
        }

        [Test]
        public void RendererStateRestoresExactEnabledValue()
        {
            GameObject gameObject = new GameObject("SteadyStateHarnessRenderer");
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            MeshCollider collider = gameObject.AddComponent<MeshCollider>();
            renderer.enabled = false;
            collider.enabled = false;

            RendererEnabledState state = new RendererEnabledState(renderer);
            state.ApplyOff();
            renderer.enabled = true;

            Assert.IsFalse(collider.enabled);
            Assert.IsTrue(state.Restore());
            Assert.IsFalse(renderer.enabled);
            Assert.IsFalse(collider.enabled);

            Object.DestroyImmediate(gameObject);
        }

        [Test]
        public void EmptyOptionalTargetSetsAreSafeNoOps()
        {
            PortableRuntimeV2SteadyStateSceneSnapshot snapshot =
                new PortableRuntimeV2SteadyStateSceneSnapshot();

            Assert.IsTrue(
                PortableRuntimeV2SteadyStateABHarness.IsTargetApplicable(
                    PortableRuntimeV2SteadyStateIsolationKind.CurrentView,
                    snapshot));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateABHarness.IsTargetApplicable(
                    PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff,
                    snapshot));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateABHarness.IsTargetApplicable(
                    PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff,
                    snapshot));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateABHarness.IsTargetApplicable(
                    PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo,
                    snapshot));
        }

        [Test]
        public void V2AndWaterClassificationIsConservative()
        {
            Assert.IsTrue(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsV2RendererName(
                    "PortableRuntimeV2.R6B.Candidate"));
            Assert.IsTrue(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsV2RendererName(
                    "PortableRuntimeV2.R6B.LegacyFallback.foo"));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsV2RendererName(
                    "CombinedModels"));

            Assert.IsTrue(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsWaterNameCandidate(
                    "OceanSurface"));
            Assert.IsTrue(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsWaterNameCandidate(
                    "Water Basic"));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateSceneSnapshot.IsWaterNameCandidate(
                    "DaggerfallTerrain"));
        }
    }
}
#endif
