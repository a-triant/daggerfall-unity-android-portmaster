#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development-only whole-root enemy culling experiment. The stock enemy
    /// remains the sole gameplay actor; this switch only pauses distant roots.
    /// It is off by default and is never consulted by the RK3326 profile.
    /// </summary>
    public static class PortableRuntimeV2DungeonEnemyRootCulling
    {
        internal const float SleepDistance = 320f;
        internal const float WakeDistance = 300f;
        internal const float StableOutOfRangeSeconds = 1.1f;

        static bool enabled;
        static bool saveEventsRegistered;
        static int activeMissileCount;
        static long sleepEvents;
        static long wakeEvents;
        static float enabledAtRealtime;
        static PortableRuntimeV2DungeonEnemyRootCullingDriver driver;

        public static bool Enabled
        {
            get { return enabled; }
            set
            {
                if (enabled == value)
                    return;

                if (value)
                    Enable();
                else
                    DisableAndRestore();
            }
        }

        public static long SleepEvents { get { return sleepEvents; } }
        public static long WakeEvents { get { return wakeEvents; } }
        public static int ActiveMissileCount { get { return activeMissileCount; } }

        static void Enable()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Dungeon enemy root culling can only be enabled during Play Mode.");
                return;
            }

            GameObject managerObject = new GameObject("Portable Runtime V2 Dungeon Enemy Root Culling");
            managerObject.hideFlags = HideFlags.HideInHierarchy;
            UnityEngine.Object.DontDestroyOnLoad(managerObject);
            driver = managerObject.AddComponent<PortableRuntimeV2DungeonEnemyRootCullingDriver>();
            enabledAtRealtime = Time.realtimeSinceStartup;
            sleepEvents = 0;
            wakeEvents = 0;
            activeMissileCount = UnityEngine.Object.FindObjectsOfType<DaggerfallMissile>().Length;
            enabled = true;
            RegisterSaveEvents();
            driver.RequestRefresh();
            if (activeMissileCount > 0)
                driver.WakeAll("missile already active");
        }

        public static void DisableAndRestore()
        {
            enabled = false;
            activeMissileCount = 0;
            UnregisterSaveEvents();

            PortableRuntimeV2DungeonEnemyRootCullingDriver oldDriver = driver;
            driver = null;
            if (!oldDriver)
                return;

            oldDriver.RestoreAll("feature disabled");
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(oldDriver.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(oldDriver.gameObject);
        }

        internal static bool TryGetDriverSession(
            out DaggerfallDungeon dungeon,
            out DaggerfallEntityBehaviour player,
            out GameManager gameManager)
        {
            return PortableRuntimeV2DungeonEnemyDormancy.TryGetRootCullContext(
                out dungeon, out player, out gameManager);
        }

        internal static bool TryInspectActor(
            EnemySenses senses,
            DaggerfallDungeon dungeon,
            out ulong loadID,
            out bool sourceEligible,
            out bool targetRelated,
            out bool safeToSleep)
        {
            return PortableRuntimeV2DungeonEnemyDormancy.TryInspectRootCullActor(
                senses, dungeon, out loadID, out sourceEligible,
                out targetRelated, out safeToSleep);
        }

        public static void Wake(Component component)
        {
            if (enabled && driver && component)
                driver.Wake(component, "state mutation");
        }

        public static void NotifyTargetAssignment(
            EnemySenses owner,
            DaggerfallEntityBehaviour oldTarget,
            DaggerfallEntityBehaviour newTarget)
        {
            if (!enabled || !driver)
                return;

            driver.Wake(owner, "target changed");
            driver.Wake(oldTarget, "target released");
            driver.Wake(newTarget, "became a target");
        }

        public static void NotifyActorLifecycleChanged()
        {
            if (enabled && driver)
                driver.RequestRefresh();
        }

        public static void WakeCandidatesWithinSight(EnemySenses source)
        {
            if (enabled && driver)
                driver.WakeCandidatesWithinSight(source);
        }

        public static void SuspendForWorldMutation(float duration)
        {
            if (enabled && driver)
                driver.SuspendForWorldMutation(duration);
        }

        public static void WakeAllForWorldMutation()
        {
            if (enabled && driver)
                driver.WakeAll("global enemy/world mutation");
        }

        public static void MissileActivated()
        {
            if (!enabled)
                return;

            activeMissileCount++;
            if (driver)
                driver.WakeAll("projectile active");
        }

        public static void MissileDeactivated()
        {
            if (enabled && activeMissileCount > 0)
                activeMissileCount--;
        }

        internal static void RecordSleep()
        {
            sleepEvents++;
        }

        internal static void RecordWake()
        {
            wakeEvents++;
        }

        internal static float EventsPerSecond(long eventCount)
        {
            float elapsed = Mathf.Max(1f, Time.realtimeSinceStartup - enabledAtRealtime);
            return eventCount / elapsed;
        }

        internal static void DriverDestroyed(
            PortableRuntimeV2DungeonEnemyRootCullingDriver destroyedDriver)
        {
            if (driver != destroyedDriver)
                return;

            driver = null;
            enabled = false;
            activeMissileCount = 0;
            UnregisterSaveEvents();
        }

        public static string GetDiagnosticSummary()
        {
            return driver
                ? driver.GetDiagnosticSummary()
                : string.Format(
                    "enabled={0}; driver=none; activeMissiles={1}; sleepEvents={2}; wakeEvents={3}",
                    enabled, activeMissileCount, sleepEvents, wakeEvents);
        }

        static void RegisterSaveEvents()
        {
            if (saveEventsRegistered)
                return;

            SaveLoadManager.OnSave += OnSave;
            SaveLoadManager.OnStartLoad += OnStartLoad;
            SaveLoadManager.OnLoad += OnLoad;
            saveEventsRegistered = true;
        }

        static void UnregisterSaveEvents()
        {
            if (!saveEventsRegistered)
                return;

            SaveLoadManager.OnSave -= OnSave;
            SaveLoadManager.OnStartLoad -= OnStartLoad;
            SaveLoadManager.OnLoad -= OnLoad;
            saveEventsRegistered = false;
        }

        static void OnSave(SaveData_v1 saveData)
        {
            // The stock state manager serializes registered SerializableEnemy
            // instances before this event; restore ownership as the save ends.
            DisableAndRestore();
        }

        static void OnStartLoad(SaveData_v1 saveData)
        {
            DisableAndRestore();
        }

        static void OnLoad(SaveData_v1 saveData)
        {
            DisableAndRestore();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForRuntimeSession()
        {
            enabled = false;
            saveEventsRegistered = false;
            activeMissileCount = 0;
            sleepEvents = 0;
            wakeEvents = 0;
            enabledAtRealtime = 0f;
            driver = null;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterAssemblyReloadSafety()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= DisableAndRestore;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisableAndRestore;
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Enemy Root Culling/Toggle Development Candidate")]
        static void ToggleMenuItem()
        {
            Enabled = !Enabled;
            Debug.Log(GetDiagnosticSummary());
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Enemy Root Culling/Toggle Development Candidate", true)]
        static bool ToggleMenuItemValidate()
        {
            UnityEditor.Menu.SetChecked(
                "Daggerfall Tools/Portable Runtime V2/Enemy Root Culling/Toggle Development Candidate",
                Enabled);
            return true;
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Enemy Root Culling/Log Candidate State")]
        static void LogCandidateState()
        {
            Debug.Log(GetDiagnosticSummary());
        }
#endif
    }

}
#endif
