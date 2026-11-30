#if UNITY_EDITOR

using System.Collections.Generic;
using DaggerfallConnect;
using UnityEngine;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2MatchedReplayQualificationContractTests
    {
        [Test]
        public void AwaySaveSelectionUsesNewestExactNameAndRejectsNewestTimestampTies()
        {
            CodexStartAndLoadLatestSave.SaveCandidate[] candidates =
            {
                new CodexStartAndLoadLatestSave.SaveCandidate
                {
                    Key = 4,
                    SaveName = "away",
                    CharacterName = "Earlier Character",
                    RealTimeTicks = 100,
                },
                new CodexStartAndLoadLatestSave.SaveCandidate
                {
                    Key = 19,
                    SaveName = "away",
                    CharacterName = "Newest Character",
                    RealTimeTicks = 300,
                },
                new CodexStartAndLoadLatestSave.SaveCandidate
                {
                    Key = 23,
                    SaveName = "another-save",
                    CharacterName = "Other Character",
                    RealTimeTicks = 900,
                },
            };

            CodexStartAndLoadLatestSave.SaveCandidate selected;
            int matchCount;
            string error;
            Assert.IsTrue(CodexStartAndLoadLatestSave.TrySelectNewestNamedSave(
                candidates,
                "away",
                out selected,
                out matchCount,
                out error), error);
            Assert.AreEqual(2, matchCount);
            Assert.AreEqual(19, selected.Key);
            Assert.AreEqual("Newest Character", selected.CharacterName);
            Assert.AreEqual(300, selected.RealTimeTicks);

            CodexStartAndLoadLatestSave.SaveCandidate[] tiedNewest =
            {
                candidates[0],
                candidates[1],
                new CodexStartAndLoadLatestSave.SaveCandidate
                {
                    Key = 88,
                    SaveName = "away",
                    CharacterName = "Tied Character",
                    RealTimeTicks = 300,
                },
            };
            Assert.IsFalse(CodexStartAndLoadLatestSave.TrySelectNewestNamedSave(
                tiedNewest,
                "away",
                out selected,
                out matchCount,
                out error));
            Assert.AreEqual(3, matchCount);
            StringAssert.Contains("ambiguous", error);
            StringAssert.Contains("tiedNewest=2", error);
        }

        [Test]
        public void MatchedReplaySourceIdentityFailureNamesTargetAndMissingPrerequisites()
        {
            GameObject root = new GameObject("MatchedReplayIdentityDiagnosticTarget");
            try
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget target =
                    root.AddComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                string identity;
                string error;

                Assert.IsFalse(target.TryGetEditorMatchedReplaySourceIdentity(
                    out identity,
                    out error));
                Assert.IsNull(identity);
                StringAssert.Contains("MatchedReplayIdentityDiagnosticTarget", error);
                StringAssert.Contains("configured=false", error);
                StringAssert.Contains("sourceOwner=null", error);
                StringAssert.Contains("sourceFilter=null", error);
                StringAssert.Contains("sourceRenderer=null", error);
                StringAssert.Contains("sourceArchive=missing", error);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ConfiguredStockTargetExposesSourceIdentityBeforeHybridOptIn()
        {
            GameObject root = new GameObject("MatchedReplayStockProvisioningTarget");
            Mesh stockMesh = new Mesh { name = "MatchedReplayStockMesh" };
            try
            {
                MeshFilter filter = root.AddComponent<MeshFilter>();
                filter.sharedMesh = stockMesh;
                MeshRenderer renderer = root.AddComponent<MeshRenderer>();
                root.AddComponent<DaggerfallMesh>();
                PortableRuntimeV2UniversalRmbRuntimeTarget target =
                    root.AddComponent<PortableRuntimeV2UniversalRmbRuntimeTarget>();
                DFBlock block = new DFBlock
                {
                    Type = DFBlock.BlockTypes.Rmb,
                    Index = 7,
                    Position = 1234,
                    Name = "TESTRMB",
                };

                target.ConfigureForSource("BLOCKS.BSA", block);

                string identity;
                string error;
                Assert.IsFalse(target.TryGetEditorMatchedReplaySourceIdentity(
                    out identity,
                    out error));
                Assert.IsNull(identity);
                StringAssert.Contains("climateAssignment=missing", error);
                StringAssert.DoesNotContain("sourceFilter=null", error);
                StringAssert.DoesNotContain("sourceRenderer=null", error);
                Assert.IsFalse(target.IsHybridActive);
                Assert.IsTrue(renderer.enabled);
                Assert.AreSame(stockMesh, filter.sharedMesh);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(stockMesh);
            }
        }

        [Test]
        public void ExactCorrespondingBoundariesPassWhileSimulationAdvancesWithinWindows()
        {
            PortableRuntimeV2MatchedReplayQualification.RunRecord a0 = CreateRun("A0", "Stock", "stock");
            PortableRuntimeV2MatchedReplayQualification.RunRecord b1 = CreateRun("B1", "Hybrid", "hybrid");
            PortableRuntimeV2MatchedReplayQualification.RunRecord a1 = CreateRun("A1", "Stock", "stock");

            a0.Start.WorldTimeSeconds = 1000UL;
            b1.Start.WorldTimeSeconds = 1000UL;
            a1.Start.WorldTimeSeconds = 1000UL;
            a0.End.WorldTimeSeconds = 1120UL;
            b1.End.WorldTimeSeconds = 1120UL;
            a1.End.WorldTimeSeconds = 1120UL;

            a0.Start.ActorFingerprint = "same-actor-membership";
            b1.Start.ActorFingerprint = "same-actor-membership";
            a1.Start.ActorFingerprint = "same-actor-membership";
            a0.End.ActorFingerprint = "same-actor-membership";
            b1.End.ActorFingerprint = "same-actor-membership";
            a1.End.ActorFingerprint = "same-actor-membership";
            a0.Start.DynamicRendererFingerprint = "renderers-start";
            b1.Start.DynamicRendererFingerprint = "renderers-start";
            a1.Start.DynamicRendererFingerprint = "renderers-start";
            a0.End.DynamicRendererFingerprint = "renderers-end";
            b1.End.DynamicRendererFingerprint = "renderers-end";
            a1.End.DynamicRendererFingerprint = "renderers-end";

            string report;
            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report),
                report);
            StringAssert.Contains("withinWindowMotionAndWorldTimeProgression=allowed", report);

            var strictSample = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                WorldTimeStartSeconds = 1000UL,
                WorldTimeEndSeconds = 1120UL,
            };
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.WorldTimeMatchesAcrossSamples(
                    strictSample,
                    strictSample,
                    strictSample),
                "The original continuous A/B/A WorldTime gate must remain unchanged.");
        }

        [Test]
        public void MatchedReplayComparisonReportsAbaMetricValuesAndHybridDeltas()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            b1.ProfilerReport = CreateProfilerReport("RMB-MATCHED-B1", 80.0);

            string report;
            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report),
                report);
            StringAssert.Contains("drawcallsMeanA0B1A1=100/80/100", report);
            StringAssert.Contains("drawcallsHybridVsA0Pct=-20", report);
            StringAssert.Contains("frameMeanMsA0B1A1=7.1/7.1/7.1", report);
            StringAssert.Contains("frameP95MsA0B1A1=8.2/8.2/8.2", report);
            StringAssert.Contains("negative=lower", report);
            StringAssert.Contains("visualAndFullRestorationGates=still-required", report);
        }

        [Test]
        public void RunRecordProducerAcceptsOnlyMatchingProfilerAndBoundaryState()
        {
            var source = CreateRun("A0", "Stock", "stock");
            var sample = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                Report = source.ProfilerReport,
                RendererSignature = source.ActiveTargetRendererFingerprintEnd,
                WorldTimeStartSeconds = source.Start.WorldTimeSeconds,
                WorldTimeEndSeconds = source.End.WorldTimeSeconds,
            };

            PortableRuntimeV2MatchedReplayQualification.RunRecord produced;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryCreateRunRecord(
                    source.ReplayId,
                    source.Label,
                    source.Mode,
                    sample,
                    source.Start,
                    source.End,
                    source.StockRendererFingerprint,
                    source.ActiveTargetRendererFingerprintStart,
                    source.ActiveTargetRendererFingerprintEnd,
                    source.TargetCount,
                    source.LeaseCount,
                    source.WindowCount,
                    out produced,
                    out error),
                error);
            Assert.AreEqual(source.ReplayId, produced.ReplayId);
            Assert.AreEqual(source.ProfilerReport, produced.ProfilerReport);

            string storedReplayId = "producer-" + System.Guid.NewGuid().ToString("N");
            string storedRecordKey =
                PortableRuntimeV2MatchedReplayQualification.ResultSessionKeyPrefix +
                storedReplayId + ".A0";
            try
            {
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryCreateAndStoreRunRecord(
                        storedReplayId,
                        source.Label,
                        source.Mode,
                        sample,
                        source.Start,
                        source.End,
                        source.StockRendererFingerprint,
                        source.ActiveTargetRendererFingerprintStart,
                        source.ActiveTargetRendererFingerprintEnd,
                        source.TargetCount,
                        source.LeaseCount,
                        source.WindowCount,
                        out error),
                    error);
                Assert.IsFalse(
                    PortableRuntimeV2MatchedReplayQualification.TryCreateAndStoreRunRecord(
                        storedReplayId,
                        source.Label,
                        source.Mode,
                        sample,
                        source.Start,
                        source.End,
                        source.StockRendererFingerprint,
                        source.ActiveTargetRendererFingerprintStart,
                        source.ActiveTargetRendererFingerprintEnd,
                        source.TargetCount,
                        source.LeaseCount,
                        source.WindowCount,
                        out error));
                StringAssert.Contains("refusing overwrite", error);
            }
            finally
            {
                UnityEditor.SessionState.EraseString(storedRecordKey);
            }

            sample.WorldTimeEndSeconds++;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCreateRunRecord(
                    source.ReplayId,
                    source.Label,
                    source.Mode,
                    sample,
                    source.Start,
                    source.End,
                    source.StockRendererFingerprint,
                    source.ActiveTargetRendererFingerprintStart,
                    source.ActiveTargetRendererFingerprintEnd,
                    source.TargetCount,
                    source.LeaseCount,
                    source.WindowCount,
                    out produced,
                    out error));
            StringAssert.Contains("WorldTime does not match", error);
        }

        [Test]
        public void RunRecordProducerRejectsTargetFingerprintNotCapturedAtBoundary()
        {
            var source = CreateRun("A0", "Stock", "stock");
            var sample = new PortableRuntimeV2UniversalRmbAbaCaptureController.Sample
            {
                Report = source.ProfilerReport,
                RendererSignature = source.ActiveTargetRendererFingerprintEnd,
                WorldTimeStartSeconds = source.Start.WorldTimeSeconds,
                WorldTimeEndSeconds = source.End.WorldTimeSeconds,
            };
            source.End.TargetRendererFingerprint = new string('c', 64);

            PortableRuntimeV2MatchedReplayQualification.RunRecord produced;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCreateRunRecord(
                    source.ReplayId,
                    source.Label,
                    source.Mode,
                    sample,
                    source.Start,
                    source.End,
                    source.StockRendererFingerprint,
                    source.ActiveTargetRendererFingerprintStart,
                    source.ActiveTargetRendererFingerprintEnd,
                    source.TargetCount,
                    source.LeaseCount,
                    source.WindowCount,
                    out produced,
                    out error));
            StringAssert.Contains("do not match the run boundary records", error);
        }

        [Test]
        public void LiveCollectorUsesQualifiedBoundariesAndRestoresStockBeforeStoringHybrid()
        {
            string projectRoot = System.IO.Directory.GetParent(Application.dataPath).FullName;
            string path = System.IO.Path.Combine(
                projectRoot,
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2MatchedReplayRunCapture.cs");
            string source = System.IO.File.ReadAllText(path);

            StringAssert.Contains("CollectStartGatePredicates(", source);
            StringAssert.Contains("CodexRuntimeEvidenceValidity.IsInvalid", source);
            StringAssert.Contains("RequiredReadyStartFrame", source);
            StringAssert.Contains("RequiredReadyEndFrame", source);
            StringAssert.Contains("TryBuildDynamicRendererFingerprints(", source);
            StringAssert.Contains("TryCaptureStableTargetRendererFingerprint(", source);
            StringAssert.Contains("ArmGuardedAbaCapture(", source);
            StringAssert.Contains("RestoreMatchedReplayAutomaticCaptureSuppression(", source);
            StringAssert.Contains("RuntimeOptInChanged(enabled)", System.IO.File.ReadAllText(System.IO.Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2UniversalRmbRuntimePackage.cs")));
            StringAssert.Contains("SaveKeyPreferenceKey", source);
            StringAssert.Contains("SaveNamePreferenceKey", source);
            StringAssert.Contains("CharacterPreferenceKey", source);
            StringAssert.DoesNotContain("EditorApplication.isPlaying = true", source);
            StringAssert.DoesNotContain("Time.timeScale =", source);
            StringAssert.DoesNotContain("Random.InitState(", source);
            StringAssert.DoesNotContain("WorldTime.Now =", source);
            StringAssert.DoesNotContain("PlayerMotor.transform.position =", source);
            StringAssert.DoesNotContain("key=6/ц/Helseth S'tham", source);

            const string restoreSignature = "private static void TickMatchedReplayStockRestore()";
            const string storeSignature = "private static void StoreMatchedReplayRecordAndFinish()";
            int restoreStart = source.IndexOf(restoreSignature, System.StringComparison.Ordinal);
            int storeStart = source.IndexOf(storeSignature, restoreStart, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(restoreStart, 0, "Exact Stock restoration handler is required.");
            Assert.Greater(storeStart, restoreStart, "Record storage must follow the restoration handler.");
            string restoreBody = source.Substring(restoreStart, storeStart - restoreStart);

            int exactStock = restoreBody.IndexOf("IsStockReady(snapshot)", System.StringComparison.Ordinal);
            int exactCount = restoreBody.IndexOf("snapshot.TargetCount == RequiredTargetCount", System.StringComparison.Ordinal);
            int contentFingerprint = restoreBody.IndexOf("TryCaptureStableTargetRendererFingerprint(", System.StringComparison.Ordinal);
            int optOutComplete = restoreBody.IndexOf("matchedReplayHybridRequested = false;", System.StringComparison.Ordinal);
            int abortGate = restoreBody.IndexOf("if (!string.IsNullOrEmpty(matchedReplayFailure))", System.StringComparison.Ordinal);
            int storeRecord = restoreBody.IndexOf("StoreMatchedReplayRecordAndFinish();", System.StringComparison.Ordinal);

            Assert.GreaterOrEqual(exactStock, 0);
            Assert.Greater(exactCount, exactStock);
            Assert.Greater(contentFingerprint, exactCount);
            Assert.Greater(optOutComplete, contentFingerprint);
            Assert.Greater(abortGate, optOutComplete);
            Assert.Greater(storeRecord, abortGate);

            int failureStart = source.IndexOf(
                "private static void FailMatchedReplay(string reason)",
                System.StringComparison.Ordinal);
            int failureRestoreState = source.IndexOf(
                "matchedReplayRunStage = MatchedReplayRunStage.RestoreStock;",
                failureStart,
                System.StringComparison.Ordinal);
            int failureOptOut = source.IndexOf(
                "PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);",
                failureStart,
                System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(failureStart, 0);
            Assert.Greater(failureRestoreState, failureStart);
            Assert.Greater(failureOptOut, failureRestoreState,
                "SetRuntimeOptIn synchronously invokes lifecycle subscribers; the restore guard must be active first.");

            int measuredStart = source.IndexOf(
                "private static void TickMatchedReplayMeasuredWindow()",
                System.StringComparison.Ordinal);
            int hybridBranch = source.IndexOf(
                "if (matchedReplayMode == \"Hybrid\")",
                measuredStart,
                System.StringComparison.Ordinal);
            int measuredRestoreState = source.IndexOf(
                "matchedReplayRunStage = MatchedReplayRunStage.RestoreStock;",
                hybridBranch,
                System.StringComparison.Ordinal);
            int measuredOptOut = source.IndexOf(
                "PortableRuntimeV2UniversalRmbRuntimePackage.SetRuntimeOptIn(false);",
                hybridBranch,
                System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(measuredStart, 0);
            Assert.GreaterOrEqual(hybridBranch, measuredStart);
            Assert.Greater(measuredRestoreState, hybridBranch);
            Assert.Greater(measuredOptOut, measuredRestoreState,
                "Normal B1 opt-out must enter guarded Stock restoration before synchronous lifecycle callbacks.");
        }

        [Test]
        public void MatchedReplayEnvironmentIgnoresTransientTargetInstanceIds()
        {
            string first;
            string second;
            string changedClimate;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplayEnvironmentFingerprint(
                    "Temperate/Winter|targets=10,20,30",
                    "winter|day=True|night=False|cityLights=False",
                    "quality=2|vSync=0|aa=0|targetFrameRate=30|timeScale=1",
                    out first,
                    out error),
                error);
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplayEnvironmentFingerprint(
                    "Temperate/Winter|targets=10010,10020,10030",
                    "winter|day=True|night=False|cityLights=False",
                    "quality=2|vSync=0|aa=0|targetFrameRate=30|timeScale=1",
                    out second,
                    out error),
                error);
            Assert.AreEqual(first, second);

            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplayEnvironmentFingerprint(
                    "Temperate/Summer|targets=10010,10020,10030",
                    "winter|day=True|night=False|cityLights=False",
                    "quality=2|vSync=0|aa=0|targetFrameRate=30|timeScale=1",
                    out changedClimate,
                    out error),
                error);
            Assert.AreNotEqual(first, changedClimate);
            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplayEnvironmentFingerprint(
                    "Temperate/Winter",
                    "winter|day=True",
                    "quality=2",
                    out changedClimate,
                    out error));
            StringAssert.Contains("separable transient identity suffix", error);
        }

        [Test]
        public void MatchedReplaySaveIdentityUsesQualifiedSolidWallSaveOnly()
        {
            string identity;
            string error;
            Assert.IsTrue(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplaySaveIdentity(
                    6,
                    "ц",
                    "Helseth S'tham",
                    out identity,
                    out error),
                error);
            StringAssert.Contains("key=6;saveName=ц;character=Helseth S'tham", identity);

            Assert.IsFalse(
                PortableRuntimeV2UniversalRmbAbaCaptureController.TryBuildMatchedReplaySaveIdentity(
                    6,
                    "other-save",
                    "Helseth S'tham",
                    out identity,
                    out error));
            StringAssert.Contains("qualified Solid-Wall save identity", error);
        }

[Test]
        public void ActorMismatchAtCorrespondingBoundaryFailsClosed()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a1.Start.ActorFingerprint = "different-actor-set";
            a1.End.ActorFingerprint = "different-actor-set";

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("actor fingerprint mismatch", report);
        }

        [Test]
        public void DynamicRendererMismatchAtCorrespondingBoundaryFailsClosed()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            b1.Start.DynamicRendererFingerprint = "different-visible-texture-uv-pose";

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("dynamic renderer fingerprint mismatch", report);
        }

        [Test]
        public void WorldTimeOrFrameBoundaryMismatchFailsClosed()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a1.End.WorldTimeSeconds++;

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("exact WorldTime fingerprint mismatch", report);

            a1 = CreateRun("A1", "Stock", "stock");
            a1.End.ReadyRelativeFrame++;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("exact READY-relative frame boundaries", report);
        }

        [TestCase("scene")]
        [TestCase("save")]
        [TestCase("environment")]
        [TestCase("camera")]
        public void ExactSceneSaveEnvironmentAndCameraMismatchesFailClosed(string field)
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");

            switch (field)
            {
                case "scene":
                    b1.Start.ScenePath = "Assets/Scenes/OtherScene.unity";
                    break;
                case "save":
                    b1.Start.SaveIdentity = "different-save";
                    break;
                case "environment":
                    b1.Start.EnvironmentFingerprint = "different-climate-or-settings";
                    break;
                case "camera":
                    b1.Start.CameraFingerprint = "different-camera-pose-or-resolution";
                    break;
                default:
                    Assert.Fail("Unexpected matched-replay context field: " + field);
                    break;
            }

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("start scene/save/environment/camera fingerprint mismatch", report);
        }

        [Test]
        public void ClimateEnvironmentChangeWithinOneRunFailsClosed()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a0.End.EnvironmentFingerprint = "later-climate-or-settings";
            b1.End.EnvironmentFingerprint = "later-climate-or-settings";
            a1.End.EnvironmentFingerprint = "later-climate-or-settings";

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("climate/season/render environment changed within a replay window", report);
        }

        [Test]
        public void StockRestorationAndCounterControlGatesRemainExact()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a1.ActiveTargetRendererFingerprintEnd = new string('c', 64);
            a1.End.TargetRendererFingerprint = new string('c', 64);
            string report;

            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains(
                "active target renderer fingerprint does not match its exact Stock baseline",
                report);

            a1 = CreateRun("A1", "Stock", "stock");
            a1.ProfilerReport = CreateProfilerReport("RMB-MATCHED-A1", 102.0);
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("Stock ProfilerRecorder controls do not match exactly", report);
        }

        [Test]
        public void MatchedReplayRejectsLegacyUnversionedRendererSignatures()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a0.TargetRendererFingerprintSchema = null;

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("stable target fingerprint schema is invalid", report);

            a0 = CreateRun("A0", "Stock", "stock");
            a0.StockRendererFingerprint = "target#instance-123/mesh#instance-456";
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("stable target renderer SHA-256 fingerprint is malformed", report);
        }

        [Test]
        public void StableTargetRendererFingerprintIgnoresInstanceIdsAndInputOrder()
        {
            var first = CreateStableTargetRendererObservations(1);
            var reordered = CreateStableTargetRendererObservations(10000);
            reordered.Reverse();
            string firstFingerprint;
            string reorderedFingerprint;
            string error;

            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryBuildStableTargetRendererFingerprint(
                    first,
                    67,
                    out firstFingerprint,
                    out error),
                error);
            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryBuildStableTargetRendererFingerprint(
                    reordered,
                    67,
                    out reorderedFingerprint,
                    out error),
                error);
            Assert.AreEqual(firstFingerprint, reorderedFingerprint);

            reordered[0].MaterialFingerprint = "changed-material-content";
            string changedFingerprint;
            Assert.IsTrue(
                PortableRuntimeV2MatchedReplayQualification.TryBuildStableTargetRendererFingerprint(
                    reordered,
                    67,
                    out changedFingerprint,
                    out error),
                error);
            Assert.AreNotEqual(firstFingerprint, changedFingerprint);
        }

        [Test]
        public void StableTargetRendererFingerprintRejectsMissingAndDuplicateSources()
        {
            var observations = CreateStableTargetRendererObservations(1);
            observations.RemoveAt(observations.Count - 1);
            string fingerprint;
            string error;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryBuildStableTargetRendererFingerprint(
                    observations,
                    67,
                    out fingerprint,
                    out error));
            StringAssert.Contains("source count", error);

            observations = CreateStableTargetRendererObservations(1);
            observations[1].StableSourceIdentity = observations[0].StableSourceIdentity;
            observations[1].StableRendererIdentity = observations[0].StableRendererIdentity;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryBuildStableTargetRendererFingerprint(
                    observations,
                    66,
                    out fingerprint,
                    out error));
            StringAssert.Contains("duplicate stable target renderer identity", error);
        }

