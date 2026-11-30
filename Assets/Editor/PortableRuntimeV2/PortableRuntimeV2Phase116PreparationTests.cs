#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2Phase116PreparationTests
    {
        private const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Type Cooker = typeof(PortableRuntimeV2RuntimeCookerPoc);
        private static readonly Type Cache = Cooker.GetNestedType("PocCache", BindingFlags.NonPublic);
        private static object Invoke(object instance, string method, params object[] args)
        { return instance.GetType().GetMethods(I).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(instance, args); }
        private static object Static(Type type, string method, params object[] args)
        { return type.GetMethods(S).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args); }
        private static void Set(object obj, string field, object value) { obj.GetType().GetField(field, I).SetValue(obj, value); }
        private static object Get(object obj, string field) { return obj.GetType().GetField(field, I).GetValue(obj); }
        private static object New(string name) { return Activator.CreateInstance(Cooker.GetNestedType(name, BindingFlags.NonPublic), true); }

        [Test]
        public void CheapCheckpointsDoNotForceFramesButFourMillisecondAndUrgentBoundariesYield()
        {
            object budget = New("CooperativeSliceBudget");
            long frequency = System.Diagnostics.Stopwatch.Frequency;
            Invoke(budget, "Resume", 0L);
            Assert.IsFalse((bool)Invoke(budget, "ShouldYield", frequency * 3 / 1000, false));
            Assert.IsTrue((bool)Invoke(budget, "ShouldYield", frequency * 4 / 1000, false));
            Invoke(budget, "Resume", frequency);
            Assert.IsFalse((bool)Invoke(budget, "ShouldYield", frequency, false));
            Assert.IsTrue((bool)Invoke(budget, "ShouldYield", frequency, true), "Pause and Cancel must never be budget-delayed");
        }

        [Test]
        public void RealJournalApiIsolatesArrayFarOperationsSessionsAndBoundedHistory()
        {
            string temp = Path.Combine(Path.GetTempPath(), "prv2-phase116-" + Guid.NewGuid().ToString("N"));
            string previousRoot = (string)Static(Cache, "ExchangeEditorRootForContractTesting", temp);
            object previousOwner = Cooker.GetField("owner", S).GetValue(null);
            GameObject host = new GameObject("Phase116 journal test"); host.SetActive(false);
            var driver = host.AddComponent<PortableRuntimeV2RuntimeCookerPoc>();
            Cooker.GetField("owner", S).SetValue(null, driver);
            try
            {
                Set(driver, "activeJobKind", "array"); Set(driver, "activeOperation", PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify);
                Invoke(driver, "BeginJournalSession"); Invoke(driver, "AddJournal", "ARRAY_VERIFY_ONLY");
                Set(driver, "activeJobKind", "far"); Set(driver, "activeOperation", PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare);
                Invoke(driver, "BeginJournalSession"); Invoke(driver, "AddJournal", "FAR_PREPARE_ONLY");
                string far = PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("far", "Prepare", null, out _, out _);
                StringAssert.Contains("FAR_PREPARE_ONLY", far); StringAssert.DoesNotContain("ARRAY_VERIFY_ONLY", far);
                Assert.AreEqual(string.Empty, PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("far", "Verify", null, out _, out _));
                string array = PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("array", "Verify", null, out _, out _);
                StringAssert.Contains("ARRAY_VERIFY_ONLY", array); StringAssert.DoesNotContain("FAR_PREPARE_ONLY", array);
                Invoke(driver, "BeginJournalSession");
                for (int i = 0; i < 200; i++) Invoke(driver, "AddJournal", "FAR_ROW_" + i);
                far = PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("far", "Prepare", null, out int version, out int dropped);
                Assert.AreEqual(160, far.Split('\n').Length); Assert.Greater(dropped, 0); Assert.Greater(version, 200);
                Assert.AreSame(far, PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("far", "Prepare", null, out _, out _), "Unchanged UI reads must not rejoin/allocate the history");
                StringAssert.Contains("#3", far); StringAssert.DoesNotContain("#2", far);
                Assert.AreEqual(array, PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal("array", "Verify", null, out _, out _));
                Assert.AreNotEqual(PortableRuntimeV2RuntimeCookerPoc.OperationJournalKey("far", "Prepare", null), PortableRuntimeV2RuntimeCookerPoc.OperationJournalKey("far", "Prepare", "rebuild_test"));
            }
            finally
            {
                Cooker.GetField("owner", S).SetValue(null, previousOwner);
                Static(Cache, "ExchangeEditorRootForContractTesting", previousRoot);
                UnityEngine.Object.DestroyImmediate(host);
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        [Test]
        public void JournalScrollFollowAndDetailsRemainIndependentAcrossOperations()
        {
            GameObject host = new GameObject("Phase116 journal view"); host.SetActive(false);
            var manager = host.AddComponent<PortableRuntimeV2OptimizationManager>();
            try
            {
                Invoke(manager, "SelectJournalView", "array/Verify");
                Set(manager, "detailScroll", new Vector2(0, 120)); Set(manager, "followJournal", false);
                Set(manager, "displayedDropped", 7); Invoke(manager, "SaveJournalView");
                Invoke(manager, "SelectJournalView", "far/Prepare");
                Assert.AreEqual(0, ((Vector2)Get(manager, "detailScroll")).y); Assert.IsTrue((bool)Get(manager, "followJournal"));
                Set(manager, "detailScroll", new Vector2(0, 80)); Set(manager, "followJournal", false);
                Set(manager, "showJobDetails", true); Invoke(manager, "SaveJournalView");
                Invoke(manager, "SelectJournalView", "array/Verify");
                Assert.AreEqual(120, ((Vector2)Get(manager, "detailScroll")).y); Assert.IsFalse((bool)Get(manager, "followJournal")); Assert.AreEqual(7, Get(manager, "displayedDropped"));
                Invoke(manager, "SelectJournalView", "far/Prepare"); Assert.IsTrue((bool)Get(manager, "showJobDetails"));
                Set(manager, "page", Enum.Parse(Get(manager, "page").GetType(), "JobStatus")); Set(manager, "journalMaximum", 1000f);
                Invoke(manager, "ApplyNavigationDirection", -1); Assert.AreEqual(80, ((Vector2)Get(manager, "detailScroll")).y);
                Invoke(manager, "ApplyNavigationDirection", -2); Assert.AreEqual(80, ((Vector2)Get(manager, "detailScroll")).y);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void FreshFullRebuildRequiresExplicitConfirmationAndRetainsSafeBackSelection()
        {
            GameObject host = new GameObject("Phase116 fresh confirmation"); host.SetActive(false);
            var manager = host.AddComponent<PortableRuntimeV2OptimizationManager>();
            try
            {
                Set(manager, "page", Enum.Parse(Get(manager, "page").GetType(), "FarActions")); Set(manager, "selectedRow", 5);
                Invoke(manager, "ActivateSelected"); Assert.AreEqual("FreshActions", Get(manager, "page").ToString()); Assert.AreEqual(2, Get(manager, "selectedRow"));
                Set(manager, "selectedRow", 0); Invoke(manager, "ActivateSelected"); Assert.AreEqual("ConfirmFreshRebuild", Get(manager, "page").ToString()); Assert.AreEqual(1, Get(manager, "selectedRow"));
                Invoke(manager, "GoBack"); Assert.AreEqual("FreshActions", Get(manager, "page").ToString());
                Assert.IsFalse(PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().IsRunning);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void FreshScopeCheckpointAndResumePointerCannotMutateDefaultSharedData()
        {
            string temp = Path.Combine(Path.GetTempPath(), "prv2-phase116-scope-" + Guid.NewGuid().ToString("N"));
            string previousRoot = (string)Static(Cache, "ExchangeEditorRootForContractTesting", temp);
            try
            {
                Directory.CreateDirectory(Path.Combine(temp, "far-shared-v1"));
                string index = Path.Combine(temp, "far-shared-v1/index-00.idx"), checkpoint = Path.Combine(temp, "far-prepare-all-state.txt");
                File.WriteAllBytes(index, new byte[] {1, 2, 3}); File.WriteAllText(checkpoint, "preserve-default-cursor");
                const string scope = "rebuild_phase116_test";
                object state = New("FarPrepareAllCheckpointState");
                Set(state, "Schema", 2); Set(state, "SourceEpoch", new string('C',64));
                Set(state, "PlanHash", new string('A',16)); Set(state, "InventoryHash", new string('B',16));
                Set(state, "InventoryCount", 876); Set(state, "BatchSize", 1); Set(state, "State", "cancelled");
                object[] write = {state, scope, null}; Assert.IsTrue((bool)Static(Cache, "TryWriteFarPrepareAllCheckpointScoped", write), Convert.ToString(write[2]));
                object[] read = {scope, null, false, null}; Assert.IsTrue((bool)Static(Cache, "TryReadFarPrepareAllCheckpointScoped", read), Convert.ToString(read[3])); Assert.IsTrue((bool)read[2]);
                object[] pointer = {scope, null}; Assert.IsTrue((bool)Static(Cache, "TryWriteFreshScope", pointer));
                object[] readPointer = {null, null}; Assert.IsTrue((bool)Static(Cache, "TryReadFreshScope", readPointer)); Assert.AreEqual(scope, readPointer[0]);
                Assert.AreEqual("preserve-default-cursor", File.ReadAllText(checkpoint)); CollectionAssert.AreEqual(new byte[] {1,2,3}, File.ReadAllBytes(index));
                string freshRoot = (string)Static(Cache, "GetFarSharedRoot", scope); Assert.AreNotEqual(Path.Combine(temp, "far-shared-v1"), freshRoot);
                Assert.Throws<TargetInvocationException>(() => Static(Cache, "ScopeRoot", "rebuild_../../escape"));
            }
            finally { Static(Cache, "ExchangeEditorRootForContractTesting", previousRoot); if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }
    }
}
#endif
