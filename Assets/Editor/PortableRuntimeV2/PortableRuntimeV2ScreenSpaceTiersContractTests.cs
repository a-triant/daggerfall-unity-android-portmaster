#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2ScreenSpaceTiersContractTests
    {
        private GameObject cameraObject;
        private Camera camera;
        private GameObject targetObject;
        private PortableRuntimeV2ScreenSpaceTierManager manager;

        [TearDown]
        public void TearDown()
        {
            if (manager != null && !manager.IsDisposed)
            {
                string ignored;
                manager.ClearAndRestore(out ignored);
                manager.Dispose();
            }
            manager = null;
            if (targetObject != null)
                Object.DestroyImmediate(targetObject);
            if (cameraObject != null)
                Object.DestroyImmediate(cameraObject);
        }

        [Test]
        public void ProjectedMetricReportsPixelsAndClipsAtViewportEdges()
        {
            CreateOrthographicCamera();
            Bounds centered = new Bounds(new Vector3(0f, 0f, 10f), new Vector3(2f, 2f, 0.2f));
            float areaFraction;
            float pixelArea;
            Assert.IsTrue(PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                camera, centered, out areaFraction));
            Assert.IsTrue(PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisiblePixelArea(
                camera, centered, out pixelArea));
            Assert.That(areaFraction, Is.EqualTo(0.04f).Within(0.001f));
            Assert.That(pixelArea, Is.EqualTo(
                areaFraction * camera.pixelRect.width * camera.pixelRect.height).Within(0.1f));

            Bounds edge = new Bounds(new Vector3(5.5f, 0f, 10f), new Vector3(2f, 2f, 0.2f));
            Assert.IsTrue(PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                camera, edge, out areaFraction));
            Assert.That(areaFraction, Is.GreaterThan(0f));
            Assert.That(areaFraction, Is.LessThan(0.04f));
        }

        [Test]
        public void ProjectedMetricHandlesBehindCameraAndNearPlaneCrossingConservatively()
        {
            CreateOrthographicCamera();
            float areaFraction;
            Bounds behind = new Bounds(new Vector3(0f, 0f, -10f), Vector3.one);
            Assert.IsTrue(PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                camera, behind, out areaFraction));
            Assert.AreEqual(0f, areaFraction);

            Bounds nearPlaneCrossing = new Bounds(
                new Vector3(0f, 0f, camera.nearClipPlane + 0.05f),
                new Vector3(0.1f, 0.1f, 0.2f));
            Assert.IsTrue(PortableRuntimeV2ScreenSpaceBoundsMetric.TryCalculateVisibleAreaFraction(
                camera, nearPlaneCrossing, out areaFraction));
            Assert.AreEqual(1f, areaFraction,
                "A box crossing the near plane must promote conservatively instead of producing an unstable projection.");
        }

        [Test]
        public void ClassificationUsesCentralThresholdsAndHysteresis()
        {
            PortableRuntimeV2ScreenSpaceTierSettings settings = Settings(4, 2, 1);
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.01f, PortableRuntimeV2ScreenSpaceTier.Far, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.04f, PortableRuntimeV2ScreenSpaceTier.Far, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.16f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));

            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.12f, PortableRuntimeV2ScreenSpaceTier.Near, settings),
                "Near stays Near above its lower exit threshold even before the higher enter threshold is crossed.");
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.09f, PortableRuntimeV2ScreenSpaceTier.Near, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.02f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.01f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(3, System.Enum.GetValues(typeof(PortableRuntimeV2ScreenSpaceTier)).Length,
                "Far is a real visual tier; the tier model has no Disabled state.");
        }

        [Test]
        public void DistanceBandsAndProjectedAreaCombineWithHysteresis()
        {
            PortableRuntimeV2ScreenSpaceTierSettings settings =
                PortableRuntimeV2ScreenSpaceTierSettings.Default;
            Assert.IsTrue(settings.IsValid);

            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 30f, PortableRuntimeV2ScreenSpaceTier.Far, settings),
                "Targets within the Near distance band keep the full detail baseline.");
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 100f, PortableRuntimeV2ScreenSpaceTier.Far, settings),
                "The Mid distance band cannot fall through to the coarser Far representation.");
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 250f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.04f, 250f, PortableRuntimeV2ScreenSpaceTier.Far, settings),
                "Projected size promotes a distant target that still occupies meaningful pixels.");
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.16f, 250f, PortableRuntimeV2ScreenSpaceTier.Far, settings),
                "A very large distant silhouette can promote to Near while it fills the view.");

            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 54f, PortableRuntimeV2ScreenSpaceTier.Near, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 56f, PortableRuntimeV2ScreenSpaceTier.Near, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 46f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 44f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 195f, PortableRuntimeV2ScreenSpaceTier.Far, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 189f, PortableRuntimeV2ScreenSpaceTier.Far, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 205f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far,
                PortableRuntimeV2ScreenSpaceTierManager.Classify(
                    0.001f, 211f, PortableRuntimeV2ScreenSpaceTier.Mid, settings));

            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new PortableRuntimeV2ScreenSpaceTierSettings(
                    4, 2, 1, 0.10f, 0.14f, 0.10f, 0.025f, 0.018f, 0.10f, 4f,
                    50f, 10f, 60f, 10f),
                "Overlapping Near/Far hysteresis bands are rejected at configuration time.");
        }

        [Test]
        public void RegistryEnforcesCapacityExactDuplicateAndExactUnregister()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(2, 1, 0));
            FakeTierTarget first = new FakeTierTarget(new Bounds(Vector3.zero, Vector3.one));
            FakeTierTarget second = new FakeTierTarget(new Bounds(Vector3.zero, Vector3.one));
            FakeTierTarget third = new FakeTierTarget(new Bounds(Vector3.zero, Vector3.one));
            string error;

            Assert.IsTrue(manager.Register(first, out error), error);
            Assert.IsFalse(manager.Register(first, out error));
            Assert.IsFalse(manager.Unregister(second, out error),
                "An equal-looking but distinct target instance must not unregister another registration.");
            Assert.IsTrue(manager.Register(second, out error), error);
            Assert.IsFalse(manager.Register(third, out error));
            Assert.AreEqual(2, manager.RegisteredTargetCount);

            Assert.IsTrue(manager.Unregister(first, out error), error);
            Assert.IsTrue(first.WasRestored);
            Assert.IsTrue(manager.Register(third, out error), error);
            Assert.AreEqual(2, manager.RegisteredTargetCount);
        }

        [Test]
        public void ExplicitReapplicationRetriesTheCurrentTierWithoutCameraOrTierChange()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(
                Settings(2, 2, 1, 5f, 1f, 15f, 2f));
            FakeTierTarget target = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 20f), new Vector3(4f, 4f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);

            camera.orthographicSize = 20f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, target.CurrentTier);
            int applyCount = target.ApplyCount;

            manager.RequestCurrentTierReapplication();
            Assert.AreEqual(1, manager.Evaluate(camera, 0.01f),
                "An explicit reapply request bypasses the normal sample cadence but stays within the per-tick budget.");
            Assert.AreEqual(applyCount + 1, target.ApplyCount,
                "The current tier must be applied again even when camera pose and classified tier are unchanged.");
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, target.CurrentTier);

            manager.Evaluate(camera, 0.02f);
            Assert.AreEqual(applyCount + 1, target.ApplyCount,
                "The reapply request is one-shot and must not turn into per-frame target application.");
        }

        [Test]
        public void RotatingEvaluationHonorsCadenceAndPerTickBudget()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(5, 2, 0));
            FakeTierTarget[] targets = new FakeTierTarget[5];
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i] = new FakeTierTarget(new Bounds(
                    new Vector3(i * 0.25f, 0f, 10f), new Vector3(0.5f, 0.5f, 0.1f)));
                string error;
                Assert.IsTrue(manager.Register(targets[i], out error), error);
            }

            Assert.AreEqual(2, manager.Evaluate(camera, 0f));
            Assert.AreEqual(2, manager.TotalEvaluations);
            Assert.AreEqual(0, manager.Evaluate(camera, 0.05f),
                "A call inside the configured interval must do no projected-bounds work.");
            Assert.AreEqual(2, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(4, manager.TotalEvaluations);
            Assert.AreEqual(2, manager.Evaluate(camera, 0.22f));
            Assert.AreEqual(6, manager.TotalEvaluations,
                "Rotating evaluation continues around the fixed registry without exceeding the per-tick budget.");
        }

        [Test]
        public void ManagerMovesReversiblyThroughFarMidAndNearWithHysteresis()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(
                Settings(2, 2, 1, 5f, 1f, 15f, 2f));
            FakeTierTarget target = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 20f), new Vector3(4f, 4f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);

            camera.orthographicSize = 20f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, target.CurrentTier);

            camera.orthographicSize = 10f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid, target.CurrentTier);

            camera.orthographicSize = 5f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.22f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, target.CurrentTier);

            camera.orthographicSize = 5.5f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.33f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, target.CurrentTier,
                "Hysteresis prevents a downgrade immediately below the Near entry threshold.");

            camera.orthographicSize = 6.5f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.44f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid, target.CurrentTier);

            camera.orthographicSize = 15f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.55f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, target.CurrentTier);
        }

        [Test]
        public void FastApproachUpgradesImmediatelyAndGetsPriorityRecheck()
        {
            CreatePerspectiveCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(
                Settings(2, 2, 1, 5f, 1f, 15f, 2f));
            FakeTierTarget approaching = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 20f), new Vector3(2f, 2f, 0.2f)));
            FakeTierTarget regular = new FakeTierTarget(
                new Bounds(new Vector3(5f, 0f, 20f), new Vector3(1f, 1f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(approaching, out error), error);
            Assert.IsTrue(manager.Register(regular, out error), error);

            Assert.AreEqual(2, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, approaching.CurrentTier);
            camera.transform.position = new Vector3(0f, 0f, 10f);
            Assert.AreEqual(2, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid, approaching.CurrentTier,
                "The newly crossed threshold upgrades on the current sample.");
            Assert.AreEqual(1, manager.GetStatus().PendingFastPriorityCount);

            int beforePriority = manager.GetStatus().FastPriorityEvaluations;
            Assert.AreEqual(2, manager.Evaluate(camera, 0.22f));
            Assert.AreEqual(beforePriority + 1, manager.GetStatus().FastPriorityEvaluations,
                "Fast-growth rechecks consume the reserved bounded priority budget.");
            Assert.AreEqual(0, manager.GetStatus().PendingFastPriorityCount);
        }

        [Test]
        public void CameraTeleportPrioritizesNearestFarTargetWithinOneEvaluation()
        {
            CreatePerspectiveCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(64, 8, 6));
            FakeTierTarget nearAfterTeleport = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 100f), new Vector3(8f, 8f, 2f)));
            string error;
            Assert.IsTrue(manager.Register(nearAfterTeleport, out error), error);

            camera.orthographic = true;
            camera.orthographicSize = 1000f;
            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, nearAfterTeleport.CurrentTier);

            camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(0f, 0f, 90f);
            int fastPriorityEvaluationsBeforeTeleport = manager.GetStatus().FastPriorityEvaluations;
            Assert.AreEqual(1, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, nearAfterTeleport.CurrentTier,
                "A nearby former FAR target is upgraded on the first bounded evaluation after teleport.");
            Assert.AreEqual(fastPriorityEvaluationsBeforeTeleport + 1,
                manager.GetStatus().FastPriorityEvaluations);
        }

        [Test]
        public void ManagerAppliesDistanceBaselineAndPromotesLargeDistantTargetsByPixels()
        {
            CreatePerspectiveCamera();
            camera.farClipPlane = 1000f;
            manager = new PortableRuntimeV2ScreenSpaceTierManager(
                PortableRuntimeV2ScreenSpaceTierSettings.Default);
            FakeTierTarget small = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 120f), new Vector3(1f, 1f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(small, out error), error);

            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid, small.CurrentTier,
                "A small target at 120m uses the Mid baseline even when its pixel area is tiny.");

            camera.transform.position = new Vector3(0f, 0f, -100f);
            Assert.AreEqual(1, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, small.CurrentTier,
                "A small target beyond the Far distance band selects the inexpensive representation.");

            camera.transform.position = new Vector3(0f, 0f, -70f);
            Assert.AreEqual(1, manager.Evaluate(camera, 0.22f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Mid, small.CurrentTier,
                "Returning inside the Far exit boundary restores the Mid baseline.");

            camera.transform.position = Vector3.zero;
            FakeTierTarget largeDistant = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 250f), new Vector3(100f, 100f, 4f)));
            Assert.IsTrue(manager.Register(largeDistant, out error), error);
            Assert.AreEqual(2, manager.Evaluate(camera, 0.33f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, largeDistant.CurrentTier,
                "A 250m silhouette that fills more than the Near screen threshold is promoted by projected size.");
        }

        [Test]
        public void CameraTurnPrioritizesNewlyVisibleNearbyFarTargetWithinOneEvaluation()
        {
            CreatePerspectiveCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(64, 8, 6));
            FakeTierTarget newlyVisible = new FakeTierTarget(
                new Bounds(new Vector3(50f, 0f, 50f), new Vector3(8f, 8f, 2f)));
            string error;
            Assert.IsTrue(manager.Register(newlyVisible, out error), error);
            for (int i = 0; i < 63; i++)
            {
                FakeTierTarget distant = new FakeTierTarget(
                    new Bounds(new Vector3(0f, 0f, 2000f + i * 10f), Vector3.one));
                Assert.IsTrue(manager.Register(distant, out error), error);
            }

            camera.orthographic = true;
            camera.orthographicSize = 1000f;
            Assert.AreEqual(8, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Far, newlyVisible.CurrentTier);

            camera.orthographicSize = 5f;
            camera.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            int fastPriorityEvaluationsBeforeTurn = manager.GetStatus().FastPriorityEvaluations;
            Assert.AreEqual(8, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, newlyVisible.CurrentTier,
                "A newly visible nearby FAR target must be classified on the first bounded sample after a turn.");
            Assert.AreEqual(fastPriorityEvaluationsBeforeTurn + 6,
                manager.GetStatus().FastPriorityEvaluations,
                "The turn uses only the configured bounded fast-priority budget.");
        }

        [Test]
        public void CameraTurnPriorityThresholdAccumulatesAcrossSmallTurns()
        {
            CreatePerspectiveCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(64, 8, 6));
            string error;
            for (int i = 0; i < 64; i++)
            {
                FakeTierTarget distant = new FakeTierTarget(
                    new Bounds(new Vector3(0f, 0f, 2000f + i * 10f), Vector3.one));
                Assert.IsTrue(manager.Register(distant, out error), error);
            }

            camera.orthographic = true;
            camera.orthographicSize = 1000f;
            Assert.AreEqual(8, manager.Evaluate(camera, 0f));
            int fastPriorityEvaluationsAfterBaseline = manager.GetStatus().FastPriorityEvaluations;

            camera.transform.rotation = Quaternion.Euler(0f, 4f, 0f);
            Assert.AreEqual(8, manager.Evaluate(camera, 0.11f));
            Assert.AreEqual(fastPriorityEvaluationsAfterBaseline,
                manager.GetStatus().FastPriorityEvaluations,
                "A sub-threshold turn does not spend urgent priority work.");

            camera.transform.rotation = Quaternion.Euler(0f, 8f, 0f);
            Assert.AreEqual(8, manager.Evaluate(camera, 0.22f));
            Assert.AreEqual(fastPriorityEvaluationsAfterBaseline + 6,
                manager.GetStatus().FastPriorityEvaluations,
                "Small turns accumulate from the last urgent orientation and remain budgeted.");
        }

        [Test]
        public void FloatingOriginOffsetMovesCachedBoundsBeforeNextTierSample()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(4, 4, 2));
            FakeTierTarget target = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 10f), new Vector3(4f, 4f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);
            manager.ApplyWorldOffset(new Vector3(100f, 0f, 0f));
            camera.transform.position += new Vector3(100f, 0f, 0f);
            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, target.CurrentTier);
        }

        [Test]
        public void CachedBoundsAreStableAndClearDisposeRestoresOwnership()
        {
            CreateOrthographicCamera();
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(2, 2, 1));
            FakeTierTarget target = new FakeTierTarget(
                new Bounds(new Vector3(0f, 0f, 10f), new Vector3(4f, 4f, 0.2f)));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);
            target.Bounds = new Bounds(new Vector3(0f, 0f, -10f), Vector3.one * 100f);
            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreEqual(PortableRuntimeV2ScreenSpaceTier.Near, target.CurrentTier,
                "Bounds are cached at registration for static targets.");

            manager.Dispose();
            Assert.IsTrue(manager.IsDisposed);
            Assert.IsTrue(target.WasRestored);
            Assert.AreEqual(0, manager.RegisteredTargetCount);
        }

        [Test]
        public void RendererAdapterRestoresStockMaterialsAndNeverChangesEnabled()
        {
            CreateOrthographicCamera();
            camera.transform.position = new Vector3(0f, 0f, -300f);
            targetObject = new GameObject("ScreenSpaceTierRenderer");
            MeshRenderer renderer = targetObject.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            Material stock = new Material(shader);
            Material near = new Material(shader);
            Material mid = new Material(shader);
            Material far = new Material(shader);
            renderer.sharedMaterial = stock;
            PortableRuntimeV2ScreenSpaceRendererMaterialTarget target =
                new PortableRuntimeV2ScreenSpaceRendererMaterialTarget(
                    renderer, new[] { near }, new[] { mid }, new[] { far });
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(2, 2, 1));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);
            Assert.IsFalse(renderer.enabled);
            Assert.AreSame(near, renderer.sharedMaterial);

            Assert.AreEqual(1, manager.Evaluate(camera, 0f));
            Assert.AreSame(far, renderer.sharedMaterial);
            Assert.IsFalse(renderer.enabled,
                "Far changes material detail only and must not suppress the stock renderer.");

            manager.Dispose();
            Assert.AreSame(stock, renderer.sharedMaterial);
            Assert.IsFalse(renderer.enabled,
                "The adapter never toggles or overwrites the captured enabled state.");

            Object.DestroyImmediate(stock);
            Object.DestroyImmediate(near);
            Object.DestroyImmediate(mid);
            Object.DestroyImmediate(far);
        }

        [Test]
        public void RendererAdapterRefusesToOverwriteExternalMaterialChanges()
        {
            CreateOrthographicCamera();
            targetObject = new GameObject("ScreenSpaceTierOwnershipConflict");
            MeshRenderer renderer = targetObject.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            Material stock = new Material(shader);
            Material near = new Material(shader);
            Material mid = new Material(shader);
            Material far = new Material(shader);
            Material external = new Material(shader);
            renderer.sharedMaterial = stock;
            PortableRuntimeV2ScreenSpaceRendererMaterialTarget target =
                new PortableRuntimeV2ScreenSpaceRendererMaterialTarget(
                    renderer, new[] { near }, new[] { mid }, new[] { far });
            manager = new PortableRuntimeV2ScreenSpaceTierManager(Settings(2, 2, 1));
            string error;
            Assert.IsTrue(manager.Register(target, out error), error);
            renderer.sharedMaterial = external;

            Assert.IsFalse(manager.Unregister(target, out error));
            Assert.AreSame(external, renderer.sharedMaterial,
                "A material installed by another owner must not be overwritten with stale stock state.");
            Assert.IsFalse(manager.TryDispose(out error),
                "Owner disposal must report an unresolved presentation conflict and retain the target registration.");

            // Destroying the renderer removes the restoration obligation safely;
            // teardown then disposes the remaining faulted registration.
            Object.DestroyImmediate(targetObject);
            targetObject = null;
            Assert.IsTrue(manager.TryDispose(out error), error);
            Assert.IsTrue(manager.IsDisposed);

            Object.DestroyImmediate(stock);
            Object.DestroyImmediate(near);
            Object.DestroyImmediate(mid);
            Object.DestroyImmediate(far);
            Object.DestroyImmediate(external);
        }

        private void CreateOrthographicCamera()
        {
            cameraObject = new GameObject("ScreenSpaceTierTestCamera");
            camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.aspect = 1f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;
            camera.pixelRect = new Rect(0f, 0f, 100f, 100f);
        }

        private void CreatePerspectiveCamera()
        {
            cameraObject = new GameObject("ScreenSpaceTierPerspectiveCamera");
            camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = 60f;
            camera.aspect = 1f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;
            camera.pixelRect = new Rect(0f, 0f, 100f, 100f);
        }

        private static PortableRuntimeV2ScreenSpaceTierSettings Settings(
            int capacity,
            int evaluationBudget,
            int fastBudget)
        {
            return Settings(capacity, evaluationBudget, fastBudget, 12f, 1f, 30f, 2f);
        }

        private static PortableRuntimeV2ScreenSpaceTierSettings Settings(
            int capacity,
            int evaluationBudget,
            int fastBudget,
            float nearDistance,
            float nearDistanceHysteresis,
            float farDistance,
            float farDistanceHysteresis)
        {
            return new PortableRuntimeV2ScreenSpaceTierSettings(
                capacity, evaluationBudget, fastBudget, 0.10f,
                0.14f, 0.10f, 0.025f, 0.018f, 0.10f, 4f,
                nearDistance, nearDistanceHysteresis,
                farDistance, farDistanceHysteresis);
        }

        private sealed class FakeTierTarget : IPortableRuntimeV2ScreenSpaceTierTarget
        {
            public Bounds Bounds;
            public PortableRuntimeV2ScreenSpaceTier CurrentTier;
            public bool WasRestored;
            public int ApplyCount;
            private bool hasOwnership;

            public FakeTierTarget(Bounds bounds)
            {
                Bounds = bounds;
                CurrentTier = PortableRuntimeV2ScreenSpaceTier.Near;
            }

            public bool IsAlive { get { return true; } }

            public bool TryBeginTierOwnership(out Bounds staticWorldBounds)
            {
                staticWorldBounds = Bounds;
                if (hasOwnership)
                    return false;
                hasOwnership = true;
                WasRestored = false;
                return true;
            }

            public bool TryApplyTier(PortableRuntimeV2ScreenSpaceTier tier)
            {
                if (!hasOwnership || (int)tier < (int)PortableRuntimeV2ScreenSpaceTier.Near ||
                    (int)tier > (int)PortableRuntimeV2ScreenSpaceTier.Far)
                    return false;
                ApplyCount++;
                CurrentTier = tier;
                return true;
            }

            public bool TryRestoreTierOwnership()
            {
                hasOwnership = false;
                WasRestored = true;
                return true;
            }
        }
    }
}
#endif
