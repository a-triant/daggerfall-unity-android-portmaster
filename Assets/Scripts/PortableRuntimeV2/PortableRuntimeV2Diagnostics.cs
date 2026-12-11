using System;
using System.Collections.Generic;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2PageState : byte
    {
        Requested = 0,
        Decoding = 1,
        Building = 2,
        CommitPending = 3,
        Visible = 4,
        Demoting = 5,
        Retiring = 6,
        Reusable = 7,
        Count = 8,
    }

    public enum PortableRuntimeV2DiagnosticResourceCategory : byte
    {
        Geometry = 0,
        Vertex = 1,
        Index = 2,
        Mesh = 3,
        Collider = 4,
        Metadata = 5,
        Texture = 6,
        Material = 7,
        RenderTexture = 8,
        Native = 9,
        Staging = 10,
        Count = 11,
    }

    public enum PortableRuntimeV2FallbackReason : byte
    {
        Unknown = 0,
        UnsupportedRecord = 1,
        MissingSource = 2,
        InvalidRecord = 3,
        InvalidPage = 4,
        StaleGeneration = 5,
        BudgetExceeded = 6,
        LegacyAuthoritative = 7,
        DiagnosticsDisabled = 8,
        Count = 9,
    }

    public enum PortableRuntimeV2RejectionReason : byte
    {
        Unknown = 0,
        InvalidRecord = 1,
        InvalidIndex = 2,
        InvalidBounds = 3,
        MissingMaterial = 4,
        MissingTexture = 5,
        CoverageIncomplete = 6,
        StaleGeneration = 7,
        BudgetExceeded = 8,
        CommitFailed = 9,
        Count = 10,
    }

    /// <summary>
    /// Existing lifecycle boundary observed by the Stage A observer. These
    /// counters are event-driven and are not generated from Update().
    /// </summary>
    public enum PortableRuntimeV2LifecycleBoundary : byte
    {
        DaggerfallUnityReady = 0,
        StreamingWorldPreInit = 1,
        StreamingWorldInit = 2,
        StreamingWorldReady = 3,
        StreamingWorldCleared = 4,
        TeleportObserved = 5,
        TerrainUpdateStarted = 6,
        TerrainUpdateCompleted = 7,
        FloatingOriginChanged = 8,
        TransitionStarted = 9,
        TransitionCompleted = 10,
        TransitionFailed = 11,
        SaveLoadStarted = 12,
        SaveLoadCompleted = 13,
        NewGameStarted = 14,
        Count = 15,
    }

    [Serializable]
    public struct PortableRuntimeV2TransitionRecord
    {
        public bool HasValue { get; private set; }
        public PortableRuntimeV2WorldGenerationReason Reason { get; private set; }
        public double TimestampSeconds { get; private set; }
        public WorldGenerationId PreviousWorldGenerationId { get; private set; }
        public WorldGenerationId WorldGenerationId { get; private set; }
        public PortableRuntimeV2OwnershipSummary BeforeOwnership { get; private set; }
        public PortableRuntimeV2OwnershipSummary AfterOwnership { get; private set; }

        internal PortableRuntimeV2TransitionRecord(
            PortableRuntimeV2WorldGenerationReason reason,
            double timestampSeconds,
            WorldGenerationId previousWorldGenerationId,
            WorldGenerationId worldGenerationId,
            PortableRuntimeV2OwnershipSummary beforeOwnership,
            PortableRuntimeV2OwnershipSummary afterOwnership)
        {
            HasValue = true;
            Reason = reason;
            TimestampSeconds = timestampSeconds;
            PreviousWorldGenerationId = previousWorldGenerationId;
            WorldGenerationId = worldGenerationId;
            BeforeOwnership = beforeOwnership;
            AfterOwnership = afterOwnership;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2DiagnosticsGenerationSnapshot
    {
        private readonly int[] pageCountsByState;
        private readonly int[] resourceCountsByCategory;
        private readonly long[] resourceBytesByCategory;
        private readonly long[] fallbackCountsByReason;
        private readonly long[] rejectionCountsByReason;
        private readonly long[] lifecycleCountsByBoundary;

        internal PortableRuntimeV2DiagnosticsGenerationSnapshot(
            WorldGenerationId worldGenerationId,
            VisibilityRevision visibilityRevision,
            int activePageCount,
            int prefetchPageCount,
            int totalResidentPageCount,
            int retiringPageCount,
            long geometryBytes,
            long vertexBytes,
            long indexBytes,
            long meshBytes,
            long colliderBytes,
            long metadataBytes,
            long textureBytes,
            long materialBytes,
            long renderTextureBytes,
            int nativeAllocationCount,
            long nativeAllocationBytes,
            int stagingAllocationCount,
            long stagingAllocationBytes,
            int outstandingJobCount,
            int buildReservationCount,
            int pageRendererCount,
            int submittedPageCount,
            long renderSubmissionCount,
            int materialLeaseCount,
            int textureLeaseCount,
            int atlasReferenceCount,
            long builtPageCount,
            long committedPageCount,
            long rejectedPageCount,
            long evictedPageCount,
            long retiredPageCount,
            long rebuildCount,
            PortableRuntimeV2TransitionRecord lastTransition,
            int[] pageCountsByState,
            int[] resourceCountsByCategory,
            long[] resourceBytesByCategory,
            long[] fallbackCountsByReason,
            long[] rejectionCountsByReason,
            long[] lifecycleCountsByBoundary)
        {
            WorldGenerationId = worldGenerationId;
            VisibilityRevision = visibilityRevision;
            ActivePageCount = activePageCount;
            PrefetchPageCount = prefetchPageCount;
            TotalResidentPageCount = totalResidentPageCount;
            RetiringPageCount = retiringPageCount;
            GeometryBytes = geometryBytes;
            VertexBytes = vertexBytes;
            IndexBytes = indexBytes;
            MeshBytes = meshBytes;
            ColliderBytes = colliderBytes;
            MetadataBytes = metadataBytes;
            TextureBytes = textureBytes;
            MaterialBytes = materialBytes;
            RenderTextureBytes = renderTextureBytes;
            NativeAllocationCount = nativeAllocationCount;
            NativeAllocationBytes = nativeAllocationBytes;
            StagingAllocationCount = stagingAllocationCount;
            StagingAllocationBytes = stagingAllocationBytes;
            OutstandingJobCount = outstandingJobCount;
            BuildReservationCount = buildReservationCount;
            PageRendererCount = pageRendererCount;
            SubmittedPageCount = submittedPageCount;
            RenderSubmissionCount = renderSubmissionCount;
            MaterialLeaseCount = materialLeaseCount;
            TextureLeaseCount = textureLeaseCount;
            AtlasReferenceCount = atlasReferenceCount;
            BuiltPageCount = builtPageCount;
            CommittedPageCount = committedPageCount;
            RejectedPageCount = rejectedPageCount;
            EvictedPageCount = evictedPageCount;
            RetiredPageCount = retiredPageCount;
            RebuildCount = rebuildCount;
            LastTransition = lastTransition;
            this.pageCountsByState = pageCountsByState;
            this.resourceCountsByCategory = resourceCountsByCategory;
            this.resourceBytesByCategory = resourceBytesByCategory;
            this.fallbackCountsByReason = fallbackCountsByReason;
            this.rejectionCountsByReason = rejectionCountsByReason;
            this.lifecycleCountsByBoundary = lifecycleCountsByBoundary;
        }

        public WorldGenerationId WorldGenerationId { get; private set; }
        public VisibilityRevision VisibilityRevision { get; private set; }
        public int ActivePageCount { get; private set; }
        public int PrefetchPageCount { get; private set; }
        public int TotalResidentPageCount { get; private set; }
        public int RetiringPageCount { get; private set; }
        public long GeometryBytes { get; private set; }
        public long VertexBytes { get; private set; }
        public long IndexBytes { get; private set; }
        public long MeshBytes { get; private set; }
        public long ColliderBytes { get; private set; }
        public long MetadataBytes { get; private set; }
        public long TextureBytes { get; private set; }
        public long MaterialBytes { get; private set; }
        public long RenderTextureBytes { get; private set; }
        public int NativeAllocationCount { get; private set; }
        public long NativeAllocationBytes { get; private set; }
        public int StagingAllocationCount { get; private set; }
        public long StagingAllocationBytes { get; private set; }
        public int OutstandingJobCount { get; private set; }
        public int BuildReservationCount { get; private set; }
        public int PageRendererCount { get; private set; }
        public int SubmittedPageCount { get; private set; }
        public long RenderSubmissionCount { get; private set; }
        public int MaterialLeaseCount { get; private set; }
        public int TextureLeaseCount { get; private set; }
        public int AtlasReferenceCount { get; private set; }
        public long BuiltPageCount { get; private set; }
        public long CommittedPageCount { get; private set; }
        public long RejectedPageCount { get; private set; }
        public long EvictedPageCount { get; private set; }
        public long RetiredPageCount { get; private set; }
        public long RebuildCount { get; private set; }
        public PortableRuntimeV2TransitionRecord LastTransition { get; private set; }

        public bool HasPageActivity
        {
            get
            {
                return ActivePageCount != 0 || PrefetchPageCount != 0 ||
                    TotalResidentPageCount != 0 || RetiringPageCount != 0 ||
                    BuiltPageCount != 0 || CommittedPageCount != 0 ||
                    RejectedPageCount != 0 || EvictedPageCount != 0 ||
                    RetiredPageCount != 0 || RebuildCount != 0;
            }
        }

        public int GetPageCount(PortableRuntimeV2PageState state)
        {
            ValidateIndex((int)state, (int)PortableRuntimeV2PageState.Count, "state");
            return pageCountsByState[(int)state];
        }

        public int GetResourceCount(PortableRuntimeV2DiagnosticResourceCategory category)
        {
            ValidateIndex((int)category, (int)PortableRuntimeV2DiagnosticResourceCategory.Count, "category");
            return resourceCountsByCategory[(int)category];
        }

        public long GetResourceBytes(PortableRuntimeV2DiagnosticResourceCategory category)
        {
            ValidateIndex((int)category, (int)PortableRuntimeV2DiagnosticResourceCategory.Count, "category");
            return resourceBytesByCategory[(int)category];
        }

        public long GetFallbackCount(PortableRuntimeV2FallbackReason reason)
        {
            ValidateIndex((int)reason, (int)PortableRuntimeV2FallbackReason.Count, "reason");
            return fallbackCountsByReason[(int)reason];
        }

        public long GetRejectionCount(PortableRuntimeV2RejectionReason reason)
        {
            ValidateIndex((int)reason, (int)PortableRuntimeV2RejectionReason.Count, "reason");
            return rejectionCountsByReason[(int)reason];
        }

        public long GetLifecycleCount(PortableRuntimeV2LifecycleBoundary boundary)
        {
            ValidateIndex((int)boundary, (int)PortableRuntimeV2LifecycleBoundary.Count, "boundary");
            return lifecycleCountsByBoundary[(int)boundary];
        }

        private static void ValidateIndex(int index, int count, string parameterName)
        {
            if (index < 0 || index >= count)
                throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2DiagnosticsSnapshot
    {
        internal PortableRuntimeV2DiagnosticsSnapshot(
            bool enabled,
            WorldGenerationId activeWorldGenerationId,
            VisibilityRevision activeVisibilityRevision,
            PortableRuntimeV2DiagnosticsGenerationSnapshot[] generations,
            long[] worldGenerationReasonCounts,
            long[] lifecycleBoundaryCounts,
            long observerErrorCount)
        {
            Enabled = enabled;
            ActiveWorldGenerationId = activeWorldGenerationId;
            ActiveVisibilityRevision = activeVisibilityRevision;
            Generations = generations;
            WorldGenerationReasonCounts = worldGenerationReasonCounts;
            LifecycleBoundaryCounts = lifecycleBoundaryCounts;
            ObserverErrorCount = observerErrorCount;
        }

        public bool Enabled { get; private set; }
        public WorldGenerationId ActiveWorldGenerationId { get; private set; }
        public VisibilityRevision ActiveVisibilityRevision { get; private set; }
        public PortableRuntimeV2DiagnosticsGenerationSnapshot[] Generations { get; private set; }
        public long[] WorldGenerationReasonCounts { get; private set; }
        public long[] LifecycleBoundaryCounts { get; private set; }
        public long ObserverErrorCount { get; private set; }

        public bool HasPageActivity
        {
            get
            {
                for (int i = 0; i < Generations.Length; i++)
                {
                    if (Generations[i].HasPageActivity ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Requested) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Decoding) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Building) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.CommitPending) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Visible) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Demoting) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Retiring) != 0 ||
                        Generations[i].GetPageCount(PortableRuntimeV2PageState.Reusable) != 0)
                        return true;
                }
                return false;
            }
        }

        public long GetWorldGenerationReasonCount(PortableRuntimeV2WorldGenerationReason reason)
        {
            if ((int)reason < 0 || (int)reason >= WorldGenerationReasonCounts.Length)
                throw new ArgumentOutOfRangeException("reason");
            return WorldGenerationReasonCounts[(int)reason];
        }

        public long GetLifecycleBoundaryCount(PortableRuntimeV2LifecycleBoundary boundary)
        {
            if ((int)boundary < 0 || (int)boundary >= LifecycleBoundaryCounts.Length)
                throw new ArgumentOutOfRangeException("boundary");
            return LifecycleBoundaryCounts[(int)boundary];
        }
    }

    /// <summary>
    /// Bounded event-driven diagnostics store. Its mutable arrays are touched
    /// only by explicit lifecycle/resource events; snapshot creation is the
    /// only operation that allocates copies for inspection.
    /// </summary>
    public sealed class PortableRuntimeV2DiagnosticsStore
    {
        public const int MaxTrackedGenerations = 32;

        private sealed class GenerationCounters
        {
            public WorldGenerationId WorldGenerationId;
            public VisibilityRevision VisibilityRevision;
            public readonly int[] PageCountsByState = new int[(int)PortableRuntimeV2PageState.Count];
            public readonly int[] ResourceCountsByCategory = new int[(int)PortableRuntimeV2DiagnosticResourceCategory.Count];
            public readonly long[] ResourceBytesByCategory = new long[(int)PortableRuntimeV2DiagnosticResourceCategory.Count];
            public readonly long[] FallbackCountsByReason = new long[(int)PortableRuntimeV2FallbackReason.Count];
            public readonly long[] RejectionCountsByReason = new long[(int)PortableRuntimeV2RejectionReason.Count];
            public readonly long[] LifecycleCountsByBoundary = new long[(int)PortableRuntimeV2LifecycleBoundary.Count];

            public int ActivePageCount;
            public int PrefetchPageCount;
            public int TotalResidentPageCount;
            public int RetiringPageCount;
            public long GeometryBytes;
            public long VertexBytes;
            public long IndexBytes;
            public long MeshBytes;
            public long ColliderBytes;
            public long MetadataBytes;
            public long TextureBytes;
            public long MaterialBytes;
            public long RenderTextureBytes;
            public int NativeAllocationCount;
            public long NativeAllocationBytes;
            public int StagingAllocationCount;
            public long StagingAllocationBytes;
            public int OutstandingJobCount;
            public int BuildReservationCount;
            public int PageRendererCount;
            public int SubmittedPageCount;
            public long RenderSubmissionCount;
            public int MaterialLeaseCount;
            public int TextureLeaseCount;
            public int AtlasReferenceCount;
            public long BuiltPageCount;
            public long CommittedPageCount;
            public long RejectedPageCount;
            public long EvictedPageCount;
            public long RetiredPageCount;
            public long RebuildCount;
            public PortableRuntimeV2TransitionRecord LastTransition;
        }

        private readonly bool enabled;
        private readonly List<GenerationCounters> generations = new List<GenerationCounters>();
        private readonly long[] worldGenerationReasonCounts =
            new long[(int)PortableRuntimeV2WorldGenerationReason.Count];
        private readonly long[] lifecycleBoundaryCounts =
            new long[(int)PortableRuntimeV2LifecycleBoundary.Count];
        private WorldGenerationId activeWorldGenerationId = WorldGenerationId.Invalid;
        private VisibilityRevision activeVisibilityRevision;
        private long observerErrorCount;

        public PortableRuntimeV2DiagnosticsStore(bool enabled = true)
        {
            this.enabled = enabled;
        }

        public bool Enabled
        {
            get { return enabled; }
        }

        public void RecordWorldGenerationChanged(
            PortableRuntimeV2WorldGenerationChange change,
            PortableRuntimeV2OwnershipSummary beforeOwnership,
            PortableRuntimeV2OwnershipSummary afterOwnership)
        {
            if (!enabled || !change.HasChanged)
                return;

            int reasonIndex = (int)change.Reason;
            ValidateIndex(reasonIndex, worldGenerationReasonCounts.Length, "reason");

            activeWorldGenerationId = change.WorldGenerationId;
            activeVisibilityRevision = change.VisibilityRevision;
            GenerationCounters current = GetOrCreateGeneration(change.WorldGenerationId, change.VisibilityRevision);
            current.VisibilityRevision = change.VisibilityRevision;
            current.LastTransition = new PortableRuntimeV2TransitionRecord(
                change.Reason,
                change.TimestampSeconds,
                change.PreviousWorldGenerationId,
                change.WorldGenerationId,
                beforeOwnership,
                afterOwnership);

            worldGenerationReasonCounts[reasonIndex] = checked(worldGenerationReasonCounts[reasonIndex] + 1L);
        }

        public void RecordVisibilityRevisionChanged(PortableRuntimeV2VisibilityRevisionChange change)
        {
            if (!enabled || !change.HasChanged)
                return;

            activeVisibilityRevision = change.VisibilityRevision;
            if (change.WorldGenerationId.IsValid)
            {
                GenerationCounters current = GetOrCreateGeneration(
                    change.WorldGenerationId,
                    change.VisibilityRevision);
                current.VisibilityRevision = change.VisibilityRevision;
            }
        }

        public void RecordLifecycleBoundary(PortableRuntimeV2LifecycleBoundary boundary)
        {
            if (!enabled)
                return;
            int boundaryIndex = (int)boundary;
            ValidateIndex(boundaryIndex, lifecycleBoundaryCounts.Length, "boundary");
            lifecycleBoundaryCounts[boundaryIndex] = checked(lifecycleBoundaryCounts[boundaryIndex] + 1L);

            GenerationCounters current = FindGeneration(activeWorldGenerationId);
            if (current != null)
                current.LifecycleCountsByBoundary[boundaryIndex] =
                    checked(current.LifecycleCountsByBoundary[boundaryIndex] + 1L);
        }

        public void RecordObserverError()
        {
            if (!enabled)
                return;
            observerErrorCount = checked(observerErrorCount + 1L);
        }

        public void AdjustPageState(
            WorldGenerationId worldGenerationId,
            PortableRuntimeV2PageState state,
            int delta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int stateIndex = (int)state;
            ValidateIndex(stateIndex, current.PageCountsByState.Length, "state");
            current.PageCountsByState[stateIndex] = ApplyNonNegativeDelta(
                current.PageCountsByState[stateIndex],
                delta,
                "page state count");
        }

        public void SetPageBudgetCounts(
            WorldGenerationId worldGenerationId,
            int activePageCount,
            int prefetchPageCount,
            int totalResidentPageCount,
            int retiringPageCount)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int nextActivePageCount = ValidateNonNegative(activePageCount, "activePageCount");
            int nextPrefetchPageCount = ValidateNonNegative(prefetchPageCount, "prefetchPageCount");
            int nextTotalResidentPageCount = ValidateNonNegative(totalResidentPageCount, "totalResidentPageCount");
            int nextRetiringPageCount = ValidateNonNegative(retiringPageCount, "retiringPageCount");
            current.ActivePageCount = nextActivePageCount;
            current.PrefetchPageCount = nextPrefetchPageCount;
            current.TotalResidentPageCount = nextTotalResidentPageCount;
            current.RetiringPageCount = nextRetiringPageCount;
        }

        public void AdjustPageBudgetCounts(
            WorldGenerationId worldGenerationId,
            int activeDelta,
            int prefetchDelta,
            int totalResidentDelta,
            int retiringDelta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int nextActivePageCount = ApplyNonNegativeDelta(current.ActivePageCount, activeDelta, "activePageCount");
            int nextPrefetchPageCount = ApplyNonNegativeDelta(current.PrefetchPageCount, prefetchDelta, "prefetchPageCount");
            int nextTotalResidentPageCount = ApplyNonNegativeDelta(current.TotalResidentPageCount, totalResidentDelta, "totalResidentPageCount");
            int nextRetiringPageCount = ApplyNonNegativeDelta(current.RetiringPageCount, retiringDelta, "retiringPageCount");
            current.ActivePageCount = nextActivePageCount;
            current.PrefetchPageCount = nextPrefetchPageCount;
            current.TotalResidentPageCount = nextTotalResidentPageCount;
            current.RetiringPageCount = nextRetiringPageCount;
        }

        public void AdjustResource(
            WorldGenerationId worldGenerationId,
            PortableRuntimeV2DiagnosticResourceCategory category,
            int resourceCountDelta,
            long bytesDelta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int categoryIndex = (int)category;
            ValidateIndex(categoryIndex, current.ResourceCountsByCategory.Length, "category");
            int nextResourceCount = ApplyNonNegativeDelta(
                current.ResourceCountsByCategory[categoryIndex],
                resourceCountDelta,
                "resource count");
            long nextResourceBytes = ApplyNonNegativeDelta(
                current.ResourceBytesByCategory[categoryIndex],
                bytesDelta,
                "resource bytes");

            long nextGeometryBytes = current.GeometryBytes;
            long nextVertexBytes = current.VertexBytes;
            long nextIndexBytes = current.IndexBytes;
            long nextMeshBytes = current.MeshBytes;
            long nextColliderBytes = current.ColliderBytes;
            long nextMetadataBytes = current.MetadataBytes;
            long nextTextureBytes = current.TextureBytes;
            long nextMaterialBytes = current.MaterialBytes;
            long nextRenderTextureBytes = current.RenderTextureBytes;
            int nextNativeAllocationCount = current.NativeAllocationCount;
            long nextNativeAllocationBytes = current.NativeAllocationBytes;
            int nextStagingAllocationCount = current.StagingAllocationCount;
            long nextStagingAllocationBytes = current.StagingAllocationBytes;

            switch (category)
            {
                case PortableRuntimeV2DiagnosticResourceCategory.Geometry:
                    nextGeometryBytes = ApplyNonNegativeDelta(current.GeometryBytes, bytesDelta, "geometry bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Vertex:
                    nextVertexBytes = ApplyNonNegativeDelta(current.VertexBytes, bytesDelta, "vertex bytes");
                    nextGeometryBytes = ApplyNonNegativeDelta(current.GeometryBytes, bytesDelta, "geometry bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Index:
                    nextIndexBytes = ApplyNonNegativeDelta(current.IndexBytes, bytesDelta, "index bytes");
                    nextGeometryBytes = ApplyNonNegativeDelta(current.GeometryBytes, bytesDelta, "geometry bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Mesh:
                    nextMeshBytes = ApplyNonNegativeDelta(current.MeshBytes, bytesDelta, "mesh bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Collider:
                    nextColliderBytes = ApplyNonNegativeDelta(current.ColliderBytes, bytesDelta, "collider bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Metadata:
                    nextMetadataBytes = ApplyNonNegativeDelta(current.MetadataBytes, bytesDelta, "metadata bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Texture:
                    nextTextureBytes = ApplyNonNegativeDelta(current.TextureBytes, bytesDelta, "texture bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Material:
                    nextMaterialBytes = ApplyNonNegativeDelta(current.MaterialBytes, bytesDelta, "material bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.RenderTexture:
                    nextRenderTextureBytes = ApplyNonNegativeDelta(current.RenderTextureBytes, bytesDelta, "render texture bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Native:
                    nextNativeAllocationCount = ApplyNonNegativeDelta(current.NativeAllocationCount, resourceCountDelta, "native allocation count");
                    nextNativeAllocationBytes = ApplyNonNegativeDelta(current.NativeAllocationBytes, bytesDelta, "native allocation bytes");
                    break;
                case PortableRuntimeV2DiagnosticResourceCategory.Staging:
                    nextStagingAllocationCount = ApplyNonNegativeDelta(current.StagingAllocationCount, resourceCountDelta, "staging allocation count");
                    nextStagingAllocationBytes = ApplyNonNegativeDelta(current.StagingAllocationBytes, bytesDelta, "staging allocation bytes");
                    break;
                default:
                    throw new ArgumentOutOfRangeException("category");
            }

            current.ResourceCountsByCategory[categoryIndex] = nextResourceCount;
            current.ResourceBytesByCategory[categoryIndex] = nextResourceBytes;
            current.GeometryBytes = nextGeometryBytes;
            current.VertexBytes = nextVertexBytes;
            current.IndexBytes = nextIndexBytes;
            current.MeshBytes = nextMeshBytes;
            current.ColliderBytes = nextColliderBytes;
            current.MetadataBytes = nextMetadataBytes;
            current.TextureBytes = nextTextureBytes;
            current.MaterialBytes = nextMaterialBytes;
            current.RenderTextureBytes = nextRenderTextureBytes;
            current.NativeAllocationCount = nextNativeAllocationCount;
            current.NativeAllocationBytes = nextNativeAllocationBytes;
            current.StagingAllocationCount = nextStagingAllocationCount;
            current.StagingAllocationBytes = nextStagingAllocationBytes;
        }

        public void AdjustOutstandingJobs(WorldGenerationId worldGenerationId, int delta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.OutstandingJobCount = ApplyNonNegativeDelta(current.OutstandingJobCount, delta, "outstanding jobs");
        }

        public void AdjustBuildReservations(WorldGenerationId worldGenerationId, int delta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.BuildReservationCount = ApplyNonNegativeDelta(current.BuildReservationCount, delta, "build reservations");
        }

        public void AdjustPageRendererCount(WorldGenerationId worldGenerationId, int delta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.PageRendererCount = ApplyNonNegativeDelta(current.PageRendererCount, delta, "page renderers");
        }

        public void AdjustSubmittedPageCount(WorldGenerationId worldGenerationId, int delta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.SubmittedPageCount = ApplyNonNegativeDelta(current.SubmittedPageCount, delta, "submitted pages");
        }

        public void RecordRenderSubmission(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.RenderSubmissionCount = checked(current.RenderSubmissionCount + 1L);
        }

        public void AdjustLeases(WorldGenerationId worldGenerationId, int materialDelta, int textureDelta, int atlasDelta)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.MaterialLeaseCount = ApplyNonNegativeDelta(current.MaterialLeaseCount, materialDelta, "material leases");
            current.TextureLeaseCount = ApplyNonNegativeDelta(current.TextureLeaseCount, textureDelta, "texture leases");
            current.AtlasReferenceCount = ApplyNonNegativeDelta(current.AtlasReferenceCount, atlasDelta, "atlas references");
        }

        public void RecordPageBuilt(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.BuiltPageCount = checked(current.BuiltPageCount + 1L);
        }

        public void RecordPageCommitted(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.CommittedPageCount = checked(current.CommittedPageCount + 1L);
        }

        public void RecordPageRejected(WorldGenerationId worldGenerationId, PortableRuntimeV2RejectionReason reason)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int reasonIndex = (int)reason;
            ValidateIndex(reasonIndex, current.RejectionCountsByReason.Length, "reason");
            current.RejectedPageCount = checked(current.RejectedPageCount + 1L);
            current.RejectionCountsByReason[reasonIndex] = checked(current.RejectionCountsByReason[reasonIndex] + 1L);
        }

        public void RecordFallback(WorldGenerationId worldGenerationId, PortableRuntimeV2FallbackReason reason)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            int reasonIndex = (int)reason;
            ValidateIndex(reasonIndex, current.FallbackCountsByReason.Length, "reason");
            current.FallbackCountsByReason[reasonIndex] = checked(current.FallbackCountsByReason[reasonIndex] + 1L);
        }

        public void RecordPageEvicted(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.EvictedPageCount = checked(current.EvictedPageCount + 1L);
        }

        public void RecordPageRetired(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.RetiredPageCount = checked(current.RetiredPageCount + 1L);
        }

        public void RecordPageRebuilt(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                return;
            GenerationCounters current = GetRequiredGeneration(worldGenerationId);
            current.RebuildCount = checked(current.RebuildCount + 1L);
        }

        public PortableRuntimeV2DiagnosticsSnapshot CaptureSnapshot(
            WorldGenerationId activeWorldGenerationId,
            VisibilityRevision activeVisibilityRevision)
        {
            if (!enabled)
            {
                return new PortableRuntimeV2DiagnosticsSnapshot(
                    false,
                    WorldGenerationId.Invalid,
                    default(VisibilityRevision),
                    new PortableRuntimeV2DiagnosticsGenerationSnapshot[0],
                    new long[0],
                    new long[0],
                    0);
            }

            PortableRuntimeV2DiagnosticsGenerationSnapshot[] snapshots =
                new PortableRuntimeV2DiagnosticsGenerationSnapshot[generations.Count];
            for (int i = 0; i < generations.Count; i++)
                snapshots[i] = CopyGeneration(generations[i]);

            long[] generationReasonCopy = new long[worldGenerationReasonCounts.Length];
            Array.Copy(worldGenerationReasonCounts, generationReasonCopy, worldGenerationReasonCounts.Length);
            long[] lifecycleCopy = new long[lifecycleBoundaryCounts.Length];
            Array.Copy(lifecycleBoundaryCounts, lifecycleCopy, lifecycleBoundaryCounts.Length);

            return new PortableRuntimeV2DiagnosticsSnapshot(
                true,
                activeWorldGenerationId,
                activeVisibilityRevision,
                snapshots,
                generationReasonCopy,
                lifecycleCopy,
                observerErrorCount);
        }

        private GenerationCounters GetRequiredGeneration(WorldGenerationId worldGenerationId)
        {
            if (!enabled)
                throw new InvalidOperationException("Diagnostics store is disabled.");
            if (!worldGenerationId.IsValid)
                throw new ArgumentException("V2 diagnostics require a valid WorldGenerationId.", "worldGenerationId");
            return GetOrCreateGeneration(worldGenerationId, activeVisibilityRevision);
        }

        private GenerationCounters GetOrCreateGeneration(WorldGenerationId worldGenerationId, VisibilityRevision visibilityRevision)
        {
            if (!worldGenerationId.IsValid)
                throw new ArgumentException("V2 diagnostics require a valid WorldGenerationId.", "worldGenerationId");

            GenerationCounters existing = FindGeneration(worldGenerationId);
            if (existing != null)
                return existing;

            if (generations.Count >= MaxTrackedGenerations)
            {
                int removeIndex = 0;
                for (int i = 0; i < generations.Count; i++)
                {
                    if (generations[i].WorldGenerationId != activeWorldGenerationId)
                    {
                        removeIndex = i;
                        break;
                    }
                }
                generations.RemoveAt(removeIndex);
            }

            GenerationCounters created = new GenerationCounters
            {
                WorldGenerationId = worldGenerationId,
                VisibilityRevision = visibilityRevision,
            };
            generations.Add(created);
            return created;
        }

        private GenerationCounters FindGeneration(WorldGenerationId worldGenerationId)
        {
            if (!worldGenerationId.IsValid)
                return null;
            for (int i = 0; i < generations.Count; i++)
            {
                if (generations[i].WorldGenerationId == worldGenerationId)
                    return generations[i];
            }
            return null;
        }

        private static PortableRuntimeV2DiagnosticsGenerationSnapshot CopyGeneration(GenerationCounters source)
        {
            int[] pageCounts = new int[source.PageCountsByState.Length];
            Array.Copy(source.PageCountsByState, pageCounts, pageCounts.Length);
            int[] resourceCounts = new int[source.ResourceCountsByCategory.Length];
            Array.Copy(source.ResourceCountsByCategory, resourceCounts, resourceCounts.Length);
            long[] resourceBytes = new long[source.ResourceBytesByCategory.Length];
            Array.Copy(source.ResourceBytesByCategory, resourceBytes, resourceBytes.Length);
            long[] fallbackCounts = new long[source.FallbackCountsByReason.Length];
            Array.Copy(source.FallbackCountsByReason, fallbackCounts, fallbackCounts.Length);
            long[] rejectionCounts = new long[source.RejectionCountsByReason.Length];
            Array.Copy(source.RejectionCountsByReason, rejectionCounts, rejectionCounts.Length);
            long[] lifecycleCounts = new long[source.LifecycleCountsByBoundary.Length];
            Array.Copy(source.LifecycleCountsByBoundary, lifecycleCounts, lifecycleCounts.Length);

            return new PortableRuntimeV2DiagnosticsGenerationSnapshot(
                source.WorldGenerationId,
                source.VisibilityRevision,
                source.ActivePageCount,
                source.PrefetchPageCount,
                source.TotalResidentPageCount,
                source.RetiringPageCount,
                source.GeometryBytes,
                source.VertexBytes,
                source.IndexBytes,
                source.MeshBytes,
                source.ColliderBytes,
                source.MetadataBytes,
                source.TextureBytes,
                source.MaterialBytes,
                source.RenderTextureBytes,
                source.NativeAllocationCount,
                source.NativeAllocationBytes,
                source.StagingAllocationCount,
                source.StagingAllocationBytes,
                source.OutstandingJobCount,
                source.BuildReservationCount,
                source.PageRendererCount,
                source.SubmittedPageCount,
                source.RenderSubmissionCount,
                source.MaterialLeaseCount,
                source.TextureLeaseCount,
                source.AtlasReferenceCount,
                source.BuiltPageCount,
                source.CommittedPageCount,
                source.RejectedPageCount,
                source.EvictedPageCount,
                source.RetiredPageCount,
                source.RebuildCount,
                source.LastTransition,
                pageCounts,
                resourceCounts,
                resourceBytes,
                fallbackCounts,
                rejectionCounts,
                lifecycleCounts);
        }

        private static int ValidateNonNegative(int value, string parameterName)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(parameterName);
            return value;
        }

        private static int ApplyNonNegativeDelta(int current, int delta, string description)
        {
            int next;
            try
            {
                next = checked(current + delta);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException(description + " overflowed.");
            }
            if (next < 0)
                throw new InvalidOperationException(description + " cannot become negative.");
            return next;
        }

        private static long ApplyNonNegativeDelta(long current, long delta, string description)
        {
            long next;
            try
            {
                next = checked(current + delta);
            }
            catch (OverflowException)
            {
                throw new InvalidOperationException(description + " overflowed.");
            }
            if (next < 0)
                throw new InvalidOperationException(description + " cannot become negative.");
            return next;
        }

        private static void ValidateIndex(int index, int length, string parameterName)
        {
            if (index < 0 || index >= length)
                throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    /// <summary>
    /// Process-wide diagnostics façade used by the lifecycle observer and
    /// future V2 page systems. It performs no logging and no per-frame work.
    /// </summary>
    public static class PortableRuntimeV2Diagnostics
    {
        private static readonly PortableRuntimeV2DiagnosticsStore store =
            new PortableRuntimeV2DiagnosticsStore(PortableRuntimeV2Config.InstrumentationEnabled);
        private static readonly PortableRuntimeV2DiagnosticsStore disabledStore =
            new PortableRuntimeV2DiagnosticsStore(false);

        public static PortableRuntimeV2DiagnosticsSnapshot CaptureSnapshot()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return disabledStore.CaptureSnapshot(WorldGenerationId.Invalid, default(VisibilityRevision));

            return store.CaptureSnapshot(
                PortableRuntimeV2Generation.CurrentWorldGenerationId,
                PortableRuntimeV2Generation.CurrentVisibilityRevision);
        }

        public static void RecordWorldGenerationChanged(
            PortableRuntimeV2WorldGenerationChange change,
            PortableRuntimeV2OwnershipSummary beforeOwnership,
            PortableRuntimeV2OwnershipSummary afterOwnership)
        {
            if (PortableRuntimeV2Config.InstrumentationEnabled)
                store.RecordWorldGenerationChanged(change, beforeOwnership, afterOwnership);
        }

        public static void RecordVisibilityRevisionChanged(PortableRuntimeV2VisibilityRevisionChange change)
        {
            if (PortableRuntimeV2Config.InstrumentationEnabled)
                store.RecordVisibilityRevisionChanged(change);
        }

        public static void RecordLifecycleBoundary(PortableRuntimeV2LifecycleBoundary boundary)
        {
            if (PortableRuntimeV2Config.InstrumentationEnabled)
                store.RecordLifecycleBoundary(boundary);
        }

        public static void RecordObserverError()
        {
            if (PortableRuntimeV2Config.InstrumentationEnabled)
                store.RecordObserverError();
        }

        public static PortableRuntimeV2DiagnosticsStore StoreForDevelopment
        {
            get { return store; }
        }
    }
}
