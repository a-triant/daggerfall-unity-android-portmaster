// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.Questing;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
using DaggerfallWorkshop.PortableRuntimeV2;
#endif

namespace DaggerfallWorkshop.Game.Entity
{
    /// <summary>
    /// Hosts DaggerfallEntity for living GameObjects.
    /// </summary>
    public class DaggerfallEntityBehaviour : MonoBehaviour
    {
        #region Fields

        public EntityTypes EntityType = EntityTypes.None;
        EntityTypes lastEntityType = EntityTypes.None;
        DaggerfallEntity entity = null;
        DaggerfallLoot corpseLootContainer = null;

        #endregion

        #region Properties

        /// <summary>
        /// Gets entity as PlayerEntity.
        /// </summary>
        public DaggerfallEntity Entity
        {
            get { return entity; }
            set { SetEntityValue(value); }
        }

        /// <summary>
        /// Gets or sets reference to loot container spawned at time of entity death.
        /// </summary>
        public DaggerfallLoot CorpseLootContainer
        {
            get { return corpseLootContainer; }
            set { corpseLootContainer = value; }
        }

        #endregion

        #region Unity

        private void Awake()
        {
            SetEntityType(EntityType);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnEnable()
        {
#if UNITY_EDITOR
            PortableRuntimeV2MobilePersonDiagnostics.RecordActorLifecycleChange();
#endif
            PortableRuntimeV2DungeonEnemyDormancy.Wake(this);
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            PortableRuntimeV2MobilePersonDiagnostics.RecordActorLifecycleChange();
#endif
            PortableRuntimeV2DungeonEnemyDormancy.Wake(this);
        }
#endif

        void FixedUpdate()
        {
            if (Entity == null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                PortableRuntimeV2FrameWorkDiagnostics.RecordCallbackEarlyReturn(
                    PortableRuntimeV2FrameWorkSubsystem.EntityFixedUpdate);
#endif
                return;
            }
#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
            if (DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2DiagnosticToolbox.ShouldSuppress(
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxFeature.EntityBackground,
                this,
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxLocality.EntityBackground))
                return;
#endif
#if UNITY_EDITOR
            using DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FixedUpdateAttribution.Scope fixedUpdateAttributionTiming =
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FixedUpdateAttribution.BeginScope(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FixedUpdateOwner.DaggerfallEntityBehaviour);
#endif
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            using (PortableRuntimeV2SourceTimingScope sourceTiming =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.EntitiesAiEffects))
            {
                PortableRuntimeV2SourceTimings.Count(
                    PortableRuntimeV2SourceTimingCounter.EntityFixedUpdateDispatchCalls);
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            using (PortableRuntimeV2FrameWorkDiagnostics.BeginScope(
                PortableRuntimeV2FrameWorkSubsystem.EntityFixedUpdate))
            {
            PortableRuntimeV2FrameWorkDiagnostics.RecordOperation(
                PortableRuntimeV2FrameWorkOperation.EntityFixedUpdateCalls);
#endif
#if UNITY_EDITOR
            if (DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FixedUpdateAttribution
                .ShouldSuppressMeaningfulWork(
                    DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2FixedUpdateOwner.DaggerfallEntityBehaviour))
            {
                PortableRuntimeV2FrameWorkDiagnostics.RecordCallbackEarlyReturn(
                    PortableRuntimeV2FrameWorkSubsystem.EntityFixedUpdate);
                return;
            }
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PortableRuntimeV2DungeonEnemyDormancy.ShouldSkipDormantEntityDispatch(this, true))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                PortableRuntimeV2FrameWorkDiagnostics.RecordCallbackEarlyReturn(
                    PortableRuntimeV2FrameWorkSubsystem.EntityFixedUpdate);
#endif
                return;
            }
#endif
#if UNITY_EDITOR
            if (PortableRuntimeV2MobilePersonDiagnostics.IsCollectionEnabled && Entity is CivilianEntity)
            {
                using (PortableRuntimeV2MobilePersonDiagnostics.TimingScope civilianFixedUpdateTiming =
                    PortableRuntimeV2MobilePersonDiagnostics.BeginScope(
                        PortableRuntimeV2MobilePersonTiming.CivilianEntityFixedUpdate))
                {
                    PortableRuntimeV2MobilePersonDiagnostics.Count(
                        PortableRuntimeV2MobilePersonCounter.CivilianEntityFixedUpdateCalls);
                    Entity.FixedUpdate();
                }
            }
            else
            {
                Entity.FixedUpdate();
            }
#else
            Entity.FixedUpdate();
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            }
#endif
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            }
#endif
        }

        void Update()
        {
#if PORTABLE_RUNTIME_V2_DIAGNOSTIC_TOOLBOX
            if (DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2DiagnosticToolbox.ShouldSuppress(
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxFeature.EntityBackground,
                this,
                DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2ToolboxLocality.EntityBackground))
                return;
#endif
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            using (PortableRuntimeV2SourceTimingScope sourceTiming =
                PortableRuntimeV2SourceTimings.BeginScope(
                    PortableRuntimeV2SourceTimingBucket.EntitiesAiEffects))
            {
                PortableRuntimeV2SourceTimings.Count(
                    PortableRuntimeV2SourceTimingCounter.EntityUpdateDispatchCalls);
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            using (PortableRuntimeV2FrameWorkDiagnostics.BeginScope(
                PortableRuntimeV2FrameWorkSubsystem.EntityUpdate))
            {
            PortableRuntimeV2FrameWorkDiagnostics.RecordOperation(
                PortableRuntimeV2FrameWorkOperation.EntityUpdateCalls);
#endif
            // Change entity type
            if (EntityType != lastEntityType)
            {
                SetEntityType(EntityType);
                lastEntityType = EntityType;
            }

            // Exit when no entity set
            if (Entity == null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                PortableRuntimeV2FrameWorkDiagnostics.RecordCallbackEarlyReturn(
                    PortableRuntimeV2FrameWorkSubsystem.EntityUpdate);
#endif
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PortableRuntimeV2DungeonEnemyDormancy.ShouldSkipDormantEntityDispatch(this, false))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
                PortableRuntimeV2FrameWorkDiagnostics.RecordCallbackEarlyReturn(
                    PortableRuntimeV2FrameWorkSubsystem.EntityUpdate);
#endif
                return;
            }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            PortableRuntimeV2FrameWorkDiagnostics.RecordMeaningfulWork(
                PortableRuntimeV2FrameWorkSubsystem.EntityUpdate);
#endif

            // Update entity
#if UNITY_EDITOR
            if (PortableRuntimeV2MobilePersonDiagnostics.IsCollectionEnabled && Entity is CivilianEntity)
            {
                using (PortableRuntimeV2MobilePersonDiagnostics.TimingScope civilianUpdateTiming =
                    PortableRuntimeV2MobilePersonDiagnostics.BeginScope(
                        PortableRuntimeV2MobilePersonTiming.CivilianEntityUpdate))
                {
                    PortableRuntimeV2MobilePersonDiagnostics.Count(
                        PortableRuntimeV2MobilePersonCounter.CivilianEntityUpdateCalls);
                    Entity.Update(this);
                }
            }
            else
            {
                Entity.Update(this);
            }
#else
            Entity.Update(this);
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS
            }
#endif
#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS
            }
