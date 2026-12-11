using System;
using System.Collections.Generic;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2SuppressionBarrierState : byte
    {
        NotEvaluated = 0,
        NotEquivalent = 1,
        InvalidManifest = 2,
        StaleGeneration = 3,
        MissingReplacement = 4,
        UnsafeRendererGranularity = 5,
        MixedLegacyFallbackOwnership = 6,
        Ready = 7,
        Count = 8,
    }

    /// <summary>
    /// Renderer-only surface exposed to the barrier. The interface deliberately
    /// has no setters for GameObject, collider, or gameplay-script state.
    /// </summary>
    public interface IPortableRuntimeV2LegacyVisualOwner
    {
        string RendererIdentity { get; }
        bool RendererEnabled { get; set; }
        bool GameObjectActive { get; }
        bool ColliderEnabled { get; }
        bool GameplayScriptsEnabled { get; }
    }

    public sealed class PortableRuntimeV2LegacyRendererBinding
    {
        public string RendererIdentity;
        public bool HasExactSourceOwnership;
        public PortableRuntimeV2RecordId[] SourceRecordIds;
        public IPortableRuntimeV2LegacyVisualOwner VisualOwner;

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(RendererIdentity) &&
                    HasExactSourceOwnership && SourceRecordIds != null && SourceRecordIds.Length > 0;
            }
        }
    }

    public sealed class PortableRuntimeV2SuppressionDecision
    {
        public PortableRuntimeV2SuppressionBarrierState State;
        public string Reason;
        public string RendererIdentity;

        public bool CanSuppress
        {
            get { return State == PortableRuntimeV2SuppressionBarrierState.Ready; }
        }
    }

    /// <summary>
    /// Fail-closed visual suppression gate. A Ready decision is possible only
    /// for an exact renderer/source binding containing candidate records alone.
    /// Fallback and door ownership always keep the stock renderer enabled.
    /// </summary>
    public static class PortableRuntimeV2LegacySuppressionBarrier
    {
        public static PortableRuntimeV2SuppressionDecision Evaluate(
            PortableRuntimeV2PageValidationInput validationInput,
            PortableRuntimeV2GenerationToken currentToken,
            bool replacementReady,
            PortableRuntimeV2LegacyRendererBinding binding)
        {
            PortableRuntimeV2SuppressionDecision decision = new PortableRuntimeV2SuppressionDecision
            {
                State = PortableRuntimeV2SuppressionBarrierState.NotEvaluated,
                Reason = string.Empty,
                RendererIdentity = binding == null ? string.Empty : binding.RendererIdentity,
            };

            if (validationInput == null || validationInput.Manifest == null)
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.InvalidManifest, "No validated page manifest was supplied.");

            string validationError;
            if (!PortableRuntimeV2PageValidator.Validate(validationInput, out validationError))
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.InvalidManifest, validationError);

            if (!replacementReady)
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.MissingReplacement, "The committed V2 replacement is not ready.");

            if (!currentToken.IsValid || validationInput.Manifest.GenerationToken != currentToken)
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.StaleGeneration, "The page generation/revision is no longer current.");

            if (validationInput.Manifest.CollisionAuthority != "Legacy")
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.NotEquivalent, "Collision authority is not Legacy.");

            if (binding == null || !binding.IsValid)
                return Fail(decision, PortableRuntimeV2SuppressionBarrierState.UnsafeRendererGranularity, "Exact source-record-to-renderer ownership is not proven.");

            Dictionary<PortableRuntimeV2RecordId, PortableRuntimeV2SourceRecordManifest> recordsById =
                new Dictionary<PortableRuntimeV2RecordId, PortableRuntimeV2SourceRecordManifest>();
            for (int i = 0; i < validationInput.Manifest.Records.Length; i++)
            {
                PortableRuntimeV2SourceRecordManifest record = validationInput.Manifest.Records[i];
                recordsById.Add(record.RecordId, record);
            }

            HashSet<PortableRuntimeV2RecordId> boundIds = new HashSet<PortableRuntimeV2RecordId>();
            for (int i = 0; i < binding.SourceRecordIds.Length; i++)
            {
                PortableRuntimeV2RecordId recordId = binding.SourceRecordIds[i];
                PortableRuntimeV2SourceRecordManifest record;
                if (!recordId.IsValid || !boundIds.Add(recordId) || !recordsById.TryGetValue(recordId, out record))
                    return Fail(decision, PortableRuntimeV2SuppressionBarrierState.UnsafeRendererGranularity, "Renderer binding contains an unknown or duplicated source identity.");
                if (record.Classification == PortableRuntimeV2RecordClassification.LegacyFallback ||
                    record.Classification == PortableRuntimeV2RecordClassification.Rejected)
                    return Fail(decision, PortableRuntimeV2SuppressionBarrierState.MixedLegacyFallbackOwnership, "Renderer owns V2 candidate geometry and legacy-authoritative fallback geometry.");
                if (record.Classification != PortableRuntimeV2RecordClassification.PageCandidate)
                    return Fail(decision, PortableRuntimeV2SuppressionBarrierState.UnsafeRendererGranularity, "Renderer binding contains an unclassified source record.");
            }

            decision.State = PortableRuntimeV2SuppressionBarrierState.Ready;
            decision.Reason = "Exact candidate-only renderer ownership is validated; renderer-only suppression is permitted by the gate.";
            return decision;
        }

        /// <summary>
        /// The only permitted live mutation is Renderer.enabled. This method is
        /// intentionally not used by the Stage C real-target audit.
        /// </summary>
        public static bool TrySuppressRendererOnly(
            PortableRuntimeV2SuppressionDecision decision,
            PortableRuntimeV2LegacyRendererBinding binding,
            out string error)
        {
            error = null;
            if (decision == null || !decision.CanSuppress)
                return Fail("Suppression barrier is closed: " + (decision == null ? "not evaluated." : decision.Reason), out error);
            if (binding == null || binding.VisualOwner == null)
                return Fail("Suppression barrier is ready but no renderer-only visual owner is bound.", out error);
            if (binding.VisualOwner.RendererIdentity != binding.RendererIdentity)
                return Fail("Renderer-only visual owner identity does not match the validated binding.", out error);

            bool gameObjectActive = binding.VisualOwner.GameObjectActive;
            bool colliderEnabled = binding.VisualOwner.ColliderEnabled;
            bool scriptsEnabled = binding.VisualOwner.GameplayScriptsEnabled;
            bool previousRendererEnabled = binding.VisualOwner.RendererEnabled;
            try
            {
                binding.VisualOwner.RendererEnabled = false;
            }
            catch (Exception exception)
            {
                error = "Renderer-only suppression failed: " + exception.Message;
                return false;
            }

            if (binding.VisualOwner.GameObjectActive != gameObjectActive ||
                binding.VisualOwner.ColliderEnabled != colliderEnabled ||
                binding.VisualOwner.GameplayScriptsEnabled != scriptsEnabled)
            {
                binding.VisualOwner.RendererEnabled = previousRendererEnabled;
                return Fail("Renderer-only suppression changed non-renderer authority.", out error);
            }
            return true;
        }

        public static bool RestoreRendererOnly(
            PortableRuntimeV2LegacyRendererBinding binding,
            bool rendererEnabled,
            out string error)
        {
            error = null;
            if (binding == null || binding.VisualOwner == null)
                return Fail("No renderer-only visual owner is bound.", out error);
            try
            {
                binding.VisualOwner.RendererEnabled = rendererEnabled;
                return true;
            }
            catch (Exception exception)
            {
                return Fail("Renderer-only rollback failed: " + exception.Message, out error);
            }
        }

        private static PortableRuntimeV2SuppressionDecision Fail(
            PortableRuntimeV2SuppressionDecision decision,
            PortableRuntimeV2SuppressionBarrierState state,
            string reason)
        {
            decision.State = state;
            decision.Reason = reason;
            return decision;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
