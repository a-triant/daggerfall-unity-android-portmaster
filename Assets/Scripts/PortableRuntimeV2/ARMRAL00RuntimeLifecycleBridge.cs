#if UNITY_EDITOR
using System;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Editor-only lifecycle notifications for the single qualified ARMRAL00
    /// source. The binding lives on its DaggerfallMesh; this class owns no
    /// renderer registry and never activates presentation by itself.
    /// </summary>
    [InitializeOnLoad]
    public static class ARMRAL00RuntimeLifecycleBridge
    {
        private const string EditorOptInSessionKey = "PortableRuntimeV2.ARMRAL00.LifecycleBridgeOptIn";

        private static bool editorOptInEnabled;
        private static string lastFailure;

        static ARMRAL00RuntimeLifecycleBridge()
        {
            // SessionState survives the Play Mode domain reload, but defaults
            // to off for every new Editor session.
            editorOptInEnabled = SessionState.GetBool(EditorOptInSessionKey, false);
        }

        public static bool IsEditorOptInEnabled { get { return editorOptInEnabled; } }
        public static string LastFailure { get { return lastFailure; } }

        public static bool IsTargetStreamBlock(DFBlock block, int mapId, int gridX, int gridZ)
        {
            ARMRAL00RuntimeSourceContext source = new ARMRAL00RuntimeSourceContext
            {
                SourceArchive = "BLOCKS.BSA",
                SourceBlock = block,
                MapId = mapId,
                GridX = gridX,
                GridZ = gridZ,
            };
            return ARMRAL00RuntimeHybridContract.IsSupportedSourceIdentity(source, out _);
        }

        /// <summary>
        /// Called after the exact streamed block has been constructed and its
        /// location climate pass has completed. It retains the exact candidate
        /// context, but only retains a disabled adapter for the qualified climate
        /// and a valid live source owner.
        /// </summary>
        public static bool NotifyStreamedRmbBuilt(
            StreamingWorld streamingWorld,
            DaggerfallLocation location,
            DFBlock block,
            int mapId,
            int gridX,
            int gridZ,
            GameObject blockRoot)
        {
            if (!editorOptInEnabled || !IsTargetStreamBlock(block, mapId, gridX, gridZ))
                return false;

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (!Application.isPlaying || streamingWorld == null || !streamingWorld.IsReady ||
                location == null || !location.gameObject.activeInHierarchy ||
                dfUnity == null || !dfUnity.IsReady || !dfUnity.IsPathValidated ||
                blockRoot == null || !blockRoot.activeInHierarchy)
            {
                return Fail("ARMRAL00 lifecycle bind skipped because streaming, Arena2, or the block root is not ready.");
            }

            Transform combinedModels = blockRoot.transform.Find("Models/CombinedModels");
            if (combinedModels == null || combinedModels.parent == null ||
                combinedModels.parent.parent != blockRoot.transform)
                return Fail("ARMRAL00 streamed root does not contain the expected Models/CombinedModels path.");

            DaggerfallMesh sourceWindowOwner = combinedModels.GetComponent<DaggerfallMesh>();
            if (sourceWindowOwner == null)
                return Fail("ARMRAL00 CombinedModels source has no DaggerfallMesh window owner.");

            ARMRAL00RuntimeSourceContext source = new ARMRAL00RuntimeSourceContext
            {
                SourceArchive = "BLOCKS.BSA",
                SourceBlock = block,
                MapId = mapId,
                GridX = gridX,
                GridZ = gridZ,
                Climate = sourceWindowOwner.Climate,
                Season = sourceWindowOwner.Season,
                WindowStyle = sourceWindowOwner.WindowStyle,
                BlockGeneration = sourceWindowOwner.NextARMRAL00LifecycleGeneration(),
                BlockRoot = blockRoot,
                CombinedModels = combinedModels,
            };

            if (!ARMRAL00RuntimeHybridContract.IsSupportedSourceIdentity(source, out string error))
                return Fail(error);

            if (sourceWindowOwner.HasARMRAL00LifecycleBinding &&
                !Retire(sourceWindowOwner, "block-replacement", true))
                return false;

            if (!ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out error))
            {
                // The saved WorldTime can apply a different climate after the
                // streamed block's initial location pass. Keep only its exact
                // candidate context so the normal post-material callback can
                // revalidate later; this state cannot activate presentation.
                sourceWindowOwner.SetARMRAL00LifecycleBinding(source, null);
                return Fail(error + " Live source climate=" + source.Climate + "/" + source.Season + "/" + source.WindowStyle + ".");
            }

            ARMRAL00RuntimeOwnerAdapter adapter =
                ARMRAL00RuntimeOwnerAdapter.CreateForSource(source);
            if (!adapter.ValidateForLifecycleBinding(out error))
            {
                adapter.Dispose();
                sourceWindowOwner.SetARMRAL00LifecycleBinding(source, null);
                return Fail(error);
            }

            sourceWindowOwner.SetARMRAL00LifecycleBinding(source, adapter);
            lastFailure = null;
            return true;
        }

        /// <summary>
        /// The source adapter is released before other V2 owners observe or
        /// mutate the original material presentation. Returning false makes
        /// DaggerfallMesh leave the source materials and keys unchanged.
        /// </summary>
        public static bool NotifyBeforeSourceMaterialsChange(DaggerfallMesh sourceWindowOwner)
        {
            if (!editorOptInEnabled || sourceWindowOwner == null ||
                !sourceWindowOwner.HasARMRAL00LifecycleBinding)
                return true;

            ARMRAL00RuntimeOwnerAdapter adapter = sourceWindowOwner.ARMRAL00LifecycleAdapter;
            if (adapter == null)
                return true;

            if (!adapter.NotifySourceMaterialsWillChange(out string error))
                return Fail(error);

            adapter.Dispose();
            sourceWindowOwner.SetARMRAL00LifecycleAdapter(null);
            lastFailure = null;
            return true;
        }

        /// <summary>
        /// Refreshes the retained source context after the normal DaggerfallMesh
        /// and V2 owner callbacks finish. A fresh disabled adapter is retained
        /// only for the exact baked climate and a currently eligible live owner.
        /// </summary>
        public static void NotifyAfterSourceMaterialsChange(DaggerfallMesh sourceWindowOwner)
        {
            if (!editorOptInEnabled || sourceWindowOwner == null ||
                !sourceWindowOwner.HasARMRAL00LifecycleBinding)
                return;

            if (sourceWindowOwner.ARMRAL00LifecycleAdapter != null &&
                !NotifyBeforeSourceMaterialsChange(sourceWindowOwner))
                return;

            ARMRAL00RuntimeSourceContext source = sourceWindowOwner.ARMRAL00LifecycleSource;
            source.Climate = sourceWindowOwner.Climate;
            source.Season = sourceWindowOwner.Season;
            source.WindowStyle = sourceWindowOwner.WindowStyle;
            sourceWindowOwner.UpdateARMRAL00LifecycleSource(source);

            if (!ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out string error))
            {
                lastFailure = error;
                return;
            }

            ARMRAL00RuntimeOwnerAdapter adapter =
                ARMRAL00RuntimeOwnerAdapter.CreateForSource(source);
            if (!adapter.ValidateForLifecycleBinding(out error))
            {
                adapter.Dispose();
                lastFailure = error;
                return;
            }

            sourceWindowOwner.SetARMRAL00LifecycleAdapter(adapter);
            lastFailure = null;
        }

        /// <summary>
        /// Called before StreamingWorld deactivates and destroys a loose
        /// location root. A failed release keeps that root active and tracked
        /// so the normal collection pass can retry cleanup.
        /// </summary>
        public static bool NotifyBeforeStreamedLocationRetirement(GameObject locationRoot)
        {
            if (!editorOptInEnabled || locationRoot == null)
                return true;

            DaggerfallMesh[] sourceOwners = locationRoot.GetComponentsInChildren<DaggerfallMesh>(true);
            for (int i = 0; i < sourceOwners.Length; i++)
            {
                DaggerfallMesh sourceOwner = sourceOwners[i];
                if (sourceOwner != null && sourceOwner.HasARMRAL00LifecycleBinding &&
                    !Retire(sourceOwner, "block-unload", true))
                    return false;
            }

            lastFailure = null;
            return true;
        }

        /// <summary>
        /// Explicit Editor-test-only activation. Stream notifications never
        /// call this method, and the adapter remains disabled by default.
        /// </summary>
        public static bool TryActivateForEditorTest(DaggerfallMesh sourceWindowOwner, out string error)
        {
            error = null;
            if (!editorOptInEnabled || sourceWindowOwner == null ||
                !sourceWindowOwner.HasARMRAL00LifecycleBinding)
            {
                error = "ARMRAL00 lifecycle test has no enabled, bound source.";
                return Fail(error);
            }

            ARMRAL00RuntimeSourceContext source = sourceWindowOwner.ARMRAL00LifecycleSource;
            if (sourceWindowOwner.ARMRAL00LifecycleAdapter == null ||
                source.Climate != sourceWindowOwner.Climate ||
                source.Season != sourceWindowOwner.Season ||
                source.WindowStyle != sourceWindowOwner.WindowStyle ||
                !ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out error))
            {
                if (string.IsNullOrEmpty(error))
                    error = "ARMRAL00 lifecycle adapter is absent or its source climate is stale.";
                return Fail(error);
            }

            ARMRAL00RuntimeOwnerAdapter adapter = sourceWindowOwner.ARMRAL00LifecycleAdapter;
            adapter.SetOptInEnabled(true);
            if (!adapter.TryAcquire(out error))
                return Fail(error);

            lastFailure = null;
            return true;
        }

        public static bool TryReleaseForEditorTest(DaggerfallMesh sourceWindowOwner, out string error)
        {
            error = null;
            if (sourceWindowOwner == null || !sourceWindowOwner.HasARMRAL00LifecycleBinding)
                return true;

            ARMRAL00RuntimeOwnerAdapter adapter = sourceWindowOwner.ARMRAL00LifecycleAdapter;
            if (adapter == null)
                return true;

            if (!adapter.Release("editor-test-opt-out", out error))
                return Fail(error);

            adapter.SetOptInEnabled(false);
            lastFailure = null;
            return true;
        }

        public static bool TryGetBindingForEditorTest(
            DaggerfallMesh sourceWindowOwner,
            out bool isBound,
            out ARMRAL00RuntimeSourceContext source,
            out ARMRAL00RuntimeOwnerAdapter adapter)
        {
            isBound = sourceWindowOwner != null && sourceWindowOwner.HasARMRAL00LifecycleBinding;
            source = isBound
                ? sourceWindowOwner.ARMRAL00LifecycleSource
                : default(ARMRAL00RuntimeSourceContext);
            adapter = isBound ? sourceWindowOwner.ARMRAL00LifecycleAdapter : null;
            return isBound;
        }

        /// <summary>
        /// Isolated fixture seam for lifecycle tests. This stores the existing
        /// owner adapter on the source component; it creates no second registry.
        /// </summary>
        public static bool AttachBackendForEditorTest(
            DaggerfallMesh sourceWindowOwner,
            ARMRAL00RuntimeSourceContext source,
            IARMRAL00RuntimeOwnerBackend backend,
            out ARMRAL00RuntimeOwnerAdapter adapter,
            out string error)
        {
            adapter = null;
            error = null;
            if (!editorOptInEnabled || sourceWindowOwner == null || backend == null ||
                !ARMRAL00RuntimeHybridContract.IsSupportedIdentityAndVariant(source, out error))
            {
                if (string.IsNullOrEmpty(error))
                    error = "ARMRAL00 Editor test binding requires explicit opt-in and a qualified source.";
                return Fail(error);
            }

            if (sourceWindowOwner.HasARMRAL00LifecycleBinding &&
                !Retire(sourceWindowOwner, "block-replacement", true))
            {
                error = lastFailure;
                return false;
            }

            source.BlockGeneration = sourceWindowOwner.NextARMRAL00LifecycleGeneration();
            adapter = new ARMRAL00RuntimeOwnerAdapter(backend);
            sourceWindowOwner.SetARMRAL00LifecycleBinding(source, adapter);
            lastFailure = null;
            return true;
        }

        /// <summary>
        /// Turns the Editor notification bridge off only after all loaded
        /// source bindings have released and cleared successfully.
        /// </summary>
        public static bool SetEditorOptInForEditorTest(bool enabled, out string error)
        {
            error = null;
            if (enabled)
            {
                editorOptInEnabled = true;
                SessionState.SetBool(EditorOptInSessionKey, true);
                lastFailure = null;
                return true;
            }

            if (editorOptInEnabled)
            {
                DaggerfallMesh[] sourceOwners = UnityEngine.Object.FindObjectsOfType<DaggerfallMesh>(true);
                for (int i = 0; i < sourceOwners.Length; i++)
                {
                    DaggerfallMesh sourceOwner = sourceOwners[i];
                    if (sourceOwner != null && sourceOwner.HasARMRAL00LifecycleBinding &&
                        !Retire(sourceOwner, "block-unload", true))
                    {
                        error = lastFailure;
                        return false;
                    }
                }
            }

            editorOptInEnabled = false;
            SessionState.SetBool(EditorOptInSessionKey, false);
            lastFailure = null;
            return true;
        }

        private static bool Retire(DaggerfallMesh sourceWindowOwner, string reason, bool clearBinding)
        {
            if (sourceWindowOwner == null || !sourceWindowOwner.HasARMRAL00LifecycleBinding)
                return true;

            ARMRAL00RuntimeOwnerAdapter adapter = sourceWindowOwner.ARMRAL00LifecycleAdapter;
            if (adapter != null)
            {
                string error;
                bool released = reason == "block-replacement"
                    ? adapter.NotifyBlockReplaced(out error)
                    : adapter.NotifyBlockUnloading(out error);
                if (!released)
                    return Fail(error);

                adapter.Dispose();
            }

            if (clearBinding)
                sourceWindowOwner.ClearARMRAL00LifecycleBinding();
            else
                sourceWindowOwner.SetARMRAL00LifecycleAdapter(null);

            lastFailure = null;
            return true;
        }

        private static bool Fail(string error)
        {
            lastFailure = string.IsNullOrEmpty(error)
                ? "ARMRAL00 lifecycle bridge rejected the source or could not release its owner."
                : error;
            return false;
        }
    }
}
#endif
