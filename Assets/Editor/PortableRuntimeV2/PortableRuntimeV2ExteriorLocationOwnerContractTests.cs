using System;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2ExteriorLocationOwnerContractTests
    {
        private const long MiB = 1024L * 1024L;

        [Test]
        public void RegistryAllowsTwoLocationsButRejectsDuplicateAndUnknownIdentity()
        {
            PortableRuntimeV2ExteriorLocationOwnerRegistry registry =
                new PortableRuntimeV2ExteriorLocationOwnerRegistry();
            PortableRuntimeV2ExteriorLocationOwner first;
            PortableRuntimeV2ExteriorLocationOwner second;
            string error;

            Assert.IsTrue(registry.TryReserve(MakeIdentity(1), 2, 1024, 2048, out first, out error), error);
            Assert.IsTrue(registry.TryReserve(MakeIdentity(2), 3, 4096, 8192, out second, out error), error);
            Assert.AreEqual(2, registry.LocationCount);
            Assert.AreEqual(5, registry.ReservedPageCount);
            Assert.AreEqual(5120, registry.ReservedGeometryMetadataBytes);
            Assert.AreEqual(10240, registry.ReservedTextureBytes);

            PortableRuntimeV2ExteriorLocationOwner duplicate;
            Assert.IsFalse(registry.TryReserve(MakeIdentity(1), 1, 1, 1, out duplicate, out error));
            Assert.IsNull(duplicate);

            Assert.IsFalse(registry.TryRetire(MakeIdentity(99), out error));
            Assert.AreEqual(2, registry.LocationCount);
        }

        [Test]
        public void RegistryRejectsPageGeometryAndTextureBudgetOverflow()
        {
            AssertBudgetRejected(
                16, 1, 1,
                9, 1, 1,
                "page");
            AssertBudgetRejected(
                1, 40 * MiB, 1,
                1, 25 * MiB, 1,
                "geometry");
            AssertBudgetRejected(
                1, 1, 20 * MiB,
                1, 1, 13 * MiB,
                "texture");
        }

        [Test]
        public void RetireRestoresStockBeforeDisablingAndDisposingReplacementAndWaitsForRelease()
        {
            PortableRuntimeV2ExteriorLocationOwnerRegistry registry =
                new PortableRuntimeV2ExteriorLocationOwnerRegistry();
            PortableRuntimeV2ExteriorLocationIdentity identity = MakeIdentity(3);
            PortableRuntimeV2ExteriorLocationOwner owner;
            string error;
            Assert.IsTrue(registry.TryReserve(identity, 1, 100, 200, out owner, out error), error);

            GameObject stockObject = new GameObject("PortableRuntimeV2 location stock contract");
            try
            {
                MeshRenderer stockRenderer = stockObject.AddComponent<MeshRenderer>();
                stockRenderer.enabled = true;
                stockObject.layer = 4;
                PortableRuntimeV2ExteriorLocationStockRendererState stockState;
                Assert.IsTrue(PortableRuntimeV2ExteriorLocationStockRendererState.TryCapture(
                    stockRenderer, out stockState, out error), error);

                FakeReplacement replacement = new FakeReplacement(1, 100, 200);
                replacement.IsStockRestored = () => stockRenderer.enabled && stockObject.layer == 4;
                Assert.IsTrue(owner.TryPrepare(
                    replacement,
                    new[] { stockState },
                    out error), error);
                Assert.IsTrue(owner.TryCommit(out error), error);
                Assert.IsFalse(stockRenderer.enabled);
                Assert.IsTrue(replacement.IsReplacementActive);

                // Retirement must restore the exact presentation snapshot as well as enabled state.
                stockObject.layer = 7;
                Assert.IsFalse(owner.Retire(out error), "Resources are deliberately not released by Dispose.");
                Assert.IsTrue(stockRenderer.enabled);
                Assert.AreEqual(4, stockObject.layer);
                Assert.IsFalse(replacement.IsReplacementActive);
                Assert.AreEqual(1, replacement.DisposeCalls);
                Assert.IsTrue(replacement.SawRestoredStockAtDispose);
                Assert.AreEqual(1, registry.LocationCount,
                    "Retiring resources remain budgeted until the package reports release.");

                Assert.IsFalse(owner.Retire(out error));
                Assert.AreEqual(1, replacement.DisposeCalls, "Repeated retirement must not dispose twice.");

                replacement.MarkResourcesReleased();
                Assert.AreEqual(0, registry.LocationCount);
                Assert.AreEqual(PortableRuntimeV2ExteriorLocationOwnerState.Released, owner.State);
                Assert.IsTrue(owner.Retire(out error), "Retirement after release is idempotent.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stockObject);
            }
        }

        private static void AssertBudgetRejected(
            int firstPages,
            long firstGeometryBytes,
            long firstTextureBytes,
            int secondPages,
            long secondGeometryBytes,
            long secondTextureBytes,
            string budgetName)
        {
            PortableRuntimeV2ExteriorLocationOwnerRegistry registry =
                new PortableRuntimeV2ExteriorLocationOwnerRegistry();
            PortableRuntimeV2ExteriorLocationOwner first;
            PortableRuntimeV2ExteriorLocationOwner second;
            string error;
            Assert.IsTrue(registry.TryReserve(
                MakeIdentity(10), firstPages, firstGeometryBytes, firstTextureBytes,
                out first, out error), error);
            Assert.IsFalse(registry.TryReserve(
                MakeIdentity(11), secondPages, secondGeometryBytes, secondTextureBytes,
                out second, out error), budgetName + " overflow must fail closed.");
            Assert.IsNull(second);
            Assert.AreEqual(1, registry.LocationCount);
        }

        private static PortableRuntimeV2ExteriorLocationIdentity MakeIdentity(int locationIndex)
        {
            return new PortableRuntimeV2ExteriorLocationIdentity(
                new WorldGenerationId(1),
                12345,
                2,
                locationIndex,
                9);
        }

        private sealed class FakeReplacement : IPortableRuntimeV2ExteriorLocationReplacement
        {
            private readonly int pageCount;
            private readonly long geometryMetadataBytes;
            private readonly long textureBytes;

            public FakeReplacement(int pageCount, long geometryMetadataBytes, long textureBytes)
            {
                this.pageCount = pageCount;
                this.geometryMetadataBytes = geometryMetadataBytes;
                this.textureBytes = textureBytes;
            }

            public bool IsCompleteAndValidated { get { return true; } }
            public int PageCount { get { return pageCount; } }
            public long GeometryMetadataBytes { get { return geometryMetadataBytes; } }
            public long TextureBytes { get { return textureBytes; } }
            public bool IsReplacementActive { get; private set; }
            public bool AreResourcesReleased { get; private set; }
            public int DisposeCalls { get; private set; }
            public bool SawRestoredStockAtDispose { get; private set; }
            public Func<bool> IsStockRestored { get; set; }

            public bool TryEnableReplacement(out string error)
            {
                error = null;
                if (AreResourcesReleased)
                {
                    error = "Cannot enable a released replacement.";
                    return false;
                }
                IsReplacementActive = true;
                return true;
            }

            public bool TryDisableReplacement(out string error)
            {
                error = null;
                IsReplacementActive = false;
                return true;
            }

            public void Dispose()
            {
                DisposeCalls++;
                SawRestoredStockAtDispose = IsStockRestored != null && IsStockRestored();
            }

            public void MarkResourcesReleased()
            {
                AreResourcesReleased = true;
            }
        }
    }
}
