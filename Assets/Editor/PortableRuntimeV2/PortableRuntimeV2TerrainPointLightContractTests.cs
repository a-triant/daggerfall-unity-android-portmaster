#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2TerrainPointLightContractTests
    {
        [Test]
        public void RK3326TerrainAddsVertexPointLightsInItsSingleForwardBasePass()
        {
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Terrain.shader");

            StringAssert.Contains("Tags { \"LightMode\" = \"ForwardBase\" }", shader);
            StringAssert.Contains("#pragma multi_compile __ VERTEXLIGHT_ON", shader);
            StringAssert.Contains("PortableRuntimeV2ExteriorCityPointLights.cginc", shader);
            StringAssert.Contains("lighting += PortableRuntimeV2ShadeExteriorCityPointLights(worldPosition, worldNormal)", shader);
            StringAssert.Contains("#define PORTABLE_RUNTIME_V2_TERRAIN_TORCH_FRAGMENT 1", shader);
            StringAssert.Contains("PortableRuntimeV2ShadePlayerTorchPerFragment", shader);
            string lightingInclude = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorCityPointLights.cginc");
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchPositionRange", lightingInclude);
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchColor", lightingInclude);
            StringAssert.Contains("_PortableRuntimeV2PlayerTorchCount", lightingInclude);
            StringAssert.Contains("PortableRuntimeV2IsSelectedPayloadPointLight", lightingInclude);
            StringAssert.Contains("cityLightCount <= 0 && playerTorchCount <= 0", lightingInclude);
            string torchSource = ReadSource("Assets/Scripts/Game/EnablePlayerTorch.cs");
            StringAssert.Contains("PlayerTorch.SetActive(enableTorch)", torchSource);
            StringAssert.Contains("void LateUpdate()", torchSource);
            StringAssert.Contains("UpdatePlayerTorchShaderPayload(PlayerTorch.activeInHierarchy)", torchSource);
            StringAssert.Contains("torchLight.type != LightType.Point", torchSource);
            StringAssert.Contains("torchLight.transform.position", torchSource);
            StringAssert.Contains("ShadeSH9(float4(worldNormal, 1.0))", shader);
            StringAssert.Contains("UnityWorldSpaceLightDir(worldPosition)", shader);
            StringAssert.Contains("UNITY_TRANSFER_FOG(o, o.position)", shader);
            StringAssert.DoesNotContain("ForwardAdd", shader);

            Assert.That(
                shader.Split(new[] { "\n        Pass\n" }, System.StringSplitOptions.None).Length - 1,
                Is.EqualTo(1));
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
