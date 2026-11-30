#if UNITY_EDITOR
using System.Reflection;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2SteadyStateIsolationControllerContractTests
    {
        [Test]
        public void ControllerChordUsesQualifiedShoulderStickIdentityAndEdges()
        {
            Assert.AreEqual(
                KeyCode.JoystickButton4,
                PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftShoulderKey);
            Assert.AreEqual(
                KeyCode.JoystickButton5,
                PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerRightShoulderKey);
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateIsolationInputPolicy.IsControllerChordHeld(
                    false, false, false));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateIsolationInputPolicy.IsControllerChordHeld(
                    true, true, false));
            Assert.IsFalse(
                PortableRuntimeV2SteadyStateIsolationInputPolicy.IsControllerChordHeld(
                    true, false, true));
            Assert.IsTrue(
                PortableRuntimeV2SteadyStateIsolationInputPolicy.IsControllerChordHeld(
                    true, true, true));

            Assert.AreEqual(
                KeyCode.JoystickButton8,
                PortableRuntimeV2SteadyStateIsolationInputPolicy.ControllerLeftStickKey);

            bool previousHeld = false;
            int transitions = 0;
            bool[] samples = { true, true, true, false, false, true };
            foreach (bool chordHeld in samples)
            {
                if (PortableRuntimeV2SteadyStateIsolationInputPolicy.IsNewControllerChord(
                        chordHeld, previousHeld))
                    ++transitions;
                previousHeld = chordHeld;
            }

            Assert.AreEqual(2, transitions);
        }

        [Test]
        public void IsolationModesAreSingleAndCycleBackToNormal()
        {
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline));
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.TerrainVisualOff));
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.TerrainNatureVisualOff));
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.CombinedModelsVisualOff));
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo));
            Assert.AreEqual(
                PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextMode(
                    PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600));
            Assert.AreEqual(
                "Terrain Solid Albedo",
                PortableRuntimeV2SteadyStateIsolationPolicy.GetModeName(
                    PortableRuntimeV2SteadyStateIsolationMode.TerrainSolidAlbedo));
            Assert.AreEqual(
                "Distance Culling 650/600",
                PortableRuntimeV2SteadyStateIsolationPolicy.GetModeName(
                    PortableRuntimeV2SteadyStateIsolationMode.DistanceCulling650600));
        }

        [Test]
        public void QualifiedControllerCyclesCityLightingNormalV2OnlyOffAndBack()
        {
            Assert.AreEqual(
                PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextCityLightingMode(
                    PortableRuntimeV2ExteriorStreetLightMode.BASELINE));
            Assert.AreEqual(
                PortableRuntimeV2ExteriorStreetLightMode.OFF,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextCityLightingMode(
                    PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY));
            Assert.AreEqual(
                PortableRuntimeV2ExteriorStreetLightMode.BASELINE,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextCityLightingMode(
                    PortableRuntimeV2ExteriorStreetLightMode.OFF));
            Assert.AreEqual(
                PortableRuntimeV2ExteriorStreetLightMode.BASELINE,
                PortableRuntimeV2SteadyStateIsolationPolicy.NextCityLightingMode(
                    PortableRuntimeV2ExteriorStreetLightMode.DISTANT));
        }

        [Test]
        public void TerrainVisualStateRestoresExactFlagWithoutTouchingColliderOrData()
        {
            GameObject gameObject = new GameObject("SteadyStateIsolationTerrain");
            TerrainData data = new TerrainData();
            Terrain terrain = gameObject.AddComponent<Terrain>();
            TerrainCollider collider = gameObject.AddComponent<TerrainCollider>();
            terrain.terrainData = data;
            collider.terrainData = data;
            collider.enabled = false;
            Vector3 position = gameObject.transform.position;
            Quaternion rotation = gameObject.transform.rotation;
            Vector3 scale = gameObject.transform.localScale;
            bool originalDrawHeightmap = terrain.drawHeightmap;

            try
            {
                PortableRuntimeV2SteadyStateTerrainVisualState state =
                    new PortableRuntimeV2SteadyStateTerrainVisualState(terrain);
                Assert.IsTrue(state.ApplyOff());
                Assert.IsFalse(terrain.drawHeightmap);
                Assert.IsFalse(collider.enabled);
                Assert.AreSame(data, terrain.terrainData);
                Assert.AreSame(data, collider.terrainData);
                Assert.AreEqual(position, gameObject.transform.position);
                Assert.AreEqual(rotation, gameObject.transform.rotation);
                Assert.AreEqual(scale, gameObject.transform.localScale);

                Assert.IsTrue(state.Restore());
                Assert.AreEqual(originalDrawHeightmap, terrain.drawHeightmap);
                Assert.IsFalse(collider.enabled);
                Assert.AreSame(data, terrain.terrainData);
                Assert.AreSame(data, collider.terrainData);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void TerrainSolidAlbedoStatePreservesAuthorityAndRestoresExactMaterial()
        {
            GameObject gameObject = new GameObject("SteadyStateSolidAlbedoTerrain");
            GameObject neighbourObject = new GameObject("SteadyStateSolidAlbedoNeighbour");
            TerrainData data = new TerrainData();
            Terrain terrain = gameObject.AddComponent<Terrain>();
            TerrainCollider collider = gameObject.AddComponent<TerrainCollider>();
            Terrain neighbour = neighbourObject.AddComponent<Terrain>();
            Material original = CreateFixtureMaterial("SteadyStateOriginalTerrainMaterial");
            Material diagnostic = CreateFixtureMaterial("SteadyStateDiagnosticTerrainMaterial");
            Vector3 position = new Vector3(11f, 2f, -7f);
            Quaternion rotation = Quaternion.Euler(0f, 17f, 0f);
            Vector3 scale = new Vector3(1f, 2f, 1f);

            try
            {
                gameObject.transform.position = position;
                gameObject.transform.rotation = rotation;
                gameObject.transform.localScale = scale;
                terrain.terrainData = data;
                collider.terrainData = data;
                collider.enabled = false;
                terrain.drawHeightmap = true;
                terrain.SetNeighbors(neighbour, null, null, null);
                terrain.materialTemplate = original;

                PortableRuntimeV2SteadyStateTerrainMaterialState state =
                    new PortableRuntimeV2SteadyStateTerrainMaterialState(
                        terrain,
                        diagnostic);

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Assert.IsTrue(state.Apply());
                    Assert.AreSame(diagnostic, terrain.materialTemplate);
                    Assert.AreSame(data, terrain.terrainData);
                    Assert.AreSame(data, collider.terrainData);
                    Assert.IsFalse(collider.enabled);
                    Assert.IsTrue(terrain.drawHeightmap);
                    Assert.AreSame(neighbour, terrain.leftNeighbor);
                    Assert.AreEqual(position, gameObject.transform.position);
                    Assert.AreEqual(rotation, gameObject.transform.rotation);
                    Assert.AreEqual(scale, gameObject.transform.localScale);
                    Assert.IsTrue(state.Restore());
                    Assert.AreSame(original, terrain.materialTemplate);
                }
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(neighbourObject);
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(original);
                Object.DestroyImmediate(diagnostic);
            }
        }

        [Test]
        public void TerrainSolidAlbedoExternalMaterialTakeoverFailsClosed()
        {
            GameObject gameObject = new GameObject("SteadyStateSolidAlbedoTakeover");
            Terrain terrain = gameObject.AddComponent<Terrain>();
            Material original = CreateFixtureMaterial("SteadyStateTakeoverOriginal");
            Material diagnostic = CreateFixtureMaterial("SteadyStateTakeoverDiagnostic");
            Material external = CreateFixtureMaterial("SteadyStateTakeoverExternal");

            try
            {
                terrain.materialTemplate = original;
                PortableRuntimeV2SteadyStateTerrainMaterialState state =
                    new PortableRuntimeV2SteadyStateTerrainMaterialState(
                        terrain,
                        diagnostic);
                Assert.IsTrue(state.Apply());
                terrain.materialTemplate = external;

                Assert.IsFalse(state.Restore());
                Assert.IsTrue(state.ExternalAuthorityDetected);
                Assert.AreSame(external, terrain.materialTemplate);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(original);
                Object.DestroyImmediate(diagnostic);
                Object.DestroyImmediate(external);
            }
        }

        [Test]
        public void TerrainSolidAlbedoRejectsPreexistingMaterialTakeoverBeforeApply()
        {
            GameObject gameObject = new GameObject("SteadyStateSolidAlbedoPreApplyTakeover");
            Terrain terrain = gameObject.AddComponent<Terrain>();
            Material original = CreateFixtureMaterial("SteadyStatePreApplyOriginal");
            Material diagnostic = CreateFixtureMaterial("SteadyStatePreApplyDiagnostic");
            Material external = CreateFixtureMaterial("SteadyStatePreApplyExternal");

            try
            {
                terrain.materialTemplate = original;
                PortableRuntimeV2SteadyStateTerrainMaterialState state =
                    new PortableRuntimeV2SteadyStateTerrainMaterialState(
                        terrain,
                        diagnostic);
                terrain.materialTemplate = external;

                Assert.IsFalse(state.Apply());
                Assert.IsTrue(state.Restore());
                Assert.AreSame(external, terrain.materialTemplate);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(original);
                Object.DestroyImmediate(diagnostic);
                Object.DestroyImmediate(external);
            }
        }

        [Test]
        public void TerrainSolidAlbedoTargetsOnlyMappedActiveExteriorTerrain()
        {
            GameObject worldObject = new GameObject("SteadyStateSolidAlbedoWorld");
            GameObject mappedObject = new GameObject("SteadyStateMappedExteriorTerrain");
            GameObject detachedObject = new GameObject("SteadyStateDetachedTerrain");
            StreamingWorld world = worldObject.AddComponent<StreamingWorld>();
            DaggerfallTerrain mapped = mappedObject.AddComponent<DaggerfallTerrain>();
            DaggerfallTerrain detached = detachedObject.AddComponent<DaggerfallTerrain>();
            int mapPixelX = TerrainHelper.defaultMapPixelX;
            int mapPixelY = TerrainHelper.defaultMapPixelY;
            mapped.MapPixelX = mapPixelX;
            mapped.MapPixelY = mapPixelY;
            detached.MapPixelX = mapPixelX;
            detached.MapPixelY = mapPixelY;

            try
            {
                FieldInfo terrainArrayField = typeof(StreamingWorld).GetField(
                    "terrainArray",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo terrainIndexField = typeof(StreamingWorld).GetField(
                    "terrainIndexDict",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(terrainArrayField);
                Assert.IsNotNull(terrainIndexField);

                StreamingWorld.TerrainDesc[] terrainArray =
                    (StreamingWorld.TerrainDesc[])terrainArrayField.GetValue(world);
                terrainArray[0] = new StreamingWorld.TerrainDesc
                {
                    active = true,
                    terrainObject = mappedObject,
                    mapPixelX = mapPixelX,
                    mapPixelY = mapPixelY,
                };
                terrainArrayField.SetValue(world, terrainArray);

                var terrainIndex =
                    (System.Collections.Generic.Dictionary<int, int>)terrainIndexField.GetValue(world);
                terrainIndex[TerrainHelper.MakeTerrainKey(mapPixelX, mapPixelY)] = 0;

                var results = new System.Collections.Generic.List<Terrain>();
                PortableRuntimeV2SteadyStateTerrainTargetDiscovery
                    .CollectActiveExteriorTerrains(world, results);

                Assert.AreEqual(1, results.Count);
                Assert.AreSame(mapped.GetComponent<Terrain>(), results[0]);
                Assert.AreNotSame(detached.GetComponent<Terrain>(), results[0]);
            }
            finally
            {
                Object.DestroyImmediate(worldObject);
                Object.DestroyImmediate(mappedObject);
                Object.DestroyImmediate(detachedObject);
            }
        }

        [Test]
        public void TerrainSolidAlbedoDiagnosticShaderResolvesWithoutTerrainSampling()
        {
            Shader shader = Shader.Find(
                PortableRuntimeV2SteadyStateTerrainSolidAlbedo.ShaderName);
            Assert.IsNotNull(shader);

            Material material =
                PortableRuntimeV2SteadyStateTerrainSolidAlbedo.CreateMaterial(
                    out string error);
            try
            {
                Assert.IsNotNull(material, error);
                Assert.IsTrue(material.HasProperty("_Color"));
                Assert.IsTrue(material.HasProperty("_Control"));
                Assert.IsTrue(material.HasProperty("_SplatTex0"));
            }
            finally
            {
                if (material != null)
                    Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void PreDisabledTerrainIsNeverClaimedOrEnabled()
        {
            GameObject gameObject = new GameObject("SteadyStateIsolationPreDisabledTerrain");
            Terrain terrain = gameObject.AddComponent<Terrain>();
            terrain.drawHeightmap = false;

            try
            {
                PortableRuntimeV2SteadyStateTerrainVisualState state =
                    new PortableRuntimeV2SteadyStateTerrainVisualState(terrain);
                Assert.IsTrue(state.ApplyOff());
                Assert.IsFalse(state.OwnsSuppression);
                Assert.IsFalse(state.Restore() && terrain.drawHeightmap);
                Assert.IsFalse(terrain.drawHeightmap);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void RendererStateRestoresExactEnabledValue()
        {
            GameObject gameObject = new GameObject("SteadyStateIsolationRenderer");
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            MeshCollider collider = gameObject.AddComponent<MeshCollider>();
            Mesh mesh = new Mesh();
            renderer.enabled = true;
            collider.enabled = true;
            collider.sharedMesh = mesh;
            Vector3 position = gameObject.transform.position;
            Mesh originalMesh = collider.sharedMesh;

            try
            {
                PortableRuntimeV2SteadyStateRendererVisualState state =
                    new PortableRuntimeV2SteadyStateRendererVisualState(renderer);
                Assert.IsTrue(state.ApplyOff());
                Assert.IsFalse(renderer.enabled);
                Assert.IsTrue(collider.enabled);
                Assert.AreSame(originalMesh, collider.sharedMesh);

                Assert.IsTrue(state.Restore());
                Assert.IsTrue(renderer.enabled);
                Assert.IsTrue(collider.enabled);
                Assert.AreSame(originalMesh, collider.sharedMesh);
                Assert.AreEqual(position, gameObject.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void PreDisabledRendererIsNeverEnabledByRestore()
        {
            GameObject gameObject = new GameObject("SteadyStateIsolationPreDisabledRenderer");
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.enabled = false;

            try
            {
                PortableRuntimeV2SteadyStateRendererVisualState state =
                    new PortableRuntimeV2SteadyStateRendererVisualState(renderer);
                Assert.IsTrue(state.ApplyOff());
                Assert.IsFalse(state.OwnsSuppression);
                Assert.IsTrue(state.Restore());
                Assert.IsFalse(renderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void CombinedModelsControlIsRendererOnlyAndAuthorityTakeoverFailsClosed()
        {
            GameObject gameObject = new GameObject("CombinedModels");
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            MeshFilter filter = gameObject.AddComponent<MeshFilter>();
            MeshCollider collider = gameObject.AddComponent<MeshCollider>();
            Mesh mesh = new Mesh();
            filter.sharedMesh = mesh;
            collider.sharedMesh = mesh;
            collider.enabled = true;

            int authorityOwner = 0;
            try
            {
                PortableRuntimeV2SteadyStateRendererVisualState state =
                    new PortableRuntimeV2SteadyStateRendererVisualState(
                        renderer,
                        delegate
                        {
                            return PortableRuntimeV2ExteriorRendererAuthorityRegistry.GetAuthorityKind(renderer) ==
                                PortableRuntimeV2ExteriorRendererAuthorityKind.None;
                        });
                Assert.IsTrue(state.ApplyOff());
                Assert.IsFalse(renderer.enabled);
                Assert.IsTrue(collider.enabled);
                Assert.AreSame(mesh, filter.sharedMesh);
                Assert.AreSame(mesh, collider.sharedMesh);

                authorityOwner = PortableRuntimeV2ExteriorRendererAuthorityRegistry.CreateOwnerId();
                Assert.IsTrue(
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.TryClaimVisualAuthority(
                        renderer,
                        authorityOwner,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2));

                Assert.IsTrue(state.Restore());
                Assert.IsFalse(renderer.enabled);
                Assert.IsTrue(collider.enabled);
                Assert.AreSame(mesh, filter.sharedMesh);
            }
            finally
            {
                if (authorityOwner > 0)
                {
                    PortableRuntimeV2ExteriorRendererAuthorityRegistry.ReleaseVisualAuthority(
                        renderer,
                        authorityOwner,
                        PortableRuntimeV2ExteriorRendererAuthorityKind.FullV2);
                }
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ControllerSurfaceUsesExistingDistanceProfileValues()
        {
            Assert.AreEqual(
                650f,
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationCullDistance);
            Assert.AreEqual(
                600f,
                PortableRuntimeV2ExteriorCombinedModelsDistanceCullingProfile.QualificationRestoreDistance);
            Assert.AreEqual(
                "Normal Baseline",
                PortableRuntimeV2SteadyStateIsolationPolicy.GetModeName(
                PortableRuntimeV2SteadyStateIsolationMode.NormalBaseline));
        }

        private static Material CreateFixtureMaterial(string name)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Standard");
            Assert.IsNotNull(shader, "The editor test fixture needs a stock shader.");
            return new Material(shader) { name = name };
        }
    }
}
#endif
