#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2VisibilityManagerContractTests
    {
        private sealed class TestGroup : IPortableRuntimeV2VisibilityGroup
        {
            public bool Alive = true;
            public bool AllowChanges = true;
            public bool CanProvideBounds = true;
            public bool Suppressed;
            public int ApplyCount;
            public Bounds Bounds = new Bounds(Vector3.zero, Vector3.one);

            public bool IsAlive { get { return Alive; } }
            public int VisibilitySuppressedRendererCount { get { return Suppressed ? 1 : 0; } }

            public bool TryGetVisibilityBounds(out Bounds bounds)
            {
                bounds = Bounds;
                return Alive && CanProvideBounds;
            }

            public bool TrySetVisibilitySuppressed(bool suppressed)
            {
                if (!Alive || !AllowChanges)
                    return false;
                Suppressed = suppressed;
                ApplyCount++;
                return true;
            }
        }

        private sealed class TestProvider : IPortableRuntimeV2VisibilityProvider
        {
            public bool Succeeds = true;
            public PortableRuntimeV2VisibilityState Result = PortableRuntimeV2VisibilityState.Occluded;
            public int Calls;
            public Bounds LastBounds;

            public bool TryEvaluate(
                IPortableRuntimeV2VisibilityGroup group,
                Bounds worldBounds,
                Camera camera,
                out PortableRuntimeV2VisibilityState state)
            {
                Calls++;
                LastBounds = worldBounds;
                state = Result;
                return Succeeds;
            }
        }

        private PortableRuntimeV2VisibilityManager manager;
        private GameObject cameraObject;

        [TearDown]
        public void TearDown()
        {
            if (manager != null && !manager.IsDisposed)
            {
                string ignored;
                manager.TryDispose(out ignored);
            }
            if (cameraObject != null)
                Object.DestroyImmediate(cameraObject);
        }

        [Test]
        public void UnknownAndMissingProviderRemainVisibleAndRegistrationIsDeterministic()
        {
            manager = CreateManager(null, 4, 2);
            TestGroup first = new TestGroup();
            TestGroup second = new TestGroup();

            Assert.IsTrue(manager.Register(first));
            Assert.IsTrue(manager.Register(first), "Duplicate registration must be idempotent.");
            Assert.IsTrue(manager.Register(second));
            Assert.AreEqual(2, manager.RegisteredGroupCount);

            manager.Tick(CreateCamera(), 1f, true);

            PortableRuntimeV2VisibilityManagerStatus status = manager.GetStatus();
            Assert.AreEqual(2, status.UnknownFailVisible);
            Assert.AreEqual(0, status.OccludedGroups);
            Assert.AreEqual(0, status.SuppressedRenderers);
            Assert.IsFalse(first.Suppressed);
            Assert.IsFalse(second.Suppressed);
            Assert.IsTrue(manager.Unregister(first));
            Assert.IsFalse(manager.Unregister(first));
            Assert.AreEqual(1, manager.RegisteredGroupCount);
        }

        [Test]
        public void ProviderWorkIsBudgetedAndInvalidationRestoresEveryGroupImmediately()
        {
            TestProvider provider = new TestProvider();
            manager = CreateManager(provider, 5, 2);
            TestGroup[] groups = new TestGroup[5];
            for (int i = 0; i < groups.Length; i++)
            {
                groups[i] = new TestGroup();
                Assert.IsTrue(manager.Register(groups[i]));
            }

            Camera camera = CreateCamera();
            manager.Tick(camera, 1f, true);
            Assert.AreEqual(2, provider.Calls);
            Assert.AreEqual(2, manager.GetStatus().TestedThisTick);
            Assert.AreEqual(5, manager.GetStatus().UnknownFailVisible,
                "One occlusion result is insufficient evidence to suppress a group.");
            for (int i = 0; i < groups.Length; i++)
                Assert.IsFalse(groups[i].Suppressed);

            manager.Tick(camera, 1.11f, true);
            Assert.AreEqual(2, manager.GetStatus().TestedThisTick);
            manager.Tick(camera, 1.22f, true);
            Assert.AreEqual(2, manager.GetStatus().TestedThisTick);
            Assert.AreEqual(1, manager.GetStatus().OccludedGroups);
            Assert.IsTrue(groups[0].Suppressed);
            manager.Tick(camera, 1.33f, true);
            Assert.AreEqual(2, manager.GetStatus().TestedThisTick);
            Assert.AreEqual(3, manager.GetStatus().OccludedGroups);

            Assert.IsTrue(manager.InvalidateAll());
            for (int i = 0; i < groups.Length; i++)
                Assert.IsFalse(groups[i].Suppressed,
                    "Invalidated proofs must restore the current visible tier before any new sample.");
            Assert.AreEqual(5, manager.GetStatus().UnknownFailVisible);
            Assert.AreEqual(0, manager.GetStatus().SuppressedRenderers);
        }

        [Test]
        public void ProviderFailureUnknownAndInvalidStateFailVisible()
        {
            TestProvider provider = new TestProvider { Succeeds = false };
            manager = CreateManager(provider, 2, 2);
            TestGroup group = new TestGroup();
            Assert.IsTrue(manager.Register(group));

            manager.Tick(CreateCamera(), 1f, true);
            Assert.IsFalse(group.Suppressed);
            Assert.AreEqual(1, manager.GetStatus().UnknownFailVisible);
            Assert.GreaterOrEqual(manager.GetStatus().ProviderFailures, 1);

            provider.Succeeds = true;
            provider.Result = (PortableRuntimeV2VisibilityState)255;
            manager.Tick(CreateCamera(), 1.2f, true);
            Assert.IsFalse(group.Suppressed);
            Assert.AreEqual(1, manager.GetStatus().UnknownFailVisible);
        }

        [Test]
        public void MissingOrInvalidGroupBoundsFailVisibleWithoutCallingProvider()
        {
            TestProvider provider = new TestProvider();
            manager = CreateManager(provider, 1, 1);
            TestGroup group = new TestGroup();
            Assert.IsTrue(manager.Register(group));

            group.CanProvideBounds = false;
            manager.Tick(CreateCamera(), 1f, true);
            Assert.AreEqual(0, provider.Calls);

            group.CanProvideBounds = true;
            group.Bounds = new Bounds(
                new Vector3(float.NaN, 0f, 0f), Vector3.one);
            manager.Tick(CreateCamera(), 1.11f, true);

            Assert.AreEqual(0, provider.Calls);
            Assert.IsFalse(group.Suppressed);
            Assert.AreEqual(1, manager.GetStatus().UnknownFailVisible);
        }

        [Test]
        public void DestroyedGroupsArePrunedWithoutRetainingRendererReferences()
        {
            TestProvider provider = new TestProvider();
            manager = CreateManager(provider, 2, 1);
            TestGroup destroyed = new TestGroup();
            TestGroup live = new TestGroup();
            Assert.IsTrue(manager.Register(destroyed));
            Assert.IsTrue(manager.Register(live));
            destroyed.Alive = false;

            manager.Tick(CreateCamera(), 1f, true);

            Assert.AreEqual(1, manager.RegisteredGroupCount);
            Assert.IsTrue(manager.Unregister(live));
            Assert.AreEqual(0, manager.RegisteredGroupCount);
        }

        [Test]
        public void FailedRestorationRetainsTheLeaseUntilOwnershipReturns()
        {
            TestProvider provider = new TestProvider();
            manager = CreateManager(provider, 1, 1);
            TestGroup group = new TestGroup();
            Assert.IsTrue(manager.Register(group));
            manager.Tick(CreateCamera(), 1f, true);
            manager.Tick(CreateCamera(), 1.11f, true);
            Assert.IsTrue(group.Suppressed);

            group.AllowChanges = false;
            string error;
            Assert.IsFalse(manager.TryDispose(out error));
            Assert.IsFalse(manager.IsDisposed);
            Assert.AreEqual(1, manager.RegisteredGroupCount);

            group.AllowChanges = true;
            Assert.IsTrue(manager.TryDispose(out error));
            Assert.IsTrue(manager.IsDisposed);
            Assert.IsFalse(group.Suppressed);
            Assert.AreEqual(0, manager.RegisteredGroupCount);
        }

        [Test]
        public void InvalidatedVisibleProofReportsUnknownWithoutTouchingVisibleGroup()
        {
            TestProvider provider = new TestProvider
            {
                Result = PortableRuntimeV2VisibilityState.Visible,
            };
            manager = CreateManager(provider, 1, 1);
            TestGroup group = new TestGroup();
            Assert.IsTrue(manager.Register(group));
            int applyCountAfterRegistration = group.ApplyCount;

            manager.Tick(CreateCamera(), 1f, true);
            Assert.AreEqual(1, manager.GetStatus().VisibleGroups);
            Assert.IsTrue(manager.InvalidateAll());

            Assert.AreEqual(applyCountAfterRegistration, group.ApplyCount,
                "Invalidation must not call the renderer lease for an already visible group.");
            Assert.AreEqual(1, manager.GetStatus().UnknownFailVisible,
                "Invalidated cached visibility cannot remain reported as current.");
        }

        [Test]
        public void ManagerUsesOnlyExplicitBoundedRegistrationAndNoSceneScan()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(root,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityManager.cs"));

            StringAssert.DoesNotContain("FindObjectsOfType", source);
            StringAssert.DoesNotContain("FindObjectsByType", source);
            StringAssert.DoesNotContain("Resources.Find", source);
            StringAssert.Contains("new Slot[settings.Capacity]", source);
            StringAssert.Contains("testedThisTick < settings.EvaluationBudgetPerTick", source);
        }

        private PortableRuntimeV2VisibilityManager CreateManager(
            IPortableRuntimeV2VisibilityProvider provider,
            int capacity,
            int budget)
        {
            return new PortableRuntimeV2VisibilityManager(provider,
                new PortableRuntimeV2VisibilityManagerSettings(capacity, budget, 0.1f));
        }

        private Camera CreateCamera()
        {
            if (cameraObject == null)
            {
                cameraObject = new GameObject("Visibility test camera");
                cameraObject.AddComponent<Camera>();
            }
            return cameraObject.GetComponent<Camera>();
        }
    }
}
#endif
