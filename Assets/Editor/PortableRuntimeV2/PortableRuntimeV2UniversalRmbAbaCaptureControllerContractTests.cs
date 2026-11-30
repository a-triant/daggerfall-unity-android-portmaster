#if UNITY_EDITOR
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2UniversalRmbAbaCaptureControllerContractTests
    {
        [Test]
        public void StartGateReportsEachPredicateAndWaitsForAnExistingRecorderWindow()
        {
            var predicates = MakeStartGatePredicates();
            Assert.AreEqual(
                PortableRuntimeV2UniversalRmbAbaCaptureController.StartGateDisposition.Begin,
                PortableRuntimeV2UniversalRmbAbaCaptureController.EvaluateStartGate(predicates));

            predicates.AutomaticFrameWorkCaptureActive = true;
            Assert.AreEqual(
                PortableRuntimeV2UniversalRmbAbaCaptureController.StartGateDisposition.WaitForProfilerRecorder,
                PortableRuntimeV2UniversalRmbAbaCaptureController.EvaluateStartGate(predicates));

            string report =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeStartGate(
                    predicates,
                    false,
                    true,
                    "exact stock signature",
                    "GodMode enabled",
                    "qualified save and pose",
                    "ProfilerRecorder compiled",
                    "state=WARMUP",
                    "guarded A/B/A");
            StringAssert.Contains("Stock opt-out and exact renderer restoration=PASS", report);
            StringAssert.Contains("GodMode=PASS", report);
            StringAssert.Contains("Saved pose and runtime readiness=PASS", report);
            StringAssert.Contains("ProfilerRecorder availability=PASS", report);
            StringAssert.Contains("Automatic Frame Work capture state=ACTIVE", report);
            StringAssert.Contains("Auto-capture suppression state=before:False;after:True", report);
        }

        [Test]
        public void StartGateRefusesEveryFailedReadinessPredicate()
        {
            var predicates = MakeStartGatePredicates();
            predicates.StockOptOutAndExactRendererRestoration = false;
            AssertStartRefused(predicates);

            predicates = MakeStartGatePredicates();
            predicates.GodMode = false;
            AssertStartRefused(predicates);

            predicates = MakeStartGatePredicates();
            predicates.SavedPoseAndRuntimeReadiness = false;
            AssertStartRefused(predicates);

            predicates = MakeStartGatePredicates();
            predicates.ProfilerRecorderAvailability = false;
            AssertStartRefused(predicates);

            predicates = MakeStartGatePredicates();
            predicates.AutomaticCaptureSuppressionAvailable = false;
            AssertStartRefused(predicates);
        }

        [Test]
        public void StartGateRuntimeInspectionWaitsForReadySaveAndSafePlayerComponents()
        {
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    false, true, true, true, true, true, true),
                "The collector must not touch GameManager player getters before READY.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    true, false, true, true, true, true, true),
                "The collector must not inspect a different or unfinished save load.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    true, true, true, true, false, false, false),
                "The collector must wait until the tagged player exists.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    true, true, true, true, true, false, true),
                "The collector must wait until PlayerMotor exists before using its getter.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    true, true, true, true, true, true, false),
                "The collector must wait until the player entity component exists.");
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.CanInspectStartGateRuntimeState(
                    true, true, true, true, true, true, true));
        }

[Test]
        public void StockReadinessRejectsResidualHybridAuthorityAndRuntimeOptIn()
        {
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    67, 0, 0, 0, 0, 0, false));

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    67, 0, 0, 0, 0, 1, false),
                "A leftover PartialV2 authority is not genuine Stock even when lease counters are zero.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    67, 0, 0, 0, 0, 0, true),
                "Stock readiness requires runtime opt-out, including unsupported exact cells.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    66, 0, 0, 0, 0, 0, false));
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    67, 0, 0, 0, 1, 0, false));
        }

        [Test]
        public void AwayBenchmarkUsesItsExactLoadedTargetAndHybridCoverageProfile()
        {
            PortableRuntimeV2UniversalRmbAbaCaptureController.BenchmarkProfile profile;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryResolveBenchmarkProfile(
                    "away",
                    "Helseth S'tham",
                    out profile));
            Assert.AreEqual("away", profile.Id);
            Assert.AreEqual(64, profile.TargetCount);
            Assert.AreEqual(28, profile.HybridCount);
            Assert.AreEqual(28, profile.WindowCount);
            Assert.AreEqual(28, profile.PartialV2Count);
            Assert.AreEqual(30, profile.StockTierPresentationCount);
            Assert.AreEqual(6, profile.NoAuthorityCount);

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    64, 0, 0, 0, 0, 0, false, profile.TargetCount));
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsStockSnapshotReady(
                    63, 0, 0, 0, 0, 0, false, profile.TargetCount),
                "Away Stock still requires the full exact target census.");
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsHybridSnapshotReady(
                    profile, 64, 28, 28, 0, 28, 28, 30, 0, 6));
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsHybridSnapshotReady(
                    profile, 64, 27, 27, 0, 27, 27, 30, 0, 7),
                "A missing Hybrid lease/window or changed fallback ownership must fail closed.");

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryResolveBenchmarkProfile(
                    "away",
                    "different character",
                    out profile),
                "Save name alone cannot select the away benchmark profile.");
        }

        [Test]
        public void RuntimeEvidenceReadinessSupportsOnlyQualifiedExteriorBenchmarkProfiles()
        {
            Assert.IsTrue(global::CodexRuntimeEvidenceValidity.IsSupportedBenchmarkSelectionMode(
                "solid-wall-benchmark"));
            Assert.IsTrue(global::CodexRuntimeEvidenceValidity.IsSupportedBenchmarkSelectionMode(
                "away-benchmark"));
            Assert.IsFalse(global::CodexRuntimeEvidenceValidity.IsSupportedBenchmarkSelectionMode(
                "latest"));
            Assert.IsFalse(global::CodexRuntimeEvidenceValidity.IsSupportedBenchmarkSelectionMode(
                "city-inside-open-city"));
        }

