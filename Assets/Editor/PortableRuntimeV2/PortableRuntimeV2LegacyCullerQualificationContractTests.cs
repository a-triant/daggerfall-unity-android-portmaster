using System.IO;
using NUnit.Framework;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2LegacyCullerQualificationContractTests
    {
        [Test]
        public void NormalEditorUsesProductionByDefaultAndQualificationOverridesRemainAvailable()
        {
#if PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive);
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideSpecified);
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    true,
                    true));
#else
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideActive);
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.IsLegacyObjectDistanceCullingQualificationOverrideSpecified);
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    true,
                    true));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategoryForActiveConfiguration(
                    CulledGameObjectCategory.DungeonBlock,
                    true,
                    true));
#endif
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    false,
                    true,
                    true));
#if !PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    true,
                    false));
#endif
            Assert.IsFalse(PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(false, true, true));
            Assert.IsTrue(PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(true, true, true));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    true,
                    false,
                    false));
        }

        [Test]
        public void ProductionRunGateEnablesOnlyTheSettingControlledRK3326PortableProfile()
        {
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
                    true,
                    true,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
                    false,
                    true,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
                    true,
                    true,
                    false));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
                    true,
                    false,
                    false));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingProduction(
                    false,
                    false,
                    false));

            string profile = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2PortableHandheldProfile.cs"));
            StringAssert.Contains(
                "return ShouldRunLegacyObjectDistanceCullingProduction(",
                profile);
        }

        [Test]
        public void ProductionRK3326CategoryPolicyIncludesMatureSetAndFailsOpenForUnknowns()
        {
            CulledGameObjectCategory[] nonBlockCategories =
            {
                CulledGameObjectCategory.Billboard,
                CulledGameObjectCategory.FoeSpawner,
                CulledGameObjectCategory.Enemy,
                CulledGameObjectCategory.DungeonBlock,
                CulledGameObjectCategory.ActionDoor,
                CulledGameObjectCategory.StaticNPC,
                CulledGameObjectCategory.Loot,
            };

            Assert.AreEqual(
                254,
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingProductionCategoryMask);
            Assert.AreEqual(
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingProductionCategoryMask,
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllCategoryMask);
            Assert.AreEqual(
                238,
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllNonBlockMask);

            for (int i = 0; i < nonBlockCategories.Length; i++)
            {
                Assert.IsTrue(
                    PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                        nonBlockCategories[i],
                        true),
                    nonBlockCategories[i].ToString());
            }

            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                    CulledGameObjectCategory.DungeonBlock,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                    CulledGameObjectCategory.Unknown,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                    (CulledGameObjectCategory)999,
                    true));

            // Preserve the stock non-RK release category behavior.
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                    CulledGameObjectCategory.DungeonBlock,
                    false));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceProductionCategory(
                    CulledGameObjectCategory.Unknown,
                    false));

            string manager = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets/Android/Scripts/CulledGameObjectManager.cs"));
            StringAssert.Contains(
                "ShouldCullLegacyObjectDistanceCategoryForActiveConfiguration(",
                manager);
        }

        [Test]
        public void PortableQualificationKeepsDungeonBlocksOffByDefaultAndAllowsExplicitMask()
        {
            Assert.IsFalse(
                IsEnabled(
                    CulledGameObjectCategory.DungeonBlock,
                    PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllNonBlockMask));

            Assert.IsTrue(
                IsEnabled(
                    CulledGameObjectCategory.DungeonBlock,
                    Mask(CulledGameObjectCategory.DungeonBlock)));

            CulledGameObjectCategory[] nonBlockCategories =
            {
                CulledGameObjectCategory.Billboard,
                CulledGameObjectCategory.FoeSpawner,
                CulledGameObjectCategory.Enemy,
                CulledGameObjectCategory.ActionDoor,
                CulledGameObjectCategory.StaticNPC,
                CulledGameObjectCategory.Loot,
            };

            for (int i = 0; i < nonBlockCategories.Length; i++)
            {
                Assert.IsTrue(
                    IsEnabled(
                        nonBlockCategories[i],
                        PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllNonBlockMask),
                    nonBlockCategories[i].ToString());
            }

            Assert.IsFalse(IsEnabled(
                CulledGameObjectCategory.Unknown,
                PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllCategoryMask));

            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                    CulledGameObjectCategory.DungeonBlock,
                    true,
                    false));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                    CulledGameObjectCategory.DungeonBlock,
                    false,
                    true));

            string manager = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets/Android/Scripts/CulledGameObjectManager.cs"));
            string enemyAndBlockDispatch = ExtractBlock(manager, "case 2:", "case 4:");
            StringAssert.Contains("RestoreCulledDungeonBlocks()", enemyAndBlockDispatch);
            Assert.That(
                enemyAndBlockDispatch.IndexOf("ActiveGameObjectDatabase.GetActiveEnemyObjects(true)", System.StringComparison.Ordinal),
                Is.LessThan(enemyAndBlockDispatch.IndexOf("ActiveGameObjectDatabase.GetActiveRDBObjects(true)", System.StringComparison.Ordinal)));
            StringAssert.DoesNotContain("wholeRootDungeonBlockCulling", enemyAndBlockDispatch);
            StringAssert.Contains("ShouldCullLegacyObjectDistanceCategoryForActiveConfiguration", manager);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.DungeonBlock)", enemyAndBlockDispatch);
        }

        [Test]
        public void AttributionMasksCoverRequestedSetsAndLeaveUnknownUncullable()
        {
            int enemies = Mask(CulledGameObjectCategory.Enemy);
            int enemiesAndLoot = Mask(
                CulledGameObjectCategory.Enemy,
                CulledGameObjectCategory.Loot);
            int gameplayVisuals = Mask(
                CulledGameObjectCategory.Enemy,
                CulledGameObjectCategory.Loot,
                CulledGameObjectCategory.ActionDoor,
                CulledGameObjectCategory.StaticNPC);
            int fullNonBlock = Mask(
                CulledGameObjectCategory.Enemy,
                CulledGameObjectCategory.Loot,
                CulledGameObjectCategory.ActionDoor,
                CulledGameObjectCategory.StaticNPC,
                CulledGameObjectCategory.FoeSpawner,
                CulledGameObjectCategory.Billboard);

            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.Enemy, enemies));
            Assert.IsFalse(IsEnabled(CulledGameObjectCategory.Loot, enemies));
            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.Loot, enemiesAndLoot));
            Assert.IsFalse(IsEnabled(CulledGameObjectCategory.ActionDoor, enemiesAndLoot));
            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.StaticNPC, gameplayVisuals));
            Assert.IsFalse(IsEnabled(CulledGameObjectCategory.Billboard, gameplayVisuals));
            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.Billboard, fullNonBlock));
            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.FoeSpawner, fullNonBlock));
            Assert.IsTrue(IsEnabled(CulledGameObjectCategory.ActionDoor, fullNonBlock));
            Assert.IsFalse(IsEnabled(CulledGameObjectCategory.DungeonBlock, fullNonBlock));
            Assert.IsFalse(IsEnabled(CulledGameObjectCategory.Unknown, 0));
        }

        [Test]
        public void NonBlockPolicyKeepsOutdoorBillboardsAndRdbArrayOwnershipSeparate()
        {
            string manager = File.ReadAllText(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets/Android/Scripts/CulledGameObjectManager.cs"));
            int billboardCase = manager.IndexOf("case 0:", System.StringComparison.Ordinal);
            int enemyCase = manager.IndexOf("case 2:", System.StringComparison.Ordinal);
            int doorCase = manager.IndexOf("case 4:", System.StringComparison.Ordinal);
            Assert.That(billboardCase, Is.GreaterThanOrEqualTo(0));
            Assert.That(enemyCase, Is.GreaterThan(billboardCase));
            Assert.That(doorCase, Is.GreaterThan(enemyCase));
            string billboardDispatch = manager.Substring(billboardCase, enemyCase - billboardCase);
            StringAssert.Contains("if (!GameManager.Instance.IsPlayerInside &&", billboardDispatch);
            StringAssert.Contains("ActiveGameObjectDatabase.GetActiveBillboardObjects(true)", billboardDispatch);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.Billboard)", billboardDispatch);
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                    CulledGameObjectCategory.Billboard,
                    true,
                    true));

            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.FoeSpawner)", billboardDispatch);
            string enemyAndBlockDispatch = manager.Substring(enemyCase, doorCase - enemyCase);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.Enemy)", enemyAndBlockDispatch);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.DungeonBlock)", enemyAndBlockDispatch);
            string doorAndStaticDispatch = manager.Substring(doorCase);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.ActionDoor)", doorAndStaticDispatch);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.StaticNPC)", doorAndStaticDispatch);
            StringAssert.Contains("IsQualificationCategoryEnabled(CulledGameObjectCategory.Loot)", doorAndStaticDispatch);

            int enemyDispatch = enemyAndBlockDispatch.IndexOf(
                "ActiveGameObjectDatabase.GetActiveEnemyObjects(true)",
                System.StringComparison.Ordinal);
            int blockDispatch = enemyAndBlockDispatch.IndexOf(
                "ActiveGameObjectDatabase.GetActiveRDBObjects(true)",
                System.StringComparison.Ordinal);
            Assert.That(enemyDispatch, Is.GreaterThanOrEqualTo(0));
            Assert.That(blockDispatch, Is.GreaterThan(enemyDispatch));

            int genericStart = manager.IndexOf(
                "private void CullAndUncullDistantObjects(",
                System.StringComparison.Ordinal);
            Assert.That(genericStart, Is.GreaterThanOrEqualTo(0));
            int dungeonStart = manager.IndexOf(
                "private void CullAndUncullDistantDungeonBlocks(",
                genericStart,
                System.StringComparison.Ordinal);
            Assert.That(dungeonStart, Is.GreaterThan(genericStart));
            string nonBlockCulling = manager.Substring(genericStart, dungeonStart - genericStart);
            StringAssert.DoesNotContain("Renderer", nonBlockCulling);
            StringAssert.DoesNotContain("SetActive(", nonBlockCulling);
            string blockCull = ExtractBlock(
                manager,
                "private bool CullDungeonBlock(GameObject dungeonBlock)",
                "private bool UnCullDungeonBlock(GameObject dungeonBlock)");
            StringAssert.Contains("SetDungeonBlockCulled(culledObject.gameObject)", blockCull);
            StringAssert.DoesNotContain("SetActive(", blockCull);
            StringAssert.DoesNotContain("AreRdbArrayOwnersSafeForDeactivation", manager);
            StringAssert.DoesNotContain("PortableRuntimeV2RdbCombinedModelsArrayOwner", nonBlockCulling);
        }

        [Test]
        public void DeviceTestReleaseDefaultsDungeonBlockCullingOnAndProvidesIsolatedRuntimeAbSwitch()
        {
            CollectionAssert.AreEqual(
                new[] { PortableRuntimeV2AtomicAndroidBuild.DungeonBlockCullingDiagnosticCompileDefine },
                PortableRuntimeV2AtomicAndroidBuild.GetDungeonBlockCullingDiagnosticExtraScriptingDefines());
            StringAssert.Contains(
                "DungeonBlockCulling_AB_Diagnostic_Release_ARM64",
                PortableRuntimeV2AtomicAndroidBuild.DungeonBlockCullingDiagnosticReleaseOutputRelativePath);
            StringAssert.EndsWith(
                ".apk",
                PortableRuntimeV2AtomicAndroidBuild.DungeonBlockCullingDiagnosticReleaseOutputRelativePath);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string profile = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2PortableHandheldProfile.cs"))
                .Replace("\r\n", "\n");
            StringAssert.Contains(
                "#if PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC\n        // This diagnostic payload starts with the mature Enemy culler and\n        // selective DungeonBlock culling. A remains available through the\n        // guarded in-game diagnostic command.\n        private static bool legacyObjectDistanceCullingQualificationOverride = true;\n        private static bool legacyObjectDistanceCullingQualificationOverrideSpecified = true;\n        private static int legacyObjectDistanceCullingQualificationCategoryMask =\n            (1 << (int)CulledGameObjectCategory.Enemy) |\n            (1 << (int)CulledGameObjectCategory.DungeonBlock);",
                profile);
            StringAssert.Contains(
                "#elif PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC\n            // This release-equivalent diagnostic intentionally starts in its\n            // isolated Enemy + DungeonBlock A/B mode.",
                profile);

            string command = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Game/Addons/UnityConsole/Console/Scripts/DefaultCommands.cs"));
            StringAssert.Contains("#if PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC", command);
            StringAssert.Contains("dungeonblocks <on|off|status>", command);
            StringAssert.Contains("TrySetLegacyObjectDistanceCullingQualificationOverride(false)", command);
            StringAssert.Contains("TrySetLegacyObjectDistanceCullingQualificationCategoryMask(enemyAndDungeonBlockMask)", command);

            string manager = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Android/Scripts/CulledGameObjectManager.cs"));
            StringAssert.Contains("PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC", manager);
            StringAssert.Contains("public DiagnosticSnapshot GetDiagnosticSnapshot()", manager);

            string helper = File.ReadAllText(Path.Combine(
                projectRoot,
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs"))
                .Replace("\r\n", "\n");
            StringAssert.Contains("[MenuItem(DungeonBlockCullingDiagnosticReleaseMenuPath)]", helper);
            StringAssert.Contains(
                "DungeonBlockCullingDiagnosticReleaseOutputRelativePath,\n                DungeonBlockCullingDiagnosticExtraScriptingDefines,\n                \"RK3326 DungeonBlock culling A-B diagnostic release-equivalent (default ON)\",\n                (string[])RK3326ProductionShaderAssetPaths.Clone()",
                helper);
        }

        private static int Mask(params CulledGameObjectCategory[] categories)
        {
            int mask = 0;
            for (int i = 0; i < categories.Length; i++)
                mask |= 1 << (int)categories[i];
            return mask;
        }

        private static bool IsEnabled(CulledGameObjectCategory category, int mask)
        {
            return PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                category,
                true,
                true,
                mask);
        }

        private static string ExtractBlock(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing source marker: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, System.StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing source end marker: " + endMarker);
            return source.Substring(start, end - start);
        }
    }

    public sealed class PortableRuntimeV2GameObjectCacheContractMarker : MonoBehaviour
    {
    }
}
