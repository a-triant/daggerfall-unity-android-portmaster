using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// The earlier revision contracts for the Optimization Manager rework:
    ///  - measured, non-clipping page text and a single authoritative status line
    ///  - Verify with live progress and an explicit PASS/FAIL verdict
    ///  - Reload reporting what it reloaded
    ///  - a Prepare All transaction that can actually start and keeps its guard
    ///  - the prepare preflight against the dependency record
    ///  - one counter increment per texture
    ///  - the texture variant recorded in the dependency contract
    ///  - the FAR page ordering and the small-mesh simplifier floor
    /// </summary>
    [TestFixture]
    public sealed class PortableRuntimeV2Phase150gUiContractTests
    {
        static string ManagerPath
        {
            get
            {
                return Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2OptimizationManager.cs");
            }
        }

        static string CookJobPath
        {
            get
            {
                return Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2TextureCookJob.cs");
            }
        }

        static string CookerPath
        {
            get
            {
                return Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs");
            }
        }

        [Test]
        public void PagesMeasureTextAndKeepOneAuthoritativeStatusLine()
        {
            string detail;
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunUiLayoutContractForEditor(out detail), detail);
            Assert.IsTrue(PortableRuntimeV2OptimizationManager.RunControllerInputContractForEditor(out detail), detail);

            string source = File.ReadAllText(ManagerPath);
            StringAssert.Contains("MeasureText(GUIStyle style, string text, float width)", source);
            StringAssert.Contains("style.CalcHeight(new GUIContent(text), width)", source);
            StringAssert.Contains("private void DrawStatusStrip()", source);
            StringAssert.Contains("private void DrawTextStack(TextBlock[] blocks, float top, float bottom)", source);
            // A measured overflow becomes a scroll view instead of clipped text.
            StringAssert.Contains("detailScroll = GUI.BeginScrollView(view, detailScroll, content);", source);
        }

        [Test]
        public void VerifyReportsLiveProgressAndAnExplicitVerdict()
        {
            string source = File.ReadAllText(CookJobPath);
            StringAssert.Contains("PortableRuntimeV2TexturePackStore.TryBeginVerify(", source);
            StringAssert.Contains("session.Step(64, out verifyError)", source);
            StringAssert.Contains("statusVerdict = passed ? \"PASS\" : \"FAIL\";", source);
            StringAssert.Contains("\"checked \" + checkedRecords + \" of \" + total", source);
            // Reload must report the record count, generation and bytes.
            StringAssert.Contains("statusVerdict = string.IsNullOrEmpty(stats.Error) ? \"RELOADED\" : \"FAIL\";", source);
            StringAssert.Contains("\"reload records=\" + stats.LogicalRecords", source);

            // Finished and paused jobs must not advertise a rate.
            string manager = File.ReadAllText(ManagerPath);
            StringAssert.Contains("A finished or paused job never advertises a targets/min figure.", manager);
        }

        [Test]
        public void CompletedIsCountedExactlyOnce()
        {
            string source = File.ReadAllText(CookJobPath);
            StringAssert.DoesNotContain("completedItems += batch.Count", source,
                "EncodeBatch already counts each encoded texture; the batch loop must not count it again.");
            StringAssert.DoesNotContain("succeededItems += batch.Count", source,
                "Succeeded must be counted once, next to the append.");
            StringAssert.DoesNotContain("completedItems = totalItems;", source,
                "Finish must never snap Completed onto Total.");
            StringAssert.Contains("if (success && totalItems < completedItems)", source);
        }

        [Test]
        public void PrepareAllTransactionCanStartAndKeepsItsGuard()
        {
            string source = File.ReadAllText(CookJobPath);
            StringAssert.Contains("TryStartInternal(\"prepare\", preset, block, scope, false, true, out error)", source,
                "The transaction must start its own texture stage through the internal entry point.");
            StringAssert.Contains("if (prepareAllRunning && !prepareAllStage)", source,
                "The public entry point must still fail closed while prepare-all runs.");
            StringAssert.Contains("public static bool TryStart(string operation", source);
            StringAssert.Contains("return TryStartInternal(operation, preset, block, scope, resume, false, out error);", source);
            StringAssert.Contains("PortableRuntimeV2PreparationDependency.IsSamePackPlan(", source);

            string cooker = File.ReadAllText(CookerPath);
            StringAssert.Contains("internal static void BeginPrepareAllPipelineStage(string jobKind)", cooker);
            StringAssert.Contains("ConsumePrepareAllPipelinePermission(jobKind)", cooker,
                "The Array and FAR stages need exactly one announced start each.");
        }

        [Test]
        public void TextureVariantIsRecordedAndInvalidatesArrayAndFar()
        {
            string root = Path.Combine(Path.GetTempPath(), "dfu-phase150g-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string generation = new string('a', 64);
                string error;
                Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordTextures(
                    root, generation, 11211, "fast", "6x6", "all",
                    PortableRuntimeV2PreparationDependency.VariantAstc, out error), error);

                var snapshot = PortableRuntimeV2PreparationDependency.Load(root);
                Assert.IsNull(snapshot.Error);
                Assert.AreEqual(2, snapshot.Schema);
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.VariantAstc, snapshot.TextureVariant);
                Assert.AreEqual("all", snapshot.TextureScope);
                StringAssert.Contains("textureVariant=astc", File.ReadAllText(
                    Path.Combine(root, PortableRuntimeV2PreparationDependency.StateFileName)));

                var plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, "fast", "6x6", "astc");
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Ready, plan.Textures.State);
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Missing, plan.Array.State);
                Assert.IsTrue(PortableRuntimeV2PreparationDependency.IsSamePackPlan(snapshot, "fast", "6x6", "all"));

                Assert.IsTrue(PortableRuntimeV2PreparationDependency.TryRecordArray(root, new string('b', 64), out error), error);
                snapshot = PortableRuntimeV2PreparationDependency.Load(root);
                plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, "fast", "6x6", "astc");
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Ready, plan.Array.State);
                // The same pack read through the stock path must invalidate Array.
                plan = PortableRuntimeV2PreparationDependency.Evaluate(snapshot, "fast", "6x6", "stock");
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Stale, plan.Array.State);
                StringAssert.Contains("texture variant changed", plan.Array.Reason);

                // A schema-1 record still loads, but it cannot prove either the
                // variant or the scope, so it is never "already prepared".
                string legacyBody =
                    "schema=1\n" +
                    "textureGeneration=" + new string('c', 64) + "\n" +
                    "textureCount=2\n" +
                    "texturePreset=fast\n" +
                    "textureBlock=6x6\n" +
                    "arrayGeneration=" + new string('d', 64) + "\n" +
                    "arraySourceTextureGeneration=" + new string('c', 64) + "\n" +
                    "farGeneration=-\n" +
                    "farSourceArrayGeneration=-\n";
                WriteState(root, legacyBody);
                var legacy = PortableRuntimeV2PreparationDependency.Load(root);
                Assert.IsNull(legacy.Error);
                Assert.AreEqual(1, legacy.Schema);
                Assert.IsNull(legacy.TextureVariant);
                Assert.IsNull(legacy.TextureScope);
                Assert.IsFalse(PortableRuntimeV2PreparationDependency.IsSamePackPlan(legacy, "fast", "6x6", "all"));
                plan = PortableRuntimeV2PreparationDependency.Evaluate(legacy, "fast", "6x6", "astc");
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Stale, plan.Array.State);
                StringAssert.Contains("unrecorded", plan.Array.Reason);

                // A malformed record still fails closed.
                File.WriteAllText(Path.Combine(root, PortableRuntimeV2PreparationDependency.StateFileName),
                    "schema=2\ntextureGeneration=not-a-generation\n");
                var corrupt = PortableRuntimeV2PreparationDependency.Load(root);
                Assert.IsNotNull(corrupt.Error);
                Assert.AreEqual(PortableRuntimeV2PreparationDependency.StageState.Failed,
                    PortableRuntimeV2PreparationDependency.Evaluate(corrupt).Textures.State);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        /// <summary>Writes a dependency state with the real checksum convention.</summary>
        static void WriteState(string root, string body)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(body));
                string hex = BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();
                File.WriteAllText(Path.Combine(root, PortableRuntimeV2PreparationDependency.StateFileName),
                    body + "sha=" + hex + "\n");
            }
        }

        [Test]
        public void FarPagePutsPrepareAllFirstAndDropsTheOldTestRows()
        {
            MethodInfo rows = typeof(PortableRuntimeV2OptimizationManager).GetMethod(
                "GetActionRows", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(rows);
            string[] far = (string[])rows.Invoke(null, new object[] { true });
            Assert.AreEqual("Prepare All FAR / Resume", far[0]);
            Assert.AreEqual("Back", far[far.Length - 1]);
            foreach (string row in far)
            {
                StringAssert.DoesNotContain("condition range", row);
                Assert.AreNotEqual("Prepare", row,
                    "The old test Prepare row built for a couple of models must stay removed.");
            }

            string[] array = (string[])rows.Invoke(null, new object[] { false });
            Assert.AreEqual("Array Prepare / Resume", array[0]);
            Assert.AreEqual("Back", array[array.Length - 1]);
        }

        [Test]
        public void FarSmallMeshFloorAcceptsTheSourceBelowTheFloor()
        {
            MethodInfo below = typeof(PortableRuntimeV2RuntimeCookerPoc).GetMethod(
                "IsBelowFarSimplifyFloor", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(below, "The small-mesh simplifier floor must exist.");
            Assert.IsTrue((bool)below.Invoke(null, new object[] { 16 }),
                "The 16-triangle WYRSAA55.RMB source must be accepted below the floor.");
            Assert.IsTrue((bool)below.Invoke(null, new object[] { 32 }));
            Assert.IsFalse((bool)below.Invoke(null, new object[] { 33 }));
            Assert.IsFalse((bool)below.Invoke(null, new object[] { 0 }));

            FieldInfo floor = typeof(PortableRuntimeV2RuntimeCookerPoc).GetField(
                "FarSourceSimplifyFloorTriangles", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(floor);
            int floorValue = (int)floor.GetRawConstantValue();
            Assert.AreEqual(32, floorValue);
            // The least aggressive supported ratio cannot reduce a source at or
            // below the floor, which is what makes the fallback mandatory.
            for (int triangles = 1; triangles <= floorValue; triangles++)
                Assert.GreaterOrEqual(Mathf.CeilToInt(triangles * 0.975f), triangles);

            string source = File.ReadAllText(CookerPath);
            StringAssert.Contains("fallback=source-below-simplify-floor", source);
            StringAssert.Contains("IsSourceFloorFarRecord(", source);
            StringAssert.Contains("source-below-simplify-floor\";", source);
        }
    }
}
