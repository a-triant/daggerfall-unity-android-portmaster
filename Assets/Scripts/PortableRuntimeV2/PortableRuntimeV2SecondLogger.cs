// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System.Globalization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Writes one line per second with the frame budget and the managed
    /// collection count.
    ///
    /// Thirty-second census windows showed the dungeon dipping from 25 to 21 fps
    /// while the player stood still, which is too coarse to attribute: the dip
    /// can be a single long frame, a periodic collection, or a streaming upload.
    /// One line per second makes that visible without a profiler build.
    ///
    /// Lab gate: DFU_SEC_LOG=1, bounded to 300 lines so it cannot flood a long
    /// session.
    /// </summary>
    internal sealed class PortableRuntimeV2SecondLogger : MonoBehaviour
    {
        private const string Variable = "DFU_SEC_LOG";
        private const int MaximumLines = 300;

        private static int enabledState = -1;
        private static PortableRuntimeV2SecondLogger instance;

        private float windowStart;
        private int frames;
        private int lines;
        private float maxMilliseconds;
        private float totalMilliseconds;
        private bool gcAvailable = true;
        private int lastCollections = -1;

        private static bool Enabled
        {
            get
            {
                if (enabledState < 0)
                    enabledState = System.Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        internal static void Install(Transform owner)
        {
            if (instance != null || !Enabled)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Second Logger");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2SecondLogger>();
        }

        private void Start()
        {
        }

        private void Update()
        {
            float milliseconds = Time.unscaledDeltaTime * 1000f;
            frames++;
            totalMilliseconds += milliseconds;
            if (milliseconds > maxMilliseconds)
                maxMilliseconds = milliseconds;

            if (windowStart <= 0f)
                windowStart = Time.unscaledTime;
            if (Time.unscaledTime - windowStart < 1f)
                return;

            if (lines < MaximumLines && frames > 0)
            {
                lines++;
                int collections = ReadCollections();
                int collectionDelta = collections >= 0 && lastCollections >= 0
                    ? collections - lastCollections
                    : -1;
                if (collections >= 0)
                    lastCollections = collections;

                long heapBytes = 0L;
                bool heapKnown = TryReadHeap(out heapBytes);

                Debug.Log("[PRV2 SEC] t=" +
                    Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) +
                    " fps=" + frames.ToString(CultureInfo.InvariantCulture) +
                    " avgMs=" + (totalMilliseconds / frames).ToString("F1", CultureInfo.InvariantCulture) +
                    " maxMs=" + maxMilliseconds.ToString("F1", CultureInfo.InvariantCulture) +
                    " gc=" + collectionDelta.ToString(CultureInfo.InvariantCulture) +
                    " heapMb=" + (heapKnown
                        ? (heapBytes / (1024L * 1024L)).ToString(CultureInfo.InvariantCulture)
                        : "-"));
            }

            windowStart = Time.unscaledTime;
            frames = 0;
            totalMilliseconds = 0f;
            maxMilliseconds = 0f;
        }

        private int ReadCollections()
        {
            if (!gcAvailable)
                return -1;
            try
            {
                return System.GC.CollectionCount(0);
            }
            catch (System.Exception)
            {
                gcAvailable = false;
                return -1;
            }
        }

        /// <summary>Managed heap in bytes, from the counter the census already uses.</summary>
        private static bool TryReadHeap(out long bytes)
        {
            try
            {
                bytes = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                return true;
            }
            catch (System.Exception)
            {
                bytes = 0L;
                return false;
            }
        }
    }
}
