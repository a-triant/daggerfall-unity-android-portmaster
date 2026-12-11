using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, bounded counters for the FAR tier, used while diagnosing
    /// whether the owner-selected FAR boundary actually changes what is drawn.
    /// Enabled only by an explicit in-game action (FN+Select opens the manager),
    /// and it stops logging by itself. Nothing here runs otherwise.
    /// </summary>
    public static class PortableRuntimeV2FarAudit
    {
        private const float WindowSeconds = 300f;
        private const float LogIntervalSeconds = 2f;

        private static float until;
        private static float nextLog;
        private static int nearCount;
        private static int midCount;
        private static int farCount;
        private static int nearVisible;
        private static int midVisible;
        private static int farVisible;
        private static int liveProxies;
        private static int proxyVertices;
        private static long stockTriangles;
        private static long proxyTriangles;
        private static int deniedBuilds;
        private static int unavailableBuilds;
        private static int enqueuedBuilds;
        private static int completedBuilds;
        private static int releasedProxies;
        private static int pendingBuilds;

        public static bool Enabled
        {
            get { return Time.realtimeSinceStartup < until; }
        }

        public static void NoteQueue(int pending, int enqueued)
        {
            pendingBuilds = pending;
            if (enqueued > enqueuedBuilds)
                enqueuedBuilds = enqueued;
        }

        public static void Enable(float seconds = WindowSeconds)
        {
            /* Counters accumulate for the whole session: a failure during load
             * must still be visible when the menu is opened later.  Only the
             * periodic log line is gated by Enable. */
            until = Time.realtimeSinceStartup + seconds;
            nextLog = 0f;
            Debug.Log("[PRV2 FARAUDIT] enabled seconds=" + seconds.ToString("F0"));
        }

        public static void NoteTiers(int near, int mid, int far)
        {
            NoteTiers(near, mid, far, 0, 0, 0);
        }

        public static void NoteTiers(int near, int mid, int far,
                                     int nearVis, int midVis, int farVis)
        {
            if (!Enabled)
                return;
            nearCount = near;
            midCount = mid;
            farCount = far;
            nearVisible = nearVis;
            midVisible = midVis;
            farVisible = farVis;
        }

        public static void NoteProxied(int vertices, int sourceTriangles, int candidateTriangles)
        {
            liveProxies++;
            completedBuilds++;
            proxyVertices += vertices;
            stockTriangles += sourceTriangles;
            proxyTriangles += candidateTriangles;
        }

        public static void NoteReleased(int vertices, int sourceTriangles, int candidateTriangles)
        {
            if (liveProxies > 0)
                liveProxies--;
            releasedProxies++;
            proxyVertices -= vertices;
            if (proxyVertices < 0)
                proxyVertices = 0;
            stockTriangles -= sourceTriangles;
            if (stockTriangles < 0)
                stockTriangles = 0;
            proxyTriangles -= candidateTriangles;
            if (proxyTriangles < 0)
                proxyTriangles = 0;
        }

        public static void NoteDenied()
        {
            deniedBuilds++;
        }

        public static void NoteUnavailable()
        {
            unavailableBuilds++;
        }

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= until || now < nextLog)
                return;
            nextLog = now + LogIntervalSeconds;
            int farStart = PortableRuntimeV2DeviceOptimizationSettings.FarStartDistanceMeters;
            Debug.Log("[PRV2 FARAUDIT] farStart=" + farStart +
                " near=" + nearCount + " mid=" + midCount + " far=" + farCount +
                " visNear=" + nearVisible + " visMid=" + midVisible + " visFar=" + farVisible +
                " stockVis=" + (nearVisible + midVisible) + " proxyVis=" + farVisible +
                " proxies=" + liveProxies + " proxyVerts=" + proxyVertices +
                " stockTri=" + stockTriangles + " proxyTri=" + proxyTriangles +
                " savedTri=" + (stockTriangles - proxyTriangles) +
                " pending=" + pendingBuilds + " enqueued=" + enqueuedBuilds +
                " built=" + completedBuilds + " released=" + releasedProxies +
                " denied=" + deniedBuilds + " unavailable=" + unavailableBuilds);
        }
    }
}
