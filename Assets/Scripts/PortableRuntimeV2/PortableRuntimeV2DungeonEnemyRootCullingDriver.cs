#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    internal sealed class PortableRuntimeV2DungeonEnemyRootCullingDriver : MonoBehaviour
    {
        sealed class Candidate
        {
            public GameObject root;
            public EnemySenses senses;
            public DaggerfallEnemy enemy;
            public ulong loadID;
            public int instanceID;
            public int sceneHandle;
            public float outOfRangeSince = -1f;
            public bool dormant;
        }

        readonly Dictionary<int, Candidate> candidates = new Dictionary<int, Candidate>(192);
        readonly List<Candidate> sleepQueue = new List<Candidate>(64);
        readonly List<int> staleCandidates = new List<int>(16);
        DaggerfallDungeon currentDungeon;
        bool changingRootState;
        int nextRefreshFrame;
        int activeMissilesAtLastRefresh;
        float suspendedUntilUnscaledTime;
        string lastSummary = "session=not sampled";

        void Update()
        {
            if (!PortableRuntimeV2DungeonEnemyRootCulling.Enabled)
                return;

            if (!PortableRuntimeV2DungeonEnemyRootCulling.TryGetDriverSession(
                out DaggerfallDungeon dungeon,
                out DaggerfallEntityBehaviour player,
                out GameManager gameManager))
            {
                RestoreAll("dungeon session unavailable");
                if (currentDungeon)
                    PortableRuntimeV2DungeonEnemyDormancy.ResetRootCullSessionCache();
                currentDungeon = null;
                lastSummary = "enabled=true; session=unavailable; allOwnedRoots=0";
                return;
            }

            if ((SaveLoadManager.Instance && SaveLoadManager.Instance.LoadInProgress) ||
                !gameManager.IsPlayingGame() || Time.timeScale <= 0f ||
                gameManager.DisableAI || gameManager.PlayerEntity == null ||
                gameManager.PlayerEntity.NoTargetMode)
            {
                RestoreAll("gameplay not eligible");
                currentDungeon = dungeon;
                lastSummary = "enabled=true; session=gameplay-gated; allOwnedRoots=0";
                return;
            }

            if (currentDungeon != dungeon)
            {
                RestoreAll("dungeon changed");
                PortableRuntimeV2DungeonEnemyDormancy.ResetRootCullSessionCache();
                currentDungeon = dungeon;
                nextRefreshFrame = 0;
            }

            if (PortableRuntimeV2DungeonEnemyRootCulling.ActiveMissileCount > 0 ||
                Time.unscaledTime < suspendedUntilUnscaledTime)
            {
                activeMissilesAtLastRefresh = PortableRuntimeV2DungeonEnemyRootCulling.ActiveMissileCount;
                WakeAll("projectile active");
                lastSummary = string.Format(
                    "enabled=true; session=dungeon; activeMissiles={0}; allOwnedRoots={1}",
                    activeMissilesAtLastRefresh, DormantCount);
                return;
            }

            WakeDormantWithinBoundary(player.transform.position);
            if (Time.frameCount < nextRefreshFrame)
                return;

            nextRefreshFrame = Time.frameCount + 12;
            RefreshCandidates(dungeon, player, gameManager);
        }

        int DormantCount
        {
            get
            {
                int count = 0;
                foreach (Candidate candidate in candidates.Values)
                {
                    if (candidate.dormant && candidate.root)
                        count++;
                }
                return count;
            }
        }

        public void RequestRefresh()
        {
            nextRefreshFrame = 0;
        }

        public void SuspendForWorldMutation(float duration)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f)
            {
                suspendedUntilUnscaledTime = float.PositiveInfinity;
                WakeAll("uncertain world mutation duration");
                return;
            }

            suspendedUntilUnscaledTime = Mathf.Max(
                suspendedUntilUnscaledTime, Time.unscaledTime + duration + 0.25f);
            WakeAll("moving world geometry");
        }

        public void WakeCandidatesWithinSight(EnemySenses source)
        {
            if (changingRootState || !source)
                return;

            DaggerfallEnemy sourceEnemy = source.GetComponent<DaggerfallEnemy>();
            DaggerfallMobileUnit sourceMobile = sourceEnemy
                ? sourceEnemy.MobileUnit as DaggerfallMobileUnit
                : null;
            if (!sourceEnemy || !sourceMobile)
            {
                WakeAll("uncertain target query source");
                return;
            }

            float sightRange = source.SightRadius + sourceMobile.Enemy.SightModifier;
            if (float.IsNaN(sightRange) || float.IsInfinity(sightRange) || sightRange < 0f)
            {
                WakeAll("uncertain target query range");
                return;
            }

            float sightRangeSquared = sightRange * sightRange;
            Vector3 sourcePosition = source.transform.position;
            staleCandidates.Clear();
            foreach (KeyValuePair<int, Candidate> pair in candidates)
            {
                Candidate candidate = pair.Value;
                if (!candidate.root || !candidate.dormant)
                    continue;

                Vector3 delta = sourcePosition - candidate.root.transform.position;
                float distanceSquared = delta.sqrMagnitude;
                if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared))
                {
                    WakeCandidate(candidate, "uncertain target distance");
                    continue;
                }

                if (distanceSquared <= sightRangeSquared)
                    WakeCandidate(candidate, "target acquisition range");
            }
            staleCandidates.Clear();
        }

        public void Wake(Component component, string reason)
        {
            if (changingRootState || !component)
                return;

            EnemySenses senses = component.GetComponent<EnemySenses>();
            if (!senses)
                senses = component.GetComponentInParent<EnemySenses>();
            if (!senses)
                return;

            int id = senses.gameObject.GetInstanceID();
            if (candidates.TryGetValue(id, out Candidate candidate) && candidate.dormant)
                WakeCandidate(candidate, reason);
        }

        public void WakeAll(string reason)
        {
            if (changingRootState)
                return;

            foreach (Candidate candidate in candidates.Values)
            {
                if (candidate.dormant)
                    WakeCandidate(candidate, reason);
            }
            RequestRefresh();
        }

        void WakeDormantWithinBoundary(Vector3 playerPosition)
        {
            float wakeDistanceSquared =
                PortableRuntimeV2DungeonEnemyRootCulling.WakeDistance *
                PortableRuntimeV2DungeonEnemyRootCulling.WakeDistance;
            staleCandidates.Clear();

            foreach (KeyValuePair<int, Candidate> pair in candidates)
            {
                Candidate candidate = pair.Value;
                if (!candidate.root || !candidate.enemy || !candidate.senses)
                {
                    staleCandidates.Add(pair.Key);
                    continue;
                }

                if (!candidate.dormant)
                    continue;

                if (candidate.root.GetInstanceID() != candidate.instanceID ||
                    candidate.enemy.LoadID != candidate.loadID ||
                    candidate.root.scene.handle != candidate.sceneHandle ||
                    !currentDungeon || candidate.root.scene != currentDungeon.gameObject.scene)
                {
                    WakeCandidate(candidate, "identity or scene changed");
                    staleCandidates.Add(pair.Key);
                    continue;
                }

                Vector3 delta = playerPosition - candidate.root.transform.position;
                float distanceSquared = delta.sqrMagnitude;
                if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared) ||
                    distanceSquared <= wakeDistanceSquared)
                    WakeCandidate(candidate, "wake distance");
            }

            for (int i = 0; i < staleCandidates.Count; i++)
                candidates.Remove(staleCandidates[i]);
        }

        void RefreshCandidates(
            DaggerfallDungeon dungeon,
            DaggerfallEntityBehaviour player,
            GameManager gameManager)
        {
            int totalRoots = 0;
            int sourceEligible = 0;
            int dormant = 0;
            int awakeByDistance = 0;
            int awakeBySemantics = 0;
            int awakeByTarget = 0;
            int questOrSpecial = 0;
            int failedIdentity = 0;
            int invalidContext = 0;
            int hysteresisBand = 0;
            int stabilityWait = 0;
            int stockInactive = 0;
            int modActors = 0;
            int cityWatch = 0;
            float playerX = player.transform.position.x;
            float playerY = player.transform.position.y;
            float playerZ = player.transform.position.z;
            float sleepDistance = PortableRuntimeV2DungeonEnemyRootCulling.SleepDistance;
            float wakeDistance = PortableRuntimeV2DungeonEnemyRootCulling.WakeDistance;
            float sleepDistanceSquared = sleepDistance * sleepDistance;
            float wakeDistanceSquared = wakeDistance * wakeDistance;
            float now = Time.unscaledTime;
            sleepQueue.Clear();
            staleCandidates.Clear();

            foreach (GameObject root in ActiveGameObjectDatabase.GetActiveEnemyObjects(true))
            {
                if (!root)
                    continue;

                totalRoots++;
                int instanceID = root.GetInstanceID();
                if (candidates.TryGetValue(instanceID, out Candidate existing) && existing.dormant)
                {
                    dormant++;
                    continue;
                }

                if (!root.activeInHierarchy)
                {
                    stockInactive++;
                    if (existing != null)
                        staleCandidates.Add(instanceID);
                    continue;
                }

                if (root.scene != dungeon.gameObject.scene)
                    continue;

                EnemySenses senses = root.GetComponent<EnemySenses>();
                DaggerfallEnemy enemy = root.GetComponent<DaggerfallEnemy>();
                if (!senses || !enemy)
                {
                    invalidContext++;
                    continue;
                }

                bool inspected = PortableRuntimeV2DungeonEnemyRootCulling.TryInspectActor(
                    senses, dungeon, out ulong loadID, out bool identityValid,
                    out bool targetRelated, out bool safeToSleep);
                if (!inspected)
                {
                    invalidContext++;
                    if (existing != null)
                        existing.outOfRangeSince = -1f;
                    continue;
                }

                bool special = IsQuestOrSpecialActor(senses, enemy, out bool isCityWatch);
                if (isCityWatch)
                    cityWatch++;
                if (special)
                    questOrSpecial++;

                if (!identityValid)
                {
                    failedIdentity++;
                    if (existing != null)
                    {
                        existing.outOfRangeSince = -1f;
                        staleCandidates.Add(instanceID);
                    }
                    continue;
                }

                sourceEligible++;
                Candidate candidate = existing;
                if (candidate == null || candidate.root != root || candidate.senses != senses ||
                    candidate.enemy != enemy || candidate.loadID != loadID)
                {
                    candidate = new Candidate
                    {
                        root = root,
                        senses = senses,
                        enemy = enemy,
                        loadID = loadID,
                        instanceID = instanceID,
                        sceneHandle = root.scene.handle,
                    };
                    candidates[instanceID] = candidate;
                }

                if (special || !safeToSleep)
                {
                    candidate.outOfRangeSince = -1f;
                    if (targetRelated)
                        awakeByTarget++;
                    else if (!special)
                        awakeBySemantics++;
                    continue;
                }

                Vector3 actorPosition = root.transform.position;
                float dx = playerX - actorPosition.x;
                float dy = playerY - actorPosition.y;
                float dz = playerZ - actorPosition.z;
                float distanceSquared = (dx * dx) + (dy * dy) + (dz * dz);
                if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared))
                {
                    invalidContext++;
                    candidate.outOfRangeSince = -1f;
                    continue;
                }

                if (distanceSquared <= wakeDistanceSquared)
                {
                    awakeByDistance++;
                    candidate.outOfRangeSince = -1f;
                    continue;
                }

                if (distanceSquared <= sleepDistanceSquared)
                {
                    hysteresisBand++;
                    candidate.outOfRangeSince = -1f;
                    continue;
                }

                if (candidate.outOfRangeSince < 0f)
                {
                    candidate.outOfRangeSince = now;
                    stabilityWait++;
                    continue;
                }

                if (now - candidate.outOfRangeSince <
                    PortableRuntimeV2DungeonEnemyRootCulling.StableOutOfRangeSeconds)
                {
                    stabilityWait++;
                    continue;
                }

                sleepQueue.Add(candidate);
            }

            for (int i = 0; i < staleCandidates.Count; i++)
                candidates.Remove(staleCandidates[i]);

            for (int i = 0; i < sleepQueue.Count; i++)
            {
                Candidate candidate = sleepQueue[i];
                if (!candidate.root || !candidate.root.activeInHierarchy ||
                    !candidate.enemy || candidate.enemy.LoadID != candidate.loadID)
                    continue;

                // Decisions are gathered before changing roots so the shared
                // target-reference index remains valid throughout this pass.
                candidate.dormant = true;
                candidate.outOfRangeSince = -1f;
                changingRootState = true;
                candidate.root.SetActive(false);
                changingRootState = false;
                PortableRuntimeV2DungeonEnemyRootCulling.RecordSleep();
            }

            lastSummary = string.Format(
                "enabled=true; session=dungeon; totalRoots={0}; sourceEligible={1}; ownedInactive={2}; " +
                "awakeDistance={3}; awakeSemantics={4}; awakeTarget={5}; questSpecial={6}; cityWatch={7}; " +
                "modsExcluded={8}; failedIdentity={9}; invalidContext={10}; hysteresisBand={11}; " +
                "stabilityWait={12}; stockInactive={13}; activeMissiles={14}; sleepEvents={15} ({16:F3}/s); " +
                "wakeEvents={17} ({18:F3}/s)",
                totalRoots, sourceEligible, DormantCount, awakeByDistance, awakeBySemantics,
                awakeByTarget, questOrSpecial, cityWatch, modActors, failedIdentity, invalidContext,
                hysteresisBand, stabilityWait, stockInactive,
                PortableRuntimeV2DungeonEnemyRootCulling.ActiveMissileCount,
                PortableRuntimeV2DungeonEnemyRootCulling.SleepEvents,
                PortableRuntimeV2DungeonEnemyRootCulling.EventsPerSecond(
                    PortableRuntimeV2DungeonEnemyRootCulling.SleepEvents),
                PortableRuntimeV2DungeonEnemyRootCulling.WakeEvents,
                PortableRuntimeV2DungeonEnemyRootCulling.EventsPerSecond(
                    PortableRuntimeV2DungeonEnemyRootCulling.WakeEvents));
        }

        bool IsQuestOrSpecialActor(
            EnemySenses senses,
            DaggerfallEnemy enemy,
            out bool isCityWatch)
        {
            isCityWatch = false;
            if (!senses || !enemy)
                return true;

            DaggerfallMobileUnit mobile = enemy.MobileUnit as DaggerfallMobileUnit;
            isCityWatch = mobile && mobile.Enemy.ID == (int)MobileTypes.Knight_CityWatch;
            return enemy.QuestSpawn || senses.QuestBehaviour != null || isCityWatch;
        }

        public void RestoreAll(string reason)
        {
            if (candidates.Count == 0)
                return;

            changingRootState = true;
            foreach (Candidate candidate in candidates.Values)
            {
                if (candidate.dormant && candidate.root && !candidate.root.activeSelf)
                {
                    candidate.dormant = false;
                    candidate.root.SetActive(true);
                }
                else
                {
                    candidate.dormant = false;
                }
            }
            changingRootState = false;
            candidates.Clear();
            sleepQueue.Clear();
            staleCandidates.Clear();
        }

        void WakeCandidate(Candidate candidate, string reason)
        {
            if (changingRootState || candidate == null || !candidate.dormant)
                return;

            candidate.dormant = false;
            candidate.outOfRangeSince = -1f;
            if (candidate.root && !candidate.root.activeSelf)
            {
                changingRootState = true;
                candidate.root.SetActive(true);
                changingRootState = false;
            }
            PortableRuntimeV2DungeonEnemyRootCulling.RecordWake();
        }

        public string GetDiagnosticSummary()
        {
            return lastSummary + string.Format(
                "; managerRecords={0}; ownedInactiveNow={1}",
                candidates.Count, DormantCount);
        }

        void OnDestroy()
        {
            RestoreAll("manager destroyed");
            PortableRuntimeV2DungeonEnemyRootCulling.DriverDestroyed(this);
        }
    }
}
#endif
