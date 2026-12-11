using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Owns one transient Stage B proof page. This is intentionally not a
    /// streaming/residency system and has no transition hooks.
    /// </summary>
    public sealed class PortableRuntimeV2Page : IDisposable
    {
        private readonly PortableRuntimeV2PageManifest manifest;
        private readonly PortableRuntimeV2IndexedGeometry geometry;
        private readonly Mesh unityMesh;
        private readonly PortableRuntimeV2ResourceLease pageLease;
        private readonly PortableRuntimeV2ResourceLease meshLease;
        private readonly int vertexBytes;
        private readonly int indexBytes;
        private readonly int metadataBytes;
        private readonly int meshBytes;
        private readonly PortableRuntimeV2DiagnosticsStore diagnostics;
        private bool disposed;
        private bool commitPending;
        private bool committed;

        internal PortableRuntimeV2Page(
            PortableRuntimeV2PageManifest manifest,
            PortableRuntimeV2IndexedGeometry geometry,
            Mesh unityMesh,
            PortableRuntimeV2ResourceLease pageLease,
            PortableRuntimeV2ResourceLease meshLease,
            int vertexBytes,
            int indexBytes,
            int metadataBytes,
            int meshBytes,
            PortableRuntimeV2DiagnosticsStore diagnostics)
        {
            this.manifest = manifest;
            this.geometry = geometry;
            this.unityMesh = unityMesh;
            this.pageLease = pageLease;
            this.meshLease = meshLease;
            this.vertexBytes = vertexBytes;
            this.indexBytes = indexBytes;
            this.metadataBytes = metadataBytes;
            this.meshBytes = meshBytes;
            this.diagnostics = diagnostics;
            this.commitPending = true;
        }

        public PortableRuntimeV2PageManifest Manifest
        {
            get { return manifest; }
        }

        public PortableRuntimeV2IndexedGeometry Geometry
        {
            get { return geometry; }
        }

        public Mesh UnityMesh
        {
            get { return unityMesh; }
        }

        public bool IsDisposed
        {
            get { return disposed; }
        }

        public bool IsCommitPending
        {
            get { return commitPending && !disposed && !committed; }
        }

        public bool IsCommitted
        {
            get { return committed && !disposed; }
        }

        internal void Commit()
        {
            if (disposed)
                throw new InvalidOperationException("Cannot commit a disposed V2 page.");
            if (committed)
                return;
            if (!commitPending)
                throw new InvalidOperationException("V2 page is not pending commit.");

            if (diagnostics != null)
            {
                diagnostics.AdjustPageState(
                    manifest.GenerationToken.WorldGenerationId,
                    PortableRuntimeV2PageState.CommitPending,
                    -1);
                diagnostics.AdjustPageState(
                    manifest.GenerationToken.WorldGenerationId,
                    PortableRuntimeV2PageState.Visible,
                    1);
                diagnostics.AdjustPageBudgetCounts(
                    manifest.GenerationToken.WorldGenerationId,
                    1,
                    0,
                    1,
                    0);
                diagnostics.RecordPageCommitted(manifest.GenerationToken.WorldGenerationId);
            }

            commitPending = false;
            committed = true;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;

            if (diagnostics != null)
            {
                try
                {
                    diagnostics.AdjustResource(
                        manifest.GenerationToken.WorldGenerationId,
                        PortableRuntimeV2DiagnosticResourceCategory.Vertex,
                        -1,
                        -vertexBytes);
                    diagnostics.AdjustResource(
                        manifest.GenerationToken.WorldGenerationId,
                        PortableRuntimeV2DiagnosticResourceCategory.Index,
                        -1,
                        -indexBytes);
                    diagnostics.AdjustResource(
                        manifest.GenerationToken.WorldGenerationId,
                        PortableRuntimeV2DiagnosticResourceCategory.Metadata,
                        -1,
                        -metadataBytes);
                    if (meshBytes > 0)
                    {
                        diagnostics.AdjustResource(
                            manifest.GenerationToken.WorldGenerationId,
                            PortableRuntimeV2DiagnosticResourceCategory.Mesh,
                            -1,
                            -meshBytes);
                    }
                    if (committed)
                    {
                        diagnostics.AdjustPageState(
                            manifest.GenerationToken.WorldGenerationId,
                            PortableRuntimeV2PageState.Visible,
                            -1);
                        diagnostics.AdjustPageBudgetCounts(
                            manifest.GenerationToken.WorldGenerationId,
                            -1,
                            0,
                            -1,
                            0);
                        diagnostics.RecordPageRetired(manifest.GenerationToken.WorldGenerationId);
                    }
                    else if (commitPending)
                    {
                        diagnostics.AdjustPageState(
                            manifest.GenerationToken.WorldGenerationId,
                            PortableRuntimeV2PageState.CommitPending,
                            -1);
                    }
                }
                catch
                {
                    PortableRuntimeV2Diagnostics.RecordObserverError();
                }
            }

            PortableRuntimeV2Ownership.Release(meshLease);
            PortableRuntimeV2Ownership.Release(pageLease);

            if (unityMesh != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(unityMesh);
                else
                    UnityEngine.Object.DestroyImmediate(unityMesh);
            }
        }
    }

    public sealed class PortableRuntimeV2PageRegistry : IDisposable
    {
        private readonly PortableRuntimeV2AtomicPageSlot<PortableRuntimeV2Page> pageSlot =
            new PortableRuntimeV2AtomicPageSlot<PortableRuntimeV2Page>();

        public PortableRuntimeV2Page CurrentPage
        {
            get { return pageSlot.Current; }
        }

        public PortableRuntimeV2PageBuildResult Build(
            PortableRuntimeV2RmbSourceTarget target,
            PortableRuntimeV2GenerationToken generationToken,
            PortableRuntimeV2PageBuildOptions options = null)
        {
            PortableRuntimeV2PageBuildResult result = PortableRuntimeV2PageBuilder.Build(target, generationToken, options);
            if (!result.Succeeded || result.Page == null)
                return result;

            PortableRuntimeV2Page candidate = result.Page;
            PortableRuntimeV2Page previous = pageSlot.Current;
            PortableRuntimeV2GenerationToken currentToken = PortableRuntimeV2Generation.CaptureToken();
            string commitError;
            if (!PortableRuntimeV2PageCommitGuard.Validate(candidate, generationToken, currentToken, out commitError))
            {
                candidate.Dispose();
                result.Succeeded = false;
                result.FailureReason = commitError;
                result.RejectionReason = PortableRuntimeV2RejectionReason.CommitFailed;
                result.Page = null;
                return result;
            }

            if (!pageSlot.TryPublish(
                candidate,
                delegate (PortableRuntimeV2Page pageToPublish)
                {
                    return pageToPublish != null && pageToPublish.IsCommitPending;
                },
                out commitError))
            {
                candidate.Dispose();
                result.Succeeded = false;
                result.FailureReason = commitError;
                result.RejectionReason = PortableRuntimeV2RejectionReason.CommitFailed;
                result.Page = null;
                return result;
            }

            try
            {
                candidate.Commit();
            }
            catch (Exception exception)
            {
                pageSlot.Restore(previous);
                candidate.Dispose();
                result.Succeeded = false;
                result.FailureReason = "Atomic page publish failed before visibility: " + exception.Message;
                result.RejectionReason = PortableRuntimeV2RejectionReason.CommitFailed;
                result.Page = null;
                return result;
            }

            if (previous != null)
                previous.Dispose();
            return result;
        }

        public void Clear()
        {
            PortableRuntimeV2Page current = pageSlot.Current;
            if (current == null)
                return;
            pageSlot.Restore(null);
            current.Dispose();
        }

        public void Dispose()
        {
            Clear();
        }
    }
}
