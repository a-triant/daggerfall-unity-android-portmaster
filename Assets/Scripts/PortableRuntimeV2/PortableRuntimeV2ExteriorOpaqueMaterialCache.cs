using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Immutable H1 material identity. It pins the selected M1 or RK3326
    /// shader variant together with the content token and complete texture
    /// identity; payload and texture ownership remain separate lifetimes.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorOpaqueMaterialIdentity :
        IEquatable<PortableRuntimeV2ExteriorOpaqueMaterialIdentity>
    {
        private readonly string stableIdentity;
        private readonly string shaderName;
        private readonly string shaderSemanticVersion;
        private readonly PortableRuntimeV2ExteriorSeason effectiveSeason;
        private readonly PortableRuntimeV2ExteriorVisualContentRevision contentRevision;
        private readonly PortableRuntimeV2H1TextureIdentity textureIdentity;

        internal PortableRuntimeV2ExteriorOpaqueMaterialIdentity(
            string stableIdentity,
            string shaderName,
            string shaderSemanticVersion,
            PortableRuntimeV2ExteriorSeason effectiveSeason,
            PortableRuntimeV2ExteriorVisualContentRevision contentRevision,
            PortableRuntimeV2H1TextureIdentity textureIdentity)
        {
            this.stableIdentity = stableIdentity;
            this.shaderName = shaderName;
            this.shaderSemanticVersion = shaderSemanticVersion;
            this.effectiveSeason = effectiveSeason;
            this.contentRevision = contentRevision;
            this.textureIdentity = textureIdentity;
        }

        public string StableIdentity
        {
            get { return stableIdentity; }
        }

        public string ShaderName
        {
            get { return shaderName; }
        }

        public string ShaderSemanticVersion
        {
            get { return shaderSemanticVersion; }
        }

        public PortableRuntimeV2ExteriorSeason EffectiveSeason
        {
            get { return effectiveSeason; }
        }

        public PortableRuntimeV2ExteriorVisualContentRevision ContentRevision
        {
            get { return contentRevision; }
        }

        public PortableRuntimeV2H1TextureIdentity TextureIdentity
        {
            get { return textureIdentity; }
        }

        public PortableRuntimeV2ResourceKey ResourceKey
        {
            get { return PortableRuntimeV2ResourceKey.FromStableString(stableIdentity); }
        }

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(stableIdentity) &&
                    !string.IsNullOrEmpty(shaderName) &&
                    !string.IsNullOrEmpty(shaderSemanticVersion) &&
                    effectiveSeason != PortableRuntimeV2ExteriorSeason.Unknown &&
                    contentRevision.IsValid && textureIdentity.IsValid;
            }
        }

        public bool Equals(PortableRuntimeV2ExteriorOpaqueMaterialIdentity other)
        {
            return string.Equals(stableIdentity, other.stableIdentity, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ExteriorOpaqueMaterialIdentity &&
                Equals((PortableRuntimeV2ExteriorOpaqueMaterialIdentity)obj);
        }

        public override int GetHashCode()
        {
            return stableIdentity == null ? 0 : stableIdentity.GetHashCode();
        }

        public static bool operator ==(
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity left,
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity left,
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity right)
        {
            return !left.Equals(right);
        }
    }

    /// <summary>
    /// Single source of truth for the ordinary opaque H1 material
    /// configuration. M1 values remain the default on other profiles. This
    /// helper is runtime-safe and never creates a
    /// renderer, GameObject, camera, or command buffer.
    /// </summary>
    public static class PortableRuntimeV2ExteriorOpaqueMaterialContract
    {
        public const string ShaderName = "PortableRuntimeV2/ExteriorOpaque";
        public const string ShaderSemanticVersion = "ExteriorOpaque.M1.v1";
        public const string RK3326ShaderSemanticVersion = "ExteriorOpaque.RK3326.H1.v1";
        public const string RenderTypeTag = "Opaque";
        public const int RenderQueue = 2000;
        public const float StockSmoothness = 0f;

        public static readonly Color StockColor = Color.white;
        public static readonly Color StockSpecColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        public static readonly Vector2 MainTextureScale = Vector2.one;
        public static readonly Vector2 MainTextureOffset = Vector2.zero;

        public static PortableRuntimeV2ExteriorOpaqueMaterialIdentity CreateIdentity(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2H1TextureIdentity textureIdentity)
        {
            return CreateIdentity(token, textureIdentity, PortableRuntimeV2RK3326Profile.IsActive);
        }

        public static PortableRuntimeV2ExteriorOpaqueMaterialIdentity CreateIdentity(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2H1TextureIdentity textureIdentity,
            bool useRK3326Profile)
        {
            if (!token.IsValid)
                throw new ArgumentException("A material identity requires a valid exterior content token.", "token");
            if (!textureIdentity.IsValid)
                throw new ArgumentException("A material identity requires a valid texture identity.", "textureIdentity");

            string selectedShaderName = PortableRuntimeV2RK3326Profile.GetExteriorH1ShaderName(useRK3326Profile);
            string selectedSemanticVersion = PortableRuntimeV2RK3326Profile.GetExteriorH1ShaderSemanticVersion(
                useRK3326Profile);
            StringBuilder stable = new StringBuilder(512);
            AppendString(stable, selectedShaderName);
            AppendString(stable, selectedSemanticVersion);
            AppendInt(stable, (int)token.EffectiveSeason);
            AppendUInt64(stable, token.ContentRevision.Value);
            AppendString(stable, textureIdentity.StableIdentity);
            AppendInt(stable, (int)textureIdentity.Representation);
            AppendInt(stable, textureIdentity.Width);
            AppendInt(stable, textureIdentity.Height);
            AppendInt(stable, textureIdentity.MipmapCount);
            AppendInt(stable, (int)textureIdentity.WrapMode);
            AppendInt(stable, (int)textureIdentity.FilterMode);
            AppendInt(stable, textureIdentity.IsSrgb ? 1 : 0);
            AppendUInt64(stable, textureIdentity.ContentHash);
            AppendColor(stable, StockColor);
            AppendColor(stable, StockSpecColor);
            AppendFloat(stable, StockSmoothness);
            AppendVector2(stable, MainTextureScale);
            AppendVector2(stable, MainTextureOffset);
            AppendInt(stable, RenderQueue);
            AppendString(stable, RenderTypeTag);
            return new PortableRuntimeV2ExteriorOpaqueMaterialIdentity(
                stable.ToString(),
                selectedShaderName,
                selectedSemanticVersion,
                token.EffectiveSeason,
                token.ContentRevision,
                textureIdentity);
        }

        public static void ConfigureMaterial(
            Material material,
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity,
            Texture2D texture)
        {
            if (material == null)
                throw new ArgumentNullException("material");
            ValidateTextureIdentity(identity, texture);
            if (material.shader == null || !string.Equals(material.shader.name, identity.ShaderName, StringComparison.Ordinal))
                throw new InvalidOperationException("The H1 material does not use the shader pinned by its immutable identity.");
            if (!string.Equals(identity.ShaderName, ShaderName, StringComparison.Ordinal) &&
                !string.Equals(identity.ShaderName, PortableRuntimeV2RK3326Profile.ExteriorH1ShaderName, StringComparison.Ordinal))
                throw new InvalidOperationException("The H1 material identity selected an unsupported shader.");
            if (!material.HasProperty("_Color") || !material.HasProperty("_SpecColor") ||
                !material.HasProperty("_MainTex") || !material.HasProperty("_UseAtlasAddressing"))
                throw new InvalidOperationException("The H1 shader is missing a required material property.");

            material.mainTexture = texture;
            material.color = StockColor;
            material.SetColor("_SpecColor", StockSpecColor);
            material.SetTextureScale("_MainTex", MainTextureScale);
            material.SetTextureOffset("_MainTex", MainTextureOffset);
            material.SetFloat("_UseAtlasAddressing", 1f);
            material.shaderKeywords = new string[0];
            material.renderQueue = RenderQueue;
            material.enableInstancing = false;
            material.hideFlags = HideFlags.HideAndDontSave;

            if (material.mainTexture != texture || material.color != StockColor ||
                material.GetColor("_SpecColor") != StockSpecColor ||
                material.GetTextureScale("_MainTex") != MainTextureScale ||
                material.GetTextureOffset("_MainTex") != MainTextureOffset ||
                material.GetFloat("_UseAtlasAddressing") != 1f ||
                material.renderQueue != RenderQueue ||
                material.shaderKeywords == null || material.shaderKeywords.Length != 0 ||
                !string.Equals(material.GetTag("RenderType", false, string.Empty), RenderTypeTag, StringComparison.Ordinal))
                throw new InvalidOperationException("The H1 material did not retain its exact audited state.");
        }

        public static void ValidateTextureIdentity(
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity,
            Texture2D texture)
        {
            if (!identity.IsValid)
                throw new ArgumentException("The H1 material identity is invalid.", "identity");
            if (texture == null)
                throw new ArgumentNullException("texture");
            PortableRuntimeV2H1TextureIdentity textureIdentity = identity.TextureIdentity;
            if (texture.width != textureIdentity.Width || texture.height != textureIdentity.Height ||
                texture.mipmapCount != textureIdentity.MipmapCount ||
                texture.wrapMode != textureIdentity.WrapMode || texture.filterMode != textureIdentity.FilterMode)
                throw new InvalidOperationException("The Unity texture does not match the complete H1 texture identity.");
        }

        private static void AppendString(StringBuilder builder, string value)
        {
            string safe = value ?? string.Empty;
            builder.Append(safe.Length.ToString(CultureInfo.InvariantCulture));
            builder.Append(':');
            builder.Append(safe);
            builder.Append('|');
        }

        private static void AppendInt(StringBuilder builder, int value)
        {
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
            builder.Append('|');
        }

        private static void AppendUInt64(StringBuilder builder, ulong value)
        {
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
            builder.Append('|');
        }

        private static void AppendFloat(StringBuilder builder, float value)
        {
            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
            builder.Append('|');
        }

        private static void AppendColor(StringBuilder builder, Color value)
        {
            AppendFloat(builder, value.r);
            AppendFloat(builder, value.g);
            AppendFloat(builder, value.b);
            AppendFloat(builder, value.a);
        }

        private static void AppendVector2(StringBuilder builder, Vector2 value)
        {
            AppendFloat(builder, value.x);
            AppendFloat(builder, value.y);
        }
    }

    /// <summary>
    /// A balanced lease for one H1 material occurrence. Many binding
    /// occurrences may point at one shared immutable Material object.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorOpaqueMaterialLease : IDisposable
    {
        private readonly PortableRuntimeV2ExteriorOpaqueMaterialCache cache;
        private readonly ulong leaseId;
        private bool released;

        internal PortableRuntimeV2ExteriorOpaqueMaterialLease(
            PortableRuntimeV2ExteriorOpaqueMaterialCache cache,
            ulong leaseId,
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity,
            Material material,
            PortableRuntimeV2ResourceLease ownershipLease)
        {
            this.cache = cache;
            this.leaseId = leaseId;
            Identity = identity;
            Material = material;
            OwnershipLease = ownershipLease;
        }

        internal ulong LeaseId
        {
            get { return leaseId; }
        }

        internal PortableRuntimeV2ResourceLease OwnershipLease { get; private set; }

        public PortableRuntimeV2ExteriorOpaqueMaterialIdentity Identity { get; private set; }
        public Material Material { get; private set; }

        public bool IsValid
        {
            get { return !released && leaseId != 0 && Material != null; }
        }

        public void Dispose()
        {
            if (released)
                return;
            released = true;
            cache.Release(this);
        }

        internal void MarkReleased()
        {
            released = true;
        }
    }

    /// <summary>
    /// Bounded H1 material cache. It owns only Materials created by this cache;
    /// D-R3A owns the Mesh and Texture2D lifetimes independently.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorOpaqueMaterialCache : IDisposable
    {
        private sealed class ManagedMaterial
        {
            public PortableRuntimeV2ExteriorOpaqueMaterialIdentity Identity;
            public Material Material;
            public int ActiveLeaseCount;
        }

        private readonly PortableRuntimeV2OwnershipRegistry ownership =
            new PortableRuntimeV2OwnershipRegistry();
        private readonly Dictionary<string, ManagedMaterial> materials =
            new Dictionary<string, ManagedMaterial>(StringComparer.Ordinal);
        private readonly Dictionary<ulong, PortableRuntimeV2ExteriorOpaqueMaterialLease> activeLeases =
            new Dictionary<ulong, PortableRuntimeV2ExteriorOpaqueMaterialLease>();
        private ulong nextLeaseId = 1;
        private bool disposed;

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public int MaterialCount
        {
            get { return materials.Count; }
        }

        public int ActiveLeaseCount
        {
            get { return activeLeases.Count; }
        }

        public long LogicalMaterialBytes
        {
            get { return 0L; }
        }

        public PortableRuntimeV2ExteriorOpaqueMaterialLease Acquire(
            PortableRuntimeV2ExteriorOpaqueMaterialIdentity identity,
            Texture2D texture)
        {
            if (disposed)
                throw new ObjectDisposedException("PortableRuntimeV2ExteriorOpaqueMaterialCache");
            PortableRuntimeV2ExteriorOpaqueMaterialContract.ValidateTextureIdentity(identity, texture);

            ManagedMaterial managed = null;
            bool created = false;
            PortableRuntimeV2ResourceLease ownershipLease = default(PortableRuntimeV2ResourceLease);
            try
            {
                if (!materials.TryGetValue(identity.StableIdentity, out managed))
                {
                    Shader shader = Shader.Find(identity.ShaderName);
                    if (shader == null)
                        throw new InvalidOperationException("The shader pinned by the H1 material identity could not be found.");
                    Material material = new Material(shader)
                    {
                        name = "PortableRuntimeV2.DR4B." + identity.ShaderSemanticVersion + "." + identity.ResourceKey.ToString(),
                    };
                    try
                    {
                        PortableRuntimeV2ExteriorOpaqueMaterialContract.ConfigureMaterial(material, identity, texture);
                    }
                    catch
                    {
                        /* ConfigureMaterial throws on a shader/property/state
                         * mismatch before `managed` exists, so the catch below
                         * cannot see this instance. */
                        DestroyUnityObject(material);
                        throw;
                    }
                    managed = new ManagedMaterial
                    {
                        Identity = identity,
                        Material = material,
                        ActiveLeaseCount = 0,
                    };
                    materials.Add(identity.StableIdentity, managed);
                    created = true;
                }
                else if (managed.Identity != identity || managed.Material == null ||
                    managed.Material.mainTexture != texture)
                {
                    throw new InvalidOperationException("An H1 material key was reused with a different complete identity or texture object.");
                }

                ownershipLease = ownership.Acquire(
                    identity.ResourceKey,
                    PortableRuntimeV2ResourceCategory.Material,
                    PortableRuntimeV2ResourceOwner.SharedImmutable,
                    0L);
                ulong leaseId = NextLeaseId();
                PortableRuntimeV2ExteriorOpaqueMaterialLease lease =
                    new PortableRuntimeV2ExteriorOpaqueMaterialLease(
                        this,
                        leaseId,
                        identity,
                        managed.Material,
                        ownershipLease);
                activeLeases.Add(leaseId, lease);
                managed.ActiveLeaseCount++;
                return lease;
            }
            catch
            {
                if (ownershipLease.IsValid)
                    ownership.Release(ownershipLease);
                if (created)
                {
                    materials.Remove(identity.StableIdentity);
                    DestroyUnityObject(managed.Material);
                }
                throw;
            }
        }

        public IReadOnlyList<Material> CaptureMaterials()
        {
            List<Material> result = new List<Material>(materials.Count);
            foreach (KeyValuePair<string, ManagedMaterial> pair in materials)
                if (pair.Value != null && pair.Value.Material != null)
                    result.Add(pair.Value.Material);
            return result;
        }

        public PortableRuntimeV2OwnershipSnapshot CaptureOwnershipSnapshot()
        {
            return ownership.CaptureAllSnapshot(WorldGenerationId.Invalid);
        }

        internal void Release(PortableRuntimeV2ExteriorOpaqueMaterialLease lease)
        {
            if (lease == null || lease.LeaseId == 0)
                throw new InvalidOperationException("Cannot release an invalid M1 material lease.");
            PortableRuntimeV2ExteriorOpaqueMaterialLease active;
            if (!activeLeases.TryGetValue(lease.LeaseId, out active) || active != lease)
                throw new InvalidOperationException("The M1 material lease was already released or is unknown.");
            ManagedMaterial managed;
            if (!materials.TryGetValue(lease.Identity.StableIdentity, out managed) || managed == null)
                throw new InvalidOperationException("The M1 material cache is missing a leased material entry.");

            ownership.Release(lease.OwnershipLease);
            activeLeases.Remove(lease.LeaseId);
            managed.ActiveLeaseCount--;
            lease.MarkReleased();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            List<ulong> ids = new List<ulong>(activeLeases.Keys);
            for (int i = 0; i < ids.Count; i++)
            {
                PortableRuntimeV2ExteriorOpaqueMaterialLease lease = activeLeases[ids[i]];
                lease.Dispose();
            }

            foreach (KeyValuePair<string, ManagedMaterial> pair in materials)
                if (pair.Value != null)
                    DestroyUnityObject(pair.Value.Material);
            materials.Clear();
            activeLeases.Clear();
            disposed = true;
        }

        private ulong NextLeaseId()
        {
            if (nextLeaseId == 0)
                throw new InvalidOperationException("The M1 material lease ID overflowed.");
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
    }
}
