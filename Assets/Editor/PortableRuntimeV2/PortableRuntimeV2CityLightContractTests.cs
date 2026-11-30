#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2CityLightContractTests
    {
        [Test]
        public void CityLightPolicyOnlySuppressesExteriorLocationPointLightsOnTheRKProfile()
        {
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "ShouldEnableAutomatedCityLight",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            bool[][] cases =
            {
                new[] { false, false, false, false },
                new[] { false, false, true, false },
                new[] { false, true, false, false },
                new[] { false, true, true, false },
                new[] { true, false, false, true },
                new[] { true, false, true, true },
                new[] { true, true, false, true },
                new[] { true, true, true, false },
            };

            foreach (bool[] testCase in cases)
            {
                bool enabled = (bool)method.Invoke(null, new object[]
                {
                    testCase[0],
                    testCase[1],
                    testCase[2],
                });

                Assert.That(enabled, Is.EqualTo(testCase[3]),
                    string.Format(
                        "cityLightsOn={0}, exteriorLocationLight={1}, rk3326ProfileActive={2}",
                        testCase[0],
                        testCase[1],
                        testCase[2]));
            }
        }

        [Test]
        public void RKCityLightPolicyKeepsTheStockTimeGateAndSeparateLightBillboardPath()
        {
            string lightSource = ReadSource("Assets/Scripts/Internal/DaggerfallLight.cs");
            string update = ExtractMethod(lightSource, "void Update()");
            string rmbLayout = ReadSource("Assets/Scripts/Utility/RMBLayout.cs");
            string addLights = ExtractMethod(rmbLayout, "public static void AddLights(");

            StringAssert.Contains(
                "dfUnity.Option_AutomateCityLights && myLight != null && !InteriorLight",
                update);
            StringAssert.Contains(
                "GetComponentInParent<DaggerfallLocation>() != null",
                update);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsActive", update);
            StringAssert.Contains("myLight.enabled = shouldEnable;", update);
            StringAssert.DoesNotContain("gameObject.SetActive(", update);
            StringAssert.DoesNotContain("this.enabled =", update);

            int billboard = addLights.IndexOf("billboardBatch.AddItem(obj.TextureRecord, billboardPosition);", StringComparison.Ordinal);
            int pointLight = addLights.IndexOf("AddLight(dfUnity, obj, lightsParent);", StringComparison.Ordinal);
            Assert.That(billboard, Is.GreaterThanOrEqualTo(0));
            Assert.That(pointLight, Is.GreaterThan(billboard));
        }

        [Test]
        public void ExpandedFrustumLightSphereRetainsConservativeEdgeAndFailsOpenForUncertainData()
        {
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "IsSphereWithinExpandedFrustum",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            Plane[] planes =
            {
                new Plane(Vector3.left, new Vector3(1f, 0f, 0f)),
                new Plane(Vector3.right, new Vector3(-1f, 0f, 0f)),
                new Plane(Vector3.down, new Vector3(0f, 1f, 0f)),
                new Plane(Vector3.up, new Vector3(0f, -1f, 0f)),
                new Plane(Vector3.back, new Vector3(0f, 0f, 1f)),
                new Plane(Vector3.forward, new Vector3(0f, 0f, -1f)),
            };

            bool atExpandedEdge = (bool)method.Invoke(null, new object[]
            {
                planes, new Vector3(2.5f, 0f, 0f), 0.5f, 1f,
            });
            bool beyondExpandedEdge = (bool)method.Invoke(null, new object[]
            {
                planes, new Vector3(2.501f, 0f, 0f), 0.5f, 1f,
            });
            bool uncertainFrustum = (bool)method.Invoke(null, new object[]
            {
                new Plane[0], new Vector3(100f, 0f, 0f), 0.5f, 1f,
            });

            Assert.That(atExpandedEdge, Is.True);
            Assert.That(beyondExpandedEdge, Is.False);
            Assert.That(uncertainFrustum, Is.True);
        }

        [Test]
        public void FrustumRetirementKeepsAnEnabledLightForTwelveOutsideFrames()
        {
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "ShouldRetainExteriorPointLightAfterFrustumMiss",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            int outsideFrames = 0;

            for (int frame = 0; frame < 12; frame++)
            {
                object[] args = { false, true, outsideFrames };
                bool retained = (bool)method.Invoke(null, args);
                outsideFrames = (int)args[2];
                Assert.That(retained, Is.True, "retired before hysteresis frame " + (frame + 1));
            }

            object[] retirementArgs = { false, true, outsideFrames };
            bool retired = (bool)method.Invoke(null, retirementArgs);
            outsideFrames = (int)retirementArgs[2];
            Assert.That(retired, Is.False);
            Assert.That(outsideFrames, Is.EqualTo(0));

            object[] reentryArgs = { true, false, outsideFrames };
            bool enabledOnReentry = (bool)method.Invoke(null, reentryArgs);
            Assert.That(enabledOnReentry, Is.True);
            Assert.That((int)reentryArgs[2], Is.EqualTo(0));
        }

        [Test]
        public void ExplicitQualificationLightSetEnablesOnlySelectedExteriorLights()
        {
            GameObject selectedObject = new GameObject("Selected Exterior Point Light");
            GameObject unselectedObject = new GameObject("Unselected Exterior Point Light");
            try
            {
                Light selected = selectedObject.AddComponent<Light>();
                Light unselected = unselectedObject.AddComponent<Light>();
                MethodInfo policy = typeof(DaggerfallLight).GetMethod(
                    "ShouldEnableRK3326ExteriorPointLight",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(policy, Is.Not.Null);

                DaggerfallLight.SetExteriorPointLightQualificationTargetSet(new[] { selected });
                bool selectedEnabled = (bool)policy.Invoke(
                    selectedObject.AddComponent<DaggerfallLight>(),
                    new object[] { selected });
                bool unselectedEnabled = (bool)policy.Invoke(
                    unselectedObject.AddComponent<DaggerfallLight>(),
                    new object[] { unselected });

                Assert.That(selectedEnabled, Is.True);
                Assert.That(unselectedEnabled, Is.False);
            }
            finally
            {
                DaggerfallLight.SetExteriorPointLightQualificationMode(
                    DaggerfallLight.ExteriorPointLightQualificationMode.Production);
                UnityEngine.Object.DestroyImmediate(selectedObject);
                UnityEngine.Object.DestroyImmediate(unselectedObject);
            }
        }

        [Test]
        public void ProductionExteriorPointLightPolicyUsesTheMeasuredNearestTwelveCap()
        {
            string source = ReadSource("Assets/Scripts/Internal/DaggerfallLight.cs");

            StringAssert.Contains("private const int ExteriorPointLightProductionCap = 12;", source);
            StringAssert.Contains(
                "private const int ProductionExteriorPointLightPolicy = ExteriorPointLightsBoundedNearestCapPolicy;",
                source);
            StringAssert.Contains("BoundedNearest12 = ExteriorPointLightsBoundedNearestCapPolicy", source);
            StringAssert.Contains("case ExteriorPointLightsBoundedNearestCapPolicy:", source);
        }

        [Test]
        public void ReleaseProductionDefaultSelectsDistantOnlyForTheRK3326Profile()
        {
            Type modeType = typeof(DaggerfallLight).Assembly.GetType(
                "DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes");
            Assert.That(modeType, Is.Not.Null);
            MethodInfo getDefaultMode = modeType.GetMethod(
                "GetProductionDefaultMode",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(getDefaultMode, Is.Not.Null);
            Assert.AreEqual("DISTANT", getDefaultMode.Invoke(null, new object[] { true }).ToString());
            Assert.AreEqual("BASELINE", getDefaultMode.Invoke(null, new object[] { false }).ToString());

            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorStreetLightModes.cs");
            string update = ExtractMethod(source, "private void Update()");
            StringAssert.Contains(
                "#if !UNITY_EDITOR && !DEVELOPMENT_BUILD && !PORTABLE_RUNTIME_V2_ISOLATION",
                update);
            StringAssert.Contains("if (PortableRuntimeV2RK3326Profile.IsActive)", update);
            StringAssert.Contains("SetMode(GetProductionDefaultMode(true));", update);
            StringAssert.Contains(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION",
                source,
                "diagnostic mode cycling and the citylights command must be absent from production Release");
        }

        [Test]
        public void DistantPayloadUsesTheSharedChangeAwarePublisher()
        {
            string modeSource = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorStreetLightModes.cs");
            string publish = ExtractMethod(modeSource, "private void PublishPayload()");
            string clear = ExtractMethod(modeSource, "private void ClearPayload()");
            StringAssert.Contains(
                "DaggerfallLight.PublishExteriorPointLightShaderPayloadIfChanged(",
                publish);
            StringAssert.DoesNotContain("Shader.SetGlobalVectorArray", publish);
            StringAssert.Contains(
                "DaggerfallLight.PublishExteriorPointLightShaderPayloadIfChanged(",
                clear);
            StringAssert.DoesNotContain("Shader.SetGlobalVectorArray", clear);

            string lightSource = ReadSource("Assets/Scripts/Internal/DaggerfallLight.cs");
            string legacyPublish = ExtractMethod(
                lightSource,
                "private static bool PublishExteriorPointLightShaderSelection()");
            string legacyClear = ExtractMethod(
                lightSource,
                "private static void ClearExteriorPointLightShaderSelection()");
            StringAssert.Contains("IsDistanceAnglePayloadOwner", legacyPublish);
            StringAssert.Contains("IsDistanceAnglePayloadOwner", legacyClear);
        }

        [Test]
        public void SharedPayloadPublisherUploadsOnlyChangedDistanceAngleContents()
        {
            ExteriorPointLightStateSnapshot state = new ExteriorPointLightStateSnapshot();
            try
            {
                MethodInfo invalidate = typeof(DaggerfallLight).GetMethod(
                    "InvalidateExteriorPointLightShaderPublication",
                    BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo publish = typeof(DaggerfallLight).GetMethod(
                    "PublishExteriorPointLightShaderPayloadIfChanged",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(invalidate, Is.Not.Null);
                Assert.That(publish, Is.Not.Null);
                invalidate.Invoke(null, null);

                Vector4[] positionRanges = new Vector4[12];
                Vector4[] colors = new Vector4[12];
                positionRanges[0] = new Vector4(12f, -3f, 8f, 22f);
                colors[0] = new Vector4(0.8f, 0.4f, 0.2f, 17.5f);

                Assert.IsTrue((bool)publish.Invoke(
                    null, new object[] { positionRanges, colors, 1 }),
                    "the first valid payload must publish its arrays");
                Assert.IsFalse((bool)publish.Invoke(
                    null, new object[] { positionRanges, colors, 1 }),
                    "stable payload contents must not re-upload the arrays");

                int positionRangeId = (int)GetPrivateStaticField(
                    "exteriorPointLightShaderPositionRangeId");
                int colorId = (int)GetPrivateStaticField("exteriorPointLightShaderColorId");
                int countId = (int)GetPrivateStaticField("exteriorPointLightShaderCountId");
                Assert.AreEqual(positionRanges[0], Shader.GetGlobalVectorArray(positionRangeId)[0]);
                Assert.AreEqual(colors[0], Shader.GetGlobalVectorArray(colorId)[0]);

                colors[0].w = 16.9f;
                Assert.IsTrue((bool)publish.Invoke(
                    null, new object[] { positionRanges, colors, 1 }),
                    "a live animated-range change must publish on the changed frame");

                Assert.IsFalse((bool)publish.Invoke(
                    null, new object[] { positionRanges, colors, 0 }),
                    "zero lights should close the count gate without clearing arrays every frame");
                Assert.AreEqual(0, Shader.GetGlobalInt(countId));
            }
            finally
            {
                state.Restore();
            }
        }

        [Test]
        public void ShaderOnlySuppressesNativeLightsButKeepsTheSameV2PayloadPath()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorStreetLightModes.cs");
            string lightOverride = ExtractMethod(
                source,
                "internal static bool TryGetLightEnabledState(Light light, out bool enabled)");
            string update = ExtractMethod(source, "private void Update()");
            string setMode = ExtractMethod(
                source,
                "private void SetMode(PortableRuntimeV2ExteriorStreetLightMode requested)");
            string publishPayload = ExtractMethod(source, "private void PublishPayload()");
            string candidateRegistry = ExtractMethod(source, "private void RefreshCandidateRegistry(bool force)");
            string daggerfallLightUpdate = ExtractMethod(
                ReadSource("Assets/Scripts/Internal/DaggerfallLight.cs"),
                "void Update()");

            StringAssert.Contains("PortableRuntimeV2ExteriorStreetLightMode.SHADER_ONLY", lightOverride);
            StringAssert.Contains("candidatesById.ContainsKey", lightOverride);
            StringAssert.Contains("return true;", lightOverride);
            StringAssert.Contains("PublishPayload();", update);
            StringAssert.Contains("DisableAllCandidates();", update);
            StringAssert.Contains("ClearPayload();", update);
            StringAssert.Contains("slot.Weight <= 0.001f", publishPayload);
            StringAssert.DoesNotContain("!candidate.Light.enabled", publishPayload);
            StringAssert.Contains("wrapper.InteriorLight", candidateRegistry);
            StringAssert.Contains("GetComponentInParent<DaggerfallLocation>() == null", candidateRegistry);
            StringAssert.Contains("light.type != LightType.Point", candidateRegistry);
            StringAssert.Contains("if (cityLightsOn && isExteriorLocationLight)", daggerfallLightUpdate);
            StringAssert.Contains("RestoreBaselineState();", setMode);
            StringAssert.Contains("RestoreOriginalIntensities();", source);
            StringAssert.Contains("ClearSlots();", source);
        }

        [Test]
        public void NearestLightInsertionRetainsOnlyTheClosestCandidatesWithinTheCap()
        {
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "InsertNearestExteriorPointLightCandidate",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            const int candidateTotal = 15;
            const int cap = 12;
            GameObject[] objects = new GameObject[candidateTotal];
            DaggerfallLight[] lights = new DaggerfallLight[candidateTotal];
            DaggerfallLight[] nearest = new DaggerfallLight[cap];
            float[] distances = new float[cap];
            int count = 0;

            try
            {
                for (int i = 0; i < candidateTotal; i++)
                {
                    objects[i] = new GameObject("Bounded Light Candidate " + (i + 1));
                    lights[i] = objects[i].AddComponent<DaggerfallLight>();
                }

                for (int i = candidateTotal - 1; i >= 0; i--)
                {
                    object[] args =
                    {
                        lights[i], (float)(i + 1), nearest, distances, count, cap,
                    };
                    method.Invoke(null, args);
                    count = (int)args[4];
                }

                Assert.That(count, Is.EqualTo(cap));
                for (int i = 0; i < cap; i++)
                {
                    Assert.That(nearest[i], Is.SameAs(lights[i]),
                        "nearest rank " + (i + 1) + " was not preserved");
                    Assert.That(distances[i], Is.EqualTo(i + 1));
                }
            }
            finally
            {
                DaggerfallLight.SetExteriorPointLightQualificationMode(
                    DaggerfallLight.ExteriorPointLightQualificationMode.Production);
                for (int i = 0; i < objects.Length; i++)
                {
                    if (objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(objects[i]);
                }
            }
        }

        [Test]
        public void BoundedShaderPayloadCarriesTwelveSelectedLightsAndClearsUnusedEntries()
        {
            const int lightTotal = 15;
            GameObject[] objects = new GameObject[lightTotal];
            Light[] lights = new Light[lightTotal];
            Vector4[] positionRanges = new Vector4[12];
            Vector4[] colors = new Vector4[12];
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "BuildExteriorPointLightShaderPayload",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            try
            {
                for (int i = 0; i < lightTotal; i++)
                {
                    objects[i] = new GameObject("City Point Light Payload " + i);
                    objects[i].transform.position = new Vector3(i + 0.25f, i + 1f, -i - 2f);
                    lights[i] = objects[i].AddComponent<Light>();
                    lights[i].type = LightType.Point;
                    lights[i].range = i + 2f;
                    lights[i].intensity = (i + 1f) / 3f;
                    lights[i].color = new Color(0.1f * (i + 1), 0.05f * (i + 1), 0.025f * (i + 1), 1f);
                }

                object[] buildArguments = { lights, lightTotal, positionRanges, colors };
                int written = (int)method.Invoke(null, buildArguments);

                Assert.That(written, Is.EqualTo(12), "payload must preserve the production selector cap");
                for (int i = 0; i < 12; i++)
                {
                    Assert.That(positionRanges[i].x, Is.EqualTo(i + 0.25f));
                    Assert.That(positionRanges[i].y, Is.EqualTo(i + 1f));
                    Assert.That(positionRanges[i].z, Is.EqualTo(-i - 2f));
                    Assert.That(positionRanges[i].w, Is.EqualTo(i + 2f).Within(0.000001f),
                        "payload must preserve Unity Light.range in world units");

                    Color expectedColor = lights[i].color * lights[i].intensity;
                    Assert.That(colors[i].x, Is.EqualTo(expectedColor.r).Within(0.000001f));
                    Assert.That(colors[i].y, Is.EqualTo(expectedColor.g).Within(0.000001f));
                    Assert.That(colors[i].z, Is.EqualTo(expectedColor.b).Within(0.000001f));
                    Assert.That(colors[i].w, Is.EqualTo(lights[i].range).Within(0.000001f),
                        "payload alpha must preserve the live range for attenuation");
                }

                object[] clearArguments = { lights, 0, positionRanges, colors };
                Assert.That((int)method.Invoke(null, clearArguments), Is.EqualTo(0));
                for (int i = 0; i < 12; i++)
                {
                    Assert.That(positionRanges[i], Is.EqualTo(Vector4.zero));
                    Assert.That(colors[i], Is.EqualTo(Vector4.zero));
                }
            }
            finally
            {
                for (int i = 0; i < objects.Length; i++)
                {
                    if (objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(objects[i]);
                }
            }
        }

        [Test]
        public void ProductionPayloadPublicationSkipsStableFramesAndTracksLiveRangeChanges()
        {
            ExteriorPointLightStateSnapshot state = new ExteriorPointLightStateSnapshot();
            GameObject gameObject = null;
            try
            {
                gameObject = new GameObject("City Light Publication Frequency");
                Light light = gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 17.2f;
                light.intensity = 1f;

                DaggerfallLight wrapper = gameObject.AddComponent<DaggerfallLight>();
                wrapper.Animate = true;
                SetPrivateInstanceField(wrapper, "myLight", light);
                SetPrivateInstanceField(wrapper, "startRange", 18f);

                FieldInfo framesPerSecond = typeof(DaggerfallLight).GetField(
                    "FramesPerSecond",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(framesPerSecond, Is.Not.Null);
                Assert.That((float)framesPerSecond.GetValue(wrapper), Is.EqualTo(14f),
                    "the existing animated-light cadence must remain 14 Hz");

                DaggerfallLight[] selected = (DaggerfallLight[])GetPrivateStaticField(
                    "exteriorPointLightSelected");
                Array.Clear(selected, 0, selected.Length);
                selected[0] = wrapper;
                SetPrivateStaticField("exteriorPointLightSelectedCount", 1);
                SetPrivateStaticField("exteriorPointLightShaderPublishedCount", -1);
                SetPrivateStaticField("exteriorPointLightShaderPayloadArraysValid", false);

                int vectorPublications = 0;
                int rangeMutations = 0;
                for (int frame = 0; frame < 30; frame++)
                {
                    bool changedRange = frame > 0 && frame % 2 == 0;
                    if (changedRange)
                    {
                        rangeMutations++;
                        light.range = 17.2f - rangeMutations * 0.1f;
                    }

                    bool uploadedArrays = PublishExteriorPointLightShaderSelection();
                    if (uploadedArrays)
                        vectorPublications++;

                    Assert.That(uploadedArrays, Is.EqualTo(frame == 0 || changedRange),
                        "payload publication should happen on the first frame and on the same frame as each live range change");
                }

                Assert.That(rangeMutations, Is.EqualTo(14));
                Assert.That(vectorPublications, Is.EqualTo(15),
                    "30 frames with 14 range changes should upload once initially and once per change");

                int positionRangeId = (int)GetPrivateStaticField("exteriorPointLightShaderPositionRangeId");
                int colorId = (int)GetPrivateStaticField("exteriorPointLightShaderColorId");
                Vector4[] positionRanges = Shader.GetGlobalVectorArray(positionRangeId);
                Vector4[] colors = Shader.GetGlobalVectorArray(colorId);
                Assert.That(positionRanges[0].w, Is.EqualTo(18f).Within(0.000001f),
                    "animated lights must keep the stable maximum spatial cutoff");
                Assert.That(colors[0].w, Is.EqualTo(light.range).Within(0.000001f),
                    "the attenuation payload must use the current animated range");

                int stableFramePublications = 0;
                for (int frame = 0; frame < 30; frame++)
                {
                    if (PublishExteriorPointLightShaderSelection())
                        stableFramePublications++;
                }

                Assert.That(stableFramePublications, Is.EqualTo(0),
                    "30 unchanged frames should issue no vector-array uploads");

                int countId = (int)GetPrivateStaticField("exteriorPointLightShaderCountId");
                SetPrivateStaticField("exteriorPointLightSelectedCount", 0);
                Assert.That(PublishExteriorPointLightShaderSelection(), Is.False,
                    "a zero-light payload must clear the count gate without uploading arrays");
                Assert.That(Shader.GetGlobalInt(countId), Is.EqualTo(0));

                SetPrivateStaticField("exteriorPointLightSelectedCount", 1);
                Assert.That(PublishExteriorPointLightShaderSelection(), Is.False,
                    "restoring an identical payload after the night gate should reuse its arrays");
                Assert.That(Shader.GetGlobalInt(countId), Is.EqualTo(1));

                MethodInfo invalidate = typeof(DaggerfallLight).GetMethod(
                    "InvalidateExteriorPointLightShaderPublication",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(invalidate, Is.Not.Null);
                invalidate.Invoke(null, null);
                Assert.That(PublishExteriorPointLightShaderSelection(), Is.True,
                    "an explicit owner change must force the next positive payload upload");
            }
            finally
            {
                if (gameObject != null)
                    UnityEngine.Object.DestroyImmediate(gameObject);
                state.Restore();
            }
        }

        [Test]
        public void CameraTurnAddsNearbyLightAndRetiresOldSelectionAfterExistingHysteresis()
        {
            ExteriorPointLightStateSnapshot state = new ExteriorPointLightStateSnapshot();
            Camera[] existingCameras = UnityEngine.Object.FindObjectsOfType<Camera>();
            string[] existingCameraTags = new string[existingCameras.Length];
            GameObject cameraObject = null;
            GameObject oldLightObject = null;
            GameObject nearbyLightObject = null;

            for (int i = 0; i < existingCameras.Length; i++)
            {
                existingCameraTags[i] = existingCameras[i].tag;
                if (existingCameras[i].tag == "MainCamera")
                    existingCameras[i].tag = "Untagged";
            }

            try
            {
                cameraObject = new GameObject("City Light Selector Test Camera");
                cameraObject.tag = "MainCamera";
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 100f;
                camera.fieldOfView = 60f;
                Assert.That(Camera.main, Is.SameAs(camera));

                oldLightObject = CreateExteriorPointLightForSelectorTest(
                    "Initial View City Light", new Vector3(0f, 0f, 5f));
                nearbyLightObject = CreateExteriorPointLightForSelectorTest(
                    "Nearby Turned-To City Light", new Vector3(0f, 0f, -3.5f));
                DaggerfallLight oldWrapper = oldLightObject.GetComponent<DaggerfallLight>();
                DaggerfallLight nearbyWrapper = nearbyLightObject.GetComponent<DaggerfallLight>();

                List<DaggerfallLight> activeLights = (List<DaggerfallLight>)GetPrivateStaticField(
                    "activeDaggerfallLights");
                activeLights.Clear();
                activeLights.Add(oldWrapper);
                activeLights.Add(nearbyWrapper);
                Array.Clear((DaggerfallLight[])GetPrivateStaticField("exteriorPointLightSelected"), 0, 12);
                SetPrivateStaticField("exteriorPointLightSelectedCount", 0);
                SetPrivateStaticField("exteriorPointLightShaderPublishedCount", -1);
                SetPrivateStaticField("exteriorPointLightShaderPayloadArraysValid", false);

                PrepareExteriorPointLightSelectionForTest();
                Assert.That((int)GetPrivateStaticField("exteriorPointLightSelectedCount"), Is.EqualTo(1));
                Assert.That(((DaggerfallLight[])GetPrivateStaticField("exteriorPointLightSelected"))[0],
                    Is.SameAs(oldWrapper), "the initial camera view should select the forward light");

                camera.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                for (int outsideFrame = 1; outsideFrame <= 12; outsideFrame++)
                {
                    PrepareExteriorPointLightSelectionForTest();
                    DaggerfallLight[] selected = (DaggerfallLight[])GetPrivateStaticField(
                        "exteriorPointLightSelected");
                    Assert.That((int)GetPrivateStaticField("exteriorPointLightSelectedCount"), Is.EqualTo(2));
                    Assert.That(Array.IndexOf(selected, oldWrapper, 0, 2), Is.GreaterThanOrEqualTo(0),
                        "the old selection must survive its existing 12-frame retirement window");
                    Assert.That(Array.IndexOf(selected, nearbyWrapper, 0, 2), Is.GreaterThanOrEqualTo(0),
                        "the newly visible nearby light should enter while the old selection is retained");
                }

                PrepareExteriorPointLightSelectionForTest();
                DaggerfallLight[] finalSelection = (DaggerfallLight[])GetPrivateStaticField(
                    "exteriorPointLightSelected");
                Assert.That((int)GetPrivateStaticField("exteriorPointLightSelectedCount"), Is.EqualTo(1));
                Assert.That(finalSelection[0], Is.SameAs(nearbyWrapper),
                    "the old light should retire on the first frame after the 12-frame window");

                int positionRangeId = (int)GetPrivateStaticField("exteriorPointLightShaderPositionRangeId");
                Vector4[] published = Shader.GetGlobalVectorArray(positionRangeId);
                Assert.That(published[0].z, Is.EqualTo(-3.5f).Within(0.000001f),
                    "the published payload should now identify the light in the new camera view");
            }
            finally
            {
                if (cameraObject != null)
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                if (oldLightObject != null)
                    UnityEngine.Object.DestroyImmediate(oldLightObject);
                if (nearbyLightObject != null)
                    UnityEngine.Object.DestroyImmediate(nearbyLightObject);

                for (int i = 0; i < existingCameras.Length; i++)
                {
                    if (existingCameras[i] != null)
                        existingCameras[i].tag = existingCameraTags[i];
                }

                state.Restore();
            }
        }

        [Test]
        public void AnimatedPayloadUsesStableMaximumRangeForCutoffAndLiveRangeForAttenuation()
        {
            GameObject gameObject = new GameObject("Animated Exterior Point Light Payload");
            try
            {
                Light light = gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 17.2f;
                light.intensity = 1f;
                DaggerfallLight daggerfallLight = gameObject.AddComponent<DaggerfallLight>();
                daggerfallLight.Animate = true;

                FieldInfo startRange = typeof(DaggerfallLight).GetField(
                    "startRange",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(startRange, Is.Not.Null);
                startRange.SetValue(daggerfallLight, 18f);

                Vector4[] positionRanges = new Vector4[12];
                Vector4[] colors = new Vector4[12];
                MethodInfo method = typeof(DaggerfallLight).GetMethod(
                    "BuildExteriorPointLightShaderPayload",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);

                object[] args = { new[] { light }, 1, positionRanges, colors };
                Assert.That((int)method.Invoke(null, args), Is.EqualTo(1));
                Assert.That(positionRanges[0].w, Is.EqualTo(18f).Within(0.000001f),
                    "animated range changes must not move the hard spatial boundary");
                Assert.That(colors[0].w, Is.EqualTo(17.2f).Within(0.000001f),
                    "the live range must remain available to the attenuation calculation");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void RKShadersUseTheSelectorPayloadAndFilterDuplicateUnityVertexLights()
        {
            string[] shaderPaths =
            {
                "Assets/Shaders/PortableRuntimeV2CombinedModelsAtlas.shader",
                "Assets/Shaders/PortableRuntimeV2RdbActionArray.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326Default.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326ExteriorH1Opaque.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326SimpleBillboard.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326StageDAtlas.shader",
                "Assets/Shaders/PortableRuntimeV2RK3326Terrain.shader",
            };

            foreach (string shaderPath in shaderPaths)
            {
                string source = ReadSource(shaderPath);
                StringAssert.Contains("PortableRuntimeV2ExteriorCityPointLights.cginc", source, shaderPath);
                StringAssert.Contains("PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal)", source, shaderPath);
                StringAssert.DoesNotContain("Shade4PointLights(", source, shaderPath);
            }

            string lightingInclude = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorCityPointLights.cginc");
            StringAssert.Contains("PORTABLE_RUNTIME_V2_EXTERIOR_CITY_POINT_LIGHT_CAP 12", lightingInclude);
            StringAssert.Contains("PortableRuntimeV2IsSelectedPayloadPointLight", lightingInclude);
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchPositionRange", lightingInclude);
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchColor", lightingInclude);
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchCount", lightingInclude);
            StringAssert.Contains("unity_4LightPosX0.x", lightingInclude);
            StringAssert.Contains("unity_4LightPosY0.w", lightingInclude);
            StringAssert.Contains("Shade4PointLights(", lightingInclude,
                "an empty city and torch payload must retain the stock path");
            StringAssert.Contains("cityLightCount <= 0 && playerTorchCount <= 0", lightingInclude,
                "an empty custom payload must keep the stock renderer-light path");
            StringAssert.Contains("PortableRuntimeV2ConsiderPointLightForTopFour(", lightingInclude,
                "city payload and Unity vertex lights must be ranked at the shaded vertex");
            StringAssert.Contains("distanceSquared >= spatialRangeSquared", lightingInclude,
                "global payload lights must be rejected outside their stable point-light boundary");
            StringAssert.Contains("additionalLightColor0", lightingInclude,
                "non-city vertex lights must enter the same local budget");
            StringAssert.Contains("bestContribution0 + bestContribution1 + bestContribution2 + bestContribution3", lightingInclude,
                "a shaded vertex must receive no more than four selected point-light contributions");
        }

        [Test]
        public void CityLightRangeBranchSkipsOnlyOutOfRangeLightingWorkAndPreservesLightPaths()
        {
            string lightingInclude = ReadSource(
                "Assets/Shaders/PortableRuntimeV2ExteriorCityPointLights.cginc");
            string pointLight = ExtractMethod(
                lightingInclude,
                "void PortableRuntimeV2ConsiderPointLightForTopFour(");

            int distanceSquared = pointLight.IndexOf(
                "float distanceSquared = dot(toLight, toLight);",
                StringComparison.Ordinal);
            int branch = pointLight.IndexOf("UNITY_BRANCH", StringComparison.Ordinal);
            int cutoff = pointLight.IndexOf(
                "distanceSquared >= spatialRangeSquared",
                StringComparison.Ordinal);
            int earlyReturn = pointLight.IndexOf("return;", cutoff, StringComparison.Ordinal);
            int coefficient = pointLight.IndexOf(
                "attenuationCoefficient = 25.0 / max(attenuationRange * attenuationRange, 0.000001);",
                StringComparison.Ordinal);
            int diffuse = pointLight.IndexOf("half diffuse =", StringComparison.Ordinal);
            int attenuation = pointLight.IndexOf("half attenuation =", StringComparison.Ordinal);
            int contribution = pointLight.IndexOf("half3 contribution =", StringComparison.Ordinal);
            int luminance = pointLight.IndexOf("half luminance =", StringComparison.Ordinal);
            int topFour = pointLight.IndexOf("if (luminance > bestLuminance3)", StringComparison.Ordinal);

            Assert.That(distanceSquared, Is.GreaterThanOrEqualTo(0));
            Assert.That(branch, Is.GreaterThan(distanceSquared));
            Assert.That(cutoff, Is.GreaterThan(branch));
            Assert.That(earlyReturn, Is.GreaterThan(cutoff));
            Assert.That(coefficient, Is.GreaterThan(earlyReturn));
            Assert.That(diffuse, Is.GreaterThan(coefficient));
            Assert.That(attenuation, Is.GreaterThan(diffuse));
            Assert.That(contribution, Is.GreaterThan(attenuation));
            Assert.That(luminance, Is.GreaterThan(contribution));
            Assert.That(topFour, Is.GreaterThan(luminance));

            StringAssert.Contains(
                "if (spatialRangeSquared > 0.0 && distanceSquared >= spatialRangeSquared)",
                pointLight,
                "the stable cutoff remains exclusive at the exact range boundary");
            StringAssert.Contains("max(dot(worldNormal, toLight) * rsqrt(distanceSquared), 0.0h)", pointLight);
            StringAssert.Contains("rcp(1.0 + distanceSquared * attenuationCoefficient)", pointLight);
            StringAssert.Contains("max(lightColor, 0.0h) * energy", pointLight);

            string shade = ExtractMethod(
                lightingInclude,
                "half3 PortableRuntimeV2ShadeExteriorCityPointLights(");
            StringAssert.Contains(
                "_PortableRuntimeV2ExteriorCityPointLightColor[payloadIndex].rgb,\n            0.0,\n            _PortableRuntimeV2ExteriorCityPointLightColor[payloadIndex].a,\n            spatialRangeSquared,\n            true,",
                shade,
                "city intensity and live attenuation range stay in the existing payload fields");
            StringAssert.Contains(
                "_PortableRuntimeV2PlayerTorchColor.rgb,\n            0.0,\n            _PortableRuntimeV2PlayerTorchColor.a,\n            positionAndRange.w * positionAndRange.w,\n            true,",
                shade,
                "vertex Torch keeps its existing range attenuation inputs");
            StringAssert.Contains(
                "additionalLightColor0, unity_4LightAtten0.x, 0.0, 0.0, false,",
                shade,
                "native vertex lights keep Unity's attenuation coefficient and bypass the city cutoff");
            StringAssert.Contains("Shade4PointLights(", shade,
                "the no-city/no-Torch native fallback remains available");
            StringAssert.Contains(
                "bestContribution0 + bestContribution1 + bestContribution2 + bestContribution3",
                shade,
                "the existing top-four output remains unchanged");
        }

        [Test]
        public void DistanceAnglePolicyKeepsNearInfluenceRegardlessOfCameraDirection()
        {
            object[] args = { 38f * 38f, 18f, 1f, -1f, false, false, false, false };
            bool eligible = (bool)InvokeDistanceAnglePolicy(args);

            Assert.That(eligible, Is.True);
            Assert.That((bool)args[5], Is.True, "the 20 m near zone includes the light-range envelope");
            Assert.That((bool)args[6], Is.False);
            Assert.That((bool)args[7], Is.False);
        }

        [Test]
        public void DistanceAnglePolicyUses120And150DegreeSectorsWithInfluenceOverlap()
        {
            object[] entryAtSectorEdge =
            {
                50f * 50f, 0f, 50f, Mathf.Cos(60f * Mathf.Deg2Rad), false, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(entryAtSectorEdge), Is.True,
                "entry accepts the exact ±60 degree sector edge");

            object[] entryOutsideSector =
            {
                50f * 50f, 0f, 50f, Mathf.Cos(60.1f * Mathf.Deg2Rad), false, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(entryOutsideSector), Is.False);
            Assert.That((bool)entryOutsideSector[7], Is.True);

            object[] exitAtSectorEdge =
            {
                50f * 50f, 0f, 50f, Mathf.Cos(75f * Mathf.Deg2Rad), true, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(exitAtSectorEdge), Is.True,
                "an incumbent retains the exact ±75 degree exit sector edge");

            object[] exitOutsideSector =
            {
                50f * 50f, 0f, 50f, Mathf.Cos(75.1f * Mathf.Deg2Rad), true, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(exitOutsideSector), Is.False);
            Assert.That((bool)exitOutsideSector[7], Is.True);

            object[] enteringAt60mInfluenceEdge =
            {
                78f * 78f, 18f, 78f, Mathf.Cos(70f * Mathf.Deg2Rad), false, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(enteringAt60mInfluenceEdge), Is.True,
                "an 18 m influence radius overlaps the ±60 degree sector at a 70 degree center bearing");
            Assert.That((bool)enteringAt60mInfluenceEdge[5], Is.False);

            object[] entryOutsideInfluenceOverlap =
            {
                78f * 78f, 18f, 78f, Mathf.Cos(74f * Mathf.Deg2Rad), false, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(entryOutsideInfluenceOverlap), Is.False,
                "a center beyond the sector plus its actual angular influence radius is rejected");
            Assert.That((bool)entryOutsideInfluenceOverlap[7], Is.True);

            object[] incumbentAt70mInfluenceEdge =
            {
                88f * 88f, 18f, 88f, Mathf.Cos(80f * Mathf.Deg2Rad), true, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(incumbentAt70mInfluenceEdge), Is.True,
                "an incumbent's 18 m influence radius overlaps the ±75 degree exit sector");

            object[] incumbentOutsideInfluenceOverlap =
            {
                88f * 88f, 18f, 88f, Mathf.Cos(87f * Mathf.Deg2Rad), true, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(incumbentOutsideInfluenceOverlap), Is.False);
            Assert.That((bool)incumbentOutsideInfluenceOverlap[7], Is.True);

            object[] behindNewCandidate =
            {
                50f * 50f, 18f, 50f, -0.9f, false, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(behindNewCandidate), Is.False);
            Assert.That((bool)behindNewCandidate[7], Is.True);

            object[] beyondExit =
            {
                88.1f * 88.1f, 18f, 88.1f, 1f, true, false, false, false
            };
            Assert.That((bool)InvokeDistanceAnglePolicy(beyondExit), Is.False);
            Assert.That((bool)beyondExit[6], Is.True);
        }

        [Test]
        public void DistanceAngleCandidatePathDoesNotUseTerrainRaycastsOrLocalizedPayload()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorStreetLightModes.cs");
            string selector = ExtractMethod(source, "private void RefreshDistanceAngleSelection(");
            string scheduler = ExtractMethod(source, "private void UpdateDistanceAngleSelectionIfNeeded(");

            StringAssert.DoesNotContain("Physics.Raycast", selector);
            StringAssert.DoesNotContain("ProbeOneUnknownCandidate", selector);
            StringAssert.DoesNotContain("Physics.Raycast", scheduler);
            StringAssert.DoesNotContain("PublishOptimizedPayload", selector);
            StringAssert.Contains("DistanceAngleRefreshSeconds", scheduler);
            StringAssert.Contains("DistanceAngleCandidateEligible", selector);
        }

        private static object InvokeDistanceAnglePolicy(object[] arguments)
        {
            Type selectorType = typeof(DaggerfallLight).Assembly.GetType(
                "DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ExteriorStreetLightModes");
            Assert.That(selectorType, Is.Not.Null, "the reversible runtime selector type must compile");
            MethodInfo policy = selectorType.GetMethod(
                "IsDistanceAngleCandidateEligible",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(policy, Is.Not.Null);
            return policy.Invoke(null, arguments);
        }

        private static bool PublishExteriorPointLightShaderSelection()
        {
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "PublishExteriorPointLightShaderSelection",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return (bool)method.Invoke(null, null);
        }

        private static GameObject CreateExteriorPointLightForSelectorTest(string name, Vector3 position)
        {
            GameObject gameObject = new GameObject(name);
            gameObject.transform.position = position;
            Light light = gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 1f;
            light.intensity = 1f;

            DaggerfallLight wrapper = gameObject.AddComponent<DaggerfallLight>();
            SetPrivateInstanceField(wrapper, "myLight", light);
            SetPrivateInstanceField(wrapper, "isExteriorLocationLight", true);
            SetPrivateInstanceField(wrapper, "exteriorLocationLightCached", true);
            return gameObject;
        }

        private static void PrepareExteriorPointLightSelectionForTest()
        {
            SetPrivateStaticField("exteriorPointLightSelectionFrame", -1);
            SetPrivateStaticField("exteriorPointLightFrustumFrame", -1);
            MethodInfo method = typeof(DaggerfallLight).GetMethod(
                "PrepareExteriorPointLightSelection",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(null, null);
        }

        private static FieldInfo GetPrivateStaticFieldInfo(string name)
        {
            FieldInfo field = typeof(DaggerfallLight).GetField(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "Missing static field: " + name);
            return field;
        }

        private static object GetPrivateStaticField(string name)
        {
            return GetPrivateStaticFieldInfo(name).GetValue(null);
        }

        private static void SetPrivateStaticField(string name, object value)
        {
            GetPrivateStaticFieldInfo(name).SetValue(null, value);
        }

        private static void SetPrivateInstanceField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "Missing instance field: " + name);
            field.SetValue(target, value);
        }

        private sealed class ExteriorPointLightStateSnapshot
        {
            private readonly string[] arrayFieldNames =
            {
                "exteriorPointLightFrustumPlanes",
                "exteriorPointLightSelected",
                "exteriorPointLightNearestCandidates",
                "exteriorPointLightNearestCandidateDistances",
                "exteriorPointLightShaderPositionRanges",
                "exteriorPointLightShaderColors",
            };

            private readonly string[] scalarFieldNames =
            {
                "exteriorPointLightShaderPublishedCount",
                "exteriorPointLightShaderPayloadArraysValid",
                "exteriorPointLightFrustumCamera",
                "exteriorPointLightFrustumFrame",
                "exteriorPointLightSelectionFrame",
                "exteriorPointLightSelectedCount",
                "exteriorPointLightFrustumValid",
                "exteriorPointLightSelectionFailOpen",
            };

            private readonly Dictionary<string, Array> arrays = new Dictionary<string, Array>();
            private readonly Dictionary<string, object> scalars = new Dictionary<string, object>();
            private readonly DaggerfallLight[] activeLights;
            private readonly int positionRangeId;
            private readonly int colorId;
            private readonly int countId;
            private readonly Vector4[] globalPositionRanges;
            private readonly Vector4[] globalColors;
            private readonly int globalCount;

            public ExteriorPointLightStateSnapshot()
            {
                foreach (string name in arrayFieldNames)
                    arrays[name] = (Array)((Array)GetPrivateStaticField(name)).Clone();

                foreach (string name in scalarFieldNames)
                    scalars[name] = GetPrivateStaticField(name);

                activeLights = ((List<DaggerfallLight>)GetPrivateStaticField(
                    "activeDaggerfallLights")).ToArray();
                positionRangeId = (int)GetPrivateStaticField("exteriorPointLightShaderPositionRangeId");
                colorId = (int)GetPrivateStaticField("exteriorPointLightShaderColorId");
                countId = (int)GetPrivateStaticField("exteriorPointLightShaderCountId");
                globalPositionRanges = CloneGlobalArray(Shader.GetGlobalVectorArray(positionRangeId));
                globalColors = CloneGlobalArray(Shader.GetGlobalVectorArray(colorId));
                globalCount = Shader.GetGlobalInt(countId);
            }

            public void Restore()
            {
                foreach (KeyValuePair<string, Array> entry in arrays)
                {
                    Array current = (Array)GetPrivateStaticField(entry.Key);
                    Array.Copy(entry.Value, current, entry.Value.Length);
                }

                foreach (KeyValuePair<string, object> entry in scalars)
                    SetPrivateStaticField(entry.Key, entry.Value);

                List<DaggerfallLight> active = (List<DaggerfallLight>)GetPrivateStaticField(
                    "activeDaggerfallLights");
                active.Clear();
                active.AddRange(activeLights);

                Shader.SetGlobalVectorArray(positionRangeId, RestoreArray(globalPositionRanges));
                Shader.SetGlobalVectorArray(colorId, RestoreArray(globalColors));
                Shader.SetGlobalInt(countId, globalCount);
            }

            private static Vector4[] CloneGlobalArray(Vector4[] values)
            {
                return values != null ? (Vector4[])values.Clone() : new Vector4[0];
            }

            private static Vector4[] RestoreArray(Vector4[] values)
            {
                return values.Length > 0 ? values : new Vector4[12];
            }
        }

        private static string ExtractMethod(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing method: " + signature);
            int bodyStart = source.IndexOf('{', start + signature.Length);
            Assert.That(bodyStart, Is.GreaterThan(start), "Missing method body: " + signature);

            int depth = 0;
            for (int i = bodyStart; i < source.Length; i++)
            {
                if (source[i] == '{')
                    depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(start, i - start + 1);
            }

            Assert.Fail("Unterminated method: " + signature);
            return string.Empty;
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
