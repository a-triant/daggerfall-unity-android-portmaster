#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.PortableRuntimeV2.Editor;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR5AContractTests
    {
        [Test]
        public void Full30PacketValidationReconcilesExactProductionCounts()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(PortableRuntimeV2ExteriorVisibleAuthorityManager.TryValidateFull30PacketSet(
                    fixture.PacketSet, fixture.Token, out error), error);
                Assert.AreEqual(30, fixture.PacketSet.PacketCount);
                Assert.AreEqual(123, fixture.PacketSet.MaterialLeaseCount);
            }
        }

        [Test]
        public void PrepareCreatesExactDisabledChildRenderersWithoutChangingStock()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(fixture.Authority.TryPrepare(
                    fixture.PacketSet, fixture.Targets, fixture.Token, out error), error);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared, fixture.Authority.State);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy, fixture.Authority.VisualAuthority);
                Assert.AreEqual(30, fixture.Authority.VisibleRendererCount);

                for (int i = 0; i < fixture.Authority.Submissions.Count; i++)
                {
                    PortableRuntimeV2ExteriorVisibleSubmission submission = fixture.Authority.Submissions[i];
                    Assert.AreSame(submission.StockBinding.NaturalPlacementOwner, submission.GameObject.transform.parent);
                    Assert.AreEqual(Vector3.zero, submission.GameObject.transform.localPosition);
                    Assert.AreEqual(Quaternion.identity, submission.GameObject.transform.localRotation);
                    Assert.AreEqual(Vector3.one, submission.GameObject.transform.localScale);
                    Assert.AreSame(submission.Packet.ShadowMesh, submission.MeshFilter.sharedMesh);
                    Material[] materials = submission.Renderer.sharedMaterials;
                    Assert.AreEqual(submission.Packet.Bindings.Count, materials.Length);
                    for (int b = 0; b < materials.Length; b++)
                        Assert.AreSame(submission.Packet.Bindings[b].Material, materials[b]);
                    Assert.IsFalse(submission.Renderer.enabled);
                    Assert.AreEqual(3, submission.GameObject.GetComponents<Component>().Length);
                    Assert.AreEqual(0, submission.GameObject.GetComponents<Collider>().Length);
                    Assert.AreEqual(0, submission.GameObject.GetComponents<Rigidbody>().Length);
                    Assert.IsTrue(submission.StockBinding.StockRenderer.enabled);
                    Assert.IsTrue(submission.StockBinding.RendererState.Matches(submission.Renderer));
                }
                AssertAllStockRenderersEnabled(fixture);
            }
        }

        [Test]
        public void CommitTransfersOnlyFullStockAndPreservesPartialAndSpecialAuthority()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                Assert.IsTrue(fixture.Authority.TryCommitToV2(fixture.Token, out error), error);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.V2, fixture.Authority.State);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.V2, fixture.Authority.VisualAuthority);
                Assert.AreEqual(0, CountEnabled(fixture.FullStockRenderers));
                Assert.AreEqual(30, CountEnabled(fixture.AuthoritySubmissions()));
                Assert.AreEqual(34, CountEnabled(fixture.PartialRenderers));
                Assert.AreEqual(fixture.SpecialRenderers.Count, CountEnabled(fixture.SpecialRenderers));
            }
        }

        [Test]
        public void RestoreReturnsToPreparedLegacyBeforeVisibleClear()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                Assert.IsTrue(fixture.Authority.TryCommitToV2(fixture.Token, out error), error);
                Assert.IsTrue(fixture.Authority.TryRestoreLegacy(out error), error);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared, fixture.Authority.State);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy, fixture.Authority.VisualAuthority);
                Assert.AreEqual(30, CountEnabled(fixture.FullStockRenderers));
                Assert.AreEqual(0, CountEnabled(fixture.AuthoritySubmissions()));
                Assert.IsFalse(fixture.PacketSet.IsDisposed);
                Assert.IsTrue(fixture.Authority.TryClear(out error), error);
                Assert.AreEqual(0, fixture.Authority.VisibleRendererCount);
                Assert.IsNull(fixture.Authority.PacketSet);
                Assert.IsFalse(fixture.PacketSet.IsDisposed);
            }
        }

        [Test]
        public void PrepareRejectsDuplicateMissingAndNonCanonicalTargets()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                List<PortableRuntimeV2ExteriorStockVisualBinding> duplicate =
                    new List<PortableRuntimeV2ExteriorStockVisualBinding>(fixture.Targets);
                duplicate[duplicate.Count - 1] = duplicate[0];
                Assert.IsFalse(fixture.Authority.TryPrepare(
                    fixture.PacketSet, duplicate, fixture.Token, out error));
                StringAssert.Contains("target", error.ToLowerInvariant());
                Assert.AreEqual(0, fixture.Authority.VisibleRendererCount);

                List<PortableRuntimeV2ExteriorStockVisualBinding> missing =
                    new List<PortableRuntimeV2ExteriorStockVisualBinding>(fixture.Targets);
                missing.RemoveAt(missing.Count - 1);
                Assert.IsFalse(fixture.Authority.TryPrepare(
                    fixture.PacketSet, missing, fixture.Token, out error));
                Assert.AreEqual(0, fixture.Authority.VisibleRendererCount);

                List<PortableRuntimeV2ExteriorStockVisualBinding> malformed =
                    new List<PortableRuntimeV2ExteriorStockVisualBinding>(fixture.Targets);
                PortableRuntimeV2ExteriorStockVisualBinding source = malformed[0];
                malformed[0] = new PortableRuntimeV2ExteriorStockVisualBinding(
                    source.RmbIdentity,
                    source.LayoutX,
                    source.LayoutY,
                    source.NaturalPlacementOwner,
                    source.StockRenderer,
                    source.StockLocalToLocation,
                    source.RendererState,
                    PortableRuntimeV2ExteriorStockVisualBoundary.Unknown);
                Assert.IsFalse(fixture.Authority.TryPrepare(
                    fixture.PacketSet, malformed, fixture.Token, out error));
                Assert.AreEqual(0, fixture.Authority.VisibleRendererCount);
            }
        }

        [Test]
        public void PrepareFailureCleansAllPartialVisibleObjectsAndLeavesLegacy()
        {
            using (Fixture fixture = new Fixture(5))
            {
                string error;
                Assert.IsFalse(fixture.Authority.TryPrepare(
                    fixture.PacketSet, fixture.Targets, fixture.Token, out error));
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy, fixture.Authority.State);
                Assert.AreEqual(0, fixture.Authority.VisibleRendererCount);
                Assert.IsNull(fixture.Authority.PacketSet);
                for (int i = 0; i < fixture.Blocks.Count; i++)
                    Assert.AreEqual(1, fixture.Blocks[i].transform.childCount);
                AssertAllStockRenderersEnabled(fixture);
            }
        }

        [Test]
        public void CommitFailureRollsBackToCompletePreparedLegacyOwnership()
        {
            ThrowOnceRendererOperations operations = new ThrowOnceRendererOperations();
            using (Fixture fixture = new Fixture(-1, operations))
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                operations.ThrowNextSet = true;
                Assert.IsFalse(fixture.Authority.TryCommitToV2(fixture.Token, out error));
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared, fixture.Authority.State);
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Legacy, fixture.Authority.VisualAuthority);
                Assert.AreEqual(30, CountEnabled(fixture.FullStockRenderers));
                Assert.AreEqual(0, CountEnabled(fixture.AuthoritySubmissions()));
            }
        }

        [Test]
        public void RestoreFailurePreservesV2VisibleEvidence()
        {
            ThrowOnceRendererOperations operations = new ThrowOnceRendererOperations();
            using (Fixture fixture = new Fixture(-1, operations))
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                Assert.IsTrue(fixture.Authority.TryCommitToV2(fixture.Token, out error), error);
                operations.ThrowNextSet = true;
                Assert.IsFalse(fixture.Authority.TryRestoreLegacy(out error));
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.V2, fixture.Authority.State);
                Assert.AreEqual(30, CountEnabled(fixture.AuthoritySubmissions()));
                Assert.AreEqual(0, CountEnabled(fixture.FullStockRenderers));
                Assert.AreEqual(30, fixture.Authority.VisibleRendererCount);
                operations.ThrowNextSet = false;
                Assert.IsTrue(fixture.Authority.TryClear(out error), error);
            }
        }

        [Test]
        public void CommitRejectsStaleWorldVisibilityContentOrSeasonToken()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                PortableRuntimeV2ExteriorVisualContentToken stale = new PortableRuntimeV2ExteriorVisualContentToken(
                    new PortableRuntimeV2GenerationToken(new WorldGenerationId(2), new VisibilityRevision(2)),
                    PortableRuntimeV2ExteriorSeason.Winter,
                    new PortableRuntimeV2ExteriorVisualContentRevision(2));
                Assert.IsFalse(fixture.Authority.TryCommitToV2(stale, out error));
                Assert.AreEqual(PortableRuntimeV2ExteriorVisibleAuthorityState.Prepared, fixture.Authority.State);
                AssertAllStockRenderersEnabled(fixture);
                Assert.AreEqual(0, CountEnabled(fixture.AuthoritySubmissions()));
            }
        }

        [Test]
        public void LifetimeKeepsPacketResourcesAliveUntilVisibleLayerRetires()
        {
            using (Fixture fixture = new Fixture())
            {
                string error;
                Assert.IsTrue(fixture.Prepare(out error), error);
                Assert.IsTrue(fixture.Authority.TryClear(out error), error);
                Assert.IsFalse(fixture.PacketSet.IsDisposed);
                fixture.PacketSet.Dispose();
                Assert.IsTrue(fixture.PacketSet.IsDisposed);
            }
        }

        [Test]
        public void ProductionVisibleSourceHasNoEditorScanOrForbiddenStockMutation()
        {
            string source = ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisibleAuthority.cs");
            StringAssert.DoesNotContain("UnityEditor", source);
            StringAssert.DoesNotContain("FindObjectsOfType", source);
            StringAssert.DoesNotContain("FindObjects", source);
            StringAssert.DoesNotContain("SetActive(", source);
            StringAssert.DoesNotContain(".material =", source);
            StringAssert.DoesNotContain(".materials =", source);
            StringAssert.DoesNotContain(".mesh =", source);
            StringAssert.Contains("StockRenderer.enabled", source);
            StringAssert.Contains("sharedMesh", source);
            StringAssert.Contains("sharedMaterials", source);
            StringAssert.Contains("CanonicalFullCombinedModels", source);
        }

        [Test]
        public void FutureBridgeIsGuardedAndUsesTheD4CCanonicalBoundaryRecords()
        {
            string bridge = ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5AEditorBridge.cs");
            StringAssert.Contains("EditorApplication.isPlaying", bridge);
            StringAssert.Contains("TryCaptureCurrent", bridge);
            StringAssert.Contains("CanonicalFullCombinedModels", bridge);
            StringAssert.Contains("CurrentPacketSet", bridge);
            StringAssert.Contains("Stage D-R5A/Transfer Full30 Visual Authority to V2", bridge);
            StringAssert.DoesNotContain("StreamingWorld", bridge);
        }

        [Test]
        public void CorrectedAtlasShaderContractRemainsRawUv0PackedUv1AndForwarded()
        {
            string shader = ReadSource("Assets/Shaders/PortableRuntimeV2ExteriorOpaque.shader");
            StringAssert.Contains("texcoord1", shader);
            StringAssert.Contains("o.atlasRect = v.texcoord1", shader);
            StringAssert.Contains("_UseAtlasAddressing", shader);
            StringAssert.Contains("uv_MainTex", shader);
        }

        private static void AssertAllStockRenderersEnabled(Fixture fixture)
        {
            Assert.AreEqual(30, CountEnabled(fixture.FullStockRenderers));
            Assert.AreEqual(34, CountEnabled(fixture.PartialRenderers));
            Assert.AreEqual(fixture.SpecialRenderers.Count, CountEnabled(fixture.SpecialRenderers));
        }

        private static int CountEnabled(IList<MeshRenderer> renderers)
        {
            int count = 0;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null && renderers[i].enabled)
                    count++;
            return count;
        }

        private static string ReadSource(string relativePath)
        {
            return File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private sealed class Fixture : IDisposable
        {
            public readonly PortableRuntimeV2ExteriorVisualContentToken Token;
            public readonly List<PortableRuntimeV2ExteriorH1PreparedPayload> Payloads;
            public readonly List<PortableRuntimeV2ExteriorStockVisualBinding> Targets;
            public readonly List<GameObject> Blocks = new List<GameObject>();
            public readonly List<MeshRenderer> FullStockRenderers = new List<MeshRenderer>();
            public readonly List<MeshRenderer> PartialRenderers = new List<MeshRenderer>();
            public readonly List<MeshRenderer> SpecialRenderers = new List<MeshRenderer>();
            public readonly List<Texture2D> Textures = new List<Texture2D>();
            public readonly GameObject Root;
            public readonly TestProvider Provider;
            public readonly PortableRuntimeV2ExteriorShadowManager ShadowManager;
            public readonly PortableRuntimeV2ExteriorOpaqueMaterialCache MaterialCache;
            public readonly PortableRuntimeV2ExteriorSubmissionPacketSet PacketSet;
            public readonly PortableRuntimeV2ExteriorVisibleAuthorityManager Authority;

            public Fixture(
                int failAfterCreate = -1,
                IPortableRuntimeV2ExteriorVisibleRendererOperations operations = null)
            {
                Root = new GameObject("D-R5A-TestRoot");
                Token = MakeToken();
                Payloads = BuildPayloads(Token, Textures);
                Provider = new TestProvider(Payloads);
                ShadowManager = new PortableRuntimeV2ExteriorShadowManager(Provider);
                string error;
                if (!ShadowManager.SetDemandToken(Token, out error))
                    throw new InvalidOperationException(error);
                for (int i = 0; i < Payloads.Count; i++)
                    if (!ShadowManager.QueueDemand(new PortableRuntimeV2ExteriorH1PreparedPayloadRequest
                    {
                        RmbIdentity = Payloads[i].RmbIdentity,
                        Token = Token,
                        RequireExactVisibilityRevision = true,
                    }, out error))
                        throw new InvalidOperationException(error);
                if (ShadowManager.Pump(30, out error) != 30 || !string.IsNullOrEmpty(error))
                    throw new InvalidOperationException(error ?? "Test D-R3A pump did not complete.");
                MaterialCache = new PortableRuntimeV2ExteriorOpaqueMaterialCache();
                PortableRuntimeV2ExteriorSubmissionPacketSet builtPacketSet;
                if (!PortableRuntimeV2ExteriorSubmissionPacketBuilder.TryBuild(
                    ShadowManager, Payloads, MaterialCache, out builtPacketSet, out error))
                    throw new InvalidOperationException(error);
                PacketSet = builtPacketSet;

                Targets = BuildTargets(PacketSet, Root, Blocks, FullStockRenderers, PartialRenderers, SpecialRenderers);
                IPortableRuntimeV2ExteriorVisibleObjectFactory factory =
                    failAfterCreate > 0 ? new FailingObjectFactory(failAfterCreate) : null;
                Authority = new PortableRuntimeV2ExteriorVisibleAuthorityManager(factory, operations);
            }

            public bool Prepare(out string error)
            {
                return Authority.TryPrepare(PacketSet, Targets, Token, out error);
            }

            public IList<MeshRenderer> AuthoritySubmissions()
            {
                List<MeshRenderer> result = new List<MeshRenderer>();
                for (int i = 0; i < Authority.Submissions.Count; i++)
                    result.Add(Authority.Submissions[i].Renderer);
                return result;
            }

            public void Dispose()
            {
                string ignored;
                if (Authority != null)
                    Authority.TryClear(out ignored);
                if (Authority != null)
                    Authority.Dispose();
                if (PacketSet != null)
                    PacketSet.Dispose();
                if (MaterialCache != null)
                    MaterialCache.Dispose();
                if (ShadowManager != null)
                    ShadowManager.Dispose();
                if (Provider != null)
                    Provider.Dispose();
                for (int i = Textures.Count - 1; i >= 0; i--)
                    if (Textures[i] != null)
                        UnityEngine.Object.DestroyImmediate(Textures[i]);
                if (Root != null)
                    UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        private sealed class TestProvider : IPortableRuntimeV2ExteriorH1PreparedPayloadProvider, IDisposable
        {
            private readonly Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> payloads =
                new Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload>(StringComparer.Ordinal);

            public TestProvider(IList<PortableRuntimeV2ExteriorH1PreparedPayload> values)
            {
                for (int i = 0; i < values.Count; i++)
                    payloads.Add(values[i].RmbIdentity, values[i]);
            }

            public bool TryGetPreparedPayload(
                PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
                out PortableRuntimeV2ExteriorH1PreparedPayload payload,
                out string error)
            {
                if (!payloads.TryGetValue(request.RmbIdentity, out payload))
                {
                    error = "Test payload is missing.";
                    return false;
                }
                error = null;
                return true;
            }

            public void Dispose()
            {
                payloads.Clear();
            }
        }

        private sealed class FailingObjectFactory : IPortableRuntimeV2ExteriorVisibleObjectFactory
        {
            private readonly int failOnCreate;
            private int createCount;
            private readonly PortableRuntimeV2ExteriorUnityVisibleObjectFactory fallback =
                new PortableRuntimeV2ExteriorUnityVisibleObjectFactory();

            public FailingObjectFactory(int failOnCreate)
            {
                this.failOnCreate = failOnCreate;
            }

            public GameObject Create(string name, Transform parent)
            {
                createCount++;
                if (createCount > failOnCreate)
                    throw new InvalidOperationException("Injected D-R5A prepare failure.");
                return fallback.Create(name, parent);
            }

            public void Destroy(GameObject value)
            {
                fallback.Destroy(value);
            }
        }

        private sealed class ThrowOnceRendererOperations :
            IPortableRuntimeV2ExteriorVisibleRendererOperations
        {
            private readonly PortableRuntimeV2ExteriorUnityVisibleRendererOperations fallback =
                new PortableRuntimeV2ExteriorUnityVisibleRendererOperations();

            public bool ThrowNextSet;

            public bool GetEnabled(MeshRenderer renderer)
            {
                return fallback.GetEnabled(renderer);
            }

            public void SetEnabled(MeshRenderer renderer, bool enabled)
            {
                if (ThrowNextSet)
                {
                    ThrowNextSet = false;
                    throw new InvalidOperationException("Injected D-R5A renderer toggle failure.");
                }
                fallback.SetEnabled(renderer, enabled);
            }
        }

        private static PortableRuntimeV2ExteriorVisualContentToken MakeToken()
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)),
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                new PortableRuntimeV2ExteriorVisualContentRevision(1));
        }

        private static List<PortableRuntimeV2ExteriorH1PreparedPayload> BuildPayloads(
            PortableRuntimeV2ExteriorVisualContentToken token,
            List<Texture2D> ownedTextures)
        {
            Texture2D[] textures = new Texture2D[15];
            PortableRuntimeV2H1TextureIdentity[] identities = new PortableRuntimeV2H1TextureIdentity[15];
            for (int i = 0; i < textures.Length; i++)
            {
                textures[i] = new Texture2D(4, 4, TextureFormat.RGBA32, true, false)
                {
                    name = "D-R5A-TestTexture-" + i,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,
                    anisoLevel = 0,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                textures[i].SetPixels32(FilledPixels(16, new Color32((byte)(20 + i), 60, 80, 255)));
                textures[i].Apply(true, false);
                ownedTextures.Add(textures[i]);
                identities[i] = new PortableRuntimeV2H1TextureIdentity
                {
                    StableIdentity = "D-R5A/test-texture/" + i,
                    Representation = i == 14
                        ? PortableRuntimeV2H1BindingRepresentation.NativeNpot
                        : PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                    Width = textures[i].width,
                    Height = textures[i].height,
                    MipmapCount = textures[i].mipmapCount,
                    WrapMode = textures[i].wrapMode,
                    FilterMode = textures[i].filterMode,
                    IsSrgb = false,
                    ContentHash = (ulong)(1000 + i),
                };
            }

            List<PortableRuntimeV2ExteriorH1PreparedPayload> result =
                new List<PortableRuntimeV2ExteriorH1PreparedPayload>(30);
            int globalBinding = 0;
            for (int packetIndex = 0; packetIndex < 30; packetIndex++)
            {
                int bindingCount = packetIndex < 3 ? 5 : 4;
                int triangleCount = packetIndex < 29 ? 350 : 349;
                int unitCount = packetIndex < 4 ? 20 : 19;
                int bucketCount = packetIndex < 19 ? 6 : 5;
                int[] trianglesPerBinding = Distribute(triangleCount, bindingCount);
                List<int> indices = new List<int>(triangleCount * 3);
                List<PortableRuntimeV2H1TriangleCoverage> coverage =
                    new List<PortableRuntimeV2H1TriangleCoverage>(triangleCount);
                List<PortableRuntimeV2H1BindingDescriptor> bindings =
                    new List<PortableRuntimeV2H1BindingDescriptor>(bindingCount);
                List<PortableRuntimeV2H1PreparedTexture> preparedTextures =
                    new List<PortableRuntimeV2H1PreparedTexture>();
                HashSet<int> usedTextureIndexes = new HashSet<int>();
                int indexStart = 0;
                for (int bindingIndex = 0; bindingIndex < bindingCount; bindingIndex++)
                {
                    int bindingTriangles = trianglesPerBinding[bindingIndex];
                    bool atlas = globalBinding < 99;
                    int textureIndex = atlas ? globalBinding % 14 : 14;
                    usedTextureIndexes.Add(textureIndex);
                    string bindingIdentity = "D-R5A/test-binding/" + globalBinding;
                    bindings.Add(new PortableRuntimeV2H1BindingDescriptor
                    {
                        StableIdentity = bindingIdentity,
                        Representation = identities[textureIndex].Representation,
                        TextureStableIdentity = identities[textureIndex].StableIdentity,
                        IndexStart = indexStart,
                        IndexCount = bindingTriangles * 3,
                        SourceTriangleCount = bindingTriangles,
                        SourceMaterialIdentity = "D-R5A/test-material/" + textureIndex,
                    });
                    for (int triangle = 0; triangle < bindingTriangles; triangle++)
                    {
                        indices.Add(0);
                        indices.Add(1);
                        indices.Add(2);
                        coverage.Add(new PortableRuntimeV2H1TriangleCoverage
                        {
                            SourceTriangleIdentity = "D-R5A/test-triangle/" + globalBinding + "/" + triangle,
                            SourceVisualUnitId = "D-R5A/test-unit/" + globalBinding,
                            SourceSubmeshIndex = bindingIndex,
                            SourceTriangleOrdinal = triangle,
                            BindingStableIdentity = bindingIdentity,
                            ParentRecordHasDoorSemantics = false,
                        });
                    }
                    indexStart += bindingTriangles * 3;
                    globalBinding++;
                }
                foreach (int textureIndex in usedTextureIndexes)
                    preparedTextures.Add(new PortableRuntimeV2H1PreparedTexture
                    {
                        Identity = identities[textureIndex],
                        Texture = textures[textureIndex],
                        AccountedBytes = 64,
                        MetadataBytes = 0,
                        StagingBytes = 0,
                    });

                Vector3[] vertices =
                {
                    new Vector3(-1f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(0f, 1f, 0f),
                };
                PortableRuntimeV2H1PreparedGeometry geometry = new PortableRuntimeV2H1PreparedGeometry
                {
                    Vertices = vertices,
                    Normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward },
                    UVs = new[] { Vector2.zero, Vector2.right, Vector2.up },
                    AtlasRects = new[]
                    {
                        new Vector4(0f, 0f, 1f, 1f),
                        new Vector4(0f, 0f, 1f, 1f),
                        new Vector4(0f, 0f, 1f, 1f),
                    },
                    WrapModes = new[] { Vector4.zero, Vector4.zero, Vector4.zero },
                    Indices = indices.ToArray(),
                    TriangleCoverage = coverage.ToArray(),
                    LocalBounds = PortableRuntimeV2Bounds.FromPoints(vertices),
                    GeometryIdentity = "D-R5A/test-geometry/" + packetIndex,
                };
                int layoutX = packetIndex % 8;
                int layoutY = packetIndex / 8;
                string blockName = "TEST" + packetIndex.ToString("00") + ".RMB";
                result.Add(new PortableRuntimeV2ExteriorH1PreparedPayload
                {
                    RmbIdentity = "Daggerfall/Daggerfall/block(" + layoutX + "," + layoutY + ")/" + blockName,
                    BlockName = blockName,
                    LayoutX = layoutX,
                    LayoutY = layoutY,
                    RmbLocalToLocationMatrix = Matrix4x4.TRS(
                        new Vector3(layoutX * 10f, 0f, layoutY * 10f), Quaternion.identity, Vector3.one),
                    Token = token,
                    Geometry = geometry,
                    Bindings = bindings,
                    Textures = preparedTextures,
                    Coverage = new PortableRuntimeV2H1CoverageManifest
                    {
                        PolicyName = PortableRuntimeV2H1CoverageManifest.Policy2Name,
                        PageCap = 512,
                        OwnershipExact = true,
                        StockCandidateBucketCount = bucketCount,
                        CandidateUnitCount = unitCount,
                        CandidateTriangleCount = triangleCount,
                        SemanticAuthority = "Legacy",
                        CollisionAuthority = "Legacy",
                        IncludesMisc3dObjectRecords = true,
                        IncludesDoorParentOrdinaryUnits = true,
                        ExcludesStandaloneCityGates = true,
                        ExcludesStandaloneBulletinBoards = true,
                        ExcludesCustomReplacementSpecials = true,
                        PartialSuppressionCredit = 0,
                    },
                    BindingMetadataBytes = 0,
                    StagingPeakBytes = 0,
                    ActiveDemandOnly = true,
                    IsCompleteGlobalPool = false,
                });
            }
            return result;
        }

        private static List<PortableRuntimeV2ExteriorStockVisualBinding> BuildTargets(
            PortableRuntimeV2ExteriorSubmissionPacketSet packets,
            GameObject root,
            List<GameObject> blocks,
            List<MeshRenderer> fullStock,
            List<MeshRenderer> partial,
            List<MeshRenderer> specials)
        {
            List<PortableRuntimeV2ExteriorStockVisualBinding> result =
                new List<PortableRuntimeV2ExteriorStockVisualBinding>(30);
            for (int i = 0; i < packets.Packets.Count; i++)
            {
                PortableRuntimeV2ExteriorSubmissionPacket packet = packets.Packets[i];
                GameObject block = new GameObject("D-R5A-NaturalBlock-" + i);
                block.transform.SetParent(root.transform, false);
                block.transform.localPosition = new Vector3(i, 0f, i * 2f);
                GameObject combined = new GameObject("CombinedModels");
                combined.transform.SetParent(block.transform, false);
                MeshRenderer stockRenderer = combined.AddComponent<MeshRenderer>();
                stockRenderer.enabled = true;
                stockRenderer.gameObject.layer = i % 32;
                blocks.Add(block);
                fullStock.Add(stockRenderer);
                PortableRuntimeV2ExteriorRendererPresentationState state =
                    PortableRuntimeV2ExteriorRendererPresentationState.Capture(stockRenderer);
                result.Add(new PortableRuntimeV2ExteriorStockVisualBinding(
                    packet.RmbIdentity,
                    packet.LayoutX,
                    packet.LayoutY,
                    block.transform,
                    stockRenderer,
                    packet.RmbLocalToLocationMatrix,
                    state,
                    PortableRuntimeV2ExteriorStockVisualBoundary.CanonicalFullCombinedModels));
            }
            for (int i = 0; i < 34; i++)
            {
                GameObject partialObject = new GameObject("Partial-" + i);
                partialObject.transform.SetParent(root.transform, false);
                MeshRenderer renderer = partialObject.AddComponent<MeshRenderer>();
                renderer.enabled = true;
                partial.Add(renderer);
            }
            for (int i = 0; i < 3; i++)
            {
                GameObject specialObject = new GameObject("Special-" + i);
                specialObject.transform.SetParent(root.transform, false);
                MeshRenderer renderer = specialObject.AddComponent<MeshRenderer>();
                renderer.enabled = true;
                specials.Add(renderer);
            }
            return result;
        }

        private static int[] Distribute(int total, int count)
        {
            int[] result = new int[count];
            int baseValue = total / count;
            int remainder = total % count;
            for (int i = 0; i < count; i++)
                result[i] = baseValue + (i < remainder ? 1 : 0);
            return result;
        }

        private static Color32[] FilledPixels(int count, Color32 color)
        {
            Color32[] result = new Color32[count];
            for (int i = 0; i < result.Length; i++)
                result[i] = color;
            return result;
        }
    }
}
#endif
