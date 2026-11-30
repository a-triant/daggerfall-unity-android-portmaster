#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public class PortableRuntimeV2CleanPerformanceReleaseContractTests
    {
        [Test]
        public void CleanReleaseBuildUsesNoExtraDiagnosticDefines()
        {
            string[] extraDefines = PortableRuntimeV2AtomicAndroidBuild.GetCleanExtraScriptingDefines();

            Assert.IsNotNull(extraDefines);
            Assert.AreEqual(0, extraDefines.Length);
            StringAssert.Contains("Clean Performance Release", PortableRuntimeV2AtomicAndroidBuild.CleanMenuPath);
            Assert.IsTrue(
                PortableRuntimeV2AtomicAndroidBuild.CleanOutputRelativePath.EndsWith(
                    ".apk",
                    StringComparison.OrdinalIgnoreCase));
        }

        [Test]
        public void AndroidProductionCompilesDeviceCacheReadersWithoutInstallingTheCooker()
        {
            string playerSettings = ReadProjectFile("ProjectSettings/ProjectSettings.asset");
            StringAssert.Contains(
                "Android: UNITY_POST_PROCESSING_STACK_V2;PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES",
                playerSettings);
            StringAssert.Contains(
                "private const string BaseDefine =\n" +
                "            \"UNITY_POST_PROCESSING_STACK_V2;PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES\";",
                ReadProjectFile("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2AtomicAndroidBuild.cs")
                    .Replace("\r\n", "\n"));

            string cookerSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs")
                .Replace("\r\n", "\n");
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES",
                cookerSource.TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));
            StringAssert.Contains(
                "#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC\n" +
                "        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]\n" +
                "#endif\n" +
                "        private static void Install()",
                cookerSource,
                "The ordinary Android define exposes cache readers and on-demand preparation but must not auto-install the cooker.");
            StringAssert.Contains(
                "            if (owner == null)\n" +
                "                Install();\n" +
                "            if (owner == null)",
                cookerSource,
                "Explicit user preparation may create the cooker owner on demand.");

            string arrayTarget = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsAtlasTarget.cs");
            string farTarget = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs");
            StringAssert.Contains("PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES", arrayTarget);
            StringAssert.Contains("TryGetDeviceCacheArrayCatalog", arrayTarget);
            int farCacheCall = farTarget.IndexOf("TryCreateDeviceCacheFarCandidate(", StringComparison.Ordinal);
            Assert.That(farCacheCall, Is.GreaterThanOrEqualTo(0));
            int farCacheGuardStart = farTarget.LastIndexOf("#if", farCacheCall, StringComparison.Ordinal);
            int farCacheGuardEnd = farTarget.IndexOf('\n', farCacheGuardStart);
            Assert.That(farCacheGuardStart, Is.GreaterThanOrEqualTo(0));
            if (farCacheGuardEnd < 0)
                farCacheGuardEnd = farTarget.Length;
            Assert.AreEqual(
                "#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC || PORTABLE_RUNTIME_V2_DEVICE_GENERATED_RESOURCES",
                farTarget.Substring(farCacheGuardStart, farCacheGuardEnd - farCacheGuardStart).Trim(),
                "The FAR cache-backed production path must compile under the ordinary Android cache-reader define.");
        }

        [Test]
        public void AndroidRuntimeFarOwnershipDoesNotLoadThePcCookedPartialCatalog()
        {
            string source = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs")
                .Replace("\r\n", "\n");
            int methodStart = source.IndexOf(
                "private bool TryCaptureEligibleStockOrPartial(", StringComparison.Ordinal);
            int methodEnd = source.IndexOf(
                "private bool TryResolvePartialFarLodEntry(", methodStart, StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(methodEnd, Is.GreaterThan(methodStart));
            string method = source.Substring(methodStart, methodEnd - methodStart);

            const string diagnosticGuard =
                "#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS";
            int guardStart = method.IndexOf(diagnosticGuard, StringComparison.Ordinal);
            int elseIndex = method.IndexOf("#else", guardStart, StringComparison.Ordinal);
            int endIfIndex = method.IndexOf("#endif", elseIndex, StringComparison.Ordinal);
            Assert.That(guardStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(elseIndex, Is.GreaterThan(guardStart));
            Assert.That(endIfIndex, Is.GreaterThan(elseIndex));
            StringAssert.Contains(
                "return TryResolvePartialFarLodEntry(report, out partialEntry);",
                method.Substring(guardStart, elseIndex - guardStart));
            StringAssert.Contains("return false;", method.Substring(elseIndex, endIfIndex - elseIndex));
            Assert.That(
                method.IndexOf("TryResolvePartialFarLodEntry(", elseIndex, StringComparison.Ordinal),
                Is.EqualTo(-1),
                "The normal Android device-cache path must fail closed without resolving the PC partial catalog.");
        }

        [Test]
        public void FarRmbInventoryAcceptsSafeArena2NamesAndEnumeratesOnlyBsaRmbRecords()
        {
            MethodInfo normalize = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "TryNormalizeFarPocBlock",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(normalize);

            string[] acceptedNames = { "WALLAA08.RMB", "tvrnal06", "CUSTAA04.RMB" };
            string[] expectedNames = { "WALLAA08", "TVRNAL06", "CUSTAA04" };
            for (int i = 0; i < acceptedNames.Length; i++)
            {
                object[] arguments = { acceptedNames[i], null };
                Assert.IsTrue((bool)normalize.Invoke(null, arguments), acceptedNames[i]);
                Assert.AreEqual(expectedNames[i], arguments[1]);
            }

            string[] rejectedNames =
            {
                "../WALLAA08.RMB", "WALLAA08.RDB", "WALLAA1", "WALL_A08", "WALLAA08.RMB.bak",
            };
            for (int i = 0; i < rejectedNames.Length; i++)
            {
                object[] arguments = { rejectedNames[i], null };
                Assert.IsFalse((bool)normalize.Invoke(null, arguments), rejectedNames[i]);
                Assert.IsNull(arguments[1]);
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"));
            StringAssert.Contains("blockFile.GetBlockType(i) != DFBlock.BlockTypes.Rmb", source);
            StringAssert.Contains("MaximumFarRmbInventoryRecords", source);
            StringAssert.Contains("BlockFileReader", source);
        }

        [Test]
        public void FarInventorySkipsOnlyRmbsWithoutRendererComponents()
        {
            MethodInfo hasRenderer = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "HasAnyRendererInHierarchy",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(hasRenderer);

            GameObject root = new GameObject("FAR no-renderer classification contract");
            try
            {
                root.SetActive(false);
                Assert.IsFalse((bool)hasRenderer.Invoke(null, new object[] { root }));

                GameObject child = new GameObject("inactive renderer");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshRenderer>();
                child.SetActive(false);
                Assert.IsTrue((bool)hasRenderer.Invoke(null, new object[] { root }),
                    "Inactive renderers must keep a source in the fail-closed path.");

                string source = ReadProjectFile(
                    "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs");
                StringAssert.Contains("if (!HasAnyRendererInHierarchy(temporaryBlock))", source);
                StringAssert.Contains("outcome = \"not-applicable-no-renderers\";", source);
                StringAssert.Contains(
                    "standalone renderer ownership is not covered",
                    source,
                    "A block with any renderer but no CombinedModels source must remain rejected.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FarPreparationRetainsEveryObservedRmbConditionAndOneFallbackForUnobservedNames()
        {
            Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            Type sampleType = cookerType.GetNestedType("FarPrepareClimateSample", BindingFlags.NonPublic);
            Assert.IsNotNull(sampleType);
            const BindingFlags memberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo climateField = sampleType.GetField("Climate", memberFlags);
            FieldInfo seasonField = sampleType.GetField("Season", memberFlags);
            FieldInfo windowField = sampleType.GetField("WindowStyle", memberFlags);
            FieldInfo countField = sampleType.GetField("TargetCount", memberFlags);
            Assert.IsNotNull(climateField);
            Assert.IsNotNull(seasonField);
            Assert.IsNotNull(windowField);
            Assert.IsNotNull(countField);

            Array climates = Enum.GetValues(climateField.FieldType);
            Array seasons = Enum.GetValues(seasonField.FieldType);
            Array windows = Enum.GetValues(windowField.FieldType);
            Assert.That(climates.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(seasons.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(windows.Length, Is.GreaterThanOrEqualTo(2));

            Type sampleListType = typeof(List<>).MakeGenericType(sampleType);
            Type conditionsType = typeof(Dictionary<,>).MakeGenericType(typeof(string), sampleListType);
            IDictionary liveConditions = (IDictionary)Activator.CreateInstance(conditionsType);
            IList armralConditions = (IList)Activator.CreateInstance(sampleListType);
            armralConditions.Add(CreateFarClimateSample(
                sampleType, climateField, seasonField, windowField, countField,
                climates.GetValue(0), seasons.GetValue(0), windows.GetValue(0), 3));
            armralConditions.Add(CreateFarClimateSample(
                sampleType, climateField, seasonField, windowField, countField,
                climates.GetValue(1), seasons.GetValue(0), windows.GetValue(1), 1));
            liveConditions.Add("ARMRAL00", armralConditions);

            IList wallConditions = (IList)Activator.CreateInstance(sampleListType);
            wallConditions.Add(CreateFarClimateSample(
                sampleType, climateField, seasonField, windowField, countField,
                climates.GetValue(1), seasons.GetValue(1), windows.GetValue(0), 1));
            liveConditions.Add("WALLAA00", wallConditions);

            MethodInfo buildWorkItems = cookerType.GetMethod(
                "TryBuildFarPrepareWorkItems", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(buildWorkItems);
            string[] blockNames = { "ARMRAL00", "WALLAA00", "CUSTAA00", "armral00" };
            object[] arguments =
            {
                blockNames,
                liveConditions,
                climates.GetValue(0), seasons.GetValue(0), windows.GetValue(0),
                null,
                null, null,
            };
            Assert.IsTrue((bool)buildWorkItems.Invoke(null, arguments), arguments[7] as string);

            IList workItems = arguments[6] as IList;
            Assert.IsNotNull(workItems);
            Assert.AreEqual(4, workItems.Count, "The duplicate block is ignored while each distinct observed condition is retained.");
            Type workItemType = workItems[0].GetType();
            FieldInfo blockNameField = workItemType.GetField("BlockName", memberFlags);
            FieldInfo conditionField = workItemType.GetField("Condition", memberFlags);
            FieldInfo conditionSourceField = workItemType.GetField("ConditionSource", memberFlags);
            Assert.AreEqual("ARMRAL00", blockNameField.GetValue(workItems[0]));
            Assert.AreEqual(climates.GetValue(0), climateField.GetValue(conditionField.GetValue(workItems[0])));
            Assert.AreEqual("ARMRAL00", blockNameField.GetValue(workItems[1]));
            Assert.AreEqual(climates.GetValue(1), climateField.GetValue(conditionField.GetValue(workItems[1])));
            Assert.AreEqual("WALLAA00", blockNameField.GetValue(workItems[2]));
            Assert.AreEqual("CUSTAA00", blockNameField.GetValue(workItems[3]));
            Assert.AreEqual("inventory-fallback", conditionSourceField.GetValue(workItems[3]));
            Assert.AreEqual(climates.GetValue(0), climateField.GetValue(conditionField.GetValue(workItems[3])));

            object explicitCondition = CreateFarClimateSample(
                sampleType, climateField, seasonField, windowField, countField,
                climates.GetValue(1), seasons.GetValue(1), windows.GetValue(1), 0);
            arguments = new object[]
            {
                blockNames,
                liveConditions,
                climates.GetValue(0), seasons.GetValue(0), windows.GetValue(0),
                explicitCondition,
                null, null,
            };
            Assert.IsTrue((bool)buildWorkItems.Invoke(null, arguments), arguments[7] as string);

            IList explicitWorkItems = arguments[6] as IList;
            Assert.IsNotNull(explicitWorkItems);
            Assert.AreEqual(3, explicitWorkItems.Count,
                "Explicit condition preparation deduplicates the inventory and emits one work item per RMB, even when live assignments exist.");
            for (int i = 0; i < explicitWorkItems.Count; i++)
            {
                object workItem = explicitWorkItems[i];
                object condition = conditionField.GetValue(workItem);
                Assert.AreEqual("explicit-condition", conditionSourceField.GetValue(workItem));
                Assert.AreEqual(climates.GetValue(1), climateField.GetValue(condition));
                Assert.AreEqual(seasons.GetValue(1), seasonField.GetValue(condition));
                Assert.AreEqual(windows.GetValue(1), windowField.GetValue(condition));
            }
        }

        [Test]
        public void ExplicitFarConditionSupportsVerifyButRejectsReloadAndDoesNotStartOutsidePlayMode()
        {
            string error;
            bool started = PortableRuntimeV2RuntimeCookerPoc.TryStartFarConditionJob(
                PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify,
                DaggerfallWorkshop.ClimateBases.Desert,
                DaggerfallWorkshop.ClimateSeason.Summer,
                DaggerfallWorkshop.WindowStyle.Day,
                out error);

            Assert.IsFalse(started);
            StringAssert.Contains("Runtime cooker jobs can only run in Play Mode or a Player", error);

            started = PortableRuntimeV2RuntimeCookerPoc.TryStartFarConditionJob(
                PortableRuntimeV2RuntimeCookerPoc.JobOperation.Reload,
                DaggerfallWorkshop.ClimateBases.Desert,
                DaggerfallWorkshop.ClimateSeason.Summer,
                DaggerfallWorkshop.WindowStyle.Day,
                out error);

            Assert.IsFalse(started);
            StringAssert.Contains("Prepare and Verify only", error);
        }

        [Test]
        public void FarConditionRangesUseStableSortedChunksAndEnforceBatchBounds()
        {
            Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            MethodInfo selectRange = cookerType.GetMethod(
                "TrySelectFarConditionRange", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(selectRange);

            object[] arguments =
            {
                new[] { "ZLNDFLAT", "ARMRAL00", "CUSTAA05", "BOOKAL02" },
                1,
                2,
                null,
                null,
            };
            Assert.IsTrue((bool)selectRange.Invoke(null, arguments), arguments[4] as string);
            CollectionAssert.AreEqual(
                new[] { "BOOKAL02", "CUSTAA05" },
                arguments[3] as string[],
                "Range indexes are stable against live-target priority and use case-insensitive sorted RMB identities.");

            arguments = new object[] { new[] { "ARMRAL00", "BOOKAL02" }, 1, 16, null, null };
            Assert.IsTrue((bool)selectRange.Invoke(null, arguments), arguments[4] as string);
            CollectionAssert.AreEqual(new[] { "BOOKAL02" }, arguments[3] as string[],
                "The last batch may be shorter than the requested maximum.");

            arguments = new object[] { new[] { "ARMRAL00" }, 1, 1, null, null };
            Assert.IsFalse((bool)selectRange.Invoke(null, arguments));
            StringAssert.Contains("outside the normalized inventory", arguments[4] as string);

            arguments = new object[] { new[] { "ARMRAL00" }, 0, 17, null, null };
            Assert.IsFalse((bool)selectRange.Invoke(null, arguments));
            StringAssert.Contains("batch size must be between 1 and 16", arguments[4] as string);

            string error;
            bool started = PortableRuntimeV2RuntimeCookerPoc.TryStartFarConditionRangeJob(
                PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify,
                DaggerfallWorkshop.ClimateBases.Desert,
                DaggerfallWorkshop.ClimateSeason.Summer,
                DaggerfallWorkshop.WindowStyle.Day,
                -1,
                1,
                out error);
            Assert.IsFalse(started);
            StringAssert.Contains("start index must be zero or greater", error);

            started = PortableRuntimeV2RuntimeCookerPoc.TryStartFarConditionRangeJob(
                PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify,
                DaggerfallWorkshop.ClimateBases.Desert,
                DaggerfallWorkshop.ClimateSeason.Summer,
                DaggerfallWorkshop.WindowStyle.Day,
                0,
                16,
                out error);
            Assert.IsFalse(started);
            StringAssert.Contains("Runtime cooker jobs can only run in Play Mode or a Player", error);
        }

        [Test]
        public void FarPrepareAllPlanCoversEveryDefinedClimateSeasonAndWindowCombination()
        {
            Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            MethodInfo buildPlan = cookerType.GetMethod(
                "BuildFarPrepareAllConditionPlan", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(buildPlan);

            object[] arguments = { null };
            IList plan = buildPlan.Invoke(null, arguments) as IList;
            Assert.IsNotNull(plan, arguments[0] as string);

            Array climates = Enum.GetValues(typeof(DaggerfallWorkshop.ClimateBases));
            Array seasons = Enum.GetValues(typeof(DaggerfallWorkshop.ClimateSeason));
            Array windows = Enum.GetValues(typeof(DaggerfallWorkshop.WindowStyle));
            Assert.AreEqual(climates.Length * seasons.Length * windows.Length, plan.Count,
                "The automatic plan must include every game-defined condition without duplicate tuples.");

            Type sampleType = plan[0].GetType();
            FieldInfo climateField = sampleType.GetField("Climate");
            FieldInfo seasonField = sampleType.GetField("Season");
            FieldInfo windowField = sampleType.GetField("WindowStyle");
            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Count; i++)
            {
                object sample = plan[i];
                string key = climateField.GetValue(sample) + "/" + seasonField.GetValue(sample) + "/" +
                    windowField.GetValue(sample);
                Assert.IsTrue(unique.Add(key), "Duplicate condition plan item: " + key);
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"))
                .Replace("\r\n", "\n");
            string managerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2OptimizationManager.cs"));
            StringAssert.Contains("Prepare All FAR / Resume", managerSource);
            StringAssert.Contains("TryStartFarPrepareAll", managerSource);
            StringAssert.Contains("long total = (long)blockNames.Length * conditions.Count;", cookerSource);
            Assert.IsTrue(cookerSource.Contains("Completed = owner.farPrepareAllTracked"),
                "The job status must use the aggregate Prepare All FAR completion count.");
            Assert.IsTrue(cookerSource.Contains("Total = owner.farPrepareAllTracked ? owner.farPrepareAllTotal"),
                "The job status must use the full climate-condition work total.");

            int meshHashStart = cookerSource.IndexOf("private static ulong ComputeMeshHash(", StringComparison.Ordinal);
            int meshHashEnd = cookerSource.IndexOf("private static ulong HashParts(", meshHashStart, StringComparison.Ordinal);
            Assert.That(meshHashEnd, Is.GreaterThan(meshHashStart));
            StringAssert.Contains("HashByte(ref hash, colors[i].r)", cookerSource.Substring(meshHashStart, meshHashEnd - meshHashStart));
            Assert.IsTrue(
                cookerSource.Contains("string cacheKey = MakeSafeBlockKey(blockName) + \"_\" + inputMeshHash.ToString"),
                "Identical generated mesh and vertex-color variants share the strict FAR cache lookup.");
        }

        [Test]
        public void PersistentCacheWriteBudgetHelperRemainsAvailableToPlayerBuilds()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"))
                .Replace("\r\n", "\n");
            int editorContractStart = cookerSource.IndexOf(
                "#if UNITY_EDITOR\n            public static bool RunChecksumAndResumeContract",
                StringComparison.Ordinal);
            int editorContractEnd = editorContractStart >= 0
                ? cookerSource.IndexOf("#endif", editorContractStart, StringComparison.Ordinal)
                : -1;
            int runtimeHelper = cookerSource.IndexOf(
                "private static long GetBinaryWriterStringSize(", StringComparison.Ordinal);

            Assert.That(editorContractStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(editorContractEnd, Is.GreaterThan(editorContractStart));
            Assert.That(runtimeHelper, Is.GreaterThan(editorContractEnd),
                "Persistent cache writing uses this helper in Player builds, so it must remain outside the Editor-only contract block.");
            StringAssert.Contains("GetBinaryWriterStringSize(job)", cookerSource);
            StringAssert.Contains("GetBinaryWriterStringSize(key)", cookerSource);
        }

        [Test]
        public void FarPrepareAllCheckpointResumesAtItsSavedCursorAndLeavesValidatedRecordsIntact()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string testParent = Path.GetFullPath(Path.Combine(
                projectRoot, "Library", "PortableRuntimeV2FarPrepareAllContracts"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string temporaryRoot = Path.GetFullPath(Path.Combine(testParent, Guid.NewGuid().ToString("N")));
            StringAssert.StartsWith(testParent + Path.DirectorySeparatorChar, temporaryRoot);
            Directory.CreateDirectory(testParent);

            Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            Type cacheType = cookerType.GetNestedType("PocCache", BindingFlags.NonPublic);
            Type checkpointType = cookerType.GetNestedType("FarPrepareAllCheckpointState", BindingFlags.NonPublic);
            Assert.IsNotNull(cacheType);
            Assert.IsNotNull(checkpointType);

            MethodInfo exchangeRoot = cacheType.GetMethod(
                "ExchangeEditorRootForContractTesting", BindingFlags.Static | BindingFlags.Public);
            MethodInfo exchangeFreeSpace = cacheType.GetMethod(
                "ExchangeEditorAvailableBytesForContractTesting", BindingFlags.Static | BindingFlags.Public);
            MethodInfo writeRecord = cacheType.GetMethod("TryWrite", BindingFlags.Static | BindingFlags.Public);
            MethodInfo readRecord = cacheType.GetMethod("TryRead", BindingFlags.Static | BindingFlags.Public);
            MethodInfo writeCheckpoint = cacheType.GetMethod(
                "TryWriteFarPrepareAllCheckpoint", BindingFlags.Static | BindingFlags.Public);
            MethodInfo readCheckpoint = cacheType.GetMethod(
                "TryReadFarPrepareAllCheckpoint", BindingFlags.Static | BindingFlags.Public);
            MethodInfo buildPlan = cookerType.GetMethod(
                "BuildFarPrepareAllConditionPlan", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo planHashMethod = cookerType.GetMethod(
                "ComputeFarPrepareAllPlanHash", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo inventoryHashMethod = cookerType.GetMethod(
                "ComputeFarPrepareAllInventoryHash", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo validateCheckpoint = cookerType.GetMethod(
                "ValidateFarPrepareAllCheckpoint", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(exchangeRoot);
            Assert.IsNotNull(exchangeFreeSpace);
            Assert.IsNotNull(writeRecord);
            Assert.IsNotNull(readRecord);
            Assert.IsNotNull(writeCheckpoint);
            Assert.IsNotNull(readCheckpoint);
            Assert.IsNotNull(buildPlan);
            Assert.IsNotNull(planHashMethod);
            Assert.IsNotNull(inventoryHashMethod);
            Assert.IsNotNull(validateCheckpoint);

            string previousRoot = exchangeRoot.Invoke(null, new object[] { temporaryRoot }) as string;
            Func<string, long> previousFreeSpace = exchangeFreeSpace.Invoke(
                null, new object[] { new Func<string, long>(_ => long.MaxValue / 2) }) as Func<string, long>;
            try
            {
                string recordError;
                byte[] recordPayload = { 4, 9, 16, 25, 36 };
                object[] writeRecordArgs = { "far", "retain_verified", 0x11223344UL, recordPayload, null };
                Assert.IsTrue((bool)writeRecord.Invoke(null, writeRecordArgs), writeRecordArgs[4] as string);

                object[] planArgs = { null };
                IList plan = buildPlan.Invoke(null, planArgs) as IList;
                Assert.IsNotNull(plan, planArgs[0] as string);
                string[] names = { "ARMRAL00", "BOOKAL02", "CUSTAA05" };
                string planHash = planHashMethod.Invoke(null, new object[] { plan }) as string;
                string inventoryHash = inventoryHashMethod.Invoke(null, new object[] { names }) as string;

                object checkpoint = Activator.CreateInstance(checkpointType, true);
                checkpointType.GetField("PlanHash").SetValue(checkpoint, planHash);
                checkpointType.GetField("InventoryHash").SetValue(checkpoint, inventoryHash);
                checkpointType.GetField("InventoryCount").SetValue(checkpoint, 3);
                checkpointType.GetField("BatchSize").SetValue(checkpoint, 16);
                checkpointType.GetField("ConditionIndex").SetValue(checkpoint, 1);
                checkpointType.GetField("BatchStart").SetValue(checkpoint, 0);
                checkpointType.GetField("BatchOffset").SetValue(checkpoint, 2);
                checkpointType.GetField("Completed").SetValue(checkpoint, 5);
                checkpointType.GetField("Succeeded").SetValue(checkpoint, 4);
                checkpointType.GetField("Skipped").SetValue(checkpoint, 1);
                checkpointType.GetField("Failed").SetValue(checkpoint, 0);
                checkpointType.GetField("State").SetValue(checkpoint, "cancelled");

                object[] writeCheckpointArgs = { checkpoint, null };
                Assert.IsTrue((bool)writeCheckpoint.Invoke(null, writeCheckpointArgs), writeCheckpointArgs[1] as string);
                object[] readCheckpointArgs = { null, false, null };
                Assert.IsTrue((bool)readCheckpoint.Invoke(null, readCheckpointArgs), readCheckpointArgs[2] as string);
                Assert.IsTrue((bool)readCheckpointArgs[1]);
                object resumed = readCheckpointArgs[0];
                Assert.AreEqual(1, checkpointType.GetField("ConditionIndex").GetValue(resumed));
                Assert.AreEqual(2, checkpointType.GetField("BatchOffset").GetValue(resumed));
                Assert.AreEqual(5, checkpointType.GetField("Completed").GetValue(resumed));

                object[] validateArgs =
                {
                    resumed, planHash, inventoryHash, 3, plan.Count, null,
                };
                Assert.IsTrue((bool)validateCheckpoint.Invoke(null, validateArgs), validateArgs[5] as string);
                validateArgs[2] = "0000000000000000";
                Assert.IsFalse((bool)validateCheckpoint.Invoke(null, validateArgs));
                StringAssert.Contains("preserved unchanged", validateArgs[5] as string);

                object[] readRecordArgs = { "far", "retain_verified", 0x11223344UL, null, false, null };
                Assert.IsTrue((bool)readRecord.Invoke(null, readRecordArgs), readRecordArgs[5] as string);
                Assert.IsTrue((bool)readRecordArgs[4]);
                CollectionAssert.AreEqual(recordPayload, readRecordArgs[3] as byte[]);
            }
            finally
            {
                exchangeRoot.Invoke(null, new object[] { previousRoot });
                exchangeFreeSpace.Invoke(null, new object[] { previousFreeSpace });
                if (Directory.Exists(temporaryRoot))
                    Directory.Delete(temporaryRoot, true);
            }
        }

        private static object CreateFarClimateSample(
            Type sampleType,
            FieldInfo climateField,
            FieldInfo seasonField,
            FieldInfo windowField,
            FieldInfo countField,
            object climate,
            object season,
            object windowStyle,
            int targetCount)
        {
            object sample = Activator.CreateInstance(sampleType, true);
            climateField.SetValue(sample, climate);
            seasonField.SetValue(sample, season);
            windowField.SetValue(sample, windowStyle);
            countField.SetValue(sample, targetCount);
            return sample;
        }

        [Test]
        public void DeviceGeneratedArrayAndFarRecordsReconstructFromPersistedCacheFiles()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"));
            int arrayJobStart = cookerSource.IndexOf("private IEnumerator RunArrayJob(", StringComparison.Ordinal);
            int farJobStart = cookerSource.IndexOf("private IEnumerator RunFarJob(", arrayJobStart, StringComparison.Ordinal);
            Assert.That(arrayJobStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(farJobStart, Is.GreaterThan(arrayJobStart));
            string arrayJobSource = cookerSource.Substring(arrayJobStart, farJobStart - arrayJobStart);
            StringAssert.Contains("ArrayRuntimeMetadataCatalogPath", arrayJobSource,
                "Device Prepare/Verify must use the scalar-only runtime metadata resource.");
            StringAssert.Contains("ValidateDeviceRuntimeMetadataCatalog", arrayJobSource);
            StringAssert.DoesNotContain("ArrayCatalogPath", arrayJobSource);
            StringAssert.DoesNotContain("page.Material", arrayJobSource);
            StringAssert.Contains(
                "totalItems = catalog.Entries.Count + rdbTotalItems + actionTotalItems;",
                arrayJobSource);
            StringAssert.Contains("batchIndex < batches.Count", arrayJobSource);
            StringAssert.Contains("yield return RunRdbArrayJob(operation, metrics, rdbManifest, rdbBatches);", arrayJobSource);
            StringAssert.Contains(
                "yield return RunActionArrayJob(operation, metrics, actionCatalog, actionBatches);",
                arrayJobSource);
            StringAssert.Contains("MaximumRuntimeArrayBytes", cookerSource);

            string storageContractParent = Path.GetFullPath(Path.Combine(
                Path.GetTempPath(), "PortableRuntimeV2DeviceCacheContracts"));
            string storageContractRoot = Path.Combine(storageContractParent, Guid.NewGuid().ToString("N"));
            string detail = null;

            try
            {
                Assert.IsTrue(
                    PortableRuntimeV2RuntimeCookerPoc.RunLocalContractChecksAtConfiguredStorageRoot(
                        storageContractRoot, out detail),
                    detail);
                StringAssert.Contains("array-device-cache-file/readback/deserialize", detail);
                StringAssert.Contains("array-catalog-batch-coverage", detail);
                StringAssert.Contains("catalog coverage=", detail);
                StringAssert.Contains("off=rejected initial-miss=rejected prepare-refresh=cache-hit", detail);
                StringAssert.Contains("rdb-array-device-cache-page", detail);
                StringAssert.Contains("action-array-catalog-coverage families=", detail);
                StringAssert.Contains("action-array-device-cache-family", detail);
                StringAssert.Contains("off=rejected persisted-cache-hit=assembled missing-slice=rejected", detail);
                StringAssert.Contains("FAR-device-cache-file/readback/deserialize", detail);
                StringAssert.Contains("cache-resume-checksum/interrupted-write-recovery", detail);
                StringAssert.Contains("compressed/raw round-trip", detail);
                StringAssert.Contains("legacy schema 1 read/classification", detail);

                string productionCacheRoot = Path.Combine(
                    storageContractRoot, "PortableRuntimeV2", "DeviceCache", "RuntimeCookerPoc", "v2");
                Assert.IsTrue(Directory.Exists(productionCacheRoot),
                    "The cache must be rooted below the configured game-data path using the production directory layout.");
                StringAssert.Contains("configuredCacheRoot=" + productionCacheRoot, detail,
                    "The cache contract must report the actual configured-root path used by its file checks.");
                string legacyCacheRoot = Path.Combine(
                    storageContractRoot, "PortableRuntimeV2", "DeviceCache", "RuntimeCookerPoc", "v1");
                Assert.IsTrue(Directory.Exists(legacyCacheRoot),
                    "The compatibility contract must read a schema 1 record from the prior cache directory.");
                StringAssert.Contains("legacyCacheRoot=" + legacyCacheRoot, detail);
                StringAssert.Contains(
                    "string cacheRoot = PortableRuntimeV2DeviceOptimizationSettings.CacheRoot;",
                    cookerSource);
                StringAssert.Contains("return Path.Combine(cacheRoot, \"RuntimeCookerPoc\", CacheVersion);", cookerSource);
            }
            finally
            {
                string parentWithSeparator = storageContractParent.TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string resolvedStorageRoot = Path.GetFullPath(storageContractRoot);
                if (resolvedStorageRoot.StartsWith(parentWithSeparator, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(resolvedStorageRoot))
                    Directory.Delete(resolvedStorageRoot, true);
            }
        }

        [Test]
        public void PersistentCacheUsesVolumeHeadroomAndRetainsVerifiedRecordsOnRejection()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cookerSource = File.ReadAllText(Path.Combine(
                projectRoot, "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs"));
            StringAssert.DoesNotContain("MaximumCacheBytes", cookerSource,
                "Persistent dataset coverage must not be limited by the old POC-wide byte ceiling.");
            StringAssert.Contains("drive.AvailableFreeSpace", cookerSource);
            StringAssert.Contains("statFs.Call<long>(\"getAvailableBytes\")", cookerSource);
            StringAssert.Contains("MinimumPersistentStorageReserveBytes = 256L * 1024 * 1024", cookerSource);
            StringAssert.Contains("MaximumPersistentStorageReserveBytes = 1024L * 1024 * 1024", cookerSource);
            StringAssert.Contains("MaximumArrayWorkingSetBytes = 8L * 1024 * 1024", cookerSource);
            StringAssert.Contains("MaximumRuntimeArrayBytes = 16L * 1024 * 1024", cookerSource);
            StringAssert.Contains("MaximumRuntimeActionArrayFamilyBytes = 8L * 1024 * 1024", cookerSource);
            StringAssert.Contains("MaximumRecordBytes = 4 * 1024 * 1024", cookerSource);

            Type cacheType = typeof(PortableRuntimeV2RuntimeCookerPoc).GetNestedType(
                "PocCache", BindingFlags.NonPublic);
            Assert.IsNotNull(cacheType);
            MethodInfo exchangeRoot = cacheType.GetMethod(
                "ExchangeEditorRootForContractTesting", BindingFlags.Static | BindingFlags.Public);
            MethodInfo exchangeFreeSpace = cacheType.GetMethod(
                "ExchangeEditorAvailableBytesForContractTesting", BindingFlags.Static | BindingFlags.Public);
            MethodInfo hasHeadroom = cacheType.GetMethod(
                "HasDiskWriteHeadroom", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo tryWrite = cacheType.GetMethod("TryWrite", BindingFlags.Static | BindingFlags.Public);
            MethodInfo tryRead = cacheType.GetMethod("TryRead", BindingFlags.Static | BindingFlags.Public);
            Assert.IsNotNull(exchangeRoot);
            Assert.IsNotNull(exchangeFreeSpace);
            Assert.IsNotNull(hasHeadroom);
            Assert.IsNotNull(tryWrite);
            Assert.IsNotNull(tryRead);

            long mebibyte = 1024L * 1024;
            object[] minimumReserveBoundary =
                { 512L * mebibyte, 1L * 1024 * mebibyte, 256L * mebibyte, 0L };
            Assert.IsTrue((bool)hasHeadroom.Invoke(null, minimumReserveBoundary));
            Assert.AreEqual(256L * mebibyte, (long)minimumReserveBoundary[3]);
            object[] belowMinimumReserveBoundary =
                { 512L * mebibyte - 1, 1L * 1024 * mebibyte, 256L * mebibyte, 0L };
            Assert.IsFalse((bool)hasHeadroom.Invoke(null, belowMinimumReserveBoundary));

            object[] maximumReserveBoundary =
                { 2L * 1024 * mebibyte, 100L * 1024 * mebibyte, 1L * 1024 * mebibyte, 0L };
            Assert.IsTrue((bool)hasHeadroom.Invoke(null, maximumReserveBoundary));
            Assert.AreEqual(1L * 1024 * mebibyte, (long)maximumReserveBoundary[3]);
            object[] belowMaximumReserveBoundary =
                { 2L * 1024 * mebibyte - 1, 100L * 1024 * mebibyte, 1L * 1024 * mebibyte, 0L };
            Assert.IsFalse((bool)hasHeadroom.Invoke(null, belowMaximumReserveBoundary));

            string contractParent = Path.GetFullPath(Path.Combine(
                Path.GetTempPath(), "PortableRuntimeV2PersistentCacheHeadroomContracts"));
            string contractRoot = Path.GetFullPath(Path.Combine(contractParent, Guid.NewGuid().ToString("N")));
            string parentWithSeparator = contractParent.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            StringAssert.StartsWith(parentWithSeparator, contractRoot,
                "The isolated cache contract root must remain under its dedicated temporary parent.");
            Directory.CreateDirectory(contractParent);

            string previousRoot = exchangeRoot.Invoke(null, new object[] { contractRoot }) as string;
            Func<string, long> previousFreeSpace = exchangeFreeSpace.Invoke(
                null, new object[] { new Func<string, long>(_ => long.MaxValue) }) as Func<string, long>;
            byte[] verifiedPayload = { 7, 11, 19, 23, 31 };

            try
            {
                object[] writeVerified = { "far", "PERSISTENCE_A", 1UL, verifiedPayload, null };
                Assert.IsTrue((bool)tryWrite.Invoke(null, writeVerified), writeVerified[4] as string);

                exchangeFreeSpace.Invoke(null, new object[] { new Func<string, long>(_ => 0L) });
                object[] rejectedWrite = { "far", "PERSISTENCE_B", 2UL, new byte[] { 3, 5, 8 }, null };
                Assert.IsFalse((bool)tryWrite.Invoke(null, rejectedWrite));
                StringAssert.Contains("free-space reserve", rejectedWrite[4] as string);

                object[] readVerified = { "far", "PERSISTENCE_A", 1UL, null, false, null };
                Assert.IsTrue((bool)tryRead.Invoke(null, readVerified), readVerified[5] as string);
                Assert.IsTrue((bool)readVerified[4], "The previous cache record should remain a validated hit.");
                CollectionAssert.AreEqual(verifiedPayload, readVerified[3] as byte[]);
                Assert.AreEqual(1, Directory.GetFiles(contractRoot, "*.bin", SearchOption.TopDirectoryOnly).Length);
                Assert.AreEqual(0, Directory.GetFiles(contractRoot, "*.tmp", SearchOption.TopDirectoryOnly).Length);
            }
            finally
            {
                exchangeFreeSpace.Invoke(null, new object[] { previousFreeSpace });
                exchangeRoot.Invoke(null, new object[] { previousRoot });
                string resolvedRoot = Path.GetFullPath(contractRoot);
                if (resolvedRoot.StartsWith(parentWithSeparator, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(resolvedRoot))
                    Directory.Delete(resolvedRoot, true);
            }
        }

        [Test]
        public void TemporaryLocalTimingDefinesAreNotActiveInSource()
        {
            string[] sourcePaths =
            {
                "Assets/Scripts/Internal/DaggerfallLocation.cs",
                "Assets/Scripts/Terrain/StreamingWorld.cs",
                "Assets/Scripts/Game/Utility/EditDistance.cs",
            };

            Regex activeTemporaryDefine = new Regex(
                @"(?m)^[ \t]*#define[ \t]+(SHOW_LAYOUT_TIMES|DEBUG_SHOW_EDITDISTANCE_TIMES)[ \t]*$",
                RegexOptions.CultureInvariant);

            for (int i = 0; i < sourcePaths.Length; i++)
            {
                string source = ReadProjectFile(sourcePaths[i]);
                Assert.IsFalse(activeTemporaryDefine.IsMatch(source), sourcePaths[i]);
            }
        }

        [Test]
        public void DiagnosticRuntimeOwnersAreCompileGated()
        {
            StringAssert.StartsWith(
                "#if PORTABLE_RUNTIME_V2_SOURCE_TIMINGS || UNITY_EDITOR",
                ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2SourceTimings.cs")
                    .TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS",
                ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2FrameWorkDiagnostics.cs")
                    .TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));
            StringAssert.StartsWith(
                "#if PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS",
                ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilitySnapshotOnlyDiagnostics.cs")
                    .TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_ISOLATION",
                ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2SteadyStateIsolationController.cs")
                    .TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD",
                ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2TerrainTransitionDiagnostic.cs")
                    .TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));

            string lifecycleSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2LifecycleObserver.cs");
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD",
                lifecycleSource.TrimStart('\uFEFF', ' ', '\t', '\r', '\n'));

            string cullingSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.cs");
            StringAssert.Contains(
                "public static bool EnableQualification(out string error)",
                cullingSource,
                "The explicit Editor/development qualification control must remain available.");
            StringAssert.DoesNotContain("SetProfileEnabled", cullingSource);
            StringAssert.DoesNotContain("EnableFromProfile", cullingSource);

            string rkProfileSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RK3326Profile.cs");
            StringAssert.DoesNotContain(
                "PortableRuntimeV2ExteriorCombinedModelsDistanceCulling.",
                rkProfileSource,
                "The ordinary RK profile must not activate exterior distance hiding.");
        }

        [Test]
        public void SteadyStateIsolationRequiresAnExplicitBuildDefineOrEditorToggle()
        {
            string configSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2Config.cs")
                .Replace("\r\n", "\n");
            StringAssert.Contains(
                "#if PORTABLE_RUNTIME_V2_ISOLATION\n" +
                "        private static bool isolationInstrumentationEnabled = true;\n" +
                "#else\n" +
                "        private static bool isolationInstrumentationEnabled = false;",
                configSource);

            string toggleSource = ReadProjectFile(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2SteadyStateIsolationEditorToggle.cs");
            StringAssert.Contains("EditorPrefs.GetBool(EditorPrefsKey, false)", toggleSource);
            StringAssert.Contains("SetEditorDiagnosticsEnabled", toggleSource);

            string controllerSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2SteadyStateIsolationController.cs")
                .Replace("\r\n", "\n");
            StringAssert.Contains(
                "if (PortableRuntimeV2Config.IsolationInstrumentationEnabled)\n" +
                "                EnsureOwner();\n" +
                "            else\n" +
                "                RetireOwner();",
                controllerSource,
                "UNITY_EDITOR compiling the controller must not install its owner in ordinary Play Mode.");
        }

        [Test]
        public void UserFacingInputAndUiSourcesRemainPresent()
        {
            string inputSource = ReadProjectFile("Assets/Scripts/Game/InputManager.cs");
            StringAssert.Contains("public class InputManager", inputSource);
            StringAssert.Contains("GetKeyDown", inputSource);
            StringAssert.Contains("Input.GetAxis", inputSource);

            string uiSource = ReadProjectFile("Assets/Scripts/Game/DaggerfallUI.cs");
            StringAssert.Contains("public class DaggerfallUI", uiSource);
            StringAssert.Contains("public void OnKeyPress", uiSource);
        }

        [Test]
        public void LaterFarTargetSummaryDoesNotReplaceTheFullInventorySummary()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string summaryParent = Path.GetFullPath(Path.Combine(
                projectRoot, "Library", "PortableRuntimeV2DeviceCacheSummaryContracts"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string temporaryRoot = Path.GetFullPath(Path.Combine(
                summaryParent, Guid.NewGuid().ToString("N")));
            StringAssert.StartsWith(
                summaryParent + Path.DirectorySeparatorChar,
                temporaryRoot,
                "The test cleanup folder must stay under its dedicated Library parent.");
            Directory.CreateDirectory(summaryParent);

            Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            Type cacheType = cookerType.GetNestedType("PocCache", BindingFlags.NonPublic);
            Type metricsType = cookerType.GetNestedType("RunMetrics", BindingFlags.NonPublic);
            Assert.IsNotNull(cacheType);
            Assert.IsNotNull(metricsType);

            MethodInfo exchangeRoot = cacheType.GetMethod(
                "ExchangeEditorRootForContractTesting", BindingFlags.Static | BindingFlags.Public);
            MethodInfo writeSummary = cacheType.GetMethod(
                "WriteSummary", BindingFlags.Static | BindingFlags.Public);
            Assert.IsNotNull(exchangeRoot);
            Assert.IsNotNull(writeSummary);

            string previousRoot = exchangeRoot.Invoke(null, new object[] { temporaryRoot }) as string;
            try
            {
                object inventory = CreateSummaryMetrics(
                    metricsType,
                    "far",
                    "all indexed Arena2 RMB sources",
                    "partial-candidate-set-stock-fallback",
                    "inventory summary failure details preserved; source=RMB00001 reason=cache-rejected");
                FieldInfo outcomesField = metricsType.GetField(
                    "FarInventoryOutcomes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Assert.IsNotNull(outcomesField);
                IList outcomes = outcomesField.GetValue(inventory) as IList;
                Assert.IsNotNull(outcomes);
                for (int i = 0; i < 876; i++)
                    outcomes.Add("block=RMB" + i.ToString("D5") +
                        ";result=" + (i == 875 ? "rejected" : "passed") +
                        ";detail=bounded inventory item " + i.ToString("D5"));
                writeSummary.Invoke(null, new[] { inventory });

                string inventoryPath = Path.Combine(
                    temporaryRoot, "latest-far-inventory-summary.txt");
                Assert.IsTrue(File.Exists(inventoryPath));
                string inventoryBody = File.ReadAllText(inventoryPath);
                StringAssert.Contains("target=all indexed Arena2 RMB sources", inventoryBody);
                StringAssert.Contains("RMB00001 reason=cache-rejected", inventoryBody);
                StringAssert.Contains("farItemCount=876", inventoryBody);
                StringAssert.Contains("farItem=875;block=RMB00875;result=rejected", inventoryBody,
                    "Per-RMB outcomes must be retained after the general detail field's 6 KB cap.");

                object targeted = CreateSummaryMetrics(
                    metricsType, "far", "ARMRAL00", "candidate-valid-not-installed", "targeted check");
                writeSummary.Invoke(null, new[] { targeted });

                string latestBody = File.ReadAllText(Path.Combine(temporaryRoot, "latest-summary.txt"));
                StringAssert.Contains("target=ARMRAL00", latestBody);
                Assert.AreEqual(inventoryBody, File.ReadAllText(inventoryPath));
                Assert.AreEqual(0, Directory.GetFiles(temporaryRoot, "*.bin").Length,
                    "Writing summaries must not alter any verified cache records.");
            }
            finally
            {
                exchangeRoot.Invoke(null, new object[] { previousRoot });
                if (Directory.Exists(temporaryRoot))
                    Directory.Delete(temporaryRoot, true);
            }
        }

        private static object CreateSummaryMetrics(
            Type metricsType,
            string job,
            string target,
            string outcome,
            string detail)
        {
            object metrics = Activator.CreateInstance(metricsType, true);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            metricsType.GetField("Job", flags).SetValue(metrics, job);
            metricsType.GetField("Target", flags).SetValue(metrics, target);
            metricsType.GetField("Outcome", flags).SetValue(metrics, outcome);
            metricsType.GetField("Detail", flags).SetValue(metrics, detail);
            return metrics;
        }

        private static string ReadProjectFile(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath));
        }
    }
}
#endif
