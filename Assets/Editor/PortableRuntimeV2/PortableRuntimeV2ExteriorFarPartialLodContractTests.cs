using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.Tests
{
    public sealed class PortableRuntimeV2ExteriorFarPartialLodContractTests
    {
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            for (int i = ownedMeshes.Count - 1; i >= 0; i--)
                if (ownedMeshes[i] != null)
                    Object.DestroyImmediate(ownedMeshes[i]);
            ownedMeshes.Clear();
        }

        [Test]
        public void PartialEligibilityAcceptsOnlyCataloguedWindowOrEmissionSlots()
        {
            ulong windowSlot = 1UL << 2;
            ulong emissionSlot = 1UL << 4;
            PortableRuntimeV2StockCombinedModelsFarFailureReport allowed =
                MakeFailureReport(
                    PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords,
                    Bit(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) |
                    Bit(PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) |
                    Bit(PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow),
                    windowSlot | emissionSlot,
                    2);

            Assert.IsTrue(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                allowed, windowSlot | emissionSlot));
            Assert.IsFalse(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                allowed, windowSlot));

            PortableRuntimeV2StockCombinedModelsFarFailureReport staticSlotFailure = allowed;
            staticSlotFailure.FailureSlotMask |= 1UL << 1;
            Assert.IsFalse(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                staticSlotFailure, windowSlot | emissionSlot));

            PortableRuntimeV2StockCombinedModelsFarFailureReport unsafeMaterial = allowed;
            unsafeMaterial.ReasonMask |= Bit(PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedShader);
            Assert.IsFalse(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                unsafeMaterial, windowSlot | emissionSlot));

            PortableRuntimeV2StockCombinedModelsFarFailureReport sourceFailure = allowed;
            sourceFailure.FailureSlotMask |= 1UL << 63;
            Assert.IsFalse(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                sourceFailure, windowSlot | emissionSlot));

            PortableRuntimeV2StockCombinedModelsFarFailureReport unattributedPrimary = allowed;
            unattributedPrimary.SlotIndex = 63;
            Assert.IsFalse(PortableRuntimeV2StockCombinedModelsTierTarget.IsPartialFarFailureSetAllowed(
                unattributedPrimary, windowSlot | emissionSlot));
        }

        [Test]
        public void SlotSubsetsKeepFlatWindowsSeparateAndCombineToOneSubmission()
        {
            Mesh source = MakeOverlappingTwoSlotQuad();
            Color32[] colors =
            {
                new Color32(120, 95, 70, 255),
                new Color32(255, 175, 65, 255),
            };

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult bothSubsets =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.BuildSlotSubset(
                    source, colors, new[] { true, true }, new[] { false, false },
                    PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
            Assert.IsTrue(bothSubsets.Succeeded, bothSubsets.FailureDetail);
            ownedMeshes.Add(bothSubsets.Mesh);
            Assert.AreEqual(1, bothSubsets.Mesh.subMeshCount);
            Assert.AreEqual(2, bothSubsets.ProxyTriangleCount);
            CollectionAssert.AreEqual(
                new[] { 120, 120, 120, 255, 255, 255 },
                System.Array.ConvertAll(bothSubsets.Mesh.colors32, color => (int)color.r));

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult body =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.BuildSlotSubset(
                    source, colors, new[] { true, false }, new[] { false, false },
                    PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult windows =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.BuildSlotSubset(
                    source, colors, new[] { false, true }, new[] { false, true },
                    PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);

            Assert.IsTrue(body.Succeeded, body.FailureDetail);
            Assert.IsTrue(windows.Succeeded, windows.FailureDetail);
            ownedMeshes.Add(body.Mesh);
            ownedMeshes.Add(windows.Mesh);
            Assert.AreEqual(1, body.Mesh.subMeshCount);
            Assert.AreEqual(1, windows.Mesh.subMeshCount);
            CollectionAssert.AreEqual(
                new[] { 255, 255, 255 },
                System.Array.ConvertAll(body.Mesh.colors32, color => (int)color.a));
            CollectionAssert.AreEqual(
                new[] { 0, 0, 0 },
                System.Array.ConvertAll(windows.Mesh.colors32, color => (int)color.a));

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult combined =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.CombineSingleSubmeshMeshes(
                    body.Mesh,
                    windows.Mesh,
                    source.bounds,
                    PortableRuntimeV2ExteriorFarProxyMeshLimits.Default);
            Assert.IsTrue(combined.Succeeded, combined.FailureDetail);
            ownedMeshes.Add(combined.Mesh);
            Assert.AreEqual(1, combined.Mesh.subMeshCount);
            Assert.AreEqual(2, combined.ProxyTriangleCount);
            Assert.AreEqual(6, combined.Mesh.vertexCount);
            Assert.AreEqual(source.bounds, combined.Mesh.bounds);
            Assert.AreEqual(3, System.Array.FindAll(combined.Mesh.colors32, color => color.a == 0).Length);
        }

        [Test]
        public void PartialCatalogPinsEmissionClassificationAndRejectsOtherKeywords()
        {
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry accepted = MakeEmissiveEntry(
                "_EMISSION", PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive);
            Assert.IsTrue(accepted.Validate(out string acceptedError), acceptedError);

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry unsafeKeywords = MakeEmissiveEntry(
                "_ALPHATEST_ON;_EMISSION", PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive);
            Assert.IsFalse(unsafeKeywords.Validate(out _));

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry omittedClassification = MakeEmissiveEntry(
                "_EMISSION", PortableRuntimeV2ExteriorFarPartialSlotKind.None);
            Assert.IsFalse(omittedClassification.Validate(out _));
        }

        [Test]
        public void PartialCatalogAllowsFivePercentTriangleBudgetOnlyForFivePlusSourceSlots()
        {
            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry highSlotBudget =
                MakeEmissiveBudgetEntry(5, 100, 95);
            Assert.IsTrue(highSlotBudget.Validate(out string highSlotError), highSlotError);

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry overHighSlotBudget =
                MakeEmissiveBudgetEntry(5, 100, 96);
            Assert.IsFalse(overHighSlotBudget.Validate(out _));

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry lowSlotBudget =
                MakeEmissiveBudgetEntry(4, 100, 95);
            Assert.IsFalse(lowSlotBudget.Validate(out _));

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry standardBudget =
                MakeEmissiveBudgetEntry(4, 100, 90);
            Assert.IsTrue(standardBudget.Validate(out string standardError), standardError);
        }

        [Test]
        public void PartialCatalogAllowsSubmissionOnlyFallbackOnlyForSmallMultiSlotExactSizeOutput()
        {
            Assert.IsTrue(PortableRuntimeV2ExteriorFarPartialLodCatalog.IsSubmissionOnlyRepresentationAllowed(
                2, 2, 3, 2, 3));
            Assert.IsFalse(PortableRuntimeV2ExteriorFarPartialLodCatalog.IsSubmissionOnlyRepresentationAllowed(
                257, 2, 3, 257, 3));
            Assert.IsFalse(PortableRuntimeV2ExteriorFarPartialLodCatalog.IsSubmissionOnlyRepresentationAllowed(
                2, 1, 3, 2, 3));
            Assert.IsFalse(PortableRuntimeV2ExteriorFarPartialLodCatalog.IsSubmissionOnlyRepresentationAllowed(
                2, 2, 3, 2, 4));

            PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry submissionOnly =
                MakeEmissiveBudgetEntry(2, 2, 2, 3);
            Assert.IsTrue(submissionOnly.IsSubmissionOnlyFallback);
            Assert.IsTrue(submissionOnly.Validate(out string validationError), validationError);
            Assert.AreEqual(submissionOnly.SourceVertexCount, submissionOnly.FarLodVertexCount);
            Assert.AreEqual(submissionOnly.SourceTriangleCount, submissionOnly.FarLodTriangleCount);
            Assert.AreEqual(1, submissionOnly.FarLodSubmeshCount);
        }

        [Test]
        public void SubmissionOnlyGeometryPinRejectsAnyVertexOrTriangleMismatch()
        {
            Mesh source = new Mesh();
            Mesh far = new Mesh();
            ownedMeshes.Add(source);
            ownedMeshes.Add(far);
            source.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            source.normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            };
            source.subMeshCount = 2;
            source.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            source.SetTriangles(new[] { 0, 2, 3 }, 1, false);
            source.bounds = new Bounds(Vector3.zero, Vector3.one);

            far.vertices = source.vertices;
            far.normals = source.normals;
            far.subMeshCount = 1;
            far.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0, false);
            far.bounds = source.bounds;
            Assert.IsTrue(PortableRuntimeV2ExteriorFarPartialLodCatalog.SubmissionOnlyGeometryMatchesSource(
                source, far));

            Vector3[] changedVertices = far.vertices;
            changedVertices[3].y += 0.001f;
            far.vertices = changedVertices;
            Assert.IsFalse(PortableRuntimeV2ExteriorFarPartialLodCatalog.SubmissionOnlyGeometryMatchesSource(
                source, far), "Position changes must preserve Stock fallback.");

            changedVertices[3] = source.vertices[3];
            far.vertices = changedVertices;
            far.SetTriangles(new[] { 0, 2, 1, 0, 2, 3 }, 0, false);
            Assert.IsFalse(PortableRuntimeV2ExteriorFarPartialLodCatalog.SubmissionOnlyGeometryMatchesSource(
                source, far), "Triangle order or winding changes must preserve Stock fallback.");
        }

        [Test]
        public void GlobalPartialFarResourcesCatalogKeepsExactReducedOpaqueDayNightPairs()
        {
            PortableRuntimeV2ExteriorFarPartialLodCatalog catalog =
                Resources.Load<PortableRuntimeV2ExteriorFarPartialLodCatalog>(
                    PortableRuntimeV2ExteriorFarPartialLodCatalog.ResourcesPath);
            Assert.IsNotNull(catalog, "The generated global partial FAR Resources catalog must be present.");
            Assert.IsTrue(catalog.Validate(out string catalogError), catalogError);
            const int expectedMixedSourceIdentities = 631;
            const int expectedReducedGeometryIdentities = 609;
            const int expectedSubmissionOnlyIdentities = 22;
            Assert.AreEqual(expectedMixedSourceIdentities * 2, catalog.Entries.Length,
                "The global mixed-material set must have exact Temperate/Winter Day and Night entries.");

            HashSet<string> identities = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            HashSet<string> reducedGeometryIdentities = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            HashSet<string> submissionOnlyIdentities = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            Dictionary<string, byte> conditionStyles = new Dictionary<string, byte>(System.StringComparer.Ordinal);
            Dictionary<string, Mesh[]> farMeshesByCondition = new Dictionary<string, Mesh[]>(System.StringComparer.Ordinal);
            int windowSlots = 0;
            int emissiveSlots = 0;
            for (int i = 0; i < catalog.Entries.Length; i++)
            {
                PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry entry = catalog.Entries[i];
                Assert.IsNotNull(entry, "Catalog entry " + i + " is missing.");
                Assert.IsTrue(entry.Validate(out string entryError), "Entry " + i + ": " + entryError);
                Assert.AreEqual(ClimateBases.Temperate, entry.Climate, entry.BlockName);
                Assert.AreEqual(ClimateSeason.Winter, entry.Season, entry.BlockName);
                Assert.IsNotNull(entry.FarLodMesh);
                Assert.AreEqual(1, entry.FarLodMesh.subMeshCount, entry.BlockName);
                if (entry.IsSubmissionOnlyFallback)
                {
                    Assert.LessOrEqual(entry.SourceTriangleCount,
                        PortableRuntimeV2ExteriorFarPartialLodCatalog.MaximumSubmissionOnlySourceTriangles,
                        entry.BlockName);
                    Assert.GreaterOrEqual(entry.SourceSubmeshCount, 2, entry.BlockName);
                    Assert.AreEqual(entry.SourceTriangleCount, entry.FarLodTriangleCount, entry.BlockName);
                    Assert.AreEqual(entry.SourceVertexCount, entry.FarLodVertexCount, entry.BlockName);
                }
                else
                {
                    Assert.Less(entry.FarLodTriangleCount, entry.SourceTriangleCount, entry.BlockName);
                    Assert.LessOrEqual(entry.FarLodTriangleCount,
                        PortableRuntimeV2ExteriorFarPartialLodCatalog.GetMaximumAllowedFarTriangleCount(
                            entry.SourceTriangleCount, entry.SourceSubmeshCount),
                        entry.BlockName + " exceeds the source-slot FAR triangle budget.");
                }
                Assert.AreEqual(entry.SourceBounds, entry.FarLodBounds, entry.BlockName);
                Assert.AreEqual(entry.SourceBounds, entry.FarLodMesh.bounds, entry.BlockName);
                Assert.Greater(entry.PartialSlotCount, 0, entry.BlockName);
                identities.Add(entry.BlockName);
                if (entry.IsSubmissionOnlyFallback)
                    submissionOnlyIdentities.Add(entry.BlockName);
                else
                    reducedGeometryIdentities.Add(entry.BlockName);

                byte kinds = 0;
                for (int slot = 0; slot < entry.SourceSlotKinds.Length; slot++)
                {
                    PortableRuntimeV2ExteriorFarPartialSlotKind kind =
                        (PortableRuntimeV2ExteriorFarPartialSlotKind)entry.SourceSlotKinds[slot];
                    if ((kind & PortableRuntimeV2ExteriorFarPartialSlotKind.DynamicWindow) != 0)
                        windowSlots++;
                    if ((kind & PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive) != 0)
                        emissiveSlots++;
                }
                Color32[] colors = entry.FarLodMesh.colors32;
                for (int colorIndex = 0; colorIndex < colors.Length; colorIndex++)
                    Assert.AreEqual(255, colors[colorIndex].a,
                        entry.BlockName + " must keep the FAR approximation opaque and non-emissive.");

                string conditionKey = entry.BlockName.ToUpperInvariant() + "|" +
                    entry.BlockRecordIndex + "|" + entry.BlockPosition + "|" +
                    entry.Climate + "|" + entry.Season;
                if (!farMeshesByCondition.TryGetValue(conditionKey, out Mesh[] farMeshes))
                {
                    farMeshes = new Mesh[2];
                    farMeshesByCondition.Add(conditionKey, farMeshes);
                }
                farMeshes[entry.WindowStyle == WindowStyle.Day ? 0 : 1] = entry.FarLodMesh;
                conditionStyles.TryGetValue(conditionKey, out kinds);
                kinds |= entry.WindowStyle == WindowStyle.Day ? (byte)1 : (byte)2;
                conditionStyles[conditionKey] = kinds;
            }

            Assert.Greater(identities.Count, 1,
                "The shared partial FAR path must cover multiple RMB source identities, not only the original pilot.");
            Assert.AreEqual(expectedMixedSourceIdentities, identities.Count,
                "The catalog must cover the full classified mixed-material subset of the 920-RMB inventory.");
            Assert.AreEqual(expectedReducedGeometryIdentities, reducedGeometryIdentities.Count,
                "The reduced-geometry set must remain complete and identity-distinct.");
            Assert.AreEqual(expectedSubmissionOnlyIdentities, submissionOnlyIdentities.Count,
                "Only the bounded low-triangle identities may use submission-only flattening.");
            Assert.AreEqual(expectedMixedSourceIdentities, conditionStyles.Count,
                "Every identity must pin one exact environment condition pair.");
            Assert.Greater(windowSlots, 0);
            Assert.Greater(emissiveSlots, 0);
            foreach (KeyValuePair<string, byte> pair in conditionStyles)
                Assert.AreEqual(3, pair.Value, "Each catalogued environment must have exact Day and Night entries: " + pair.Key);
            foreach (KeyValuePair<string, Mesh[]> pair in farMeshesByCondition)
            {
                Assert.IsNotNull(pair.Value[0], "The exact Day FAR mesh is missing: " + pair.Key);
                Assert.IsNotNull(pair.Value[1], "The exact Night FAR entry is missing: " + pair.Key);
                Assert.AreSame(pair.Value[0], pair.Value[1],
                    "The non-emissive FAR Night entry must share the validated Day mesh: " + pair.Key);
            }
        }

        private static PortableRuntimeV2StockCombinedModelsFarFailureReport MakeFailureReport(
            PortableRuntimeV2StockCombinedModelsFarFailureReason primary,
            ulong reasons,
            ulong slots,
            int slotIndex)
        {
            return new PortableRuntimeV2StockCombinedModelsFarFailureReport
            {
                Primary = primary,
                ReasonMask = reasons,
                FailureSlotMask = slots,
                SlotIndex = slotIndex,
            };
        }

        private static ulong Bit(PortableRuntimeV2StockCombinedModelsFarFailureReason reason)
        {
            return 1UL << (int)reason;
        }

        private PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry MakeEmissiveEntry(
            string keywordSignature,
            PortableRuntimeV2ExteriorFarPartialSlotKind kind)
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
            Mesh farMesh = new Mesh();
            ownedMeshes.Add(farMesh);
            farMesh.name = "PartialFarCatalogContractMesh";
            farMesh.vertices = new[]
            {
                new Vector3(-0.25f, -0.25f, 0f),
                new Vector3(0.25f, -0.25f, 0f),
                new Vector3(0f, 0.25f, 0f),
            };
            farMesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            farMesh.colors32 = new[]
            {
                new Color32(204, 145, 45, 255),
                new Color32(204, 145, 45, 255),
                new Color32(204, 145, 45, 255),
            };
            farMesh.subMeshCount = 1;
            farMesh.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            farMesh.bounds = bounds;

            return new PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry(
                "GENRAL00.RMB",
                469,
                11162465,
                (ClimateBases)0,
                (ClimateSeason)0,
                WindowStyle.Night,
                ColorSpace.Gamma,
                "0123456789abcdef",
                6,
                2,
                1,
                bounds,
                new[] { 0 },
                new[] { "TEXTURE.313 [Index=3]" },
                new[] { true },
                new[] { Color.white },
                new[] { true },
                new[] { new Color(0.8f, 0.57f, 0.17f, 0.8f) },
                new[] { keywordSignature },
                new[] { (byte)kind },
                farMesh,
                farMesh.vertexCount,
                1,
                1,
                bounds,
                "contract-guid",
                "contract-dependency-hash");
        }

        private PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry MakeEmissiveBudgetEntry(
            int sourceSubmeshCount,
            int sourceTriangles,
            int farTriangles,
            int sourceVertexCount = 6)
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
            Mesh farMesh = new Mesh();
            ownedMeshes.Add(farMesh);
            farMesh.name = "PartialFarBudgetContractMesh";
            farMesh.vertices = new[]
            {
                new Vector3(-0.25f, -0.25f, 0f),
                new Vector3(0.25f, -0.25f, 0f),
                new Vector3(0f, 0.25f, 0f),
            };
            farMesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            farMesh.colors32 = new[]
            {
                new Color32(204, 145, 45, 255),
                new Color32(204, 145, 45, 255),
                new Color32(204, 145, 45, 255),
            };
            int[] indices = new int[farTriangles * 3];
            for (int i = 0; i < indices.Length; i++)
                indices[i] = i % 3;
            farMesh.subMeshCount = 1;
            farMesh.SetTriangles(indices, 0, false);
            farMesh.bounds = bounds;

            int[] textureKeys = new int[sourceSubmeshCount];
            string[] materialNames = new string[sourceSubmeshCount];
            bool[] materialHasColor = new bool[sourceSubmeshCount];
            Color[] materialColors = new Color[sourceSubmeshCount];
            bool[] materialHasEmissionColor = new bool[sourceSubmeshCount];
            Color[] materialEmissionColors = new Color[sourceSubmeshCount];
            string[] keywordSignatures = new string[sourceSubmeshCount];
            byte[] slotKinds = new byte[sourceSubmeshCount];
            for (int i = 0; i < sourceSubmeshCount; i++)
            {
                materialNames[i] = "TEXTURE.000 [Index=0]";
                materialHasColor[i] = true;
                materialColors[i] = Color.white;
                keywordSignatures[i] = string.Empty;
            }
            materialHasEmissionColor[0] = true;
            materialEmissionColors[0] = new Color(0.8f, 0.57f, 0.17f, 0.8f);
            keywordSignatures[0] = "_EMISSION";
            slotKinds[0] = (byte)PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive;

            return new PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry(
                "GENRAL00.RMB",
                469,
                11162465,
                (ClimateBases)0,
                (ClimateSeason)0,
                WindowStyle.Night,
                ColorSpace.Gamma,
                "0123456789abcdef",
                sourceVertexCount,
                sourceTriangles,
                sourceSubmeshCount,
                bounds,
                textureKeys,
                materialNames,
                materialHasColor,
                materialColors,
                materialHasEmissionColor,
                materialEmissionColors,
                keywordSignatures,
                slotKinds,
                farMesh,
                farMesh.vertexCount,
                farTriangles,
                1,
                bounds,
                "contract-guid",
                "contract-dependency-hash");
        }

        private Mesh MakeOverlappingTwoSlotQuad()
        {
            Mesh mesh = new Mesh();
            ownedMeshes.Add(mesh);
            mesh.name = "PartialFarOverlappingTwoSlotQuad";
            mesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3(1f, -1f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(-1f, 1f, 0f),
            };
            mesh.normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            mesh.SetTriangles(new[] { 0, 2, 3 }, 1, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
