using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2EnemyDormancyContractTests
    {
        [Test]
        public void SleepBoundaryRequiresTwoMarginsAndStrictlyExcludesTheBoundary()
        {
            const float envelope = 10f;
            const float margin = 1f;

            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundary(12f, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundary(12.001f, envelope, margin));
            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundary(float.NaN, envelope, margin));
            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundary(float.PositiveInfinity, envelope, margin));
        }

        [Test]
        public void WakeBoundaryIncludesTheStockEnvelopeAndOneMovementMargin()
        {
            const float envelope = 10f;
            const float margin = 1f;

            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundary(11f, envelope, margin));
            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundary(11.001f, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundary(float.NaN, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundary(float.PositiveInfinity, envelope, margin));
        }

        [Test]
        public void WakeMarginMatchesOneFixedStepOfRunSpeedPlusTwoNativeUnits()
        {
            Assert.AreEqual(
                0.19184f,
                PortableRuntimeV2DungeonEnemyDormancy.ComputeWakeMargin(7.092f, 0.02f, 0.025f),
                0.00001f);
            Assert.IsTrue(float.IsNaN(
                PortableRuntimeV2DungeonEnemyDormancy.ComputeWakeMargin(float.NaN, 0.02f, 0.025f)));
        }

        [Test]
        public void SquaredBoundariesPreserveFailSafeThresholdsWithoutPerActorSqrt()
        {
            const float envelope = 10f;
            const float margin = 1f;

            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundarySquared(144f, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundarySquared(144.01f, envelope, margin));
            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsPastSleepBoundarySquared(float.NaN, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundarySquared(121f, envelope, margin));
            Assert.IsFalse(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundarySquared(121.01f, envelope, margin));
            Assert.IsTrue(
                PortableRuntimeV2DungeonEnemyDormancy.IsWithinWakeBoundarySquared(float.NaN, envelope, margin));

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs"));
            StringAssert.DoesNotContain("float distance = Mathf.Sqrt(distanceSquared)", source);
            StringAssert.Contains("sleepEvents++", source);
            StringAssert.Contains("sourceRejected={5}; dynamicRejected={6}", source);
        }

        [Test]
        public void CandidateIsDevelopmentOnlyDefaultOffAndDoesNotDisableGameplayComponents()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs"));
            StringAssert.StartsWith("#if UNITY_EDITOR || DEVELOPMENT_BUILD", source);
            StringAssert.Contains("static bool enabled;", source);
            StringAssert.Contains("get { return enabled; }", source);
            StringAssert.Contains("enabled = false;", source);
            StringAssert.Contains("ShouldSkipFixedUpdate(EnemySenses senses)", source);
            StringAssert.Contains("senses.HasDormancySafeSensingState(player)", source);
            StringAssert.DoesNotContain("SetActive(false)", source);
            StringAssert.DoesNotContain(".enabled = false", source);
            StringAssert.DoesNotContain("GetSaveData(", source);
            StringAssert.DoesNotContain("ISerializableGameObject", source);
        }

        [Test]
        public void SensorEarlyOutLeavesTheExistingMotorAndAttackCallbacksInPlace()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string senses = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));
            string motor = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemyMotor.cs"));
            string attack = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemyAttack.cs"));

            int callback = senses.IndexOf(
                "PortableRuntimeV2FrameWorkDiagnostics.RecordCallback(",
                StringComparison.Ordinal);
            int earlyOut = senses.IndexOf(
                "PortableRuntimeV2DungeonEnemyDormancy.ShouldSkipFixedUpdate(this)",
                StringComparison.Ordinal);
            int meaningfulWork = senses.IndexOf(
                "PortableRuntimeV2FrameWorkDiagnostics.RecordMeaningfulWork(",
                StringComparison.Ordinal);

            Assert.GreaterOrEqual(callback, 0);
            Assert.Greater(earlyOut, callback);
            Assert.Greater(meaningfulWork, earlyOut);
            StringAssert.Contains("void FixedUpdate()", motor);
            StringAssert.Contains("void FixedUpdate()", attack);
            StringAssert.DoesNotContain("PortableRuntimeV2DungeonEnemyDormancy.ShouldSkipFixedUpdate", motor);
            StringAssert.DoesNotContain("PortableRuntimeV2DungeonEnemyDormancy.ShouldSkipFixedUpdate", attack);
        }

        [Test]
        public void AdmissionFailsClosedOutsideAStockUnmodifiedDungeonActor()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs"));

            StringAssert.Contains("enterExit.IsPlayerInsideDungeon", source);
            StringAssert.Contains("mods.LoadedModCount != 0", source);
            StringAssert.Contains("GetComponentsInChildren(true, componentScratch)", source);
            StringAssert.Contains("TryFindUniqueMarker", source);
            StringAssert.Contains("MarkerPositionTolerance = 0.01f", source);
            StringAssert.Contains("matchedMarker.isCustomData", source);
            StringAssert.Contains("matchedMarker.classicSpawnDistanceType > 6", source);
            StringAssert.Contains("enemy.LoadID == 0", source);
            StringAssert.Contains("senses.HasDormancySafeSensingState(player)", source);
            StringAssert.Contains("state.effects.EffectCount != 0", source);
            StringAssert.Contains("state.mobile.EnemyState != MobileStates.Idle", source);
            StringAssert.Contains("state.motor.GiveUpTimer != 0", source);
            StringAssert.Contains("state.motor.KnockbackSpeed > 0f", source);
            StringAssert.Contains("!state.controller.isGrounded", source);
        }

        [Test]
        public void GameplayMutationsHaveImmediateWakeHooks()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string senses = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));
            string entity = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/Entities/DaggerfallEntity.cs"));
            string effects = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/MagicAndEffects/EntityEffectManager.cs"));
            string mobile = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Internal/Base/MobileUnit.cs"));
            string quest = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/Questing/Components/QuestResourceBehaviour.cs"));

            StringAssert.Contains(
                "PortableRuntimeV2DungeonEnemyDormancy.NotifyTargetAssignment(this, oldTarget, value)", senses);
            StringAssert.Contains("PortableRuntimeV2DungeonEnemyDormancy.Wake(entityBehaviour)", entity);
            StringAssert.Contains("PortableRuntimeV2DungeonEnemyDormancy.Wake(this)", effects);
            StringAssert.Contains("PortableRuntimeV2DungeonEnemyDormancy.Wake(this)", mobile);
            StringAssert.Contains("NotifyActorLifecycleChanged()", quest);
        }

        [Test]
        public void TargetingAnEnemyWakesTheTargetAndPreexistingRelationsFailAwake()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string manager = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs"));
            string senses = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/Game/EnemySenses.cs"));

            StringAssert.Contains(
                "PortableRuntimeV2DungeonEnemyDormancy.NotifyTargetAssignment(this, oldTarget, value)",
                senses);
            Assert.AreEqual(2, CountOccurrences(senses,
                "PortableRuntimeV2DungeonEnemyDormancy.NotifyTargetAssignment(this, oldTarget, value)"));
            StringAssert.Contains("EnsureTargetReferenceIndex(dungeon)", manager);
            StringAssert.Contains("FindObjectsOfType<EnemySenses>()", manager);
            StringAssert.Contains("IsTargetedByOtherActor(senses)", manager);
            StringAssert.Contains("Wake(oldTarget)", manager);
            StringAssert.Contains("Wake(newTarget)", manager);
        }

        [Test]
        public void OrdinaryFarEnemyNeedsStableSafeRangeBeforeSleeping()
        {
            string source = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");

            StringAssert.Contains("state.sourceEligible = true", source);
            StringAssert.Contains("if (!IsCurrentlySafeToSleep(senses, state, player, cachedGameManager))", source);
            StringAssert.Contains("state.outOfRangeSince = now", source);
            StringAssert.Contains("now - state.outOfRangeSince < StableOutOfRangeSeconds", source);
            StringAssert.Contains("state.dormant = true", source);
            StringAssert.Contains("const float StableOutOfRangeSeconds = 1.1f", source);
        }

        [Test]
        public void TargetEncounterAndPursuitStateFailAwake()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");
            string senses = ReadProjectSource("Assets/Scripts/Game/EnemySenses.cs");

            StringAssert.Contains("target == null", senses);
            StringAssert.Contains("secondaryTarget == null", senses);
            StringAssert.Contains("!detectedTarget", senses);
            StringAssert.Contains("!hasEncounteredPlayer", senses);
            StringAssert.Contains("lastHadLOSTimer <= 0f", senses);
            StringAssert.Contains("state.mobile.EnemyState != MobileStates.Idle", manager);
            StringAssert.Contains("state.motor.GiveUpTimer != 0", manager);
            StringAssert.Contains("senses.QuestBehaviour != null", manager);
        }

        [Test]
        public void QuestInjectedAndEffectfulActorsFailAwake()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");

            StringAssert.Contains("state.enemy.QuestSpawn", manager);
            StringAssert.Contains("senses.QuestBehaviour != null", manager);
            StringAssert.Contains("mods.LoadedModCount != 0", manager);
            StringAssert.Contains("DaggerfallUnity.Settings.AssetInjection", manager);
            StringAssert.Contains("matchedMarker.isCustomData", manager);
            StringAssert.Contains("state.effects.EffectCount != 0", manager);
        }

        [Test]
        public void DamagedAlliedMovingAndAttackingActorsFailAwake()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");

            StringAssert.Contains("CurrentHealth != state.entityBehaviour.Entity.MaxHealth", manager);
            StringAssert.Contains("Entity.Team == MobileTeams.PlayerAlly", manager);
            StringAssert.Contains("state.mobile.Enemy.Team == MobileTeams.PlayerAlly", manager);
            StringAssert.Contains("state.motor.KnockbackSpeed > 0f", manager);
            StringAssert.Contains("!state.controller.isGrounded", manager);
            StringAssert.Contains("state.controller.velocity.sqrMagnitude > 0.0001f", manager);
            StringAssert.Contains("state.mobile.DoMeleeDamage", manager);
            StringAssert.Contains("state.mobile.ShootArrow", manager);
            StringAssert.Contains("state.attack.MeleeTimer > 0f", manager);
            StringAssert.Contains("state.mobile.IsPlayingOneShot()", manager);
        }

        [Test]
        public void HealthAndEffectMutationsWakeBeforeApplyingTheirStockChanges()
        {
            string entity = ReadProjectSource("Assets/Scripts/Game/Entities/DaggerfallEntity.cs");
            string effects = ReadProjectSource("Assets/Scripts/Game/MagicAndEffects/EntityEffectManager.cs");
            int wake = entity.IndexOf("PortableRuntimeV2DungeonEnemyDormancy.Wake(entityBehaviour)", StringComparison.Ordinal);
            int healthWrite = entity.IndexOf("currentHealth = (restoreMode)", StringComparison.Ordinal);
            int assignBundle = effects.IndexOf("public void AssignBundle(", StringComparison.Ordinal);
            int effectWake = effects.IndexOf("PortableRuntimeV2DungeonEnemyDormancy.Wake(this)", assignBundle, StringComparison.Ordinal);

            Assert.GreaterOrEqual(wake, 0);
            Assert.Greater(healthWrite, wake);
            Assert.GreaterOrEqual(assignBundle, 0);
            Assert.Greater(effectWake, assignBundle);
        }

        [Test]
        public void TargetAssignmentUpdatesIndexAndWakesOwnerAndTargetImmediately()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");

            StringAssert.Contains("AdjustTargetReferenceCount(owner, oldTarget, -1)", manager);
            StringAssert.Contains("AdjustTargetReferenceCount(owner, newTarget, 1)", manager);
            StringAssert.Contains("Wake(owner)", manager);
            StringAssert.Contains("Wake(oldTarget)", manager);
            StringAssert.Contains("Wake(newTarget)", manager);
            StringAssert.Contains("targetReferenceIndexValid = false", manager);
            StringAssert.Contains("if (!EnsureTargetReferenceIndex(dungeon))", manager);
        }

        [Test]
        public void RuntimeTierDoesNotMutateEnemyIdentityCountOrSaveFormat()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");
            string enemy = ReadProjectSource("Assets/Scripts/Internal/DaggerfallEnemy.cs");

            StringAssert.DoesNotMatch(@"(?:enemy|state\.enemy)\.LoadID\s*=(?!=)", manager);
            StringAssert.DoesNotContain("GetSaveData(", manager);
            StringAssert.DoesNotContain("RestoreSaveData(", manager);
            StringAssert.DoesNotContain("Destroy(", manager);
            StringAssert.DoesNotContain("SetActive(false)", manager);
            StringAssert.Contains("ActiveGameObjectDatabase.RegisterEnemy(gameObject)", enemy);
            StringAssert.DoesNotContain("ISerializableGameObject", manager);
        }

        [Test]
        public void SaveDungeonActorLifecycleAndFeatureOffClearSchedulingState()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");
            string save = ReadProjectSource("Assets/Scripts/Game/Serialization/SerializableEnemy.cs");
            string enemy = ReadProjectSource("Assets/Scripts/Internal/DaggerfallEnemy.cs");
            string quest = ReadProjectSource("Assets/Scripts/Game/Questing/Components/QuestResourceBehaviour.cs");
            string skip = ExtractMethod(manager, "public static bool ShouldSkipFixedUpdate(");

            StringAssert.Contains("ClearActorStates();", manager);
            StringAssert.Contains("ResetMarkerCache(null);", manager);
            StringAssert.Contains("NotifyDungeonOrSaveChanged()", save);
            StringAssert.Contains("NotifyActorLifecycleChanged()", enemy);
            StringAssert.Contains("NotifyActorLifecycleChanged()", quest);
            StringAssert.Contains("if (!enabled || !senses)", skip);
        }

        [Test]
        public void HysteresisAndPerEnemySchedulerUseBoundedSquaredDistanceWork()
        {
            string manager = ReadProjectSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DungeonEnemyDormancy.cs");
            string scheduler = ExtractMethod(manager, "public static bool ShouldSkipFixedUpdate(");

            StringAssert.Contains("const float AwakeHoldSeconds = 1.1f", manager);
            StringAssert.Contains("distanceSquared > boundarySquared", manager);
            StringAssert.Contains("distanceSquared <= boundarySquared", manager);
            StringAssert.Contains("delta.sqrMagnitude", scheduler);
            StringAssert.DoesNotContain("Physics.", scheduler);
            StringAssert.DoesNotContain("Raycast", scheduler);
            StringAssert.DoesNotContain("FindObjectsOfType", scheduler);
            StringAssert.DoesNotContain(".ToList(", scheduler);
            StringAssert.DoesNotMatch(@"\bnew\s+[A-Za-z_]", StripComments(scheduler));
        }

        static string ReadProjectSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        static string ExtractMethod(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0)
                return string.Empty;

            int openBrace = source.IndexOf('{', start);
            if (openBrace < 0)
                return string.Empty;

            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{')
                    depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(openBrace, i - openBrace + 1);
            }

            return string.Empty;
        }

        static string StripComments(string source)
        {
            return System.Text.RegularExpressions.Regex.Replace(
                source,
                @"//[^\r\n]*|/\*[\s\S]*?\*/",
                string.Empty);
        }

        static int CountOccurrences(string value, string needle)
        {
            int count = 0;
            int offset = 0;
            while ((offset = value.IndexOf(needle, offset, StringComparison.Ordinal)) >= 0)
            {
                count++;
                offset += needle.Length;
            }
            return count;
        }
    }
}
