#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2ExteriorTierQueueLifecycleBehaviorTests
    {
        private const string TestObjectName = "__FARRegistrationQueueLifecycleTest";

        private GameObject combinedModelsObject;
        private GameObject createdDaggerfallUnityObject;
        private Mesh sourceMesh;
        private Texture2D sourceTexture;
        private Material initialMaterial;
        private Material latestMaterial;
        private readonly List<Material> createdMaterials = new List<Material>();
        private SettingsManager settings;
        private FieldInfo climateResolverField;
        private object previousClimateResolver;
        private FieldInfo nextQualityRefreshTimeField;
        private float previousNextQualityRefreshTime;
        private bool previousRk3326ApplyInEditor;
        private bool previousRk3326ProfileEnabled;
        private bool previousExteriorDistanceTiersEnabled;
        private bool previousUniversalRmbRuntimeEnabled;
        private bool previousUniversalRmbApplyInEditor;
        private bool settingsCaptured;
        private bool nextQualityRefreshTimeCaptured;
        private bool climateResolverCaptured;

        [UnitySetUp]
        public IEnumerator EnterPlayModeForLifecycleTest()
        {
            if (!Application.isPlaying)
                yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator RestoreLifecycleTestState()
        {
            if (combinedModelsObject != null)
            {
                combinedModelsObject.SetActive(false);
                UnityEngine.Object.DestroyImmediate(combinedModelsObject);
                combinedModelsObject = null;
            }

            if (settingsCaptured && settings != null)
            {
                settings.RK3326ApplyInEditor = previousRk3326ApplyInEditor;
                settings.RK3326ProfileEnabled = previousRk3326ProfileEnabled;
                settings.RK3326ExteriorDistanceTiersEnabled = previousExteriorDistanceTiersEnabled;
                settings.UniversalRmbRuntimeEnabled = previousUniversalRmbRuntimeEnabled;
                settings.UniversalRmbApplyInEditor = previousUniversalRmbApplyInEditor;
            }

            if (Application.isPlaying)
            {
                SetNextQualityRefreshTime(Time.unscaledTime + 30f);
                PortableRuntimeV2RK3326Profile.Tick(Time.unscaledTime);
            }

            if (nextQualityRefreshTimeCaptured)
                nextQualityRefreshTimeField.SetValue(null, previousNextQualityRefreshTime);
            if (climateResolverCaptured)
                climateResolverField.SetValue(null, previousClimateResolver);

            if (createdDaggerfallUnityObject != null)
            {
                UnityEngine.Object.DestroyImmediate(createdDaggerfallUnityObject);
                createdDaggerfallUnityObject = null;
            }

            if (Application.isPlaying)
                yield return null;
            if (Application.isPlaying)
                yield return new ExitPlayMode();

            if (sourceMesh != null)
                UnityEngine.Object.DestroyImmediate(sourceMesh);
            if (sourceTexture != null)
                UnityEngine.Object.DestroyImmediate(sourceTexture);
            for (int i = 0; i < createdMaterials.Count; i++)
            {
                if (createdMaterials[i] != null)
                    UnityEngine.Object.DestroyImmediate(createdMaterials[i]);
            }
            createdMaterials.Clear();
            initialMaterial = null;
            latestMaterial = null;

            settings = null;
            settingsCaptured = false;
            nextQualityRefreshTimeCaptured = false;
            climateResolverCaptured = false;
        }

        [UnityTest]
        public IEnumerator RepeatedEndOfFrameClimateCallbacksDoNotStarveProductionTierQueue()
        {
            Assert.IsTrue(Application.isPlaying);
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled,
                "The FAR queue test must keep Universal RMB Hybrid opted out.");

            settings = DaggerfallUnity.Settings;
            previousRk3326ApplyInEditor = settings.RK3326ApplyInEditor;
            previousRk3326ProfileEnabled = settings.RK3326ProfileEnabled;
            previousExteriorDistanceTiersEnabled = settings.RK3326ExteriorDistanceTiersEnabled;
            previousUniversalRmbRuntimeEnabled = settings.UniversalRmbRuntimeEnabled;
            previousUniversalRmbApplyInEditor = settings.UniversalRmbApplyInEditor;
            settingsCaptured = true;

            settings.RK3326ApplyInEditor = false;
            settings.RK3326ProfileEnabled = false;
            settings.RK3326ExteriorDistanceTiersEnabled = false;
            settings.UniversalRmbRuntimeEnabled = false;
            settings.UniversalRmbApplyInEditor = false;
            SetNextQualityRefreshTime(Time.unscaledTime + 30f);
            PortableRuntimeV2RK3326Profile.Tick(Time.unscaledTime);

            DaggerfallUnity existingDaggerfallUnity =
                UnityEngine.Object.FindObjectOfType<DaggerfallUnity>();
            DaggerfallUnity daggerfallUnity = DaggerfallUnity.Instance;
            if (existingDaggerfallUnity == null)
            {
                createdDaggerfallUnityObject = daggerfallUnity.gameObject;
                createdDaggerfallUnityObject.name = TestObjectName + " DaggerfallUnity";
            }
            yield return null;
            Assert.IsTrue(daggerfallUnity.IsReady,
                "DaggerfallUnity must complete normal startup before the production target gate runs.");
            Assert.IsNotNull(daggerfallUnity.MaterialReader);

            settings.RK3326ApplyInEditor = true;
            settings.RK3326ProfileEnabled = true;
            settings.RK3326ExteriorDistanceTiersEnabled = true;
            SetNextQualityRefreshTime(Time.unscaledTime + 30f);

            Shader shader = Shader.Find(PortableRuntimeV2RK3326Profile.StaticShaderName);
            Assert.IsNotNull(shader, "The production FAR stock shader must be available to this test.");
            sourceTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            sourceTexture.SetPixel(0, 0, Color.white);
            sourceTexture.Apply(false, false);
            initialMaterial = CreateStockMaterial(shader);

            climateResolverField = typeof(DaggerfallMesh).GetField(
                "EditorClimateMaterialResolverForTests",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(climateResolverField);
            previousClimateResolver = climateResolverField.GetValue(null);
            climateResolverCaptured = true;
            climateResolverField.SetValue(null,
                new Func<int, int, ClimateBases, ClimateSeason, WindowStyle, Material>(
                    (slot, textureKey, climate, season, windowStyle) => latestMaterial));

            combinedModelsObject = new GameObject("CombinedModels");
            MeshFilter filter = combinedModelsObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = combinedModelsObject.AddComponent<MeshRenderer>();
            MeshCollider collider = combinedModelsObject.AddComponent<MeshCollider>();
            DaggerfallMesh daggerfallMesh = combinedModelsObject.AddComponent<DaggerfallMesh>();
            sourceMesh = CreateTriangleMesh();
            filter.sharedMesh = sourceMesh;
            renderer.sharedMaterial = initialMaterial;
            collider.sharedMesh = sourceMesh;
            daggerfallMesh.SetDefaultTextures(new[] { 0 });

            PortableRuntimeV2StockCombinedModelsTierTarget target =
                combinedModelsObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();

            // The target coroutine resumes after DaggerfallUnity.Update has
            // already drained the profile queue. Model StreamingWorld's
            // WaitForEndOfFrame climate refresh before that next Update.
            yield return new WaitForEndOfFrame();
            bool tracked;
            bool managerRegistered;
            bool queued;
            ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
            Assert.IsTrue(tracked);
            Assert.IsFalse(managerRegistered);
            Assert.IsTrue(queued, "The target must reach production queue admission before refresh.");

            int managerAttemptsDuringRefreshes = 0;
            for (int callback = 0; callback < 4; callback++)
            {
                if (callback > 0)
                    yield return new WaitForEndOfFrame();

                ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
                Assert.IsTrue(tracked);
                bool managerOwnedBeforeCallback = managerRegistered;
                if (!managerRegistered)
                    Assert.IsTrue(queued,
                        "An unregistered live target must be queued before the next end-of-frame refresh.");

                Material nextMaterial = CreateStockMaterial(shader);
                latestMaterial = nextMaterial;
                daggerfallMesh.SetClimate(
                    ClimateBases.Temperate,
                    ClimateSeason.Summer,
                    WindowStyle.Day);
                Assert.AreSame(nextMaterial, renderer.sharedMaterial,
                    "SetClimate must publish the current material before the next profile Update.");
                Assert.AreSame(sourceMesh, collider.sharedMesh,
                    "Material suspension must preserve stock collision geometry.");

                ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
                Assert.IsTrue(tracked);
                if (!managerOwnedBeforeCallback)
                    Assert.IsTrue(queued,
                        "A materials-before callback must not discard an admitted live registration.");
                else
                    Assert.IsFalse(managerRegistered,
                        "A manager-owned target must be synchronously unregistered before its materials change.");
                managerAttemptsDuringRefreshes = Math.Max(
                    managerAttemptsDuringRefreshes,
                    GetManagerAttemptCount(target));
            }

            Assert.Greater(managerAttemptsDuringRefreshes, 0,
                "Repeated cross-frame climate callbacks must allow the production manager to attempt registration.");

            bool eventuallyRegistered = false;
            for (int frame = 0; frame < 4 && !eventuallyRegistered; frame++)
            {
                yield return null;
                ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
                eventuallyRegistered = managerRegistered;
            }

            Assert.IsTrue(eventuallyRegistered,
                "The target must remain manager-owned after the streamed material callbacks settle. " +
                "Last FAR rejection: " + target.LastFarFailure.Primary);
            Assert.AreSame(latestMaterial, renderer.sharedMaterial,
                "The accepted target must still reference the latest stock climate material.");
            Material[] capturedStockMaterials = GetCapturedStockMaterials(target);
            Assert.IsNotNull(capturedStockMaterials);
            Assert.AreEqual(1, capturedStockMaterials.Length);
            Assert.AreSame(latestMaterial, capturedStockMaterials[0],
                "Queue drain must capture the material installed by the last completed callback.");
            Assert.AreSame(sourceMesh, collider.sharedMesh,
                "Tier ownership must not change the stock collider mesh.");

            target.enabled = false;
            ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
            Assert.IsFalse(tracked,
                "Disabling a target must still remove its lifecycle tracking.");
            Assert.IsFalse(managerRegistered);
            Assert.IsFalse(queued,
                "The queue-preservation path must not retain a disabled target.");
            Assert.IsTrue(renderer.enabled,
                "Disabling the tier target must restore the stock renderer.");
            Assert.AreSame(sourceMesh, collider.sharedMesh,
                "Disabling the tier target must preserve the stock collider mesh.");

            target.enabled = true;
            bool reenabledAndRegistered = false;
            for (int frame = 0; frame < 4 && !reenabledAndRegistered; frame++)
            {
                yield return null;
                ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
                reenabledAndRegistered = tracked && managerRegistered && !queued;
            }

            Assert.IsTrue(reenabledAndRegistered,
                "Re-enabling a streamed target must reacquire FAR ownership.");
            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far),
                "The registered production target must accept its FAR representation request.");
            bool farSourceSuppressed = false;
            for (int frame = 0; frame < 16 && !farSourceSuppressed; frame++)
            {
                yield return null;
                farSourceSuppressed = !renderer.enabled;
            }

            Assert.IsTrue(farSourceSuppressed,
                "A valid FAR proxy must suppress its source renderer before streamed-root retirement. " +
                "Last FAR failure: " + target.LastFarFailure.Primary);
            Assert.AreSame(sourceMesh, collider.sharedMesh,
                "Re-enabled tier ownership must preserve the stock collider mesh.");

            // StreamingWorld retires location roots by deactivating them before
            // deferred destruction. Exercise that actual Unity lifecycle edge.
            combinedModelsObject.SetActive(false);
            ReadProfileRegistrationState(target, out tracked, out managerRegistered, out queued);
            Assert.IsFalse(target.isActiveAndEnabled,
                "The streamed RMB root must be inactive during the unload check.");
            Assert.IsFalse(tracked,
                "Unloading a streamed RMB root must remove tier lifecycle tracking.");
            Assert.IsFalse(managerRegistered,
                "Unloading a streamed RMB root must release manager ownership.");
            Assert.IsFalse(queued,
                "Unloading a streamed RMB root must remove any pending registration.");
            Assert.IsTrue(renderer.enabled,
                "Unloading a streamed FAR target must restore the source renderer before retirement.");
            Assert.AreSame(sourceMesh, collider.sharedMesh,
                "Unloading a streamed FAR target must preserve the stock collider mesh.");
        }

        private void SetNextQualityRefreshTime(float value)
        {
            if (nextQualityRefreshTimeField == null)
            {
                nextQualityRefreshTimeField = typeof(PortableRuntimeV2RK3326Profile).GetField(
                    "nextQualityRefreshTime",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(nextQualityRefreshTimeField);
                previousNextQualityRefreshTime =
                    (float)nextQualityRefreshTimeField.GetValue(null);
                nextQualityRefreshTimeCaptured = true;
            }
            nextQualityRefreshTimeField.SetValue(null, value);
        }

        private Material CreateStockMaterial(Shader shader)
        {
            Material material = new Material(shader);
            material.name = "TEXTURE.000 [Index=0]";
            material.mainTexture = sourceTexture;
            createdMaterials.Add(material);
            if (initialMaterial == null)
                initialMaterial = material;
            else if (material != initialMaterial)
                latestMaterial = material;
            return material;
        }

        private Mesh CreateTriangleMesh()
        {
            Mesh mesh = new Mesh { name = TestObjectName + " source mesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void ReadProfileRegistrationState(
            PortableRuntimeV2StockCombinedModelsTierTarget target,
            out bool tracked,
            out bool managerRegistered,
            out bool queued)
        {
            MethodInfo method = typeof(PortableRuntimeV2RK3326Profile).GetMethod(
                "GetExteriorTierRegistrationDiagnosticState",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            object[] arguments = { target, -1, false, false, false };
            method.Invoke(null, arguments);
            tracked = (bool)arguments[2];
            managerRegistered = (bool)arguments[3];
            queued = (bool)arguments[4];
        }

        private static int GetManagerAttemptCount(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            FieldInfo field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                "tierManagerRegistrationAttemptCount",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (int)field.GetValue(target);
        }

        private static Material[] GetCapturedStockMaterials(
            PortableRuntimeV2StockCombinedModelsTierTarget target)
        {
            FieldInfo field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                "originalMaterials",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (Material[])field.GetValue(target);
        }
    }
}
#endif
