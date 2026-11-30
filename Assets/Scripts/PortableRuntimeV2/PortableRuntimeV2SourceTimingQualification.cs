#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Canonical source-timing qualification predicate. The frame-work
    /// diagnostics owner delegates to this exact method so both diagnostic
    /// surfaces use the same ready/playing/exterior/reposition semantics.
    /// </summary>
    public static class PortableRuntimeV2SourceTimingQualification
    {
        public static bool TryGetState(
            out Vector3 position,
            out int mapPixelX,
            out int mapPixelY,
            out bool settled,
            out bool exterior)
        {
            position = Vector3.zero;
            mapPixelX = 0;
            mapPixelY = 0;
            settled = false;
            exterior = false;

            try
            {
                if (!GameManager.HasInstance)
                    return false;

                GameManager gameManager = GameManager.Instance;
                if (gameManager == null || !gameManager.IsPlayingGame())
                    return false;

                StreamingWorld streamingWorld = gameManager.StreamingWorld;
                PlayerGPS playerGps = gameManager.PlayerGPS;
                PlayerEnterExit playerEnterExit = gameManager.PlayerEnterExit;
                if (streamingWorld == null || playerGps == null || playerEnterExit == null ||
                    !streamingWorld.IsReady)
                    return false;

                position = playerGps.transform.position;
                mapPixelX = streamingWorld.MapPixelX;
                mapPixelY = streamingWorld.MapPixelY;
                exterior = !playerEnterExit.IsPlayerInside;
                settled = !streamingWorld.IsRepositioningPlayer;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
#endif