[Test]
        public void IncompleteOrZeroProfilerRecorderEvidenceIsRejected()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            string validReport = CreateProfilerReport("RMB-MATCHED-B1", 99.0);
            b1.ProfilerReport = validReport.Replace(
                "metric.batches=samples:600,mean:99,p95:100,max:101,source:FrameWorkProfilerRecorder\n",
                string.Empty);

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains(
                "required nonzero ProfilerRecorder metric is missing: batches",
                report);

            b1 = CreateRun("B1", "Hybrid", "hybrid");
            b1.ProfilerReport = validReport.Replace(
                "metric.vertices=samples:600,mean:2000",
                "metric.vertices=samples:600,mean:0");
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("metric vertices has missing/zero samples", report);
        }

        private static List<PortableRuntimeV2MatchedReplayQualification.TargetRendererFingerprintObservation>
            CreateStableTargetRendererObservations(int instanceIdBase)
        {
            var observations = new List<PortableRuntimeV2MatchedReplayQualification.TargetRendererFingerprintObservation>();
            for (int i = 0; i < 67; i++)
            {
                observations.Add(new PortableRuntimeV2MatchedReplayQualification.TargetRendererFingerprintObservation
                {
                    RuntimeTargetInstanceId = instanceIdBase + i,
                    StableSourceIdentity = "archive=city.rmb|block=" + i,
                    StableRendererIdentity = "CombinedModels/Renderer",
                    RendererType = "MeshRenderer",
                    HybridActive = i < 30,
                    ReleasePending = false,
                    ActiveInHierarchy = true,
                    Enabled = true,
                    Visible = true,
                    ForceRenderingOff = false,
                    Position = new Vector3(i, 0.0f, -i),
                    Rotation = Quaternion.identity,
                    LossyScale = Vector3.one,
                    MeshFingerprint = "mesh-content-" + i,
                    MaterialFingerprint = "material-content-" + i,
                });
            }

            return observations;
        }

        private static PortableRuntimeV2MatchedReplayQualification.RunRecord CreateRun(
            string label,
            string mode,
            string activeTargetSignature)
        {
            string replayId = "matched-replay-contract-test";
            bool hybrid = mode == "Hybrid";
            string stockFingerprint = new string('a', 64);
            string activeFingerprint = activeTargetSignature == "stock"
                ? stockFingerprint
                : new string('b', 64);
            var boundaryStart = CreateBoundary(
                180, "actor-identities", "dynamic-start", activeFingerprint, 1000UL);
            var boundaryEnd = CreateBoundary(
                960, "actor-identities", "dynamic-end", activeFingerprint, 1120UL);
            return new PortableRuntimeV2MatchedReplayQualification.RunRecord
            {
                ReplayId = replayId,
                Label = label,
                Mode = mode,
                WarmupFrames = 180,
                MeasuredFrames = 600,
                TargetCount = 67,
                LeaseCount = hybrid ? 30 : 0,
                WindowCount = hybrid ? 30 : 0,
                TargetRendererFingerprintSchema =
                    PortableRuntimeV2MatchedReplayQualification.StableTargetRendererFingerprintSchema,
                StockRendererFingerprint = stockFingerprint,
                ActiveTargetRendererFingerprintStart = activeFingerprint,
                ActiveTargetRendererFingerprintEnd = activeFingerprint,
                ProfilerReport = CreateProfilerReport("RMB-MATCHED-" + label, 100.0),
                Start = boundaryStart,
                End = boundaryEnd,
            };
        }

        private static PortableRuntimeV2MatchedReplayQualification.Boundary CreateBoundary(
            int frame,
            string actorFingerprint,
            string rendererFingerprint,
            string targetRendererFingerprint,
            ulong worldTime)
        {
            return new PortableRuntimeV2MatchedReplayQualification.Boundary
            {
                ReadyRelativeFrame = frame,
                ScenePath = "Assets/Scenes/DaggerfallUnityGame.unity",
                SaveIdentity = "key6/ц/Helseth S'tham",
                EnvironmentFingerprint = "Winter/day/quality-and-resolution-exact",
                CameraFingerprint = "qualified-solid-wall-camera-exact",
                ActorFingerprint = actorFingerprint,
                DynamicRendererFingerprint = rendererFingerprint,
                TargetRendererFingerprint = targetRendererFingerprint,
                WorldTimeSeconds = worldTime,
            };
        }

        private static string CreateProfilerReport(string reason, double drawCalls)
        {
            return "phase=Complete reason=" + reason + " timedOut=False\n" +
                "frames.warmup=180/180 measured=600/600\n" +
                "frame.meanMs=7.1 p95Ms=8.2 maxMs=10.3\n" +
                "metric.drawcalls=samples:600,mean:" + drawCalls +
                ",p95:101,max:102,source:FrameWorkProfilerRecorder\n" +
                "metric.batches=samples:600,mean:99,p95:100,max:101,source:FrameWorkProfilerRecorder\n" +
                "metric.setpass=samples:600,mean:90,p95:91,max:92,source:FrameWorkProfilerRecorder\n" +
                "metric.triangles=samples:600,mean:1000,p95:1001,max:1002,source:FrameWorkProfilerRecorder\n" +
                "metric.vertices=samples:600,mean:2000,p95:2001,max:2002,source:FrameWorkProfilerRecorder";
        }
    