[Test]
        public void EditorTargetProvisioningAttachesAStockOnlyObservationTarget()
        {
            PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
            PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
            UnityEngine.GameObject combinedModels = new UnityEngine.GameObject("Stock provisioning contract test");
            UnityEngine.MeshFilter filter = combinedModels.AddComponent<UnityEngine.MeshFilter>();
            UnityEngine.MeshRenderer renderer = combinedModels.AddComponent<UnityEngine.MeshRenderer>();
            UnityEngine.Mesh stockMesh = new UnityEngine.Mesh();
            filter.sharedMesh = stockMesh;
            int rendererId = renderer.GetInstanceID();
            bool rendererEnabled = renderer.enabled;
            UnityEngine.Material[] stockMaterials = renderer.sharedMaterials;

            try
            {
                Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled);
                Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldProvisionRuntimeTargets);

                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = true;
                Assert.IsTrue(PortableRuntimeV2UniversalRmbRuntimePackage.ShouldProvisionRuntimeTargets);
                Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.RuntimeOptInEnabled,
                    "Editor benchmark provisioning must not toggle Hybrid activation.");

                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2UniversalRmbRuntimeTarget target =
                    combinedModels.AddComponent<DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2UniversalRmbRuntimeTarget>();
                target.ConfigureForSource("provisioning-test.RMB", default(DaggerfallConnect.DFBlock));

                Assert.IsNotNull(target);
                Assert.IsFalse(target.IsHybridActive);
                Assert.AreEqual(0, PortableRuntimeV2UniversalRmbRuntimePackage.ActiveLeaseCount);
                Assert.IsFalse(PortableRuntimeV2UniversalRmbRuntimePackage.IsBundleLoaded);
                Assert.AreEqual(rendererId, renderer.GetInstanceID());
                Assert.AreSame(stockMesh, filter.sharedMesh);
                Assert.AreEqual(rendererEnabled, renderer.enabled);
                Assert.AreEqual(stockMaterials.Length, renderer.sharedMaterials.Length);
                for (int i = 0; i < stockMaterials.Length; i++)
                    Assert.AreSame(stockMaterials[i], renderer.sharedMaterials[i]);
            }
            finally
            {
                PortableRuntimeV2UniversalRmbRuntimePackage.EditorBenchmarkTargetProvisioningEnabled = false;
                PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);
                UnityEngine.Object.DestroyImmediate(combinedModels);
                UnityEngine.Object.DestroyImmediate(stockMesh);
            }
        }



        [Test]
        public void AutomaticCaptureSuppressionRestoresOnlyTheStateOwnedByTheController()
        {
            bool suppression = true;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RestoreAutomaticCaptureSuppressionValue(
                    true,
                    false,
                    delegate(bool value) { suppression = value; }));
            Assert.IsFalse(suppression);

            bool setterCalled = false;
            suppression = true;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RestoreAutomaticCaptureSuppressionValue(
                    false,
                    false,
                    delegate(bool value)
                    {
                        setterCalled = true;
                        suppression = value;
                    }));
            Assert.IsFalse(setterCalled);
            Assert.IsTrue(suppression);
        }

        [Test]
        public void ActorIdentityChangesDoNotBlockRmbCorrectnessOrStockRestoration()
        {
            var a0 = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                ActorIdsStart = "MobilePersonNPC:1",
                ActorIdsEnd = "MobilePersonNPC:1",
            };
            var b1 = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                ActorIdsStart = "MobilePersonNPC:2",
                ActorIdsEnd = "MobilePersonNPC:3",
            };
            var a1 = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                ActorIdsStart = "MobilePersonNPC:3",
                ActorIdsEnd = "MobilePersonNPC:3",
            };

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.ActorCompositionMatchesAcrossSamples(
                    a0, b1, a1),
                "Actor cohort variation must be retained as a performance comparability signal.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorLoadAttributionPass(
                    false, 0, true, 86, 255.0, 186.0, 1.0),
                "Missing actor-load accounting must still fail the performance attribution gate.");
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorLoadAttributionPass(
                    true, 1, true, 86, 255.0, 186.0, 1.0),
                "Actor identity and motion differences do not block a draw reduction that exceeds the measured dynamic-actor and Stock-control envelopes.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorLoadAttributionPass(
                    true, 100, true, 86, 255.0, 186.0, 1.0),
                "A dynamic-actor envelope larger than the RMB-attributed saving must fail closed.");
            var stable = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                ActorIdsStart = "MobilePersonNPC:9",
                ActorIdsEnd = "MobilePersonNPC:9",
            };
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.ActorCompositionMatchesAcrossSamples(
                    stable, stable, stable));
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFunctionalChecksPass(
                    a0, b1, a1, true, true, true),
                "Actor variability must not fail the RMB state sequence or exact Stock restoration checks.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFunctionalChecksPass(
                    a0, b1, a1, false, true, true),
                "A Stock renderer restoration mismatch remains a hard failure.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFunctionalChecksPass(
                    a0, b1, a1, true, false, true),
                "Changed camera-visible RMB coverage remains a hard failure.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFunctionalChecksPass(
                    a0, b1, a1, true, true, false),
                "A world-condition/time mismatch remains a hard failure.");
        }

        [Test]
        public void ActorIdentityVariationIsNotAFixedSceneInvariantButPoseStillIs()
        {
            var before = MakeInvariantFingerprint("DaggerfallEntityBehaviour:1,MobilePersonNPC:2");
            var after = MakeInvariantFingerprint("DaggerfallEntityBehaviour:3,MobilePersonNPC:4");
            string error;

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.InvariantMatches(
                    before,
                    after,
                    out error),
                "Actor identity changes are telemetry and must not block functional validation.");
            Assert.IsTrue(string.IsNullOrEmpty(error));

            after.CameraPosition = new UnityEngine.Vector3(1f, 0f, 0f);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.InvariantMatches(
                    before,
                    after,
                    out error),
                "A camera pose mismatch remains a hard failure.");
            StringAssert.Contains("pose", error);
        }

        [Test]
        public void CachedActorPoseFingerprintIsOrderIndependentAndDetectsMotion()
        {
            var first = new UnityEngine.GameObject("RMB actor pose fingerprint first");
            var second = new UnityEngine.GameObject("RMB actor pose fingerprint second");
            try
            {
                var actors = new[]
                {
                    new PortableRuntimeV2UniversalRmbAbaCaptureController.ActorPoseEntry
                    {
                        Transform = first.transform,
                        InstanceId = first.GetInstanceID(),
                        Category = 1u,
                    },
                    new PortableRuntimeV2UniversalRmbAbaCaptureController.ActorPoseEntry
                    {
                        Transform = second.transform,
                        InstanceId = second.GetInstanceID(),
                        Category = 2u,
                    },
                };
                ulong baseline =
                    PortableRuntimeV2UniversalRmbAbaCaptureController.BuildActorPoseFingerprint(actors);
                var reversed = new[] { actors[1], actors[0] };

                Assert.AreEqual(
                    baseline,
                    PortableRuntimeV2UniversalRmbAbaCaptureController.BuildActorPoseFingerprint(reversed),
                    "The fingerprint must not depend on Unity's actor enumeration order.");

                first.transform.position = new UnityEngine.Vector3(0.02f, 0f, 0f);
                Assert.AreNotEqual(
                    baseline,
                    PortableRuntimeV2UniversalRmbAbaCaptureController.BuildActorPoseFingerprint(actors),
                    "A position change beyond the 1 cm quantization must be observed.");

                UnityEngine.Object.DestroyImmediate(second);
                Assert.AreNotEqual(
                    baseline,
                    PortableRuntimeV2UniversalRmbAbaCaptureController.BuildActorPoseFingerprint(actors),
                    "Destroying an actor present at capture start must be observable.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                if (second != null)
                    UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void PerFrameObserverUsesCachedActorAndTargetStateWithoutSceneSearch()
        {
            string sourcePath = System.IO.Path.Combine(
                UnityEngine.Application.dataPath,
                "Editor",
                "PortableRuntimeV2",
                "PortableRuntimeV2UniversalRmbAbaCaptureController.cs");
            string source = System.IO.File.ReadAllText(sourcePath);
            string observer = ExtractMethodBody(source, "private static void ObserveInvariants()");
            string validator = ExtractMethodBody(source, "private static bool TryValidateLiveInvariant(");
            string actorObserver = ExtractMethodBody(source, "private static void ObserveActorPoseMovement()");

            StringAssert.Contains("TryValidateLiveInvariant", observer);
            StringAssert.Contains("ObserveActorPoseMovement", observer);
            StringAssert.DoesNotContain("TryCaptureInvariant(", observer);
            StringAssert.DoesNotContain("FindObjectsOfType", observer);
            StringAssert.DoesNotContain("FindObjectsOfType", validator);
            StringAssert.DoesNotContain("FindObjectsOfType", actorObserver);
            StringAssert.DoesNotContain("new ", validator);
            StringAssert.DoesNotContain("new ", actorObserver);
        }

        [Test]
        public void ActorIdentityDifferenceListsAddedAndRemovedIdsWithinBound()
        {
            string difference =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeActorIdentityDifference(
                    "Z:4,MobilePersonNPC:3,DaggerfallEntityBehaviour:1",
                    "DaggerfallEntityBehaviour:1,MobilePersonNPC:5,EnemyMotor:9",
                    1);

            Assert.AreEqual(
                "added=count=2;items=[EnemyMotor:9];omitted=1; " +
                "removed=count=2;items=[MobilePersonNPC:3];omitted=1",
                difference);
        }

        [Test]
        public void CompleteReportAcceptsOnlyNonzeroProfilerRecorderWindows()
        {
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sample;
            string error;
            bool valid =
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryParseSampleReport(
                    MakeReport(),
                    "RMB-ABA-A0_stock",
                    out sample,
                    out error);

            Assert.IsTrue(valid, error);
            Assert.AreEqual(6, sample.Metrics.Count);
            Assert.AreEqual(600, sample.Metrics["drawcalls"].Samples);
            Assert.AreEqual("Draw Calls", sample.Metrics["drawcalls"].Source);
            Assert.AreEqual(5.25, sample.FrameMean, 0.001);
        }

        [Test]
        public void MissingProfilerRecorderMetricRejectsReport()
        {
            string report = MakeReport().Replace(
                "metric.vertices=samples:600,mean:209130count,p95:209228count,max:209268count,source:Vertices\n",
                string.Empty);

            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sample;
            string error;
            bool valid =
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryParseSampleReport(
                    report,
                    "RMB-ABA-A0_stock",
                    out sample,
                    out error);

            Assert.IsFalse(valid);
            StringAssert.Contains("vertices", error);
        }

        [Test]
        public void ZeroOrUnavailableCountersRejectReport()
        {
            string zero = MakeReport().Replace(
                "metric.drawcalls=samples:600,mean:257.8count,p95:258count,max:258count,source:Draw Calls",
                "metric.drawcalls=samples:600,mean:0count,p95:258count,max:258count,source:Draw Calls");
            AssertInvalid(zero);

            string unavailable = MakeReport().Replace(
                "metric.drawcalls=samples:600,mean:257.8count,p95:258count,max:258count,source:Draw Calls",
                "metric.drawcalls=UNAVAILABLE supported:false source:UNAVAILABLE");
            AssertInvalid(unavailable);
        }

        [Test]
        public void IncompleteOrTimedOutCaptureRejectsReport()
        {
            string shortCapture = MakeReport().Replace(
                "measured=600/600",
                "measured=599/600");
            AssertInvalid(shortCapture);

            string timeout = MakeReport().Replace(
                "timedOut=False",
                "timedOut=True");
            AssertInvalid(timeout);
        }

        [TestCase("0count")]
        [TestCase("UNAVAILABLE")]
        [TestCase("NaN")]
        [TestCase("-1count")]
        public void PositiveMetricParserRejectsInvalidValues(string value)
        {
            double parsed;
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryReadPositive(
                    value,
                    out parsed));
        }

        [Test]
        public void DynamicRendererFingerprintIsOrderIndependentAndTracksVisibility()
        {
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation first =
                MakeDynamicRendererObservation(301, 71, true);
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation second =
                MakeDynamicRendererObservation(102, 72, false);

            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshot forward =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { first, second },
                    8);
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshot reverse =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { second, first },
                    8);
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshot changed =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[]
                    {
                        MakeDynamicRendererObservation(301, 71, false),
                        second,
                    },
                    8);

            Assert.AreEqual(forward.Fingerprint, reverse.Fingerprint);
            Assert.AreNotEqual(forward.Fingerprint, changed.Fingerprint);
            StringAssert.Contains("MeshRenderer#102", forward.Fingerprint);
            StringAssert.Contains("visible=False", forward.Fingerprint);
        }

        [Test]
        public void DynamicRendererFingerprintAndGateTrackMeshIdentityAndCounts()
        {
            var baseline = MakeDynamicRendererObservation(101, 41, true);

            var changedFilter = baseline;
            changedFilter.MeshFilterId++;
            AssertMeshStateMismatch(baseline, changedFilter);

            var changedMesh = baseline;
            changedMesh.SharedMeshId++;
            changedMesh.SharedMeshName = "DifferentMobilePersonMesh";
            AssertMeshStateMismatch(baseline, changedMesh);

            var changedVertexCount = baseline;
            changedVertexCount.MeshVertexCount++;
            AssertMeshStateMismatch(baseline, changedVertexCount);

            var changedTriangleCount = baseline;
            changedTriangleCount.MeshTriangleCount++;
            AssertMeshStateMismatch(baseline, changedTriangleCount);
        }

        [Test]
        public void DynamicRendererFingerprintTracksBillboardFrameAndPose()
        {
            var baseline = MakeDynamicRendererObservation(101, 41, true);

            var changedTexture = baseline;
            changedTexture.TextureIds += ";frame=12";
            AssertMeshStateMismatch(baseline, changedTexture);

            var changedUv = baseline;
            changedUv.MeshUvFingerprint = "uv-sha256-frame-2";
            AssertMeshStateMismatch(baseline, changedUv);

            var changedRendererRotation = baseline;
            changedRendererRotation.RendererRotation = UnityEngine.Quaternion.Euler(0f, 45f, 0f);
            AssertMeshStateMismatch(baseline, changedRendererRotation);

            var changedOwnerRotation = baseline;
            changedOwnerRotation.OwnerRotation = UnityEngine.Quaternion.Euler(0f, 90f, 0f);
            AssertMeshStateMismatch(baseline, changedOwnerRotation);

            var changedScale = baseline;
            changedScale.RendererLossyScale = new UnityEngine.Vector3(2f, 1f, 1f);
            AssertMeshStateMismatch(baseline, changedScale);
        }

        [Test]
        public void DynamicRendererDifferenceReportsMeshIdentityAndGeometryCounts()
        {
            var beforeObservation = MakeDynamicRendererObservation(101, 41, true);
            var afterObservation = beforeObservation;
            afterObservation.MeshFilterId = 501;
            afterObservation.SharedMeshId = 601;
            afterObservation.SharedMeshName = "ObservedBillboardMesh";
            afterObservation.MeshVertexCount = 96;
            afterObservation.MeshTriangleCount = 48;

            var before =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { beforeObservation },
                    8);
            var after =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { afterObservation },
                    8);
            string difference =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeDynamicRendererDifference(
                    before,
                    after,
                    8);

            StringAssert.Contains("meshFilter=501", difference);
            StringAssert.Contains("sharedMesh=ObservedBillboardMesh#601", difference);
            StringAssert.Contains("meshVertices=96", difference);
            StringAssert.Contains("meshTriangles=48", difference);
        }

        [Test]
        public void DynamicMeshTriangleCountUsesSubmeshTopology()
        {
            var mesh = new UnityEngine.Mesh();
            try
            {
                mesh.vertices = new[]
                {
                    UnityEngine.Vector3.zero,
                    UnityEngine.Vector3.right,
                    UnityEngine.Vector3.up,
                    new UnityEngine.Vector3(1f, 1f, 0f),
                };
                mesh.subMeshCount = 2;
                mesh.SetIndices(
                    new[] { 0, 1, 2 },
                    UnityEngine.MeshTopology.Triangles,
                    0,
                    false);
                mesh.SetIndices(
                    new[] { 0, 1, 3, 2 },
                    UnityEngine.MeshTopology.Quads,
                    1,
                    false);

                Assert.AreEqual(
                    3L,
                    PortableRuntimeV2UniversalRmbAbaCaptureController.CountDynamicMeshTriangles(mesh));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void DynamicRendererDifferenceIdentifiesChangedAndAddedRenderers()
        {
            var before =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[]
                    {
                        MakeDynamicRendererObservation(101, 41, true),
                        MakeDynamicRendererObservation(202, 42, false),
                    },
                    8);
            var after =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[]
                    {
                        MakeDynamicRendererObservation(101, 41, false),
                        MakeDynamicRendererObservation(303, 43, true),
                    },
                    8);

            string difference =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeDynamicRendererDifference(
                    before,
                    after,
                    8);

            StringAssert.Contains("added=1", difference);
            StringAssert.Contains("removed=1", difference);
            StringAssert.Contains("changed=1", difference);
            StringAssert.Contains("MeshRenderer#101", difference);
            StringAssert.Contains("visible=True", difference);
            StringAssert.Contains("visible=False", difference);
        }

        [Test]
        public void DynamicRendererSnapshotAndDifferenceRespectOutputCaps()
        {
            var many =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[]
                    {
                        MakeDynamicRendererObservation(101, 41, true),
                        MakeDynamicRendererObservation(202, 42, false),
                        MakeDynamicRendererObservation(303, 43, true),
                    },
                    1);
            var empty =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation[0],
                    1);

            Assert.AreEqual(3, many.TotalCount);
            Assert.AreEqual(1, many.Observations.Count);
            Assert.AreEqual(2, many.OmittedCount);

            string difference =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeDynamicRendererDifference(
                    empty,
                    many,
                    1);
            StringAssert.Contains("added=1", difference);
            StringAssert.Contains("rowsOmitted=0", difference);
            StringAssert.Contains("snapshotOmitted=0/2", difference);
        }

        [Test]
        public void DynamicRendererStateMismatchAcrossSamplesRejectsControl()
        {
            var stable = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { MakeDynamicRendererObservation(101, 41, true) },
                8);
            var changed = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { MakeDynamicRendererObservation(101, 41, false) },
                8);

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshotsMatchAcrossSamples(
                    stable, stable, stable, stable, stable, stable));
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshotsMatchAcrossSamples(
                    stable, stable, stable, changed, stable, stable));
        }

        private static void AssertInvalid(string report)
        {
            PortableRuntimeV2UniversalRmbAbaCaptureController.Sample sample;
            string error;
            bool valid =
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryParseSampleReport(
                    report,
                    "RMB-ABA-A0_stock",
                    out sample,
                    out error);

            Assert.IsFalse(valid);
            Assert.IsNotEmpty(error);
        }

        private static PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation
            MakeDynamicRendererObservation(int rendererId, int ownerId, bool visible)
        {
            return new PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation
            {
                OwnerId = ownerId,
                OwnerType = "MobilePersonNPC",
                RendererId = rendererId,
                RendererName = "MobilePersonAsset",
                RendererType = "MeshRenderer",
                Active = true,
                Enabled = true,
                Visible = visible,
                CameraFrustumVisible = visible,
                ForceRenderingOff = false,
                MaterialSlotCount = 1,
                HasTransformPositionSnapshot = true,
                OwnerPosition = new UnityEngine.Vector3(rendererId, 0f, ownerId),
                RendererPosition = new UnityEngine.Vector3(rendererId, 1f, ownerId),
                HasTransformPoseSnapshot = true,
                OwnerRotation = UnityEngine.Quaternion.identity,
                RendererRotation = UnityEngine.Quaternion.identity,
                OwnerLossyScale = UnityEngine.Vector3.one,
                RendererLossyScale = UnityEngine.Vector3.one,
                MaterialIds = "11",
                TextureIds = "11{_MainTex=MobilePersonFrame#12}",
                MeshUvFingerprint = "uv-sha256-frame-1",
                HasMeshFilter = true,
                MeshFilterId = ownerId + 1000,
                SharedMeshId = rendererId + 2000,
                SharedMeshName = "MobilePersonAssetMesh",
                MeshSubMeshCount = 1,
                MeshVertexCount = 8,
                MeshTriangleCount = 4,
            };
        }

        private static void AssertMeshStateMismatch(
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation baselineObservation,
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation changedObservation)
        {
            var baseline =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { baselineObservation },
                    8);
            var changed =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { changedObservation },
                    8);

            Assert.AreNotEqual(baseline.Fingerprint, changed.Fingerprint);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshotsMatchAcrossSamples(
                    baseline, changed, baseline, baseline, baseline, baseline));
        }

        private static void AssertStartRefused(
            PortableRuntimeV2UniversalRmbAbaCaptureController.StartGatePredicates predicates)
        {
            Assert.AreEqual(
                PortableRuntimeV2UniversalRmbAbaCaptureController.StartGateDisposition.Refuse,
                PortableRuntimeV2UniversalRmbAbaCaptureController.EvaluateStartGate(predicates));
        }

        private static PortableRuntimeV2UniversalRmbAbaCaptureController.StartGatePredicates
            MakeStartGatePredicates()
        {
            return new PortableRuntimeV2UniversalRmbAbaCaptureController.StartGatePredicates
            {
                StockOptOutAndExactRendererRestoration = true,
                GodMode = true,
                SavedPoseAndRuntimeReadiness = true,
                ProfilerRecorderAvailability = true,
                AutomaticFrameWorkCaptureActive = false,
                AutomaticCaptureSuppressionAvailable = true,
            };
        }

        private static PortableRuntimeV2UniversalRmbAbaCaptureController.InvariantFingerprint
            MakeInvariantFingerprint(string actorIds)
        {
            return new PortableRuntimeV2UniversalRmbAbaCaptureController.InvariantFingerprint
            {
                ScenePath = "Assets/Scenes/DaggerfallUnityGame.unity",
                ActorIds = actorIds,
                TargetConditions = "target-conditions",
                WorldCondition = "Temperate/Winter|day=True|night=False",
                RenderSettings = "quality=0|vSync=1|aa=0|targetFrameRate=0|timeScale=1",
                PlayerPosition = UnityEngine.Vector3.zero,
                PlayerRotation = UnityEngine.Quaternion.identity,
                CameraPosition = UnityEngine.Vector3.zero,
                CameraRotation = UnityEngine.Quaternion.identity,
                FieldOfView = 60f,
                CameraAspect = 4f / 3f,
                ScreenWidth = 640,
                ScreenHeight = 480,
            };
        }

        private static string MakeReport()
        {
            return
                "PORTABLE_RUNTIME_V2_FRAME_WORK_PROFILE\n" +
                "phase=Complete reason=RMB-ABA-A0_stock timedOut=False\n" +
                "frames.warmup=180/180 measured=600/600 elapsedSeconds=9.2\n" +
                "frame.meanMs=5.25 p95Ms=5.8 maxMs=8.4 derivedFps=190.4\n" +
                "metric.cpu.frame=samples:600,mean:5.1ms,p95:5.8ms,max:8.4ms,source:CPU Frame Time\n" +
                "metric.drawcalls=samples:600,mean:257.8count,p95:258count,max:258count,source:Draw Calls\n" +
                "metric.batches=samples:600,mean:256.8count,p95:257count,max:257count,source:Batches Count\n" +
                "metric.setpass=samples:600,mean:148.8count,p95:149count,max:149count,source:SetPass Calls\n" +
                "metric.triangles=samples:600,mean:106256count,p95:106305count,max:106325count,source:Triangles\n" +
                "metric.vertices=samples:600,mean:209130count,p95:209228count,max:209268count,source:Vertices\n";
        }

        private static string ExtractMethodBody(string source, string signature)
        {
            int methodStart = source.IndexOf(signature, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0, "Missing source method: " + signature);
            int bodyStart = source.IndexOf('{', methodStart);
            Assert.GreaterOrEqual(bodyStart, 0, "Missing method body: " + signature);

            int depth = 0;
            for (int i = bodyStart; i < source.Length; i++)
            {
                if (source[i] == '{')
                    depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(bodyStart + 1, i - bodyStart - 1);
            }

            Assert.Fail("Unclosed source method body: " + signature);
            return string.Empty;
        }
    

