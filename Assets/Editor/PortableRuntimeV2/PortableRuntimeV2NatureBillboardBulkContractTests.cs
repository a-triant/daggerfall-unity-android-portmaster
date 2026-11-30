#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2NatureBillboardBulkContractTests
    {
        [Test]
        public void RK3326NatureBulkAppendKeepsStockCandidateAndRandomCallOrder()
        {
            string nature = ReadSource("Assets/Scripts/Terrain/TerrainNature.cs");
            int begin = nature.IndexOf(
                "bool bulkSubmissionStarted = state.enableBulkBillboardSubmission &&",
                StringComparison.Ordinal);
            int bulkBegin = nature.IndexOf("state.billboardBatch.BeginBulkAdd();", begin, StringComparison.Ordinal);
            int candidate = nature.IndexOf("ProcessCandidate(state, candidateIndex);", StringComparison.Ordinal);
            int end = nature.IndexOf("state.billboardBatch.EndBulkAdd();", StringComparison.Ordinal);
            int record = nature.IndexOf("int record = Random.Range(1, 32);", StringComparison.Ordinal);
            int replacement = nature.IndexOf("MeshReplacement.ImportNatureGameObject(", record, StringComparison.Ordinal);
            int append = nature.IndexOf("state.billboardBatch.AddItemBulk(record, pos)", replacement, StringComparison.Ordinal);
            int stockFallback = nature.IndexOf("state.billboardBatch.AddItem(record, pos);", append, StringComparison.Ordinal);

            Assert.That(begin, Is.GreaterThanOrEqualTo(0));
            Assert.That(bulkBegin, Is.GreaterThan(begin),
                "Ordered bulk append must remain behind the explicit RK nature experiment gate.");
            Assert.That(candidate, Is.GreaterThan(begin));
            Assert.That(end, Is.GreaterThan(candidate));
            Assert.That(record, Is.GreaterThanOrEqualTo(0));
            Assert.That(replacement, Is.GreaterThan(record));
            Assert.That(append, Is.GreaterThan(replacement));
            Assert.That(stockFallback, Is.GreaterThan(append));
            StringAssert.Contains("if (!replacedWithModel)", nature);
            StringAssert.Contains("PortableRuntimeV2RK3326Profile.IsNatureExperimentActive", nature);
            StringAssert.DoesNotContain("AddItemsAsync(", nature);
        }

        [Test]
        public void OrderedBulkAppendReusesTheExistingBoundedListAndDoesNotUseAParallelWriter()
        {
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");

            StringAssert.Contains(
                "billboardData = new NativeList<BillboardItem>(initialCapacity: initialBillboardCapacity, Allocator.Persistent);",
                batch);
            StringAssert.Contains("const int maxBillboardCount = 16250;", batch);
            StringAssert.Contains("const int initialBillboardCapacity = 1024;", batch);
            StringAssert.Contains("billboardData.SetCapacity(billboardData.Length + numItemsToAdd);", batch);
            string clear = ExtractMethod(batch, "public void Clear()");
            int clearDependency = clear.IndexOf("Dependency.Complete();", StringComparison.Ordinal);
            int clearAnimation = clear.IndexOf("UvAnimationDependency.Complete();", StringComparison.Ordinal);
            int clearItems = clear.IndexOf("billboardData.Clear();", StringComparison.Ordinal);
            Assert.That(clearAnimation, Is.GreaterThan(clearDependency));
            Assert.That(clearItems, Is.GreaterThan(clearAnimation));
            StringAssert.Contains("Dependency.Complete();", ExtractMethod(batch, "public bool AddItemBulk("));
            StringAssert.Contains("UvAnimationDependency.Complete();", ExtractMethod(batch, "public bool AddItemBulk("));
            StringAssert.Contains("bulkBasicItemSubmissionSynchronized = true;", ExtractMethod(batch, "public bool AddItemBulk("));
            StringAssert.Contains("AddBasicItem(record, localPosition, false);", ExtractMethod(batch, "public bool AddItemBulk("));
            StringAssert.Contains("billboardData.Add(billboard);", ExtractMethod(batch, "private void AddBasicItem("));
            StringAssert.Contains("UnityEngine.Random.Range(0, frameCount)", ExtractMethod(batch, "private void AddBasicItem("));
            StringAssert.DoesNotContain("ParallelWriter", ExtractMethod(batch, "public bool AddItemBulk("));
            StringAssert.Contains("!usesLeanRK3326VertexLayout", ExtractMethod(batch, "public bool BeginBulkAdd()"));
            StringAssert.Contains(
                "shader.name == PortableRuntimeV2RK3326Profile.BillboardBatchShaderName",
                ExtractMethod(batch, "private static bool IsLeanRK3326BatchShader("));
        }

        [Test]
        public void RK3326BatchShaderDoesNotReadNormalAndOnlyThatUploadIsSkipped()
        {
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string appData = ExtractBlock(shader, "struct appdata", "};");
            string push = ExtractMethod(batch, "private void PushNewMeshData()");
            int normalGuard = push.IndexOf("if (!usesLeanRK3326VertexLayout)", StringComparison.Ordinal);
            int normalUpload = push.IndexOf("billboardMesh.SetNormals(meshNormals);", StringComparison.Ordinal);

            StringAssert.Contains("float4 vertex : POSITION", appData);
            StringAssert.Contains("float2 uv : TEXCOORD0", appData);
            StringAssert.Contains("float4 tangent : TANGENT", appData);
            StringAssert.DoesNotContain("NORMAL", appData);
            Assert.That(normalGuard, Is.GreaterThanOrEqualTo(0));
            Assert.That(normalUpload, Is.GreaterThan(normalGuard));
            StringAssert.Contains("billboardMesh.SetTangents(meshTangents);", push);
            StringAssert.Contains("billboardMesh.SetUVs(channel: 0, meshUVs);", push);
            StringAssert.Contains("billboardMesh.SetVertices(meshVertices);", push);
            StringAssert.Contains("billboardMesh.SetIndexBufferData(meshIndices", push);
            StringAssert.Contains("HasVertexAttribute(VertexAttribute.Normal)", batch);
            StringAssert.Contains("return hasNormal == !usesLeanRK3326VertexLayout;", batch);
        }

        [Test]
        public void RK3326NatureBillboardMatchesStockNormalAndBuiltInForwardLightingInOnePass()
        {
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");
            string lightInclude = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorCityPointLights.cginc");
            string appData = ExtractBlock(shader, "struct appdata", "};");
            string fragment = ExtractMethod(shader, "fixed4 frag(v2f i) : SV_Target");

            StringAssert.DoesNotContain("NORMAL", appData);
            StringAssert.Contains("fixed4 albedo = tex2D(_MainTex, i.uv) * _Color;", fragment);
            StringAssert.Contains("Tags { \"LightMode\" = \"ForwardBase\" }", shader);
            StringAssert.Contains("#include \"Lighting.cginc\"", shader);
            StringAssert.Contains("#pragma multi_compile_fwdbase", shader);
            StringAssert.Contains("#pragma multi_compile __ VERTEXLIGHT_ON", shader);
            StringAssert.Contains("#include \"AutoLight.cginc\"", shader);
            StringAssert.Contains("float3 stockBillboardNormal = float3(0.0, 0.70710678, 0.70710678);", shader);
            StringAssert.Contains("float3 viewBillboardNormal = mul((float3x3)UNITY_MATRIX_V, stockBillboardNormal);", shader);
            StringAssert.Contains("UnityObjectToWorldNormal(viewBillboardNormal)", shader);
            StringAssert.Contains("ShadeSH9(half4(worldNormal, 1.0h))", shader);
            StringAssert.Contains("Shade4PointLights(", lightInclude);
            StringAssert.Contains("LIGHTING_COORDS(4, 5)", shader);
            StringAssert.Contains("#pragma shader_feature_local __ PORTABLE_RUNTIME_V2_NATURE_TORCH_PER_FRAGMENT", shader);
            StringAssert.Contains("#define PORTABLE_RUNTIME_V2_PLAYER_TORCH_FRAGMENT 1", shader);
            StringAssert.Contains("PortableRuntimeV2ShadePlayerTorchPerFragment(", fragment);
            StringAssert.Contains("TRANSFER_VERTEX_TO_FRAGMENT(o);", shader);
            StringAssert.Contains("UNITY_LIGHT_ATTENUATION(mainLightAttenuation, i, i.worldPosition);", fragment);
            StringAssert.Contains("mainLightAttenuation", fragment);
            StringAssert.DoesNotContain("UNITY_LIGHTMODEL_AMBIENT", shader);
            StringAssert.DoesNotContain("ForwardAdd", shader);

            int alphaClip = fragment.IndexOf("clip(albedo.a - _Cutoff);", StringComparison.Ordinal);
            int lighting = fragment.IndexOf("fixed3 color = albedo.rgb * lighting;", StringComparison.Ordinal);
            int fog = fragment.IndexOf("UNITY_APPLY_FOG(i.fogCoord, result);", StringComparison.Ordinal);
            Assert.That(alphaClip, Is.GreaterThanOrEqualTo(0));
            Assert.That(lighting, Is.GreaterThan(alphaClip));
            Assert.That(fog, Is.GreaterThan(lighting));
            Assert.That(shader.Split(new[] { "\n        Pass\n" }, StringSplitOptions.None).Length - 1, Is.EqualTo(1));
        }

        [Test]
        public void RK3326LampEmissionIsBuiltOnlyForTheLightsArchiveAndUsesTheEmissionVariant()
        {
            string materialReader = ReadSource("Assets/Scripts/MaterialReader.cs");
            string batch = ReadSource("Assets/Scripts/Internal/DaggerfallBillboardBatch.cs");
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2RK3326Billboard.shader");

            StringAssert.Contains("settings.autoEmission = !useRK3326BillboardShader ||", materialReader);
            StringAssert.Contains("archive == TextureReader.LightsTextureArchive;", materialReader);
            StringAssert.Contains("atlasMaterial.HasProperty(Uniforms.EmissionMap)", batch);
            StringAssert.Contains("atlasMaterial.EnableKeyword(KeyWords.Emission);", batch);
            StringAssert.Contains("_EmissionMap (\"Emission Map\", 2D)", shader);
            StringAssert.Contains("_EmissionColor (\"Emission Color\", Color)", shader);
            StringAssert.Contains("#pragma shader_feature_local __ _EMISSION", shader);
            StringAssert.Contains("#if defined(_EMISSION)", shader);
            StringAssert.Contains("tex2D(_EmissionMap, i.uv).rgb * _EmissionColor.rgb", shader);
            StringAssert.Contains("(albedo.rgb - emission) * lighting + emission", shader);
        }

        private static string ExtractMethod(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing method: " + signature);

            int nextMethod = source.IndexOf("\n        public ", start + signature.Length, StringComparison.Ordinal);
            int nextPrivate = source.IndexOf("\n        private ", start + signature.Length, StringComparison.Ordinal);
            int end = nextMethod < 0 ? nextPrivate :
                nextPrivate < 0 ? nextMethod : Math.Min(nextMethod, nextPrivate);
            if (end < 0)
                end = source.Length;

            return source.Substring(start, end - start);
        }

        private static string ExtractBlock(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing block: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing block terminator: " + endMarker);
            return source.Substring(start, end - start + endMarker.Length);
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
