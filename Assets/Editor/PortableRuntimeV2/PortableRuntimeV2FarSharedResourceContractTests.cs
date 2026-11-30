using System;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2FarSharedResourceContractTests
    {
        private string testRoot;

        [SetUp]
        public void SetUp()
        {
            testRoot = Path.Combine(Path.GetTempPath(), "PRV2_FarSharedContracts_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (string.IsNullOrEmpty(testRoot))
                return;
            if (Directory.Exists(testRoot))
            {
                string[] childDirectories = Directory.GetDirectories(testRoot);
                for (int i = 0; i < childDirectories.Length; i++)
                    PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(childDirectories[i]);
            }
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(testRoot);
            if (Directory.Exists(testRoot))
                Directory.Delete(testRoot, true);
            testRoot = null;
        }

        [Test]
        public void SharedGeometryAndExactConditionColorsDeduplicateAndResume()
        {
            PortableRuntimeV2FarSharedGeometryPayload geometry = MakeGeometry();
            byte[] geometryBytes;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeGeometry(
                geometry, out geometryBytes, out error), error);

            Color32[] temperate =
            {
                new Color32(180, 120, 80, 255),
                new Color32(100, 140, 170, 255),
                new Color32(210, 190, 130, 255),
            };
            Color32[] swamp =
            {
                new Color32(60, 110, 70, 255),
                new Color32(70, 100, 130, 255),
                new Color32(120, 150, 90, 255),
            };
            byte[] temperateColors;
            byte[] swampColors;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(
                temperate, out temperateColors, out error), error);
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(
                swamp, out swampColors, out error), error);

            Color32[] recolored;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TryRecolor(
                geometry, temperate, out recolored, out error), error);
            CollectionAssert.AreEqual(temperate, recolored);

            string geometryPayloadId;
            bool reused;
            long bytesWritten;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(
                testRoot, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                geometryBytes, null, out geometryPayloadId, out reused, out bytesWritten, out error), error);
            Assert.IsFalse(reused);
            Assert.Greater(bytesWritten, 0L);
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWriteGeometryReference(
                testRoot, geometry.GeometryIdentity, geometryPayloadId,
                geometry.GeometrySourceFingerprint, geometry.PolicyFingerprint,
                null, out bytesWritten, out error), error);

            string temperatePayloadId;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(
                testRoot, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                temperateColors, null, out temperatePayloadId, out reused, out bytesWritten, out error), error);
            Assert.IsFalse(reused);
            string swampPayloadId;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(
                testRoot, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                swampColors, null, out swampPayloadId, out reused, out bytesWritten, out error), error);
            Assert.IsFalse(reused);
            Assert.AreNotEqual(temperatePayloadId, swampPayloadId);

            Assert.IsTrue(WriteMapping(
                "temperate-summer-day", geometry, temperate, geometryPayloadId,
                temperatePayloadId, 0, 1, 0, 1001, 2001, out error), error);
            Assert.IsTrue(WriteMapping(
                "swamp-summer-day", geometry, swamp, geometryPayloadId,
                swampPayloadId, 3, 1, 0, 1002, 2002, out error), error);

            // Day and Night are separate exact condition mappings, while an
            // identical color stream reuses the same packed color payload.
            string repeatedPayloadId;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(
                testRoot, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                temperateColors, null, out repeatedPayloadId, out reused, out bytesWritten, out error), error);
            Assert.IsTrue(reused);
            Assert.AreEqual(0L, bytesWritten);
            Assert.AreEqual(temperatePayloadId, repeatedPayloadId);
            Assert.IsTrue(WriteMapping(
                "temperate-summer-night", geometry, temperate, geometryPayloadId,
                repeatedPayloadId, 0, 1, 1, 1003, 2003, out error), error);

            PortableRuntimeV2FarPackStore.Statistics stats;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryGetStatistics(testRoot, out stats, out error), error);
            Assert.AreEqual(1, stats.GeometryPayloadCount);
            Assert.AreEqual(2, stats.ColorPayloadCount);
            Assert.AreEqual(1, stats.GeometryReferenceCount);
            Assert.AreEqual(3, stats.ConditionMappingCount);
            Assert.AreEqual(2, stats.PhysicalFileCount);

            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(testRoot);
            PortableRuntimeV2FarPackStore.ConditionMapping mapping;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadMapping(
                testRoot, MakeMappingId("swamp-summer-day"),
                geometry.GeometrySourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(swamp),
                3, 1, 0, 1002, out mapping, out error), error);
            Assert.AreEqual(geometryPayloadId, mapping.GeometryPayloadId);
            Assert.AreEqual(swampPayloadId, mapping.ColorPayloadId);

            byte[] reloadedGeometryBytes;
            bool hit;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                testRoot, mapping.GeometryPayloadId,
                PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                out reloadedGeometryBytes, out hit, out error), error);
            Assert.IsTrue(hit);
            PortableRuntimeV2FarSharedGeometryPayload reloadedGeometry;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TryDeserializeGeometry(
                reloadedGeometryBytes, geometry.GeometryIdentity,
                geometry.GeometrySourceFingerprint, geometry.PolicyFingerprint,
                geometry.InputGeometryFingerprint, geometry.SourceColorCount,
                out reloadedGeometry, out error), error);

            byte[] reloadedColorBytes;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                testRoot, mapping.ColorPayloadId,
                PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                out reloadedColorBytes, out hit, out error), error);
            Color32[] reloadedColors;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TryDeserializeColors(
                reloadedColorBytes, reloadedGeometry.VertexCount, out reloadedColors, out error), error);
            CollectionAssert.AreEqual(swamp, reloadedColors);
        }

        [Test]
        public void DifferentExactSourceFingerprintsKeepMappingsSeparateAndShareGeometryReference()
        {
            PortableRuntimeV2FarSharedGeometryPayload geometry = MakeGeometry();
            byte[] geometryBytes;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeGeometry(
                geometry, out geometryBytes, out error), error);

            string geometryPayloadId = WritePayload(
                geometryBytes, PortableRuntimeV2FarPackStore.GeometryPayloadKind);
            long bytesWritten;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWriteGeometryReference(
                testRoot, geometry.GeometryIdentity, geometryPayloadId,
                geometry.GeometrySourceFingerprint, geometry.PolicyFingerprint,
                null, out bytesWritten, out error), error);

            Color32[] firstColors =
            {
                new Color32(12, 30, 80, 255),
                new Color32(48, 90, 120, 255),
                new Color32(130, 170, 210, 255),
            };
            Color32[] secondColors =
            {
                new Color32(180, 50, 40, 255),
                new Color32(120, 100, 60, 255),
                new Color32(70, 150, 90, 255),
            };
            string firstColorPayloadId = WritePayload(
                SerializeColors(firstColors), PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            string secondColorPayloadId = WritePayload(
                SerializeColors(secondColors), PortableRuntimeV2FarPackStore.ColorsPayloadKind);

            string firstSourceFingerprint = Fingerprint("exact-condition-source-a");
            string secondSourceFingerprint = Fingerprint("exact-condition-source-b");
            string firstMappingId = MakeMappingId("exact-condition-a");
            string secondMappingId = MakeMappingId("exact-condition-b");
            Assert.AreNotEqual(firstSourceFingerprint, secondSourceFingerprint);

            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWriteMapping(
                testRoot, firstMappingId, geometryPayloadId, firstColorPayloadId,
                firstSourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(firstColors),
                0, 1, 0, 3001, 4001, null, out bytesWritten, out error), error);
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWriteMapping(
                testRoot, secondMappingId, geometryPayloadId, secondColorPayloadId,
                secondSourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(secondColors),
                3, 1, 0, 3002, 4002, null, out bytesWritten, out error), error);

            string referencedGeometryPayloadId;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadGeometryReference(
                testRoot, geometry.GeometryIdentity, geometry.GeometrySourceFingerprint,
                geometry.PolicyFingerprint, out referencedGeometryPayloadId, out error), error);
            Assert.AreEqual(geometryPayloadId, referencedGeometryPayloadId);

            PortableRuntimeV2FarPackStore.ConditionMapping firstMapping;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadMapping(
                testRoot, firstMappingId, firstSourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(firstColors),
                0, 1, 0, 3001, out firstMapping, out error), error);
            Assert.AreEqual(firstColorPayloadId, firstMapping.ColorPayloadId);
            Assert.AreEqual(geometryPayloadId, firstMapping.GeometryPayloadId);

            PortableRuntimeV2FarPackStore.ConditionMapping secondMapping;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadMapping(
                testRoot, secondMappingId, secondSourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(secondColors),
                3, 1, 0, 3002, out secondMapping, out error), error);
            Assert.AreEqual(secondColorPayloadId, secondMapping.ColorPayloadId);
            Assert.AreEqual(geometryPayloadId, secondMapping.GeometryPayloadId);
            Assert.IsFalse(PortableRuntimeV2FarPackStore.TryReadMapping(
                testRoot, firstMappingId, secondSourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(firstColors),
                0, 1, 0, 3001, out _, out error));

            PortableRuntimeV2FarPackStore.Statistics stats;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryGetStatistics(testRoot, out stats, out error), error);
            Assert.AreEqual(1, stats.GeometryPayloadCount);
            Assert.AreEqual(2, stats.ColorPayloadCount);
            Assert.AreEqual(1, stats.GeometryReferenceCount);
            Assert.AreEqual(2, stats.ConditionMappingCount);
        }

        [Test]
        public void InterruptedIndexTailStartsANewSegmentAndKeepsValidMappingsReadable()
        {
            string firstId = WritePayload(new byte[] { 1, 3, 5, 7 }, PortableRuntimeV2FarPackStore.GeometryPayloadKind);
            string secondId = WritePayload(new byte[] { 2, 4, 6, 8 }, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            string indexPath = Path.Combine(testRoot, "index-00.idx");
            using (FileStream file = new FileStream(indexPath, FileMode.Append, FileAccess.Write, FileShare.Read))
                file.WriteByte(0xA5);

            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(testRoot);
            string thirdId = WritePayload(new byte[] { 9, 11, 13, 15 }, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            Assert.IsTrue(File.Exists(Path.Combine(testRoot, "index-01.idx")));

            AssertPayloadReadable(firstId, PortableRuntimeV2FarPackStore.GeometryPayloadKind, new byte[] { 1, 3, 5, 7 });
            AssertPayloadReadable(secondId, PortableRuntimeV2FarPackStore.ColorsPayloadKind, new byte[] { 2, 4, 6, 8 });
            AssertPayloadReadable(thirdId, PortableRuntimeV2FarPackStore.ColorsPayloadKind, new byte[] { 9, 11, 13, 15 });
            PortableRuntimeV2FarPackStore.Statistics stats;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryGetStatistics(testRoot, out stats, out error), error);
            Assert.AreEqual(2, stats.IndexSegmentCount);
            Assert.IsNull(stats.LoadError);
        }

        [Test]
        public void InterruptedPackTailStartsANewSegmentAndKeepsValidPayloadsReadable()
        {
            byte[] firstBytes = { 3, 6, 9, 12 };
            byte[] secondBytes = { 5, 10, 15, 20 };
            string firstId = WritePayload(firstBytes, PortableRuntimeV2FarPackStore.GeometryPayloadKind);
            string packPath = Path.Combine(testRoot, "pack-0000.pak");
            using (FileStream file = new FileStream(packPath, FileMode.Append, FileAccess.Write, FileShare.Read))
                file.Write(new byte[] { 0xA5, 0x5A, 0xC3 }, 0, 3);

            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(testRoot);
            string secondId = WritePayload(secondBytes, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            Assert.IsTrue(File.Exists(Path.Combine(testRoot, "pack-0001.pak")));

            AssertPayloadReadable(firstId, PortableRuntimeV2FarPackStore.GeometryPayloadKind, firstBytes);
            AssertPayloadReadable(secondId, PortableRuntimeV2FarPackStore.ColorsPayloadKind, secondBytes);
            PortableRuntimeV2FarPackStore.Statistics stats;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryGetStatistics(testRoot, out stats, out error), error);
            Assert.AreEqual(2, stats.PackSegmentCount);
            Assert.IsNull(stats.LoadError);
        }

        [Test]
        public void CorruptPayloadAndCompleteIndexRecordFailClosedWithoutPurgingOtherRecords()
        {
            string payloadRoot = Path.Combine(testRoot, "payload-corruption");
            Directory.CreateDirectory(payloadRoot);
            byte[] firstPayload = MakeBytes(256, 17);
            byte[] secondPayload = MakeBytes(256, 91);
            string firstId = WritePayloadAt(payloadRoot, firstPayload, PortableRuntimeV2FarPackStore.GeometryPayloadKind);
            string secondId = WritePayloadAt(payloadRoot, secondPayload, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            string packPath = Path.Combine(payloadRoot, "pack-0000.pak");
            using (FileStream file = new FileStream(packPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                file.Position = 52;
                int value = file.ReadByte();
                file.Position = 52;
                file.WriteByte((byte)(value ^ 0x5A));
            }
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(payloadRoot);

            byte[] payload;
            bool hit;
            string error;
            Assert.IsFalse(PortableRuntimeV2FarPackStore.TryReadPayload(
                payloadRoot, firstId, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                out payload, out hit, out error));
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                payloadRoot, secondId, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                out payload, out hit, out error), error);
            Assert.IsTrue(hit);
            CollectionAssert.AreEqual(secondPayload, payload);

            string indexRoot = Path.Combine(testRoot, "index-corruption");
            Directory.CreateDirectory(indexRoot);
            string indexFirstId = WritePayloadAt(indexRoot, new byte[] { 10, 20, 30, 40 }, PortableRuntimeV2FarPackStore.GeometryPayloadKind);
            string indexSecondId = WritePayloadAt(indexRoot, new byte[] { 11, 21, 31, 41 }, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            string indexThirdId = WritePayloadAt(indexRoot, new byte[] { 12, 22, 32, 42 }, PortableRuntimeV2FarPackStore.ColorsPayloadKind);
            string indexPath = Path.Combine(indexRoot, "index-00.idx");
            using (FileStream file = new FileStream(indexPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                file.Position = 2L * 256L - 1L;
                int value = file.ReadByte();
                file.Position = 2L * 256L - 1L;
                file.WriteByte((byte)(value ^ 0x01));
            }
            long originalIndexLength = new FileInfo(indexPath).Length;
            PortableRuntimeV2FarPackStore.ForgetCachedStateForTests(indexRoot);
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                indexRoot, indexFirstId, PortableRuntimeV2FarPackStore.GeometryPayloadKind,
                out payload, out hit, out error), error);
            Assert.IsTrue(hit);
            Assert.IsFalse(PortableRuntimeV2FarPackStore.TryReadPayload(
                indexRoot, indexSecondId, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                out payload, out hit, out error));
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                indexRoot, indexThirdId, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                out payload, out hit, out error), error);
            Assert.IsTrue(hit);
            Assert.IsFalse(PortableRuntimeV2FarPackStore.TryWritePayload(
                indexRoot, PortableRuntimeV2FarPackStore.ColorsPayloadKind,
                new byte[] { 77, 88, 99 }, null, out _, out _, out _, out error));
            Assert.IsTrue(File.Exists(indexPath));
            Assert.AreEqual(originalIndexLength, new FileInfo(indexPath).Length);
            Assert.IsTrue(File.Exists(Path.Combine(indexRoot, "pack-0000.pak")));
        }

        [Test]
        public void SimplifierGeometryAndColorSourceRemapDoNotDependOnConditionColors()
        {
            Vector3[] vertices =
            {
                Vector3.zero,
                new Vector3(0f, 0f, -3f),
                new Vector3(-2f, 0f, -2f),
                new Vector3(-3f, 0f, 0f),
                new Vector3(-2f, 0f, 2f),
                new Vector3(0f, 0f, 3f),
                new Vector3(2f, 0f, 2f),
                new Vector3(3f, 0f, 0f),
            };
            int[] indices = new int[7 * 3];
            for (int triangle = 0; triangle < 7; triangle++)
            {
                indices[triangle * 3] = 0;
                indices[triangle * 3 + 1] = triangle + 1;
                indices[triangle * 3 + 2] = (triangle + 1) % 7 + 1;
            }
            Vector3[] normals = new Vector3[vertices.Length];
            Color32[] firstColors = new Color32[vertices.Length];
            Color32[] secondColors = new Color32[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                normals[i] = Vector3.up;
                firstColors[i] = new Color32((byte)(30 + i * 9), (byte)(80 + i * 7), (byte)(120 + i * 5), 255);
                secondColors[i] = new Color32((byte)(200 - i * 7), (byte)(35 + i * 11), (byte)(60 + i * 13), 255);
            }
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            for (int i = 1; i < vertices.Length; i++)
                bounds.Encapsulate(vertices[i]);

            PortableRuntimeV2FarMeshSimplificationResult first =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, firstColors, indices, bounds,
                    0.85f, 1f, 0, 1, null);
            PortableRuntimeV2FarMeshSimplificationResult second =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, secondColors, indices, bounds,
                    0.85f, 1f, 0, 1, null);

            CollectionAssert.AreEqual(first.Vertices, second.Vertices);
            CollectionAssert.AreEqual(first.Normals, second.Normals);
            CollectionAssert.AreEqual(first.Indices, second.Indices);
            CollectionAssert.AreEqual(first.ColorSourceIndices, second.ColorSourceIndices);
            Assert.AreEqual(first.ColorSourceIndices.Length, first.Vertices.Length);
            for (int i = 0; i < first.ColorSourceIndices.Length; i++)
            {
                Assert.AreEqual(firstColors[first.ColorSourceIndices[i]], first.Colors[i]);
                Assert.AreEqual(secondColors[second.ColorSourceIndices[i]], second.Colors[i]);
            }
        }

        [Test]
        public void ClimateAndColorVariantsShareGeometryIdentityButKeepExactMappingsSeparate()
        {
            Color32[] firstColors =
            {
                new Color32(180, 120, 80, 255),
                new Color32(100, 140, 170, 255),
                new Color32(210, 190, 130, 255),
            };
            Color32[] secondColors =
            {
                new Color32(60, 110, 70, 255),
                new Color32(70, 100, 130, 255),
                new Color32(120, 150, 90, 255),
            };
            Mesh source = MakeTriangleMesh(firstColors);
            Mesh firstProxy = MakeTriangleMesh(firstColors);
            Mesh secondProxy = MakeTriangleMesh(secondColors);
            GameObject owner = new GameObject("FAR shared geometry identity contract");

            try
            {
                DaggerfallWorkshop.DaggerfallMesh daggerfallMesh =
                    owner.AddComponent<DaggerfallWorkshop.DaggerfallMesh>();
                daggerfallMesh.Climate = DaggerfallWorkshop.ClimateBases.Temperate;
                daggerfallMesh.Season = DaggerfallWorkshop.ClimateSeason.Summer;
                daggerfallMesh.WindowStyle = DaggerfallWorkshop.WindowStyle.Day;

                Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
                MethodInfo createContext = cookerType.GetMethod(
                    "TryCreateFarSharedContext",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(createContext, "The FAR cooker must expose its shared-identity builder to this contract.");

                string firstError;
                object first = CreateFarSharedContext(
                    createContext, source, daggerfallMesh, firstProxy, 101UL, out firstError);
                Assert.IsNotNull(first, firstError);

                daggerfallMesh.Climate = DaggerfallWorkshop.ClimateBases.Swamp;
                daggerfallMesh.Season = DaggerfallWorkshop.ClimateSeason.Winter;
                daggerfallMesh.WindowStyle = DaggerfallWorkshop.WindowStyle.Night;
                string conditionError;
                object conditionVariant = CreateFarSharedContext(
                    createContext, source, daggerfallMesh, firstProxy, 101UL, out conditionError);
                Assert.IsNotNull(conditionVariant, conditionError);

                daggerfallMesh.Climate = DaggerfallWorkshop.ClimateBases.Temperate;
                daggerfallMesh.Season = DaggerfallWorkshop.ClimateSeason.Summer;
                daggerfallMesh.WindowStyle = DaggerfallWorkshop.WindowStyle.Day;
                string colorError;
                object colorVariant = CreateFarSharedContext(
                    createContext, source, daggerfallMesh, secondProxy, 202UL, out colorError);
                Assert.IsNotNull(colorVariant, colorError);

                string geometryIdentity = GetContextString(first, "GeometryIdentity");
                Assert.AreEqual(geometryIdentity, GetContextString(conditionVariant, "GeometryIdentity"));
                Assert.AreEqual(geometryIdentity, GetContextString(colorVariant, "GeometryIdentity"));
                Assert.AreEqual(GetContextString(first, "SourceFingerprint"),
                    GetContextString(conditionVariant, "SourceFingerprint"));
                Assert.AreEqual(GetContextString(first, "SourceFingerprint"),
                    GetContextString(colorVariant, "SourceFingerprint"));

                Assert.AreNotEqual(GetContextString(first, "MappingId"),
                    GetContextString(conditionVariant, "MappingId"),
                    "Climate, season, and window presentation must keep their exact condition mapping.");
                Assert.AreNotEqual(GetContextString(first, "MappingId"),
                    GetContextString(colorVariant, "MappingId"),
                    "Different source colors must keep an exact color mapping.");
                Assert.AreEqual(GetContextString(first, "InputColorFingerprint"),
                    GetContextString(conditionVariant, "InputColorFingerprint"));
                Assert.AreNotEqual(GetContextString(first, "InputColorFingerprint"),
                    GetContextString(colorVariant, "InputColorFingerprint"));
            }
            finally
            {
                if (owner != null)
                    UnityEngine.Object.DestroyImmediate(owner);
                if (source != null)
                    UnityEngine.Object.DestroyImmediate(source);
                if (firstProxy != null)
                    UnityEngine.Object.DestroyImmediate(firstProxy);
                if (secondProxy != null)
                    UnityEngine.Object.DestroyImmediate(secondProxy);
            }
        }

        [Test]
        public void BatchAndRangePathsShareGeometryAndOnlyPrepareMutatesThePackedCache()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"))
                .Replace("\r\n", "\n");
            string batchPath = GetSourceRegion(
                cookerSource,
                "private IEnumerator ProcessFarTargetRoutine(",
                "private IEnumerator SampleSequentialMaterialColorsRoutine(");
            string rangePath = GetSourceRegion(
                cookerSource,
                "private static bool ProcessFarTarget(",
                "private static bool TrySelectFourIdentities(");

            AssertSharedFarPath(batchPath, "batch cooker");
            AssertSharedFarPath(rangePath, "condition-range cooker");
        }

        [Test]
        public void SourceBoundsAndSubmeshLayoutCannotReuseAProxyOnlyGeometryIdentity()
        {
            Mesh source = MakeTriangleMesh(new[] { new Color32(1, 2, 3, 255), new Color32(1, 2, 3, 255), new Color32(1, 2, 3, 255) });
            Mesh proxy = UnityEngine.Object.Instantiate(source);
            GameObject go = new GameObject("FAR source invariant contract");
            try
            {
                var dm = go.AddComponent<DaggerfallWorkshop.DaggerfallMesh>();
                MethodInfo method = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod("TryCreateFarSharedContext", BindingFlags.Static | BindingFlags.NonPublic);
                object first = CreateFarSharedContext(method, source, dm, proxy, 1UL, out string error);
                Assert.IsNotNull(first, error);
                string firstIdentity = GetContextString(first, "GeometryIdentity");
                source.bounds = new Bounds(source.bounds.center, source.bounds.size + Vector3.one);
                object boundsChanged = CreateFarSharedContext(method, source, dm, proxy, 1UL, out error);
                Assert.IsNotNull(boundsChanged, error);
                Assert.AreNotEqual(firstIdentity, GetContextString(boundsChanged, "GeometryIdentity"));
                source.bounds = proxy.bounds;
                source.subMeshCount = 2;
                source.SetTriangles(new[] { 0, 1, 2 }, 1);
                object layoutChanged = CreateFarSharedContext(method, source, dm, proxy, 1UL, out error);
                Assert.IsNotNull(layoutChanged, error);
                Assert.AreNotEqual(firstIdentity, GetContextString(layoutChanged, "GeometryIdentity"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(proxy);
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        private string WritePayload(byte[] bytes, byte kind)
        {
            return WritePayloadAt(testRoot, bytes, kind);
        }

        private static object CreateFarSharedContext(
            MethodInfo method,
            Mesh source,
            DaggerfallWorkshop.DaggerfallMesh daggerfallMesh,
            Mesh baseProxy,
            ulong inputMeshHash,
            out string error)
        {
            object[] arguments =
            {
                "SHARED.RMB",
                source,
                new Material[0],
                new int[0],
                1,
                false,
                0UL,
                daggerfallMesh,
                baseProxy,
                new[] { 0.62f },
                inputMeshHash,
                null,
                null,
            };
            bool created = (bool)method.Invoke(null, arguments);
            error = arguments[12] as string;
            return created ? arguments[11] : null;
        }

        private static string GetContextString(object context, string fieldName)
        {
            Assert.IsNotNull(context);
            FieldInfo field = context.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing FAR shared-context field: " + fieldName);
            return field.GetValue(context) as string;
        }

        private static string GetSourceRegion(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Missing source region start: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, "Missing source region end: " + endMarker);
            return source.Substring(start, end - start);
        }

        private static void AssertSharedFarPath(string source, string pathName)
        {
            Assert.IsTrue(source.Contains("TryCreateFarSharedContext(") || source.Contains("TryCreateFarSharedContextCore("), pathName);
            StringAssert.Contains("TryReadFarSharedCandidate(", source, pathName);
            StringAssert.Contains(
                "sharedContext, baseProxy, operation == JobOperation.Prepare",
                source,
                pathName + " must only reuse an unmapped geometry while preparing.");
            StringAssert.Contains(
                "operation == JobOperation.Prepare && !exactSharedMappingHit",
                source,
                pathName + " must only persist a new exact mapping while preparing.");
            StringAssert.Contains("TryPersistFarSharedCandidate(", source, pathName);
            StringAssert.Contains("TryReadFarCacheRecord(", source, pathName);
            StringAssert.Contains(
                "operation != JobOperation.Prepare",
                source,
                pathName + " must keep legacy FAR reads outside Prepare.");
            StringAssert.DoesNotContain("PocCache.TryWrite(\"far\"", source, pathName);
        }

        private static Mesh MakeTriangleMesh(Color32[] colors)
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.colors32 = colors;
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static byte[] SerializeColors(Color32[] colors)
        {
            byte[] bytes;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarSharedResourceCodec.TrySerializeColors(
                colors, out bytes, out error), error);
            return bytes;
        }

        private static string WritePayloadAt(string root, byte[] bytes, byte kind)
        {
            string id;
            bool reused;
            long written;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryWritePayload(
                root, kind, bytes, null, out id, out reused, out written, out error), error);
            return id;
        }

        private void AssertPayloadReadable(string id, byte kind, byte[] expected)
        {
            byte[] payload;
            bool hit;
            string error;
            Assert.IsTrue(PortableRuntimeV2FarPackStore.TryReadPayload(
                testRoot, id, kind, out payload, out hit, out error), error);
            Assert.IsTrue(hit);
            CollectionAssert.AreEqual(expected, payload);
        }

        private bool WriteMapping(
            string mappingName,
            PortableRuntimeV2FarSharedGeometryPayload geometry,
            Color32[] inputColors,
            string geometryPayloadId,
            string colorPayloadId,
            int climate,
            int season,
            int windowStyle,
            ulong inputMeshHash,
            ulong candidateMeshHash,
            out string error)
        {
            long bytesWritten;
            return PortableRuntimeV2FarPackStore.TryWriteMapping(
                testRoot, MakeMappingId(mappingName), geometryPayloadId, colorPayloadId,
                geometry.GeometrySourceFingerprint, geometry.PolicyFingerprint,
                PortableRuntimeV2FarSharedResourceCodec.ComputeColorFingerprint(inputColors),
                climate, season, windowStyle, inputMeshHash, candidateMeshHash,
                null, out bytesWritten, out error);
        }

        private static PortableRuntimeV2FarSharedGeometryPayload MakeGeometry()
        {
            Vector3[] vertices = { Vector3.zero, Vector3.right, Vector3.up };
            Vector3[] normals = { Vector3.forward, Vector3.forward, Vector3.forward };
            int[] indices = { 0, 1, 2 };
            int[] colorMap = { 0, 1, 2 };
            Bounds bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(1f, 1f, 0f));
            string geometryIdentity = Fingerprint("geometry-identity");
            string sourceFingerprint = Fingerprint("source");
            string policyFingerprint = Fingerprint("policy");
            string inputGeometryFingerprint =
                PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(
                    vertices, normals, indices, bounds, null, 1);
            PortableRuntimeV2FarSharedGeometryPayload geometry = new PortableRuntimeV2FarSharedGeometryPayload
            {
                GeometryIdentity = geometryIdentity,
                GeometrySourceFingerprint = sourceFingerprint,
                PolicyFingerprint = policyFingerprint,
                InputGeometryFingerprint = inputGeometryFingerprint,
                SourceColorCount = 3,
                VertexCount = 3,
                TriangleCount = 1,
                TargetTriangles = 1,
                TargetTriangleRatio = 1f,
                Vertices = vertices,
                Normals = normals,
                ColorSourceIndices = colorMap,
                Indices = indices,
                Bounds = bounds,
            };
            geometry.CandidateGeometryFingerprint =
                PortableRuntimeV2FarSharedResourceCodec.ComputeGeometryFingerprint(
                    vertices, normals, indices, bounds, colorMap, 1);
            return geometry;
        }

        private static byte[] MakeBytes(int count, int seed)
        {
            byte[] bytes = new byte[count];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = (byte)((i * 73 + seed * 19) & 0xff);
            return bytes;
        }

        private static string MakeMappingId(string value)
        {
            return Fingerprint("mapping:" + value);
        }

        private static string Fingerprint(string value)
        {
            return PortableRuntimeV2FarSharedResourceCodec.ComputeFingerprint(Encoding.UTF8.GetBytes(value));
        }
    }
}
