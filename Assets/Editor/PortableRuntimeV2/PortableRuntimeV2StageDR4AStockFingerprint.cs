#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Collections.ObjectModel;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Source-authoritative classification used only by the stopped mutation
    /// guard. Unknown is deliberately fail-closed and remains protected.
    /// </summary>
    public enum PortableRuntimeV2StageDR4AStockFingerprintRecordKind
    {
        Unknown = 0,
        DaggerfallBillboard = 1,
    }

    /// <summary>
    /// Read-only stock-scene observation used by D-R4A qualification. The
    /// stable identity is supplied by the authoritative RMB/layout mapping;
    /// runtime object enumeration order is deliberately not part of it.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintRecord
    {
        public string StableIdentity;
        public string RendererState;
        public string MeshIdentity;
        public string MaterialBindingIdentity;
        public string ColliderState;
        public string TransformSignature;
        public string SemanticMarkers;
        // Policy metadata only; intentionally excluded from the raw digest.
        public PortableRuntimeV2StageDR4AStockFingerprintRecordKind RecordKind;

        public PortableRuntimeV2StageDR4AStockFingerprintRecord Clone()
        {
            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = StableIdentity,
                RendererState = RendererState,
                MeshIdentity = MeshIdentity,
                MaterialBindingIdentity = MaterialBindingIdentity,
                ColliderState = ColliderState,
                TransformSignature = TransformSignature,
                SemanticMarkers = SemanticMarkers,
                RecordKind = RecordKind,
            };
        }
    }

    /// <summary>
    /// Immutable, Unity-object-free view of one canonical stock fingerprint
    /// record. This is used only by stopped Editor/test diagnostics.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord : IEquatable<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>
    {
        private readonly string stableIdentity;
        private readonly string rendererState;
        private readonly string meshIdentity;
        private readonly string materialBindingIdentity;
        private readonly string colliderState;
        private readonly string transformSignature;
        private readonly string semanticMarkers;
        private readonly PortableRuntimeV2StageDR4AStockFingerprintRecordKind recordKind;

        public string StableIdentity { get { return stableIdentity; } }
        public string RendererState { get { return rendererState; } }
        public string MeshIdentity { get { return meshIdentity; } }
        public string MaterialBindingIdentity { get { return materialBindingIdentity; } }
        public string ColliderState { get { return colliderState; } }
        public string TransformSignature { get { return transformSignature; } }
        public string SemanticMarkers { get { return semanticMarkers; } }
        public PortableRuntimeV2StageDR4AStockFingerprintRecordKind RecordKind { get { return recordKind; } }

        public PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord(
            string stableIdentity,
            string rendererState,
            string meshIdentity,
            string materialBindingIdentity,
            string colliderState,
            string transformSignature,
            string semanticMarkers)
            : this(
                stableIdentity,
                rendererState,
                meshIdentity,
                materialBindingIdentity,
                colliderState,
                transformSignature,
                semanticMarkers,
                PortableRuntimeV2StageDR4AStockFingerprintRecordKind.Unknown)
        {
        }

        public PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord(
            string stableIdentity,
            string rendererState,
            string meshIdentity,
            string materialBindingIdentity,
            string colliderState,
            string transformSignature,
            string semanticMarkers,
            PortableRuntimeV2StageDR4AStockFingerprintRecordKind recordKind)
        {
            if (string.IsNullOrEmpty(stableIdentity))
                throw new ArgumentException("Fingerprint records require a stable identity.", "stableIdentity");
            if (!Enum.IsDefined(typeof(PortableRuntimeV2StageDR4AStockFingerprintRecordKind), recordKind))
                throw new ArgumentException("Fingerprint records require a known record kind.", "recordKind");
            this.stableIdentity = stableIdentity;
            this.rendererState = rendererState ?? string.Empty;
            this.meshIdentity = meshIdentity ?? string.Empty;
            this.materialBindingIdentity = materialBindingIdentity ?? string.Empty;
            this.colliderState = colliderState ?? string.Empty;
            this.transformSignature = transformSignature ?? string.Empty;
            this.semanticMarkers = semanticMarkers ?? string.Empty;
            this.recordKind = recordKind;
        }

        internal PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord(
            PortableRuntimeV2StageDR4AStockFingerprintRecord record)
            : this(
                record.StableIdentity,
                record.RendererState,
                record.MeshIdentity,
                record.MaterialBindingIdentity,
                record.ColliderState,
                record.TransformSignature,
                record.SemanticMarkers,
                record.RecordKind)
        {
        }

        public bool Equals(PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord other)
        {
            return other != null &&
                string.Equals(StableIdentity, other.StableIdentity, StringComparison.Ordinal) &&
                string.Equals(RendererState, other.RendererState, StringComparison.Ordinal) &&
                string.Equals(MeshIdentity, other.MeshIdentity, StringComparison.Ordinal) &&
                string.Equals(MaterialBindingIdentity, other.MaterialBindingIdentity, StringComparison.Ordinal) &&
                string.Equals(ColliderState, other.ColliderState, StringComparison.Ordinal) &&
                string.Equals(TransformSignature, other.TransformSignature, StringComparison.Ordinal) &&
                string.Equals(SemanticMarkers, other.SemanticMarkers, StringComparison.Ordinal) &&
                RecordKind == other.RecordKind;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + StableIdentity.GetHashCode();
                hash = hash * 31 + RendererState.GetHashCode();
                hash = hash * 31 + MeshIdentity.GetHashCode();
                hash = hash * 31 + MaterialBindingIdentity.GetHashCode();
                hash = hash * 31 + ColliderState.GetHashCode();
                hash = hash * 31 + TransformSignature.GetHashCode();
                hash = hash * 31 + SemanticMarkers.GetHashCode();
                hash = hash * 31 + (int)RecordKind;
                return hash;
            }
        }
    }

    /// <summary>
    /// One canonical, sorted fingerprint capture. The digest and the
    /// immutable diagnostic records are made from the same validated record
    /// list; no live Unity object is retained.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintCapture
    {
        private readonly string digest;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> records;

        public string Digest { get { return digest; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> Records { get { return records; } }
        public int RecordCount { get { return records.Count; } }

        internal PortableRuntimeV2StageDR4AStockFingerprintCapture(
            string digest,
            IList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> records)
        {
            this.digest = digest;
            this.records = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(records);
        }
    }

    /// <summary>
    /// One changed serialized field between two diagnostic records.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintFieldDifference
    {
        public string FieldName { get; private set; }
        public string Before { get; private set; }
        public string After { get; private set; }

        internal PortableRuntimeV2StageDR4AStockFingerprintFieldDifference(
            string fieldName,
            string before,
            string after)
        {
            FieldName = fieldName;
            Before = before;
            After = after;
        }
    }

    /// <summary>
    /// All changed serialized fields for one stable record.
    /// StableIdentity is the join key and is intentionally not reported as a
    /// mutated field.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintRecordDifference
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> fields;

        public string StableIdentity { get; private set; }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> Fields { get { return fields; } }
        public int FieldDifferenceCount { get { return fields.Count; } }

        internal PortableRuntimeV2StageDR4AStockFingerprintRecordDifference(
            string stableIdentity,
            IList<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> fields)
        {
            StableIdentity = stableIdentity;
            this.fields = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference>(fields);
        }
    }

    /// <summary>
    /// Deterministic field-level difference between two canonical captures.
    /// DifferenceCount is the complete atomic count: changed serialized
    /// fields plus added records plus removed records.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> changedRecords;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> addedRecords;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> removedRecords;

        public string BeforeDigest { get; private set; }
        public string AfterDigest { get; private set; }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> ChangedRecords { get { return changedRecords; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> AddedRecords { get { return addedRecords; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> RemovedRecords { get { return removedRecords; } }
        public int ChangedFieldCount { get; private set; }
        public int AddedRecordCount { get { return addedRecords.Count; } }
        public int RemovedRecordCount { get { return removedRecords.Count; } }
        public int RecordDifferenceCount { get { return changedRecords.Count + addedRecords.Count + removedRecords.Count; } }
        public int DifferenceCount { get; private set; }
        public bool IsEqual { get { return DifferenceCount == 0; } }

        internal PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference(
            string beforeDigest,
            string afterDigest,
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> changedRecords,
            IList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> addedRecords,
            IList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> removedRecords)
        {
            BeforeDigest = beforeDigest;
            AfterDigest = afterDigest;
            this.changedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>(changedRecords);
            this.addedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(addedRecords);
            this.removedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(removedRecords);
            for (int i = 0; i < changedRecords.Count; i++)
                ChangedFieldCount += changedRecords[i].FieldDifferenceCount;
            DifferenceCount = ChangedFieldCount + this.addedRecords.Count + this.removedRecords.Count;
        }
    }

    /// <summary>
    /// Separate fail-closed policy result for live mutation qualification.
    /// RawDifference always retains every raw field difference; this result
    /// only partitions those differences into forbidden and one explicitly
    /// source-authorized dynamic category.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> forbiddenChangedRecords;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> ignoredLegitimateDynamicChangedRecords;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> forbiddenAddedRecords;
        private readonly ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> forbiddenRemovedRecords;

        public PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference RawDifference { get; private set; }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> ForbiddenChangedRecords { get { return forbiddenChangedRecords; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> IgnoredLegitimateDynamicChangedRecords { get { return ignoredLegitimateDynamicChangedRecords; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> ForbiddenAddedRecords { get { return forbiddenAddedRecords; } }
        public IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> ForbiddenRemovedRecords { get { return forbiddenRemovedRecords; } }
        public int ForbiddenChangedFieldCount { get; private set; }
        public int ForbiddenAddedRecordCount { get { return forbiddenAddedRecords.Count; } }
        public int ForbiddenRemovedRecordCount { get { return forbiddenRemovedRecords.Count; } }
        public int ForbiddenDifferenceCount { get; private set; }
        public int IgnoredLegitimateDynamicDifferenceCount { get; private set; }
        public int IgnoredLegitimateDynamicRecordCount { get { return ignoredLegitimateDynamicChangedRecords.Count; } }
        public bool IsPass { get { return ForbiddenDifferenceCount == 0; } }

        internal PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult(
            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference rawDifference,
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> forbiddenChangedRecords,
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> ignoredLegitimateDynamicChangedRecords,
            IList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> forbiddenAddedRecords,
            IList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> forbiddenRemovedRecords)
        {
            RawDifference = rawDifference;
            this.forbiddenChangedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>(forbiddenChangedRecords);
            this.ignoredLegitimateDynamicChangedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>(ignoredLegitimateDynamicChangedRecords);
            this.forbiddenAddedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(forbiddenAddedRecords);
            this.forbiddenRemovedRecords = new ReadOnlyCollection<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(forbiddenRemovedRecords);
            for (int i = 0; i < forbiddenChangedRecords.Count; i++)
                ForbiddenChangedFieldCount += forbiddenChangedRecords[i].FieldDifferenceCount;
            for (int i = 0; i < ignoredLegitimateDynamicChangedRecords.Count; i++)
                IgnoredLegitimateDynamicDifferenceCount += ignoredLegitimateDynamicChangedRecords[i].FieldDifferenceCount;
            ForbiddenDifferenceCount = ForbiddenChangedFieldCount +
                this.forbiddenAddedRecords.Count + this.forbiddenRemovedRecords.Count;
        }
    }

    /// <summary>
    /// Deterministic, within-session fingerprint helper for the stock
    /// renderer/collider observations that a future suppression gate must
    /// reconcile. This helper does not suppress or mutate stock objects.
    /// </summary>
    public static class PortableRuntimeV2StageDR4AStockFingerprint
    {
        private const string RendererStateFieldName = "RendererState";
        private const string MeshIdentityFieldName = "MeshIdentity";
        private const string MaterialBindingIdentityFieldName = "MaterialBindingIdentity";
        private const string ColliderStateFieldName = "ColliderState";
        private const string TransformSignatureFieldName = "TransformSignature";
        private const string SemanticMarkersFieldName = "SemanticMarkers";
        private const string RecordKindFieldName = "RecordKind";

        public static string BuildCanonicalPayload(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            return BuildCanonicalPayloadFromCanonicalRecords(CanonicalizeRecords(records));
        }

        public static string BuildDigest(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            return BuildDigestFromCanonicalRecords(CanonicalizeRecords(records));
        }

        /// <summary>
        /// Creates one sorted, validated capture for stopped diagnostics. The
        /// canonical mutable records are enumerated once; the digest and the
        /// immutable diagnostic view are derived from that same list.
        /// </summary>
        public static PortableRuntimeV2StageDR4AStockFingerprintCapture CaptureSnapshot(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> canonical = CanonicalizeRecords(records);
            string digest = BuildDigestFromCanonicalRecords(canonical);
            List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> diagnostics =
                new List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(canonical.Count);
            for (int i = 0; i < canonical.Count; i++)
                diagnostics.Add(new PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord(canonical[i]));
            return new PortableRuntimeV2StageDR4AStockFingerprintCapture(digest, diagnostics);
        }

        /// <summary>
        /// Compares two canonical captures without rescanning Unity objects.
        /// The merge is ordinally sorted by StableIdentity and fields are
        /// emitted in the same order as the canonical digest.
        /// </summary>
        public static PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference CompareCaptures(
            PortableRuntimeV2StageDR4AStockFingerprintCapture before,
            PortableRuntimeV2StageDR4AStockFingerprintCapture after)
        {
            if (before == null)
                throw new ArgumentNullException("before");
            if (after == null)
                throw new ArgumentNullException("after");

            List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> changed =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>();
            List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> added =
                new List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>();
            List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> removed =
                new List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>();

            int beforeIndex = 0;
            int afterIndex = 0;
            while (beforeIndex < before.Records.Count || afterIndex < after.Records.Count)
            {
                if (beforeIndex >= before.Records.Count)
                {
                    added.Add(after.Records[afterIndex++]);
                    continue;
                }
                if (afterIndex >= after.Records.Count)
                {
                    removed.Add(before.Records[beforeIndex++]);
                    continue;
                }

                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord beforeRecord = before.Records[beforeIndex];
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord afterRecord = after.Records[afterIndex];
                int identityComparison = string.CompareOrdinal(
                    beforeRecord.StableIdentity,
                    afterRecord.StableIdentity);
                if (identityComparison < 0)
                {
                    removed.Add(beforeRecord);
                    beforeIndex++;
                }
                else if (identityComparison > 0)
                {
                    added.Add(afterRecord);
                    afterIndex++;
                }
                else
                {
                    List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> fields =
                        CompareFields(beforeRecord, afterRecord);
                    if (fields.Count != 0)
                    {
                        changed.Add(new PortableRuntimeV2StageDR4AStockFingerprintRecordDifference(
                            beforeRecord.StableIdentity,
                            fields));
                    }
                    beforeIndex++;
                    afterIndex++;
                }
            }

            return new PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference(
                before.Digest,
                after.Digest,
                changed,
                added,
                removed);
        }

        /// <summary>
        /// Applies the narrow live mutation policy to two already-captured
        /// diagnostic snapshots. Only a TransformSignature difference on a
        /// record classified as DaggerfallBillboard on both sides is ignored.
        /// Every other raw difference, including additions/removals and any
        /// classification mismatch, remains forbidden.
        /// </summary>
        public static PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult CompareMutationGuard(
            PortableRuntimeV2StageDR4AStockFingerprintCapture before,
            PortableRuntimeV2StageDR4AStockFingerprintCapture after)
        {
            if (before == null)
                throw new ArgumentNullException("before");
            if (after == null)
                throw new ArgumentNullException("after");

            PortableRuntimeV2StageDR4AStockFingerprintCaptureDifference rawDifference =
                CompareCaptures(before, after);
            Dictionary<string, PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> beforeByIdentity =
                BuildDiagnosticRecordMap(before.Records, "before");
            Dictionary<string, PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> afterByIdentity =
                BuildDiagnosticRecordMap(after.Records, "after");

            List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> forbiddenChanged =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>();
            List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference> ignoredLegitimateDynamic =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecordDifference>();

            int beforeIndex = 0;
            int afterIndex = 0;
            while (beforeIndex < before.Records.Count && afterIndex < after.Records.Count)
            {
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord beforeRecord = before.Records[beforeIndex];
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord afterRecord = after.Records[afterIndex];
                int identityComparison = string.CompareOrdinal(
                    beforeRecord.StableIdentity,
                    afterRecord.StableIdentity);
                if (identityComparison < 0)
                {
                    beforeIndex++;
                    continue;
                }
                if (identityComparison > 0)
                {
                    afterIndex++;
                    continue;
                }

                if (beforeRecord.RecordKind != afterRecord.RecordKind)
                {
                    forbiddenChanged.Add(new PortableRuntimeV2StageDR4AStockFingerprintRecordDifference(
                        beforeRecord.StableIdentity,
                        new[]
                        {
                            new PortableRuntimeV2StageDR4AStockFingerprintFieldDifference(
                                RecordKindFieldName,
                                beforeRecord.RecordKind.ToString(),
                                afterRecord.RecordKind.ToString()),
                        }));
                }

                beforeIndex++;
                afterIndex++;
            }

            for (int i = 0; i < rawDifference.ChangedRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintRecordDifference rawRecord =
                    rawDifference.ChangedRecords[i];
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord beforeRecord;
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord afterRecord;
                if (!beforeByIdentity.TryGetValue(rawRecord.StableIdentity, out beforeRecord) ||
                    !afterByIdentity.TryGetValue(rawRecord.StableIdentity, out afterRecord))
                {
                    throw new ArgumentException(
                        "Mutation guard encountered a malformed changed-record join.",
                        "captures");
                }

                bool isAuthoritativeBillboard =
                    beforeRecord.RecordKind == PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard &&
                    afterRecord.RecordKind == PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard;
                List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> forbiddenFields =
                    new List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference>();
                List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> ignoredFields =
                    new List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference>();
                for (int j = 0; j < rawRecord.Fields.Count; j++)
                {
                    PortableRuntimeV2StageDR4AStockFingerprintFieldDifference field = rawRecord.Fields[j];
                    if (isAuthoritativeBillboard && field.FieldName == TransformSignatureFieldName)
                        ignoredFields.Add(field);
                    else
                        forbiddenFields.Add(field);
                }
                if (forbiddenFields.Count != 0)
                {
                    forbiddenChanged.Add(new PortableRuntimeV2StageDR4AStockFingerprintRecordDifference(
                        rawRecord.StableIdentity,
                        forbiddenFields));
                }
                if (ignoredFields.Count != 0)
                {
                    ignoredLegitimateDynamic.Add(new PortableRuntimeV2StageDR4AStockFingerprintRecordDifference(
                        rawRecord.StableIdentity,
                        ignoredFields));
                }
            }

            return new PortableRuntimeV2StageDR4AStockFingerprintMutationGuardResult(
                rawDifference,
                forbiddenChanged,
                ignoredLegitimateDynamic,
                new List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(rawDifference.AddedRecords),
                new List<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(rawDifference.RemovedRecords));
        }

        /// <summary>
        /// Captures the stock components without changing their state. Mesh
        /// and material instance IDs are intentionally within-session facts;
        /// the stable RMB identity remains the cross-enumeration key.
        /// Digests are not portable across sessions or object recreation.
        /// </summary>
        public static PortableRuntimeV2StageDR4AStockFingerprintRecord Capture(
            string stableIdentity,
            GameObject gameObject,
            string semanticMarkers)
        {
            if (gameObject == null)
                throw new ArgumentNullException("gameObject");
            Renderer renderer = gameObject.GetComponent<Renderer>();
            MeshFilter meshFilter = gameObject.GetComponent<MeshFilter>();
            Collider collider = gameObject.GetComponent<Collider>();
            DaggerfallBillboard billboard = gameObject.GetComponent<DaggerfallBillboard>();
            // Observe the assigned reference only. The per-instance material
            // getter can clone and assign a PhysicMaterial merely by reading it.
            PhysicMaterial physicsMaterial = collider == null ? null : collider.sharedMaterial;

            StringBuilder materialBinding = new StringBuilder();
            if (renderer == null || renderer.sharedMaterials == null)
                materialBinding.Append("<none>");
            else
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (i != 0)
                        materialBinding.Append(';');
                    Material material = materials[i];
                    materialBinding.Append(i.ToString(CultureInfo.InvariantCulture));
                    materialBinding.Append(':');
                    materialBinding.Append(material == null ? "<null>" : material.GetInstanceID().ToString(CultureInfo.InvariantCulture));
                    materialBinding.Append(':');
                    materialBinding.Append(material == null || material.shader == null ? "<null>" : material.shader.name);
                }
            }

            return new PortableRuntimeV2StageDR4AStockFingerprintRecord
            {
                StableIdentity = stableIdentity,
                RendererState = renderer == null
                    ? "<none>"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "enabled={0};shadow={1};receive={2};lightProbe={3};reflectionProbe={4};motion={5}",
                        renderer.enabled,
                        renderer.shadowCastingMode,
                        renderer.receiveShadows,
                        renderer.lightProbeUsage,
                        renderer.reflectionProbeUsage,
                        renderer.motionVectorGenerationMode),
                MeshIdentity = meshFilter == null || meshFilter.sharedMesh == null
                    ? "<none>"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "id={0};name={1};vertices={2};submeshes={3};indices={4}",
                        meshFilter.sharedMesh.GetInstanceID(),
                        meshFilter.sharedMesh.name ?? string.Empty,
                        meshFilter.sharedMesh.vertexCount,
                        meshFilter.sharedMesh.subMeshCount,
                        meshFilter.sharedMesh.triangles.Length),
                MaterialBindingIdentity = materialBinding.ToString(),
                ColliderState = collider == null
                    ? "<none>"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "type={0};enabled={1};trigger={2};sharedMaterial={3}",
                        collider.GetType().FullName,
                        collider.enabled,
                        collider.isTrigger,
                        physicsMaterial == null ? "<null>" : physicsMaterial.GetInstanceID().ToString(CultureInfo.InvariantCulture)),
                TransformSignature = FormatMatrix(gameObject.transform.localToWorldMatrix),
                SemanticMarkers = semanticMarkers ?? string.Empty,
                RecordKind = billboard == null
                    ? PortableRuntimeV2StageDR4AStockFingerprintRecordKind.Unknown
                    : PortableRuntimeV2StageDR4AStockFingerprintRecordKind.DaggerfallBillboard,
            };
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintRecord> CanonicalizeRecords(
            IEnumerable<PortableRuntimeV2StageDR4AStockFingerprintRecord> records)
        {
            if (records == null)
                throw new ArgumentNullException("records");

            List<PortableRuntimeV2StageDR4AStockFingerprintRecord> sorted =
                new List<PortableRuntimeV2StageDR4AStockFingerprintRecord>();
            foreach (PortableRuntimeV2StageDR4AStockFingerprintRecord record in records)
            {
                if (record == null || string.IsNullOrEmpty(record.StableIdentity))
                    throw new ArgumentException("Fingerprint records require a stable identity.", "records");
                if (!Enum.IsDefined(typeof(PortableRuntimeV2StageDR4AStockFingerprintRecordKind), record.RecordKind))
                    throw new ArgumentException("Fingerprint records require a known record kind.", "records");
                sorted.Add(record);
            }
            sorted.Sort(CompareRecords);
            string previousIdentity = null;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (string.Equals(previousIdentity, sorted[i].StableIdentity, StringComparison.Ordinal))
                    throw new ArgumentException("Fingerprint records contain a duplicate stable identity.", "records");
                previousIdentity = sorted[i].StableIdentity;
            }
            return sorted;
        }

        private static Dictionary<string, PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> BuildDiagnosticRecordMap(
            IReadOnlyList<PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> records,
            string parameterName)
        {
            if (records == null)
                throw new ArgumentException("Mutation guard requires diagnostic records.", parameterName);
            Dictionary<string, PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord> result =
                new Dictionary<string, PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord>(StringComparer.Ordinal);
            for (int i = 0; i < records.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord record = records[i];
                if (record == null || string.IsNullOrEmpty(record.StableIdentity) ||
                    !Enum.IsDefined(typeof(PortableRuntimeV2StageDR4AStockFingerprintRecordKind), record.RecordKind))
                {
                    throw new ArgumentException("Mutation guard encountered malformed diagnostic record state.", parameterName);
                }
                if (result.ContainsKey(record.StableIdentity))
                    throw new ArgumentException("Mutation guard encountered duplicate stable identity.", parameterName);
                result.Add(record.StableIdentity, record);
            }
            return result;
        }

        private static string BuildCanonicalPayloadFromCanonicalRecords(
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecord> canonicalRecords)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < canonicalRecords.Count; i++)
            {
                PortableRuntimeV2StageDR4AStockFingerprintRecord record = canonicalRecords[i];
                AppendField(builder, record.StableIdentity);
                AppendField(builder, record.RendererState);
                AppendField(builder, record.MeshIdentity);
                AppendField(builder, record.MaterialBindingIdentity);
                AppendField(builder, record.ColliderState);
                AppendField(builder, record.TransformSignature);
                AppendField(builder, record.SemanticMarkers);
                builder.Append('\n');
            }
            return builder.ToString();
        }

        private static string BuildDigestFromCanonicalRecords(
            IList<PortableRuntimeV2StageDR4AStockFingerprintRecord> canonicalRecords)
        {
            byte[] payload = Encoding.UTF8.GetBytes(BuildCanonicalPayloadFromCanonicalRecords(canonicalRecords));
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(payload);
                StringBuilder hex = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++)
                    hex.Append(digest[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> CompareFields(
            PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord before,
            PortableRuntimeV2StageDR4AStockFingerprintDiagnosticRecord after)
        {
            List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> differences =
                new List<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference>();
            AddFieldDifference(differences, RendererStateFieldName, before.RendererState, after.RendererState);
            AddFieldDifference(differences, MeshIdentityFieldName, before.MeshIdentity, after.MeshIdentity);
            AddFieldDifference(differences, MaterialBindingIdentityFieldName, before.MaterialBindingIdentity, after.MaterialBindingIdentity);
            AddFieldDifference(differences, ColliderStateFieldName, before.ColliderState, after.ColliderState);
            AddFieldDifference(differences, TransformSignatureFieldName, before.TransformSignature, after.TransformSignature);
            AddFieldDifference(differences, SemanticMarkersFieldName, before.SemanticMarkers, after.SemanticMarkers);
            return differences;
        }

        private static void AddFieldDifference(
            IList<PortableRuntimeV2StageDR4AStockFingerprintFieldDifference> differences,
            string fieldName,
            string before,
            string after)
        {
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                differences.Add(new PortableRuntimeV2StageDR4AStockFingerprintFieldDifference(
                    fieldName,
                    before,
                    after));
            }
        }

        private static int CompareRecords(
            PortableRuntimeV2StageDR4AStockFingerprintRecord left,
            PortableRuntimeV2StageDR4AStockFingerprintRecord right)
        {
            return string.CompareOrdinal(left.StableIdentity, right.StableIdentity);
        }

        private static void AppendField(StringBuilder builder, string value)
        {
            string safe = value ?? string.Empty;
            builder.Append(safe.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(safe);
            builder.Append('|');
        }

        private static string FormatMatrix(Matrix4x4 matrix)
        {
            StringBuilder builder = new StringBuilder();
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    if (row != 0 || column != 0)
                        builder.Append(',');
                    builder.Append(matrix[row, column].ToString("R", CultureInfo.InvariantCulture));
                }
            }
            return builder.ToString();
        }
    }
}
#endif
