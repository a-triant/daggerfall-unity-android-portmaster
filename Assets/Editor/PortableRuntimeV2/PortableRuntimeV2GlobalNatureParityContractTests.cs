#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2GlobalNatureParityContractTests
    {
        [Test]
        public void EveryStockWorldClimateAndSeasonUsesTheStockNatureArchiveResolver()
        {
            Array climates = Enum.GetValues(typeof(MapsFile.Climates));
            Array worldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            Assert.That(climates.Length, Is.EqualTo(10), "The stock climate enum domain changed; re-audit the full selector domain.");
            Assert.That(worldSeasons.Length, Is.EqualTo(4), "The stock world-season enum domain changed; re-audit transitions.");

            HashSet<int> natureArchives = new HashSet<int>();
            for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
            {
                MapsFile.Climates climateCode = (MapsFile.Climates)climates.GetValue(climateIndex);
                DFLocation.ClimateSettings stockClimate = MapsFile.GetWorldClimateSettings((int)climateCode);
                ClimateNatureSets natureSet = ClimateSwaps.FromAPITextureSet(stockClimate.NatureSet);

                for (int seasonIndex = 0; seasonIndex < worldSeasons.Length; seasonIndex++)
                {
                    DaggerfallDateTime.Seasons worldSeason =
                        (DaggerfallDateTime.Seasons)worldSeasons.GetValue(seasonIndex);
                    ClimateSeason climateSeason = worldSeason == DaggerfallDateTime.Seasons.Winter
                        ? ClimateSeason.Winter
                        : ClimateSeason.Summer;

                    int stockApiArchive = ClimateSwaps.GetNatureArchive(stockClimate.NatureSet, worldSeason);
                    int natureSetArchive = ClimateSwaps.GetNatureArchive(natureSet, climateSeason);
                    Assert.That(stockApiArchive, Is.EqualTo(natureSetArchive),
                        string.Format("climate={0}; season={1}; natureSet={2}", climateCode, worldSeason, natureSet));
                    Assert.That(stockApiArchive, Is.InRange(500, 511),
                        string.Format("Unsupported nature archive for climate={0}; season={1}.", climateCode, worldSeason));
                    natureArchives.Add(stockApiArchive);
                }
            }

            Assert.That(natureArchives, Is.EquivalentTo(new[]
            {
                500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511,
            }), "Climate/season inputs no longer cover the complete stock nature archive family.");
        }

        [Test]
        public void EveryStockNatureTextureSetAndEffectiveSeasonUsesTheStockResolver()
        {
            Array apiTextureSets = Enum.GetValues(typeof(DFLocation.ClimateTextureSet));
            Array worldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            Array expectedNatureSets = Enum.GetValues(typeof(ClimateNatureSets));
            Assert.That(worldSeasons.Length, Is.EqualTo(4), "The stock world-season domain changed; re-audit nature season classes.");

            HashSet<ClimateNatureSets> mappedNatureSets = new HashSet<ClimateNatureSets>();
            HashSet<int> natureArchives = new HashSet<int>();
            for (int apiIndex = 0; apiIndex < apiTextureSets.Length; apiIndex++)
            {
                DFLocation.ClimateTextureSet apiTextureSet =
                    (DFLocation.ClimateTextureSet)apiTextureSets.GetValue(apiIndex);
                if (ClimateSwaps.GetClimateTextureInfo((int)apiTextureSet).textureGroup !=
                    DFLocation.ClimateTextureGroup.Nature)
                    continue;

                ClimateNatureSets natureSet = ClimateSwaps.FromAPITextureSet(apiTextureSet);
                mappedNatureSets.Add(natureSet);
                for (int seasonIndex = 0; seasonIndex < worldSeasons.Length; seasonIndex++)
                {
                    DaggerfallDateTime.Seasons worldSeason =
                        (DaggerfallDateTime.Seasons)worldSeasons.GetValue(seasonIndex);
                    ClimateSeason effectiveNatureSeason = worldSeason == DaggerfallDateTime.Seasons.Winter
                        ? ClimateSeason.Winter
                        : ClimateSeason.Summer;

                    int apiArchive = ClimateSwaps.GetNatureArchive(apiTextureSet, worldSeason);
                    int optimizedArchive = ClimateSwaps.GetNatureArchive(natureSet, effectiveNatureSeason);
                    Assert.That(optimizedArchive, Is.EqualTo(apiArchive),
                        string.Format("apiTextureSet={0}; natureSet={1}; worldSeason={2}",
                            apiTextureSet, natureSet, worldSeason));
                    natureArchives.Add(apiArchive);
                }

                Assert.That(ClimateSwaps.GetNatureArchive(natureSet, ClimateSeason.Rain),
                    Is.EqualTo(ClimateSwaps.GetNatureArchive(natureSet, ClimateSeason.Summer)),
                    "The stock nature resolver must not introduce a weather archive for the Rain season enum.");
            }

            Assert.That(mappedNatureSets, Is.EquivalentTo(expectedNatureSets),
                "The API nature texture domain no longer maps every stock Custom nature set.");
            Assert.That(natureArchives, Is.EquivalentTo(new[]
            {
                500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511,
            }), "The complete stock nature texture-set domain no longer resolves to archives 500-511.");
        }

        [Test]
        public void EveryConfiguredWorldMapPixelAndSeasonUsesTheStockNatureArchiveResolver()
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.ContentReader.MapFileReader != null,
                Is.True, "The configured MAPS.BSA and CLIMATE.PAK must be ready for the world-pixel census.");

            MapsFile mapFile = dfUnity.ContentReader.MapFileReader;
            Array worldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            Assert.That(worldSeasons.Length, Is.EqualTo(4), "The stock world-season domain changed; re-audit the census.");

            HashSet<int> encounteredClimateCodes = new HashSet<int>();
            HashSet<int> encounteredNatureArchives = new HashSet<int>();
            for (int y = MapsFile.MinMapPixelY; y < MapsFile.MaxMapPixelY; y++)
            {
                for (int x = MapsFile.MinMapPixelX; x < MapsFile.MaxMapPixelX; x++)
                {
                    int climateCode = mapFile.GetClimateIndex(x, y);
                    Assert.That(Enum.IsDefined(typeof(MapsFile.Climates), climateCode), Is.True,
                        string.Format("Unsupported stock climate code {0} at map pixel ({1},{2}).", climateCode, x, y));

                    DFLocation.ClimateSettings climate = MapsFile.GetWorldClimateSettings(climateCode);
                    ClimateNatureSets natureSet = ClimateSwaps.FromAPITextureSet(climate.NatureSet);
                    for (int seasonIndex = 0; seasonIndex < worldSeasons.Length; seasonIndex++)
                    {
                        DaggerfallDateTime.Seasons worldSeason =
                            (DaggerfallDateTime.Seasons)worldSeasons.GetValue(seasonIndex);
                        ClimateSeason effectiveNatureSeason = worldSeason == DaggerfallDateTime.Seasons.Winter
                            ? ClimateSeason.Winter
                            : ClimateSeason.Summer;

                        int stockArchive = ClimateSwaps.GetNatureArchive(climate.NatureSet, worldSeason);
                        int optimizedArchive = ClimateSwaps.GetNatureArchive(natureSet, effectiveNatureSeason);
                        Assert.That(optimizedArchive, Is.EqualTo(stockArchive),
                            string.Format("mapPixel=({0},{1}); climate={2}; natureSet={3}; season={4}",
                                x, y, climateCode, natureSet, worldSeason));
                        Assert.That(stockArchive, Is.InRange(500, 511),
                            string.Format("mapPixel=({0},{1}); climate={2}; natureSet={3}; season={4} resolved outside the stock nature corpus.",
                                x, y, climateCode, natureSet, worldSeason));
                        encounteredNatureArchives.Add(stockArchive);
                    }

                    encounteredClimateCodes.Add(climateCode);
                }
            }

            Assert.That(encounteredClimateCodes.Count, Is.GreaterThan(0), "The configured world map had no climate pixels.");
            Assert.That(encounteredNatureArchives, Is.SubsetOf(new[]
            {
                500, 501, 502, 503, 504, 505, 506, 507, 508, 509, 510, 511,
            }), "The configured world map resolved a nature archive outside the stock corpus.");
        }

        [Test]
        public void NatureBatchArchiveFrameAndUvSelectionStaySharedAcrossStockAndRKSubmission()
        {
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string setMaterial = ExtractMethod(batch, "public void SetMaterial(int archive, bool force = false)");
            string stockAdd = ExtractMethod(batch, "public void AddItem(int record, Vector3 localPosition)");
            string bulkAdd = ExtractMethod(batch, "public bool AddItemBulk(int record, Vector3 localPosition)");
            string addBasic = ExtractMethod(batch, "private void AddBasicItem(int record, Vector3 localPosition, bool completeDependency)");
            string createMesh = ExtractMethod(batch, "private void CreateMesh()");
            string atlasFrameJob = ExtractBlock(
                batch,
                "struct GetBatchDataJob",
                "struct GetCustomMaterialBatchDataJob");
            string uvJob = ExtractBlock(batch, "struct UVJob", "struct CustomRectUVJob");

            StringAssert.Contains("dfUnity.MaterialReader.GetMaterialAtlas(", setMaterial);
            StringAssert.Contains("dfUnity.MaterialReader.GetCachedMaterialAtlas(archive, out cachedMaterial);", setMaterial);
            StringAssert.Contains("atlasMaterial.mainTexture = albedoMap;", setMaterial);
            StringAssert.Contains("TextureArchive = archive;", setMaterial);
            StringAssert.Contains("AddBasicItem(record, localPosition, true);", stockAdd);
            StringAssert.Contains("AddBasicItem(record, localPosition, false);", bulkAdd);
            StringAssert.Contains("cachedMaterial.atlasFrameCounts[record]", addBasic);
            StringAssert.Contains("record = record,", addBasic);
            StringAssert.Contains("currentFrame = startFrame,", addBasic);
            StringAssert.Contains("GetBatchDataJob getBatchDataJob", createMesh);
            StringAssert.Contains("atlasRects[atlasIndices[bi.record].startIndex + bi.currentFrame]", atlasFrameJob);
            StringAssert.Contains("uv[offset] = new float2(rect.x, rect.yMax);", uvJob);
            StringAssert.Contains("uv[offset + 1] = new float2(rect.xMax, rect.yMax);", uvJob);
            StringAssert.Contains("uv[offset + 2] = new float2(rect.x, rect.y);", uvJob);
            StringAssert.Contains("uv[offset + 3] = new float2(rect.xMax, rect.y);", uvJob);
        }

        [Test]
        public void RKStandaloneBillboardFallsBackForUnsupportedStockPresentationStates()
        {
            string profile = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            string getBillboardShader = ExtractMethod(profile, "public static Shader GetBillboardShader()");
            string shouldUseBillboardShader = ExtractMethod(
                profile,
                "public static bool ShouldUseRK3326BillboardShader(");
            string materialReader = ReadSource("Assets/Scripts/MaterialReader.cs");
            string billboard = ReadSource("Assets/Scripts/Internal/DaggerfallBillboard.cs");
            string stockBillboardShader = ReadSource("Assets/Shaders/DaggerfallBillboard.shader");
            string rkBillboardShader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326SimpleBillboard.shader");
            int instanceGuard = getBillboardShader.IndexOf(
                "if (!profileActive || !DaggerfallUnity.HasInstance)", StringComparison.Ordinal);
            int firstSettingsRead = getBillboardShader.IndexOf(
                "DaggerfallUnity.Settings.GeneralBillboardShadows", StringComparison.Ordinal);

            Assert.That(instanceGuard, Is.GreaterThanOrEqualTo(0));
            Assert.That(instanceGuard, Is.LessThan(firstSettingsRead),
                "The inactive or uninitialized path must fail back before creating or reading settings.");

            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                false, false, false, true, false), Is.False, "An inactive profile must retain stock billboards.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, true, false, true, false), Is.False, "General billboard shadows must retain the stock shadow pass.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, false, true, true, false), Is.False, "Asset injection must retain the stock content path.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, false, false, false, false), Is.False, "An uninitialized DaggerfallUnity must fail back to stock.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, false, false, true, true), Is.False, "Generated stock normal maps must select the stock billboard shader.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, false, false, true, false), Is.True, "The default supported RK path must remain enabled.");

            StringAssert.Contains("ShouldUseRK3326BillboardShader(", getBillboardShader);
            StringAssert.Contains("DaggerfallUnity.Settings.GeneralBillboardShadows", getBillboardShader);
            StringAssert.Contains("DaggerfallUnity.Settings.AssetInjection", getBillboardShader);
            StringAssert.Contains("materialReader.GenerateNormals", getBillboardShader);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.GetBillboardShader(archive) != null", materialReader);
            StringAssert.Contains("meshRenderer.shadowCastingMode = (DaggerfallUnity.Settings.GeneralBillboardShadows && !isLightArchive)", billboard);
            StringAssert.Contains("#pragma surface surf Lambert alphatest:_Cutoff addshadow", stockBillboardShader);
            StringAssert.Contains("#ifdef _NORMALMAP", stockBillboardShader);
            StringAssert.DoesNotContain("UnpackNormal", rkBillboardShader);
            StringAssert.DoesNotContain("addshadow", rkBillboardShader);
        }

        [Test]
        public void StockWeatherTableSelectsDefinedWeatherAcrossEveryClimateAndSeason()
        {
            DaggerfallWorkshop.Game.Weather.WeatherTable weatherTable =
                DaggerfallWorkshop.Game.Weather.WeatherTable.ParseJsonTable();
            Assert.That(weatherTable, Is.Not.Null);

            Array climates = Enum.GetValues(typeof(MapsFile.Climates));
            Array seasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            Array weatherTypeValues = Enum.GetValues(typeof(DaggerfallWorkshop.Game.Weather.WeatherType));
            HashSet<DaggerfallWorkshop.Game.Weather.WeatherType> definedWeatherTypes =
                new HashSet<DaggerfallWorkshop.Game.Weather.WeatherType>();
            for (int i = 0; i < weatherTypeValues.Length; i++)
            {
                definedWeatherTypes.Add(
                    (DaggerfallWorkshop.Game.Weather.WeatherType)weatherTypeValues.GetValue(i));
            }

            Assert.That(definedWeatherTypes.Count, Is.EqualTo(7),
                "The stock weather domain changed; extend the transition contract before accepting new values.");
            Assert.That(climates.Length, Is.EqualTo(10),
                "The stock map-climate domain changed; re-audit WeatherTable climate routing.");
            Assert.That(seasons.Length, Is.EqualTo(4),
                "The stock world-season domain changed; re-audit WeatherTable season routing.");

            UnityEngine.Random.State previousRandomState = UnityEngine.Random.state;
            int comparedInputs = 0;
            try
            {
                for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
                {
                    MapsFile.Climates climate = (MapsFile.Climates)climates.GetValue(climateIndex);
                    for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
                    {
                        DaggerfallDateTime.Seasons season =
                            (DaggerfallDateTime.Seasons)seasons.GetValue(seasonIndex);
                        int seed = unchecked(0x4E415455 + (int)climate * 37 + seasonIndex * 101);
                        UnityEngine.Random.InitState(seed);
                        DaggerfallWorkshop.Game.Weather.WeatherType selected =
                            weatherTable.GetWeather((int)climate, season);

                        Assert.That(definedWeatherTypes.Contains(selected), Is.True,
                            string.Format("Stock weather table returned an undefined state for climate {0}, season {1}.",
                                climate, season));
                        comparedInputs++;
                    }
                }
            }
            finally
            {
                UnityEngine.Random.state = previousRandomState;
            }

            Assert.That(comparedInputs, Is.EqualTo(climates.Length * seasons.Length));
            TestContext.WriteLine(string.Format(
                "Queried the stock weather table for all {0} map-climate by world-season inputs; every selected value was defined and the Unity random state was restored.",
                comparedInputs));
        }

        [Test]
        public void StockWeatherTransitionsApplyTheirFogPresetAndClearPreviousWeatherFlags()
        {
            DaggerfallWorkshop.Game.Weather.WeatherType[] weatherTypes =
            {
                DaggerfallWorkshop.Game.Weather.WeatherType.Sunny,
                DaggerfallWorkshop.Game.Weather.WeatherType.Cloudy,
                DaggerfallWorkshop.Game.Weather.WeatherType.Overcast,
                DaggerfallWorkshop.Game.Weather.WeatherType.Fog,
                DaggerfallWorkshop.Game.Weather.WeatherType.Rain,
                DaggerfallWorkshop.Game.Weather.WeatherType.Thunder,
                DaggerfallWorkshop.Game.Weather.WeatherType.Snow,
            };

            GameObject root = null;
            DaggerfallWorkshop.Game.WeatherManager weatherManager = null;
            DaggerfallWorkshop.Game.PlayerWeather playerWeather = null;
            List<DaggerfallWorkshop.Game.Weather.WeatherType> observedWeatherChanges =
                new List<DaggerfallWorkshop.Game.Weather.WeatherType>();
            DaggerfallWorkshop.Game.WeatherManager.OnWeatherChangeHandler onWeatherChange =
                weather => observedWeatherChanges.Add(weather);

            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            Color previousFogColor = RenderSettings.fogColor;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            UnityEngine.Random.State previousRandomState = UnityEngine.Random.state;
            bool subscribed = false;

            try
            {
                root = new GameObject("CodexStockWeatherTransitionContract");
                root.hideFlags = HideFlags.HideAndDontSave;
                root.SetActive(false);
                weatherManager = root.AddComponent<DaggerfallWorkshop.Game.WeatherManager>();
                playerWeather = root.AddComponent<DaggerfallWorkshop.Game.PlayerWeather>();
                weatherManager.PlayerWeather = playerWeather;
                weatherManager.DaggerfallSky = null;

                DaggerfallWorkshop.Game.WeatherManager.OnWeatherChange += onWeatherChange;
                subscribed = true;
                RenderSettings.fog = true;

                for (int i = 0; i < weatherTypes.Length; i++)
                {
                    DaggerfallWorkshop.Game.Weather.WeatherType weather = weatherTypes[i];
                    DaggerfallWorkshop.Game.WeatherManager.FogSettings expectedFog =
                        GetExpectedExteriorWeatherFogSettings(weatherManager, weather);

                    weatherManager.SetWeather(weather);

                    AssertWeatherFogSettingsApplied(weatherManager, expectedFog, weather.ToString());
                    Assert.That(RenderSettings.fog, Is.True,
                        weather + " unexpectedly changed the global rendering fog enable state.");
                    Assert.That(playerWeather.WeatherType, Is.EqualTo(weather),
                        weather + " was not published to PlayerWeather.");
                    Assert.That(weatherManager.IsRaining,
                        Is.EqualTo(weather == DaggerfallWorkshop.Game.Weather.WeatherType.Rain ||
                            weather == DaggerfallWorkshop.Game.Weather.WeatherType.Thunder));
                    Assert.That(weatherManager.IsStorming,
                        Is.EqualTo(weather == DaggerfallWorkshop.Game.Weather.WeatherType.Thunder));
                    Assert.That(weatherManager.IsSnowing,
                        Is.EqualTo(weather == DaggerfallWorkshop.Game.Weather.WeatherType.Snow));
                    Assert.That(weatherManager.IsOvercast,
                        Is.EqualTo(weather == DaggerfallWorkshop.Game.Weather.WeatherType.Overcast ||
                            weather == DaggerfallWorkshop.Game.Weather.WeatherType.Fog ||
                            weather == DaggerfallWorkshop.Game.Weather.WeatherType.Rain ||
                            weather == DaggerfallWorkshop.Game.Weather.WeatherType.Thunder ||
                            weather == DaggerfallWorkshop.Game.Weather.WeatherType.Snow));
                }

                Assert.That(observedWeatherChanges, Is.EqualTo(weatherTypes),
                    "Every stock weather transition must publish exactly one matching event in order.");
            }
            finally
            {
                if (subscribed)
                    DaggerfallWorkshop.Game.WeatherManager.OnWeatherChange -= onWeatherChange;
                UnityEngine.Random.state = previousRandomState;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RKStandaloneBillboardRasterMatchesStockForSupportedDayNightAndFogStates()
        {
            const int captureSize = 128;
            const int testLayer = 31;
            const int testLayerMask = 1 << testLayer;

            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardShader(
                true, false, false, true, false), Is.True,
                "The raster comparison must exercise the supported standalone RK branch.");

            Shader stockShader = Shader.Find("Daggerfall/Billboard");
            Shader rkShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardShaderName);
            Assert.That(stockShader, Is.Not.Null);
            Assert.That(rkShader, Is.Not.Null);

            GameObject root = null;
            Camera camera = null;
            MeshRenderer renderer = null;
            DaggerfallWorkshop.Game.WeatherManager weatherManager = null;
            Texture2D albedo = null;
            Texture2D readback = null;
            Material stockMaterial = null;
            Material rkMaterial = null;
            RenderTexture target = null;
            RenderTexture previousActiveTarget = RenderTexture.active;

            UnityEngine.Rendering.AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousAmbientLight = RenderSettings.ambientLight;
            float previousAmbientIntensity = RenderSettings.ambientIntensity;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            Color previousFogColor = RenderSettings.fogColor;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Light previousSun = RenderSettings.sun;
            int previousPixelLightCount = QualitySettings.pixelLightCount;

            try
            {
                QualitySettings.pixelLightCount = 0;
                root = new GameObject("CodexStandaloneNatureShaderRaster");
                root.hideFlags = HideFlags.HideAndDontSave;

                GameObject weatherSettingsObject = new GameObject("Stock Weather Settings");
                weatherSettingsObject.SetActive(false);
                weatherSettingsObject.transform.SetParent(root.transform, false);
                weatherManager = weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.WeatherManager>();
                weatherManager.PlayerWeather =
                    weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.PlayerWeather>();
                weatherManager.DaggerfallSky = null;

                GameObject cameraObject = new GameObject("Capture Camera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 0f, -5f);
                cameraObject.layer = testLayer;
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.renderingPath = RenderingPath.Forward;
                camera.orthographic = false;
                camera.fieldOfView = 2f * Mathf.Atan(1f / 5f) * Mathf.Rad2Deg;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.82f, 0.05f, 0.72f, 1f);
                camera.cullingMask = testLayerMask;
                camera.useOcclusionCulling = false;

                GameObject billboardObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                billboardObject.name = "Nature Billboard";
                billboardObject.transform.SetParent(root.transform, false);
                billboardObject.transform.localScale = new Vector3(1.35f, 1.7f, 1f);
                billboardObject.layer = testLayer;
                MeshFilter billboardFilter = billboardObject.GetComponent<MeshFilter>();
                Vector3 billboardNormal = billboardFilter.sharedMesh.normals[0];
                Vector3 cameraDirection = cameraObject.transform.position - billboardObject.transform.position;
                if (Vector3.Dot(billboardObject.transform.TransformDirection(billboardNormal), cameraDirection) < 0f)
                    billboardObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Collider billboardCollider = billboardObject.GetComponent<Collider>();
                if (billboardCollider != null)
                    UnityEngine.Object.DestroyImmediate(billboardCollider);
                renderer = billboardObject.GetComponent<MeshRenderer>();
                renderer.receiveShadows = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off;

                albedo = CreateSyntheticNatureAlbedo();
                stockMaterial = new Material(stockShader);
                stockMaterial.name = "Stock Nature Billboard Raster Material";
                stockMaterial.mainTexture = albedo;
                stockMaterial.color = Color.white;
                stockMaterial.SetFloat("_Cutoff", 0.5f);

                rkMaterial = new Material(rkShader);
                rkMaterial.name = "RK Nature Billboard Raster Material";
                rkMaterial.mainTexture = albedo;
                rkMaterial.color = Color.white;
                rkMaterial.SetFloat("_Cutoff", 0.5f);

                target = new RenderTexture(
                    captureSize,
                    captureSize,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                target.name = "Standalone Nature Shader Raster Target";
                target.Create();
                camera.targetTexture = target;
                readback = new Texture2D(captureSize, captureSize, TextureFormat.RGBA32, false);
                readback.name = "Standalone Nature Shader Raster Readback";

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.ambientLight = new Color(0.16f, 0.19f, 0.12f, 1f);
                RenderSettings.fog = false;
                RenderSettings.fogColor = new Color(0.29f, 0.37f, 0.45f, 1f);

                Light sun = CreateRasterLight(root.transform, "Sun", LightType.Directional, testLayerMask);
                sun.color = new Color(1f, 0.94f, 0.82f, 1f);
                sun.intensity = 0.72f;
                sun.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
                RenderSettings.sun = sun;

                Light[] pointLights = new Light[4];
                pointLights[0] = CreateRasterLight(root.transform, "Point 0", LightType.Point, testLayerMask);
                pointLights[1] = CreateRasterLight(root.transform, "Point 1", LightType.Point, testLayerMask);
                pointLights[2] = CreateRasterLight(root.transform, "Point 2", LightType.Point, testLayerMask);
                pointLights[3] = CreateRasterLight(root.transform, "Point 3", LightType.Point, testLayerMask);
                pointLights[0].transform.localPosition = new Vector3(-0.7f, -0.2f, -2f);
                pointLights[1].transform.localPosition = new Vector3(0.65f, 0.45f, -2f);
                pointLights[2].transform.localPosition = new Vector3(-0.35f, 0.8f, -2f);
                pointLights[3].transform.localPosition = new Vector3(0.35f, -0.75f, -2f);
                for (int i = 0; i < pointLights.Length; i++)
                {
                    pointLights[i].range = 6f;
                    pointLights[i].intensity = 0.25f + 0.05f * i;
                    pointLights[i].renderMode = LightRenderMode.ForceVertex;
                }

                renderer.sharedMaterial = stockMaterial;
                Color32[] dayClearStock = CaptureRaster(camera, target, readback);
                renderer.sharedMaterial = rkMaterial;
                Color32[] dayClearRK = CaptureRaster(camera, target, readback);
                AssertRasterMatches(dayClearStock, dayClearRK, "daylight without fog");

                // Apply the stock clear-weather preset through WeatherManager, then render at
                // half its configured linear fog distance so the capture proves fog is active.
                cameraObject.transform.localPosition = new Vector3(0f, 0f, -1200f);
                camera.farClipPlane = 2401f;
                camera.fieldOfView = 2f * Mathf.Atan(1f / 1200f) * Mathf.Rad2Deg;
                weatherManager.SetWeather(DaggerfallWorkshop.Game.Weather.WeatherType.Sunny);
                RenderSettings.fog = false;
                AssertWeatherFogSettingsApplied(
                    weatherManager,
                    weatherManager.SunnyFogSettings,
                    "sunny transition");
                renderer.sharedMaterial = stockMaterial;
                Color32[] sunnyClearStock = CaptureRaster(camera, target, readback);
                renderer.sharedMaterial = rkMaterial;
                Color32[] sunnyClearRK = CaptureRaster(camera, target, readback);
                AssertRasterMatches(sunnyClearStock, sunnyClearRK, "clear-weather daylight without fog");

                RenderSettings.fog = true;
                AssertWeatherFogSettingsApplied(weatherManager, weatherManager.SunnyFogSettings, "sunny");
                renderer.sharedMaterial = stockMaterial;
                Color32[] dayFogStock = CaptureRaster(camera, target, readback);
                renderer.sharedMaterial = rkMaterial;
                Color32[] dayFogRK = CaptureRaster(camera, target, readback);
                AssertRasterRespondsToFog(sunnyClearStock, dayFogStock, "stock sunny linear fog");
                AssertRasterRespondsToFog(sunnyClearRK, dayFogRK, "RK sunny linear fog");
                AssertRasterMatches(dayFogStock, dayFogRK, "daylight with stock sunny linear fog");

                cameraObject.transform.localPosition = new Vector3(0f, 0f, -500f);
                camera.farClipPlane = 1000f;
                camera.fieldOfView = 2f * Mathf.Atan(1f / 500f) * Mathf.Rad2Deg;
                RenderSettings.fog = false;
                renderer.sharedMaterial = stockMaterial;
                Color32[] clearDistanceStock = CaptureRaster(camera, target, readback);
                renderer.sharedMaterial = rkMaterial;
                Color32[] clearDistanceRK = CaptureRaster(camera, target, readback);
                AssertRasterMatches(
                    clearDistanceStock,
                    clearDistanceRK,
                    "daylight without fog at long view");

                DaggerfallWorkshop.Game.WeatherManager.FogSettings[] exteriorFogSettings =
                {
                    weatherManager.RainyFogSettings,
                    weatherManager.SnowyFogSettings,
                    weatherManager.HeavyFogSettings,
                };
                DaggerfallWorkshop.Game.Weather.WeatherType[] exteriorWeatherTypes =
                {
                    DaggerfallWorkshop.Game.Weather.WeatherType.Rain,
                    DaggerfallWorkshop.Game.Weather.WeatherType.Snow,
                    DaggerfallWorkshop.Game.Weather.WeatherType.Fog,
                };
                Color[] exteriorFogColors =
                {
                    new Color(0.33f, 0.39f, 0.47f, 1f),
                    new Color(0.45f, 0.50f, 0.60f, 1f),
                    new Color(0.48f, 0.47f, 0.44f, 1f),
                };
                string[] exteriorFogStates = { "rain", "snow", "heavy fog" };
                for (int fogIndex = 0; fogIndex < exteriorFogSettings.Length; fogIndex++)
                {
                    weatherManager.SetWeather(exteriorWeatherTypes[fogIndex]);
                    AssertWeatherFogSettingsApplied(
                        weatherManager,
                        exteriorFogSettings[fogIndex],
                        exteriorFogStates[fogIndex] + " transition");
                    RenderSettings.fogColor = exteriorFogColors[fogIndex];
                    RenderSettings.fog = false;
                    renderer.sharedMaterial = stockMaterial;
                    Color32[] clearExponentialStock = CaptureRaster(camera, target, readback);
                    renderer.sharedMaterial = rkMaterial;
                    Color32[] clearExponentialRK = CaptureRaster(camera, target, readback);
                    AssertRasterMatches(
                        clearExponentialStock,
                        clearExponentialRK,
                        exteriorFogStates[fogIndex] + " without fog");

                    RenderSettings.fog = true;
                    AssertWeatherFogSettingsApplied(
                        weatherManager,
                        exteriorFogSettings[fogIndex],
                        exteriorFogStates[fogIndex]);
                    renderer.sharedMaterial = stockMaterial;
                    Color32[] exponentialStock = CaptureRaster(camera, target, readback);
                    renderer.sharedMaterial = rkMaterial;
                    Color32[] exponentialRK = CaptureRaster(camera, target, readback);
                    AssertRasterRespondsToFog(
                        clearExponentialStock,
                        exponentialStock,
                        "stock " + exteriorFogStates[fogIndex] + " exponential fog");
                    AssertRasterRespondsToFog(
                        clearExponentialRK,
                        exponentialRK,
                        "RK " + exteriorFogStates[fogIndex] + " exponential fog");
                    AssertRasterMatches(
                        exponentialStock,
                        exponentialRK,
                        exteriorFogStates[fogIndex] + " exponential fog");
                }
                RenderSettings.fog = false;

                RenderSettings.ambientLight = new Color(0.004f, 0.006f, 0.004f, 1f);
                RenderSettings.fog = false;
                sun.intensity = 0f;
                for (int i = 0; i < pointLights.Length; i++)
                    pointLights[i].intensity = 0.9f + 0.1f * i;

                renderer.sharedMaterial = stockMaterial;
                Color32[] pointLitNightStock = CaptureRaster(camera, target, readback);
                renderer.sharedMaterial = rkMaterial;
                Color32[] pointLitNightRK = CaptureRaster(camera, target, readback);
                AssertRasterMatches(pointLitNightStock, pointLitNightRK, "point-lit night");
            }
            finally
            {
                // Detach the camera before releasing its target; this was required to avoid
                // Unity render-loop errors in the earlier offscreen capture.
                if (camera != null)
                    camera.targetTexture = null;
                RenderTexture.active = previousActiveTarget;

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.ambientIntensity = previousAmbientIntensity;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.sun = previousSun;
                QualitySettings.pixelLightCount = previousPixelLightCount;

                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
                if (stockMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockMaterial);
                if (rkMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkMaterial);
                if (albedo != null)
                    UnityEngine.Object.DestroyImmediate(albedo);
            }
        }

        [Test]
        public void RKStandaloneBillboardRasterMatchesStockForArena2NatureRecord()
        {
            const int captureSize = 128;
            const int testLayer = 31;
            const int testLayerMask = 1 << testLayer;
            const int natureRecord = 9;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.MaterialReader != null && dfUnity.MeshReader != null,
                Is.True, "The configured stock Arena2 material and mesh readers must be ready.");

            int natureArchive = ClimateSwaps.GetNatureArchive(
                ClimateNatureSets.TemperateWoodland, ClimateSeason.Summer);
            Shader stockShader = Shader.Find("Daggerfall/Billboard");
            Shader rkShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardShaderName);
            Assert.That(stockShader, Is.Not.Null);
            Assert.That(rkShader, Is.Not.Null);

            GameObject root = null;
            Camera camera = null;
            Mesh generatedBillboardMesh = null;
            Texture2D readback = null;
            Texture2D comparison = null;
            Material importedMaterial = null;
            Material stockMaterial = null;
            Material rkMaterial = null;
            RenderTexture target = null;
            RenderTexture previousActiveTarget = RenderTexture.active;

            UnityEngine.Rendering.AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousAmbientLight = RenderSettings.ambientLight;
            float previousAmbientIntensity = RenderSettings.ambientIntensity;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            Color previousFogColor = RenderSettings.fogColor;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Light previousSun = RenderSettings.sun;
            int previousPixelLightCount = QualitySettings.pixelLightCount;

            try
            {
                QualitySettings.pixelLightCount = 0;
                root = new GameObject("CodexArena2StandaloneNatureRaster");
                root.hideFlags = HideFlags.HideAndDontSave;

                GameObject cameraObject = new GameObject("Capture Camera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 0f, -5f);
                cameraObject.layer = testLayer;
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.renderingPath = RenderingPath.Forward;
                camera.orthographic = false;
                camera.aspect = 1f;
                camera.fieldOfView = 2f * Mathf.Atan(0.575f / 5f) * Mathf.Rad2Deg;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.82f, 0.05f, 0.72f, 1f);
                camera.cullingMask = testLayerMask;
                camera.useOcclusionCulling = false;

                GameObject billboardObject = new GameObject("Arena2 Nature Billboard");
                billboardObject.transform.SetParent(root.transform, false);
                billboardObject.layer = testLayer;
                DaggerfallBillboard billboard = billboardObject.AddComponent<DaggerfallBillboard>();
                importedMaterial = billboard.SetMaterial(natureArchive, natureRecord);
                MeshFilter billboardFilter = billboardObject.GetComponent<MeshFilter>();
                MeshRenderer billboardRenderer = billboardObject.GetComponent<MeshRenderer>();
                generatedBillboardMesh = billboardFilter != null ? billboardFilter.sharedMesh : null;
                Assert.That(importedMaterial, Is.Not.Null,
                    "The stock DaggerfallBillboard material import failed for the configured nature archive record.");
                Assert.That(importedMaterial.mainTexture, Is.Not.Null,
                    "The imported nature billboard did not provide its Arena2 albedo texture.");
                Assert.That(billboard.Summary.FlatType, Is.EqualTo(FlatTypes.Nature));
                Assert.That(billboard.Summary.Archive, Is.EqualTo(natureArchive));
                Assert.That(billboard.Summary.Record, Is.EqualTo(natureRecord));
                Assert.That(generatedBillboardMesh, Is.Not.Null,
                    "The stock MeshReader did not create the standalone nature billboard mesh.");
                billboardRenderer.receiveShadows = false;
                billboardRenderer.shadowCastingMode = ShadowCastingMode.Off;

                Vector3 billboardNormal = generatedBillboardMesh.normals[0];
                Vector3 cameraDirection = cameraObject.transform.position - billboardObject.transform.position;
                if (Vector3.Dot(billboardObject.transform.TransformDirection(billboardNormal), cameraDirection) < 0f)
                    billboardObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                Bounds billboardBounds = generatedBillboardMesh.bounds;
                float framingOrthographicSize = Mathf.Max(
                    billboardBounds.extents.y,
                    billboardBounds.extents.x / camera.aspect) * 1.15f;
                camera.fieldOfView = 2f * Mathf.Atan(framingOrthographicSize / 5f) * Mathf.Rad2Deg;

                stockMaterial = new Material(importedMaterial);
                stockMaterial.name = "Stock Arena2 Nature Billboard Raster Material";
                stockMaterial.shader = stockShader;
                rkMaterial = new Material(importedMaterial);
                rkMaterial.name = "RK Arena2 Nature Billboard Raster Material";
                rkMaterial.shader = rkShader;
                stockMaterial.DisableKeyword(KeyWords.NormalMap);
                rkMaterial.DisableKeyword(KeyWords.NormalMap);
                Assert.That(stockMaterial.mainTexture, Is.SameAs(importedMaterial.mainTexture));
                Assert.That(rkMaterial.mainTexture, Is.SameAs(importedMaterial.mainTexture));

                target = new RenderTexture(
                    captureSize,
                    captureSize,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                target.name = "Arena2 Standalone Nature Raster Target";
                target.Create();
                camera.targetTexture = target;
                readback = new Texture2D(captureSize, captureSize, TextureFormat.RGBA32, false);
                readback.name = "Arena2 Standalone Nature Raster Readback";

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.ambientLight = new Color(0.16f, 0.19f, 0.12f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(0.29f, 0.37f, 0.45f, 1f);
                RenderSettings.fogStartDistance = 3f;
                RenderSettings.fogEndDistance = 7f;

                Light sun = CreateRasterLight(root.transform, "Sun", LightType.Directional, testLayerMask);
                sun.color = new Color(1f, 0.94f, 0.82f, 1f);
                sun.intensity = 0.72f;
                sun.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
                RenderSettings.sun = sun;

                Light[] pointLights = new Light[4];
                pointLights[0] = CreateRasterLight(root.transform, "Point 0", LightType.Point, testLayerMask);
                pointLights[1] = CreateRasterLight(root.transform, "Point 1", LightType.Point, testLayerMask);
                pointLights[2] = CreateRasterLight(root.transform, "Point 2", LightType.Point, testLayerMask);
                pointLights[3] = CreateRasterLight(root.transform, "Point 3", LightType.Point, testLayerMask);
                pointLights[0].transform.localPosition = new Vector3(-0.7f, -0.2f, -2f);
                pointLights[1].transform.localPosition = new Vector3(0.65f, 0.45f, -2f);
                pointLights[2].transform.localPosition = new Vector3(-0.35f, 0.8f, -2f);
                pointLights[3].transform.localPosition = new Vector3(0.35f, -0.75f, -2f);
                for (int i = 0; i < pointLights.Length; i++)
                {
                    pointLights[i].range = 6f;
                    pointLights[i].intensity = 0.25f + 0.05f * i;
                    pointLights[i].renderMode = LightRenderMode.ForceVertex;
                }

                billboardRenderer.sharedMaterial = stockMaterial;
                Color32[] stockDayFog = CaptureRaster(camera, target, readback);
                billboardRenderer.sharedMaterial = rkMaterial;
                Color32[] rkDayFog = CaptureRaster(camera, target, readback);
                AssertRasterMatches(stockDayFog, rkDayFog, "Arena2 archive " + natureArchive + " record " + natureRecord + " daylight with linear fog");

                RenderSettings.ambientLight = new Color(0.004f, 0.006f, 0.004f, 1f);
                RenderSettings.fog = false;
                sun.intensity = 0f;
                for (int i = 0; i < pointLights.Length; i++)
                    pointLights[i].intensity = 0.9f + 0.1f * i;

                billboardRenderer.sharedMaterial = stockMaterial;
                Color32[] stockNight = CaptureRaster(camera, target, readback);
                billboardRenderer.sharedMaterial = rkMaterial;
                Color32[] rkNight = CaptureRaster(camera, target, readback);
                AssertRasterMatches(stockNight, rkNight, "Arena2 archive " + natureArchive + " record " + natureRecord + " point-lit night");

                comparison = new Texture2D(captureSize * 2, captureSize, TextureFormat.RGBA32, false);
                comparison.name = "Arena2 Standalone Nature Stock RK Comparison";
                Color32[] comparisonPixels = new Color32[captureSize * captureSize * 2];
                for (int y = 0; y < captureSize; y++)
                {
                    int sourceRow = y * captureSize;
                    int destinationRow = y * captureSize * 2;
                    for (int x = 0; x < captureSize; x++)
                    {
                        comparisonPixels[destinationRow + x] = stockDayFog[sourceRow + x];
                        comparisonPixels[destinationRow + captureSize + x] = rkDayFog[sourceRow + x];
                    }
                }
                comparison.SetPixels32(comparisonPixels);
                comparison.Apply(false, false);
                string capturePath = Path.Combine(
                    Path.GetTempPath(),
                    string.Format("DaggerfallUnity_RK3326_StandaloneNature_A{0}_R{1}_DayFog.png", natureArchive, natureRecord));
                File.WriteAllBytes(capturePath, comparison.EncodeToPNG());
                TestContext.WriteLine("Comparison columns: stock left, RK3326 right; " + capturePath);
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;
                RenderTexture.active = previousActiveTarget;

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.ambientIntensity = previousAmbientIntensity;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.sun = previousSun;
                QualitySettings.pixelLightCount = previousPixelLightCount;

                if (root != null)
                {
                    if (generatedBillboardMesh == null)
                    {
                        MeshFilter orphanedMeshFilter = root.GetComponentInChildren<MeshFilter>(true);
                        if (orphanedMeshFilter != null)
                            generatedBillboardMesh = orphanedMeshFilter.sharedMesh;
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
                if (generatedBillboardMesh != null && !EditorUtility.IsPersistent(generatedBillboardMesh))
                    UnityEngine.Object.DestroyImmediate(generatedBillboardMesh);
                if (stockMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockMaterial);
                if (rkMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkMaterial);
                if (comparison != null)
                    UnityEngine.Object.DestroyImmediate(comparison);
            }
        }

        [Test]
        public void RKNatureBatchShaderRasterMatchesStockForAllNatureArchiveRecords()
        {
            const int captureSize = 128;
            const int testLayer = 31;
            const int testLayerMask = 1 << testLayer;
            const int comparisonRecord = 9;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.MaterialReader != null &&
                dfUnity.MaterialReader.TextureReader != null && dfUnity.MeshReader != null,
                Is.True, "The configured stock Arena2 texture and mesh readers must be ready.");

            HashSet<int> archiveSet = new HashSet<int>();
            Array climates = Enum.GetValues(typeof(MapsFile.Climates));
            Array worldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
            {
                DFLocation.ClimateSettings stockClimate = MapsFile.GetWorldClimateSettings(
                    (int)(MapsFile.Climates)climates.GetValue(climateIndex));
                for (int seasonIndex = 0; seasonIndex < worldSeasons.Length; seasonIndex++)
                {
                    archiveSet.Add(ClimateSwaps.GetNatureArchive(
                        stockClimate.NatureSet,
                        (DaggerfallDateTime.Seasons)worldSeasons.GetValue(seasonIndex)));
                }
            }

            List<int> archives = new List<int>(archiveSet);
            archives.Sort();
            Assert.That(archives.Count, Is.EqualTo(12),
                "Stock climate/season resolution must cover the complete nature archive family.");

            Shader stockShader = Shader.Find("Daggerfall/BillboardBatchNoShadows");
            Shader rkShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardBatchShaderName);
            Assert.That(stockShader, Is.Not.Null);
            Assert.That(rkShader, Is.Not.Null);
            string batchSource = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            StringAssert.Contains(
                "int xChange = (int)(size.x * (scale.x / BlocksFile.ScaleDivisor));",
                batchSource);
            StringAssert.Contains(
                "int yChange = (int)(size.y * (scale.y / BlocksFile.ScaleDivisor));",
                batchSource);

            DaggerfallWorkshop.Game.Weather.WeatherType[] weatherStates =
            {
                DaggerfallWorkshop.Game.Weather.WeatherType.Sunny,
                DaggerfallWorkshop.Game.Weather.WeatherType.Cloudy,
                DaggerfallWorkshop.Game.Weather.WeatherType.Overcast,
                DaggerfallWorkshop.Game.Weather.WeatherType.Fog,
                DaggerfallWorkshop.Game.Weather.WeatherType.Rain,
                DaggerfallWorkshop.Game.Weather.WeatherType.Thunder,
                DaggerfallWorkshop.Game.Weather.WeatherType.Snow,
            };
            Color[] weatherFogColors =
            {
                new Color(0.29f, 0.37f, 0.45f, 1f),
                new Color(0.32f, 0.37f, 0.42f, 1f),
                new Color(0.37f, 0.39f, 0.41f, 1f),
                new Color(0.48f, 0.47f, 0.44f, 1f),
                new Color(0.33f, 0.39f, 0.47f, 1f),
                new Color(0.27f, 0.32f, 0.40f, 1f),
                new Color(0.45f, 0.50f, 0.60f, 1f),
            };
            HashSet<DaggerfallWorkshop.Game.Weather.WeatherType> expectedWeatherStates =
                new HashSet<DaggerfallWorkshop.Game.Weather.WeatherType>();
            Array weatherTypeValues = Enum.GetValues(typeof(DaggerfallWorkshop.Game.Weather.WeatherType));
            for (int weatherIndex = 0; weatherIndex < weatherTypeValues.Length; weatherIndex++)
            {
                expectedWeatherStates.Add(
                    (DaggerfallWorkshop.Game.Weather.WeatherType)weatherTypeValues.GetValue(weatherIndex));
            }
            Assert.That(new HashSet<DaggerfallWorkshop.Game.Weather.WeatherType>(weatherStates),
                Is.EquivalentTo(expectedWeatherStates),
                "The raster matrix must exercise each distinct stock weather outcome exactly once.");

            GameObject root = null;
            Camera camera = null;
            Mesh generatedBillboardMesh = null;
            TextureFile activeTextureFile = null;
            Texture2D activeAlbedo = null;
            Texture2D readback = null;
            Texture2D comparisonWeather = null;
            Texture2D comparisonNight = null;
            Material stockMaterial = null;
            Material rkMaterial = null;
            RenderTexture target = null;
            DaggerfallWorkshop.Game.WeatherManager weatherManager = null;
            DaggerfallWorkshop.Game.WeatherManager.FogSettings[] resolvedWeatherFogSettings =
                new DaggerfallWorkshop.Game.WeatherManager.FogSettings[weatherStates.Length];
            RenderTexture previousActiveTarget = RenderTexture.active;
            UnityEngine.Random.State previousRandomState = UnityEngine.Random.state;

            UnityEngine.Rendering.AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousAmbientLight = RenderSettings.ambientLight;
            float previousAmbientIntensity = RenderSettings.ambientIntensity;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            Color previousFogColor = RenderSettings.fogColor;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Light previousSun = RenderSettings.sun;
            int previousPixelLightCount = QualitySettings.pixelLightCount;

            try
            {
                QualitySettings.pixelLightCount = 0;
                root = new GameObject("CodexAllArena2NatureArchiveRaster");
                root.hideFlags = HideFlags.HideAndDontSave;

                GameObject weatherSettingsObject = new GameObject("Stock Weather Settings");
                weatherSettingsObject.SetActive(false);
                weatherSettingsObject.transform.SetParent(root.transform, false);
                weatherManager = weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.WeatherManager>();
                weatherManager.PlayerWeather =
                    weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.PlayerWeather>();
                weatherManager.DaggerfallSky = null;
                for (int weatherIndex = 0; weatherIndex < weatherStates.Length; weatherIndex++)
                {
                    DaggerfallWorkshop.Game.Weather.WeatherType weather = weatherStates[weatherIndex];
                    weatherManager.SetWeather(weather);
                    DaggerfallWorkshop.Game.WeatherManager.FogSettings expectedFog =
                        GetExpectedExteriorWeatherFogSettings(weatherManager, weather);
                    AssertWeatherFogSettingsApplied(weatherManager, expectedFog, weather.ToString());
                    resolvedWeatherFogSettings[weatherIndex] = expectedFog;
                }

                GameObject cameraObject = new GameObject("Capture Camera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 0.5f, -5f);
                cameraObject.layer = testLayer;
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.renderingPath = RenderingPath.Forward;
                camera.orthographic = false;
                camera.aspect = 1f;
                camera.fieldOfView = 2f * Mathf.Atan(0.575f / 5f) * Mathf.Rad2Deg;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.82f, 0.05f, 0.72f, 1f);
                camera.cullingMask = testLayerMask;
                camera.useOcclusionCulling = false;

                GameObject billboardObject = new GameObject("Nature Corpus Billboards");
                billboardObject.transform.SetParent(root.transform, false);
                billboardObject.layer = testLayer;
                MeshFilter billboardFilter = billboardObject.AddComponent<MeshFilter>();
                MeshRenderer billboardRenderer = billboardObject.AddComponent<MeshRenderer>();
                generatedBillboardMesh = CreateBatchLayoutBillboardMesh(
                    Vector2.one,
                    new Rect(0f, 0f, 1f, 1f));
                Assert.That(generatedBillboardMesh, Is.Not.Null,
                    "The stock billboard batch tangent-layout mesh could not be created.");
                billboardFilter.sharedMesh = generatedBillboardMesh;
                billboardRenderer.receiveShadows = false;
                billboardRenderer.shadowCastingMode = ShadowCastingMode.Off;

                stockMaterial = new Material(stockShader);
                stockMaterial.name = "Stock Nature Corpus Raster Material";
                stockMaterial.color = Color.white;
                stockMaterial.SetFloat("_Cutoff", 0.5f);
                stockMaterial.SetVector("_UpVector", new Vector4(0f, 1f, 0f, 0f));
                rkMaterial = new Material(rkShader);
                rkMaterial.name = "RK Nature Corpus Raster Material";
                rkMaterial.color = Color.white;
                rkMaterial.SetFloat("_Cutoff", 0.5f);
                rkMaterial.SetVector("_UpVector", new Vector4(0f, 1f, 0f, 0f));

                target = new RenderTexture(
                    captureSize,
                    captureSize,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                target.name = "All Nature Archive Raster Target";
                target.Create();
                camera.targetTexture = target;
                readback = new Texture2D(captureSize, captureSize, TextureFormat.RGBA32, false);
                readback.name = "All Nature Archive Raster Readback";

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientIntensity = 1f;
                Color dayAmbient = new Color(0.16f, 0.19f, 0.12f, 1f);
                Color dayFogColor = new Color(0.29f, 0.37f, 0.45f, 1f);
                RenderSettings.ambientLight = dayAmbient;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = dayFogColor;
                RenderSettings.fogStartDistance = 3f;
                RenderSettings.fogEndDistance = 7f;

                Light sun = CreateRasterLight(root.transform, "Sun", LightType.Directional, testLayerMask);
                sun.color = new Color(1f, 0.94f, 0.82f, 1f);
                sun.intensity = 0.72f;
                sun.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
                RenderSettings.sun = sun;

                Light[] pointLights = new Light[4];
                pointLights[0] = CreateRasterLight(root.transform, "Point 0", LightType.Point, testLayerMask);
                pointLights[1] = CreateRasterLight(root.transform, "Point 1", LightType.Point, testLayerMask);
                pointLights[2] = CreateRasterLight(root.transform, "Point 2", LightType.Point, testLayerMask);
                pointLights[3] = CreateRasterLight(root.transform, "Point 3", LightType.Point, testLayerMask);
                pointLights[0].transform.localPosition = new Vector3(-0.7f, -0.2f, -2f);
                pointLights[1].transform.localPosition = new Vector3(0.65f, 0.45f, -2f);
                pointLights[2].transform.localPosition = new Vector3(-0.35f, 0.8f, -2f);
                pointLights[3].transform.localPosition = new Vector3(0.35f, -0.75f, -2f);
                for (int i = 0; i < pointLights.Length; i++)
                {
                    pointLights[i].range = 6f;
                    pointLights[i].intensity = 0.25f + 0.05f * i;
                    pointLights[i].renderMode = LightRenderMode.ForceVertex;
                }

                int weatherSheetWidth = captureSize * 2 * weatherStates.Length;
                Color32[] comparisonWeatherPixels =
                    new Color32[archives.Count * captureSize * weatherSheetWidth];
                Color32[] comparisonNightPixels = new Color32[archives.Count * captureSize * captureSize * 2];
                int comparedWeatherStateRecordCount = 0;
                int comparedNightRecordCount = 0;
                for (int archiveIndex = 0; archiveIndex < archives.Count; archiveIndex++)
                {
                    int archive = archives[archiveIndex];
                    string archivePath = Path.Combine(
                        dfUnity.Arena2Path,
                        TextureFile.IndexToFileName(archive));
                    Assert.That(File.Exists(archivePath), Is.True, "Missing stock nature archive " + archivePath);
                    activeTextureFile = new TextureFile(archivePath, FileUsage.UseMemory, true);
                    Assert.That(activeTextureFile.RecordCount, Is.EqualTo(32),
                        string.Format("archive={0} changed the stock nature record domain.", archive));
                    for (int natureRecord = 0; natureRecord < activeTextureFile.RecordCount; natureRecord++)
                    {
                        Assert.That(activeTextureFile.GetFrameCount(natureRecord), Is.EqualTo(1),
                            string.Format("archive={0}; record={1} unexpectedly has multiple frames.", archive, natureRecord));

                        try
                        {
                            GetTextureSettings settings = TextureReader.CreateTextureSettings(
                                archive, natureRecord, 0, 0, 0, false);
                            settings.textureFile = activeTextureFile;
                            settings.sharpen = dfUnity.MaterialReader.Sharpen;
                            GetTextureResults textureResults = dfUnity.MaterialReader.TextureReader.GetTexture2D(
                                settings,
                                dfUnity.MaterialReader.AlphaTextureFormat,
                                DaggerfallWorkshop.Utility.AssetInjection.TextureImport.None);
                            activeAlbedo = textureResults.albedoMap;
                            Assert.That(activeAlbedo, Is.Not.Null,
                                string.Format("Stock Arena2 albedo import failed for archive={0}; record={1}.", archive, natureRecord));
                            activeAlbedo.filterMode = dfUnity.MaterialReader.MainFilterMode;

                            DFSize sourceSize = activeTextureFile.GetSize(natureRecord);
                            float sourceAspect = sourceSize.Height > 0
                                ? (float)sourceSize.Width / sourceSize.Height
                                : 1f;
                            DFSize sourceScale = activeTextureFile.GetScale(natureRecord);
                            float scaledWidth = sourceSize.Width +
                                (int)(sourceSize.Width * (sourceScale.Width / BlocksFile.ScaleDivisor));
                            float scaledHeight = sourceSize.Height +
                                (int)(sourceSize.Height * (sourceScale.Height / BlocksFile.ScaleDivisor));
                            float batchAspect = scaledHeight > 0
                                ? scaledWidth / scaledHeight
                                : sourceAspect;
                            SetBatchLayoutBillboardMesh(
                                generatedBillboardMesh,
                                new Vector2(batchAspect, 1f),
                                new Rect(0f, 0f, 1f, 1f));
                            float framingOrthographicSize = Mathf.Max(
                                0.5f,
                                batchAspect / (2f * camera.aspect)) * 1.15f;
                            camera.fieldOfView = 2f * Mathf.Atan(framingOrthographicSize / 5f) * Mathf.Rad2Deg;
                            stockMaterial.mainTexture = activeAlbedo;
                            rkMaterial.mainTexture = activeAlbedo;

                            sun.intensity = 0.72f;
                            for (int i = 0; i < pointLights.Length; i++)
                                pointLights[i].intensity = 0.25f + 0.05f * i;

                            for (int weatherIndex = 0; weatherIndex < weatherStates.Length; weatherIndex++)
                            {
                                DaggerfallWorkshop.Game.Weather.WeatherType weather = weatherStates[weatherIndex];
                                DaggerfallWorkshop.Game.WeatherManager.FogSettings expectedFog =
                                    resolvedWeatherFogSettings[weatherIndex];
                                weatherManager.SetFog(expectedFog);
                                AssertWeatherFogSettingsApplied(weatherManager, expectedFog, weather.ToString());

                                float captureDistance = GetFogCaptureDistance(expectedFog);
                                cameraObject.transform.localPosition = new Vector3(0f, 0.5f, -captureDistance);
                                camera.farClipPlane = captureDistance * 2f + 1f;
                                camera.fieldOfView = 2f * Mathf.Atan(framingOrthographicSize / captureDistance) * Mathf.Rad2Deg;
                                RenderSettings.ambientLight = dayAmbient;
                                RenderSettings.fog = true;
                                RenderSettings.fogColor = weatherFogColors[weatherIndex];

                                billboardRenderer.sharedMaterial = stockMaterial;
                                Color32[] stockWeather = CaptureRaster(camera, target, readback);
                                billboardRenderer.sharedMaterial = rkMaterial;
                                Color32[] rkWeather = CaptureRaster(camera, target, readback);
                                string stateLabel = string.Format(
                                    "Arena2 archive {0} record {1} stock {2} fog",
                                    archive,
                                    natureRecord,
                                    weather);
                                AssertRasterMatches(stockWeather, rkWeather, stateLabel, 0,
                                    natureRecord == comparisonRecord);
                                comparedWeatherStateRecordCount++;

                                if (natureRecord == comparisonRecord)
                                {
                                    int destinationRow = archiveIndex * captureSize * weatherSheetWidth;
                                    for (int y = 0; y < captureSize; y++)
                                    {
                                        int sourceRow = y * captureSize;
                                        int destinationColumn = weatherIndex * captureSize * 2;
                                        int destination = destinationRow + y * weatherSheetWidth + destinationColumn;
                                        for (int x = 0; x < captureSize; x++)
                                        {
                                            comparisonWeatherPixels[destination + x] = stockWeather[sourceRow + x];
                                            comparisonWeatherPixels[destination + captureSize + x] = rkWeather[sourceRow + x];
                                        }
                                    }
                                }
                            }

                            cameraObject.transform.localPosition = new Vector3(0f, 0.5f, -5f);
                            camera.farClipPlane = 20f;
                            camera.fieldOfView = 2f * Mathf.Atan(0.575f / 5f) * Mathf.Rad2Deg;
                            RenderSettings.ambientLight = new Color(0.004f, 0.006f, 0.004f, 1f);
                            RenderSettings.fog = false;
                            sun.intensity = 0f;
                            for (int i = 0; i < pointLights.Length; i++)
                                pointLights[i].intensity = 0.9f + 0.1f * i;

                            billboardRenderer.sharedMaterial = stockMaterial;
                            Color32[] stockNight = CaptureRaster(camera, target, readback);
                            billboardRenderer.sharedMaterial = rkMaterial;
                            Color32[] rkNight = CaptureRaster(camera, target, readback);
                            AssertRasterMatches(
                                stockNight,
                                rkNight,
                                string.Format("Arena2 archive {0} record {1} point-lit night", archive, natureRecord),
                                0,
                                natureRecord == comparisonRecord);
                            comparedNightRecordCount++;

                            if (natureRecord == comparisonRecord)
                            {
                                int archivePixelOffset = archiveIndex * captureSize * captureSize * 2;
                                for (int y = 0; y < captureSize; y++)
                                {
                                    int sourceRow = y * captureSize;
                                    int destinationRow = archivePixelOffset + y * captureSize * 2;
                                    for (int x = 0; x < captureSize; x++)
                                    {
                                        comparisonNightPixels[destinationRow + x] = stockNight[sourceRow + x];
                                        comparisonNightPixels[destinationRow + captureSize + x] = rkNight[sourceRow + x];
                                    }
                                }
                            }
                        }
                        finally
                        {
                            billboardRenderer.sharedMaterial = null;
                            stockMaterial.mainTexture = null;
                            rkMaterial.mainTexture = null;
                            if (activeAlbedo != null)
                            {
                                UnityEngine.Object.DestroyImmediate(activeAlbedo);
                                activeAlbedo = null;
                            }
                        }
                    }

                    CloseTextureFile(activeTextureFile);
                    Assert.That(activeTextureFile.FilePath, Is.Empty,
                        "The source archive memory buffer must be released before loading the next archive.");
                    activeTextureFile = null;
                    GC.Collect();
                }
                Assert.That(comparedWeatherStateRecordCount, Is.EqualTo(archives.Count * 32 * weatherStates.Length),
                    "Every record in all stock nature archives must be raster-compared for every distinct stock weather state.");
                Assert.That(comparedNightRecordCount, Is.EqualTo(12 * 32),
                    "Every record in all stock nature archives must be raster-compared in point-lit night.");

                comparisonWeather = new Texture2D(
                    weatherSheetWidth,
                    captureSize * archives.Count,
                    TextureFormat.RGBA32,
                    false);
                comparisonWeather.name = "All Nature Archives Stock RK Weather Comparison";
                comparisonWeather.SetPixels32(comparisonWeatherPixels);
                comparisonWeather.Apply(false, false);
                string weatherCapturePath = Path.Combine(
                    Path.GetTempPath(),
                    "DaggerfallUnity_RK3326_BatchNature_AllArchives_R9_AllWeatherStates.png");
                File.WriteAllBytes(weatherCapturePath, comparisonWeather.EncodeToPNG());

                comparisonNight = new Texture2D(captureSize * 2, captureSize * archives.Count, TextureFormat.RGBA32, false);
                comparisonNight.name = "All Nature Archives Stock RK Point Lit Night Comparison";
                comparisonNight.SetPixels32(comparisonNightPixels);
                comparisonNight.Apply(false, false);
                string nightCapturePath = Path.Combine(
                    Path.GetTempPath(),
                    "DaggerfallUnity_RK3326_BatchNature_AllArchives_R9_PointLitNight.png");
                File.WriteAllBytes(nightCapturePath, comparisonNight.EncodeToPNG());
                TestContext.WriteLine(string.Format(
                    "Compared stock-versus-RK batch shaders for {0} archive-record-weather combinations and {1} archive-record point-lit-night combinations across archives {2}; the sheets show record {3}, grouped by stock weather state with stock left and RK3326 right; weather={4}; night={5}",
                    comparedWeatherStateRecordCount,
                    comparedNightRecordCount,
                    string.Join(",", archives),
                    comparisonRecord,
                    weatherCapturePath,
                    nightCapturePath));
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;
                RenderTexture.active = previousActiveTarget;
                UnityEngine.Random.state = previousRandomState;

                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.ambientIntensity = previousAmbientIntensity;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.sun = previousSun;
                QualitySettings.pixelLightCount = previousPixelLightCount;

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                if (root != null)
                {
                    if (generatedBillboardMesh == null)
                    {
                        MeshFilter orphanedMeshFilter = root.GetComponentInChildren<MeshFilter>(true);
                        if (orphanedMeshFilter != null)
                            generatedBillboardMesh = orphanedMeshFilter.sharedMesh;
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
                if (generatedBillboardMesh != null && !EditorUtility.IsPersistent(generatedBillboardMesh))
                    UnityEngine.Object.DestroyImmediate(generatedBillboardMesh);
                if (activeAlbedo != null)
                    UnityEngine.Object.DestroyImmediate(activeAlbedo);
                if (activeTextureFile != null)
                    CloseTextureFile(activeTextureFile);
                if (stockMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockMaterial);
                if (rkMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkMaterial);
                if (comparisonWeather != null)
                    UnityEngine.Object.DestroyImmediate(comparisonWeather);
                if (comparisonNight != null)
                    UnityEngine.Object.DestroyImmediate(comparisonNight);
            }
        }

        [Test]
        public void RKNatureFogRasterMatchesStockAcrossAllDaySkyFilesFramesAndWeatherOutcomes()
        {
            const int captureSize = 128;
            const int testLayer = 31;
            const int testLayerMask = 1 << testLayer;
            const int comparisonArchive = 504;
            const int comparisonRecord = 9;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null &&
                dfUnity.ContentReader.IsReady && dfUnity.MaterialReader != null &&
                dfUnity.MaterialReader.TextureReader != null && dfUnity.MeshReader != null,
                Is.True,
                "The stock Arena2 texture and mesh readers must be ready for sky parity.");
            Assert.That(dfUnity.Arena2Path, Is.Not.Null,
                "The stock Arena2 path must be configured before sky parity can run.");
            Assert.That(dfUnity.Arena2Path, Is.Not.Empty,
                "The stock Arena2 path must be configured before sky parity can run.");

            Shader stockShader = Shader.Find("Daggerfall/BillboardBatchNoShadows");
            Shader rkShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardBatchShaderName);
            Assert.That(stockShader, Is.Not.Null, "The stock no-shadows batch shader must be available.");
            Assert.That(rkShader, Is.Not.Null, "The RK3326 batch shader must be available.");
            string batchSource = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            StringAssert.Contains("normal[index] = new float3(0, 0.707106781187f, 0.707106781187f)", batchSource);
            StringAssert.Contains("tangent[offset] = new float4(s.x, s.y, 0, 1);", batchSource);
            StringAssert.Contains("tangent[offset + 1] = new float4(s.x, s.y, 1, 1);", batchSource);
            StringAssert.Contains("tangent[offset + 2] = new float4(s.x, s.y, 0, 0);", batchSource);
            StringAssert.Contains("tangent[offset + 3] = new float4(s.x, s.y, 1, 0);", batchSource);
            StringAssert.Contains("uv[offset] = new float2(rect.x, rect.yMax);", batchSource);
            StringAssert.Contains("uv[offset + 1] = new float2(rect.xMax, rect.yMax);", batchSource);
            StringAssert.Contains("uv[offset + 2] = new float2(rect.x, rect.y);", batchSource);
            StringAssert.Contains("uv[offset + 3] = new float2(rect.xMax, rect.y);", batchSource);

            Array climates = Enum.GetValues(typeof(MapsFile.Climates));
            Array seasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            DaggerfallWorkshop.WeatherStyle[] styles =
            {
                DaggerfallWorkshop.WeatherStyle.Normal,
                DaggerfallWorkshop.WeatherStyle.Rain1,
                DaggerfallWorkshop.WeatherStyle.Rain2,
                DaggerfallWorkshop.WeatherStyle.Snow1,
                DaggerfallWorkshop.WeatherStyle.Snow2,
            };
            HashSet<DaggerfallWorkshop.WeatherStyle> stockWeatherStyles = new HashSet<DaggerfallWorkshop.WeatherStyle>();
            foreach (DaggerfallWorkshop.WeatherStyle style in
                (DaggerfallWorkshop.WeatherStyle[])Enum.GetValues(typeof(DaggerfallWorkshop.WeatherStyle)))
                stockWeatherStyles.Add(style);
            Assert.That(stockWeatherStyles, Is.EquivalentTo(styles),
                "The stock sky-style enum changed; re-audit daytime index and nighttime sky suppression.");
            HashSet<int> supportedSkyIndices = new HashSet<int>();
            for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
            {
                MapsFile.Climates climate = (MapsFile.Climates)climates.GetValue(climateIndex);
                DFLocation.ClimateSettings climateSettings = MapsFile.GetWorldClimateSettings((int)climate);
                for (int seasonIndex = 0; seasonIndex < seasons.Length; seasonIndex++)
                {
                    DaggerfallDateTime.Seasons season =
                        (DaggerfallDateTime.Seasons)seasons.GetValue(seasonIndex);
                    supportedSkyIndices.Add(climateSettings.SkyBase + (int)season);
                }
                for (int styleIndex = 1; styleIndex < styles.Length; styleIndex++)
                    supportedSkyIndices.Add(climateSettings.SkyBase + (int)styles[styleIndex]);
            }
            Assert.That(supportedSkyIndices, Is.EquivalentTo(new int[]
            {
                0, 1, 2, 3, 4, 5, 6, 7,
                8, 9, 10, 11, 12, 13, 14, 15,
                16, 17, 18, 19, 20, 21, 22, 23,
                24, 25, 26, 27, 28, 29, 30, 31,
            }),
                "The stock climate/season/weather-style mapping changed; re-audit the complete daytime sky-index domain.");

            DaggerfallWorkshop.Game.Weather.WeatherType[] weatherStates =
            {
                DaggerfallWorkshop.Game.Weather.WeatherType.Sunny,
                DaggerfallWorkshop.Game.Weather.WeatherType.Cloudy,
                DaggerfallWorkshop.Game.Weather.WeatherType.Overcast,
                DaggerfallWorkshop.Game.Weather.WeatherType.Fog,
                DaggerfallWorkshop.Game.Weather.WeatherType.Rain,
                DaggerfallWorkshop.Game.Weather.WeatherType.Thunder,
                DaggerfallWorkshop.Game.Weather.WeatherType.Snow,
            };
            HashSet<DaggerfallWorkshop.Game.Weather.WeatherType> stockWeatherStates =
                new HashSet<DaggerfallWorkshop.Game.Weather.WeatherType>();
            foreach (DaggerfallWorkshop.Game.Weather.WeatherType weather in
                (DaggerfallWorkshop.Game.Weather.WeatherType[])Enum.GetValues(
                    typeof(DaggerfallWorkshop.Game.Weather.WeatherType)))
                stockWeatherStates.Add(weather);
            Assert.That(stockWeatherStates, Is.EquivalentTo(weatherStates),
                "The stock weather enum added a distinct state; re-audit nature fog and lighting inputs.");

            GameObject root = null;
            Camera camera = null;
            Mesh generatedBillboardMesh = null;
            RenderTexture target = null;
            Texture2D readback = null;
            Texture2D comparisonSheet = null;
            TextureFile natureTextureFile = null;
            SkyFile activeSkyFile = null;
            Texture2D activeAlbedo = null;
            Material stockMaterial = null;
            Material rkMaterial = null;
            DaggerfallWorkshop.Game.WeatherManager weatherManager = null;
            DaggerfallWorkshop.Game.WeatherManager.FogSettings[] fogByWeather =
                new DaggerfallWorkshop.Game.WeatherManager.FogSettings[weatherStates.Length];
            RenderTexture previousActiveTarget = RenderTexture.active;
            UnityEngine.Random.State previousRandomState = UnityEngine.Random.state;

            UnityEngine.Rendering.AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousAmbientLight = RenderSettings.ambientLight;
            float previousAmbientIntensity = RenderSettings.ambientIntensity;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            Color previousFogColor = RenderSettings.fogColor;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Light previousSun = RenderSettings.sun;
            int previousPixelLightCount = QualitySettings.pixelLightCount;

            try
            {
                QualitySettings.pixelLightCount = 0;
                string naturePath = Path.Combine(
                    dfUnity.Arena2Path,
                    TextureFile.IndexToFileName(comparisonArchive));
                Assert.That(File.Exists(naturePath), Is.True, "Missing stock nature archive " + naturePath);
                natureTextureFile = new TextureFile(naturePath, FileUsage.UseMemory, true);
                Assert.That(natureTextureFile.RecordCount, Is.EqualTo(32),
                    "The selected stock nature archive changed its record domain.");
                Assert.That(natureTextureFile.GetFrameCount(comparisonRecord), Is.EqualTo(1),
                    "The selected stock nature source record must stay a single frame.");
                GetTextureSettings textureSettings = TextureReader.CreateTextureSettings(
                    comparisonArchive, comparisonRecord, 0, 0, 0, false);
                textureSettings.textureFile = natureTextureFile;
                textureSettings.sharpen = dfUnity.MaterialReader.Sharpen;
                GetTextureResults textureResults = dfUnity.MaterialReader.TextureReader.GetTexture2D(
                    textureSettings,
                    dfUnity.MaterialReader.AlphaTextureFormat,
                    DaggerfallWorkshop.Utility.AssetInjection.TextureImport.None);
                activeAlbedo = textureResults.albedoMap;
                Assert.That(activeAlbedo, Is.Not.Null,
                    "The selected stock Arena2 nature albedo could not be imported.");
                activeAlbedo.filterMode = dfUnity.MaterialReader.MainFilterMode;
                DFSize natureSize = natureTextureFile.GetSize(comparisonRecord);
                float sourceAspect = natureSize.Height > 0
                    ? (float)natureSize.Width / natureSize.Height
                    : 1f;

                root = new GameObject("CodexActualDaySkyFogParity");
                root.hideFlags = HideFlags.HideAndDontSave;

                GameObject weatherSettingsObject = new GameObject("Stock Weather Fog Settings");
                weatherSettingsObject.SetActive(false);
                weatherSettingsObject.transform.SetParent(root.transform, false);
                weatherManager = weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.WeatherManager>();
                weatherManager.PlayerWeather =
                    weatherSettingsObject.AddComponent<DaggerfallWorkshop.Game.PlayerWeather>();
                weatherManager.DaggerfallSky = null;
                for (int weatherIndex = 0; weatherIndex < weatherStates.Length; weatherIndex++)
                {
                    DaggerfallWorkshop.Game.Weather.WeatherType weather = weatherStates[weatherIndex];
                    weatherManager.SetWeather(weather);
                    DaggerfallWorkshop.Game.WeatherManager.FogSettings expectedFog =
                        GetExpectedExteriorWeatherFogSettings(weatherManager, weather);
                    AssertWeatherFogSettingsApplied(weatherManager, expectedFog, weather.ToString());
                    fogByWeather[weatherIndex] = expectedFog;
                }

                GameObject cameraObject = new GameObject("Actual Sky Fog Capture Camera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 0.5f, -5f);
                cameraObject.layer = testLayer;
                camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.renderingPath = RenderingPath.Forward;
                camera.orthographic = false;
                camera.aspect = 1f;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = testLayerMask;
                camera.useOcclusionCulling = false;

                GameObject billboardObject = new GameObject("Actual Sky Fog Nature Billboard");
                billboardObject.transform.SetParent(root.transform, false);
                billboardObject.layer = testLayer;
                MeshFilter billboardFilter = billboardObject.AddComponent<MeshFilter>();
                MeshRenderer billboardRenderer = billboardObject.AddComponent<MeshRenderer>();
                generatedBillboardMesh = CreateBatchLayoutBillboardMesh(
                    new Vector2(sourceAspect, 1f),
                    new Rect(0f, 0f, 1f, 1f));
                Assert.That(generatedBillboardMesh, Is.Not.Null,
                    "The stock billboard batch tangent layout could not be recreated for the capture.");
                billboardFilter.sharedMesh = generatedBillboardMesh;
                billboardRenderer.receiveShadows = false;
                billboardRenderer.shadowCastingMode = ShadowCastingMode.Off;

                stockMaterial = new Material(stockShader);
                stockMaterial.name = "Stock Actual Sky Fog Material";
                stockMaterial.color = Color.white;
                stockMaterial.SetFloat("_Cutoff", 0.5f);
                stockMaterial.SetVector("_UpVector", new Vector4(0f, 1f, 0f, 0f));
                rkMaterial = new Material(rkShader);
                rkMaterial.name = "RK Actual Sky Fog Batch Material";
                rkMaterial.color = Color.white;
                rkMaterial.SetFloat("_Cutoff", 0.5f);
                rkMaterial.SetVector("_UpVector", new Vector4(0f, 1f, 0f, 0f));

                stockMaterial.mainTexture = activeAlbedo;
                rkMaterial.mainTexture = activeAlbedo;
                target = new RenderTexture(
                    captureSize,
                    captureSize,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                target.name = "Actual Sky Fog Raster Target";
                target.Create();
                camera.targetTexture = target;
                readback = new Texture2D(captureSize, captureSize, TextureFormat.RGBA32, false);
                readback.name = "Actual Sky Fog Raster Readback";

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.ambientLight = new Color(0.16f, 0.19f, 0.12f, 1f);
                Light sun = CreateRasterLight(root.transform, "Actual Sky Fog Sun", LightType.Directional, testLayerMask);
                sun.color = new Color(1f, 0.94f, 0.82f, 1f);
                sun.intensity = 0.72f;
                sun.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
                RenderSettings.sun = sun;

                float framingSize = Mathf.Max(0.5f, sourceAspect / (2f * camera.aspect)) * 1.15f;

                int comparedSkyFrames = 0;
                int comparedWeatherStates = 0;
                HashSet<int> uniqueFogColors = new HashSet<int>();
                int sheetTileWidth = captureSize * 2 * weatherStates.Length;
                Color32[] sheetPixels = new Color32[
                    sheetTileWidth * captureSize * supportedSkyIndices.Count];

                List<int> orderedSkyIndices = new List<int>(supportedSkyIndices);
                orderedSkyIndices.Sort();
                for (int skyIndexPosition = 0; skyIndexPosition < orderedSkyIndices.Count; skyIndexPosition++)
                {
                    int skyIndex = orderedSkyIndices[skyIndexPosition];
                    string skyPath = Path.Combine(dfUnity.Arena2Path, SkyFile.IndexToFileName(skyIndex));
                    Assert.That(File.Exists(skyPath), Is.True,
                        string.Format("Missing stock sky archive for skyIndex={0}: {1}", skyIndex, skyPath));
                    activeSkyFile = new SkyFile(skyPath, FileUsage.UseMemory, true);
                    Assert.That(activeSkyFile.RecordCount, Is.EqualTo(2),
                        string.Format("skyIndex={0} did not open as a stock two-record SKY archive.", skyIndex));
                    Assert.That(activeSkyFile.GetFrameCount(1), Is.EqualTo(32),
                        string.Format("skyIndex={0} changed the stock 32-frame daytime record domain.", skyIndex));

                    for (int frame = 0; frame < 32; frame++)
                    {
                        DFPalette framePalette = activeSkyFile.GetDFPalette(frame);
                        Assert.That(framePalette, Is.Not.Null,
                            string.Format("Missing stock palette for skyIndex={0}; frame={1}.", skyIndex, frame));
                        activeSkyFile.Palette = framePalette;
                        DFBitmap westBitmap = activeSkyFile.GetDFBitmap(1, frame);
                        Assert.That(westBitmap, Is.Not.Null,
                            string.Format("Missing stock west bitmap for skyIndex={0}; frame={1}.", skyIndex, frame));
                        Assert.That(westBitmap.Data, Is.Not.Null,
                            string.Format("Missing stock west bitmap data for skyIndex={0}; frame={1}.", skyIndex, frame));

                        Color32 clearColor = activeSkyFile.GetColor32(1, frame)[0];
                        comparedSkyFrames++;
                        for (int weatherIndex = 0; weatherIndex < weatherStates.Length; weatherIndex++)
                        {
                            DaggerfallWorkshop.Game.Weather.WeatherType weather = weatherStates[weatherIndex];
                            DaggerfallWorkshop.Game.WeatherManager.FogSettings expectedFog =
                                fogByWeather[weatherIndex];
                            weatherManager.SetFog(expectedFog);
                            AssertWeatherFogSettingsApplied(weatherManager, expectedFog,
                                string.Format("skyIndex={0}; frame={1}; weather={2}", skyIndex, frame, weather));

                            Color presentationFogColor = expectedFog.fogMode == FogMode.Exponential &&
                                expectedFog.density > weatherManager.RainyFogSettings.density
                                ? Color.gray
                                : (Color)clearColor;
                            Color32 quantizedColor = presentationFogColor;
                            int colorKey = (quantizedColor.r << 24) | (quantizedColor.g << 16) |
                                (quantizedColor.b << 8) | quantizedColor.a;
                            uniqueFogColors.Add(colorKey);

                            float captureDistance = GetFogCaptureDistance(expectedFog);
                            camera.transform.localPosition = new Vector3(0f, 0.5f, -captureDistance);
                            camera.farClipPlane = captureDistance * 2f + 1f;
                            camera.fieldOfView = 2f * Mathf.Atan(framingSize / captureDistance) * Mathf.Rad2Deg;
                            Color clearColorValue = clearColor;
                            Color stockSkyBackground = (clearColorValue * 0.5f) * 2f;
                            camera.backgroundColor = stockSkyBackground;
                            RenderSettings.fog = true;
                            RenderSettings.fogColor = presentationFogColor;

                            billboardRenderer.sharedMaterial = stockMaterial;
                            Color32[] stockPixels = CaptureRaster(camera, target, readback);
                            billboardRenderer.sharedMaterial = rkMaterial;
                            Color32[] rkPixels = CaptureRaster(camera, target, readback);
                            string stateName = string.Format(
                                "stock SKY{0:00}.DAT west record 1 frame {1}; weather={2}; fogColor=({3},{4},{5})",
                                skyIndex,
                                frame,
                                weather,
                                ((Color32)presentationFogColor).r,
                                ((Color32)presentationFogColor).g,
                                ((Color32)presentationFogColor).b);
                            AssertRasterRgbColorsMatch(stockPixels, rkPixels, stateName, 100);
                            comparedWeatherStates++;

                            if (frame == 0)
                            {
                                int destinationRow = skyIndexPosition * captureSize * sheetTileWidth;
                                int destinationColumn = weatherIndex * captureSize * 2;
                                for (int y = 0; y < captureSize; y++)
                                {
                                    int sourceRow = y * captureSize;
                                    int destination = destinationRow + y * sheetTileWidth + destinationColumn;
                                    for (int x = 0; x < captureSize; x++)
                                    {
                                        sheetPixels[destination + x] = stockPixels[sourceRow + x];
                                        sheetPixels[destination + captureSize + x] = rkPixels[sourceRow + x];
                                    }
                                }
                            }
                        }
                    }

                    CloseSkyFile(activeSkyFile);
                    Assert.That(activeSkyFile.FilePath, Is.Empty,
                        string.Format("SKY{0:00}.DAT memory buffer must close before the next archive.", skyIndex));
                    activeSkyFile = null;
                    GC.Collect();
                }

                Assert.That(comparedSkyFrames, Is.EqualTo(32 * 32),
                    "Every stock day-sky archive frame must contribute its west clear-color input.");
                Assert.That(comparedWeatherStates, Is.EqualTo(32 * 32 * weatherStates.Length),
                    "Every stock day-sky clear-color input must be tested under every stock weather fog outcome.");
                Assert.That(uniqueFogColors.Count, Is.GreaterThan(1),
                    "The real stock sky/weather mapping did not exercise multiple outdoor nature fog colors.");

                comparisonSheet = new Texture2D(
                    sheetTileWidth,
                    captureSize * supportedSkyIndices.Count,
                    TextureFormat.RGBA32,
                    false);
                comparisonSheet.name = "Actual Day Sky Fog Stock RK Comparison";
                comparisonSheet.SetPixels32(sheetPixels);
                comparisonSheet.Apply(false, false);
                string capturePath = Path.Combine(
                    Path.GetTempPath(),
                    "DaggerfallUnity_RK3326_ActualDaySkyFog_SKY00-31_Frame00_AllWeather.png");
                File.WriteAllBytes(capturePath, comparisonSheet.EncodeToPNG());
                TestContext.WriteLine(string.Format(
                    "Compared {0} actual stock SKY archive/frame clear colors and {1} sky-frame/weather combinations using archive={2}; record={3}; unique output fog colors={4}; frame-0 visual sheet (stock then RK per weather)={5}",
                    comparedSkyFrames,
                    comparedWeatherStates,
                    comparisonArchive,
                    comparisonRecord,
                    uniqueFogColors.Count,
                    capturePath));
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;
                RenderTexture.active = previousActiveTarget;
                UnityEngine.Random.state = previousRandomState;

                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.ambientIntensity = previousAmbientIntensity;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.sun = previousSun;
                QualitySettings.pixelLightCount = previousPixelLightCount;

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                if (root != null)
                {
                    if (generatedBillboardMesh == null)
                    {
                        MeshFilter orphanedMeshFilter = root.GetComponentInChildren<MeshFilter>(true);
                        if (orphanedMeshFilter != null)
                            generatedBillboardMesh = orphanedMeshFilter.sharedMesh;
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
                if (generatedBillboardMesh != null && !EditorUtility.IsPersistent(generatedBillboardMesh))
                    UnityEngine.Object.DestroyImmediate(generatedBillboardMesh);
                if (activeSkyFile != null)
                    CloseSkyFile(activeSkyFile);
                if (natureTextureFile != null)
                    CloseTextureFile(natureTextureFile);
                if (activeAlbedo != null)
                    UnityEngine.Object.DestroyImmediate(activeAlbedo);
                if (stockMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockMaterial);
                if (rkMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkMaterial);
                if (comparisonSheet != null)
                    UnityEngine.Object.DestroyImmediate(comparisonSheet);
            }
        }

        [Test]
        public void RKNatureShadersKeepStockDefaultRenderQueueAndRenderType()
        {
            Shader stockStandaloneShader = Shader.Find("Daggerfall/Billboard");
            Shader stockNoShadowBatchShader = Shader.Find("Daggerfall/BillboardBatchNoShadows");
            Shader rkStandaloneShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardShaderName);
            Shader rkBatchShader = Shader.Find(PortableRuntimeV2RK3326Profile.BillboardBatchShaderName);
            Assert.That(stockStandaloneShader, Is.Not.Null);
            Assert.That(stockNoShadowBatchShader, Is.Not.Null);
            Assert.That(rkStandaloneShader, Is.Not.Null);
            Assert.That(rkBatchShader, Is.Not.Null);

            Assert.That(rkStandaloneShader.renderQueue, Is.EqualTo(stockStandaloneShader.renderQueue),
                "Supported standalone nature must use the stock material render queue.");
            Assert.That(rkBatchShader.renderQueue, Is.EqualTo(stockNoShadowBatchShader.renderQueue),
                "The optimized batch is selected only in the no-shadow stock queue state.");

            Material stockStandaloneMaterial = null;
            Material stockBatchMaterial = null;
            Material rkStandaloneMaterial = null;
            Material rkBatchMaterial = null;
            try
            {
                stockStandaloneMaterial = new Material(stockStandaloneShader);
                stockBatchMaterial = new Material(stockNoShadowBatchShader);
                rkStandaloneMaterial = new Material(rkStandaloneShader);
                rkBatchMaterial = new Material(rkBatchShader);

                Assert.That(rkStandaloneMaterial.GetTag("RenderType", false, string.Empty),
                    Is.EqualTo(stockStandaloneMaterial.GetTag("RenderType", false, string.Empty)));
                Assert.That(rkBatchMaterial.GetTag("RenderType", false, string.Empty),
                    Is.EqualTo(stockBatchMaterial.GetTag("RenderType", false, string.Empty)));
            }
            finally
            {
                if (stockStandaloneMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockStandaloneMaterial);
                if (stockBatchMaterial != null)
                    UnityEngine.Object.DestroyImmediate(stockBatchMaterial);
                if (rkStandaloneMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkStandaloneMaterial);
                if (rkBatchMaterial != null)
                    UnityEngine.Object.DestroyImmediate(rkBatchMaterial);
            }
        }

        [Test]
        public void RKNatureBatchFallsBackForUnsupportedStockBatchStates()
        {
            string profile = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            string getBatchShader = ExtractMethod(profile, "public static Shader GetBillboardBatchShader()");
            string shouldUseBatchShader = ExtractMethod(
                profile,
                "public static bool ShouldUseRK3326BillboardBatchShader(");
            string materialReader = ReadSource("Assets/Scripts/MaterialReader.cs");
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string stockShadowShader = ReadSource("Assets/Shaders/DaggerfallBillboardBatch.shader");
            string rkShader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            string rkAtlasSourceShader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326SimpleBillboard.shader");
            int instanceGuard = getBatchShader.IndexOf(
                "if (!profileActive || !DaggerfallUnity.HasInstance)", StringComparison.Ordinal);
            int firstSettingsRead = getBatchShader.IndexOf(
                "DaggerfallUnity.Settings.NatureBillboardShadows", StringComparison.Ordinal);

            Assert.That(instanceGuard, Is.GreaterThanOrEqualTo(0));
            Assert.That(instanceGuard, Is.LessThan(firstSettingsRead),
                "The inactive or uninitialized path must fail back before creating or reading settings.");

            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                false, false, false, true, false), Is.False, "An inactive profile must retain stock billboards.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                true, true, false, true, false), Is.False, "Stock billboard shadow casting must select the stock batch shader.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                true, false, true, true, false), Is.False, "Asset injection must retain the stock content path.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                true, false, false, false, false), Is.False, "An uninitialized DaggerfallUnity must fail back to stock.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                true, false, false, true, true), Is.False, "Generated stock normal maps must select the stock batch shader.");
            Assert.That(PortableRuntimeV2RK3326Profile.ShouldUseRK3326BillboardBatchShader(
                true, false, false, true, false), Is.True, "The default supported RK path must remain enabled.");

            StringAssert.Contains("ShouldUseRK3326BillboardBatchShader(", getBatchShader);
            StringAssert.Contains("DaggerfallUnity.Settings.NatureBillboardShadows", getBatchShader);
            StringAssert.Contains("DaggerfallUnity.Settings.AssetInjection", getBatchShader);
            StringAssert.Contains("DaggerfallUnity.HasInstance", getBatchShader);
            StringAssert.Contains("materialReader.GenerateNormals", getBatchShader);
            StringAssert.Contains("FindSupportedShader(BillboardBatchShaderName)", getBatchShader);
            StringAssert.Contains(
                "return profileActive && !natureBillboardShadows && !assetInjectionEnabled &&",
                shouldUseBatchShader);
            StringAssert.Contains("settings.createNormalMap = GenerateNormals && !useRK3326MaterialShader;", materialReader);
            StringAssert.Contains("if (GenerateNormals && !useRK3326MaterialShader && results.normalMap != null)", materialReader);
            StringAssert.Contains("settings.autoEmission = !useRK3326BillboardShader ||", materialReader);
            StringAssert.Contains("Texture normalMap = material.GetTexture(Uniforms.BumpMap);", batch);
            StringAssert.Contains("normalMap != null && shader != null && shader.name != PortableRuntimeV2RK3326Profile.BillboardBatchShaderName", batch);
            StringAssert.Contains("atlasMaterial.SetTexture(Uniforms.BumpMap, normalMap);", batch);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.GetBillboardShader(archive)", materialReader);
            StringAssert.Contains("[HideInInspector] _BumpMap", rkAtlasSourceShader);
            StringAssert.Contains("_EmissionMap", rkAtlasSourceShader);
            StringAssert.Contains("_EmissionColor", rkAtlasSourceShader);
            StringAssert.Contains("Shader.Find(MaterialReader._DaggerfallBillboardBatchShaderName)", batch);
            StringAssert.Contains("meshRenderer.shadowCastingMode = ShadowCasting;", batch);
            StringAssert.Contains("#pragma surface surf Lambert alphatest:_Cutoff vertex:vert addshadow", stockShadowShader);
            StringAssert.Contains("v.normal = mul((float3x3)UNITY_MATRIX_V, v.normal);", stockShadowShader);
            StringAssert.DoesNotContain("_BumpMap", rkShader,
                "The RK one-pass batch shader does not consume the optional stock generated-normal texture.");
            StringAssert.DoesNotContain("addshadow", rkShader,
                "The RK batch shader does not include the stock shadow-caster pass.");
        }

        [Test]
        public void ConfiguredNatureTextureCorpusCoversEverySelectedRecordAndFrame()
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null && dfUnity.ContentReader.IsReady,
                Is.True, "The configured stock Arena2 corpus must be ready for this global data contract.");

            HashSet<int> archives = new HashSet<int>();
            Array climates = Enum.GetValues(typeof(MapsFile.Climates));
            Array worldSeasons = Enum.GetValues(typeof(DaggerfallDateTime.Seasons));
            for (int climateIndex = 0; climateIndex < climates.Length; climateIndex++)
            {
                DFLocation.ClimateSettings stockClimate = MapsFile.GetWorldClimateSettings(
                    (int)(MapsFile.Climates)climates.GetValue(climateIndex));
                for (int seasonIndex = 0; seasonIndex < worldSeasons.Length; seasonIndex++)
                {
                    archives.Add(ClimateSwaps.GetNatureArchive(
                        stockClimate.NatureSet,
                        (DaggerfallDateTime.Seasons)worldSeasons.GetValue(seasonIndex)));
                }
            }

            Assert.That(archives.Count, Is.EqualTo(12));
            string natureCorpus = Path.Combine(dfUnity.Arena2Path, "TEXTURE.{0:000}");
            foreach (int archive in archives)
            {
                string path = string.Format(natureCorpus, archive);
                Assert.That(File.Exists(path), Is.True, "Missing stock nature archive " + path);

                TextureFile textureFile = new TextureFile(path, FileUsage.UseMemory, true);
                Assert.That(textureFile.RecordCount, Is.EqualTo(32), "Unexpected record domain in " + path);
                for (int record = 0; record < textureFile.RecordCount; record++)
                {
                    Assert.That(textureFile.GetFrameCount(record), Is.EqualTo(1),
                        string.Format("archive={0}; record={1} has an unexpected animation frame count.", archive, record));
                    Assert.That(dfUnity.MaterialReader.TextureReader.IsEmissive(archive, record), Is.False,
                        string.Format("archive={0}; record={1} unexpectedly enters the base nature emission domain.", archive, record));
                }
            }
        }

        [Test]
        public void StockAndOptimizedTerrainPathsShareTheCompleteCandidateDecision()
        {
            string nature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");
            string candidate = ExtractMethod(nature, "private static void ProcessCandidate(");
            string slice = ExtractMethod(nature, "private static void ProcessLayoutSlice(");
            string sync = ExtractMethod(nature, "public virtual void LayoutNature(");
            string budgeted = ExtractMethod(nature, "public IEnumerator LayoutNatureBudgeted(");

            StringAssert.Contains("ProcessCandidate(state, candidateIndex);", slice);
            StringAssert.Contains("ProcessLayoutSlice(state,", sync);
            StringAssert.Contains("ProcessLayoutSlice(state,", budgeted);
            StringAssert.Contains("TerrainHelper.MakeTerrainKey(dfTerrain.MapPixelX, dfTerrain.MapPixelY)", nature);
            StringAssert.Contains("MapsFile.GetWorldClimateSettings(dfTerrain.MapData.worldClimate)", nature);
            StringAssert.Contains("state.dfTerrain.MapData.tilemapSamples[x, y] & 0x3F", candidate);
            StringAssert.Contains("state.terrainData.GetSteepness(", candidate);
            StringAssert.Contains("state.locationRect.Contains(tilePos)", candidate);
            StringAssert.Contains("state.dfTerrain.MapData.heightmapSamples[hy, hx]", candidate);
            StringAssert.Contains("height < state.beachLine", candidate);
            StringAssert.Contains("Random.Range(1, 32)", candidate);
            StringAssert.Contains("state.billboardBatch.AddItemBulk(record, pos)", candidate);
            StringAssert.Contains("state.billboardBatch.AddItem(record, pos);", candidate);
            StringAssert.DoesNotContain("Random.InitState", candidate);
        }

        [Test]
        public void NatureRefreshTransitionsKeepFullAndNewContentOwnershipDistinct()
        {
            string location = ReadSource("Assets/Scripts/Internal/DaggerfallLocation.cs");
            string streaming = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            string update = ExtractMethod(location, "void Update()");
            string applyTimeAndSpace = ExtractMethod(location, "private void ApplyTimeAndSpace()");
            string fullRefresh = ExtractMethod(location, "public void ApplyClimateSettings()");
            string readyFullRefresh = ExtractMethod(location, "public bool TryApplyClimateSettings()");
            string scopedRefresh = ExtractMethod(location, "public void ApplyClimateSettingsForNewContent(");
            string apply = ExtractMethod(location, "private bool ApplyClimateSettingsInternal(");

            StringAssert.Contains("lastSeason != dfUnity.WorldTime.Now.SeasonValue", update);
            StringAssert.Contains("lastCityLightsFlag != dfUnity.WorldTime.Now.IsCityLightsOn", update);
            StringAssert.Contains("ApplyTimeAndSpace();", update);
            StringAssert.Contains("dfUnity.WorldTime.Now.SeasonValue == DaggerfallDateTime.Seasons.Winter", applyTimeAndSpace);
            StringAssert.Contains("WindowTextureStyle = WindowStyle.Night", applyTimeAndSpace);
            StringAssert.Contains("ApplyClimateSettings();", applyTimeAndSpace);
            StringAssert.Contains("TryApplyClimateSettings();", fullRefresh);
            StringAssert.Contains("return ApplyClimateSettingsInternal(transform, true);", readyFullRefresh);
            StringAssert.Contains("if (!ReadyCheck())", apply);
            StringAssert.Contains("return false;", apply);
            StringAssert.Contains("contentRoot == null || contentRoot == transform || !contentRoot.IsChildOf(transform)", scopedRefresh);
            StringAssert.Contains("ApplyClimateSettings();", scopedRefresh);
            StringAssert.DoesNotContain("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", scopedRefresh);
            StringAssert.Contains("ApplyClimateSettingsInternal(contentRoot, false);", scopedRefresh);
            StringAssert.Contains("contentRoot.GetComponentsInChildren<Billboard>()", apply);
            StringAssert.Contains("if (updateSharedNatureBatch)", apply);
            StringAssert.Contains("summary.NatureBillboardBatch.SetMaterial(natureArchive, true);", apply);
            StringAssert.Contains("summary.NatureBillboardBatch.Apply();", apply);
            StringAssert.Contains("streamingNatureBillboardBatch != summary.NatureBillboardBatch", apply);
            StringAssert.Contains("streamingNatureBillboardBatch.SetMaterial(natureArchive, true);", apply);
            StringAssert.Contains("streamingNatureBillboardBatch.Apply();", apply);
            StringAssert.Contains(
                "if (allowYield)\n                                dfLocation.ApplyClimateSettingsForNewContent(go.transform);",
                streaming);
            StringAssert.DoesNotContain(
                "else\n                                    dfLocation.ApplyClimateSettings();",
                streaming);
            StringAssert.Contains("dfLocation.RegisterStreamingNatureBillboardBatch(natureBillboardBatch);", streaming);
            StringAssert.Contains("if (!allowYield)", streaming);
            StringAssert.Contains("if (!dfLocation.TryApplyClimateSettings())", streaming);
            StringAssert.Contains("if (!dfLocation.TryApplyClimateSettings())\n                            natureBillboardBatch.Apply();", streaming);
            StringAssert.Contains("if (allowYield)\n                        natureBillboardBatch.Apply();", streaming);
        }

        [Test]
        public void DisposableLocationRefreshUsesTheStockFullPathWhenNatureExperimentIsOff()
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            Assert.That(dfUnity != null && dfUnity.IsReady && dfUnity.ContentReader != null && dfUnity.ContentReader.IsReady,
                Is.True, "The configured stock Arena2 corpus must be ready for the disposable location transition contract.");
            Assert.That(PortableRuntimeV2RK3326Profile.IsNatureExperimentActive, Is.False,
                "EditMode production-default checks must exercise the stock refresh path.");

            Scene originalActiveScene = SceneManager.GetActiveScene();
            Scene previewScene = default(Scene);
            GameObject locationRoot = null;
            bool previewSceneCreated = false;
            List<Material> disposableBatchMaterials = new List<Material>();
            List<Mesh> disposableMeshes = new List<Mesh>();
            bool previewSceneClosed = true;
            try
            {
                previewScene = EditorSceneManager.NewPreviewScene();
                previewSceneCreated = previewScene.IsValid() && previewScene.isLoaded;
                Assert.That(previewSceneCreated, Is.True, "Unity did not create the disposable Preview Scene.");

                locationRoot = new GameObject("Global Nature Refresh Contract (DISPOSABLE)");
                SceneManager.MoveGameObjectToScene(locationRoot, previewScene);
                DaggerfallLocation location = locationRoot.AddComponent<DaggerfallLocation>();

                GameObject batchObject = CreatePreviewChild("Shared Nature Batch (DISPOSABLE)", locationRoot.transform, previewScene);
                DaggerfallBillboardBatch batch = batchObject.AddComponent<DaggerfallBillboardBatch>();
                batch.RandomStartFrame = false;
                int temperateSummerArchive = ClimateSwaps.GetNatureArchive(
                    ClimateNatureSets.TemperateWoodland, ClimateSeason.Summer);
                SetBatchArchiveAndTrack(batch, temperateSummerArchive, disposableBatchMaterials);
                batch.PrepareLeanLayoutForEditorQualification();
                Assert.That(batch.BeginBulkAdd(), Is.True, "The disposable RK-layout batch did not open its ordered bulk append.");
                Assert.That(batch.AddItemBulk(9, Vector3.zero), Is.True, "The disposable RK-layout batch rejected its nature item.");
                batch.EndBulkAdd();
                batch.Apply();
                CompleteScheduledPublication(batch);
                int expectedMeshDataVersion = batch.MeshDataVersion;
                Assert.That(expectedMeshDataVersion, Is.GreaterThan(0), "The initial shared nature batch did not publish its mesh.");

                GameObject streamingBatchObject = CreatePreviewChild(
                    "Streaming Nature Batch (DISPOSABLE)", locationRoot.transform, previewScene);
                DaggerfallBillboardBatch streamingBatch = streamingBatchObject.AddComponent<DaggerfallBillboardBatch>();
                streamingBatch.RandomStartFrame = false;
                SetBatchArchiveAndTrack(streamingBatch, temperateSummerArchive, disposableBatchMaterials);
                streamingBatch.PrepareLeanLayoutForEditorQualification();
                Assert.That(streamingBatch.BeginBulkAdd(), Is.True,
                    "The disposable StreamingWorld nature batch did not open its ordered bulk append.");
                Assert.That(streamingBatch.AddItemBulk(9, new Vector3(8, 0, 0)), Is.True,
                    "The disposable StreamingWorld nature batch rejected its nature item.");
                streamingBatch.EndBulkAdd();
                streamingBatch.Apply();
                CompleteScheduledPublication(streamingBatch);
                int expectedStreamingMeshDataVersion = streamingBatch.MeshDataVersion;
                Assert.That(expectedStreamingMeshDataVersion, Is.GreaterThan(0),
                    "The initial StreamingWorld nature batch did not publish its mesh.");
                location.RegisterStreamingNatureBillboardBatch(streamingBatch);

                DaggerfallBillboard oldNature = CreateNatureBillboard(
                    "Already Loaded Nature", locationRoot.transform, previewScene, temperateSummerArchive,
                    new Vector3(2, 3, 4));
                DaggerfallBillboard decoration = CreateBillboard(
                    "Non-Nature Decoration", locationRoot.transform, previewScene,
                    TextureReader.LightsTextureArchive, 0, new Vector3(5, 2, 1));
                GameObject newContent = CreatePreviewChild("Newly Streamed RMB Content (DISPOSABLE)", locationRoot.transform, previewScene);
                DaggerfallBillboard newNature = CreateNatureBillboard(
                    "New Nature", newContent.transform, previewScene, temperateSummerArchive,
                    new Vector3(-2, 4, -3));

                DaggerfallLocation.LocationSummary summary = new DaggerfallLocation.LocationSummary
                {
                    Nature = ClimateNatureSets.TemperateWoodland,
                    Climate = ClimateBases.Temperate,
                    NatureBillboardBatch = batch,
                };
                FieldInfo summaryField = typeof(DaggerfallLocation).GetField(
                    "summary", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(summaryField, Is.Not.Null, "DaggerfallLocation summary field changed; re-audit fixture setup.");
                summaryField.SetValue(location, summary);

                AssertNatureIdentity(oldNature, temperateSummerArchive);
                AssertNatureIdentity(newNature, temperateSummerArchive);
                Assert.That(decoration.Summary.FlatType, Is.Not.EqualTo(FlatTypes.Nature));
                Assert.That(decoration.Summary.Archive, Is.EqualTo(TextureReader.LightsTextureArchive));
                AssertBatchIdentity(batch, temperateSummerArchive, expectedMeshDataVersion);
                AssertBatchIdentity(streamingBatch, temperateSummerArchive, expectedStreamingMeshDataVersion);
                Assert.That(CountNatureBillboards(locationRoot.transform), Is.EqualTo(2), "The disposable location fixture must start with exactly two nature billboards.");
                Vector3 oldNatureBase = GetBillboardBasePosition(oldNature);
                Vector3 newNatureBase = GetBillboardBasePosition(newNature);
                Vector3 decorationPosition = decoration.transform.position;

                int stockRefreshBatchVersion = batch.MeshDataVersion;
                int stockRefreshStreamingBatchVersion = streamingBatch.MeshDataVersion;
                int temperateWinterArchive = ClimateSwaps.GetNatureArchive(
                    ClimateNatureSets.TemperateWoodland, ClimateSeason.Winter);
                location.CurrentSeason = ClimateSeason.Winter;
                location.ApplyClimateSettingsForNewContent(newContent.transform);
                CaptureCurrentBatchMaterial(batch, disposableBatchMaterials);
                CaptureCurrentBatchMaterial(streamingBatch, disposableBatchMaterials);

                AssertNatureIdentity(oldNature, temperateSummerArchive);
                AssertNatureIdentity(newNature, temperateWinterArchive);
                AssertBatchIdentity(batch, temperateSummerArchive, expectedMeshDataVersion);
                AssertBatchIdentity(streamingBatch, temperateSummerArchive, expectedStreamingMeshDataVersion);
                Assert.That(batch.MeshDataVersion, Is.EqualTo(stockRefreshBatchVersion),
                    "A scoped new-content refresh must leave the existing stock location batch untouched.");
                Assert.That(streamingBatch.MeshDataVersion, Is.EqualTo(stockRefreshStreamingBatchVersion),
                    "A scoped new-content refresh must leave the separately-owned StreamingWorld batch untouched.");
                AssertVectorNear(GetBillboardBasePosition(oldNature), oldNatureBase, "The stock refresh changed existing nature placement.");
                AssertVectorNear(GetBillboardBasePosition(newNature), newNatureBase, "The stock refresh changed new nature placement.");
                Assert.That(decoration.Summary.Archive, Is.EqualTo(TextureReader.LightsTextureArchive));
                AssertVectorNear(decoration.transform.position, decorationPosition, "The scoped refresh moved non-nature content.");

                ApplyFullLocationRefreshAndAssert(
                    location, batch, streamingBatch, oldNature, newNature, decoration, temperateWinterArchive,
                    ref expectedMeshDataVersion, ref expectedStreamingMeshDataVersion, disposableBatchMaterials);

                location.ClimateUse = LocationClimateUse.Custom;
                location.CurrentNatureSet = ClimateNatureSets.Desert;
                location.CurrentSeason = ClimateSeason.Winter;
                int customDesertArchive = ClimateSwaps.GetNatureArchive(
                    ClimateNatureSets.Desert, ClimateSeason.Winter);
                ApplyFullLocationRefreshAndAssert(
                    location, batch, streamingBatch, oldNature, newNature, decoration, customDesertArchive,
                    ref expectedMeshDataVersion, ref expectedStreamingMeshDataVersion, disposableBatchMaterials);

                location.ClimateUse = LocationClimateUse.Disabled;
                location.CurrentNatureSet = ClimateNatureSets.Mountains;
                location.CurrentSeason = ClimateSeason.Winter;
                ApplyFullLocationRefreshAndAssert(
                    location, batch, streamingBatch, oldNature, newNature, decoration, temperateSummerArchive,
                    ref expectedMeshDataVersion, ref expectedStreamingMeshDataVersion, disposableBatchMaterials);

                location.ClimateUse = LocationClimateUse.UseLocation;
                location.CurrentSeason = ClimateSeason.Summer;
                int invalidScopeBatchVersion = batch.MeshDataVersion;
                int invalidScopeStreamingBatchVersion = streamingBatch.MeshDataVersion;
                location.ApplyClimateSettingsForNewContent(null);
                CaptureCurrentBatchMaterial(batch, disposableBatchMaterials);
                CaptureCurrentBatchMaterial(streamingBatch, disposableBatchMaterials);
                CompleteScheduledPublication(batch);
                CompleteScheduledPublication(streamingBatch);
                expectedMeshDataVersion++;
                expectedStreamingMeshDataVersion++;
                AssertNatureIdentity(oldNature, temperateSummerArchive);
                AssertNatureIdentity(newNature, temperateSummerArchive);
                AssertBatchIdentity(batch, temperateSummerArchive, expectedMeshDataVersion);
                AssertBatchIdentity(streamingBatch, temperateSummerArchive, expectedStreamingMeshDataVersion);
                Assert.That(batch.MeshDataVersion, Is.EqualTo(invalidScopeBatchVersion + 1),
                    "An unprovable new-content scope must take the full shared-batch refresh path.");
                Assert.That(streamingBatch.MeshDataVersion, Is.EqualTo(invalidScopeStreamingBatchVersion + 1),
                    "An unprovable new-content scope must refresh the separately-owned StreamingWorld batch.");

                Assert.That(CountNatureBillboards(locationRoot.transform), Is.EqualTo(2), "Refreshes must neither duplicate nor remove nature billboards.");
                Assert.That(decoration.Summary.Archive, Is.EqualTo(TextureReader.LightsTextureArchive));
                batch.ReadEditorQualificationItem(0,
                    out int batchRecord, out Vector3 batchPosition, out _, out _, out _, out _, out _);
                Assert.That(batchRecord, Is.EqualTo(9), "Refreshes must preserve shared batch record identity.");
                AssertVectorNear(batchPosition, Vector3.zero, "Refreshes must preserve shared batch placement.");
                streamingBatch.ReadEditorQualificationItem(0,
                    out int streamingBatchRecord, out Vector3 streamingBatchPosition, out _, out _, out _, out _, out _);
                Assert.That(streamingBatchRecord, Is.EqualTo(9), "Refreshes must preserve StreamingWorld batch record identity.");
                AssertVectorNear(streamingBatchPosition, new Vector3(8, 0, 0),
                    "Refreshes must preserve StreamingWorld batch placement.");

                foreach (MeshFilter meshFilter in locationRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = meshFilter.sharedMesh;
                    if (mesh != null && !disposableMeshes.Contains(mesh))
                        disposableMeshes.Add(mesh);
                }
            }
            finally
            {
                if (locationRoot != null)
                {
                    foreach (MeshFilter meshFilter in locationRoot.GetComponentsInChildren<MeshFilter>(true))
                    {
                        Mesh mesh = meshFilter.sharedMesh;
                        if (mesh != null && !disposableMeshes.Contains(mesh))
                            disposableMeshes.Add(mesh);
                    }

                    UnityEngine.Object.DestroyImmediate(locationRoot);
                }

                foreach (Mesh mesh in disposableMeshes)
                {
                    if (mesh != null && !EditorUtility.IsPersistent(mesh))
                        UnityEngine.Object.DestroyImmediate(mesh);
                }

                foreach (Material material in disposableBatchMaterials)
                {
                    if (material != null && !EditorUtility.IsPersistent(material))
                        UnityEngine.Object.DestroyImmediate(material);
                }

                if (originalActiveScene.IsValid() && originalActiveScene.isLoaded &&
                    SceneManager.GetActiveScene() != originalActiveScene)
                    Assert.That(SceneManager.SetActiveScene(originalActiveScene), Is.True,
                        "The contract did not restore the previous active scene.");

                if (previewSceneCreated && previewScene.IsValid() && previewScene.isLoaded)
                    previewSceneClosed = EditorSceneManager.ClosePreviewScene(previewScene);
            }

            Assert.That(previewSceneClosed, Is.True, "Unity did not close the disposable Preview Scene.");
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(originalActiveScene), "The contract changed the active scene.");
        }

        [Test]
        public void RKNatureBatchLifecycleRetiresJobsAndKeepsOneIndexedCutoutPass()
        {
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            string onDestroy = ExtractMethod(batch, "void OnDestroy()");

            StringAssert.Contains("Dependency.Complete();", onDestroy);
            StringAssert.Contains("UvAnimationDependency.Complete();", onDestroy);
            StringAssert.Contains("DeallocateUnmanagedMemory();", onDestroy);
            StringAssert.Contains("billboardMesh.SetIndexBufferData(meshIndices", batch);
            StringAssert.Contains("billboardMesh.SetSubMesh(0, new SubMeshDescriptor", batch);
            Assert.That(shader.Split(new[] { "\n        Pass\n" }, StringSplitOptions.None).Length - 1, Is.EqualTo(1));
            StringAssert.DoesNotContain("ForwardAdd", shader);
        }

        private static string ExtractBlock(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing source block: " + startMarker);

            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing source block terminator: " + endMarker);
            return source.Substring(start, end - start);
        }

        private static string ExtractMethod(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing method: " + signature);

            int nextMethod = source.IndexOf("\n        public ", start + signature.Length, StringComparison.Ordinal);
            int nextPrivate = source.IndexOf("\n        private ", start + signature.Length, StringComparison.Ordinal);
            int nextVoid = source.IndexOf("\n        void ", start + signature.Length, StringComparison.Ordinal);
            int end = source.Length;
            if (nextMethod >= 0) end = Math.Min(end, nextMethod);
            if (nextPrivate >= 0) end = Math.Min(end, nextPrivate);
            if (nextVoid >= 0) end = Math.Min(end, nextVoid);
            return source.Substring(start, end - start);
        }

        private static GameObject CreatePreviewChild(string name, Transform parent, Scene previewScene)
        {
            GameObject child = new GameObject(name);
            SceneManager.MoveGameObjectToScene(child, previewScene);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static DaggerfallBillboard CreateNatureBillboard(
            string name, Transform parent, Scene previewScene, int archive, Vector3 localPosition)
        {
            DaggerfallBillboard billboard = CreateBillboard(name, parent, previewScene, archive, 9, localPosition);
            Assert.That(billboard.Summary.FlatType, Is.EqualTo(FlatTypes.Nature));
            return billboard;
        }

        private static DaggerfallBillboard CreateBillboard(
            string name, Transform parent, Scene previewScene, int archive, int record, Vector3 localPosition)
        {
            GameObject billboardObject = CreatePreviewChild(name, parent, previewScene);
            DaggerfallBillboard billboard = billboardObject.AddComponent<DaggerfallBillboard>();
            Material material = billboard.SetMaterial(archive, record);
            Assert.That(material, Is.Not.Null,
                string.Format("Stock billboard material resolution failed for archive={0}; record={1}.", archive, record));
            billboard.transform.localPosition = localPosition;
            return billboard;
        }

        private static void SetBatchArchiveAndTrack(
            DaggerfallBillboardBatch batch, int archive, List<Material> createdMaterials)
        {
            batch.SetMaterial(archive, true);
            CaptureCurrentBatchMaterial(batch, createdMaterials);
            Assert.That(batch.TextureArchive, Is.EqualTo(archive));
        }

        private static void CaptureCurrentBatchMaterial(
            DaggerfallBillboardBatch batch, List<Material> createdMaterials)
        {
            Material material = batch.GetComponent<MeshRenderer>().sharedMaterial;
            if (material != null && !createdMaterials.Contains(material))
                createdMaterials.Add(material);
        }

        private static void CompleteScheduledPublication(DaggerfallBillboardBatch batch)
        {
            MethodInfo push = typeof(DaggerfallBillboardBatch).GetMethod(
                "PushNewMeshData", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(push, Is.Not.Null, "DaggerfallBillboardBatch publication method changed; re-audit the transition contract.");
            push.Invoke(batch, null);
        }

        private static void ApplyFullLocationRefreshAndAssert(
            DaggerfallLocation location,
            DaggerfallBillboardBatch summaryBatch,
            DaggerfallBillboardBatch streamingBatch,
            DaggerfallBillboard oldNature,
            DaggerfallBillboard newNature,
            DaggerfallBillboard decoration,
            int expectedArchive,
            ref int expectedSummaryMeshDataVersion,
            ref int expectedStreamingMeshDataVersion,
            List<Material> createdMaterials)
        {
            location.ApplyClimateSettings();
            CaptureCurrentBatchMaterial(summaryBatch, createdMaterials);
            CaptureCurrentBatchMaterial(streamingBatch, createdMaterials);
            CompleteScheduledPublication(summaryBatch);
            CompleteScheduledPublication(streamingBatch);
            expectedSummaryMeshDataVersion++;
            expectedStreamingMeshDataVersion++;

            AssertNatureIdentity(oldNature, expectedArchive);
            AssertNatureIdentity(newNature, expectedArchive);
            AssertBatchIdentity(summaryBatch, expectedArchive, expectedSummaryMeshDataVersion);
            AssertBatchIdentity(streamingBatch, expectedArchive, expectedStreamingMeshDataVersion);
            Assert.That(decoration.Summary.Archive, Is.EqualTo(TextureReader.LightsTextureArchive));
        }

        private static void AssertNatureIdentity(DaggerfallBillboard billboard, int expectedArchive)
        {
            Assert.That(billboard.Summary.FlatType, Is.EqualTo(FlatTypes.Nature));
            Assert.That(billboard.Summary.Archive, Is.EqualTo(expectedArchive));
            Assert.That(billboard.Summary.Record, Is.EqualTo(9));
            Assert.That(billboard.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.Null);
            Assert.That(billboard.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, Is.Not.Null);
        }

        private static void AssertBatchIdentity(
            DaggerfallBillboardBatch batch, int expectedArchive, int expectedMeshDataVersion)
        {
            Assert.That(batch.TextureArchive, Is.EqualTo(expectedArchive));
            Assert.That(batch.MeshDataVersion, Is.EqualTo(expectedMeshDataVersion));
            Assert.That(batch.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.Null);
            Assert.That(batch.GetComponent<MeshRenderer>().sharedMaterial.mainTexture, Is.Not.Null);
            Assert.That(batch.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            Assert.That(batch.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.EqualTo(4));
        }

        private static int CountNatureBillboards(Transform root)
        {
            int count = 0;
            foreach (Billboard billboard in root.GetComponentsInChildren<Billboard>(true))
            {
                if (billboard.Summary.FlatType == FlatTypes.Nature)
                    count++;
            }
            return count;
        }

        private static Vector3 GetBillboardBasePosition(DaggerfallBillboard billboard)
        {
            Vector3 bottom = billboard.transform.position;
            bottom.y -= billboard.Summary.Size.y / 2f;
            return bottom;
        }

        private static void AssertVectorNear(Vector3 actual, Vector3 expected, string message)
        {
            Assert.That((actual - expected).sqrMagnitude, Is.LessThanOrEqualTo(0.00000001f), message);
        }

        private static Texture2D CreateSyntheticNatureAlbedo()
        {
            const int size = 32;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool stem = x >= 15 && x <= 16 && y >= 3 && y <= 30;
                    bool lowerLeft = y >= 6 && y <= 14 && x >= 4 && x <= 16 && x + y <= 22;
                    bool upperRight = y >= 10 && y <= 19 && x >= 15 && x <= 28 && x - y >= 0;
                    bool lowerLeftLeaf = y >= 17 && y <= 24 && x >= 7 && x <= 17 && x + y <= 35;
                    bool lowerRightLeaf = y >= 20 && y <= 28 && x >= 15 && x <= 26 && x - y >= -7;
                    bool opaque = stem || lowerLeft || upperRight || lowerLeftLeaf || lowerRightLeaf;
                    if (opaque && ((x * 5 + y * 3) % 17 == 0))
                        opaque = false;

                    if (!opaque)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    byte red = (byte)(24 + ((x + y) % 19));
                    byte green = (byte)(105 + ((x * 7 + y * 11) % 91));
                    byte blue = (byte)(18 + ((x * 3 + y * 5) % 23));
                    pixels[y * size + x] = new Color32(red, green, blue, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Light CreateRasterLight(Transform parent, string name, LightType type, int cullingMask)
        {
            GameObject lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);

            Light light = lightObject.AddComponent<Light>();
            light.type = type;
            light.cullingMask = cullingMask;
            light.shadows = LightShadows.None;
            light.color = Color.white;
            light.intensity = type == LightType.Directional ? 0.7f : 0.3f;
            light.range = 6f;
            light.renderMode = type == LightType.Directional
                ? LightRenderMode.ForcePixel
                : LightRenderMode.ForceVertex;
            return light;
        }

        private static Color32[] CaptureRaster(Camera camera, RenderTexture target, Texture2D readback)
        {
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0, false);
                readback.Apply(false, false);
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previousActive;
            }
        }

        private static DaggerfallWorkshop.Game.WeatherManager.FogSettings GetExpectedExteriorWeatherFogSettings(
            DaggerfallWorkshop.Game.WeatherManager weatherManager,
            DaggerfallWorkshop.Game.Weather.WeatherType weather)
        {
            Assert.That(weatherManager, Is.Not.Null);
            switch (weather)
            {
                case DaggerfallWorkshop.Game.Weather.WeatherType.Cloudy:
                case DaggerfallWorkshop.Game.Weather.WeatherType.Sunny:
                    return weatherManager.SunnyFogSettings;
                case DaggerfallWorkshop.Game.Weather.WeatherType.Overcast:
                    return weatherManager.OvercastFogSettings;
                case DaggerfallWorkshop.Game.Weather.WeatherType.Fog:
                    return weatherManager.HeavyFogSettings;
                case DaggerfallWorkshop.Game.Weather.WeatherType.Rain:
                case DaggerfallWorkshop.Game.Weather.WeatherType.Thunder:
                    return weatherManager.RainyFogSettings;
                case DaggerfallWorkshop.Game.Weather.WeatherType.Snow:
                    return weatherManager.SnowyFogSettings;
                default:
                    Assert.Fail("The stock weather enum added an unclassified value: " + weather);
                    return default(DaggerfallWorkshop.Game.WeatherManager.FogSettings);
            }
        }

        private static float GetFogCaptureDistance(
            DaggerfallWorkshop.Game.WeatherManager.FogSettings fogSettings)
        {
            if (fogSettings.fogMode == FogMode.Linear)
            {
                Assert.That(fogSettings.endDistance, Is.GreaterThan(fogSettings.startDistance),
                    "A stock linear nature fog profile must have a positive distance range.");
                return Mathf.Max(5f, (fogSettings.startDistance + fogSettings.endDistance) * 0.5f);
            }

            Assert.That(fogSettings.fogMode == FogMode.Exponential ||
                fogSettings.fogMode == FogMode.ExponentialSquared,
                Is.True,
                "A stock nature fog profile must use linear, exponential, or exponential-squared fog.");
            Assert.That(fogSettings.density, Is.GreaterThan(0f),
                "An exponential stock nature fog profile must have positive density.");
            float opticalDepth = fogSettings.fogMode == FogMode.ExponentialSquared
                ? Mathf.Sqrt(1.5f)
                : 1.5f;
            return Mathf.Max(5f, opticalDepth / fogSettings.density);
        }

        private static void AssertWeatherFogSettingsApplied(
            DaggerfallWorkshop.Game.WeatherManager weatherManager,
            DaggerfallWorkshop.Game.WeatherManager.FogSettings expected,
            string stateName)
        {
            Assert.That(weatherManager, Is.Not.Null);
            Assert.That(RenderSettings.fogMode, Is.EqualTo(expected.fogMode),
                stateName + " did not apply its stock fog mode.");
            Assert.That(RenderSettings.fogDensity, Is.EqualTo(expected.density),
                stateName + " did not apply its stock fog density.");
            Assert.That(RenderSettings.fogStartDistance, Is.EqualTo(expected.startDistance),
                stateName + " did not apply its stock fog start distance.");
            Assert.That(RenderSettings.fogEndDistance, Is.EqualTo(expected.endDistance),
                stateName + " did not apply its stock fog end distance.");

            DaggerfallWorkshop.Game.WeatherManager.FogSettings currentOutdoor =
                weatherManager.currentOutdoorFogSettings;
            Assert.That(currentOutdoor.fogMode, Is.EqualTo(expected.fogMode),
                stateName + " did not become the current outdoor fog state.");
            Assert.That(currentOutdoor.density, Is.EqualTo(expected.density));
            Assert.That(currentOutdoor.startDistance, Is.EqualTo(expected.startDistance));
            Assert.That(currentOutdoor.endDistance, Is.EqualTo(expected.endDistance));
            Assert.That(currentOutdoor.excludeSkybox, Is.EqualTo(expected.excludeSkybox));
        }

        private static Mesh CreateBatchLayoutBillboardMesh(Vector2 size, Rect uvRect)
        {
            Mesh mesh = new Mesh();
            mesh.name = "Daggerfall Billboard Batch Tangent Layout Contract";
            SetBatchLayoutBillboardMesh(mesh, size, uvRect);
            return mesh;
        }

        private static void SetBatchLayoutBillboardMesh(Mesh mesh, Vector2 size, Rect uvRect)
        {
            Vector3 origin = new Vector3(0f, size.y * 0.5f, 0f);
            mesh.vertices = new[] { origin, origin, origin, origin };
            mesh.normals = new[]
            {
                new Vector3(0f, 0.707106781187f, 0.707106781187f),
                new Vector3(0f, 0.707106781187f, 0.707106781187f),
                new Vector3(0f, 0.707106781187f, 0.707106781187f),
                new Vector3(0f, 0.707106781187f, 0.707106781187f),
            };
            mesh.tangents = new[]
            {
                new Vector4(size.x, size.y, 0f, 1f),
                new Vector4(size.x, size.y, 1f, 1f),
                new Vector4(size.x, size.y, 0f, 0f),
                new Vector4(size.x, size.y, 1f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(uvRect.x, uvRect.yMax),
                new Vector2(uvRect.xMax, uvRect.yMax),
                new Vector2(uvRect.x, uvRect.y),
                new Vector2(uvRect.xMax, uvRect.y),
            };
            mesh.SetIndices(new[] { 0, 1, 2, 3, 2, 1 }, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(origin, new Vector3(size.x, size.y, 0.01f));
        }

        private static void AssertRasterMatches(
            Color32[] stock,
            Color32[] rk,
            string stateName,
            int minimumForegroundPixelsExclusive = 100,
            bool writeMetrics = true)
        {
            Assert.That(stock, Is.Not.Null);
            Assert.That(rk, Is.Not.Null);
            Assert.That(rk.Length, Is.EqualTo(stock.Length));

            Color32 stockBackground = stock[0];
            Color32 rkBackground = rk[0];
            Assert.That(Math.Abs(stockBackground.r - rkBackground.r) +
                Math.Abs(stockBackground.g - rkBackground.g) +
                Math.Abs(stockBackground.b - rkBackground.b), Is.LessThanOrEqualTo(2),
                stateName + " changed the camera clear color.");

            int maskMismatch = 0;
            int foregroundPixels = 0;
            int maxChannelDelta = 0;
            long totalRgbDelta = 0;
            for (int i = 0; i < stock.Length; i++)
            {
                bool stockVisible = RgbDistance(stock[i], stockBackground) > 3;
                bool rkVisible = RgbDistance(rk[i], rkBackground) > 3;
                if (stockVisible != rkVisible)
                    maskMismatch++;
                if (stockVisible || rkVisible)
                    foregroundPixels++;

                int redDelta = Math.Abs(stock[i].r - rk[i].r);
                int greenDelta = Math.Abs(stock[i].g - rk[i].g);
                int blueDelta = Math.Abs(stock[i].b - rk[i].b);
                totalRgbDelta += redDelta + greenDelta + blueDelta;
                maxChannelDelta = Math.Max(maxChannelDelta, Math.Max(redDelta, Math.Max(greenDelta, blueDelta)));
            }

            float meanAbsoluteRgb = stock.Length == 0
                ? 0f
                : totalRgbDelta / (stock.Length * 3f * 255f);
            if (writeMetrics)
            {
                TestContext.WriteLine(string.Format(
                    "{0}: foreground={1}, maskMismatch={2}, normalizedRgbMAE={3:F6}, maxChannelDelta={4}",
                    stateName,
                    foregroundPixels,
                    maskMismatch,
                    meanAbsoluteRgb,
                    maxChannelDelta));
            }

            Assert.That(foregroundPixels, Is.GreaterThan(minimumForegroundPixelsExclusive),
                stateName + " rendered no useful billboard pixels.");
            Assert.That(maskMismatch, Is.EqualTo(0), stateName + " changed the cutout mask.");
            Assert.That(maxChannelDelta, Is.LessThanOrEqualTo(2), stateName + " exceeded the one-pass color tolerance.");
        }

        private static void AssertRasterRgbColorsMatch(
            Color32[] stock,
            Color32[] rk,
            string stateName,
            int minimumForegroundPixelsExclusive)
        {
            Assert.That(stock, Is.Not.Null);
            Assert.That(rk, Is.Not.Null);
            Assert.That(rk.Length, Is.EqualTo(stock.Length));

            Color32 stockBackground = stock[0];
            Color32 rkBackground = rk[0];
            Assert.That(Math.Abs(stockBackground.r - rkBackground.r) +
                Math.Abs(stockBackground.g - rkBackground.g) +
                Math.Abs(stockBackground.b - rkBackground.b), Is.LessThanOrEqualTo(2),
                stateName + " changed the stock-sky RGB background.");

            int stockForegroundPixels = 0;
            int rkForegroundPixels = 0;
            int maxChannelDelta = 0;
            int firstColorDifference = -1;
            for (int i = 0; i < stock.Length; i++)
            {
                if (RgbDistance(stock[i], stockBackground) > 3)
                    stockForegroundPixels++;
                if (RgbDistance(rk[i], rkBackground) > 3)
                    rkForegroundPixels++;

                int redDelta = Math.Abs(stock[i].r - rk[i].r);
                int greenDelta = Math.Abs(stock[i].g - rk[i].g);
                int blueDelta = Math.Abs(stock[i].b - rk[i].b);
                int pixelDelta = Math.Max(redDelta, Math.Max(greenDelta, blueDelta));
                maxChannelDelta = Math.Max(maxChannelDelta, pixelDelta);
                if (pixelDelta > 2 && firstColorDifference < 0)
                    firstColorDifference = i;
            }

            Assert.That(stockForegroundPixels, Is.GreaterThan(minimumForegroundPixelsExclusive),
                stateName + " rendered no useful stock billboard pixels.");
            Assert.That(rkForegroundPixels, Is.GreaterThan(minimumForegroundPixelsExclusive),
                stateName + " rendered no useful RK billboard pixels.");
            Assert.That(maxChannelDelta, Is.LessThanOrEqualTo(2),
                stateName + " exceeded the one-pass RGB tolerance at pixel " + firstColorDifference +
                "; stock=" + (firstColorDifference >= 0 ? stock[firstColorDifference].ToString() : "n/a") +
                "; RK=" + (firstColorDifference >= 0 ? rk[firstColorDifference].ToString() : "n/a"));
        }

        private static void AssertRasterRespondsToFog(Color32[] clear, Color32[] fogged, string stateName)
        {
            Assert.That(clear, Is.Not.Null);
            Assert.That(fogged, Is.Not.Null);
            Assert.That(fogged.Length, Is.EqualTo(clear.Length));

            int changedForegroundPixels = 0;
            int maxChannelDelta = 0;
            Color32 clearBackground = clear[0];
            Color32 foggedBackground = fogged[0];
            for (int i = 0; i < clear.Length; i++)
            {
                bool foreground = RgbDistance(clear[i], clearBackground) > 3 ||
                    RgbDistance(fogged[i], foggedBackground) > 3;
                int redDelta = Math.Abs(clear[i].r - fogged[i].r);
                int greenDelta = Math.Abs(clear[i].g - fogged[i].g);
                int blueDelta = Math.Abs(clear[i].b - fogged[i].b);
                int pixelDelta = Math.Max(redDelta, Math.Max(greenDelta, blueDelta));
                if (foreground && pixelDelta > 2)
                    changedForegroundPixels++;
                maxChannelDelta = Math.Max(maxChannelDelta, pixelDelta);
            }

            TestContext.WriteLine(string.Format(
                "{0}: fog-affectedForegroundPixels={1}, maxChannelDelta={2}",
                stateName,
                changedForegroundPixels,
                maxChannelDelta));
            Assert.That(changedForegroundPixels, Is.GreaterThan(10),
                stateName + " did not affect the captured billboard pixels.");
            Assert.That(maxChannelDelta, Is.GreaterThan(2),
                stateName + " did not produce a measurable fog response.");
        }

        private static void CloseTextureFile(TextureFile textureFile)
        {
            if (textureFile == null)
                return;

            FieldInfo managedFileField = typeof(BaseImageFile).GetField(
                "managedFile",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FileProxy managedFile = managedFileField != null
                ? managedFileField.GetValue(textureFile) as FileProxy
                : null;
            if (managedFile != null)
                managedFile.Close();
        }

        private static void CloseSkyFile(SkyFile skyFile)
        {
            if (skyFile == null)
                return;

            FieldInfo managedFileField = typeof(BaseImageFile).GetField(
                "managedFile",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FileProxy managedFile = managedFileField != null
                ? managedFileField.GetValue(skyFile) as FileProxy
                : null;
            if (managedFile != null)
                managedFile.Close();
        }

        private static int RgbDistance(Color32 a, Color32 b)
        {
            return Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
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