#endif
        }

        #endregion

        #region Special Damage Methods

        /// <summary>
        /// Cause fatigue damage to entity with additional logic.
        /// </summary>
        /// <param name="sourceEffect">Source effect.</param>
        /// <param name="amount">Amount to damage fatigue.</param>
        /// <param name="assignMultiplier">Optionally assign fatigue multiplier.</param>
        public void DamageFatigueFromSource(IEntityEffect sourceEffect, int amount, bool assignMultiplier = false)
        {
            // Skip fatigue damage from effects if this is a non-hostile enemy
            // This is a hack to support N0B00Y08 otherwise warrior will aggro if player casts Sleep on them
            // Warrior does not aggro in classic and it seems impossible to cast this class of spell on non-hostiles in classic
            // Would prefer a better system such as a quest action to whitelist certain spells on a Foe resource
            // But this will get job done in this case and we can expand/improve later
            if (!IsHostileEnemy() && !(Entity is PlayerEntity))
                return;

            DamageFatigueFromSource(sourceEffect.Caster, amount, assignMultiplier);
        }

        /// <summary>
        /// Check if this entity is a hostile enemy.
        /// Currently only used to block damage and aggro from Sleep spell in N0B00Y08.
        /// </summary>
        /// <returns>True if this entity is a hostile enemy.</returns>
        bool IsHostileEnemy()
        {
            EnemyMotor enemyMotor = transform.GetComponent<EnemyMotor>();
            return enemyMotor && enemyMotor.IsHostile;
        }

        /// <summary>
        /// Cause damage to entity health with additional logic.
        /// </summary>
        /// <param name="sourceEffect">Source effect.</param>
        /// <param name="amount">Amount to damage health.</param>
        /// <param name="showBlood">Show blood splash.</param>
        /// <param name="bloodPosition">Blood splash position.</param>
        public void DamageHealthFromSource(IEntityEffect sourceEffect, int amount, bool showBlood, Vector3 bloodPosition)
        {
            DamageHealthFromSource(sourceEffect.Caster, amount, showBlood, bloodPosition);
        }

        /// <summary>
        /// Cause spell point damage to entity with additional logic.
        /// </summary>
        /// <param name="sourceEffect">Source effect.</param>
        /// <param name="amount">Amount to damage spell points.</param>
        public void DamageMagickaFromSource(IEntityEffect sourceEffect, int amount)
        {
            DamageMagickaFromSource(sourceEffect.Caster, amount);
        }

        /// <summary>
        /// Cause fatigue damage to entity with additional logic.
        /// </summary>
        /// <param name="sourceEntityBehaviour">Source entity behaviour.</param>
        /// <param name="amount">Amount to damage fatigue.</param>
        /// <param name="assignMultiplier">Optionally assign fatigue multiplier.</param>
        public void DamageFatigueFromSource(DaggerfallEntityBehaviour sourceEntityBehaviour, int amount, bool assignMultiplier = false)
        {
            // Remove fatigue amount
            Entity.DecreaseFatigue(amount, assignMultiplier);

            // Post-attack logic on source
            HandleAttackFromSource(sourceEntityBehaviour);
        }

        /// <summary>
        /// Cause damage to entity health with additional logic.
        /// </summary>
        /// <param name="sourceEntityBehaviour">Source entity behaviour.</param>
        /// <param name="amount">Amount to damage health.</param>
        /// <param name="showBlood">Show blood splash.</param>
        /// <param name="bloodPosition">Blood splash position.</param>
        public void DamageHealthFromSource(DaggerfallEntityBehaviour sourceEntityBehaviour, int amount, bool showBlood, Vector3 bloodPosition)
        {
            // Remove health amount
            Entity.DecreaseHealth(amount);

            // Post-attack logic on source
            HandleAttackFromSource(sourceEntityBehaviour);

            // Show blood
            if (showBlood)
            {
                EnemyBlood blood = transform.GetComponent<EnemyBlood>();
                if (blood)
                    blood.ShowBloodSplash(0, bloodPosition);
            }
        }

        /// <summary>
        /// Cause spell point damage to entity with additional logic.
        /// </summary>
        /// <param name="sourceEntityBehaviour">Source entity behaviour.</param>
        /// <param name="amount">Amount to damage spell points.</param>
        public void DamageMagickaFromSource(DaggerfallEntityBehaviour sourceEntityBehaviour, int amount)
        {
            // Remove fatigue amount
            Entity.DecreaseMagicka(amount);

            // Post-attack logic on source
            HandleAttackFromSource(sourceEntityBehaviour);
        }

        /// <summary>
        /// Handle shared logic when player attacks entity.
        /// </summary>
        public void HandleAttackFromSource(DaggerfallEntityBehaviour sourceEntityBehaviour)
        {
            // Break "normal power" concealment effects on source
            if (sourceEntityBehaviour && sourceEntityBehaviour.Entity.IsMagicallyConcealedNormalPower)
                EntityEffectManager.BreakNormalPowerConcealmentEffects(sourceEntityBehaviour);

            // When source is player
            if (sourceEntityBehaviour == GameManager.Instance.PlayerEntityBehaviour)
            {
                PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
                // Handle civilian NPC crime reporting
                if (EntityType == EntityTypes.CivilianNPC)
                {
                    MobilePersonNPC mobileNpc = transform.GetComponent<MobilePersonNPC>();
                    if (mobileNpc)
                    {
                        // Handle assault or murder
                        if (Entity.CurrentHealth > 0)
                        {
                            playerEntity.CrimeCommitted = PlayerEntity.Crimes.Assault;
                            playerEntity.SpawnCityGuards(true);
                        }
                        else
                        {
                            if (!mobileNpc.IsGuard)
                            {
                                playerEntity.TallyCrimeGuildRequirements(false, 5);
                                playerEntity.CrimeCommitted = PlayerEntity.Crimes.Murder;
                                playerEntity.SpawnCityGuards(true);
                            }
                            else
                            {
                                playerEntity.CrimeCommitted = PlayerEntity.Crimes.Assault;
                                playerEntity.SpawnCityGuard(mobileNpc.transform.position, mobileNpc.transform.forward);
                            }

                            // Disable when dead
                            mobileNpc.Motor.gameObject.SetActive(false);
                        }
                    }
                }

                // Handle equipped Azura's Star trapping slain enemy monsters
                // This is always successful if Azura's Star is empty and equipped
                if (EntityType == EntityTypes.EnemyMonster && playerEntity.IsAzurasStarEquipped && entity.CurrentHealth <= 0)
                {
                    EnemyEntity enemyEntity = entity as EnemyEntity;
                    if (SoulTrap.FillEmptyTrapItem((MobileTypes)enemyEntity.MobileEnemy.ID, true))
                    {
                        DaggerfallUI.AddHUDText(TextManager.Instance.GetLocalizedText("trapSuccess"), 1.5f);
                    }
                }

                // Handle mobile enemy aggro
                if (EntityType == EntityTypes.EnemyClass || EntityType == EntityTypes.EnemyMonster)
                {
                    // Make enemy aggressive to player
                    EnemyMotor enemyMotor = transform.GetComponent<EnemyMotor>();
                    if (enemyMotor)
                    {
                        if (!enemyMotor.IsHostile)
                        {
                            GameManager.Instance.MakeEnemiesHostile();
                        }
                        enemyMotor.MakeEnemyHostileToAttacker(GameManager.Instance.PlayerEntityBehaviour);
                    }

                    // Handle killing guards
                    EnemyEntity enemyEntity = entity as EnemyEntity;
                    if (enemyEntity.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch && entity.CurrentHealth <= 0)
                    {
                        playerEntity.TallyCrimeGuildRequirements(false, 1);
                        playerEntity.CrimeCommitted = PlayerEntity.Crimes.Murder;
                    }
                }
            }
        }

        #endregion

        #region Private Methods

        void SetEntityType(EntityTypes type)
        {
            switch (type)
            {
                case EntityTypes.None:
                    Entity = null;
                    break;
                case EntityTypes.Player:
                    Entity = new PlayerEntity(this);
                    break;
                case EntityTypes.CivilianNPC:
                    Entity = new CivilianEntity(this);
                    break;
            }

            lastEntityType = type;

            if (Entity != null)
                Entity.SetEntityDefaults();
        }

        void SetEntityValue(DaggerfallEntity value)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (entity != value)
                PortableRuntimeV2DungeonEnemyDormancy.Wake(this);
#endif
            RaiseOnSetEntityHandler(entity, value);
            entity = value;
        }

        #endregion

        #region Events

        public delegate void OnSetEntityHandler(DaggerfallEntity oldEntity, DaggerfallEntity newEntity);
        public event OnSetEntityHandler OnSetEntity;
        void RaiseOnSetEntityHandler(DaggerfallEntity oldEntity, DaggerfallEntity newEntity)
        {
            if (OnSetEntity != null)
                OnSetEntity(oldEntity, newEntity);
        }

        #endregion
    }
}