[Test]
        public void QualifiedSolidWallBenchmarkRegistersExecutableMenuAndValidator()
        {
            const string menuPath = "Daggerfall Tools/Portable Runtime V2/Start Play and Load Solid-Wall Benchmark Save";
            int executableActionCount = 0;
            int validatorCount = 0;

            foreach (var method in UnityEditor.TypeCache.GetMethodsWithAttribute<UnityEditor.MenuItem>())
            {
                foreach (object rawAttribute in method.GetCustomAttributes(typeof(UnityEditor.MenuItem), false))
                {
                    UnityEditor.MenuItem attribute = (UnityEditor.MenuItem)rawAttribute;
                    if (attribute.menuItem != menuPath)
                        continue;

                    if (method.Name == "StartPlayModeAndLoadSolidWallBenchmarkSave")
                        executableActionCount++;
                    else if (method.Name == "ValidateStartPlayModeAndLoadSolidWallBenchmarkSave")
                        validatorCount++;
                }
            }

            Assert.AreEqual(1, executableActionCount,
                "The qualified Solid-Wall menu path must have an executable action, not only a validation attribute.");
            Assert.AreEqual(1, validatorCount,
                "The qualified Solid-Wall menu path must retain its idle-Editor validator.");
        }


[Test]
        public void EachAbaSampleReportsReadOnlyWorldTimeRange()
        {
            var sample = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                FrameMean = 5.25,
                FrameP95 = 5.8,
                FrameMax = 8.4,
                WorldTimeStartSeconds = 123UL,
                WorldTimeEndSeconds = 129UL,
            };
            string[] metricNames = { "cpu.frame", "drawcalls", "batches", "setpass", "triangles", "vertices" };
            for (int i = 0; i < metricNames.Length; i++)
            {
                sample.Metrics.Add(metricNames[i], new PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSummary
                {
                    Samples = 600,
                    Mean = 1.0,
                    P95 = 1.0,
                    Max = 1.0,
                    Source = "fixture",
                });
            }

            System.Text.StringBuilder report = new System.Text.StringBuilder();
            PortableRuntimeV2UniversalRmbAbaCaptureController.AppendSample(report, "A0 Stock", sample);
            StringAssert.Contains(
                "worldTime=startSeconds=123;endSeconds=129;elapsedSeconds=6",
                report.ToString());
            Assert.AreEqual(
                "startSeconds=129;endSeconds=123;elapsedSeconds=INVALID_DECREASE",
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeWorldTimeRange(129UL, 123UL));
        }


