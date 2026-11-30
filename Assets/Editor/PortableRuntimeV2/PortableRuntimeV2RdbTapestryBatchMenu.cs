using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Editor-only A/B controls for the per-RDB passive tapestry renderer.
    /// The runtime manager always starts in legacy mode.
    /// </summary>
    internal static class PortableRuntimeV2RdbTapestryBatchMenu
    {
        private const string LegacyItem =
            "Daggerfall Tools/Portable Runtime V2/Diagnostics/RDB Tapestry Batching OFF (Legacy)";
        private const string BatchedItem =
            "Daggerfall Tools/Portable Runtime V2/Diagnostics/RDB Tapestry Batching ON (Batched)";

        [MenuItem(LegacyItem)]
        private static void UseLegacy()
        {
            int count = PortableRuntimeV2RdbTapestryBatch.SetAllActiveDiagnosticBatching(false);
            if (count == 0)
                Debug.Log("RDB tapestry diagnostic: no active initialized block managers were found.");
            else
                Debug.LogFormat("RDB tapestry diagnostic: restored legacy renderers on {0} active RDB block(s).", count);
        }

        [MenuItem(BatchedItem)]
        private static void UseBatched()
        {
            int count = PortableRuntimeV2RdbTapestryBatch.SetAllActiveDiagnosticBatching(true);
            if (count == 0)
                Debug.Log("RDB tapestry diagnostic: no active initialized block managers were found.");
            else
                Debug.LogFormat("RDB tapestry diagnostic: requested bounded visual batching on {0} active RDB block(s).", count);
        }
    }
}
