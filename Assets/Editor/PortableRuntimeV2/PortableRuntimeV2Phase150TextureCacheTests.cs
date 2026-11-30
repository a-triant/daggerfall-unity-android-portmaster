using System;
using System.IO;
using NUnit.Framework;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [TestFixture]
    public sealed class PortableRuntimeV2Phase150TextureCacheTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "dfu-phase150-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            PortableRuntimeV2TexturePackStore.InvalidateReadCache();
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2TexturePackStore.TestBoundary = null;
            PortableRuntimeV2TexturePackStore.InvalidateReadCache();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }

        static byte[] Bytes(int seed, int length)
        {
            byte[] bytes = new byte[length];
            uint state = (uint)(seed * 2654435761u + 17u);
            for (int i = 0; i < length; i++)
            {
                state = state * 1664525u + 1013904223u;
                bytes[i] = (byte)(state >> 24);
            }
            return bytes;
        }

        static PortableRuntimeV2TexturePackStore.TextureBlob Read(string root, uint key)
        {
            PortableRuntimeV2TexturePackStore.TextureBlob blob;
            string error;
            Assert.IsTrue(PortableRuntimeV2TexturePackStore.TryRead(root, key, out blob, out error), error);
            return blob;
        }

        static string GenerationFile(string root, string name)
        {
            PortableRuntimeV2TexturePackStore.Statistics stats =
                PortableRuntimeV2TexturePackStore.GetStatistics(root);
            Assert.IsNotNull(stats.Generation, stats.Error);
            return Path.Combine(root, "textures-v1", "g_" + stats.Generation, name);
        }

        [Test]
        public void PackRoundtripAndMetadata()
        {
            byte[] first = Bytes(1, 4096);
            byte[] second = Bytes(2, 2048);
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(PortableRuntimeV2TexturePackStore.MakeKey(112, 0, 0), 0x1234,
                    64, 128, 8, PortableRuntimeV2TexturePackStore.Format.Astc6x6, first);
                builder.Append(PortableRuntimeV2TexturePackStore.MakeKey(117, 2, 0), 0x5678,
                    64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc8x8, second);
                builder.Commit(2, null, 1.25);
            }

            PortableRuntimeV2TexturePackStore.Statistics stats =
                PortableRuntimeV2TexturePackStore.GetStatistics(root);
            Assert.AreEqual(2, stats.LogicalRecords);
            Assert.IsNull(stats.Error);
            Assert.AreEqual(64, stats.Generation.Length);

            var a = Read(root, PortableRuntimeV2TexturePackStore.MakeKey(112, 0, 0));
            CollectionAssert.AreEqual(first, a.Data);
            Assert.AreEqual(64, a.Width);
            Assert.AreEqual(128, a.Height);
            Assert.AreEqual(8, a.Mips);
            Assert.AreEqual(PortableRuntimeV2TexturePackStore.Format.Astc6x6, a.Format);
            Assert.AreEqual(0x1234ul, a.SourceHash);

            var b = Read(root, PortableRuntimeV2TexturePackStore.MakeKey(117, 2, 0));
            CollectionAssert.AreEqual(second, b.Data);
            Assert.AreEqual(7, b.Mips);
            Assert.AreEqual(PortableRuntimeV2TexturePackStore.Format.Astc8x8, b.Format);

            PortableRuntimeV2TexturePackStore.TextureBlob missing;
            string error;
            Assert.IsFalse(PortableRuntimeV2TexturePackStore.TryRead(root,
                PortableRuntimeV2TexturePackStore.MakeKey(1, 1, 1), out missing, out error));
            Assert.IsNull(missing);
        }

        [Test]
        public void DuplicateKeyReplacement()
        {
            byte[] first = Bytes(1, 1024);
            byte[] second = Bytes(2, 1024);
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, first);
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, second);
                builder.Commit(1, null, 0);
            }
            CollectionAssert.AreEqual(second, Read(root, 1).Data);
        }

        [Test]
        public void UncommittedBuilderDoesNotReplaceCurrentGeneration()
        {
            byte[] first = Bytes(1, 1024);
            byte[] second = Bytes(2, 1024);
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, first);
                builder.Commit(1, null, 0);
            }
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, second);
                builder.SaveState("paused", 1);
            }
            CollectionAssert.AreEqual(first, Read(root, 1).Data);
        }

        [Test]
        public void CorruptPayloadFailsClosed()
        {
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, Bytes(1, 1024));
                builder.Commit(1, null, 0);
            }
            string pack = GenerationFile(root, PortableRuntimeV2TexturePackStore.PackName);
            byte[] bytes = File.ReadAllBytes(pack);
            bytes[bytes.Length - 1] ^= 0x40;
            File.WriteAllBytes(pack, bytes);
            PortableRuntimeV2TexturePackStore.InvalidateReadCache();
            PortableRuntimeV2TexturePackStore.TextureBlob blob;
            string error;
            Assert.IsFalse(PortableRuntimeV2TexturePackStore.TryRead(root, 1, out blob, out error));
            Assert.IsNotNull(error);
        }

        [Test]
        public void CorruptIndexFailsClosed()
        {
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, false, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, Bytes(1, 1024));
                builder.Commit(1, null, 0);
            }
            string index = GenerationFile(root, PortableRuntimeV2TexturePackStore.IndexName);
            byte[] bytes = File.ReadAllBytes(index);
            bytes[PortableRuntimeV2TexturePackStore.HeaderBytes] ^= 0x20;
            File.WriteAllBytes(index, bytes);
            PortableRuntimeV2TexturePackStore.InvalidateReadCache();
            PortableRuntimeV2TexturePackStore.TextureBlob blob;
            string error;
            Assert.IsFalse(PortableRuntimeV2TexturePackStore.TryRead(root, 1, out blob, out error));
            Assert.IsNotNull(error);
        }

        [Test]
        public void ResumesFreshStaging()
        {
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, true, false))
            {
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, Bytes(1, 1024));
                builder.SaveState("paused", 3.5);
            }
            PortableRuntimeV2TexturePackStore.InvalidateReadCache();
            using (var builder = new PortableRuntimeV2TexturePackStore.Builder(root, true, true))
            {
                Assert.AreEqual(3.5, builder.PriorActiveSeconds, 0.0001);
                var blob = Read(builder, 1);
                CollectionAssert.AreEqual(Bytes(1, 1024), blob.Data);
                builder.Append(1, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, Bytes(1, 1024));
                builder.Append(2, 0, 64, 64, 7, PortableRuntimeV2TexturePackStore.Format.Astc6x6, Bytes(2, 1024));
                builder.Commit(2, null, 4.0);
            }
            CollectionAssert.AreEqual(Bytes(2, 1024), Read(root, 2).Data);
        }

        static PortableRuntimeV2TexturePackStore.TextureBlob Read(
            PortableRuntimeV2TexturePackStore.Builder builder, uint key)
        {
            PortableRuntimeV2TexturePackStore.TextureBlob blob;
            Assert.IsTrue(builder.TryRead(key, out blob));
            return blob;
        }

        [Test]
        public void DependencyPlanOrder()
        {
            var empty = PortableRuntimeV2PreparationDependency.Load(root);
            var plan = PortableRuntimeV2PreparationDependency.Evaluate(empty);
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Missing, plan.Textures.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Textures,
                PortableRuntimeV2PreparationDependency.Stage.Array,
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);

            string textures = new string('a', 64);
            string arrays = new string('b', 64);
            string fars = new string('c', 64);
            string error;
            Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordTextures(
                root, textures, 2, "fast", "6x6", out error), error);
            plan = PortableRuntimeV2PreparationDependency.Evaluate(
                PortableRuntimeV2PreparationDependency.Load(root));
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Ready, plan.Textures.State);
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Missing, plan.Array.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Array,
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);

            Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordArray(root, arrays, out error), error);
            plan = PortableRuntimeV2PreparationDependency.Evaluate(
                PortableRuntimeV2PreparationDependency.Load(root));
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Ready, plan.Array.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);

            Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordFar(root, fars, out error), error);
            plan = PortableRuntimeV2PreparationDependency.Evaluate(
                PortableRuntimeV2PreparationDependency.Load(root));
            Assert.AreEqual(0, plan.Plan.Count);

            string newTextures = new string('d', 64);
            Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordTextures(
                root, newTextures, 2, "fast", "6x6", out error), error);
            plan = PortableRuntimeV2PreparationDependency.Evaluate(
                PortableRuntimeV2PreparationDependency.Load(root));
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Stale, plan.Array.State);
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Stale, plan.Far.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Array,
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);

            plan = PortableRuntimeV2PreparationDependency.Evaluate(
                PortableRuntimeV2PreparationDependency.Load(root), "medium", "6x6");
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Stale, plan.Textures.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Textures,
                PortableRuntimeV2PreparationDependency.Stage.Array,
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);
        }

        [Test]
        public void ArrayRequiresTextures()
        {
            string error;
            Assert.IsFalse(PortableRuntimeV2PreparationDependency.TryRecordArray(
                root, new string('b', 64), out error));
            Assert.IsNotNull(error);
        }

        [Test]
        public void CorruptDependencyStateFailsClosed()
        {
            File.WriteAllText(Path.Combine(root, PortableRuntimeV2PreparationDependency.StateFileName),
                "schema=1\ntextureGeneration=not-a-generation\n");
            var snapshot = PortableRuntimeV2PreparationDependency.Load(root);
            Assert.IsNotNull(snapshot.Error);
            var plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot);
            Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Failed, plan.Textures.State);
            CollectionAssert.AreEqual(new[]
            {
                PortableRuntimeV2PreparationDependency.Stage.Textures,
                PortableRuntimeV2PreparationDependency.Stage.Array,
                PortableRuntimeV2PreparationDependency.Stage.Far,
            }, plan.Plan);
        }
    }
}
