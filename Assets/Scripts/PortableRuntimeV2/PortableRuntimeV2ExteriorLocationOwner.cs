using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Stable key for one exterior location authority owner. ContentIdentityVersion
    /// distinguishes data/replacement epochs inside the same world generation.
    /// </summary>
    [Serializable]
    public struct PortableRuntimeV2ExteriorLocationIdentity : IEquatable<PortableRuntimeV2ExteriorLocationIdentity>
    {
        private readonly ulong worldGenerationId;
        private readonly int mapId;
        private readonly int regionIndex;
        private readonly int locationIndex;
        private readonly ulong contentIdentityVersion;

        public PortableRuntimeV2ExteriorLocationIdentity(
            WorldGenerationId worldGenerationId,
            int mapId,
            int regionIndex,
            int locationIndex,
            ulong contentIdentityVersion)
        {
            if (!worldGenerationId.IsValid)
                throw new ArgumentException("Location identity requires a valid world generation.", "worldGenerationId");
            if (mapId < 0)
                throw new ArgumentOutOfRangeException("mapId");
            if (regionIndex < 0)
                throw new ArgumentOutOfRangeException("regionIndex");
            if (locationIndex < 0)
                throw new ArgumentOutOfRangeException("locationIndex");
            if (contentIdentityVersion == 0)
                throw new ArgumentOutOfRangeException("contentIdentityVersion");

            this.worldGenerationId = worldGenerationId.Value;
            this.mapId = mapId;
            this.regionIndex = regionIndex;
            this.locationIndex = locationIndex;
            this.contentIdentityVersion = contentIdentityVersion;
        }

        public ulong WorldGenerationId { get { return worldGenerationId; } }
        public int MapId { get { return mapId; } }
        public int RegionIndex { get { return regionIndex; } }
        public int LocationIndex { get { return locationIndex; } }
        public ulong ContentIdentityVersion { get { return contentIdentityVersion; } }

        public bool IsValid
        {
            get
            {
                return worldGenerationId != 0 && mapId >= 0 && regionIndex >= 0 &&
                    locationIndex >= 0 && contentIdentityVersion != 0;
            }
        }

        public bool Equals(PortableRuntimeV2ExteriorLocationIdentity other)
        {
            return worldGenerationId == other.worldGenerationId && mapId == other.mapId &&
                regionIndex == other.regionIndex && locationIndex == other.locationIndex &&
                contentIdentityVersion == other.contentIdentityVersion;
        }

        public override bool Equals(object obj)
        {
            return obj is PortableRuntimeV2ExteriorLocationIdentity &&
                Equals((PortableRuntimeV2ExteriorLocationIdentity)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = worldGenerationId.GetHashCode();
                hash = (hash * 397) ^ mapId;
                hash = (hash * 397) ^ regionIndex;
                hash = (hash * 397) ^ locationIndex;
                return (hash * 397) ^ contentIdentityVersion.GetHashCode();
            }
        }

        public override string ToString()
        {
            return string.Format("G{0}:M{1}:R{2}:L{3}:Content{4}",
                worldGenerationId, mapId, regionIndex, locationIndex, contentIdentityVersion);
        }

        public static bool operator ==(
            PortableRuntimeV2ExteriorLocationIdentity left,
            PortableRuntimeV2ExteriorLocationIdentity right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            PortableRuntimeV2ExteriorLocationIdentity left,
            PortableRuntimeV2ExteriorLocationIdentity right)
        {
            return !left.Equals(right);
        }
    }

    public enum PortableRuntimeV2ExteriorLocationOwnerState : byte
    {
        Reserved = 0,
        Prepared = 1,
        Committed = 2,
        Retiring = 3,
        Released = 4,
    }

    /// <summary>
    /// Contract for a fully built replacement bundle. IsCompleteAndValidated
    /// must include all page-compatible visuals and every exact stock fallback;
    /// Dispose must release its resource leases, and AreResourcesReleased must
    /// remain false until Unity/native ownership is actually gone.
    /// </summary>
    public interface IPortableRuntimeV2ExteriorLocationReplacement : IDisposable
    {
        bool IsCompleteAndValidated { get; }
        int PageCount { get; }
        long GeometryMetadataBytes { get; }
        long TextureBytes { get; }
        bool IsReplacementActive { get; }
        bool AreResourcesReleased { get; }
        bool TryEnableReplacement(out string error);
        bool TryDisableReplacement(out string error);
    }

    /// <summary>
    /// Captured stock renderer presentation and enabled state. It never reads
    /// material instances or meshes, and restores the exact captured state.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorLocationStockRendererState
    {
        private readonly MeshRenderer renderer;
        private readonly bool wasEnabled;
        private readonly PortableRuntimeV2ExteriorRendererPresentationState presentation;

        private PortableRuntimeV2ExteriorLocationStockRendererState(
            MeshRenderer renderer,
            bool wasEnabled,
            PortableRuntimeV2ExteriorRendererPresentationState presentation)
        {
            this.renderer = renderer;
            this.wasEnabled = wasEnabled;
            this.presentation = presentation;
        }

        public MeshRenderer Renderer { get { return renderer; } }
        public bool WasEnabled { get { return wasEnabled; } }
        public int RendererInstanceId { get { return renderer != null ? renderer.GetInstanceID() : 0; } }

        public bool IsValid
        {
            get
            {
                return renderer != null && presentation.IsValid && presentation.Matches(renderer);
            }
        }

        public static bool TryCapture(
            MeshRenderer renderer,
            out PortableRuntimeV2ExteriorLocationStockRendererState state,
            out string error)
        {
            state = null;
            error = null;
            if (renderer == null)
                return Fail("Cannot capture a missing stock renderer.", out error);
            try
            {
                state = new PortableRuntimeV2ExteriorLocationStockRendererState(
                    renderer,
                    renderer.enabled,
                    PortableRuntimeV2ExteriorRendererPresentationState.Capture(renderer));
                return state.IsValid || Fail("Captured stock renderer state is invalid.", out error);
            }
            catch (Exception exception)
            {
                return Fail("Stock renderer capture failed: " + exception.GetType().Name, out error);
            }
        }

        public bool MatchesCapturedState
        {
            get
            {
                return renderer != null && renderer.enabled == wasEnabled && presentation.Matches(renderer);
            }
        }

        internal bool TryDisable(out string error)
        {
            error = null;
            if (!IsValid || !wasEnabled)
                return Fail("Stock renderer state is invalid or was not enabled at capture.", out error);
            try
            {
                renderer.enabled = false;
                return !renderer.enabled || Fail("Stock renderer did not disable.", out error);
            }
            catch (Exception exception)
            {
                return Fail("Stock renderer disable failed: " + exception.GetType().Name, out error);
            }
        }

        internal bool TryRestore(out string error)
        {
            error = null;
            if (renderer == null || !presentation.IsValid)
                return Fail("Captured stock renderer no longer exists or its state is invalid.", out error);
            try
            {
                presentation.Apply(renderer);
                renderer.enabled = wasEnabled;
                return MatchesCapturedState || Fail("Stock renderer did not return to its exact captured state.", out error);
            }
            catch (Exception exception)
            {
                return Fail("Stock renderer restore failed: " + exception.GetType().Name, out error);
            }
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    /// <summary>
    /// One explicit owner for one location. It has no gameplay hooks: callers
    /// reserve, prepare, commit, and retire it through this API.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorLocationOwner
    {
        private readonly PortableRuntimeV2ExteriorLocationIdentity identity;
        private readonly int reservedPageCount;
        private readonly long reservedGeometryMetadataBytes;
        private readonly long reservedTextureBytes;
        private PortableRuntimeV2ExteriorLocationStockRendererState[] stockStates =
            new PortableRuntimeV2ExteriorLocationStockRendererState[0];
        private IPortableRuntimeV2ExteriorLocationReplacement replacement;
        private PortableRuntimeV2ExteriorLocationOwnerState state =
            PortableRuntimeV2ExteriorLocationOwnerState.Reserved;
        private bool stockRestored;
        private bool replacementDisabled;
        private bool disposeRequested;
        private string lastError;

        internal PortableRuntimeV2ExteriorLocationOwner(
            PortableRuntimeV2ExteriorLocationIdentity identity,
            int pageCount,
            long geometryMetadataBytes,
            long textureBytes)
        {
            this.identity = identity;
            reservedPageCount = pageCount;
            reservedGeometryMetadataBytes = geometryMetadataBytes;
            reservedTextureBytes = textureBytes;
        }

        public PortableRuntimeV2ExteriorLocationIdentity Identity { get { return identity; } }
        public PortableRuntimeV2ExteriorLocationOwnerState State { get { return state; } }
        public int PageCount { get { return reservedPageCount; } }
        public long GeometryMetadataBytes { get { return reservedGeometryMetadataBytes; } }
        public long TextureBytes { get { return reservedTextureBytes; } }
        public string LastError { get { return lastError; } }
        public bool HasReplacement { get { return replacement != null; } }
        public bool IsResourcesReleased
        {
            get
            {
                return state == PortableRuntimeV2ExteriorLocationOwnerState.Released ||
                    (replacement == null && state == PortableRuntimeV2ExteriorLocationOwnerState.Reserved);
            }
        }

        public bool TryPrepare(
            IPortableRuntimeV2ExteriorLocationReplacement preparedReplacement,
            IReadOnlyList<PortableRuntimeV2ExteriorLocationStockRendererState> exactStockStates,
            out string error)
        {
            error = null;
            lastError = null;
            if (state != PortableRuntimeV2ExteriorLocationOwnerState.Reserved || replacement != null)
                return Fail("Location owner is not in the Reserved state.", out error);
            if (preparedReplacement == null || !preparedReplacement.IsCompleteAndValidated)
                return Fail("Replacement package is missing or not fully prepared and validated.", out error);
            if (preparedReplacement.PageCount != reservedPageCount ||
                preparedReplacement.GeometryMetadataBytes != reservedGeometryMetadataBytes ||
                preparedReplacement.TextureBytes != reservedTextureBytes)
                return Fail("Replacement package does not match its admitted page and byte reservation.", out error);
            if (exactStockStates == null || exactStockStates.Count == 0)
                return Fail("Location owner requires exact stock renderer states.", out error);

            HashSet<int> rendererIds = new HashSet<int>();
            PortableRuntimeV2ExteriorLocationStockRendererState[] snapshot =
                new PortableRuntimeV2ExteriorLocationStockRendererState[exactStockStates.Count];
            for (int i = 0; i < exactStockStates.Count; i++)
            {
                PortableRuntimeV2ExteriorLocationStockRendererState stockState = exactStockStates[i];
                if (stockState == null || !stockState.IsValid || !stockState.WasEnabled ||
                    !stockState.MatchesCapturedState || !rendererIds.Add(stockState.RendererInstanceId))
                    return Fail("Stock renderer states are invalid, changed, disabled, or duplicated.", out error);
                snapshot[i] = stockState;
            }

            if (preparedReplacement.IsReplacementActive || preparedReplacement.AreResourcesReleased)
                return Fail("Prepared replacement must be inactive and retain its resources before commit.", out error);

            replacement = preparedReplacement;
            stockStates = snapshot;
            state = PortableRuntimeV2ExteriorLocationOwnerState.Prepared;
            return true;
        }

        public bool TryCommit(out string error)
        {
            error = null;
            lastError = null;
            if (state != PortableRuntimeV2ExteriorLocationOwnerState.Prepared || replacement == null)
                return Fail("Location owner requires a prepared replacement before commit.", out error);
            if (!replacement.IsCompleteAndValidated ||
                replacement.PageCount != reservedPageCount ||
                replacement.GeometryMetadataBytes != reservedGeometryMetadataBytes ||
                replacement.TextureBytes != reservedTextureBytes ||
                replacement.AreResourcesReleased)
                return Fail("Prepared replacement or admitted resource accounting changed before commit.", out error);
            if (!AllStockStatesMatchCaptured(out error))
                return false;

            try
            {
                string packageError;
                if (!replacement.TryEnableReplacement(out packageError) || !replacement.IsReplacementActive)
                {
                    string rollbackError;
                    RollbackFailedCommit(out rollbackError);
                    return Fail(JoinErrors("Replacement did not become active: " + packageError, rollbackError), out error);
                }

                for (int i = 0; i < stockStates.Length; i++)
                {
                    string stockError;
                    if (!stockStates[i].TryDisable(out stockError))
                    {
                        string rollbackError;
                        RollbackFailedCommit(out rollbackError);
                        return Fail(JoinErrors("Stock renderer transfer failed: " + stockError, rollbackError), out error);
                    }
                }

                for (int i = 0; i < stockStates.Length; i++)
                {
                    if (stockStates[i].Renderer == null || stockStates[i].Renderer.enabled)
                    {
                        string rollbackError;
                        RollbackFailedCommit(out rollbackError);
                        return Fail(JoinErrors("Stock renderer authority verification failed.", rollbackError), out error);
                    }
                }
                if (!replacement.IsReplacementActive)
                {
                    string rollbackError;
                    RollbackFailedCommit(out rollbackError);
                    return Fail(JoinErrors("Replacement lost visibility during stock handoff.", rollbackError), out error);
                }

                state = PortableRuntimeV2ExteriorLocationOwnerState.Committed;
                return true;
            }
            catch (Exception exception)
            {
                string rollbackError;
                RollbackFailedCommit(out rollbackError);
                return Fail(JoinErrors("Location commit threw: " + exception.GetType().Name, rollbackError), out error);
            }
        }

        /// <summary>
        /// Restores every captured stock renderer before asking the replacement
        /// package to disable or release any V2 resources. Repeated calls are
        /// safe; a Retiring owner remains budgeted until its package reports release.
        /// </summary>
        public bool Retire(out string error)
        {
            error = null;
            lastError = null;
            if (state == PortableRuntimeV2ExteriorLocationOwnerState.Released)
                return true;
            if (state == PortableRuntimeV2ExteriorLocationOwnerState.Reserved && replacement == null)
            {
                state = PortableRuntimeV2ExteriorLocationOwnerState.Released;
                return true;
            }

            state = PortableRuntimeV2ExteriorLocationOwnerState.Retiring;
            if (!stockRestored)
            {
                if (!TryRestoreAllStock(out error))
                {
                    lastError = error;
                    return false;
                }
                stockRestored = true;
            }

            if (!replacementDisabled)
            {
                if (replacement == null)
                {
                    replacementDisabled = true;
                }
                else if (replacement.IsReplacementActive)
                {
                    string disableError;
                    try
                    {
                        if (!replacement.TryDisableReplacement(out disableError) || replacement.IsReplacementActive)
                        {
                            error = string.IsNullOrEmpty(disableError)
                                ? "Replacement remained active after disable."
                                : disableError;
                            lastError = error;
                            return false;
                        }
                    }
                    catch (Exception exception)
                    {
                        error = "Replacement disable threw: " + exception.GetType().Name;
                        lastError = error;
                        return false;
                    }
                    replacementDisabled = true;
                }
                else
                {
                    replacementDisabled = true;
                }
            }

            if (replacement != null && !disposeRequested)
            {
                try
                {
                    replacement.Dispose();
                    disposeRequested = true;
                }
                catch (Exception exception)
                {
                    error = "Replacement disposal threw: " + exception.GetType().Name;
                    lastError = error;
                    return false;
                }
            }

            return RefreshRetirement(out error);
        }

        public bool RefreshRetirement(out string error)
        {
            error = null;
            if (state == PortableRuntimeV2ExteriorLocationOwnerState.Released)
                return true;
            if (state != PortableRuntimeV2ExteriorLocationOwnerState.Retiring)
                return false;
            if (replacement == null)
            {
                state = PortableRuntimeV2ExteriorLocationOwnerState.Released;
                return true;
            }
            if (!disposeRequested)
                return false;
            try
            {
                if (!replacement.AreResourcesReleased)
                    return false;
                state = PortableRuntimeV2ExteriorLocationOwnerState.Released;
                return true;
            }
            catch (Exception exception)
            {
                error = "Replacement release query threw: " + exception.GetType().Name;
                lastError = error;
                return false;
            }
        }

        private bool AllStockStatesMatchCaptured(out string error)
        {
            for (int i = 0; i < stockStates.Length; i++)
            {
                if (!stockStates[i].MatchesCapturedState)
                    return Fail("Captured stock renderer state changed before commit.", out error);
            }
            error = null;
            return true;
        }

        private bool TryRestoreAllStock(out string error)
        {
            error = null;
            bool restored = true;
            for (int i = 0; i < stockStates.Length; i++)
            {
                string stockError;
                if (!stockStates[i].TryRestore(out stockError))
                {
                    restored = false;
                    error = JoinErrors(error, stockError);
                }
            }
            return restored;
        }

        private void RollbackFailedCommit(out string error)
        {
            error = null;
            bool stocksRestored = TryRestoreAllStock(out error);
            bool replacementInactive = replacement == null || !replacement.IsReplacementActive;
            // If stock restoration is incomplete, preserve an active V2 set.
            // Disabling it here could leave disabled stock renderers uncovered.
            if (stocksRestored && !replacementInactive && replacement != null)
            {
                try
                {
                    string replacementError;
                    replacementInactive = replacement.TryDisableReplacement(out replacementError) &&
                        !replacement.IsReplacementActive;
                    if (!replacementInactive)
                        error = JoinErrors(error, replacementError);
                }
                catch (Exception exception)
                {
                    replacementInactive = false;
                    error = JoinErrors(error, "Replacement rollback threw: " + exception.GetType().Name);
                }
            }
            else if (!stocksRestored && !replacementInactive)
            {
                error = JoinErrors(error, "Replacement remains active until stock restoration succeeds.");
            }

            if (!stocksRestored || !replacementInactive)
            {
                state = PortableRuntimeV2ExteriorLocationOwnerState.Retiring;
                stockRestored = stocksRestored;
                replacementDisabled = replacementInactive;
            }
        }

        private bool Fail(string message, out string error)
        {
            error = message;
            lastError = message;
            return false;
        }

        private static string JoinErrors(string first, string second)
        {
            if (string.IsNullOrEmpty(first))
                return second;
            if (string.IsNullOrEmpty(second))
                return first;
            return first + " rollback=" + second;
        }
    }

    /// <summary>
    /// Bounded explicit location-owner registry. It counts Reserved, Prepared,
    /// Committed, and Retiring allocations until the package reports release.
    /// It is not connected to StreamingWorld or any gameplay lifecycle event.
    /// </summary>
    public sealed class PortableRuntimeV2ExteriorLocationOwnerRegistry
    {
        public const int MaximumLocationCount = 8;
        public const int MaximumPageCount = 24;
        public const long MaximumGeometryMetadataBytes = 64L * 1024L * 1024L;
        public const long MaximumTextureBytes = 32L * 1024L * 1024L;

        private readonly Dictionary<PortableRuntimeV2ExteriorLocationIdentity, PortableRuntimeV2ExteriorLocationOwner> owners =
            new Dictionary<PortableRuntimeV2ExteriorLocationIdentity, PortableRuntimeV2ExteriorLocationOwner>();

        public int LocationCount
        {
            get
            {
                RefreshRetiringOwners();
                return owners.Count;
            }
        }

        public int ReservedPageCount
        {
            get
            {
                RefreshRetiringOwners();
                int count = 0;
                foreach (PortableRuntimeV2ExteriorLocationOwner owner in owners.Values)
                    count += owner.PageCount;
                return count;
            }
        }

        public long ReservedGeometryMetadataBytes
        {
            get
            {
                RefreshRetiringOwners();
                long count = 0;
                foreach (PortableRuntimeV2ExteriorLocationOwner owner in owners.Values)
                    count += owner.GeometryMetadataBytes;
                return count;
            }
        }

        public long ReservedTextureBytes
        {
            get
            {
                RefreshRetiringOwners();
                long count = 0;
                foreach (PortableRuntimeV2ExteriorLocationOwner owner in owners.Values)
                    count += owner.TextureBytes;
                return count;
            }
        }

        public bool TryReserve(
            PortableRuntimeV2ExteriorLocationIdentity identity,
            int pageCount,
            long geometryMetadataBytes,
            long textureBytes,
            out PortableRuntimeV2ExteriorLocationOwner owner,
            out string error)
        {
            owner = null;
            error = null;
            RefreshRetiringOwners();
            if (!identity.IsValid)
                return Fail("Location owner identity is invalid.", out error);
            if (owners.ContainsKey(identity))
                return Fail("A location owner already exists for this exact identity.", out error);
            if (pageCount <= 0 || pageCount > MaximumPageCount ||
                geometryMetadataBytes < 0 || textureBytes < 0 ||
                geometryMetadataBytes > MaximumGeometryMetadataBytes ||
                textureBytes > MaximumTextureBytes)
                return Fail("Location reservation is invalid or exceeds an individual hard budget.", out error);
            if (owners.Count >= MaximumLocationCount)
                return Fail("Maximum resident location-owner count has been reached.", out error);

            int usedPages = 0;
            long usedGeometryMetadataBytes = 0;
            long usedTextureBytes = 0;
            foreach (PortableRuntimeV2ExteriorLocationOwner current in owners.Values)
            {
                usedPages += current.PageCount;
                usedGeometryMetadataBytes += current.GeometryMetadataBytes;
                usedTextureBytes += current.TextureBytes;
            }
            if (pageCount > MaximumPageCount - usedPages ||
                geometryMetadataBytes > MaximumGeometryMetadataBytes - usedGeometryMetadataBytes ||
                textureBytes > MaximumTextureBytes - usedTextureBytes)
                return Fail("Location reservation exceeds the remaining bounded V2 budgets.", out error);

            owner = new PortableRuntimeV2ExteriorLocationOwner(
                identity, pageCount, geometryMetadataBytes, textureBytes);
            owners.Add(identity, owner);
            return true;
        }

        public bool TryGetOwner(
            PortableRuntimeV2ExteriorLocationIdentity identity,
            out PortableRuntimeV2ExteriorLocationOwner owner)
        {
            return owners.TryGetValue(identity, out owner);
        }

        public bool TryRetire(
            PortableRuntimeV2ExteriorLocationIdentity identity,
            out string error)
        {
            error = null;
            PortableRuntimeV2ExteriorLocationOwner owner;
            if (!owners.TryGetValue(identity, out owner))
                return Fail("No location owner exists for this exact identity.", out error);
            return owner.Retire(out error);
        }

        public int RefreshRetiringOwners()
        {
            List<PortableRuntimeV2ExteriorLocationIdentity> released =
                new List<PortableRuntimeV2ExteriorLocationIdentity>();
            foreach (KeyValuePair<PortableRuntimeV2ExteriorLocationIdentity, PortableRuntimeV2ExteriorLocationOwner> entry in owners)
            {
                PortableRuntimeV2ExteriorLocationOwner owner = entry.Value;
                if (owner.State == PortableRuntimeV2ExteriorLocationOwnerState.Retiring)
                {
                    string ignored;
                    owner.RefreshRetirement(out ignored);
                }
                if (owner.State == PortableRuntimeV2ExteriorLocationOwnerState.Released)
                    released.Add(entry.Key);
            }

            for (int i = 0; i < released.Count; i++)
                owners.Remove(released[i]);
            return released.Count;
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
