#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// One bounded diagnostic emitted by the compact B1 bridge. The complete
    /// field-level comparison remains in the existing D-R4A mutation guard;
    /// only this first-N view is retained in the session result.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR5BB1CompactDiagnostic
    {
        public string StableIdentity;
        public string FieldName;
        public string Before;
        public string After;
    }

    /// <summary>
    /// Bounded provenance for the first visual identity collision observed by
    /// the compact bridge. Object instance IDs are diagnostic observations
    /// only; they never participate in a stable identity.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic
    {
        private const int MaximumValueLength = 256;

        public string StableIdentity;
        public string FirstCanonicalPath;
        public string SecondCanonicalPath;
        public string FirstRendererKind;
        public string SecondRendererKind;
        public string FirstComponentKind;
        public string SecondComponentKind;
        public bool ReferenceEqualsObjects;
        public bool UnityObjectEquals;
        public int FirstObjectInstanceId;
        public int SecondObjectInstanceId;
        public string FirstEnumerationPath;
        public string SecondEnumerationPath;
        public bool SameEnumerationPath;
        public string FirstRmbLayoutIdentity;
        public string SecondRmbLayoutIdentity;
        public string FirstSourceCollectionPath;
        public string SecondSourceCollectionPath;

        public string FormatSummary()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("stable=").Append(Bounded(StableIdentity));
            builder.Append(" firstPath=").Append(Bounded(FirstCanonicalPath));
            builder.Append(" secondPath=").Append(Bounded(SecondCanonicalPath));
            builder.Append(" firstRenderer=").Append(Bounded(FirstRendererKind));
            builder.Append(" secondRenderer=").Append(Bounded(SecondRendererKind));
            builder.Append(" firstComponents=").Append(Bounded(FirstComponentKind));
            builder.Append(" secondComponents=").Append(Bounded(SecondComponentKind));
            builder.Append(" referenceEquals=").Append(ReferenceEqualsObjects);
            builder.Append(" unityEquals=").Append(UnityObjectEquals);
            builder.Append(" objectIds=").Append(FirstObjectInstanceId.ToString(CultureInfo.InvariantCulture));
            builder.Append('/').Append(SecondObjectInstanceId.ToString(CultureInfo.InvariantCulture));
            builder.Append(" firstEnumeration=").Append(Bounded(FirstEnumerationPath));
            builder.Append(" secondEnumeration=").Append(Bounded(SecondEnumerationPath));
            builder.Append(" sameEnumeration=").Append(SameEnumerationPath);
            builder.Append(" firstRmb=").Append(Bounded(FirstRmbLayoutIdentity));
            builder.Append(" secondRmb=").Append(Bounded(SecondRmbLayoutIdentity));
            builder.Append(" firstSource=").Append(Bounded(FirstSourceCollectionPath));
            builder.Append(" secondSource=").Append(Bounded(SecondSourceCollectionPath));
            return builder.ToString();
        }

        private static string Bounded(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= MaximumValueLength)
                return value ?? string.Empty;
            return value.Substring(0, MaximumValueLength) + "...";
        }
    }

    /// <summary>
    /// Compact view of one existing D-R4A mutation-guard comparison.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR5BB1CompactComparison
    {
        public string BeforeDigest;
        public string AfterDigest;
        public int BeforeRecordCount;
        public int AfterRecordCount;
        public int RawDifferenceCount;
        public int ForbiddenDifferenceCount;
        public int IgnoredLegitimateDynamicDifferenceCount;
        public int ForbiddenChangedRecordCount;
        public int ForbiddenAddedRecordCount;
        public int ForbiddenRemovedRecordCount;
        public int IgnoredBillboardRecordCount;
        public List<PortableRuntimeV2StageDR5BB1CompactDiagnostic> FirstForbiddenDiagnostics =
            new List<PortableRuntimeV2StageDR5BB1CompactDiagnostic>();

        public bool IsPass
        {
            get { return ForbiddenDifferenceCount == 0; }
        }
    }

    /// <summary>
    /// Compact fingerprint capture metadata. No Unity object or full
    /// diagnostic record is retained here.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR5BB1CompactFingerprintSummary
    {
        public string Digest;
        public int RecordCount;
        public int RendererCount;
        public int MeshFilterCount;
        public int ColliderCount;
    }

    /// <summary>
    /// Session-only B1 result. Full D-R4A captures are deliberately absent;
    /// they live only as locals during one qualification invocation.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR5BB1CompactResult
    {
        public bool Passed;
        public string Decision;
        public string Failure;

        public bool HasTarget;
        public int MapId;
        public int FullRmbCount;
        public int PartialRmbCount;
        public ulong WorldGenerationId;
        public ulong VisibilityRevision;
        public ulong ExteriorVisualContentRevision;
        public PortableRuntimeV2ExteriorSeason EffectiveSeason;

        public PortableRuntimeV2StageDR5BB1CompactFingerprintSummary F0;
        public PortableRuntimeV2StageDR5BB1CompactFingerprintSummary F1;
        public PortableRuntimeV2StageDR5BB1CompactFingerprintSummary F2;
        public PortableRuntimeV2StageDR5BB1CompactFingerprintSummary G0;

        public PortableRuntimeV2StageDR5BB1CompactComparison F0ToF1;
        public PortableRuntimeV2StageDR5BB1CompactComparison F1ToF2;
        public PortableRuntimeV2StageDR5BB1CompactComparison F2ToG0;
        public PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic FirstDuplicate;

        public bool PreValidateV2OwnershipZero;
        public bool PostValidateV2OwnershipZero;
        public int PreValidateCombinedModels;
        public int PreValidateCombinedModelsEnabled;
        public int PostValidateCombinedModels;
        public int PostValidateCombinedModelsEnabled;
        public int PreValidateColliderCount;
        public int PostValidateColliderCount;
        public int PreValidateDoorCount;
        public int PostValidateDoorCount;
        public int PreValidateBuildingCount;
        public int PostValidateBuildingCount;
        public string PreValidateStockInvariantDigest;
        public string PostValidateStockInvariantDigest;

        public bool ValidateInvoked;
        public int ValidateInvocationCount;
        public bool ValidatePassed;

        public string FormatSummary()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("D-R5B/B1 compact qualification: ");
            builder.Append(Passed ? "PASS" : "FAIL");
            builder.Append(" decision=");
            builder.Append(Decision ?? string.Empty);
            builder.Append(" target=");
            builder.Append(HasTarget);
            builder.Append(" map=");
            builder.Append(MapId.ToString(CultureInfo.InvariantCulture));
            builder.Append(" Full/Partial=");
            builder.Append(FullRmbCount.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(PartialRmbCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" token=");
            builder.Append(WorldGenerationId.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(VisibilityRevision.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(ExteriorVisualContentRevision.ToString(CultureInfo.InvariantCulture));
            builder.Append(" season=");
            builder.Append(EffectiveSeason);
            builder.Append(" validate=");
            builder.Append(ValidateInvocationCount.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(ValidatePassed);
            AppendCapture(builder, "F0", F0);
            AppendCapture(builder, "F1", F1);
            AppendCapture(builder, "F2", F2);
            AppendCapture(builder, "G0", G0);
            AppendComparison(builder, "F0->F1", F0ToF1);
            AppendComparison(builder, "F1->F2", F1ToF2);
            AppendComparison(builder, "F2->G0", F2ToG0);
            if (FirstDuplicate != null)
            {
                builder.Append(" duplicate={");
                builder.Append(FirstDuplicate.FormatSummary());
                builder.Append('}');
            }
            builder.Append(" ownership=");
            builder.Append(PreValidateV2OwnershipZero);
            builder.Append('/');
            builder.Append(PostValidateV2OwnershipZero);
            builder.Append(" invariantCombinedModels=");
            builder.Append(PreValidateCombinedModels.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(PreValidateCombinedModelsEnabled.ToString(CultureInfo.InvariantCulture));
            builder.Append("->");
            builder.Append(PostValidateCombinedModels.ToString(CultureInfo.InvariantCulture));
            builder.Append('/');
            builder.Append(PostValidateCombinedModelsEnabled.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(Failure))
            {
                builder.Append(" failure=");
                builder.Append(Failure);
            }
            return builder.ToString();
        }

        private static void AppendCapture(
            StringBuilder builder,
            string name,
            PortableRuntimeV2StageDR5BB1CompactFingerprintSummary capture)
        {
            if (capture == null)
                return;
            builder.Append(' ');
            builder.Append(name);
            builder.Append("={digest=");
            builder.Append(capture.Digest ?? string.Empty);
            builder.Append(" records=");
            builder.Append(capture.RecordCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" renderers=");
            builder.Append(capture.RendererCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" meshFilters=");
            builder.Append(capture.MeshFilterCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" colliders=");
            builder.Append(capture.ColliderCount.ToString(CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        private static void AppendComparison(
            StringBuilder builder,
            string name,
            PortableRuntimeV2StageDR5BB1CompactComparison comparison)
        {
            if (comparison == null)
                return;
            builder.Append(' ');
            builder.Append(name);
            builder.Append("={raw=");
            builder.Append(comparison.RawDifferenceCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" forbidden=");
            builder.Append(comparison.ForbiddenDifferenceCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" ignored=");
            builder.Append(comparison.IgnoredLegitimateDynamicDifferenceCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" billboardRecords=");
            builder.Append(comparison.IgnoredBillboardRecordCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" changedRecords=");
            builder.Append(comparison.ForbiddenChangedRecordCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" added=");
            builder.Append(comparison.ForbiddenAddedRecordCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" removed=");
            builder.Append(comparison.ForbiddenRemovedRecordCount.ToString(CultureInfo.InvariantCulture));
            builder.Append(" diagnostics=");
            builder.Append(comparison.FirstForbiddenDiagnostics == null
                ? 0
                : comparison.FirstForbiddenDiagnostics.Count);
            builder.Append('}');
        }
    }

    /// <summary>
    /// Stopped-mode tooling bridge for the next fresh live D-R5B/B1 run. It
    /// captures and compares the complete D-R4A snapshots in-process, then
    /// exposes only bounded summaries through LastResult.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR5BB1CompactQualification
    {
        private const int ExpectedCanonicalRmbCount = 64;
        private const int ExpectedFullRmbCount = 30;
        private const int ExpectedPartialRmbCount = 34;
        private const int ExpectedFingerprintRecordCount = 115;
        private const int ExpectedFingerprintRendererCount = 115;
        private const int ExpectedFingerprintMeshFilterCount = 115;
        private const int ExpectedFingerprintColliderCount = 76;
        private const int ExpectedFullCandidateUnits = 574;
        private const long ExpectedFullCandidateTriangles = 10499L;
        private const int ExpectedFullBindingCount = 123;
        private const int ExpectedFirstDiagnosticCount = 3;
        private const int MaximumDiagnosticValueLength = 256;

        private static PortableRuntimeV2StageDR5BB1CompactResult lastResult;

        static PortableRuntimeV2StageDR5BB1CompactQualification()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        public static PortableRuntimeV2StageDR5BB1CompactResult LastResult
        {
            get { return lastResult; }
        }

        [MenuItem("Portable Runtime V2/Stage D-R5B/Run Compact B1 Mutation-Guard Qualification")]
        public static void RunCompactB1MutationGuardQualification()
        {
            PortableRuntimeV2StageDR5BB1CompactResult result;
            string error;
            if (!TryRunCurrent(out result, out error))
                Debug.LogError(result == null ? "D-R5B/B1 compact qualification failed closed: " + error : result.FormatSummary());
            else
                Debug.Log(result.FormatSummary());
        }

        /// <summary>
        /// Runs one complete fresh live B1 sequence. This method is guarded
        /// for a future user-started Play Mode session and is not invoked by
        /// stopped tests or by Editor initialization.
        /// </summary>
        public static bool TryRunCurrent(
            out PortableRuntimeV2StageDR5BB1CompactResult result,
            out string error)
        {
            result = new PortableRuntimeV2StageDR5BB1CompactResult
            {
                Decision = "D",
            };
            lastResult = result;
            error = null;

            PortableRuntimeV2StageDR3CLiveShadowSnapshot preflightSnapshot;
            PortableRuntimeV2ExteriorVisualContentToken preflightToken;
            if (!TryCapturePreflight(result, out preflightSnapshot, out preflightToken, out error))
                return Fail(result, error, out error);

            LiveFingerprintCapture f0;
            if (!TryCaptureCurrentFingerprint(out f0, out error))
            {
                CopyFirstDuplicate(result, f0);
                return Fail(result, error, out error);
            }
            CopyFirstDuplicate(result, f0);
            result.F0 = SummarizeCapture(f0);
            result.PreValidateCombinedModels = f0.Stock.CombinedModelCount;
            result.PreValidateCombinedModelsEnabled = f0.Stock.CombinedModelEnabledCount;
            result.PreValidateColliderCount = f0.Stock.ColliderCount;
            result.PreValidateDoorCount = f0.Stock.DoorCount;
            result.PreValidateBuildingCount = f0.Stock.BuildingCount;
            result.PreValidateStockInvariantDigest = f0.Stock.SignatureDigest;
            if (!ValidateFingerprintShape(f0, out error))
                return Fail(result, error, out error);
            if (!f0.Stock.HasCanonicalCombinedModels ||
                f0.Stock.ColliderCount != ExpectedFingerprintColliderCount)
                return Fail(result, "D-R5B/B1 pre-Validate canonical stock invariants are incomplete.", out error);

            LiveFingerprintCapture f1;
            if (!TryCaptureCurrentFingerprint(out f1, out error))
            {
                CopyFirstDuplicate(result, f1);
                return Fail(result, error, out error);
            }
            CopyFirstDuplicate(result, f1);
            result.F1 = SummarizeCapture(f1);
            result.F0ToF1 = CompareAndSummarize(f0, f1);
            if (!result.F0ToF1.IsPass)
                return Fail(result, "D-R5B/B1 pre-Validate F0->F1 mutation guard found forbidden differences.", out error);

            LiveFingerprintCapture f2;
            if (!TryCaptureCurrentFingerprint(out f2, out error))
            {
                CopyFirstDuplicate(result, f2);
                return Fail(result, error, out error);
            }
            CopyFirstDuplicate(result, f2);
            result.F2 = SummarizeCapture(f2);
            result.F1ToF2 = CompareAndSummarize(f1, f2);
            if (!result.F1ToF2.IsPass)
                return Fail(result, "D-R5B/B1 pre-Validate F1->F2 mutation guard found forbidden differences.", out error);
            if (!StockInvariantMatches(f0.Stock, f2.Stock))
                return Fail(result, "D-R5B/B1 pre-Validate collider/door/building or CombinedModels invariants changed.", out error);

            int validateInvocationCount;
            string validationError;
            bool validationPassed = TryInvokeValidatorOnce(
                true,
                delegate(out string invocationError)
                {
                    PortableRuntimeV2ExteriorVisualContentToken ignoredToken;
                    return PortableRuntimeV2StageDR5AEditorBridge.TryValidateCurrent(
                        out ignoredToken,
                        out invocationError);
                },
                out validateInvocationCount,
                out validationError);
            result.ValidateInvoked = validateInvocationCount != 0;
            result.ValidateInvocationCount = validateInvocationCount;
            result.ValidatePassed = validationPassed;
            if (!validationPassed)
                return Fail(result, "D-R5B/B1 existing D-R5A Validate failed: " + validationError, out error);

            LiveFingerprintCapture g0;
            if (!TryCaptureCurrentFingerprint(out g0, out error))
            {
                CopyFirstDuplicate(result, g0);
                return Fail(result, error, out error);
            }
            CopyFirstDuplicate(result, g0);
            result.G0 = SummarizeCapture(g0);
            result.PostValidateCombinedModels = g0.Stock.CombinedModelCount;
            result.PostValidateCombinedModelsEnabled = g0.Stock.CombinedModelEnabledCount;
            result.PostValidateColliderCount = g0.Stock.ColliderCount;
            result.PostValidateDoorCount = g0.Stock.DoorCount;
            result.PostValidateBuildingCount = g0.Stock.BuildingCount;
            result.PostValidateStockInvariantDigest = g0.Stock.SignatureDigest;
            result.F2ToG0 = CompareAndSummarize(f2, g0);
            if (!result.F2ToG0.IsPass)
                return Fail(result, "D-R5B/B1 post-Validate F2->G0 mutation guard found forbidden differences.", out error);
            if (!StockInvariantMatches(f2.Stock, g0.Stock))
                return Fail(result, "D-R5B/B1 post-Validate collider/door/building or CombinedModels invariants changed.", out error);

            PortableRuntimeV2StageDR3CLiveShadowSnapshot postSnapshot;
            if (!TryCapturePostState(preflightSnapshot, preflightToken, out postSnapshot, out error))
                return Fail(result, error, out error);
            result.PostValidateV2OwnershipZero = IsZeroOwnership(postSnapshot);
            if (!result.PostValidateV2OwnershipZero)
                return Fail(result, "D-R5B/B1 post-Validate V2 ownership/resources are nonzero.", out error);

            result.Passed = true;
            result.Decision = "A";
            result.Failure = null;
            error = null;
            lastResult = result;
            return true;
        }

        /// <summary>
        /// Small orchestration seam used by stopped tests to prove the
        /// fail-closed preflight and exactly-once validator contract. It does
        /// not perform any product validation or mutation comparison.
        /// </summary>
        internal delegate bool Validator(out string error);

        internal static bool TryInvokeValidatorOnce(
            bool preflightPassed,
            Validator validator,
            out int invocationCount,
            out string error)
        {
            invocationCount = 0;
            error = null;
            if (!preflightPassed)
                return Fail("B1 preflight did not pass; existing Validate was not invoked.", out error);
            if (validator == null)
                return Fail("B1 validator delegate is missing.", out error);
            invocationCount = 1;
            try
            {
                return validator(out error);
            }
            catch (Exception exception)
            {
                error = "B1 validator threw: " + exception.Message;
                return false;
            }
        }

        /// <summary>
        /// Test-only access to the compact summarizer. It still calls the one
        /// existing D-R4A mutation policy and never exposes full captures.
        /// </summary>
        internal static PortableRuntimeV2StageDR5BB1CompactComparison SummarizeForTests(
            PortableRuntimeV2StageDR4AStockFingerprintCapture before,
            PortableRuntimeV2StageDR4AStockFingerprintCapture after)
        {
            return SummarizeMutationGuard(before, after);
        }

        private static bool TryCapturePreflight(
            PortableRuntimeV2StageDR5BB1CompactResult result,
            out PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot,
            out PortableRuntimeV2ExteriorVisualContentToken token,
            out string error)
        {
            snapshot = null;
            token = default(PortableRuntimeV2ExteriorVisualContentToken);
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R5B/B1 compact qualification is callable only while Play Mode is running.", out error);
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;

            snapshot = PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            CopyTargetSummary(result, snapshot);
            if (!IsValidPreflightTarget(snapshot, out error))
                return false;
            if (!IsZeroOwnership(snapshot))
            {
                error = "D-R5B/B1 requires zero pre-Validate V2 ownership/resources.";
                return false;
            }
            result.PreValidateV2OwnershipZero = true;

            PortableRuntimeV2GenerationToken generation = PortableRuntimeV2Generation.CaptureToken();
            token = PortableRuntimeV2ExteriorVisualContentAuthority.Capture(generation);
            if (!token.IsValid ||
                token.GenerationToken.WorldGenerationId.Value != snapshot.WorldGenerationId ||
                token.GenerationToken.VisibilityRevision.Value != snapshot.VisibilityRevision ||
                token.ContentRevision.Value != snapshot.ExteriorVisualContentRevision ||
                token.EffectiveSeason != snapshot.EffectiveSeason)
                return Fail("D-R5B/B1 D-R3C target token does not match the current shared content token.", out error);
            return true;
        }

        private static bool TryCapturePostState(
            PortableRuntimeV2StageDR3CLiveShadowSnapshot before,
            PortableRuntimeV2ExteriorVisualContentToken beforeToken,
            out PortableRuntimeV2StageDR3CLiveShadowSnapshot after,
            out string error)
        {
            after = null;
            error = null;
            if (!PortableRuntimeV2StageDR3CLiveShadowHarness.TryCaptureCurrent(out error))
                return false;
            after = PortableRuntimeV2StageDR3CLiveShadowHarness.LastSnapshot;
            if (!IsValidPreflightTarget(after, out error))
                return false;
            if (after.WorldGenerationId != before.WorldGenerationId ||
                after.VisibilityRevision != before.VisibilityRevision ||
                after.ExteriorVisualContentRevision != before.ExteriorVisualContentRevision ||
                after.EffectiveSeason != before.EffectiveSeason)
                return Fail("D-R5B/B1 target generation, visibility, content epoch, or season changed during Validate.", out error);

            PortableRuntimeV2ExteriorVisualContentToken afterToken =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(
                    PortableRuntimeV2Generation.CaptureToken());
            if (!afterToken.IsValid || !afterToken.HasSameWorldAndContentEpoch(beforeToken) ||
                afterToken.EffectiveSeason != beforeToken.EffectiveSeason)
                return Fail("D-R5B/B1 shared content token changed during Validate.", out error);
            return true;
        }

        private static bool IsValidPreflightTarget(
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot,
            out string error)
        {
            error = null;
            if (snapshot == null || !snapshot.HasTarget || !snapshot.Outside || snapshot.AssetInjection ||
                snapshot.MapId != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId ||
                !string.Equals(snapshot.RegionName, "Daggerfall", StringComparison.Ordinal) ||
                !string.Equals(snapshot.LocationName, "Daggerfall", StringComparison.Ordinal) ||
                snapshot.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Unknown ||
                snapshot.WorldGenerationId == 0 || snapshot.VisibilityRevision == 0 ||
                snapshot.ExteriorVisualContentRevision == 0)
                return Fail("D-R5B/B1 requires the natural Daggerfall/Daggerfall target with AssetInjection=false and valid epochs.", out error);
            if (snapshot.CanonicalRmbCount != ExpectedCanonicalRmbCount ||
                snapshot.FullRmbCount != ExpectedFullRmbCount ||
                snapshot.PartialRmbCount != ExpectedPartialRmbCount ||
                snapshot.FullCandidateUnits != ExpectedFullCandidateUnits ||
                snapshot.FullCandidateTriangles != ExpectedFullCandidateTriangles ||
                snapshot.FullBindingCount != ExpectedFullBindingCount ||
                snapshot.FullMappedCount != ExpectedFullRmbCount ||
                snapshot.AmbiguousFullCount != 0 || snapshot.MissingFullCount != 0 ||
                snapshot.MirroredFullCount != 0 || snapshot.HasPlacementFailure)
                return Fail("D-R5B/B1 D-R3C target counts or placement invariants are not the qualified Full30 boundary.", out error);
            return true;
        }

        private static void CopyTargetSummary(
            PortableRuntimeV2StageDR5BB1CompactResult result,
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot)
        {
            if (result == null || snapshot == null)
                return;
            result.HasTarget = snapshot.HasTarget;
            result.MapId = snapshot.MapId;
            result.FullRmbCount = snapshot.FullRmbCount;
            result.PartialRmbCount = snapshot.PartialRmbCount;
            result.WorldGenerationId = snapshot.WorldGenerationId;
            result.VisibilityRevision = snapshot.VisibilityRevision;
            result.ExteriorVisualContentRevision = snapshot.ExteriorVisualContentRevision;
            result.EffectiveSeason = snapshot.EffectiveSeason;
        }

        private static bool IsZeroOwnership(PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot)
        {
            if (snapshot == null)
                return false;
            return snapshot.ManagerState == PortableRuntimeV2ExteriorShadowReadiness.Unloaded &&
                snapshot.VisualAuthority == PortableRuntimeV2ExteriorVisualAuthority.Legacy &&
                snapshot.QueuedDemandCount == 0 &&
                snapshot.ActiveLeaseCount == 0 &&
                snapshot.StaleCount == 0 &&
                snapshot.MeshCount == 0 &&
                snapshot.AtlasTextureCount == 0 &&
                snapshot.NativeTextureCount == 0 &&
                snapshot.H1BindingCount == 0 &&
                snapshot.SharedResourceCount == 0 &&
                snapshot.SharedLeaseCount == 0 &&
                snapshot.ZeroReferenceResidentCount == 0 &&
                snapshot.AtlasLogicalBytes == 0 &&
                snapshot.NativeLogicalBytes == 0 &&
                snapshot.TextureLogicalBytes == 0 &&
                snapshot.MeshVertexBytes == 0 &&
                snapshot.MeshIndexBytes == 0 &&
                snapshot.MetadataBytes == 0 &&
                snapshot.StagingBytes == 0 &&
                snapshot.TotalV2AccountedBytes == 0 &&
                snapshot.CleanupComplete;
        }

        private static bool TryCaptureCurrentFingerprint(
            out LiveFingerprintCapture result,
            out string error)
        {
            result = null;
            error = null;
            DaggerfallLocation location;
            if (!TryFindCanonicalLocation(out location, out error))
                return false;

            DaggerfallRMBBlock[] blocks = location.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            if (blocks == null || blocks.Length != ExpectedCanonicalRmbCount)
                return Fail("D-R5B/B1 fingerprint scope requires exactly 64 canonical RMB blocks.", out error);

            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> records =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>(ExpectedFingerprintRecordCount);
            HashSet<string> blockIdentities = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, CompactVisualProvenance> recordProvenance =
                new Dictionary<string, CompactVisualProvenance>(StringComparer.Ordinal);
            Dictionary<string, CompactVisualProvenance> legacyRecordProvenance =
                new Dictionary<string, CompactVisualProvenance>(StringComparer.Ordinal);
            PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic firstDuplicate = null;
            List<string> combinedModelSignatures = new List<string>();
            List<string> colliderSignatures = new List<string>();
            List<string> doorSignatures = new List<string>();
            List<string> buildingSignatures = new List<string>();
            int rendererCount = 0;
            int meshFilterCount = 0;
            int recordColliderCount = 0;

            for (int blockIndex = 0; blockIndex < blocks.Length; blockIndex++)
            {
                DaggerfallRMBBlock block = blocks[blockIndex];
                Matrix4x4 localToLocation = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix;
                Vector3 position = localToLocation.GetColumn(3);
                int layoutX = Mathf.RoundToInt(position.x / RMBLayout.RMBSide);
                int layoutY = Mathf.RoundToInt(position.z / RMBLayout.RMBSide);
                string blockName = ParseBlockName(block.gameObject.name);
                string blockIdentity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    layoutX,
                    layoutY,
                    blockName);
                if (!blockIdentities.Add(blockIdentity))
                    return Fail("D-R5B/B1 fingerprint scope contains a duplicate canonical RMB identity.", out error);

                Transform[] descendants = block.GetComponentsInChildren<Transform>(true);
                for (int descendantIndex = 0; descendantIndex < descendants.Length; descendantIndex++)
                {
                    Transform descendant = descendants[descendantIndex];
                    if (descendant == null)
                        continue;
                    GameObject gameObject = descendant.gameObject;
                    Renderer renderer = gameObject.GetComponent<Renderer>();
                    MeshFilter meshFilter = gameObject.GetComponent<MeshFilter>();
                    Collider collider = gameObject.GetComponent<Collider>();
                    if (string.Equals(gameObject.name, "CombinedModels", StringComparison.Ordinal) && renderer != null)
                    {
                        combinedModelSignatures.Add(
                            RelativePath(location.transform, descendant) + ":" +
                            renderer.GetInstanceID().ToString(CultureInfo.InvariantCulture) + ":" +
                            renderer.enabled.ToString());
                    }
                    if (collider != null)
                        colliderSignatures.Add(BuildColliderSignature(location.transform, descendant, collider));
                    DaggerfallStaticDoors doors = gameObject.GetComponent<DaggerfallStaticDoors>();
                    if (doors != null)
                        doorSignatures.Add(
                            RelativePath(location.transform, descendant) + ":" +
                            doors.GetInstanceID().ToString(CultureInfo.InvariantCulture));
                    DaggerfallStaticBuildings buildings = gameObject.GetComponent<DaggerfallStaticBuildings>();
                    if (buildings != null)
                        buildingSignatures.Add(
                            RelativePath(location.transform, descendant) + ":" +
                            buildings.GetInstanceID().ToString(CultureInfo.InvariantCulture));

                    if (renderer == null || meshFilter == null)
                        continue;
                    rendererCount++;
                    meshFilterCount++;
                    if (collider != null)
                        recordColliderCount++;
                    string canonicalRelativePath = CanonicalRelativePath(block.transform, descendant);
                    string stableIdentity = blockIdentity + "/" + canonicalRelativePath;
                    string legacyStableIdentity = blockIdentity + "/visual/" +
                        RelativePath(block.transform, descendant);
                    CompactVisualProvenance provenance = BuildVisualProvenance(
                        blockIdentity,
                        blockIndex,
                        descendantIndex,
                        descendant,
                        canonicalRelativePath,
                        renderer,
                        meshFilter,
                        collider);
                    CompactVisualProvenance legacyFirst;
                    if (legacyRecordProvenance.TryGetValue(legacyStableIdentity, out legacyFirst))
                    {
                        if (firstDuplicate == null)
                            firstDuplicate = BuildDuplicateDiagnostic(
                                legacyStableIdentity,
                                legacyFirst,
                                provenance);
                    }
                    else
                    {
                        legacyRecordProvenance.Add(legacyStableIdentity, provenance);
                    }

                    CompactVisualProvenance canonicalFirst;
                    if (recordProvenance.TryGetValue(stableIdentity, out canonicalFirst))
                    {
                        PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic canonicalDuplicate =
                            BuildDuplicateDiagnostic(stableIdentity, canonicalFirst, provenance);
                        result = new LiveFingerprintCapture
                        {
                            FirstDuplicate = canonicalDuplicate,
                        };
                        return Fail(
                            "D-R5B/B1 fingerprint scope contains a duplicate visual stable identity: " +
                            canonicalDuplicate.FormatSummary(),
                            out error);
                    }
                    recordProvenance.Add(stableIdentity, provenance);
                    string semanticMarkers = gameObject.GetComponent<DaggerfallBillboard>() == null
                        ? string.Empty
                        : "DaggerfallBillboard";
                    records.Add(PortableRuntimeV2StageDR4AStockFingerprint.Capture(
                        stableIdentity,
                        gameObject,
                        semanticMarkers));
                }
            }

            combinedModelSignatures.Sort(StringComparer.Ordinal);
            colliderSignatures.Sort(StringComparer.Ordinal);
            doorSignatures.Sort(StringComparer.Ordinal);
            buildingSignatures.Sort(StringComparer.Ordinal);
            StockInvariant stock = new StockInvariant
            {
                CanonicalBlockCount = blocks.Length,
                CombinedModelCount = combinedModelSignatures.Count,
                CombinedModelEnabledCount = CountEnabledCombinedModels(combinedModelSignatures),
                ColliderCount = colliderSignatures.Count,
                DoorCount = doorSignatures.Count,
                BuildingCount = buildingSignatures.Count,
                SignatureDigest = BuildInvariantDigest(
                    combinedModelSignatures,
                    colliderSignatures,
                    doorSignatures,
                    buildingSignatures),
            };
            stock.HasCanonicalCombinedModels = stock.CombinedModelCount == ExpectedCanonicalRmbCount &&
                stock.CombinedModelEnabledCount == ExpectedCanonicalRmbCount;
            PortableRuntimeV2StageDR4AStockFingerprintCapture fingerprint =
                PortableRuntimeV2StageDR4AStockFingerprint.CaptureSnapshot(records);
            result = new LiveFingerprintCapture
            {
                Fingerprint = fingerprint,
                Stock = stock,
                RendererCount = rendererCount,
                MeshFilterCount = meshFilterCount,
                ColliderCount = recordColliderCount,
                FirstDuplicate = firstDuplicate,
            };
            return true;
        }

        private static void CopyFirstDuplicate(
            PortableRuntimeV2StageDR5BB1CompactResult result,
            LiveFingerprintCapture capture)
        {
            if (result != null && result.FirstDuplicate == null && capture != null)
                result.FirstDuplicate = capture.FirstDuplicate;
        }

        private static CompactVisualProvenance BuildVisualProvenance(
            string blockIdentity,
            int blockIndex,
            int descendantIndex,
            Transform descendant,
            string canonicalRelativePath,
            Renderer renderer,
            MeshFilter meshFilter,
            Collider collider)
        {
            string enumerationCollection =
                "DaggerfallLocation.GetComponentsInChildren<DaggerfallRMBBlock>(true)[" +
                blockIndex.ToString(CultureInfo.InvariantCulture) +
                "].GetComponentsInChildren<Transform>(true)";
            return new CompactVisualProvenance
            {
                GameObject = descendant == null ? null : descendant.gameObject,
                CanonicalPath = blockIdentity + "/" + canonicalRelativePath,
                RendererKind = renderer == null ? "<none>" : renderer.GetType().FullName,
                ComponentKind = BuildComponentKind(renderer, meshFilter, collider),
                EnumerationPath = enumerationCollection + "[" +
                    descendantIndex.ToString(CultureInfo.InvariantCulture) + "]",
                RmbLayoutIdentity = blockIdentity,
                SourceCollectionPath = enumerationCollection,
            };
        }

        private static string BuildComponentKind(
            Renderer renderer,
            MeshFilter meshFilter,
            Collider collider)
        {
            return "Renderer=" + (renderer == null ? "<none>" : renderer.GetType().FullName) +
                ";MeshFilter=" + (meshFilter == null ? "<none>" : meshFilter.GetType().FullName) +
                ";Collider=" + (collider == null ? "<none>" : collider.GetType().FullName);
        }

        private static PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic BuildDuplicateDiagnostic(
            string stableIdentity,
            CompactVisualProvenance first,
            CompactVisualProvenance second)
        {
            return new PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic
            {
                StableIdentity = Truncate(stableIdentity),
                FirstCanonicalPath = Truncate(first == null ? string.Empty : first.CanonicalPath),
                SecondCanonicalPath = Truncate(second == null ? string.Empty : second.CanonicalPath),
                FirstRendererKind = Truncate(first == null ? string.Empty : first.RendererKind),
                SecondRendererKind = Truncate(second == null ? string.Empty : second.RendererKind),
                FirstComponentKind = Truncate(first == null ? string.Empty : first.ComponentKind),
                SecondComponentKind = Truncate(second == null ? string.Empty : second.ComponentKind),
                ReferenceEqualsObjects = first != null && second != null &&
                    object.ReferenceEquals(first.GameObject, second.GameObject),
                UnityObjectEquals = first != null && second != null &&
                    first.GameObject == second.GameObject,
                FirstObjectInstanceId = first == null || first.GameObject == null
                    ? 0
                    : first.GameObject.GetInstanceID(),
                SecondObjectInstanceId = second == null || second.GameObject == null
                    ? 0
                    : second.GameObject.GetInstanceID(),
                FirstEnumerationPath = Truncate(first == null ? string.Empty : first.EnumerationPath),
                SecondEnumerationPath = Truncate(second == null ? string.Empty : second.EnumerationPath),
                SameEnumerationPath = first != null && second != null &&
                    string.Equals(first.EnumerationPath, second.EnumerationPath, StringComparison.Ordinal),
                FirstRmbLayoutIdentity = Truncate(first == null ? string.Empty : first.RmbLayoutIdentity),
                SecondRmbLayoutIdentity = Truncate(second == null ? string.Empty : second.RmbLayoutIdentity),
                FirstSourceCollectionPath = Truncate(first == null ? string.Empty : first.SourceCollectionPath),
                SecondSourceCollectionPath = Truncate(second == null ? string.Empty : second.SourceCollectionPath),
            };
        }

        private static int CountEnabledCombinedModels(IList<string> signatures)
        {
            int count = 0;
            for (int i = 0; i < signatures.Count; i++)
            {
                string signature = signatures[i];
                int separator = signature.LastIndexOf(':');
                if (separator >= 0 && string.Equals(
                    signature.Substring(separator + 1),
                    Boolean.TrueString,
                    StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        private static string BuildColliderSignature(
            Transform locationRoot,
            Transform transform,
            Collider collider)
        {
            PhysicMaterial sharedMaterial = collider.sharedMaterial;
            MeshCollider meshCollider = collider as MeshCollider;
            int sharedMeshId = meshCollider == null || meshCollider.sharedMesh == null
                ? 0
                : meshCollider.sharedMesh.GetInstanceID();
            return RelativePath(locationRoot, transform) + ":" +
                collider.GetType().FullName + ":" +
                collider.GetInstanceID().ToString(CultureInfo.InvariantCulture) + ":" +
                collider.enabled.ToString() + ":" +
                collider.isTrigger.ToString() + ":" +
                (sharedMaterial == null ? 0 : sharedMaterial.GetInstanceID()).ToString(CultureInfo.InvariantCulture) + ":" +
                sharedMeshId.ToString(CultureInfo.InvariantCulture);
        }

        private static string BuildInvariantDigest(
            IList<string> combinedModels,
            IList<string> colliders,
            IList<string> doors,
            IList<string> buildings)
        {
            StringBuilder builder = new StringBuilder();
            AppendLines(builder, "combined", combinedModels);
            AppendLines(builder, "collider", colliders);
            AppendLines(builder, "door", doors);
            AppendLines(builder, "building", buildings);
            byte[] payload = Encoding.UTF8.GetBytes(builder.ToString());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(payload);
                StringBuilder hex = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++)
                    hex.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static void AppendLines(
            StringBuilder builder,
            string prefix,
            IList<string> values)
        {
            builder.Append(prefix);
            builder.Append(':');
            builder.Append(values.Count.ToString(CultureInfo.InvariantCulture));
            builder.Append('\n');
            for (int i = 0; i < values.Count; i++)
            {
                builder.Append(values[i]);
                builder.Append('\n');
            }
        }

        private static bool ValidateFingerprintShape(
            LiveFingerprintCapture capture,
            out string error)
        {
            error = null;
            if (capture == null || capture.Fingerprint == null || capture.Stock == null)
                return Fail("D-R5B/B1 fingerprint capture returned no complete snapshot.", out error);
            if (capture.Fingerprint.RecordCount != ExpectedFingerprintRecordCount ||
                capture.RendererCount != ExpectedFingerprintRendererCount ||
                capture.MeshFilterCount != ExpectedFingerprintMeshFilterCount ||
                capture.ColliderCount != ExpectedFingerprintColliderCount)
                return Fail("D-R5B/B1 fingerprint scope is not the qualified 115/115/76 stock boundary.", out error);
            return true;
        }

        private static PortableRuntimeV2StageDR5BB1CompactFingerprintSummary SummarizeCapture(
            LiveFingerprintCapture capture)
        {
            if (capture == null || capture.Fingerprint == null)
                return null;
            return new PortableRuntimeV2StageDR5BB1CompactFingerprintSummary
            {
                Digest = capture.Fingerprint.Digest,
                RecordCount = capture.Fingerprint.RecordCount,
                RendererCount = capture.RendererCount,
                MeshFilterCount = capture.MeshFilterCount,
                ColliderCount = capture.ColliderCount,
            };
        }

        private static PortableRuntimeV2StageDR5BB1CompactComparison CompareAndSummarize(
            LiveFingerprintCapture before,
            LiveFingerprintCapture after)
        {
            return SummarizeMutationGuard(before.Fingerprint, after.Fingerprint);
        }

        private static PortableRuntimeV2StageDR5BB1CompactComparison SummarizeMutationGuard(
            PortableRuntimeV2StageDR4AStockFingerprintCapture before,
            PortableRuntimeV2StageDR4AStockFingerprintCapture after)
        {
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult guard =
                PortableRuntimeV2StageDR4AStockFingerprint.CompareMutationGuard(before, after);
            PortableRuntimeV2StageDR5BB1CompactComparison result = new PortableRuntimeV2StageDR5BB1CompactComparison
            {
                BeforeDigest = guard.RawDifference.BeforeDigest,
                AfterDigest = guard.RawDifference.AfterDigest,
                BeforeRecordCount = before.RecordCount,
                AfterRecordCount = after.RecordCount,
                RawDifferenceCount = guard.RawDifference.DifferenceCount,
                ForbiddenDifferenceCount = guard.ForbiddenDifferenceCount,
                IgnoredLegitimateDynamicDifferenceCount = guard.IgnoredLegitimateDynamicDifferenceCount,
                ForbiddenChangedRecordCount = guard.ForbiddenChangedRecords.Count,
                ForbiddenAddedRecordCount = guard.ForbiddenAddedRecordCount,
                ForbiddenRemovedRecordCount = guard.ForbiddenRemovedRecordCount,
                IgnoredBillboardRecordCount = guard.IgnoredLegitimateDynamicRecordCount,
            };
            AppendBoundedDiagnostics(result, guard);
            return result;
        }

        private static void AppendBoundedDiagnostics(
            PortableRuntimeV2StageDR5BB1CompactComparison result,
            PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult guard)
        {
            for (int i = 0; i < guard.ForbiddenChangedRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintRecordDifference record =
                    guard.ForbiddenChangedRecords[i];
                for (int j = 0; j < record.Fields.Count; j++)
                {
                    PortableRuntimeV2StageDR4AStockFingerprintFieldDifference field = record.Fields[j];
                    AddDiagnostic(result, record.StableIdentity, field.FieldName, field.Before, field.After);
                }
            }
            for (int i = 0; i < guard.ForbiddenAddedRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord record = guard.ForbiddenAddedRecords[i];
                AddDiagnostic(result, record.StableIdentity, "<record-added>", "<absent>", "<present>");
            }
            for (int i = 0; i < guard.ForbiddenRemovedRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord record = guard.ForbiddenRemovedRecords[i];
                AddDiagnostic(result, record.StableIdentity, "<record-removed>", "<present>", "<absent>");
            }
        }

        private static void AddDiagnostic(
            PortableRuntimeV2StageDR5BB1CompactComparison result,
            string stableIdentity,
            string fieldName,
            string before,
            string after)
        {
            if (result.FirstForbiddenDiagnostics.Count >= ExpectedFirstDiagnosticCount)
                return;
            result.FirstForbiddenDiagnostics.Add(new PortableRuntimeV2StageDR5BB1CompactDiagnostic
            {
                StableIdentity = Truncate(stableIdentity),
                FieldName = Truncate(fieldName),
                Before = Truncate(before),
                After = Truncate(after),
            });
        }

        private static string Truncate(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= MaximumDiagnosticValueLength)
                return value ?? string.Empty;
            return value.Substring(0, MaximumDiagnosticValueLength) + "...";
        }

        private static bool StockInvariantMatches(StockInvariant before, StockInvariant after)
        {
            return before != null && after != null &&
                before.CanonicalBlockCount == after.CanonicalBlockCount &&
                before.CombinedModelCount == after.CombinedModelCount &&
                before.CombinedModelEnabledCount == after.CombinedModelEnabledCount &&
                before.ColliderCount == after.ColliderCount &&
                before.DoorCount == after.DoorCount &&
                before.BuildingCount == after.BuildingCount &&
                string.Equals(before.SignatureDigest, after.SignatureDigest, StringComparison.Ordinal);
        }

        private static bool TryFindCanonicalLocation(
            out DaggerfallLocation location,
            out string error)
        {
            location = null;
            error = null;
            DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>(true);
            for (int i = 0; i < locations.Length; i++)
            {
                DaggerfallLocation candidate = locations[i];
                if (candidate == null || candidate.Summary.MapID != PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId)
                    continue;
                if (location != null)
                    return Fail("D-R5B/B1 fingerprint scope found more than one canonical loaded Daggerfall location.", out error);
                location = candidate;
            }
            if (location == null)
                return Fail("D-R5B/B1 fingerprint scope could not find the naturally loaded canonical Daggerfall location.", out error);
            return true;
        }

        private static string ParseBlockName(string gameObjectName)
        {
            const string prefix = "DaggerfallBlock [";
            if (!string.IsNullOrEmpty(gameObjectName) && gameObjectName.StartsWith(prefix, StringComparison.Ordinal) &&
                gameObjectName.EndsWith("]", StringComparison.Ordinal))
                return gameObjectName.Substring(prefix.Length, gameObjectName.Length - prefix.Length - 1);
            return gameObjectName ?? string.Empty;
        }

        private static string RelativePath(Transform root, Transform child)
        {
            List<string> parts = new List<string>();
            Transform current = child;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            if (current != root)
                return "<outside>";
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        private static string CanonicalRelativePath(Transform root, Transform child)
        {
            List<string> parts = new List<string>();
            Transform current = child;
            while (current != null && current != root)
            {
                parts.Add(current.name + "[" +
                    current.GetSiblingIndex().ToString(CultureInfo.InvariantCulture) + "]");
                current = current.parent;
            }
            if (current != root)
                return "<outside>";
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        internal static string BuildCanonicalRelativePathForTests(Transform root, Transform child)
        {
            return CanonicalRelativePath(root, child);
        }

        internal static string BuildCanonicalVisualIdentityForTests(
            string rmbIdentity,
            string canonicalRelativePath)
        {
            return (rmbIdentity ?? string.Empty) + "/" + (canonicalRelativePath ?? string.Empty);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static bool Fail(
            PortableRuntimeV2StageDR5BB1CompactResult result,
            string message,
            out string error)
        {
            error = message ?? "D-R5B/B1 compact qualification failed closed.";
            if (result != null)
            {
                result.Passed = false;
                result.Decision = "D";
                result.Failure = error;
                lastResult = result;
            }
            return false;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode && state != PlayModeStateChange.EnteredEditMode)
                return;
            // The result is session-scoped diagnostic data only. Do not call
            // any D-R5A cleanup or product command at a lifecycle boundary.
        }

        private sealed class LiveFingerprintCapture
        {
            public PortableRuntimeV2StageDR4AStockFingerprintCapture Fingerprint;
            public StockInvariant Stock;
            public int RendererCount;
            public int MeshFilterCount;
            public int ColliderCount;
            public PortableRuntimeV2StageDR5BB1CompactDuplicateDiagnostic FirstDuplicate;
        }

        private sealed class CompactVisualProvenance
        {
            public GameObject GameObject;
            public string CanonicalPath;
            public string RendererKind;
            public string ComponentKind;
            public string EnumerationPath;
            public string RmbLayoutIdentity;
            public string SourceCollectionPath;
        }

        private sealed class StockInvariant
        {
            public int CanonicalBlockCount;
            public int CombinedModelCount;
            public int CombinedModelEnabledCount;
            public int ColliderCount;
            public int DoorCount;
            public int BuildingCount;
            public bool HasCanonicalCombinedModels;
            public string SignatureDigest;
        }
    }
}
#endif
