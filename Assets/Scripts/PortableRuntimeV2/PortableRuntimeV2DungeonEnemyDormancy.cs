#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development-only, runtime-only reduction of distant dungeon enemy sensing.
    /// It never disables an actor or any of its gameplay, physics, presentation,
    /// effect, quest, or save components.
    /// </summary>
    public static class PortableRuntimeV2DungeonEnemyDormancy
    {
        const float MarkerPositionTolerance = 0.01f;
        const float StableOutOfRangeSeconds = 1.1f;
        const float AwakeHoldSeconds = 1.1f;
        const int EditorFlatsArchive = 199;
        const int RandomEnemyMarkerRecord = 15;
        const int FixedEnemyMarkerRecord = 16;

        // The largest interior Classic envelope is conservatively bounded by
        // 1024 XZ units and 768 vertical units. Sight normally dominates this.
        static readonly float MaximumClassicEnvelope = Mathf.Sqrt(
            Mathf.Pow(1024 * MeshReader.GlobalScale, 2f) +
            Mathf.Pow(768 * MeshReader.GlobalScale, 2f));

        static readonly HashSet<Type> StockActorBehaviours = new HashSet<Type>
        {
            typeof(DaggerfallAudioSource),
            typeof(DaggerfallEnemy),
            typeof(DaggerfallMobileUnit),
            typeof(EnemyAttack),
            typeof(EnemyBlood),
            typeof(EnemyDeath),
            typeof(EnemyMotor),
            typeof(EnemySenses),
            typeof(EnemySounds),
            typeof(DaggerfallEntityBehaviour),
            typeof(EntityConcealmentBehaviour),
            typeof(EntityEffectManager),
            typeof(SerializableEnemy),
            typeof(SetupDemoEnemy),
        };

        sealed class EnemyMarker
        {
            public Vector3 worldPosition;
            public ulong loadID;
            public int loadIDOccurrenceCount;
            public int flatRecord;
            public int mobileID;
            public byte classicSpawnDistanceType;
            public bool isCustomData;
        }

        sealed class ActorState
        {
            public bool sourceEligible;
            public EnemyMarker marker;
            public DaggerfallEnemy enemy;
            public DaggerfallMobileUnit mobile;
            public DaggerfallEntityBehaviour entityBehaviour;
            public EnemyMotor motor;
            public EnemyAttack attack;
            public EntityEffectManager effects;
            public CharacterController controller;
            public Collider collider;
            public float awakeUntil;
            public float outOfRangeSince = -1f;
            public bool dormant;
        }

        static readonly Dictionary<EnemySenses, ActorState> actorStates =
            new Dictionary<EnemySenses, ActorState>();
        static readonly Dictionary<Component, ActorState> actorStatesByBehaviour =
            new Dictionary<Component, ActorState>();
        static readonly Dictionary<EnemySenses, int> targetReferenceCounts =
            new Dictionary<EnemySenses, int>(256);
        static readonly List<EnemyMarker> markerScratch = new List<EnemyMarker>();
        static readonly Dictionary<ulong, int> markerIDCounts = new Dictionary<ulong, int>();
        static readonly List<MonoBehaviour> componentScratch = new List<MonoBehaviour>();

        static bool enabled;
        static bool skipDormantEnemyAttackUpdate;
        static bool skipDormantEntityDispatch;
        static DaggerfallDungeon markerDungeon;
        static bool markerCacheAttempted;
        static bool markerCacheValid;
        static int markerCount;
        static long skippedSenseUpdates;
        static long skippedDormantEnemyAttackUpdates;
        static long skippedDormantEntityUpdates;
        static long skippedDormantEntityFixedUpdates;
        static long sleepEvents;
        static long wakeEvents;
        static int sourceEligibleActorCount;
        static bool targetReferenceIndexAttempted;
        static bool targetReferenceIndexValid;
        static DaggerfallDungeon targetReferenceDungeon;
        static float lastSessionCheckFixedTime = float.NaN;
        static bool cachedSessionValid;
        static GameManager cachedGameManager;
        static DaggerfallEntityBehaviour cachedPlayer;
        static float cachedWakeMargin = float.NaN;

        /// <summary>
        /// Defaults off after every domain/runtime initialization.
        /// </summary>
        public static bool Enabled
        {
            get { return enabled; }
            set
            {
                if (enabled == value)
                    return;

                enabled = value;
                if (!enabled)
                {
                    skipDormantEnemyAttackUpdate = false;
                    skipDormantEntityDispatch = false;
                }
                ClearActorStates();
            }
        }

        /// <summary>
        /// Diagnostic-only partial callback switches. Components remain enabled
        /// and their other callbacks continue to run. Both switches default off.
        /// </summary>
        public static bool SkipDormantEnemyAttackUpdate
        {
            get { return skipDormantEnemyAttackUpdate; }
            set { skipDormantEnemyAttackUpdate = value; }
        }

        public static bool SkipDormantEntityDispatch
        {
            get { return skipDormantEntityDispatch; }
            set { skipDormantEntityDispatch = value; }
        }

        public static long SkippedDormantEnemyAttackUpdates
        {
            get { return skippedDormantEnemyAttackUpdates; }
        }

        public static long SkippedDormantEntityUpdates
        {
            get { return skippedDormantEntityUpdates; }
        }

        public static long SkippedDormantEntityFixedUpdates
        {
            get { return skippedDormantEntityFixedUpdates; }
        }

        public static int SourceEligibleActorCount
        {
            get { return sourceEligibleActorCount; }
        }

        public static int DormantActorCount
        {
            get
            {
                int count = 0;
                foreach (ActorState state in actorStates.Values)
                {
                    if (state.sourceEligible && state.dormant)
                        count++;
                }
                return count;
            }
        }

        public static bool IsDormantActor(EnemySenses senses)
        {
            return senses &&
                actorStates.TryGetValue(senses, out ActorState state) &&
                state.sourceEligible &&
                state.dormant;
        }

        public static long SkippedSenseUpdates
        {
            get { return skippedSenseUpdates; }
        }

        public static long WakeEvents
        {
            get { return wakeEvents; }
        }

        public static long SleepEvents
        {
            get { return sleepEvents; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForRuntimeSession()
        {
            enabled = false;
            skipDormantEnemyAttackUpdate = false;
            skipDormantEntityDispatch = false;
            markerDungeon = null;
            markerCacheAttempted = false;
            markerCacheValid = false;
            markerCount = 0;
            lastSessionCheckFixedTime = float.NaN;
            cachedSessionValid = false;
            cachedGameManager = null;
            cachedPlayer = null;
            cachedWakeMargin = float.NaN;
            markerDungeonForSession = null;
            ClearActorStates();
            ResetDiagnostics();
        }

        public static void ResetDiagnostics()
        {
            skippedSenseUpdates = 0;
            skippedDormantEnemyAttackUpdates = 0;
            skippedDormantEntityUpdates = 0;
            skippedDormantEntityFixedUpdates = 0;
            sleepEvents = 0;
            wakeEvents = 0;
        }

        /// <summary>
        /// Called only from EnemySenses.FixedUpdate. A true result skips that
        /// callback's sensing work and nothing else on the actor.
        /// </summary>
        public static bool ShouldSkipFixedUpdate(EnemySenses senses)
        {
            if (!enabled || !senses)
                return false;

            if (!TryGetSession(out DaggerfallDungeon dungeon, out DaggerfallEntityBehaviour player))
            {
                if (actorStates.Count != 0 || markerDungeon != null || targetReferenceIndexAttempted)
                {
                    ClearActorStates();
                    ResetMarkerCache(null);
                }
                return false;
            }

            if (markerDungeon != dungeon)
            {
                ClearActorStates();
                ResetMarkerCache(dungeon);
            }

            if (!markerCacheAttempted)
                BuildMarkerCache(dungeon);

            if (!markerCacheValid)
                return false;

            if (!EnsureTargetReferenceIndex(dungeon))
                return false;

            if (!actorStates.TryGetValue(senses, out ActorState state))
            {
                state = CreateActorState(senses, dungeon);
                actorStates.Add(senses, state);
                if (state.sourceEligible)
                {
                    sourceEligibleActorCount++;
                    if (state.attack)
                        actorStatesByBehaviour[state.attack] = state;
                    if (state.entityBehaviour)
                        actorStatesByBehaviour[state.entityBehaviour] = state;
                }
            }

            if (!state.sourceEligible)
                return false;

            float now = Time.time;
            if (!IsCurrentlySafeToSleep(senses, state, player, cachedGameManager))
            {
                WakeState(state, now, false);
                return false;
            }

            Vector3 delta = player.transform.position - senses.transform.position;
            float distanceSquared = delta.sqrMagnitude;
            float sightReach = senses.SightRadius + state.mobile.Enemy.SightModifier;
            if (float.IsNaN(distanceSquared) || float.IsInfinity(distanceSquared) ||
                float.IsNaN(sightReach) || float.IsInfinity(sightReach) || sightReach < 0f)
            {
                WakeState(state, now, false);
                return false;
            }

            float envelope = Mathf.Max(sightReach, MaximumClassicEnvelope);
            float margin = cachedWakeMargin;
            if (float.IsNaN(margin) || float.IsInfinity(margin) || margin < 0f)
            {
                WakeState(state, now, false);
                return false;
            }

            float wakeBoundary = envelope + margin;
            float sleepBoundary = envelope + (2f * margin);
            if (!IsFiniteNonNegative(wakeBoundary) || !IsFiniteNonNegative(sleepBoundary))
            {
                WakeState(state, now, false);
                return false;
            }

            if (state.dormant)
            {
                if (distanceSquared <= wakeBoundary * wakeBoundary)
                {
                    WakeState(state, now, true);
                    return false;
                }

                skippedSenseUpdates++;
                return true;
            }

            if (now < state.awakeUntil)
            {
                state.outOfRangeSince = -1f;
                return false;
            }

            if (distanceSquared <= sleepBoundary * sleepBoundary)
            {
                state.outOfRangeSince = -1f;
                return false;
            }

            if (state.outOfRangeSince < 0f)
            {
                state.outOfRangeSince = now;
                return false;
            }

            if (now - state.outOfRangeSince < StableOutOfRangeSeconds)
                return false;

            state.dormant = true;
            sleepEvents++;
            skippedSenseUpdates++;
            return true;
        }

        /// <summary>
        /// EnemyAttack.Update has no work when neither animation hit flag is set.
        /// Its FixedUpdate timer, frame-speed divisor, and Classic RNG stay stock.
        /// </summary>
        public static bool ShouldSkipDormantEnemyAttackUpdate(EnemyAttack attack)
        {
            if (!skipDormantEnemyAttackUpdate || !attack ||
                !actorStatesByBehaviour.TryGetValue(attack, out ActorState state) ||
                !state.dormant || state.attack != attack || !state.mobile ||
                state.mobile.DoMeleeDamage || state.mobile.ShootArrow)
                return false;

            skippedDormantEnemyAttackUpdates++;
            return true;
        }

        /// <summary>
        /// Skips only the virtual entity dispatch for exact stock EnemyEntity
        /// instances. DaggerfallEntityBehaviour's type/null handling stays live.
        /// </summary>
        public static bool ShouldSkipDormantEntityDispatch(
            DaggerfallEntityBehaviour entityBehaviour,
            bool fixedUpdate)
        {
            if (!skipDormantEntityDispatch || !entityBehaviour ||
                !actorStatesByBehaviour.TryGetValue(entityBehaviour, out ActorState state) ||
                !state.dormant || state.entityBehaviour != entityBehaviour ||
                !state.enemy || !state.mobile || state.enemy.MobileUnit != state.mobile ||
                !state.entityBehaviour.isActiveAndEnabled || !state.enemy.isActiveAndEnabled)
                return false;

            EnemyEntity enemyEntity = entityBehaviour.Entity as EnemyEntity;
            if (enemyEntity == null || enemyEntity.GetType() != typeof(EnemyEntity))
                return false;

            if (enemyEntity.EntityType == EntityTypes.EnemyClass &&
                enemyEntity.CareerIndex == (int)MobileTypes.Knight_CityWatch - 128)
                return false;

            if (fixedUpdate)
                skippedDormantEntityFixedUpdates++;
            else
                skippedDormantEntityUpdates++;

            return true;
        }

        /// <summary>
        /// Strict sleep boundary: the actor must remain beyond the sensing and
        /// Classic envelope plus two movement margins.
        /// </summary>
        public static bool IsPastSleepBoundary(float distance, float envelope, float margin)
        {
            if (!IsFiniteNonNegative(distance))
                return false;

            return IsPastSleepBoundarySquared(distance * distance, envelope, margin);
        }

        public static bool IsPastSleepBoundarySquared(
            float distanceSquared,
            float envelope,
            float margin)
        {
            if (!IsFiniteNonNegative(distanceSquared) ||
                !IsFiniteNonNegative(envelope) ||
                !IsFiniteNonNegative(margin))
                return false;

            float boundary = envelope + (2f * margin);
            if (!IsFiniteNonNegative(boundary))
                return false;

            float boundarySquared = boundary * boundary;
            if (!IsFiniteNonNegative(boundarySquared))
                return false;

            return distanceSquared > boundarySquared;
        }

        /// <summary>
        /// Wake before the actor can enter the stock sensing envelope.
        /// </summary>
        public static bool IsWithinWakeBoundary(float distance, float envelope, float margin)
        {
            if (!IsFiniteNonNegative(distance))
                return true;

            return IsWithinWakeBoundarySquared(distance * distance, envelope, margin);
        }

        public static bool IsWithinWakeBoundarySquared(
            float distanceSquared,
            float envelope,
            float margin)
        {
            if (!IsFiniteNonNegative(distanceSquared) ||
                !IsFiniteNonNegative(envelope) ||
                !IsFiniteNonNegative(margin))
                return true;

            float boundary = envelope + margin;
            if (!IsFiniteNonNegative(boundary))
                return true;

            float boundarySquared = boundary * boundary;
            if (!IsFiniteNonNegative(boundarySquared))
                return true;

            return distanceSquared <= boundarySquared;
        }

        public static float ComputeWakeMargin(float playerRunSpeed, float fixedDeltaTime, float globalScale)
        {
            if (!IsFiniteNonNegative(playerRunSpeed) ||
                !IsFiniteNonNegative(fixedDeltaTime) ||
                !IsFiniteNonNegative(globalScale))
                return float.NaN;

            return (playerRunSpeed * fixedDeltaTime) + (2f * globalScale);
        }

        static bool IsFiniteNonNegative(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }

        static bool TryGetSession(
            out DaggerfallDungeon dungeon,
            out DaggerfallEntityBehaviour player)
        {
            if (float.IsNaN(lastSessionCheckFixedTime) ||
                Time.fixedTime != lastSessionCheckFixedTime)
            {
                RefreshSessionCache();
            }

            dungeon = cachedSessionValid ? markerDungeonForSession : null;
            player = cachedSessionValid ? cachedPlayer : null;
            return cachedSessionValid;
        }

        static DaggerfallDungeon markerDungeonForSession;

        static void RefreshSessionCache()
        {
            lastSessionCheckFixedTime = Time.fixedTime;
            cachedSessionValid = false;
            cachedGameManager = null;
            cachedPlayer = null;
            markerDungeonForSession = null;
            cachedWakeMargin = float.NaN;

            GameManager gameManager = GameManager.Instance;
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            ModManager mods = ModManager.Instance;
            if (!Application.isPlaying ||
                !gameManager ||
                !gameManager.IsReady ||
                !dfUnity ||
                !dfUnity.IsReady ||
                !mods ||
                !mods.Initialized ||
                mods.LoadedModCount != 0 ||
                DaggerfallUnity.Settings.AssetInjection ||
                !gameManager.PlayerGPS)
                return;

            PlayerEnterExit enterExit = gameManager.PlayerGPS.GetComponent<PlayerEnterExit>();
            if (!enterExit || !enterExit.IsPlayerInsideDungeon || !enterExit.Dungeon)
                return;

            DaggerfallDungeon dungeon = enterExit.Dungeon;
            DFLocation location = dungeon.Summary.LocationData;
            DaggerfallEntityBehaviour player = gameManager.PlayerEntityBehaviour;
            if (!player ||
                player.Entity == null ||
                !location.Loaded ||
                location.Dungeon.Blocks == null ||
                location.Dungeon.Blocks.Length == 0 ||
                gameManager.PlayerEntity == null)
                return;

            cachedSessionValid = true;
            cachedGameManager = gameManager;
            cachedPlayer = player;
            markerDungeonForSession = dungeon;
            cachedWakeMargin = ComputeWakeMargin(
                Mathf.Max(0f, gameManager.SpeedChanger.GetRunSpeed()),
                Time.fixedDeltaTime,
                MeshReader.GlobalScale);
        }

        internal static bool TryGetRootCullContext(
            out DaggerfallDungeon dungeon,
            out DaggerfallEntityBehaviour player,
            out GameManager gameManager)
        {
            bool valid = TryGetSession(out dungeon, out player);
            gameManager = valid ? cachedGameManager : null;
            return valid && dungeon && player && gameManager;
        }

        internal static void ResetRootCullSessionCache()
        {
            ClearActorStates();
            ResetMarkerCache(null);
        }

        static void ResetMarkerCache(DaggerfallDungeon dungeon)
        {
            markerDungeon = dungeon;
            markerCacheAttempted = false;
            markerCacheValid = false;
            markerCount = 0;
            markerScratch.Clear();
            markerIDCounts.Clear();
        }

        static bool EnsureTargetReferenceIndex(DaggerfallDungeon dungeon)
        {
            if (targetReferenceIndexAttempted && targetReferenceDungeon == dungeon)
                return targetReferenceIndexValid;

            ResetTargetReferenceIndex();
            targetReferenceDungeon = dungeon;
            targetReferenceIndexAttempted = true;

            try
            {
                EnemySenses[] allSenses = UnityEngine.Object.FindObjectsOfType<EnemySenses>();
                for (int i = 0; i < allSenses.Length; i++)
                {
                    EnemySenses owner = allSenses[i];
                    if (!owner || !owner.isActiveAndEnabled)
                        continue;

                    AdjustTargetReferenceCount(owner, owner.Target, 1);
                    AdjustTargetReferenceCount(owner, owner.SecondaryTarget, 1);
                }

                targetReferenceIndexValid = true;
                return true;
            }
            catch (Exception)
            {
                targetReferenceCounts.Clear();
                targetReferenceDungeon = dungeon;
                targetReferenceIndexAttempted = true;
                targetReferenceIndexValid = false;
                return false;
            }
        }

        static void ResetTargetReferenceIndex()
        {
            targetReferenceCounts.Clear();
            targetReferenceIndexAttempted = false;
            targetReferenceIndexValid = false;
            targetReferenceDungeon = null;
        }

        static void AdjustTargetReferenceCount(
            EnemySenses owner,
            DaggerfallEntityBehaviour target,
            int delta)
        {
            if (!owner || !target || delta == 0)
                return;

            EnemySenses targetSenses = target.GetComponent<EnemySenses>();
            if (!targetSenses)
                targetSenses = target.GetComponentInParent<EnemySenses>();
            if (!targetSenses || targetSenses == owner)
                return;

            int count;
            targetReferenceCounts.TryGetValue(targetSenses, out count);
            count += delta;
            if (count > 0)
                targetReferenceCounts[targetSenses] = count;
            else
                targetReferenceCounts.Remove(targetSenses);
        }

        static bool IsTargetedByOtherActor(EnemySenses senses)
        {
            int count;
            return targetReferenceIndexValid &&
                targetReferenceCounts.TryGetValue(senses, out count) &&
                count > 0;
        }

        static void BuildMarkerCache(DaggerfallDungeon dungeon)
        {
            markerCacheAttempted = true;
            markerCacheValid = false;
            markerScratch.Clear();
            markerIDCounts.Clear();

            try
            {
                DFLocation location = dungeon.Summary.LocationData;
                DFLocation.DungeonBlock[] blocks = location.Dungeon.Blocks;
                for (int blockIndex = 0; blockIndex < blocks.Length; blockIndex++)
                {
                    DFLocation.DungeonBlock dungeonBlock = blocks[blockIndex];
                    DFBlock blockData = DaggerfallUnity.Instance.ContentReader.BlockFileReader.GetBlock(dungeonBlock.BlockName);
                    if (blockData.RdbBlock.ObjectRootList == null)
                        return;

                    foreach (DFBlock.RdbObjectRoot group in blockData.RdbBlock.ObjectRootList)
                    {
                        if (group.RdbObjects == null)
                            continue;

                        foreach (DFBlock.RdbObject obj in group.RdbObjects)
                        {
                            if (obj.Type != DFBlock.RdbResourceTypes.Flat)
                                continue;

                            DFBlock.RdbFlatResource flat = obj.Resources.FlatResource;
                            if (flat.TextureArchive != EditorFlatsArchive ||
                                (flat.TextureRecord != RandomEnemyMarkerRecord &&
                                 flat.TextureRecord != FixedEnemyMarkerRecord))
                                continue;

                            ulong loadID = (ulong)(blockData.Position + obj.Position);
                            Vector3 blockOrigin = dungeon.transform.position +
                                new Vector3(
                                    dungeonBlock.X * RDBLayout.RDBSide,
                                    0f,
                                    dungeonBlock.Z * RDBLayout.RDBSide);
                            Vector3 markerPosition = new Vector3(obj.XPos, -obj.YPos, obj.ZPos) *
                                MeshReader.GlobalScale;

                            markerScratch.Add(new EnemyMarker
                            {
                                worldPosition = blockOrigin + markerPosition,
                                loadID = loadID,
                                flatRecord = flat.TextureRecord,
                                mobileID = flat.FactionOrMobileId & 0xff,
                                classicSpawnDistanceType = flat.SoundIndex,
                                isCustomData = flat.IsCustomData,
                            });

                            markerIDCounts.TryGetValue(loadID, out int count);
                            markerIDCounts[loadID] = count + 1;
                        }
                    }
                }
            }
            catch (Exception)
            {
                markerScratch.Clear();
                markerIDCounts.Clear();
                return;
            }

            if (markerScratch.Count == 0)
                return;

            foreach (EnemyMarker marker in markerScratch)
                marker.loadIDOccurrenceCount = markerIDCounts[marker.loadID];

            markerCount = markerScratch.Count;
            markerCacheValid = true;
        }

        static ActorState CreateActorState(EnemySenses senses, DaggerfallDungeon dungeon)
        {
            ActorState state = new ActorState
            {
                awakeUntil = Time.time + AwakeHoldSeconds,
            };

            if (!senses ||
                !senses.isActiveAndEnabled ||
                senses.gameObject.scene != dungeon.gameObject.scene ||
                !HasOnlyStockActorBehaviours(senses.gameObject))
                return state;

            DaggerfallEnemy enemy = senses.GetComponent<DaggerfallEnemy>();
            DaggerfallMobileUnit mobile = enemy ? enemy.MobileUnit as DaggerfallMobileUnit : null;
            DaggerfallEntityBehaviour entityBehaviour = senses.GetComponent<DaggerfallEntityBehaviour>();
            EnemyMotor motor = senses.GetComponent<EnemyMotor>();
            EnemyAttack attack = senses.GetComponent<EnemyAttack>();
            EntityEffectManager effects = senses.GetComponent<EntityEffectManager>();
            CharacterController controller = senses.GetComponent<CharacterController>();
            Collider collider = senses.GetComponent<Collider>();

            if (!enemy ||
                !mobile ||
                !mobile.IsSetup ||
                !entityBehaviour ||
                !(entityBehaviour.Entity is EnemyEntity) ||
                !motor ||
                !attack ||
                !effects ||
                !controller ||
                !collider ||
                enemy.LoadID == 0 ||
                !Enum.IsDefined(typeof(MobileTypes), (int)mobile.Enemy.ID))
                return state;

            if (!TryFindUniqueMarker(senses.transform.position, enemy.LoadID, mobile, out EnemyMarker marker))
                return state;

            state.sourceEligible = true;
            state.marker = marker;
            state.enemy = enemy;
            state.mobile = mobile;
            state.entityBehaviour = entityBehaviour;
            state.motor = motor;
            state.attack = attack;
            state.effects = effects;
            state.controller = controller;
            state.collider = collider;
            return state;
        }

        /// <summary>
        /// Reuses the qualified marker identity and strict actor-state checks
        /// for the separate development-only whole-root culling experiment.
        /// A false return means that identity or the session could not be
        /// verified; callers must leave the root awake.
        /// </summary>
        internal static bool TryInspectRootCullActor(
            EnemySenses senses,
            DaggerfallDungeon expectedDungeon,
            out ulong loadID,
            out bool sourceEligible,
            out bool targetRelated,
            out bool safeToSleep)
        {
            loadID = 0;
            sourceEligible = false;
            targetRelated = false;
            safeToSleep = false;

            if (!senses || !expectedDungeon ||
                !TryGetSession(out DaggerfallDungeon dungeon, out DaggerfallEntityBehaviour player) ||
                dungeon != expectedDungeon || !cachedGameManager)
                return false;

            if (markerDungeon != dungeon)
            {
                ClearActorStates();
                ResetMarkerCache(dungeon);
            }

            if (!markerCacheAttempted)
                BuildMarkerCache(dungeon);

            if (!markerCacheValid || !EnsureTargetReferenceIndex(dungeon))
                return false;

            if (!actorStates.TryGetValue(senses, out ActorState state))
            {
                state = CreateActorState(senses, dungeon);
                actorStates.Add(senses, state);
                if (state.sourceEligible)
                {
                    sourceEligibleActorCount++;
                    if (state.attack)
                        actorStatesByBehaviour[state.attack] = state;
                    if (state.entityBehaviour)
                        actorStatesByBehaviour[state.entityBehaviour] = state;
                }
            }

            sourceEligible = state.sourceEligible;
            if (!sourceEligible)
                return true;

            if (!state.enemy || state.enemy.LoadID == 0)
                return false;

            loadID = state.enemy.LoadID;
            targetRelated = IsTargetedByOtherActor(senses) ||
                senses.Target != null || senses.SecondaryTarget != null;
            safeToSleep = IsCurrentlySafeToSleep(
                senses, state, player, cachedGameManager);
            return true;
        }

        static bool HasOnlyStockActorBehaviours(GameObject actor)
        {
            componentScratch.Clear();
            actor.GetComponentsInChildren(true, componentScratch);
            for (int i = 0; i < componentScratch.Count; i++)
            {
                MonoBehaviour behaviour = componentScratch[i];
                if (behaviour && !StockActorBehaviours.Contains(behaviour.GetType()))
                {
                    componentScratch.Clear();
                    return false;
                }
            }

            componentScratch.Clear();
            return true;
        }

        static bool TryFindUniqueMarker(
            Vector3 actorPosition,
            ulong actorLoadID,
            DaggerfallMobileUnit mobile,
            out EnemyMarker matchedMarker)
        {
            matchedMarker = null;
            int matchCount = 0;
            float toleranceSquared = MarkerPositionTolerance * MarkerPositionTolerance;

            for (int i = 0; i < markerScratch.Count; i++)
            {
                EnemyMarker marker = markerScratch[i];
                float dx = actorPosition.x - marker.worldPosition.x;
                float dz = actorPosition.z - marker.worldPosition.z;
                if ((dx * dx) + (dz * dz) > toleranceSquared)
                    continue;

                matchCount++;
                matchedMarker = marker;
            }

            if (matchCount != 1 || matchedMarker == null)
                return false;

            if (matchedMarker.isCustomData ||
                matchedMarker.classicSpawnDistanceType > 6 ||
                (actorLoadID != matchedMarker.loadID &&
                 (matchedMarker.loadIDOccurrenceCount <= 1 ||
                  matchedMarker.loadID == ulong.MaxValue ||
                  actorLoadID != matchedMarker.loadID + 1)))
                return false;

            if (matchedMarker.flatRecord == FixedEnemyMarkerRecord &&
                matchedMarker.mobileID != (int)mobile.Enemy.ID)
                return false;

            return true;
        }

        static bool IsCurrentlySafeToSleep(
            EnemySenses senses,
            ActorState state,
            DaggerfallEntityBehaviour player,
            GameManager gameManager)
        {
            if (!senses ||
                !state.enemy ||
                !state.mobile ||
                !state.entityBehaviour ||
                !state.motor ||
                !state.attack ||
                !state.effects ||
                !state.controller ||
                !state.collider ||
                !state.enemy.gameObject.activeInHierarchy ||
                !state.enemy.isActiveAndEnabled ||
                !state.mobile.isActiveAndEnabled ||
                !state.entityBehaviour.isActiveAndEnabled ||
                !state.motor.isActiveAndEnabled ||
                !state.attack.isActiveAndEnabled ||
                !state.effects.isActiveAndEnabled ||
                !state.controller.enabled ||
                !state.collider.enabled ||
                state.enemy.QuestSpawn ||
                IsTargetedByOtherActor(senses) ||
                state.enemy.MobileUnit != state.mobile ||
                senses.QuestBehaviour != null ||
                state.entityBehaviour.Entity == null ||
                state.entityBehaviour.Entity.CurrentHealth != state.entityBehaviour.Entity.MaxHealth ||
                state.entityBehaviour.Entity.IsParalyzed ||
                state.entityBehaviour.Entity.IsSlowFalling ||
                state.entityBehaviour.Entity.Team == MobileTeams.PlayerAlly ||
                state.mobile.Enemy.Team == MobileTeams.PlayerAlly ||
                state.mobile.EnemyState != MobileStates.Idle ||
                state.mobile.IsPlayingOneShot() ||
                state.mobile.FreezeAnims ||
                state.mobile.DoMeleeDamage ||
                state.mobile.ShootArrow ||
                state.mobile.SpecialTransformationCompleted ||
                state.attack.MeleeTimer > 0f ||
                state.effects.EffectCount != 0 ||
                state.motor.GiveUpTimer != 0 ||
                state.motor.Bashing ||
                state.motor.IsLevitating ||
                state.motor.KnockbackSpeed > 0f ||
                state.motor.Falls ||
                state.motor.SelectedSpell != null ||
                !state.controller.isGrounded ||
                state.controller.velocity.sqrMagnitude > 0.0001f ||
                !senses.HasDormancySafeSensingState(player))
                return false;

            return gameManager &&
                !gameManager.DisableAI &&
                gameManager.PlayerEntity != null &&
                !gameManager.PlayerEntity.NoTargetMode;
        }

        static void WakeState(ActorState state, float now, bool countWake)
        {
            if (state == null)
                return;

            if (countWake && state.dormant)
                wakeEvents++;

            state.dormant = false;
            state.outOfRangeSince = -1f;
            state.awakeUntil = now + AwakeHoldSeconds;
        }

        static void ClearActorStates()
        {
            actorStates.Clear();
            actorStatesByBehaviour.Clear();
            sourceEligibleActorCount = 0;
            ResetTargetReferenceIndex();
        }

        /// <summary>
        /// Immediate wake path for target/state/damage/effect/quest mutations.
        /// </summary>
        public static void Wake(Component component)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2DungeonEnemyRootCulling.Wake(component);
#endif
            if (!enabled || !component)
                return;

            EnemySenses senses = component.GetComponent<EnemySenses>();
            if (!senses)
                senses = component.GetComponentInParent<EnemySenses>();

            if (!senses || !actorStates.TryGetValue(senses, out ActorState state))
                return;

            WakeState(state, Time.time, true);
        }

        /// <summary>
        /// Updates the bounded target-reference index and immediately wakes
        /// both the actor changing its target and any enemy becoming a target.
        /// </summary>
        public static void NotifyTargetAssignment(
            EnemySenses owner,
            DaggerfallEntityBehaviour oldTarget,
            DaggerfallEntityBehaviour newTarget)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2DungeonEnemyRootCulling.NotifyTargetAssignment(
                owner, oldTarget, newTarget);
#endif
            if (!owner)
                return;

            bool rootCullingEnabled = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            rootCullingEnabled = PortableRuntimeV2DungeonEnemyRootCulling.Enabled;
#endif
            if (!enabled && !rootCullingEnabled)
                return;

            if (targetReferenceIndexValid)
            {
                AdjustTargetReferenceCount(owner, oldTarget, -1);
                AdjustTargetReferenceCount(owner, newTarget, 1);
            }

            if (!enabled)
                return;

            Wake(owner);
            Wake(oldTarget);
            Wake(newTarget);
        }

        /// <summary>
        /// A new actor or actor component lifecycle change invalidates the
        /// scheduling cohort. It does not disable or destroy any actor.
        /// </summary>
        public static void NotifyActorLifecycleChanged()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2DungeonEnemyRootCulling.NotifyActorLifecycleChanged();
#endif
            ClearActorStates();
        }

        public static void NotifyDungeonOrSaveChanged()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            PortableRuntimeV2DungeonEnemyRootCulling.DisableAndRestore();
