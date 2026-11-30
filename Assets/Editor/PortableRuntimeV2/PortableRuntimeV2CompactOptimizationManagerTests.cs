#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2CompactOptimizationManagerTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void CompactBuildIncludesFullManagerAndCookerWithoutSelectorDiagnostic()
        {
            string[] defines = (string[])typeof(PortableRuntimeV2AtomicAndroidBuild)
                .GetField("CompactReleaseExtraScriptingDefines", Static).GetValue(null);
            CollectionAssert.Contains(defines, "PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE");
            CollectionAssert.Contains(defines, "PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC");
            CollectionAssert.Contains(defines, "PORTABLE_RUNTIME_V2_RUNTIME_COOKER_POC");
            CollectionAssert.DoesNotContain(defines, "PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC");
        }

        [TestCase(1, false, "ArrayActions")]
        [TestCase(2, true, "FarActions")]
        public void ReachablePreparationRowsDispatchToRealRuntimeApi(int mainRow, bool far, string expectedPage)
        {
            GameObject host = new GameObject("CompactOptimizationManagerContract");
            try
            {
                var manager = host.AddComponent<PortableRuntimeV2OptimizationManager>();
                Call(manager, "Awake");
                string[] rows = (string[])Call(manager, "GetMainRows");
                CollectionAssert.Contains(rows, "Device Array preparation");
                CollectionAssert.Contains(rows, "FAR shared-cache preparation");
                Set(manager, "selectedRow", mainRow);
                Call(manager, "ActivateSelected");
                Assert.AreEqual(expectedPage, Get(manager, "page").ToString());
                string[] actions = (string[])typeof(PortableRuntimeV2OptimizationManager)
                    .GetMethod("GetActionRows", Static).Invoke(null, new object[] { far });
                CollectionAssert.Contains(actions, far?"Prepare":"Array Prepare / Resume");
                CollectionAssert.Contains(actions, far?"Verify":"Array Verify");
                if (far)
                {
                    CollectionAssert.Contains(actions, "Prepare All FAR / Resume");
                    CollectionAssert.Contains(actions, "Prepare condition range");
                }
                for (int operation = 0; operation < 3; operation++)
                {
                    Set(manager, "selectedRow", operation);
                    Call(manager, "ActivateSelected");
                    StringAssert.Contains("Runtime cooker jobs can only run in Play Mode or a Player.",
                        (string)Get(manager, "uiNotice"), "The actual cooker must reject Edit Mode and report why.");
                    Assert.AreEqual(expectedPage, Get(manager, "page").ToString());
                }
                Assert.IsFalse(PortableRuntimeV2RuntimeCookerPoc.GetJobStatus().IsRunning);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void CompactConfigurationCannotOfferPcCookedAndFitsControllerLayout()
        {
#if PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            Assert.IsFalse(PortableRuntimeV2CombinedModelsArraySourceSelector.IsPcCookedSourceAvailable);
            Assert.IsFalse(PortableRuntimeV2CombinedModelsArraySourceSelector.TrySetDiagnosticSource(
                PortableRuntimeV2CombinedModelsArraySource.PcCooked, out _));
#endif
            string detail;
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunControllerInputContractForEditor(out detail), detail);
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunUiLayoutContractForEditor(out detail), detail);
        }

        private static object Call(object target, string name) => target.GetType().GetMethod(name, Instance).Invoke(target, null);
        private static object Get(object target, string name) => target.GetType().GetField(name, Instance).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Instance).SetValue(target, value);
    }
}
#endif