private static PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshot
            CreateDynamicRendererFixture(
                string rootName,
                float firstUvX,
                out GameObject root,
                out Mesh mesh)
        {
            root = new GameObject(rootName);
            GameObject actor = new GameObject("MobilePersonNPC");
            actor.transform.SetParent(root.transform, false);
            Animator owner = actor.AddComponent<Animator>();
            MeshFilter filter = actor.AddComponent<MeshFilter>();
            MeshRenderer renderer = actor.AddComponent<MeshRenderer>();

            mesh = new Mesh();
            mesh.name = "MatchedReplayQuad";
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 1f, 0f),
                new Vector3(0.5f, 1f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(firstUvX, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;

            var observation =
                new PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation
                {
                    OwnerId = owner.GetInstanceID(),
                    OwnerType = owner.GetType().Name,
                    RendererId = renderer.GetInstanceID(),
                    RendererName = actor.name,
                    RendererType = renderer.GetType().Name,
                    Active = actor.activeInHierarchy,
                    Enabled = renderer.enabled,
                    Visible = renderer.isVisible,
                    ForceRenderingOff = renderer.forceRenderingOff,
                    HasMeshFilter = true,
                    MeshFilterId = filter.GetInstanceID(),
                    SharedMeshId = mesh.GetInstanceID(),
                    SharedMeshName = mesh.name,
                    MeshVertexCount = mesh.vertexCount,
                    MeshTriangleCount = 2,
                    HasTransformPositionSnapshot = true,
                    OwnerPosition = owner.transform.position,
                    RendererPosition = renderer.transform.position,
                    HasTransformPoseSnapshot = true,
                    OwnerRotation = owner.transform.rotation,
                    RendererRotation = renderer.transform.rotation,
                    OwnerLossyScale = owner.transform.lossyScale,
                    RendererLossyScale = renderer.transform.lossyScale,
                    OwnerComponent = owner,
                    RendererComponent = renderer,
                };

            return PortableRuntimeV2UniversalRmbAbaCaptureController
                .CreateDynamicRendererSnapshot(new[] { observation }, 8);
        }


[Test]
        public void DynamicMeshOrUnsupportedRendererChangesFailClosed()
        {
            GameObject root = null;
            Mesh mesh = null;
            string error;
            var snapshot = CreateDynamicRendererFixture(
                "MatchedReplayFingerprintMutationRoot",
                0.0f,
                out root,
                out mesh);
            try
            {
                string actorBefore;
                string rendererBefore;
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        snapshot,
                        out actorBefore,
                        out rendererBefore,
                        out error),
                    error);

                Vector2[] uv = mesh.uv;
                uv[0] = new Vector2(0.25f, uv[0].y);
                mesh.uv = uv;
                string actorAfter;
                string rendererAfter;
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        snapshot,
                        out actorAfter,
                        out rendererAfter,
                        out error),
                    error);
                Assert.AreEqual(actorBefore, actorAfter);
                Assert.AreNotEqual(rendererBefore, rendererAfter);
            }
            finally
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                if (mesh != null)
                    Object.DestroyImmediate(mesh);
            }

            GameObject unsupportedRoot = new GameObject("MatchedReplayUnsupportedRendererRoot");
            try
            {
                GameObject actor = new GameObject("actor");
                actor.transform.SetParent(unsupportedRoot.transform, false);
                Animator owner = actor.AddComponent<Animator>();
                LineRenderer line = actor.AddComponent<LineRenderer>();
                var unsupportedObservation =
                    new PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation
                    {
                        OwnerId = owner.GetInstanceID(),
                        OwnerType = owner.GetType().Name,
                        RendererId = line.GetInstanceID(),
                        RendererName = actor.name,
                        RendererType = line.GetType().Name,
                        Active = true,
                        Enabled = true,
                        Visible = false,
                        HasTransformPositionSnapshot = true,
                        OwnerPosition = owner.transform.position,
                        RendererPosition = line.transform.position,
                        HasTransformPoseSnapshot = true,
                        OwnerRotation = owner.transform.rotation,
                        RendererRotation = line.transform.rotation,
                        OwnerLossyScale = owner.transform.lossyScale,
                        RendererLossyScale = line.transform.lossyScale,
                        OwnerComponent = owner,
                        RendererComponent = line,
                    };
                var unsupported = PortableRuntimeV2UniversalRmbAbaCaptureController
                    .CreateDynamicRendererSnapshot(new[] { unsupportedObservation }, 8);

                string actorFingerprint;
                string rendererFingerprint;
                Assert.IsFalse(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        unsupported,
                        out actorFingerprint,
                        out rendererFingerprint,
                        out error));
                StringAssert.Contains("outside the exact replay fingerprint contract", error);
            }
            finally
            {
                Object.DestroyImmediate(unsupportedRoot);
            }
        }


