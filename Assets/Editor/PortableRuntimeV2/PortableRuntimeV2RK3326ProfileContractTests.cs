#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2RK3326ProfileContractTests
    {
        private static readonly string[] ExpectedShaderAssetPaths =
        {
            "Assets/Shaders/PortableRuntimeV2RK3326Terrain.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326Default.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326ExteriorH1Opaque.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326StageDAtlas.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326SimpleBillboard.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader",
            "Assets/Shaders/PortableRuntimeV2RK3326ExteriorFarProxy.shader",
            "Assets/Resources/PortableRuntimeV2RK3326DungeonWater.shader",
            "Assets/Shaders/PortableRuntimeV2CombinedModelsAtlas.shader",
            "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader",
        };

        [Test]
        public void UniversalRmbPcConfigurationIsExplicitAndPlatformGated()
        {
            string coordinator = ReadSource("Assets/Scripts/DaggerfallUnity.cs");
            string settings = ReadSource("Assets/Scripts/SettingsManager.cs");
            int configurationInit = coordinator.IndexOf(
                "PortableRuntimeV2UniversalRmbRuntimePackage.InitializeRuntimeConfiguration();",
                StringComparison.Ordinal);
            int tierProfileInit = coordinator.IndexOf(
                "PortableRuntimeV2RK3326Profile.Initialize();",
                StringComparison.Ordinal);
            Assert.That(configurationInit, Is.GreaterThanOrEqualTo(0));
            Assert.That(tierProfileInit, Is.GreaterThan(configurationInit));
            StringAssert.Contains(
                "UniversalRmbRuntimeEnabled = GetBool(sectionPortableRuntimeV2UniversalRmb, \"Enabled\");",
                settings);
            StringAssert.Contains(
                "UniversalRmbApplyInEditor = GetBool(sectionPortableRuntimeV2UniversalRmb, \"ApplyInEditor\");",
                settings);

            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsPlayer, false, true, true));
            Assert.IsTrue(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsPlayer, true, true, false));
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsPlayer, true, false, true));
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.Android, true, true, true));
#if UNITY_EDITOR
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsEditor, false, true, true));
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsEditor, true, true, false));
            Assert.IsTrue(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.WindowsEditor, true, false, true));
