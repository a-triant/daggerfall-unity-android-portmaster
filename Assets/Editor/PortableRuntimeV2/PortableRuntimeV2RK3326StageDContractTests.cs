#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2RK3326StageDContractTests
    {
        private const string ShaderAssetPath = "Assets/Shaders/PortableRuntimeV2RK3326StageDAtlas.shader";

        [Test]
        public void StageDOptionsPreserveProofDefaultAndExposeRKProfileSelection()
        {
            PortableRuntimeV2StageDPageBuildOptions proof = new PortableRuntimeV2StageDPageBuildOptions();
            PortableRuntimeV2StageDPageBuildOptions current =
                PortableRuntimeV2StageDPageBuildOptions.CreateForCurrentProfile();
            PortableRuntimeV2StageDPageBuildOptions rk =
                PortableRuntimeV2StageDPageBuildOptions.CreateForRK3326();

            Assert.AreEqual(PortableRuntimeV2StageDPageManifest.ShaderName, proof.ShaderName);
            Assert.AreEqual(PortableRuntimeV2StageDPageManifest.ShaderSemanticVersion, proof.ShaderSemanticVersion);
            Assert.AreEqual(proof.ShaderName, current.ShaderName);
            Assert.AreEqual(PortableRuntimeV2StageDPageManifest.RK3326ShaderName, rk.ShaderName);
            Assert.AreEqual(PortableRuntimeV2StageDPageManifest.RK3326ShaderSemanticVersion, rk.ShaderSemanticVersion);
            Assert.IsTrue(PortableRuntimeV2StageDMaterialIdentityContract.IsSupportedShaderSelection(
                rk.ShaderName,
                rk.ShaderSemanticVersion));
            Assert.IsNull(rk.MaterialFactory);
        }

        [Test]
        public void RKStageDShaderUsesOneRemappedUv0SampleAndForwardBaseLightingFog()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAssetPath);
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            Assert.AreEqual(PortableRuntimeV2RK3326Profile.StageDAtlasShaderName, shader.name);

            string source = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                ShaderAssetPath));
            StringAssert.Contains("LightMode\" = \"ForwardBase", source);
            StringAssert.Contains("float2 uv : TEXCOORD0", source);
            StringAssert.Contains("tex2D(_AtlasTex, i.uv)", source);
            StringAssert.Contains("ShadeSH9", source);
            StringAssert.Contains("dot(worldNormal, lightDirection)", source);
            StringAssert.Contains("UNITY_TRANSFER_FOG", source);
            StringAssert.Contains("UNITY_APPLY_FOG", source);
            StringAssert.DoesNotContain("tex2Dgrad", source);
            StringAssert.DoesNotContain("_SpecColor", source);
            StringAssert.DoesNotContain("ShadowCaster", source);
            Assert.AreEqual(1, source.Split(new[] { "tex2D(" }, System.StringSplitOptions.None).Length - 1);
        }

        [Test]
        public void StageDManifestIdentityPinsShaderVersionAndAtlasHash()
        {
            const ulong atlasHash = 0x1234UL;
            PortableRuntimeV2StageDPageManifest manifest = new PortableRuntimeV2StageDPageManifest
            {
                MaterialShaderName = PortableRuntimeV2StageDPageManifest.RK3326ShaderName,
                MaterialShaderSemanticVersion = PortableRuntimeV2StageDPageManifest.RK3326ShaderSemanticVersion,
                CanonicalAtlasHash = atlasHash,
            };
            manifest.MaterialIdentity = PortableRuntimeV2StageDMaterialIdentityContract.CreateStableIdentity(
                manifest.MaterialShaderName,
                manifest.MaterialShaderSemanticVersion,
                manifest.CanonicalAtlasHash);

            string error;
            Assert.IsTrue(PortableRuntimeV2StageDMaterialIdentityContract.TryValidateManifestIdentity(
                manifest,
                out error), error);
            Assert.IsTrue(manifest.MaterialIdentity.Contains(manifest.MaterialShaderName));
            Assert.IsTrue(manifest.MaterialIdentity.Contains(manifest.MaterialShaderSemanticVersion));
            Assert.IsTrue(manifest.MaterialIdentity.Contains(atlasHash.ToString("X16")));

            manifest.MaterialShaderSemanticVersion = PortableRuntimeV2StageDPageManifest.ShaderSemanticVersion;
            Assert.IsFalse(PortableRuntimeV2StageDMaterialIdentityContract.TryValidateManifestIdentity(
                manifest,
                out error));
            StringAssert.Contains("shader name/version", error);
        }

        [Test]
        public void StageDMaterialFactoryAndOwnershipIdentityUseSelectedShader()
        {
            string builderSource = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StageDPage.cs"));
            StringAssert.Contains("options.MaterialFactory(shader)", builderSource);
            StringAssert.Contains("\"StageD/Material/\" + stageDManifest.MaterialIdentity", builderSource);
            StringAssert.Contains("Shader.Find(stageDManifest.MaterialShaderName)", builderSource);
        }
    }
}
#endif
