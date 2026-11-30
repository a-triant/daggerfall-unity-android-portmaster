using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Immutable copy of the D-R3H coverage facts carried with one Full-RMB
    /// submission packet. It is intentionally separate from the mutable source
    /// payload object and never grants collision or semantic authority.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorSubmissionCoverage
    {
        public string PolicyName { get; private set; }
        public int PageCap { get; private set; }
        public bool OwnershipExact { get; private set; }
        public int StockCandidateBucketCount { get; private set; }
        public int CandidateUnitCount { get; private set; }
        public long CandidateTriangleCount { get; private set; }
        public string SemanticAuthority { get; private set; }
        public string CollisionAuthority { get; private set; }
        public bool IncludesMisc3dObjectRecords { get; private set; }
        public bool IncludesDoorParentOrdinaryUnits { get; private set; }
        public bool ExcludesStandaloneCityGates { get; private set; }
        public bool ExcludesStandaloneBulletinBoards { get; private set; }
        public bool ExcludesCustomReplacementSpecials { get; private set; }
        public int PartialSuppressionCredit { get; private set; }

        public bool IsValidFullManifest
        {
            get
            {
                return string.Equals(PolicyName, PortableRuntimeV2H1CoverageManifest.Policy2Name, StringComparison.Ordinal) &&
                    PageCap == 512 && OwnershipExact && StockCandidateBucketCount > 0 &&
                    CandidateUnitCount > 0 && CandidateTriangleCount > 0 &&
                    string.Equals(SemanticAuthority, "Legacy", StringComparison.Ordinal) &&
                    string.Equals(CollisionAuthority, "Legacy", StringComparison.Ordinal) &&
                    IncludesMisc3dObjectRecords && IncludesDoorParentOrdinaryUnits &&
                    ExcludesStandaloneCityGates && ExcludesStandaloneBulletinBoards &&
                    ExcludesCustomReplacementSpecials && PartialSuppressionCredit == 0;
            }
        }

        public PortableRuntimeV2ExteriorSubmissionCoverage(
            PortableRuntimeV2H1CoverageManifest source)
        {
            if (source == null)
                throw new ArgumentNullException("source");
            PolicyName = source.PolicyName;
            PageCap = source.PageCap;
            OwnershipExact = source.OwnershipExact;
            StockCandidateBucketCount = source.StockCandidateBucketCount;
            CandidateUnitCount = source.CandidateUnitCount;
            CandidateTriangleCount = source.CandidateTriangleCount;
            SemanticAuthority = source.SemanticAuthority;
            CollisionAuthority = source.CollisionAuthority;
            IncludesMisc3dObjectRecords = source.IncludesMisc3dObjectRecords;
            IncludesDoorParentOrdinaryUnits = source.IncludesDoorParentOrdinaryUnits;
            ExcludesStandaloneCityGates = source.ExcludesStandaloneCityGates;
            ExcludesStandaloneBulletinBoards = source.ExcludesStandaloneBulletinBoards;
            ExcludesCustomReplacementSpecials = source.ExcludesCustomReplacementSpecials;
            PartialSuppressionCredit = source.PartialSuppressionCredit;
        }
    }

    /// <summary>
    /// One immutable binding occurrence. The Mesh and Material are references
    /// to already-owned resources; this value does not own or destroy either.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorSubmissionBinding
    {
        public int SubmeshIndex { get; private set; }
        public string BindingStableIdentity { get; private set; }
        public PortableRuntimeV2H1BindingRepresentation Representation { get; private set; }
        public string TextureStableIdentity { get; private set; }
        public PortableRuntimeV2H1BindingRepresentation TextureRepresentation { get; private set; }
        public string SourceMaterialIdentity { get; private set; }
        public int IndexStart { get; private set; }
        public int IndexCount { get; private set; }
        public int SourceTriangleCount { get; private set; }
        public Material Material { get; private set; }
        public PortableRuntimeV2ExteriorOpaqueMaterialIdentity MaterialIdentity { get; private set; }

        public PortableRuntimeV2ExteriorSubmissionBinding(
            int submeshIndex,
            PortableRuntimeV2H1BindingDescriptor descriptor,
            PortableRuntimeV2H1TextureIdentity textureIdentity,
            PortableRuntimeV2ExteriorOpaqueMaterialLease materialLease)
        {
            if (descriptor == null || !descriptor.IsValid)
                throw new ArgumentException("A submission binding requires a valid H1 binding descriptor.", "descriptor");
            if (!textureIdentity.IsValid || !string.Equals(descriptor.TextureStableIdentity, textureIdentity.StableIdentity, StringComparison.Ordinal))
                throw new ArgumentException("A submission binding texture identity does not match its descriptor.", "textureIdentity");
            if (materialLease == null || !materialLease.IsValid || materialLease.Material == null)
                throw new ArgumentException("A submission binding requires a live M1 material lease.", "materialLease");

            SubmeshIndex = submeshIndex;
            BindingStableIdentity = descriptor.StableIdentity;
            Representation = descriptor.Representation;
            TextureStableIdentity = descriptor.TextureStableIdentity;
            TextureRepresentation = textureIdentity.Representation;
            SourceMaterialIdentity = descriptor.SourceMaterialIdentity ?? string.Empty;
            IndexStart = descriptor.IndexStart;
            IndexCount = descriptor.IndexCount;
            SourceTriangleCount = descriptor.SourceTriangleCount;
            Material = materialLease.Material;
            MaterialIdentity = materialLease.Identity;
        }
    }

    /// <summary>
    /// Renderer-independent immutable packet for one Full RMB. It contains
    /// enough data for a future renderer boundary but has no draw method and
    /// does not own the Mesh, Texture2D, or Material resources.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorSubmissionPacket
    {
        private readonly ReadOnlyCollection<PortableRuntimeV2ExteriorSubmissionBinding> bindings;

        public string RmbIdentity { get; private set; }
        public string BlockName { get; private set; }
        public int LayoutX { get; private set; }
        public int LayoutY { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentToken Token { get; private set; }
        public WorldGenerationId WorldGenerationId { get; private set; }
        public VisibilityRevision VisibilityRevision { get; private set; }
        public PortableRuntimeV2ExteriorVisualContentRevision ExteriorVisualContentRevision { get; private set; }
        public Mesh ShadowMesh { get; private set; }
        public Matrix4x4 RmbLocalToLocationMatrix { get; private set; }
        public PortableRuntimeV2Bounds LocalBounds { get; private set; }
        public int SubmeshCount { get; private set; }
        public PortableRuntimeV2ExteriorSubmissionCoverage Coverage { get; private set; }
        public string LegacyCollisionAuthority { get; private set; }
        public string LegacySemanticAuthority { get; private set; }
        public IReadOnlyList<PortableRuntimeV2ExteriorSubmissionBinding> Bindings
        {
            get { return bindings; }
        }

        public PortableRuntimeV2ExteriorSubmissionPacket(
            PortableRuntimeV2ExteriorH1PreparedPayload payload,
            Mesh shadowMesh,
            IReadOnlyList<PortableRuntimeV2ExteriorSubmissionBinding> bindingOccurrences)
        {
            if (payload == null || !payload.IsValid)
                throw new ArgumentException("A submission packet requires a valid Full H1 payload.", "payload");
            if (shadowMesh == null)
                throw new ArgumentNullException("shadowMesh");
            if (bindingOccurrences == null || bindingOccurrences.Count != payload.Bindings.Count)
                throw new ArgumentException("A submission packet binding list must match the payload binding count.", "bindingOccurrences");
            if (!PortableRuntimeV2Bounds.IsFinite(payload.RmbLocalToLocationMatrix))
                throw new ArgumentException("A submission packet requires a finite placement matrix.", "payload");

            List<PortableRuntimeV2ExteriorSubmissionBinding> copy =
                new List<PortableRuntimeV2ExteriorSubmissionBinding>(bindingOccurrences.Count);
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < bindingOccurrences.Count; i++)
            {
                PortableRuntimeV2ExteriorSubmissionBinding binding = bindingOccurrences[i];
                if (binding == null || binding.SubmeshIndex != i || binding.Material == null ||
                    !binding.MaterialIdentity.IsValid || !identities.Add(binding.BindingStableIdentity))
                    throw new ArgumentException("A submission packet binding occurrence is invalid or duplicated.", "bindingOccurrences");
                copy.Add(binding);
            }
            if (shadowMesh.subMeshCount != copy.Count)
                throw new ArgumentException("The shadow Mesh submesh count does not match the immutable binding table.", "shadowMesh");

            RmbIdentity = payload.RmbIdentity;
            BlockName = payload.BlockName;
            LayoutX = payload.LayoutX;
            LayoutY = payload.LayoutY;
            Token = payload.Token;
            WorldGenerationId = payload.Token.GenerationToken.WorldGenerationId;
            VisibilityRevision = payload.Token.GenerationToken.VisibilityRevision;
            ExteriorVisualContentRevision = payload.Token.ContentRevision;
            ShadowMesh = shadowMesh;
            RmbLocalToLocationMatrix = payload.RmbLocalToLocationMatrix;
            LocalBounds = payload.Geometry.LocalBounds;
            SubmeshCount = shadowMesh.subMeshCount;
            Coverage = new PortableRuntimeV2ExteriorSubmissionCoverage(payload.Coverage);
            LegacyCollisionAuthority = Coverage.CollisionAuthority;
            LegacySemanticAuthority = Coverage.SemanticAuthority;
            bindings = new ReadOnlyCollection<PortableRuntimeV2ExteriorSubmissionBinding>(copy);
        }
    }

    /// <summary>
    /// Owns a complete immutable Full-30 packet set and the 123 balanced M1
    /// material leases. Disposal deliberately clears packet references before
    /// releasing Materials; the caller then retires D-R3A textures/meshes.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorSubmissionPacketSet : IDisposable
    {
        private readonly List<PortableRuntimeV2ExteriorSubmissionPacket> packets;
        private readonly List<PortableRuntimeV2ExteriorOpaqueMaterialLease> materialLeases;
        private bool disposed;

        internal PortableRuntimeV2ExteriorSubmissionPacketSet(
            List<PortableRuntimeV2ExteriorSubmissionPacket> packets,
            List<PortableRuntimeV2ExteriorOpaqueMaterialLease> materialLeases)
        {
            this.packets = packets;
            this.materialLeases = materialLeases;
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorSubmissionPacket> Packets
        {
            get { return packets.AsReadOnly(); }
        }

        public int PacketCount
        {
            get { return packets.Count; }
        }

        public int MaterialLeaseCount
        {
            get { return materialLeases.Count; }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            packets.Clear();
            for (int i = materialLeases.Count - 1; i >= 0; i--)
                materialLeases[i].Dispose();
            materialLeases.Clear();
            disposed = true;
        }
    }

    /// <summary>
    /// Exact D-R3A-to-M1 bridge. It consumes prepared Full payloads and the
    /// existing shadow manager's exact Mesh leases; it never plans or caches a
    /// second copy of exterior content.
    /// </summary>
    public static class PortableRuntimeV2ExteriorSubmissionPacketBuilder
    {
        public static bool TryBuild(
            PortableRuntimeV2ExteriorShadowManager manager,
            IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> payloads,
            PortableRuntimeV2ExteriorOpaqueMaterialCache materialCache,
            out PortableRuntimeV2ExteriorSubmissionPacketSet packetSet,
            out string error)
        {
            packetSet = null;
            error = null;
            if (manager == null)
                return Fail("The submission builder requires the existing D-R3A shadow manager.", out error);
            if (materialCache == null)
                return Fail("The submission builder requires the M1 material cache.", out error);
            if (payloads == null || payloads.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                return Fail("The submission builder requires exactly the authoritative Full-30 payload set.", out error);

            List<PortableRuntimeV2ExteriorH1PreparedPayload> orderedPayloads =
                new List<PortableRuntimeV2ExteriorH1PreparedPayload>(payloads.Count);
            HashSet<string> payloadIdentities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < payloads.Count; i++)
            {
                PortableRuntimeV2ExteriorH1PreparedPayload payload = payloads[i];
                if (payload == null || !payload.IsValid || !payload.Coverage.IsValidFullManifest ||
                    !payloadIdentities.Add(payload.RmbIdentity))
                    return Fail("The submission builder received an invalid, partial, or duplicated Full payload.", out error);
                orderedPayloads.Add(payload);
            }
            orderedPayloads.Sort(delegate(PortableRuntimeV2ExteriorH1PreparedPayload left, PortableRuntimeV2ExteriorH1PreparedPayload right)
            {
                return string.CompareOrdinal(left.RmbIdentity, right.RmbIdentity);
            });

            IReadOnlyList<PortableRuntimeV2ExteriorShadowLease> activeLeases =
                manager.CaptureActiveShadowLeases();
            if (activeLeases == null || activeLeases.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                return Fail("The submission builder requires exactly 30 active D-R3A shadow leases.", out error);
            Dictionary<string, PortableRuntimeV2ExteriorShadowLease> leasesByIdentity =
                new Dictionary<string, PortableRuntimeV2ExteriorShadowLease>(StringComparer.Ordinal);
            for (int i = 0; i < activeLeases.Count; i++)
            {
                PortableRuntimeV2ExteriorShadowLease lease = activeLeases[i];
                if (lease == null || !lease.IsValid || !leasesByIdentity.TryAdd(lease.RmbIdentity, lease))
                    return Fail("The active D-R3A shadow leases are invalid or duplicated.", out error);
            }

            List<PortableRuntimeV2ExteriorSubmissionPacket> packets =
                new List<PortableRuntimeV2ExteriorSubmissionPacket>(orderedPayloads.Count);
            List<PortableRuntimeV2ExteriorOpaqueMaterialLease> materialLeases =
                new List<PortableRuntimeV2ExteriorOpaqueMaterialLease>(PortableRuntimeV2ExteriorH1Contract.FullBindingCount);
            try
            {
                HashSet<string> materialIdentities = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> atlasTextures = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> nativeTextures = new HashSet<string>(StringComparer.Ordinal);
                int totalBindings = 0;
                int atlasBindings = 0;
                int nativeBindings = 0;

                for (int p = 0; p < orderedPayloads.Count; p++)
                {
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = orderedPayloads[p];
                    PortableRuntimeV2ExteriorShadowLease shadowLease;
                    if (!leasesByIdentity.TryGetValue(payload.RmbIdentity, out shadowLease))
                        throw new InvalidOperationException("The active D-R3A lease set is missing Full payload " + payload.RmbIdentity + ".");
                    if (shadowLease.Token != payload.Token || shadowLease.ShadowMesh == null ||
                        shadowLease.ShadowMesh.subMeshCount != payload.Bindings.Count)
                        throw new InvalidOperationException("The active shadow Mesh does not match its exact D-R3A payload binding table.");

                    Dictionary<string, PortableRuntimeV2H1PreparedTexture> textures =
                        new Dictionary<string, PortableRuntimeV2H1PreparedTexture>(StringComparer.Ordinal);
                    for (int t = 0; t < payload.Textures.Count; t++)
                    {
                        PortableRuntimeV2H1PreparedTexture preparedTexture = payload.Textures[t];
                        if (preparedTexture == null || !preparedTexture.IsValid ||
                            !textures.TryAdd(preparedTexture.Identity.StableIdentity, preparedTexture))
                            throw new InvalidOperationException("The Full payload contains an invalid or duplicated prepared texture identity.");
                    }

                    List<PortableRuntimeV2ExteriorSubmissionBinding> bindings =
                        new List<PortableRuntimeV2ExteriorSubmissionBinding>(payload.Bindings.Count);
                    for (int b = 0; b < payload.Bindings.Count; b++)
                    {
                        PortableRuntimeV2H1BindingDescriptor descriptor = payload.Bindings[b];
                        if (descriptor == null || !descriptor.IsValid)
                            throw new InvalidOperationException("The Full payload contains an invalid binding descriptor.");
                        PortableRuntimeV2H1PreparedTexture preparedTexture;
                        if (!textures.TryGetValue(descriptor.TextureStableIdentity, out preparedTexture) ||
                            preparedTexture.Identity.Representation != descriptor.Representation)
                            throw new InvalidOperationException("A Full binding does not resolve to its exact prepared texture identity.");
                        int[] indices = shadowLease.ShadowMesh.GetIndices(b);
                        if (indices == null || indices.Length != descriptor.IndexCount)
                            throw new InvalidOperationException("A shadow Mesh submesh does not match its exact H1 index count.");

                        PortableRuntimeV2ExteriorOpaqueMaterialIdentity materialIdentity =
                            PortableRuntimeV2ExteriorOpaqueMaterialContract.CreateIdentity(
                                payload.Token,
                                preparedTexture.Identity);
                        PortableRuntimeV2ExteriorOpaqueMaterialLease materialLease =
                            materialCache.Acquire(materialIdentity, preparedTexture.Texture);
                        materialLeases.Add(materialLease);
                        bindings.Add(new PortableRuntimeV2ExteriorSubmissionBinding(
                            b,
                            descriptor,
                            preparedTexture.Identity,
                            materialLease));

                        materialIdentities.Add(materialIdentity.StableIdentity);
                        if (descriptor.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                        {
                            atlasBindings++;
                            atlasTextures.Add(preparedTexture.Identity.StableIdentity);
                        }
                        else if (descriptor.Representation == PortableRuntimeV2H1BindingRepresentation.NativeNpot)
                        {
                            nativeBindings++;
                            nativeTextures.Add(preparedTexture.Identity.StableIdentity);
                        }
                        else
                            throw new InvalidOperationException("A Full binding has an unsupported representation.");
                        totalBindings++;
                    }

                    packets.Add(new PortableRuntimeV2ExteriorSubmissionPacket(payload, shadowLease.ShadowMesh, bindings));
                }

                if (totalBindings != PortableRuntimeV2ExteriorH1Contract.FullBindingCount ||
                    atlasBindings != 99 || nativeBindings != 24 || materialIdentities.Count != 15 ||
                    atlasTextures.Count != 14 || nativeTextures.Count != 1 ||
                    packets.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                    throw new InvalidOperationException("The M1 packet census did not reconcile to D-R3H Full30/123/99/24/15.");

                packetSet = new PortableRuntimeV2ExteriorSubmissionPacketSet(packets, materialLeases);
                return true;
            }
            catch (Exception exception)
            {
                for (int i = materialLeases.Count - 1; i >= 0; i--)
                    materialLeases[i].Dispose();
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
