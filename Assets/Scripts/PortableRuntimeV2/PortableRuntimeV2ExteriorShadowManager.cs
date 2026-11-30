using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2ExteriorShadowReadiness : byte
    {
        Unloaded = 0,
        Preparing = 1,
        Ready = 2,
        Retiring = 3,
        Failed = 4,
    }

    public enum PortableRuntimeV2ExteriorVisualAuthority : byte
    {
        Legacy = 0,
    }

    /// <summary>
    /// Handle for one active Full-RMB shadow demand. It exposes the shadow Mesh
    /// for later qualification, but deliberately has no renderer/material or
    /// scene-object surface.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorShadowLease : IDisposable
    {
        private readonly PortableRuntimeV2ExteriorShadowManager manager;
        private readonly ulong leaseId;
        private bool released;

        internal PortableRuntimeV2ExteriorShadowLease(
            PortableRuntimeV2ExteriorShadowManager manager,
            ulong leaseId,
            string rmbIdentity,
            Mesh shadowMesh,
            PortableRuntimeV2ExteriorVisualContentToken token)
        {
            this.manager = manager;
            this.leaseId = leaseId;
            RmbIdentity = rmbIdentity;
            ShadowMesh = shadowMesh;
            Token = token;
        }

        internal ulong LeaseId
        {
            get { return leaseId; }
        }

        internal List<PortableRuntimeV2ExteriorShadowManager.LeasePart> Parts { get; set; }

        public string RmbIdentity { get; private set; }
        public Mesh ShadowMesh { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentToken Token { get; private set; }

        public bool IsValid
        {
            get { return !released && leaseId != 0; }
        }

        public void Dispose()
        {
            if (released)
                return;
            released = true;
            manager.Release(this);
        }

        internal bool WasReleased
        {
            get { return released; }
        }

        internal void MarkReleased()
        {
            released = true;
        }
    }

    /// <summary>
    /// One bounded T2 shadow manager. It consumes prepared payloads, owns only
    /// explicit shadow resources, and leaves Legacy as the visual authority in
    /// every state in D-R3A.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorShadowManager : IDisposable
    {
        internal enum LeasePartKind : byte
        {
            Texture = 0,
            Mesh = 1,
            Binding = 2,
        }

        internal struct LeasePart
        {
            internal LeasePartKind Kind;
            internal string StableIdentity;
            internal PortableRuntimeV2ResourceLease Lease;
        }

        private sealed class ManagedTexture
        {
            public PortableRuntimeV2H1TextureIdentity Identity;
            public Texture2D Texture;
            public long AccountedBytes;
            public int ReferenceCount;
        }

        private sealed class ManagedMesh
        {
            public string StableIdentity;
            public Mesh Mesh;
            public int VertexCount;
            public int IndexCount;
            public long VertexBytes;
            public int ReferenceCount;
        }

        private sealed class ManagedBinding
        {
            public string StableIdentity;
            public long AccountedBytes;
            public bool Shared;
            public int ReferenceCount;
        }

        private readonly IPortableRuntimeV2ExteriorH1PreparedPayloadProvider provider;
        private readonly PortableRuntimeV2OwnershipRegistry ownership =
            new PortableRuntimeV2OwnershipRegistry();
        private readonly Dictionary<string, ManagedTexture> textures =
            new Dictionary<string, ManagedTexture>(StringComparer.Ordinal);
        private readonly Dictionary<string, ManagedMesh> meshes =
            new Dictionary<string, ManagedMesh>(StringComparer.Ordinal);
        private readonly Dictionary<string, ManagedBinding> bindings =
            new Dictionary<string, ManagedBinding>(StringComparer.Ordinal);
        private readonly Dictionary<ulong, PortableRuntimeV2ExteriorShadowLease> activeLeases =
            new Dictionary<ulong, PortableRuntimeV2ExteriorShadowLease>();
        private readonly Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayloadRequest> queuedDemands =
            new Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayloadRequest>(StringComparer.Ordinal);

        private PortableRuntimeV2ExteriorVisualContentToken currentToken;
        private PortableRuntimeV2ExteriorShadowReadiness readiness;
        private ulong nextLeaseId = 1;
        private long stagingPeakBytes;
        private bool disposed;
        private bool observing;

        public PortableRuntimeV2ExteriorShadowManager(
            IPortableRuntimeV2ExteriorH1PreparedPayloadProvider provider)
        {
            if (provider == null)
                throw new ArgumentNullException("provider");
            this.provider = provider;
            readiness = PortableRuntimeV2ExteriorShadowReadiness.Unloaded;
        }

        public PortableRuntimeV2ExteriorShadowReadiness Readiness
        {
            get { return readiness; }
        }

        public PortableRuntimeV2ExteriorVisualAuthority VisualAuthority
        {
            get { return PortableRuntimeV2ExteriorVisualAuthority.Legacy; }
        }

        public PortableRuntimeV2ExteriorVisualContentToken CurrentToken
        {
            get { return currentToken; }
        }

        public int ActiveDemandCount
        {
            get { return activeLeases.Count; }
        }

        public int QueuedDemandCount
        {
            get { return queuedDemands.Count; }
        }

        /// <summary>
        /// Returns a bounded copy of active shadow meshes for diagnostics.
        /// This is read-only and does not expose stock objects or alter
        /// manager ownership/lifetime behavior.
        /// </summary>
        public IReadOnlyList<Mesh> CaptureActiveShadowMeshes()
        {
            List<Mesh> result = new List<Mesh>(activeLeases.Count);
            foreach (KeyValuePair<ulong, PortableRuntimeV2ExteriorShadowLease> pair in activeLeases)
                if (pair.Value != null && pair.Value.ShadowMesh != null)
                    result.Add(pair.Value.ShadowMesh);
            return result;
        }

        /// <summary>
        /// Returns a bounded copy of the active D-R3A leases. The lease objects
        /// are the authoritative association between an RMB identity, its
        /// exact shadow Mesh, and its content token. No renderer or stock
        /// object is exposed by this diagnostic/submission boundary.
        /// </summary>
        public IReadOnlyList<PortableRuntimeV2ExteriorShadowLease> CaptureActiveShadowLeases()
        {
            List<PortableRuntimeV2ExteriorShadowLease> result =
                new List<PortableRuntimeV2ExteriorShadowLease>(activeLeases.Count);
            foreach (KeyValuePair<ulong, PortableRuntimeV2ExteriorShadowLease> pair in activeLeases)
                if (pair.Value != null && pair.Value.IsValid)
                    result.Add(pair.Value);
            return result;
        }

        public bool QueueDemand(
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
            out string error)
        {
            error = null;
            if (disposed)
                return Fail("The D-R3A shadow manager has been disposed.", out error);
            if (!request.IsValid)
                return Fail("The shadow demand request is invalid.", out error);

            if (!EnsureToken(request.Token, out error))
                return false;
            queuedDemands[request.RmbIdentity] = request;
            return true;
        }

        /// <summary>
        /// Executes at most maxItems provider/upload jobs. There is no hidden
        /// Update loop and no whole-world work queue.
        /// </summary>
        public int Pump(int maxItems, out string error)
        {
            error = null;
            if (disposed)
                return FailCount("The D-R3A shadow manager has been disposed.", out error);
            if (maxItems <= 0)
                return FailCount("A shadow pump requires a positive item bound.", out error);

            int processed = 0;
            while (processed < maxItems && queuedDemands.Count > 0)
            {
                string key = FirstQueuedKey();
                PortableRuntimeV2ExteriorH1PreparedPayloadRequest request = queuedDemands[key];
                queuedDemands.Remove(key);
                PortableRuntimeV2ExteriorShadowLease lease;
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Preparing;
                string prepareError;
                if (!TryPrepare(request, out lease, out prepareError))
                {
                    readiness = PortableRuntimeV2ExteriorShadowReadiness.Failed;
                    error = prepareError;
                }
                processed++;
            }

            if (queuedDemands.Count == 0 && activeLeases.Count > 0 &&
                readiness != PortableRuntimeV2ExteriorShadowReadiness.Failed)
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Ready;
            else if (queuedDemands.Count == 0 && activeLeases.Count == 0 &&
                readiness != PortableRuntimeV2ExteriorShadowReadiness.Failed)
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Unloaded;
            return processed;
        }

        public bool TryPrepare(
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
            out PortableRuntimeV2ExteriorShadowLease lease,
            out string error)
        {
            lease = null;
            error = null;
            if (disposed)
                return Fail("The D-R3A shadow manager has been disposed.", out error);
            if (!request.IsValid)
                return Fail("The shadow preparation request is invalid.", out error);
            if (!EnsureToken(request.Token, out error))
                return false;

            PortableRuntimeV2ExteriorH1PreparedPayload payload;
            if (!provider.TryGetPreparedPayload(request, out payload, out error))
                return false;
            if (!ValidatePayload(request, payload, out error))
                return false;

            List<LeasePart> parts = new List<LeasePart>();
            try
            {
                stagingPeakBytes = Math.Max(stagingPeakBytes, payload.StagingPeakBytes);

                for (int i = 0; i < payload.Textures.Count; i++)
                    AcquireTexture(payload.Textures[i], parts);

                string meshIdentity = BuildMeshIdentity(payload);
                Mesh mesh = AcquireMesh(payload, meshIdentity, parts);

                string bindingIdentity = meshIdentity + "/binding-table";
                AcquireBinding(
                    bindingIdentity,
                    payload.BindingMetadataBytes,
                    PortableRuntimeV2ResourceOwner.ForGeneration(
                        request.Token.GenerationToken.WorldGenerationId),
                    false,
                    parts);

                ulong id = NextLeaseId();
                lease = new PortableRuntimeV2ExteriorShadowLease(
                    this,
                    id,
                    payload.RmbIdentity,
                    mesh,
                    payload.Token);
                lease.Parts = parts;
                activeLeases.Add(id, lease);
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Ready;
                return true;
            }
            catch (Exception exception)
            {
                ReleasePartsSafely(parts);
                error = exception.GetType().Name + ": " + exception.Message;
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Failed;
                return false;
            }
        }

        public void Release(PortableRuntimeV2ExteriorShadowLease lease)
        {
            if (lease == null || lease.LeaseId == 0)
                throw new InvalidOperationException("Cannot release an invalid D-R3A shadow lease.");
            PortableRuntimeV2ExteriorShadowLease active;
            if (!activeLeases.TryGetValue(lease.LeaseId, out active) || active != lease)
                throw new InvalidOperationException("D-R3A shadow lease was already released or is unknown.");

            activeLeases.Remove(lease.LeaseId);
            active.MarkReleased();
            ReleaseParts(active.Parts);
            if (queuedDemands.Count == 0 && activeLeases.Count == 0)
                readiness = PortableRuntimeV2ExteriorShadowReadiness.Unloaded;
        }

        /// <summary>
        /// Retires all active-demand resources. Old generations and old season
        /// sets are never retained as a speculative cache.
        /// </summary>
        public void RetireAll()
        {
            if (disposed)
                return;
            readiness = PortableRuntimeV2ExteriorShadowReadiness.Retiring;
            List<ulong> ids = new List<ulong>(activeLeases.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                PortableRuntimeV2ExteriorShadowLease lease = activeLeases[ids[i]];
                activeLeases.Remove(ids[i]);
                lease.MarkReleased();
                ReleaseParts(lease.Parts);
            }
            queuedDemands.Clear();
            readiness = PortableRuntimeV2ExteriorShadowReadiness.Unloaded;
        }

        public bool SetDemandToken(
            PortableRuntimeV2ExteriorVisualContentToken token,
            out string error)
        {
            error = null;
            if (!token.IsValid)
                return Fail("The active exterior content token is invalid.", out error);
            if (!currentToken.IsValid)
            {
                currentToken = token;
                return true;
            }

            if (!currentToken.HasSameWorldAndContentEpoch(token))
            {
                RetireAll();
                currentToken = token;
                return true;
            }

            // RMB-local geometry and immutable page/native textures do not
            // depend on visibility. Only the active-demand membership token is
            // replaced here; existing shadow resources remain reusable.
            currentToken = token;
            return true;
        }

        public bool ObserveEffectiveSeason(
            PortableRuntimeV2ExteriorSeason season,
            out string error)
        {
            bool changed = PortableRuntimeV2ExteriorVisualContentAuthority.ObserveEffectiveSeason(
                season,
                out error);
            if (!changed || !currentToken.IsValid || observing)
                return string.IsNullOrEmpty(error);
            return ReconcileSharedContentToken(out error);
        }

        public PortableRuntimeV2OwnershipSnapshot CaptureOwnershipSnapshot()
        {
            return ownership.CaptureAllSnapshot(
                currentToken.IsValid
                    ? currentToken.GenerationToken.WorldGenerationId
                    : WorldGenerationId.Invalid);
        }

        public PortableRuntimeV2ExteriorShadowMemorySnapshot CaptureMemorySnapshot()
        {
            PortableRuntimeV2ExteriorShadowMemorySnapshot snapshot = new PortableRuntimeV2ExteriorShadowMemorySnapshot
            {
                ActiveFullRmbCount = activeLeases.Count,
                StagingPeakBytes = stagingPeakBytes,
            };
            foreach (KeyValuePair<string, ManagedTexture> pair in textures)
            {
                ManagedTexture texture = pair.Value;
                snapshot.TextureBytes = checked(snapshot.TextureBytes + texture.AccountedBytes);
                if (texture.Identity.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                {
                    snapshot.UniqueAtlasPageCount++;
                    snapshot.AtlasBytes = checked(snapshot.AtlasBytes + texture.AccountedBytes);
                }
                else
                {
                    snapshot.UniqueNativeTextureCount++;
                    snapshot.NativeBytes = checked(snapshot.NativeBytes + texture.AccountedBytes);
                }
            }
            foreach (KeyValuePair<string, ManagedMesh> pair in meshes)
            {
                snapshot.MeshVertexBytes = checked(snapshot.MeshVertexBytes + pair.Value.VertexBytes);
                snapshot.MeshIndexBytes = checked(snapshot.MeshIndexBytes +
                    (long)pair.Value.IndexCount * 2L);
            }
            foreach (KeyValuePair<string, ManagedBinding> pair in bindings)
                snapshot.MetadataBytes = checked(snapshot.MetadataBytes + pair.Value.AccountedBytes);
            snapshot.MeshUnityEstimatedBytes = checked(
                snapshot.MeshVertexBytes + snapshot.MeshIndexBytes);
            snapshot.TotalAccountedBytes = checked(
                snapshot.TextureBytes + snapshot.MeshUnityEstimatedBytes +
                snapshot.MetadataBytes + snapshot.StagingPeakBytes);
            return snapshot;
        }

        public void StartObservation()
        {
            if (disposed || observing)
                return;
            PortableRuntimeV2ExteriorVisualContentAuthority.ContentChanged +=
                ExteriorVisualContentAuthority_ContentChanged;
            PortableRuntimeV2Generation.WorldGenerationChanged += Generation_WorldGenerationChanged;
            PortableRuntimeV2Generation.VisibilityRevisionChanged += Generation_VisibilityRevisionChanged;
            observing = true;
        }

        public void StopObservation()
        {
            if (!observing)
                return;
            PortableRuntimeV2ExteriorVisualContentAuthority.ContentChanged -=
                ExteriorVisualContentAuthority_ContentChanged;
            PortableRuntimeV2Generation.WorldGenerationChanged -= Generation_WorldGenerationChanged;
            PortableRuntimeV2Generation.VisibilityRevisionChanged -= Generation_VisibilityRevisionChanged;
            observing = false;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            StopObservation();
            RetireAll();
            disposed = true;
            readiness = PortableRuntimeV2ExteriorShadowReadiness.Unloaded;
        }

        private bool EnsureToken(
            PortableRuntimeV2ExteriorVisualContentToken token,
            out string error)
        {
            return SetDemandToken(token, out error);
        }

        private void Generation_WorldGenerationChanged(PortableRuntimeV2WorldGenerationChange change)
        {
            if (!PortableRuntimeV2ExteriorVisualContentAuthority.HasObservedContent)
                return;
            string ignored;
            SetDemandToken(
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(new PortableRuntimeV2GenerationToken(
                    change.WorldGenerationId,
                    change.VisibilityRevision)),
                out ignored);
        }

        private void Generation_VisibilityRevisionChanged(PortableRuntimeV2VisibilityRevisionChange change)
        {
            if (!currentToken.IsValid || currentToken.GenerationToken.WorldGenerationId != change.WorldGenerationId)
                return;
            string ignored;
            SetDemandToken(
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(new PortableRuntimeV2GenerationToken(
                    change.WorldGenerationId,
                    change.VisibilityRevision)),
                out ignored);
        }

        private void ExteriorVisualContentAuthority_ContentChanged(
            PortableRuntimeV2ExteriorVisualContentChange change)
        {
            if (!currentToken.IsValid)
                return;
            string ignored;
            SetDemandToken(
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(
                    new PortableRuntimeV2GenerationToken(
                        currentToken.GenerationToken.WorldGenerationId,
                        currentToken.GenerationToken.VisibilityRevision)),
                out ignored);
        }

        private bool ReconcileSharedContentToken(out string error)
        {
            if (!currentToken.IsValid)
            {
                error = null;
                return true;
            }
            return SetDemandToken(
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(
                    new PortableRuntimeV2GenerationToken(
                        currentToken.GenerationToken.WorldGenerationId,
                        currentToken.GenerationToken.VisibilityRevision)),
                out error);
        }

        private bool ValidatePayload(
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
            PortableRuntimeV2ExteriorH1PreparedPayload payload,
            out string error)
        {
            error = null;
            if (payload == null || !payload.IsValid)
                return Fail("Prepared Full-RMB payload failed its immutable contract.", out error);
            if (!string.Equals(payload.RmbIdentity, request.RmbIdentity, StringComparison.Ordinal))
                return Fail("Prepared payload identity does not match the requested RMB.", out error);
            if (!payload.Token.HasSameWorldAndContentEpoch(request.Token))
                return Fail("Prepared payload content token is stale or mismatched.", out error);
            if (request.RequireExactVisibilityRevision &&
                payload.Token.GenerationToken.VisibilityRevision != request.Token.GenerationToken.VisibilityRevision)
                return Fail("Prepared payload visibility revision is stale.", out error);
            if (!payload.Coverage.IsValidFullManifest)
                return Fail("Prepared payload does not prove the Full Policy-2 manifest.", out error);
            if (payload.Geometry.VertexCount > PortableRuntimeV2StageBLimits.HardVertexCeiling ||
                payload.Geometry.IndexCount > PortableRuntimeV2StageBLimits.HardIndexCeiling ||
                payload.Geometry.VertexCount > ushort.MaxValue)
                return Fail("Prepared Full-RMB geometry exceeds the existing UInt16/hard bound.", out error);
            if (payload.Bindings.Count == 0 ||
                payload.Bindings.Count > PortableRuntimeV2ExteriorH1Contract.PageCap)
                return Fail("Prepared binding table is outside the bounded contract.", out error);
            if (payload.Geometry.TriangleCoverage.Length != payload.Geometry.IndexCount / 3 ||
                payload.Coverage.CandidateTriangleCount != payload.Geometry.TriangleCoverage.Length)
                return Fail("Prepared triangle coverage does not reconcile to candidate geometry.", out error);

            HashSet<string> textureIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < payload.Textures.Count; i++)
            {
                PortableRuntimeV2H1PreparedTexture texture = payload.Textures[i];
                if (texture == null || !texture.IsValid || !textureIds.Add(texture.Identity.StableIdentity))
                    return Fail("Prepared texture identities are invalid or duplicated.", out error);
            }

            HashSet<string> bindingIds = new HashSet<string>(StringComparer.Ordinal);
            bool[] usedIndices = new bool[payload.Geometry.IndexCount];
            Dictionary<string, int> bindingTriangleCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < payload.Bindings.Count; i++)
            {
                PortableRuntimeV2H1BindingDescriptor binding = payload.Bindings[i];
                if (binding == null || !binding.IsValid || !bindingIds.Add(binding.StableIdentity) ||
                    !textureIds.Contains(binding.TextureStableIdentity) ||
                    binding.IndexStart + binding.IndexCount > payload.Geometry.IndexCount)
                    return Fail("Prepared binding descriptor is invalid or outside the geometry index range.", out error);
                for (int index = binding.IndexStart; index < binding.IndexStart + binding.IndexCount; index++)
                {
                    if (usedIndices[index])
                        return Fail("Prepared binding ranges overlap.", out error);
                    usedIndices[index] = true;
                    int vertex = payload.Geometry.Indices[index];
                    if (vertex < 0 || vertex >= payload.Geometry.VertexCount)
                        return Fail("Prepared geometry contains an out-of-range index.", out error);
                }
                bindingTriangleCounts[binding.StableIdentity] = binding.IndexCount / 3;
            }
            for (int i = 0; i < usedIndices.Length; i++)
                if (!usedIndices[i])
                    return Fail("Prepared binding table does not cover the complete index buffer.", out error);

            HashSet<string> triangleIds = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, int> coverageCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < payload.Geometry.TriangleCoverage.Length; i++)
            {
                PortableRuntimeV2H1TriangleCoverage coverage = payload.Geometry.TriangleCoverage[i];
                if (!coverage.IsValid || !triangleIds.Add(coverage.SourceTriangleIdentity) ||
                    !bindingIds.Contains(coverage.BindingStableIdentity))
                    return Fail("Prepared source triangle coverage is invalid or duplicated.", out error);
                int count;
                coverageCounts.TryGetValue(coverage.BindingStableIdentity, out count);
                coverageCounts[coverage.BindingStableIdentity] = count + 1;
            }
            foreach (KeyValuePair<string, int> pair in bindingTriangleCounts)
            {
                int coverageCount;
                if (!coverageCounts.TryGetValue(pair.Key, out coverageCount) || coverageCount != pair.Value)
                    return Fail("Prepared binding triangle coverage does not reconcile.", out error);
            }
            for (int i = 0; i < payload.Geometry.Vertices.Length; i++)
            {
                if (!PortableRuntimeV2Bounds.IsFinite(payload.Geometry.Vertices[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(payload.Geometry.Normals[i]) ||
                    !PortableRuntimeV2Bounds.IsFinite(payload.Geometry.UVs[i]) ||
                    !payload.Geometry.LocalBounds.Contains(payload.Geometry.Vertices[i], 0.0001f))
                    return Fail("Prepared geometry contains a non-finite or out-of-bounds attribute.", out error);
            }
            return true;
        }

        private void AcquireTexture(
            PortableRuntimeV2H1PreparedTexture prepared,
            List<LeasePart> parts)
        {
            string identity = prepared.Identity.StableIdentity;
            ManagedTexture managed;
            if (!textures.TryGetValue(identity, out managed))
            {
                managed = new ManagedTexture
                {
                    Identity = prepared.Identity,
                    Texture = prepared.Texture,
                    AccountedBytes = prepared.AccountedBytes,
                };
                textures.Add(identity, managed);
            }
            else
            {
                if (!managed.Identity.Equals(prepared.Identity) || managed.Texture != prepared.Texture)
                    throw new InvalidOperationException("Complete immutable texture identity did not match the active resource.");
            }

            PortableRuntimeV2ResourceLease lease = ownership.Acquire(
                prepared.Identity.ResourceKey,
                PortableRuntimeV2ResourceCategory.Texture,
                PortableRuntimeV2ResourceOwner.SharedImmutable,
                prepared.AccountedBytes);
            managed.ReferenceCount++;
            parts.Add(new LeasePart
            {
                Kind = LeasePartKind.Texture,
                StableIdentity = identity,
                Lease = lease,
            });

            if (prepared.MetadataBytes > 0)
            {
                AcquireBinding(
                    identity + "/metadata",
                    prepared.MetadataBytes,
                    PortableRuntimeV2ResourceOwner.SharedImmutable,
                    true,
                    parts);
            }
        }

        private Mesh AcquireMesh(
            PortableRuntimeV2ExteriorH1PreparedPayload payload,
            string stableIdentity,
            List<LeasePart> parts)
        {
            ManagedMesh managed;
            if (!meshes.TryGetValue(stableIdentity, out managed))
            {
                Mesh mesh = CreateMesh(payload);
                managed = new ManagedMesh
                {
                    StableIdentity = stableIdentity,
                    Mesh = mesh,
                    VertexCount = payload.Geometry.VertexCount,
                    IndexCount = payload.Geometry.IndexCount,
                    VertexBytes = payload.Geometry.VertexBytes,
                };
                meshes.Add(stableIdentity, managed);
            }

            PortableRuntimeV2ResourceLease lease = ownership.Acquire(
                PortableRuntimeV2ResourceKey.FromStableString(stableIdentity),
                PortableRuntimeV2ResourceCategory.Mesh,
                PortableRuntimeV2ResourceOwner.ForGeneration(
                    payload.Token.GenerationToken.WorldGenerationId),
                payload.Geometry.GeometryBytes);
            managed.ReferenceCount++;
            parts.Add(new LeasePart
            {
                Kind = LeasePartKind.Mesh,
                StableIdentity = stableIdentity,
                Lease = lease,
            });
            return managed.Mesh;
        }

        private void AcquireBinding(
            string stableIdentity,
            long bytes,
            PortableRuntimeV2ResourceOwner owner,
            bool shared,
            List<LeasePart> parts)
        {
            ManagedBinding managed;
            if (!bindings.TryGetValue(stableIdentity, out managed))
            {
                managed = new ManagedBinding
                {
                    StableIdentity = stableIdentity,
                    AccountedBytes = bytes,
                    Shared = shared,
                };
                bindings.Add(stableIdentity, managed);
            }
            else if (managed.AccountedBytes != bytes || managed.Shared != shared)
            {
                throw new InvalidOperationException("Binding metadata identity or byte count changed while leased.");
            }

            PortableRuntimeV2ResourceLease lease = ownership.Acquire(
                PortableRuntimeV2ResourceKey.FromStableString(stableIdentity),
                PortableRuntimeV2ResourceCategory.Binding,
                owner,
                bytes);
            managed.ReferenceCount++;
            parts.Add(new LeasePart
            {
                Kind = LeasePartKind.Binding,
                StableIdentity = stableIdentity,
                Lease = lease,
            });
        }

        private Mesh CreateMesh(PortableRuntimeV2ExteriorH1PreparedPayload payload)
        {
            PortableRuntimeV2H1PreparedGeometry geometry = payload.Geometry;
            Mesh mesh = new Mesh
            {
                name = "PortableRuntimeV2.R3A.Shadow." + payload.BlockName,
                indexFormat = IndexFormat.UInt16,
                vertices = geometry.Vertices,
                normals = geometry.Normals,
                uv = geometry.UVs,
                bounds = geometry.LocalBounds.ToUnityBounds(),
                subMeshCount = payload.Bindings.Count,
            };
            if (geometry.HasAtlasAddressingMetadata)
            {
                List<Vector4> packedAtlasRects = new List<Vector4>(geometry.VertexCount);
                for (int i = 0; i < geometry.VertexCount; i++)
                    packedAtlasRects.Add(
                        PortableRuntimeV2H1PreparedGeometry.PackAtlasRectAndWrapMode(
                            geometry.AtlasRects[i],
                            geometry.WrapModes[i]));
                mesh.SetUVs(1, packedAtlasRects);
            }
            for (int i = 0; i < payload.Bindings.Count; i++)
            {
                PortableRuntimeV2H1BindingDescriptor binding = payload.Bindings[i];
                int[] indices = new int[binding.IndexCount];
                Array.Copy(geometry.Indices, binding.IndexStart, indices, 0, binding.IndexCount);
                mesh.SetIndices(indices, MeshTopology.Triangles, i, false);
            }
            mesh.bounds = geometry.LocalBounds.ToUnityBounds();
            return mesh;
        }

        private void ReleaseParts(List<LeasePart> parts)
        {
            if (parts == null)
                return;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                LeasePart part = parts[i];
                ownership.Release(part.Lease);
                switch (part.Kind)
                {
                    case LeasePartKind.Texture:
                        ReleaseTexture(part.StableIdentity);
                        break;
                    case LeasePartKind.Mesh:
                        ReleaseMesh(part.StableIdentity);
                        break;
                    case LeasePartKind.Binding:
                        ReleaseBinding(part.StableIdentity);
                        break;
                }
            }
            parts.Clear();
        }

        private void ReleaseTexture(string stableIdentity)
        {
            ManagedTexture managed = textures[stableIdentity];
            managed.ReferenceCount--;
            if (managed.ReferenceCount != 0)
                return;
            DestroyUnityObject(managed.Texture);
            textures.Remove(stableIdentity);
        }

        private void ReleaseMesh(string stableIdentity)
        {
            ManagedMesh managed = meshes[stableIdentity];
            managed.ReferenceCount--;
            if (managed.ReferenceCount != 0)
                return;
            DestroyUnityObject(managed.Mesh);
            meshes.Remove(stableIdentity);
        }

        private void ReleaseBinding(string stableIdentity)
        {
            ManagedBinding managed = bindings[stableIdentity];
            managed.ReferenceCount--;
            if (managed.ReferenceCount == 0)
                bindings.Remove(stableIdentity);
        }

        private void ReleasePartsSafely(List<LeasePart> parts)
        {
            try
            {
                ReleaseParts(parts);
            }
            catch (Exception)
            {
                // Preserve fail-closed stock authority while surfacing the
                // original preparation failure to the caller.
            }
        }

        private string BuildMeshIdentity(PortableRuntimeV2ExteriorH1PreparedPayload payload)
        {
            return string.Format(
                "T2/H1/Mesh/{0}/world={1}/content={2}/geometry={3}",
                payload.RmbIdentity,
                payload.Token.GenerationToken.WorldGenerationId.Value,
                payload.Token.ContentRevision.Value,
                payload.Geometry.GeometryIdentity);
        }

        private string FirstQueuedKey()
        {
            foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayloadRequest> pair in queuedDemands)
                return pair.Key;
            throw new InvalidOperationException("The shadow demand queue was unexpectedly empty.");
        }

        private ulong NextLeaseId()
        {
            if (nextLeaseId == 0)
                throw new InvalidOperationException("D-R3A shadow lease ID overflowed.");
            ulong value = nextLeaseId;
            nextLeaseId++;
            return value;
        }

        private static void DestroyUnityObject(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }

        private static int FailCount(string message, out string error)
        {
            error = message;
            return 0;
        }
    }
}