[Test]
        public void StableDynamicFingerprintsIgnoreUnityInstanceIdsAcrossReplayLoads()
        {
            GameObject root = null;
            Mesh mesh = null;
            string firstActorFingerprint;
            string firstRendererFingerprint;
            string error;
            var first = CreateDynamicRendererFixture(
                "MatchedReplayFingerprintRoot",
                0.0f,
                out root,
                out mesh);
            try
            {
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        first,
                        out firstActorFingerprint,
                        out firstRendererFingerprint,
                        out error),
                    error);

                var observation = first.Observations[0];
                observation.OwnerId += 100000;
                observation.RendererId += 100000;
                observation.MeshFilterId += 100000;
                observation.SharedMeshId += 100000;
                first.Observations[0] = observation;

                string actorFingerprintAfterIdsChange;
                string rendererFingerprintAfterIdsChange;
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        first,
                        out actorFingerprintAfterIdsChange,
                        out rendererFingerprintAfterIdsChange,
                        out error),
                    error);
                Assert.AreEqual(firstActorFingerprint, actorFingerprintAfterIdsChange);
                Assert.AreEqual(firstRendererFingerprint, rendererFingerprintAfterIdsChange);
            }
            finally
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                if (mesh != null)
                    Object.DestroyImmediate(mesh);
            }

            root = null;
            mesh = null;
            try
            {
                var reloaded = CreateDynamicRendererFixture(
                    "MatchedReplayFingerprintRoot",
                    0.0f,
                    out root,
                    out mesh);
                string reloadedActorFingerprint;
                string reloadedRendererFingerprint;
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryBuildDynamicRendererFingerprints(
                        reloaded,
                        out reloadedActorFingerprint,
                        out reloadedRendererFingerprint,
                        out error),
                    error);
                Assert.AreEqual(firstActorFingerprint, reloadedActorFingerprint);
                Assert.AreEqual(firstRendererFingerprint, reloadedRendererFingerprint);
            }
            finally
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                if (mesh != null)
                    Object.DestroyImmediate(mesh);
            }
        }