#endif
        }

        [Test]
        public void FarOnlyAndroidDiagnosticPinsIl2CppAndExcludesNearMidHybridAssets()
        {
            string builder = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            string profile = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            string runtimePackage = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2UniversalRmbRuntimePackage.cs");

            StringAssert.Contains(
                "EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;",
                builder);
            StringAssert.Contains(
                "PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);",
                builder);
            StringAssert.Contains("BuildOptions.CleanBuildCache", builder);
            StringAssert.Contains("VerifyTemporaryAndroidBuildConfiguration(buildLabel);", builder);
            StringAssert.Contains("VerifyFarOnlyDiagnosticBuildReport(", builder);
            StringAssert.Contains("UniversalRmbMid/", builder);
            StringAssert.Contains("StreamingAssets/PortableRuntimeV2/UniversalRmb/", builder);

            StringAssert.Contains(
                "bool targetPlatform = Application.platform == RuntimePlatform.Android;",
                profile);
            StringAssert.Contains(
                "IsActive && DaggerfallUnity.Settings.RK3326ExteriorDistanceTiersEnabled",
                profile);
            Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldEnablePcRuntimeConfiguration(
                RuntimePlatform.Android, true, true, true));
            StringAssert.Contains(
                "if (platform == RuntimePlatform.WindowsEditor)",
                runtimePackage);
        }

        [Test]
        public void DeviceGeneratedDiagnosticExcludesPcPayloadsAndRetainsPreparationMetadata()
        {
            string builder = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");

            StringAssert.Contains("StageDeviceGeneratedPcResources(", builder);
            StringAssert.Contains("VerifyDeviceGeneratedRequiredMetadataResources();", builder);
            StringAssert.Contains("VerifyDeviceGeneratedDiagnosticBuildReport(report, shaderAssetPaths);", builder);
            StringAssert.Contains("VerifyRestoredDeviceGeneratedPcResources(", builder);
            StringAssert.Contains("RestoreStagedDirectoryContents(stagedPath, sourcePath);", builder);
            StringAssert.Contains("private static void RestoreStagedDirectoryContents(", builder);
            StringAssert.Contains("Directory.Move(stagedPath, sourcePath);", builder);
            StringAssert.Contains("stagedDirectoriesRestored=", builder);

            StringAssert.Contains(
                "CombinedModels/CombinedModelsAtlasMetadataCatalog.asset", builder);
            StringAssert.Contains(
                "RdbCombinedModelsArrayManifest.asset", builder);
            StringAssert.Contains(
                "RdbActionModels/Catalog.asset", builder);
            StringAssert.Contains(
                "CombinedModels/GlobalCooked/", builder);
            StringAssert.Contains(
                "RdbCombinedModels/GlobalRdbArrayDataset_v2/Arrays/", builder);
            StringAssert.Contains(
                "RdbActionModels/Array_", builder);
            StringAssert.Contains(
                "UniversalRmbFar/", builder);
            StringAssert.Contains(
                "PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS", builder);
            StringAssert.Contains(
                "PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC", builder);
            StringAssert.Contains(
                "PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC", builder);
        }

        [TestCase(0f, 8f)]
        [TestCase(90f, 12f)]
        [TestCase(180f, 16f)]
        [TestCase(285f, 22f)]
        [TestCase(390f, 28f)]
        [TestCase(600f, 28f)]
        public void TerrainPixelErrorUsesSmoothConfiguredDistanceBands(float distance, float expected)
        {
            float actual = PortableRuntimeV2RK3326Profile.GetTerrainPixelError(
                distance,
                8f,
                16f,
                28f,
                180f,
                390f);

            Assert.AreEqual(expected, actual, 0.001f);
        }

        [Test]
        public void TerrainPixelErrorClampsInputsAndRemainsWithinConfiguredRange()
        {
            float belowMinimum = PortableRuntimeV2RK3326Profile.GetTerrainPixelError(
                0f, -20f, 200f, 0f, 180f, 390f);
            float beyondMaximum = PortableRuntimeV2RK3326Profile.GetTerrainPixelError(
                1000f, -20f, 200f, 0f, 180f, 390f);

            Assert.AreEqual(1f, belowMinimum, 0.001f);
            Assert.AreEqual(1f, beyondMaximum, 0.001f);
        }

        [Test]
        public void RK3326ProfileUsesForwardPassAndRestoresOriginalCameraPath()
        {
            GameObject go = new GameObject("RK3326 camera rendering path contract");
            Camera camera = go.AddComponent<Camera>();
            camera.renderingPath = RenderingPath.DeferredShading;

            try
            {
                PortableRuntimeV2RK3326Profile.ApplyCameraRenderingPathForProfile(
                    camera,
                    true);
                Assert.AreEqual(RenderingPath.Forward, camera.renderingPath);

                PortableRuntimeV2RK3326Profile.ApplyCameraRenderingPathForProfile(
                    camera,
                    false);
                Assert.AreEqual(RenderingPath.DeferredShading, camera.renderingPath);
            }
            finally
            {
                PortableRuntimeV2RK3326Profile.ApplyCameraRenderingPathForProfile(
                    null,
                    false);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ProductionShaderListMatchesSupportedProjectAssets()
        {
            CollectionAssert.AreEqual(
                ExpectedShaderAssetPaths,
                PortableRuntimeV2AtomicAndroidBuild.GetRK3326ProductionShaderAssetPaths());

            string[] expectedShaderNames =
            {
                PortableRuntimeV2RK3326Profile.TerrainShaderName,
                PortableRuntimeV2RK3326Profile.StaticShaderName,
                PortableRuntimeV2RK3326Profile.ExteriorH1ShaderName,
                PortableRuntimeV2RK3326Profile.StageDAtlasShaderName,
                PortableRuntimeV2RK3326Profile.BillboardShaderName,
                PortableRuntimeV2RK3326Profile.BillboardBatchShaderName,
                PortableRuntimeV2StockCombinedModelsTierTarget.FarShaderName,
                PortableRuntimeV2RK3326Profile.DungeonWaterShaderName,
                "Portable Runtime V2/RK3326/CombinedModels Array",
                "Portable Runtime V2/RK3326/RDB Action Array",
            };

            for (int i = 0; i < ExpectedShaderAssetPaths.Length; i++)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ExpectedShaderAssetPaths[i]);
                Assert.IsNotNull(shader, "Missing shader asset: " + ExpectedShaderAssetPaths[i]);
                Assert.IsTrue(shader.isSupported, "Unsupported shader asset: " + ExpectedShaderAssetPaths[i]);
                Assert.AreEqual(expectedShaderNames[i], shader.name);
                CollectionAssert.DoesNotContain(
                    PortableRuntimeV2AtomicAndroidBuild.GetAlwaysIncludedShaderAssetPaths(),
                    ExpectedShaderAssetPaths[i]);
            }

            Assert.AreEqual(
                "Builds/RuntimeV2_RK3326_HybridNature_DistanceTiers_Release_ARM64_20260920_02.apk",
                PortableRuntimeV2AtomicAndroidBuild.RK3326HybridNatureDistanceTiersOutputRelativePath);
        }

        [Test]
        public void ProductionApkOutputIsTimestampedUniqueAndDoesNotReuseTheLegacyPath()
        {
            string first = PortableRuntimeV2AtomicAndroidBuild.GetUniqueRK3326ProductionOutputRelativePath();
            string second = PortableRuntimeV2AtomicAndroidBuild.GetUniqueRK3326ProductionOutputRelativePath();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;

            Assert.AreNotEqual(first, second);
            StringAssert.StartsWith(
                "Builds/RuntimeV2_RK3326_Production_Release_ARM64_",
                first);
            StringAssert.EndsWith(".apk", first);
            Assert.AreNotEqual(
                PortableRuntimeV2AtomicAndroidBuild.RK3326LowEndOutputRelativePath,
                first);
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, first)));
            Assert.IsFalse(File.Exists(Path.Combine(projectRoot, second)));
        }

        [Test]
        public void RkProductionAndDiagnosticShaderListsDoNotContainDuplicates()
        {
            string[] shaders = PortableRuntimeV2AtomicAndroidBuild.GetDevicePauseDiagnosticShaderAssetPaths();
            for (int i = 0; i < shaders.Length; i++)
            {
                for (int j = i + 1; j < shaders.Length; j++)
                    Assert.AreNotEqual(shaders[i], shaders[j], "duplicate shader path " + shaders[i]);
            }

            string builder = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs");
            int productionMethodStart = builder.IndexOf(
                "private static void BuildRK3326LowEndReleasePlayer()",
                StringComparison.Ordinal);
            int followingMethodStart = builder.IndexOf(
                "private static void BuildRK3326HybridNatureDistanceTiersReleasePlayer()",
                productionMethodStart,
                StringComparison.Ordinal);
            Assert.That(productionMethodStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(followingMethodStart, Is.GreaterThan(productionMethodStart));
            string productionMethod = builder.Substring(
                productionMethodStart,
                followingMethodStart - productionMethodStart);
            StringAssert.Contains("GetUniqueRK3326ProductionOutputRelativePath()", productionMethod);
            StringAssert.Contains("new[] { GraphicsDeviceType.OpenGLES3 }", productionMethod);
            StringAssert.Contains("CleanExtraScriptingDefines", productionMethod);
        }

        [Test]
        public void ExteriorTierRegistrationIsBoundedAndGatedByExplicitRuntimeProfiles()
        {
            string profile = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            string rmbLayout = ReadSource("Assets/Scripts/Utility/RMBLayout.cs");
            string defaults = ReadSource("Assets/Resources/defaults.ini.txt");

            StringAssert.Contains("private const int MaximumTrackedExteriorTierTargets = 512;", profile);
            StringAssert.Contains("private const int MaximumExteriorTierRegistrationsPerUpdate = 8;", profile);
            StringAssert.Contains("ProcessExteriorTierRegistrationQueue();", profile);
            StringAssert.Contains("processed < MaximumExteriorTierRegistrationsPerUpdate", profile);
            StringAssert.Contains("exteriorTierRegistrationQueue =", profile);
            StringAssert.Contains("EnqueueExteriorTierTargetAt(index);", profile);
            StringAssert.Contains("visibilityManager.Register(target);", profile);
            StringAssert.DoesNotContain(
                "if (visibilityManager != null && !visibilityManager.Register(target))",
                profile);
            StringAssert.Contains("QueueUnregisteredExteriorTierTargets();", profile);
            StringAssert.Contains("RemoveQueuedExteriorTierTarget(target, index);", profile);
            StringAssert.Contains("PruneDeadTrackedExteriorTierTargets();", profile);
            StringAssert.Contains(
                "return (IsActive && DaggerfallUnity.Settings.RK3326ExteriorDistanceTiersEnabled) ||",
                profile);
            StringAssert.Contains(
                "PortableRuntimeV2UniversalRmbRuntimePackage.IsPcRuntimeConfigurationActive;",
                profile);
            StringAssert.Contains("ProcessPendingExteriorFarBuild();", profile);
            StringAssert.Contains("Camera camera = Camera.main;", profile);
            StringAssert.Contains("exteriorTierManager.Evaluate(camera, unscaledTime);", profile);
            StringAssert.Contains(
                "bool shouldBeActive = IsExteriorDistanceTiersActive;",
                profile);
            StringAssert.Contains("SynchronizeExteriorTierOwner(shouldBeActive);", profile);
            StringAssert.Contains(
                "bool enabled = IsActive && visibilityOcclusionEnabledForDiagnostics;",
                profile);
            StringAssert.Contains(
                "visibilityManager.Tick(Camera.main, unscaledTime, enabled);",
                profile);
            StringAssert.Contains("FloatingOrigin.OnPositionUpdate += ExteriorTierOwner_OnFloatingOriginPositionUpdate;", profile);
            StringAssert.Contains("SceneManager.sceneUnloaded += ExteriorTierOwner_OnSceneUnloaded;", profile);
            StringAssert.DoesNotContain("FindObjectsOfType", profile);
            StringAssert.Contains(
                "PortableRuntimeV2RK3326Profile.IsExteriorDistanceTiersActive",
                rmbLayout);
            StringAssert.Contains("ExteriorDistanceTiers=True", defaults);
            StringAssert.Contains("[PortableRuntimeV2UniversalRmb]\nEnabled=False\nApplyInEditor=False", defaults);
        }

        [Test]
        public void RK3326KeepsEveryStockAcceptedNatureBillboard()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string natureSource = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Terrain/TerrainNature.cs"));

            StringAssert.Contains("state.billboardBatch.AddItem(record, pos);", natureSource);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", natureSource);
            StringAssert.Contains("state.enableBulkBillboardSubmission &&", natureSource);
            StringAssert.DoesNotContain("ShouldKeepRKDistanceCandidate", natureSource);
            StringAssert.DoesNotContain("useRKDistanceReduction", natureSource);
            StringAssert.DoesNotContain("RK3326Nature", natureSource);
        }

        [Test]
        public void NatureTorchBillboardPathIsProfileScopedAndCityNatureSelectionRemainsLocationScoped()
        {
            string profile = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            string materialReader = ReadSource("Assets/Scripts/MaterialReader.cs");
            string billboardBatch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string streaming = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            string nature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");
            string location = ReadSource("Assets/Scripts/Internal/DaggerfallLocation.cs");
            string textureReplacement = ReadSource("Assets/Scripts/Utility/AssetInjection/TextureReplacement.cs");

            Assert.IsFalse(PortableRuntimeV2RK3326Profile.IsNatureExperimentActive,
                "Edit Mode and normal production startup must leave the session-only opt-in off.");
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.IsNatureTextureArchive(500));
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.IsNatureTextureArchive(511));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.IsNatureTextureArchive(499));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.IsNatureTextureArchive(512));

            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 505, DaggerfallConnect.DFRegion.LocationTypes.TownCity));
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 505, DaggerfallConnect.DFRegion.LocationTypes.TownVillage));
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 505, DaggerfallConnect.DFRegion.LocationTypes.HomeFarms));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                false, 505, DaggerfallConnect.DFRegion.LocationTypes.TownCity));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 499, DaggerfallConnect.DFRegion.LocationTypes.TownCity));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 505, DaggerfallConnect.DFRegion.LocationTypes.DungeonKeep));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326ExteriorCityNatureBatchLighting(
                true, 505, DaggerfallConnect.DFRegion.LocationTypes.HomePoor));

            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326NatureBillboardBatchTorchLighting(
                true, 505));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326NatureBillboardBatchTorchLighting(
                false, 505));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326NatureBillboardBatchTorchLighting(
                true, 499));

            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShaderForArchive(
                true, 500, false, false, false, true, false));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShaderForArchive(
                true, 500, false, false, false, true, false));
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShaderForArchive(
                true, 500, true, false, false, true, false),
                "Explicit development opt-in must retain the resumable RK nature selector.");
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShaderForArchive(
                true, 500, true, false, false, true, false));
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShaderForArchive(
                true, 9, false, false, false, true, false),
                "The nature gate must not globally disable non-nature RK billboards.");
            Assert.IsTrue(PortableRuntimeV2RK3326Profile.ShouldUseRK3326NatureExperiment(true, true));
            Assert.IsFalse(PortableRuntimeV2RK3326Profile.ShouldUseRK3326NatureExperiment(false, true));

            StringAssert.Contains("return IsActive ? FindSupportedShader(TerrainShaderName) : null;", profile);
            StringAssert.Contains("SetNatureExperimentEnabledForDevelopment", profile);
            StringAssert.Contains("#if UNITY_EDITOR || DEVELOPMENT_BUILD", profile);
            StringAssert.Contains("GetBillboardShader(archive) != null", materialReader);
            StringAssert.Contains("GetBillboardBatchShader(archive) != null", materialReader);
            StringAssert.Contains("material = CreateBillboardMaterial(archive);", materialReader);
            StringAssert.Contains("CreateBillboardMaterial(archive)", textureReplacement);
            StringAssert.Contains("GetBillboardBatchShader(\n                archive, exteriorCityNatureBatch)", billboardBatch);
            StringAssert.Contains("NatureTorchFragmentKeyword", billboardBatch);
            StringAssert.Contains("ShouldUseRK3326NatureBillboardBatchTorchLighting(IsActive, archive)", profile);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", streaming);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", nature);
            StringAssert.Contains("if (!PortableRuntimeV2RK3326Profile.IsNatureExperimentActive)", location);
        }

        [Test]
        public void NatureLocationClearancePrecedesSteepnessSampling()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string natureSource = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Terrain/TerrainNature.cs"));
            int locationClearance = natureSource.IndexOf(
                "state.locationRect.Contains(tilePos)",
                StringComparison.Ordinal);
            int steepnessSampling = natureSource.IndexOf(
                "state.terrainData.GetSteepness(",
                StringComparison.Ordinal);

            Assert.That(locationClearance, Is.GreaterThanOrEqualTo(0));
            Assert.That(steepnessSampling, Is.GreaterThan(locationClearance));
        }

        [Test]
        public void LatestRK3326BuildReportMustPackEveryProductionShader()
        {
            BuildReport report = BuildReport.GetLatestReport();
            string expectedOutput = Path.GetFullPath(
                Path.Combine(
                    Directory.GetParent(Application.dataPath).FullName,
                    PortableRuntimeV2AtomicAndroidBuild.RK3326HybridNatureDistanceTiersOutputRelativePath));

            if (report == null || !PathsEqual(report.summary.outputPath, expectedOutput))
            {
                Assert.Ignore("The latest build is not the RK3326 Hybrid Nature + distance-tier release APK.");
            }

            for (int i = 0; i < ExpectedShaderAssetPaths.Length; i++)
            {
                Assert.IsTrue(
                    PortableRuntimeV2AtomicAndroidBuild.BuildReportContainsPackedAssetSourcePath(
                        report,
                        ExpectedShaderAssetPaths[i]),
                    "The player BuildReport must list shader source asset " + ExpectedShaderAssetPaths[i]);
            }
        }

        private static bool PathsEqual(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
                return false;

            return string.Equals(
                Path.GetFullPath(left).Replace('\\', '/'),
                Path.GetFullPath(right).Replace('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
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