#endif
            ClearActorStates();
            ResetMarkerCache(null);
        }

        public static void Forget(EnemySenses senses)
        {
            ResetTargetReferenceIndex();
            if (!senses || !actorStates.TryGetValue(senses, out ActorState state))
                return;

            if (state.sourceEligible)
                sourceEligibleActorCount = Mathf.Max(0, sourceEligibleActorCount - 1);

            actorStates.Remove(senses);
            if (state.attack)
                actorStatesByBehaviour.Remove(state.attack);
            if (state.entityBehaviour)
                actorStatesByBehaviour.Remove(state.entityBehaviour);
        }

        public static string GetDiagnosticSummary()
        {
            int mapped = 0;
            int sleeping = 0;
            int sourceRejected = 0;
            int dynamicRejected = 0;
            int wakeHold = 0;
            int insideSleepBoundary = 0;
            int stabilityWait = 0;
            float now = Time.time;
            foreach (KeyValuePair<EnemySenses, ActorState> pair in actorStates)
            {
                EnemySenses senses = pair.Key;
                ActorState state = pair.Value;
                if (!state.sourceEligible)
                {
                    sourceRejected++;
                    continue;
                }

                mapped++;
                if (state.dormant)
                {
                    sleeping++;
                    continue;
                }

                if (!cachedSessionValid || !cachedPlayer || !cachedGameManager || !senses ||
                    !IsCurrentlySafeToSleep(senses, state, cachedPlayer, cachedGameManager))
                {
                    dynamicRejected++;
                    continue;
                }

                if (now < state.awakeUntil)
                {
                    wakeHold++;
                    continue;
                }

                Vector3 delta = cachedPlayer.transform.position - senses.transform.position;
                float sightReach = senses.SightRadius + state.mobile.Enemy.SightModifier;
                float envelope = Mathf.Max(sightReach, MaximumClassicEnvelope);
                if (!IsPastSleepBoundarySquared(delta.sqrMagnitude, envelope, cachedWakeMargin))
                    insideSleepBoundary++;
                else
                    stabilityWait++;
            }

            return string.Format(
                "enabled={0}; markerCacheValid={1}; markerCount={2}; cachedActors={3}; sourceEligible={4}; sourceRejected={5}; dynamicRejected={6}; insideSleepBoundary={7}; wakeHold={8}; stabilityWait={9}; dormant={10}; targetIndexValid={11}; targetedActors={12}; skippedSenseUpdates={13}; sleepEvents={14}; wakeEvents={15}",
                enabled,
                markerCacheValid,
                markerCount,
                actorStates.Count,
                mapped,
                sourceRejected,
                dynamicRejected,
                insideSleepBoundary,
                wakeHold,
                stabilityWait,
                sleeping,
                targetReferenceIndexValid,
                targetReferenceCounts.Count,
                skippedSenseUpdates,
                sleepEvents,
                wakeEvents);
        }
    }
}
#endif