[Test]
        public void StoredReplayRecordsSurviveSeparateReadsAndRefuseOverwrite()
        {
            string replayId = "contract-" + System.Guid.NewGuid().ToString("N");
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            a0.ReplayId = replayId;
            b1.ReplayId = replayId;
            a1.ReplayId = replayId;

            string error;
            string report;
            string prefix =
                PortableRuntimeV2MatchedReplayQualification.ResultSessionKeyPrefix +
                replayId + ".";
            try
            {
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryStoreRun(replayId, a0, out error),
                    error);
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryStoreRun(replayId, b1, out error),
                    error);
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryStoreRun(replayId, a1, out error),
                    error);
                Assert.IsTrue(
                    PortableRuntimeV2MatchedReplayQualification.TryCompareStoredRuns(
                        replayId,
                        out report),
                    report);
                Assert.IsFalse(
                    PortableRuntimeV2MatchedReplayQualification.TryStoreRun(replayId, a0, out error));
                StringAssert.Contains("refusing overwrite", error);
            }
            finally
            {
                UnityEditor.SessionState.EraseString(prefix + "A0");
                UnityEditor.SessionState.EraseString(prefix + "B1");
                UnityEditor.SessionState.EraseString(prefix + "A1");
            }
        }


[Test]
        public void ActorMembershipChangeWithinReplayWindowFailsClosed()
        {
            var a0 = CreateRun("A0", "Stock", "stock");
            var b1 = CreateRun("B1", "Hybrid", "hybrid");
            var a1 = CreateRun("A1", "Stock", "stock");
            b1.End.ActorFingerprint = "actor-recycled-during-window";

            string report;
            Assert.IsFalse(
                PortableRuntimeV2MatchedReplayQualification.TryCompare(a0, b1, a1, out report));
            StringAssert.Contains("actor identity set changed within a replay window", report);
        }
}
}
#endif