[Test]
        public void DynamicRendererDiffReportsPositionsWithoutChangingGateFingerprint()
        {
            var beforeObservation = MakeDynamicRendererObservation(101, 41, true);
            beforeObservation.HasTransformPositionSnapshot = true;
            beforeObservation.OwnerPosition = new UnityEngine.Vector3(1f, 2f, 3f);
            beforeObservation.RendererPosition = new UnityEngine.Vector3(1f, 3f, 3f);

            var movedObservation = beforeObservation;
            movedObservation.OwnerPosition = new UnityEngine.Vector3(4f, 5f, 6f);
            movedObservation.RendererPosition = new UnityEngine.Vector3(4f, 6f, 6f);

            var before =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { beforeObservation },
                    8);
            var moved =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { movedObservation },
                    8);

            Assert.AreEqual(before.Fingerprint, moved.Fingerprint,
                "Transform diagnostics must not alter the existing dynamic-state fingerprint.");
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshotsMatchAcrossSamples(
                    before, moved, before, moved, before, moved),
                "The existing structural renderer fingerprint remains independent of transform diagnostics.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererPositionsMatchAcrossSamples(
                    before, moved, before, moved, before, moved),
                "Exact actor and renderer position stability is an additional acceptance gate.");
            Assert.AreEqual(
                "POSITION_MISMATCH",
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererPositionSnapshotMatchStatus(
                    before,
                    moved));

            movedObservation.Visible = false;
            var changed =
                PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                    new[] { movedObservation },
                    8);
            string difference =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DescribeDynamicRendererDifference(
                    before,
                    changed,
                    8);
            StringAssert.Contains("ownerPosition=(1,2,3)", difference);
            StringAssert.Contains("rendererPosition=(1,3,3)", difference);
            StringAssert.Contains("ownerPosition=(4,5,6)", difference);
            StringAssert.Contains("rendererPosition=(4,6,6)", difference);
        }


        [Test]
        public void DynamicContributionRangeAccountsForVisibilityAndGeometryButNotPose()
        {
            var visibleObservation = MakeDynamicRendererObservation(101, 41, true);
            var movedObservation = visibleObservation;
            movedObservation.OwnerPosition = new UnityEngine.Vector3(400f, 5f, 6f);
            movedObservation.RendererPosition = new UnityEngine.Vector3(400f, 6f, 6f);
            var visible = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { visibleObservation }, 8);
            var moved = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { movedObservation }, 8);
            var hidden = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { MakeDynamicRendererObservation(101, 41, false) }, 8);

            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererLoadRange range;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TrySummarizeDynamicRendererLoadRange(
                    new[] { visible, moved, visible, hidden, visible, visible },
                    out range));
            Assert.AreEqual(1, range.MaximumVisibleRenderers - range.MinimumVisibleRenderers,
                "The visibility fixture needs to be represented by the main-camera census.");
            Assert.AreEqual(1, range.VisibleSubmissionRange);
            Assert.AreEqual(4, range.VisibleTriangleRange);
            Assert.AreEqual(8, range.VisibleVertexRange);

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TrySummarizeDynamicRendererLoadRange(
                    new[] { visible, visible, null, hidden, visible, visible },
                    out range),
                "Missing boundary actor data must fail closed.");
        }

        [Test]
        public void MovingActorsUseTheAllActiveSubmissionEnvelopeInsteadOfAStationaryGate()
        {
            var visibleActor = MakeDynamicRendererObservation(101, 41, true);
            var actorOutsideView = MakeDynamicRendererObservation(202, 42, false);
            var bothOutsideView = visibleActor;
            bothOutsideView.Visible = false;
            bothOutsideView.CameraFrustumVisible = false;
            var twoActors = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { visibleActor, actorOutsideView }, 8);
            var allOutside = PortableRuntimeV2UniversalRmbAbaCaptureController.CreateDynamicRendererSnapshot(
                new[] { bothOutsideView, actorOutsideView }, 8);
            var snapshots = new[] { twoActors, allOutside, twoActors, allOutside, twoActors, allOutside };

            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererLoadRange range;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TrySummarizeDynamicRendererLoadRange(
                    snapshots,
                    out range));
            Assert.AreEqual(1, range.VisibleSubmissionRange);
            Assert.AreEqual(2, range.MaximumPotentialSubmissionUpperBound,
                "An off-camera active actor is included in the movement envelope.");
            Assert.AreEqual(2, range.MaximumPotentialMaterialSlotUpperBound);
            Assert.AreEqual(8, range.MaximumPotentialTriangleUpperBound);
            Assert.AreEqual(16, range.MaximumPotentialVertexUpperBound);

            long envelope =
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorSubmissionEnvelope(
                    true,
                    range,
                    false,
                    false,
                    true);
            Assert.AreEqual(2, envelope);
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorLoadAttributionPass(
                    true, envelope, true, 86, 255.0, 186.0, 1.0),
                "Recorded actor movement is accounted through the all-active renderer upper bound.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicActorLoadAttributionPass(
                    false, envelope, true, 86, 255.0, 186.0, 1.0),
                "Unavailable actor renderer evidence remains fail-closed.");
        }


        [Test]
        public void HybridSavingMustExceedStockVariabilityAndDynamicActorEnvelope()
        {
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsHybridDeltaBeyondUncertainty(
                    100.0, 80.0, 5.0, 10),
                "A 20-call reduction exceeds the combined 15-call uncertainty envelope.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsHybridDeltaBeyondUncertainty(
                    100.0, 80.0, 10.0, 10),
                "A reduction equal to the combined uncertainty envelope is not attributable.");
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.IsHybridDeltaBeyondUncertainty(
                    100.0, 101.0, 0.0, 0),
                "A regression cannot be reported as a saving.");
        }


        [Test]
        public void RmbFrustumCoverageMustPreserveTargetCountAcrossAllThreeStates()
        {
            var stockA0 = MakeRmbFrustumSample(8, 24);
            var hybrid = MakeRmbFrustumSample(8, 10);
            var stockA1 = MakeRmbFrustumSample(8, 24);

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFrustumCoverageStable(
                    stockA0,
                    hybrid,
                    stockA1));

            hybrid = MakeRmbFrustumSample(7, 10);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFrustumCoverageStable(
                    stockA0,
                    hybrid,
                    stockA1),
                "Hybrid must not silently lose a stock-visible RMB target.");

            hybrid = MakeRmbFrustumSample(8, 10);
            hybrid.CameraVisibleRmbTargetsEnd--;
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFrustumCoverageStable(
                    stockA0,
                    hybrid,
                    stockA1),
                "RMB frustum coverage must remain stable through every sample window.");

            stockA1 = MakeRmbFrustumSample(8, 25);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.RmbFrustumCoverageStable(
                    stockA0,
                    hybrid,
                    stockA1),
                "The two Stock controls must expose the same camera-visible submission slots.");
        }


        private static PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            MakeRmbFrustumSample(int targetCount, int submissionSlots)
        {
            return new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                CameraVisibleRmbTargetsStart = targetCount,
                CameraVisibleRmbTargetsEnd = targetCount,
                CameraVisibleRmbSubmissionSlotsStart = submissionSlots,
                CameraVisibleRmbSubmissionSlotsEnd = submissionSlots,
            };
        }


        [Test]
        public void StockControlUncertaintyIncludesObservedDriftAndWithinWindowSpread()
        {
            var a0 = MakeCounterSample(100.0, 105.0, 110.0);
            var a1 = MakeCounterSample(102.0, 106.0, 112.0);
            double uncertainty;

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryGetCounterControlUncertainty(
                    a0, a1, "drawcalls", out uncertainty));
            Assert.AreEqual(12.0, uncertainty, 0.0001);
        }


        [Test]
        public void WorldTimeMayAdvanceWhileSemanticLightingAndClimateRemainExact()
        {
            var a0 = MakeWorldTimeSample(500UL, 506UL);
            var b1 = MakeWorldTimeSample(506UL, 512UL);
            var a1 = MakeWorldTimeSample(512UL, 518UL);

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    a0, b1, a1));

            b1.WorldTimeEndSeconds = 501UL;
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    a0, b1, a1),
                "WorldTime moving backwards within a sample must reject the sequence.");

            b1 = MakeWorldTimeSample(506UL, 512UL);
            b1.WorldConditionEnd = "Temperate/Winter|day=False|night=True|cityLights=True";
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    a0, b1, a1),
                "A day/night or climate boundary change must reject the sequence.");

            b1 = MakeWorldTimeSample(506UL, 512UL);
            a1 = MakeWorldTimeSample(505UL, 518UL);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    a0, b1, a1),
                "WorldTime must remain monotonic across the ordered A0/B1/A1 sequence.");

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    a0, b1),
                "Incomplete sample sets must fail closed.");
        }


        private static PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            MakeWorldTimeSample(ulong startSeconds, ulong endSeconds)
        {
            return new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                WorldTimeStartSeconds = startSeconds,
                WorldTimeEndSeconds = endSeconds,
                WorldConditionStart = "Temperate/Winter|day=True|night=False|cityLights=False",
                WorldConditionEnd = "Temperate/Winter|day=True|night=False|cityLights=False",
            };
        }

        private static PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            MakeCounterSample(double mean, double p95, double max)
        {
            var sample = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample();
            sample.Metrics.Add("drawcalls", new PortableRuntimeV2UniversalRmbAbaCaptureController.MetricSummary
            {
                Samples = 600,
                Mean = mean,
                P95 = p95,
                Max = max,
                Source = "Draw Calls",
            });
            return sample;
        }
}
}
#endif
