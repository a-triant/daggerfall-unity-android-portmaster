#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using DaggerfallWorkshop.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2RK3326WeatherParticlePartitionContractTests
    {
        [Test]
        public void SnowAutomaticallyUsesTheRK3326ProfileWithoutAUserSelector()
        {
            string weather = ReadSource("Assets/Scripts/Game/PlayerWeather.cs");
            string manager = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2OptimizationManager.cs");

            MethodInfo policy = typeof(PlayerWeather).GetMethod(
                "ShouldUseOptimizedSnow", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(policy);
            Assert.IsTrue((bool)policy.Invoke(null, new object[] { true }));
            Assert.IsFalse((bool)policy.Invoke(null, new object[] { false }));

            StringAssert.Contains("ShouldUseOptimizedSnow(PortableRuntimeV2RK3326Profile.IsActive)", weather);
            StringAssert.DoesNotContain("SnowPartitionEnabledForDiagnostics", weather);
            StringAssert.DoesNotContain("Snow mode:", manager);
            StringAssert.DoesNotContain("ToggleSnowPartitionDiagnosticMode", manager);
            StringAssert.DoesNotContain("Original Snow", manager);
            StringAssert.DoesNotContain("Optimized Snow", manager);
        }

        [Test]
        public void StockSnowPrefabHasTheValidatedHighQualityCollisionAndSplashSetup()
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Player/PlayerAdvanced.prefab");
            Assert.IsNotNull(playerPrefab);
            PlayerWeather weather = playerPrefab.GetComponentInChildren<PlayerWeather>(true);
            Assert.IsNotNull(weather);
            Assert.IsNotNull(weather.SnowParticles);

            ParticleSystem main = weather.SnowParticles.GetComponent<ParticleSystem>();
            ParticleSystemRenderer renderer = weather.SnowParticles.GetComponent<ParticleSystemRenderer>();
            Assert.IsNotNull(main);
            Assert.IsNotNull(renderer);
            Assert.IsTrue(renderer.enabled);
            Assert.IsTrue(main.emission.enabled);
            Assert.AreEqual(ParticleSystemSimulationSpace.World, main.main.simulationSpace);
            Assert.AreEqual(ParticleSystemScalingMode.Shape, main.main.scalingMode);
            Assert.AreEqual(ParticleSystemShapeType.Box, main.shape.shapeType);
            Assert.That(main.shape.scale.x, Is.EqualTo(150f).Within(0.01f));
            Assert.That(main.shape.scale.z, Is.EqualTo(150f).Within(0.01f));
            Assert.IsTrue(main.collision.enabled);
            Assert.AreEqual(ParticleSystemCollisionType.World, main.collision.type);
            Assert.AreEqual(ParticleSystemCollisionQuality.High, main.collision.quality);
            Assert.AreEqual(1, main.subEmitters.subEmittersCount);
            Assert.AreEqual(ParticleSystemSubEmitterType.Collision, main.subEmitters.GetSubEmitterType(0));
            Assert.IsNotNull(main.subEmitters.GetSubEmitterSystem(0));
            Assert.AreEqual(2, weather.SnowParticles.GetComponentsInChildren<ParticleSystem>(true).Length);
        }

        [Test]
        public void PlayerWeatherTransitionsKeepRainSnowAndInteriorEffectsExclusive()
        {
            GameObject controllerObject = null;
            try
            {
                controllerObject = new GameObject("RK3326 Weather Transition Contract");
                controllerObject.SetActive(false);
                PlayerWeather weather = controllerObject.AddComponent<PlayerWeather>();
                foreach (MonoBehaviour behaviour in controllerObject.GetComponents<MonoBehaviour>())
                    behaviour.enabled = false;

                GameObject rain = new GameObject("Rain Particles");
                rain.transform.SetParent(controllerObject.transform, false);
                GameObject snow = new GameObject("Snow Particles");
                snow.transform.SetParent(controllerObject.transform, false);
                weather.RainParticles = rain;
                weather.SnowParticles = snow;

                FieldInfo insideField = typeof(PlayerWeather).GetField(
                    "isInside", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo setWeather = typeof(PlayerWeather).GetMethod(
                    "SetWeather", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(insideField);
                Assert.IsNotNull(setWeather);
                controllerObject.SetActive(true);

                insideField.SetValue(weather, false);
                weather.WeatherType = DaggerfallWorkshop.Game.Weather.WeatherType.Snow;
                setWeather.Invoke(weather, null);
                Assert.IsTrue(snow.activeSelf);
                Assert.IsFalse(rain.activeSelf);

                weather.WeatherType = DaggerfallWorkshop.Game.Weather.WeatherType.Rain;
                setWeather.Invoke(weather, null);
                Assert.IsTrue(rain.activeSelf);
                Assert.IsFalse(snow.activeSelf);

                weather.WeatherType = DaggerfallWorkshop.Game.Weather.WeatherType.Thunder;
                setWeather.Invoke(weather, null);
                Assert.IsTrue(rain.activeSelf);
                Assert.IsFalse(snow.activeSelf);

                weather.WeatherType = DaggerfallWorkshop.Game.Weather.WeatherType.Sunny;
                setWeather.Invoke(weather, null);
                Assert.IsFalse(rain.activeSelf);
                Assert.IsFalse(snow.activeSelf);

                insideField.SetValue(weather, true);
                weather.WeatherType = DaggerfallWorkshop.Game.Weather.WeatherType.Snow;
                setWeather.Invoke(weather, null);
                Assert.IsFalse(rain.activeSelf);
                Assert.IsFalse(snow.activeSelf);

                insideField.SetValue(weather, false);
                setWeather.Invoke(weather, null);
                Assert.IsTrue(snow.activeSelf);
                Assert.IsFalse(rain.activeSelf);
            }
            finally
            {
                if (controllerObject != null)
                    UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void PartitionKeepsFourCellsBoundedAndRestoresTheStockEmitterOnFallback()
        {
            string partition = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/RK3326WeatherParticlePartition.cs");
            string weather = ReadSource("Assets/Scripts/Game/PlayerWeather.cs");

            StringAssert.Contains("const int Grid = 2;", partition);
            StringAssert.Contains("const int CellCount = Grid * Grid;", partition);
            StringAssert.Contains("area.x / Grid", partition);
            StringAssert.Contains("area.z / Grid", partition);
            StringAssert.Contains("rateOverTimeMultiplier / CellCount", partition);
            StringAssert.Contains("budget / CellCount", partition);
            StringAssert.Contains("ParticleSystemCullingMode.AlwaysSimulate", partition);
            StringAssert.Contains("main.collision.quality != ParticleSystemCollisionQuality.High", partition);
            StringAssert.Contains("main.collision.type != ParticleSystemCollisionType.World", partition);
            StringAssert.Contains("sourceEmission.enabled = false;", partition);
            StringAssert.Contains("renderer.enabled = false;", partition);
            StringAssert.Contains("holder.SetActive(false);", partition);
            StringAssert.Contains("emission.enabled = originalEmission;", partition);
            StringAssert.Contains("sourceRenderer.enabled = originalRenderer;", partition);
            StringAssert.Contains("ShouldUseOptimizedSnow(PortableRuntimeV2RK3326Profile.IsActive)", weather);
            StringAssert.Contains("partition = RK3326WeatherParticlePartition.TryCreate(root);", weather);
            StringAssert.Contains("partition.Dispose();", weather);
            StringAssert.Contains("attempted = false;", weather);
            StringAssert.Contains("templateHost.SetActive(false);", partition);
            Assert.Less(partition.IndexOf("sourceEmission.enabled = false;", StringComparison.Ordinal),
                partition.IndexOf("partition.holder.SetActive(true);", StringComparison.Ordinal),
                "The source emitter must stop before optimized cells become active.");
            StringAssert.Contains("DestroyOwnedObject(holder);", partition);
        }

        [Test]
        public void CompactBuildRetainsStockAndDeviceCacheModesWithoutPCOrSnowSelectors()
        {
            string builder = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            string manager = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2OptimizationManager.cs");
            string selector = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsArraySourceSelector.cs");

            StringAssert.Contains("PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE", builder);
            StringAssert.Contains("PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC", builder);
            StringAssert.Contains("PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC", builder);
            StringAssert.Contains("STOCK and DEVICE_CACHE", manager);
            StringAssert.Contains("IsPcCookedSourceAvailable", selector);
            StringAssert.Contains("ChangeDiagnosticArraySource", manager);
            StringAssert.DoesNotContain("Snow mode:", manager);
            StringAssert.DoesNotContain("ToggleSnowPartitionDiagnosticMode", manager);
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
