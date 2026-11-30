#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Builds an isolated Stage D atlas page from the already committed Stage B/C
    /// proof. This never attaches a renderer, changes suppression, or replaces a
    /// stock scene material.
    /// </summary>
    public static class PortableRuntimeV2StageDEditor
    {
        private static PortableRuntimeV2StageDProofRegistry registry;

        public static PortableRuntimeV2StageDPage CurrentTransientPage
        {
            get { return registry == null ? null : registry.CurrentPage; }
        }

        [MenuItem("Portable Runtime V2/Stage D/Build Isolated Atlas A-B From Current Stage B Page")]
        public static void BuildIsolatedAtlasProofPage()
        {
            PortableRuntimeV2Page sourcePage = PortableRuntimeV2StageBEditor.CurrentTransientPage;
            if (sourcePage == null || !sourcePage.IsCommitted)
            {
                Debug.LogWarning(
                    "Portable Runtime V2 Stage D: build and commit the Stage B/C transient proof page first. " +
                    "No Stage D page was published.");
                return;
            }

            PortableRuntimeV2GenerationToken token = PortableRuntimeV2Generation.CaptureToken();
            if (!token.IsValid)
            {
                Debug.LogWarning(
                    "Portable Runtime V2 Stage D: no current Stage A generation token is available. " +
                    "Enter Play Mode with the configured development data, then retry.");
                return;
            }

            if (registry == null)
                registry = new PortableRuntimeV2StageDProofRegistry();

            PortableRuntimeV2StageDPageBuildResult result = registry.Build(
                sourcePage,
                token,
                new PortableRuntimeV2StageDPageBuildOptions
                {
                    CreateReferenceRepresentation = true,
                });
            if (!result.Succeeded)
            {
                Debug.LogWarning("Portable Runtime V2 Stage D proof rejected: " + result.FailureReason);
                return;
            }

            Debug.Log(FormatSummary(result.Manifest));
        }

        [MenuItem("Portable Runtime V2/Stage D/Clear Isolated Atlas Proof Page")]
        public static void ClearIsolatedAtlasProofPage()
        {
            if (registry != null)
            {
                registry.Dispose();
                registry = null;
            }
            Debug.Log("Portable Runtime V2 Stage D isolated atlas proof-page resources released.");
        }

        private static string FormatSummary(PortableRuntimeV2StageDPageManifest manifest)
        {
            PortableRuntimeV2StageDAtlasManifest atlas = manifest.Atlas;
            return string.Format(
                "Portable Runtime V2 Stage D isolated atlas proof published: target={0}, sourceTextures={1}, atlas={2}x{3}, usedArea={4}, gutter={5}, mips={6}, gutterSafeMips={7}, triangles={8}, vertices={9}, indices={10}, v2MaterialSubmesh=1/1, referenceMaterialsSubmeshes={11}/{12}, ownershipBytes={13}, atlasHash=0x{14:X16}.",
                PortableRuntimeV2StageBEditor.CurrentTransientPage.Manifest.TargetIdentity,
                atlas.SourceTextureCount,
                atlas.Width,
                atlas.Height,
                atlas.UsedArea,
                atlas.Gutter,
                atlas.MipCount,
                atlas.GutterSafeMipCount,
                manifest.OutputTriangleCount,
                manifest.OutputVertexCount,
                manifest.IndexCount,
                manifest.ReferenceMaterialCount,
                manifest.ReferenceSubmeshCount,
                manifest.OwnershipBytes,
                manifest.CanonicalAtlasHash);
        }
    }
}
#endif
