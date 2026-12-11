#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public enum PortableRuntimeV2EnemyPhysicsQuerySite : byte
    {
        MotorFindGroundRay,
        MotorClearPathSphere,
        MotorProjectileCheckSphere,
        MotorProjectileSphere,
        MotorObstacleCapsule,
        MotorSlopeCapsule,
        MotorFallRay,
        SensesPredictTargetRay,
        SensesPredictionSegmentRay,
        SensesTargetSightRay,
        SensesHearingRay,
        SoundsAttractOcclusionRay,
        MissileTouchRangeSphere,
        MissileAreaOfEffectOverlap,
        Count,
    }

    public enum PortableRuntimeV2EnemyPhysicsQueryReason : byte
    {
        Default,
        DirectPlayerSightPrecheck,
        SightPrecheckOutsideClassicRange,
        SelectedTargetSight,
        TargetAcquisitionCandidate,
        HearingForDetectedUnseenTarget,
    }

    public enum PortableRuntimeV2EnemyPhysicsQueryKind : byte
    {
        Ray,
        SphereCast,
        CheckSphere,
        CapsuleCast,
        OverlapSphere,
    }

    /// <summary>
    /// Development-only, exact call-site attribution for enemy-owned Physics queries.
    /// It records aggregate rows without allocating per query and keeps same-frame and
    /// same-FixedUpdate actor/target relation overlap counts separately.
    /// </summary>
    public static class PortableRuntimeV2EnemyPhysicsQueryDiagnostics
    {
        private const long PlayerTargetId = long.MinValue;

        private struct ActorInfo
        {
            public long LoadId;
            public EnemyMotor Motor;
            public EnemySenses Senses;
            public EnemyAttack Attack;
        }

        private struct QueryAggregate
        {
            public long Calls;
            public long Hits;
            public long Misses;
        }

        private struct RowKey : IEquatable<RowKey>
        {
            public PortableRuntimeV2EnemyPhysicsQuerySite Site;
            public PortableRuntimeV2EnemyPhysicsQueryReason Reason;
            public long ActorLoadId;
            public int ActorInstanceId;
            public long TargetLoadId;
            public int TargetInstanceId;
            public ushort State;

            public bool Equals(RowKey other)
            {
                return Site == other.Site && Reason == other.Reason &&
                    ActorLoadId == other.ActorLoadId && ActorInstanceId == other.ActorInstanceId &&
                    TargetLoadId == other.TargetLoadId && TargetInstanceId == other.TargetInstanceId &&
                    State == other.State;
            }

            public override bool Equals(object obj)
            {
                return obj is RowKey && Equals((RowKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)Site;
                    hash = (hash * 397) ^ (int)Reason;
                    hash = (hash * 397) ^ ActorLoadId.GetHashCode();
                    hash = (hash * 397) ^ ActorInstanceId;
                    hash = (hash * 397) ^ TargetLoadId.GetHashCode();
                    hash = (hash * 397) ^ TargetInstanceId;
                    hash = (hash * 397) ^ State;
                    return hash;
                }
            }
        }

        private struct QuerySignature : IEquatable<QuerySignature>
        {
            public PortableRuntimeV2EnemyPhysicsQueryKind Kind;
            public Vector3 Origin;
            public Vector3 EndOrDirection;
            public Vector3 Direction;
            public float Distance;
            public float Radius;
            public int LayerMask;

            public bool Equals(QuerySignature other)
            {
                return Kind == other.Kind && Origin.Equals(other.Origin) &&
                    EndOrDirection.Equals(other.EndOrDirection) && Direction.Equals(other.Direction) &&
                    Distance.Equals(other.Distance) && Radius.Equals(other.Radius) &&
                    LayerMask == other.LayerMask;
            }

            public override bool Equals(object obj)
            {
                return obj is QuerySignature && Equals((QuerySignature)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)Kind;
                    hash = (hash * 397) ^ Origin.GetHashCode();
                    hash = (hash * 397) ^ EndOrDirection.GetHashCode();
                    hash = (hash * 397) ^ Direction.GetHashCode();
                    hash = (hash * 397) ^ Distance.GetHashCode();
                    hash = (hash * 397) ^ Radius.GetHashCode();
                    hash = (hash * 397) ^ LayerMask;
                    return hash;
                }
            }
        }

        private struct RelationKey : IEquatable<RelationKey>
        {
            public long ActorLoadId;
            public int ActorInstanceId;
            public long TargetLoadId;
            public int TargetInstanceId;
            public int Tick;

            public bool Equals(RelationKey other)
            {
                return ActorLoadId == other.ActorLoadId && ActorInstanceId == other.ActorInstanceId &&
                    TargetLoadId == other.TargetLoadId && TargetInstanceId == other.TargetInstanceId &&
                    Tick == other.Tick;
            }

            public override bool Equals(object obj)
            {
                return obj is RelationKey && Equals((RelationKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = ActorLoadId.GetHashCode();
                    hash = (hash * 397) ^ ActorInstanceId;
                    hash = (hash * 397) ^ TargetLoadId.GetHashCode();
                    hash = (hash * 397) ^ TargetInstanceId;
                    hash = (hash * 397) ^ Tick;
                    return hash;
                }
            }
        }

        private struct ExactRelationKey : IEquatable<ExactRelationKey>
        {
            public RelationKey Relation;
            public QuerySignature Signature;

            public bool Equals(ExactRelationKey other)
            {
                return Relation.Equals(other.Relation) && Signature.Equals(other.Signature);
            }

            public override bool Equals(object obj)
            {
                return obj is ExactRelationKey && Equals((ExactRelationKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked { return (Relation.GetHashCode() * 397) ^ Signature.GetHashCode(); }
            }
        }

        private static readonly string[] siteNames =
        {
            "EnemyMotor.FindGroundPosition.Raycast",
            "EnemyMotor.ClearPathToPosition.SphereCast",
            "EnemyMotor.HasClearPathToShootProjectile.CheckSphere",
            "EnemyMotor.HasClearPathToShootProjectile.SphereCast",
            "EnemyMotor.ObstacleCheck.CapsuleCast",
            "EnemyMotor.ObstacleCheck.SlopeCapsuleCast",
            "EnemyMotor.FallCheck.Raycast",
            "EnemySenses.PredictNextTargetPos.PreconditionRaycast",
            "EnemySenses.PredictNextTargetPos.PredictionSegmentRaycast",
            "EnemySenses.CanSeeTarget.LineOfSightRaycast",
            "EnemySenses.CanHearTarget.HearingRaycast",
            "EnemySounds.SetVolumeScale.AttractOcclusionRaycast",
            "DaggerfallMissile.DoTouch.TouchRangeSphereCast",
            "DaggerfallMissile.DoAreaOfEffect.OverlapSphere",
        };

        private static readonly string[] reasonNames =
        {
            "default",
            "direct-player-sight-precheck",
            "sight-precheck-outside-classic-range",
            "selected-target-sight",
            "target-acquisition-candidate",
            "hearing-for-detected-unseen-target",
        };

        private static readonly string[] stateNames =
        {
            "AI-disabled",
            "hostile",
            "motor-enabled",
            "target-present",
            "target-in-sight",
            "target-in-earshot",
            "target-detected",
            "query-target-is-current-target",
            "query-target-is-player",
            "attack-enabled",
            "melee-timer-ready",
            "motor-can-act",
            "motor-obstacle-detected",
        };

        private static readonly Dictionary<int, ActorInfo> actorsByRoot = new Dictionary<int, ActorInfo>(256);
        private static readonly Dictionary<int, long> enemyLoadIdsByEntity = new Dictionary<int, long>(256);
        private static readonly Dictionary<RowKey, QueryAggregate> rows = new Dictionary<RowKey, QueryAggregate>(4096);
        private static readonly QueryAggregate[] siteTotals = new QueryAggregate[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly Dictionary<RelationKey, ulong> sameFrameRelations = new Dictionary<RelationKey, ulong>(4096);
        private static readonly Dictionary<RelationKey, ulong> sameFixedRelations = new Dictionary<RelationKey, ulong>(4096);
        private static readonly Dictionary<ExactRelationKey, ulong> sameFrameExactQueries = new Dictionary<ExactRelationKey, ulong>(4096);
        private static readonly Dictionary<ExactRelationKey, ulong> sameFixedExactQueries = new Dictionary<ExactRelationKey, ulong>(4096);
        private static readonly long[,] sameFrameSitePairs = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count, (int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[,] sameFixedSitePairs = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count, (int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[,] sameFrameExactSitePairs = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count, (int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[,] sameFixedExactSitePairs = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count, (int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[] sameFrameExactRepeats = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[] sameFixedExactRepeats = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[] sameFrameRelationRepeats = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];
        private static readonly long[] sameFixedRelationRepeats = new long[(int)PortableRuntimeV2EnemyPhysicsQuerySite.Count];

        private static bool capturing;
        private static int lastFrame = -1;
        private static int lastFixedTick = -1;
        private static int registeredEnemyCount;
        private static int unknownActorQueries;
        private static long duplicatePlayerSightReuses;
        private static bool alignWithFrameWorkMeasurement;
        private static bool captureActorsRegistered;
        private static int lastQueryActivityFrame = -1;
        private static int queryActivityFrames;
        private static int startFrame;
        private static int endFrame;

        public static bool IsCapturing { get { return capturing; } }

        public static int RegisteredEnemyCount { get { return registeredEnemyCount; } }

        public static long DuplicatePlayerSightReuses { get { return duplicatePlayerSightReuses; } }

        public static void BeginCapture()
        {
            ClearCapture();
            RegisterActors();
            startFrame = Time.frameCount;
            capturing = true;
        }

        public static void BeginFrameWorkAlignedCapture()
        {
            ClearCapture();
            alignWithFrameWorkMeasurement = true;
            capturing = true;
        }

        public static string EndCaptureTsv()
        {
            endFrame = alignWithFrameWorkMeasurement && lastQueryActivityFrame >= 0
                ? lastQueryActivityFrame + 1
                : Time.frameCount;
            capturing = false;
            return ExportTsv();
        }

        public static void RecordDuplicatePlayerSightReuse()
        {
            if (BeginRecord())
                duplicatePlayerSightReuses++;
        }

        public static void Record(
            PortableRuntimeV2EnemyPhysicsQuerySite site,
            PortableRuntimeV2EnemyPhysicsQueryReason reason,
            Component owner,
            DaggerfallEntityBehaviour target,
            bool hit,
            PortableRuntimeV2EnemyPhysicsQueryKind queryKind,
            Vector3 origin,
            Vector3 endOrDirection,
            Vector3 direction,
            float distance,
            float radius,
            int layerMask)
        {
            if (!BeginRecord() || owner == null || (uint)site >= (uint)PortableRuntimeV2EnemyPhysicsQuerySite.Count)
                return;

            int actorInstanceId = owner.gameObject.GetInstanceID();
            ActorInfo actor;
            if (!actorsByRoot.TryGetValue(actorInstanceId, out actor))
            {
                unknownActorQueries++;
                return;
            }

            if (target == null && actor.Senses != null)
                target = actor.Senses.Target;

            int targetInstanceId = target != null ? target.GetInstanceID() : 0;
            long targetLoadId = 0;
            if (targetInstanceId != 0)
                enemyLoadIdsByEntity.TryGetValue(targetInstanceId, out targetLoadId);
            if (target != null && GameManager.Instance != null && target == GameManager.Instance.PlayerEntityBehaviour)
                targetLoadId = PlayerTargetId;

            ushort state = CaptureState(actor, target, targetLoadId == PlayerTargetId);
            RowKey rowKey = new RowKey
            {
                Site = site,
                Reason = reason,
                ActorLoadId = actor.LoadId,
                ActorInstanceId = actorInstanceId,
                TargetLoadId = targetLoadId,
                TargetInstanceId = targetInstanceId,
                State = state,
            };
            QueryAggregate aggregate;
            rows.TryGetValue(rowKey, out aggregate);
            aggregate.Calls++;
            if (hit)
                aggregate.Hits++;
            else
                aggregate.Misses++;
            rows[rowKey] = aggregate;

            int siteIndex = (int)site;
            siteTotals[siteIndex].Calls++;
            if (hit)
                siteTotals[siteIndex].Hits++;
            else
                siteTotals[siteIndex].Misses++;

            QuerySignature signature = new QuerySignature
            {
                Kind = queryKind,
                Origin = origin,
                EndOrDirection = endOrDirection,
                Direction = direction,
                Distance = distance,
                Radius = radius,
                LayerMask = layerMask,
            };
            int fixedTick = Time.fixedDeltaTime > 0f
                ? Mathf.RoundToInt(Time.fixedTime / Time.fixedDeltaTime)
                : 0;
            RecordRelation(sameFrameRelations, sameFrameExactQueries, sameFrameSitePairs, sameFrameExactSitePairs,
                sameFrameExactRepeats, sameFrameRelationRepeats, actor, actorInstanceId,
                targetLoadId, targetInstanceId, Time.frameCount, signature, siteIndex);
            RecordRelation(sameFixedRelations, sameFixedExactQueries, sameFixedSitePairs, sameFixedExactSitePairs,
                sameFixedExactRepeats, sameFixedRelationRepeats, actor, actorInstanceId,
                targetLoadId, targetInstanceId, fixedTick, signature, siteIndex);

        }

        public static string ExportTsv()
        {
            StringBuilder output = new StringBuilder(32768);
            output.Append("capture\tstartFrame=").Append(startFrame).Append("\tendFrame=").Append(endFrame)
                .Append("\tregisteredEnemies=").Append(registeredEnemyCount)
                .Append("\tunknownActorQueries=").Append(unknownActorQueries)
                .Append("\tframeWorkAligned=").Append(alignWithFrameWorkMeasurement)
                .Append("\tqueryActivityFrames=").Append(queryActivityFrames)
                .Append("\tduplicatePlayerSightReuses=").Append(duplicatePlayerSightReuses).AppendLine();
            output.AppendLine("SITE_TOTALS");
            output.AppendLine("site\tcalls\thits\tmisses");
            for (int i = 0; i < siteTotals.Length; i++)
                output.Append(siteNames[i]).Append('\t').Append(siteTotals[i].Calls).Append('\t')
                    .Append(siteTotals[i].Hits).Append('\t').Append(siteTotals[i].Misses).AppendLine();

            output.AppendLine("ACTOR_TARGET_STATE_ROWS");
            output.AppendLine("site\treason\tactorLoadID\tactorInstanceID\ttargetIdentity\ttargetInstanceID\tstateMask\tstate\tcalls\thits\tmisses");
            foreach (KeyValuePair<RowKey, QueryAggregate> pair in rows)
            {
                RowKey key = pair.Key;
                QueryAggregate value = pair.Value;
                output.Append(siteNames[(int)key.Site]).Append('\t')
                    .Append(reasonNames[(int)key.Reason]).Append('\t')
                    .Append(key.ActorLoadId).Append('\t').Append(key.ActorInstanceId).Append('\t')
                    .Append(FormatTarget(key.TargetLoadId)).Append('\t').Append(key.TargetInstanceId).Append('\t')
                    .Append("0x").Append(key.State.ToString("X4")).Append('\t').Append(FormatState(key.State)).Append('\t')
                    .Append(value.Calls).Append('\t').Append(value.Hits).Append('\t').Append(value.Misses).AppendLine();
            }

            AppendRelationSummary(output, "SAME_FRAME", sameFrameSitePairs, sameFrameExactSitePairs, sameFrameExactRepeats, sameFrameRelationRepeats);
            AppendRelationSummary(output, "SAME_FIXEDUPDATE_INTERVAL", sameFixedSitePairs, sameFixedExactSitePairs, sameFixedExactRepeats, sameFixedRelationRepeats);
            return output.ToString();
        }

        private static void RegisterActors()
        {
            DaggerfallEnemy[] enemies = UnityEngine.Object.FindObjectsOfType<DaggerfallEnemy>();
            registeredEnemyCount = enemies.Length;
            GameObject playerObject = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
            if (playerObject != null)
            {
                DaggerfallEntityBehaviour playerEntity = playerObject.GetComponent<DaggerfallEntityBehaviour>();
                if (playerEntity != null)
                    enemyLoadIdsByEntity[playerEntity.GetInstanceID()] = PlayerTargetId;
            }

            for (int i = 0; i < enemies.Length; i++)
            {
                DaggerfallEnemy enemy = enemies[i];
                if (enemy == null)
                    continue;
                int rootId = enemy.gameObject.GetInstanceID();
                ActorInfo actor = new ActorInfo
                {
                    LoadId = unchecked((long)enemy.LoadID),
                    Motor = enemy.GetComponent<EnemyMotor>(),
                    Senses = enemy.GetComponent<EnemySenses>(),
                    Attack = enemy.GetComponent<EnemyAttack>(),
                };
                actorsByRoot[rootId] = actor;
                DaggerfallEntityBehaviour entity = enemy.GetComponent<DaggerfallEntityBehaviour>();
                if (entity != null)
                    enemyLoadIdsByEntity[entity.GetInstanceID()] = unchecked((long)enemy.LoadID);
            }
        }

        private static ushort CaptureState(ActorInfo actor, DaggerfallEntityBehaviour target, bool targetIsPlayer)
        {
            ushort state = 0;
            if (GameManager.Instance != null && GameManager.Instance.DisableAI) state |= 1 << 0;
            if (actor.Motor != null && actor.Motor.IsHostile) state |= 1 << 1;
            if (actor.Motor != null && actor.Motor.enabled) state |= 1 << 2;
            if (actor.Senses != null && actor.Senses.Target != null) state |= 1 << 3;
            if (actor.Senses != null && actor.Senses.TargetInSight) state |= 1 << 4;
            if (actor.Senses != null && actor.Senses.TargetInEarshot) state |= 1 << 5;
            if (actor.Senses != null && actor.Senses.DetectedTarget) state |= 1 << 6;
            if (actor.Senses != null && actor.Senses.Target == target && target != null) state |= 1 << 7;
            if (targetIsPlayer) state |= 1 << 8;
            if (actor.Attack != null && actor.Attack.enabled) state |= 1 << 9;
            if (actor.Attack != null && actor.Attack.MeleeTimer <= 0f) state |= 1 << 10;
            if (actor.Motor != null && actor.Motor.CanAct) state |= 1 << 11;
            if (actor.Motor != null && actor.Motor.ObstacleDetected) state |= 1 << 12;
            return state;
        }

        private static void RecordRelation(
            Dictionary<RelationKey, ulong> relations,
            Dictionary<ExactRelationKey, ulong> exactQueries,
            long[,] relationPairs,
            long[,] exactPairs,
            long[] exactRepeats,
            long[] relationRepeats,
            ActorInfo actor,
            int actorInstanceId,
            long targetLoadId,
            int targetInstanceId,
            int tick,
            QuerySignature signature,
            int siteIndex)
        {
            if (lastFrame != Time.frameCount)
            {
                sameFrameRelations.Clear();
                sameFrameExactQueries.Clear();
                lastFrame = Time.frameCount;
            }
            int fixedTick = Time.fixedDeltaTime > 0f
                ? Mathf.RoundToInt(Time.fixedTime / Time.fixedDeltaTime)
                : 0;
            if (lastFixedTick != fixedTick)
            {
                sameFixedRelations.Clear();
                sameFixedExactQueries.Clear();
                lastFixedTick = fixedTick;
            }

            RelationKey relationKey = new RelationKey
            {
                ActorLoadId = actor.LoadId,
                ActorInstanceId = actorInstanceId,
                TargetLoadId = targetLoadId,
                TargetInstanceId = targetInstanceId,
                Tick = tick,
            };
            ulong currentBit = 1UL << siteIndex;
            ulong previousMask;
            if (relations.TryGetValue(relationKey, out previousMask))
            {
                if ((previousMask & currentBit) != 0)
                    relationRepeats[siteIndex]++;
                for (int prior = 0; prior < relationPairs.GetLength(0); prior++)
                {
                    if (prior != siteIndex && (previousMask & (1UL << prior)) != 0)
                        relationPairs[prior, siteIndex]++;
                }
                relations[relationKey] = previousMask | currentBit;
            }
            else
                relations.Add(relationKey, currentBit);

            ExactRelationKey exactKey = new ExactRelationKey { Relation = relationKey, Signature = signature };
            if (exactQueries.TryGetValue(exactKey, out previousMask))
            {
                if ((previousMask & currentBit) != 0)
                    exactRepeats[siteIndex]++;
                for (int prior = 0; prior < exactPairs.GetLength(0); prior++)
                {
                    if (prior != siteIndex && (previousMask & (1UL << prior)) != 0)
                        exactPairs[prior, siteIndex]++;
                }
                exactQueries[exactKey] = previousMask | currentBit;
            }
            else
                exactQueries.Add(exactKey, currentBit);
        }

        private static void AppendRelationSummary(StringBuilder output, string label, long[,] relationPairs, long[,] exactPairs, long[] exact, long[] related)
        {
            output.Append(label).AppendLine("_RELATION_OVERLAP_OR_EXACT_REUSE");
            output.AppendLine("site\trepeatedRelationCalls\trepeatedExactQueryCalls\trelationPairCount\texactPairCount");
            for (int i = 0; i < relationPairs.GetLength(0); i++)
            {
                long relationPairTotal = 0;
                long exactPairTotal = 0;
                for (int j = 0; j < relationPairs.GetLength(1); j++)
                {
                    relationPairTotal += relationPairs[i, j];
                    exactPairTotal += exactPairs[i, j];
                }
                output.Append(siteNames[i]).Append('\t').Append(related[i]).Append('\t').Append(exact[i]).Append('\t')
                    .Append(relationPairTotal).Append('\t').Append(exactPairTotal).AppendLine();
            }
            output.AppendLine("siteA\tsiteB\trelationPairs\texactQueryPairs");
            for (int i = 0; i < relationPairs.GetLength(0); i++)
                for (int j = i + 1; j < relationPairs.GetLength(1); j++)
                    if (relationPairs[i, j] != 0 || relationPairs[j, i] != 0 || exactPairs[i, j] != 0 || exactPairs[j, i] != 0)
                        output.Append(siteNames[i]).Append('\t').Append(siteNames[j]).Append('\t')
                            .Append(relationPairs[i, j] + relationPairs[j, i]).Append('\t')
                            .Append(exactPairs[i, j] + exactPairs[j, i]).AppendLine();
        }

        private static string FormatTarget(long targetLoadId)
        {
            if (targetLoadId == PlayerTargetId)
                return "PLAYER";
            if (targetLoadId != 0)
                return "ENEMY:" + targetLoadId;
            return "NON_ENEMY_OR_NONE";
        }

        private static string FormatState(ushort state)
        {
            StringBuilder output = new StringBuilder(128);
            for (int i = 0; i < stateNames.Length; i++)
            {
                if ((state & (1 << i)) == 0)
                    continue;
                if (output.Length != 0)
                    output.Append(',');
                output.Append(stateNames[i]);
            }
            return output.Length == 0 ? "none" : output.ToString();
        }

        private static void ClearCapture()
        {
            capturing = false;
            alignWithFrameWorkMeasurement = false;
            captureActorsRegistered = false;
            lastQueryActivityFrame = -1;
            queryActivityFrames = 0;
            rows.Clear();
            actorsByRoot.Clear();
            enemyLoadIdsByEntity.Clear();
            sameFrameRelations.Clear();
            sameFixedRelations.Clear();
            sameFrameExactQueries.Clear();
            sameFixedExactQueries.Clear();
            Array.Clear(siteTotals, 0, siteTotals.Length);
            Array.Clear(sameFrameSitePairs, 0, sameFrameSitePairs.Length);
            Array.Clear(sameFixedSitePairs, 0, sameFixedSitePairs.Length);
            Array.Clear(sameFrameExactSitePairs, 0, sameFrameExactSitePairs.Length);
            Array.Clear(sameFixedExactSitePairs, 0, sameFixedExactSitePairs.Length);
            Array.Clear(sameFrameExactRepeats, 0, sameFrameExactRepeats.Length);
            Array.Clear(sameFixedExactRepeats, 0, sameFixedExactRepeats.Length);
            Array.Clear(sameFrameRelationRepeats, 0, sameFrameRelationRepeats.Length);
            Array.Clear(sameFixedRelationRepeats, 0, sameFixedRelationRepeats.Length);
            lastFrame = -1;
            lastFixedTick = -1;
            registeredEnemyCount = 0;
            unknownActorQueries = 0;
            duplicatePlayerSightReuses = 0;
            startFrame = 0;
            endFrame = 0;
        }

        private static bool BeginRecord()
        {
            if (!capturing)
                return false;

            if (alignWithFrameWorkMeasurement)
            {
                if (!PortableRuntimeV2FrameWorkDiagnostics.IsMeasuring)
                    return false;

                if (!captureActorsRegistered)
                {
                    RegisterActors();
                    captureActorsRegistered = true;
                    startFrame = Time.frameCount;
                }
            }

            if (lastQueryActivityFrame != Time.frameCount)
            {
                lastQueryActivityFrame = Time.frameCount;
                queryActivityFrames++;
            }

            return true;
        }
    }
}
#endif
