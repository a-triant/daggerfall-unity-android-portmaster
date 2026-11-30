#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2LegacyDistanceCullOwnershipContractTests
    {
        [Test]
        public void CachedQueriesRetainRealParameterlessAndExplicitBooleanOverloads()
        {
            BindingFlags instanceFlags = BindingFlags.Public | BindingFlags.Instance;
            BindingFlags staticFlags = BindingFlags.Public | BindingFlags.Static;
            AssertQueryOverloads(typeof(GameObjectCache), "GetActiveObjects", instanceFlags);
            AssertQueryOverloads(typeof(GameObjectCache), "GetActiveComponents", instanceFlags);

            MethodInfo[] activeDatabaseQueries = typeof(ActiveGameObjectDatabase)
                .GetMethods(staticFlags)
                .Where(method => method.Name.StartsWith("GetActive", System.StringComparison.Ordinal))
                .Where(method => method.GetParameters().Length == 1 &&
                    method.GetParameters()[0].ParameterType == typeof(bool))
                .ToArray();

            Assert.AreEqual(20, activeDatabaseQueries.Length);
            for (int i = 0; i < activeDatabaseQueries.Length; i++)
                AssertQueryOverloads(typeof(ActiveGameObjectDatabase), activeDatabaseQueries[i].Name, staticFlags);
        }

        [Test]
        public void CachedQueriesCanRecoverInactiveDungeonObjectsAndComponents()
        {
            GameObject parent = new GameObject("inactive cache parent");
            GameObject child = new GameObject("inactive cache child");
            child.transform.SetParent(parent.transform, false);
            PortableRuntimeV2GameObjectCacheContractMarker marker =
                child.AddComponent<PortableRuntimeV2GameObjectCacheContractMarker>();
            GameObjectCache cache = new GameObjectCache("inactive RDB recovery test");
            cache.AddObject(child);

            try
            {
                parent.SetActive(false);
                Assert.IsFalse(cache.GetActiveObjects().Any());
                Assert.AreSame(child, cache.GetActiveObjects(true).Single());
                Assert.AreSame(marker, cache.GetActiveComponents<PortableRuntimeV2GameObjectCacheContractMarker>(true).Single());
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void CachedTypedQueriesForwardIncludeInactiveWithoutChangingActiveOnlyResults()
        {
            GameObjectCache cache = new GameObjectCache("Portable Runtime V2 cache contract");
            GameObject activeObject = new GameObject("Active cache contract object");
            GameObject inactiveObject = new GameObject("Inactive cache contract object");
            try
            {
                PortableRuntimeV2GameObjectCacheContractMarker activeComponent =
                    activeObject.AddComponent<PortableRuntimeV2GameObjectCacheContractMarker>();
                PortableRuntimeV2GameObjectCacheContractMarker inactiveComponent =
                    inactiveObject.AddComponent<PortableRuntimeV2GameObjectCacheContractMarker>();
                inactiveObject.SetActive(false);
                cache.AddObject(activeObject);
                cache.AddObject(inactiveObject);

                CollectionAssert.AreEquivalent(new[] { activeObject }, cache.GetActiveObjects());
                CollectionAssert.AreEquivalent(new[] { activeObject }, cache.GetActiveObjects(false));
                CollectionAssert.AreEquivalent(
                    new[] { activeObject, inactiveObject },
                    cache.GetActiveObjects(true));
                CollectionAssert.AreEquivalent(
                    new[] { activeComponent },
                    cache.GetActiveComponents<PortableRuntimeV2GameObjectCacheContractMarker>());
                CollectionAssert.AreEquivalent(
                    new[] { activeComponent },
                    cache.GetActiveComponents<PortableRuntimeV2GameObjectCacheContractMarker>(false));
                CollectionAssert.AreEquivalent(
                    new[] { activeComponent, inactiveComponent },
                    cache.GetActiveComponents<PortableRuntimeV2GameObjectCacheContractMarker>(true));
            }
            finally
            {
                Object.DestroyImmediate(activeObject);
                Object.DestroyImmediate(inactiveObject);
            }
        }

        [Test]
        public void PortableHandheldPolicyUsesProductionDefaultAndPreservesBothLegacyEntryPoints()
        {
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    true,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    false,
                    true,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    true,
                    false));
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                    true,
                    false,
                    false));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    false,
                    false));

            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string update = ExtractBlock(source, "private void Update()", "public bool IsObjectCulled");
            string onLoad = ExtractBlock(source, "private void OnLoadEvent(", "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS");

            StringAssert.Contains(
                "PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling",
                update);
            Assert.Less(
                update.IndexOf("ShouldRunLegacyObjectDistanceCulling", System.StringComparison.Ordinal),
                update.IndexOf("UpdateAllCullableObjects", System.StringComparison.Ordinal));
            StringAssert.Contains(
                "PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling",
                onLoad);
            StringAssert.Contains("UnCullAllObjects();", update);
            StringAssert.Contains("UnCullAllObjects();", onLoad);
        }

        [Test]
        public void OrdinaryAndroidRetainsTheExistingSettingControlledCuller()
        {
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    true,
                    false));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    false,
                    false));

            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            StringAssert.Contains(
                "ActiveGameObjectDatabase.GetActiveBillboardObjects(true)",
                source);
            StringAssert.Contains(
                "DaggerfallUnity.Settings.EnableObjectCulling",
                source);
        }

        [Test]
        public void PortablePolicyAddsNoDistanceOnlyRendererHiding()
        {
            string policy = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2PortableHandheldProfile.cs");
            StringAssert.DoesNotContain("Renderer", policy);
            StringAssert.DoesNotContain("SetActive", policy);
            StringAssert.DoesNotContain("forceRenderingOff", policy);

            string snapshot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityDiagnosticSnapshot.cs");
            StringAssert.DoesNotContain("renderer.enabled =", snapshot);
            StringAssert.DoesNotContain("forceRenderingOff =", snapshot);
        }

        [Test]
        public void DungeonCullRecordsExactStateAndFailsVisibleWhenOwnershipCannotBeRestored()
        {
            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string cull = ExtractBlock(
                source,
                "private bool CullDungeonBlock(GameObject dungeonBlock)",
                "private bool UnCullDungeonBlock(GameObject dungeonBlock)");
            StringAssert.Contains("if (!culledObject.hasOriginalDungeonState)", cull);
            StringAssert.Contains("return false;", cull);

            string restore = ExtractBlock(
                source,
                "private void RestoreDungeonBlockState(CulledGameObject culledObject)",
                "private void SetDungeonBlockCulled(GameObject block)");
            StringAssert.Contains("child.SetActive(culledObject.originalDungeonChildActiveStates[i])", restore);
            StringAssert.Contains("renderer.enabled = enabledStates[i]", restore);
            StringAssert.Contains("child.transform.parent == blockTransform", restore);
            StringAssert.DoesNotContain("SetDungeonBlockCulled(culledObject.gameObject, false)", source);

            string record = ExtractBlock(
                source,
                "public struct CulledGameObject",
                "public class CulledGameObjectManager");
            StringAssert.Contains("child.activeSelf", record);
            StringAssert.Contains("originalDungeonModelRenderers[i].enabled", record);
            StringAssert.Contains("originalDungeonActionRenderers[i].enabled", record);
            StringAssert.Contains("GetComponentsInChildren<MeshRenderer>(true)", record);
        }

        [Test]
        public void DungeonBlockCullUsesOriginalDistanceAndSelectiveVisualSuppression()
        {
            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            Assert.AreEqual(2060f, CulledGameObjectManager.UnscaledBlockRange);

            FieldInfo hysteresisField = typeof(CulledGameObjectManager).GetField(
                "DungeonBlockUncullHysteresis",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(hysteresisField);
            Assert.AreEqual(0.9f, (float)hysteresisField.GetRawConstantValue());

            string range = ExtractBlock(
                source,
                "private void CullAndUncullDistantDungeonBlocks(",
                "private bool CullObject(");
            StringAssert.Contains("deltaX * deltaX + deltaZ * deltaZ", range);
            StringAssert.Contains("closestPointSquaredDistance > ScaledBlockRangeSquared", range);
            StringAssert.Contains("ScaledBlockRangeSquared * DungeonBlockUncullHysteresis * DungeonBlockUncullHysteresis", range);
            StringAssert.Contains("closestPointSquaredDistance <= unCullDistanceSquared", range);
            StringAssert.DoesNotContain("SetActive(false)", range);
            StringAssert.DoesNotContain("1.05f", source);
            StringAssert.DoesNotContain("1.10f", source);

            string cull = ExtractBlock(
                source,
                "private bool CullDungeonBlock(GameObject dungeonBlock)",
                "private bool UnCullDungeonBlock(GameObject dungeonBlock)");
            StringAssert.Contains("SetDungeonBlockCulled(culledObject.gameObject)", cull);
            StringAssert.DoesNotContain("SetActive(", cull);

            string selective = ExtractBlock(
                source,
                "private void SetDungeonBlockCulled(GameObject block)",
                "private void UnCullAllObjects()");
            StringAssert.Contains("blockChild.SetActive(blockChild.name == \"Models\" || blockChild.name == \"Action Models\")", selective);
            StringAssert.Contains("HideBlockRenderers(block.transform, \"Models\")", selective);
            StringAssert.Contains("HideBlockRenderers(block.transform, \"Action Models\")", selective);
            StringAssert.DoesNotContain("block.SetActive(", selective);
        }

        [Test]
        public void DungeonBlockDispatchKeepsMatureEnemyCullingBeforeSelectiveBlocks()
        {
            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string categoryDispatch = ExtractBlock(source, "case 2:", "case 4:");
            int enemyQuery = categoryDispatch.IndexOf(
                "ActiveGameObjectDatabase.GetActiveEnemyObjects(true)",
                System.StringComparison.Ordinal);
            int blockQuery = categoryDispatch.IndexOf(
                "ActiveGameObjectDatabase.GetActiveRDBObjects(true)",
                System.StringComparison.Ordinal);
            Assert.That(enemyQuery, Is.GreaterThanOrEqualTo(0));
            Assert.That(blockQuery, Is.GreaterThan(enemyQuery));
            StringAssert.DoesNotContain("wholeRootDungeonBlockCulling", categoryDispatch);
            StringAssert.DoesNotContain("cullDistantBlocks:", categoryDispatch);
            StringAssert.DoesNotContain("DungeonBlockCullRangeMultiplier", source);
            StringAssert.DoesNotContain("DungeonBlockUncullRangeMultiplier", source);

            string matureDistance = ExtractBlock(
                source,
                "private void CullAndUncullDistantObjects(",
                "private void CullAndUncullDistantDungeonBlocks(");
            StringAssert.Contains("float maxSquaredDistance = ScaledBlockRangeSquared", matureDistance);
            StringAssert.Contains("if (sqrDistance > maxSquaredDistance)", matureDistance);
        }

        [Test]
        public void SelectiveDungeonBlockTransitionsPreserveArrayOwnerAndHysteresisAcrossRepeatedCycles()
        {
            FieldInfo gameManagerInstanceField = typeof(GameManager).GetField(
                "instance",
                BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo cullerInstanceField = typeof(CulledGameObjectManager).GetField(
                "<Instance>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(gameManagerInstanceField);
            Assert.IsNotNull(cullerInstanceField);

            GameManager originalGameManager = (GameManager)gameManagerInstanceField.GetValue(null);
            CulledGameObjectManager originalCuller =
                (CulledGameObjectManager)cullerInstanceField.GetValue(null);
            GameObject gameManagerObject = null;
            GameObject playerObject = null;
            GameObject managerObject = null;
            GameObject dungeonObject = null;
            GameObject blockObject = null;
            GameObject modelsNode = null;
            GameObject actionModels = null;
            GameObject sourceObject = null;
            GameObject arrayTarget = null;
            GameObject actionVisual = null;
            GameObject semanticChild = null;
            Mesh ownedArrayMesh = null;
            PortableRuntimeV2RdbCombinedModelsArrayOwner arrayOwner = null;

            try
            {
                gameManagerInstanceField.SetValue(null, null);
                cullerInstanceField.SetValue(null, null);

                gameManagerObject = new GameObject("Selective block cull contract GameManager");
                GameManager gameManager = gameManagerObject.AddComponent<GameManager>();
                playerObject = new GameObject("Selective block cull contract player");
                gameManager.PlayerObject = playerObject;
                gameManager.PlayerEnterExit = playerObject.AddComponent<PlayerEnterExit>();
                gameManagerInstanceField.SetValue(null, gameManager);

                managerObject = new GameObject("Selective block cull contract manager");
                CulledGameObjectManager manager =
                    managerObject.AddComponent<CulledGameObjectManager>();
                MethodInfo awake = typeof(CulledGameObjectManager).GetMethod(
                    "Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(awake);
                if (CulledGameObjectManager.Instance != manager)
                    awake.Invoke(manager, null);

                dungeonObject = new GameObject("Selective block cull contract dungeon");
                dungeonObject.AddComponent<DaggerfallDungeon>();
                blockObject = new GameObject("Selective block cull contract RDB block");
                blockObject.transform.SetParent(dungeonObject.transform, false);
                blockObject.AddComponent<DaggerfallWorkshop.DaggerfallRDBBlock>();

                modelsNode = new GameObject("Models");
                modelsNode.transform.SetParent(blockObject.transform, false);
                actionModels = new GameObject("Action Models");
                actionModels.transform.SetParent(blockObject.transform, false);
                sourceObject = new GameObject("CombinedModels source");
                sourceObject.transform.SetParent(modelsNode.transform, false);
                MeshFilter sourceFilter = sourceObject.AddComponent<MeshFilter>();
                MeshRenderer sourceRenderer = sourceObject.AddComponent<MeshRenderer>();
                arrayTarget = new GameObject("CombinedModels array target");
                arrayTarget.transform.SetParent(modelsNode.transform, false);
                MeshFilter targetFilter = arrayTarget.AddComponent<MeshFilter>();
                MeshRenderer targetRenderer = arrayTarget.AddComponent<MeshRenderer>();
                ownedArrayMesh = new Mesh { name = "Synthetic owned RDB array mesh" };
                sourceFilter.sharedMesh = ownedArrayMesh;
                targetFilter.sharedMesh = ownedArrayMesh;
                sourceRenderer.enabled = false;
                targetRenderer.enabled = true;

                actionVisual = new GameObject("Action visual");
                actionVisual.transform.SetParent(actionModels.transform, false);
                MeshRenderer actionRenderer = actionVisual.AddComponent<MeshRenderer>();
                actionRenderer.enabled = false;
                semanticChild = new GameObject("Door and collision semantics");
                semanticChild.transform.SetParent(blockObject.transform, false);
                BoxCollider semanticCollider = semanticChild.AddComponent<BoxCollider>();

                arrayOwner = modelsNode.AddComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
                SetPrivateField(arrayOwner, "canonicalBlockName", "Synthetic RDB owner");
                SetPrivateField(arrayOwner, "sourceBlock", blockObject.GetComponent<DaggerfallWorkshop.DaggerfallRDBBlock>());
                SetPrivateField(arrayOwner, "sourceGameObject", sourceObject);
                SetPrivateField(arrayOwner, "sourceMeshFilter", sourceFilter);
                SetPrivateField(arrayOwner, "sourceMeshRenderer", sourceRenderer);
                SetPrivateField(arrayOwner, "targetGameObject", arrayTarget);
                SetPrivateField(arrayOwner, "targetMeshFilter", targetFilter);
                SetPrivateField(arrayOwner, "targetMeshRenderer", targetRenderer);
                SetPrivateField(arrayOwner, "targetMesh", ownedArrayMesh);
                SetPrivateField(arrayOwner, "sourceSlotCount", 1);
                SetPrivateField(arrayOwner, "arrayBackedSlotCount", 1);
                SetPrivateField(arrayOwner, "outputSlotCount", 1);
                SetPrivateField(arrayOwner, "initialized", true);
                SetPrivateField(arrayOwner, "applied", true);

                MethodInfo targetRendererStateOwned = typeof(PortableRuntimeV2RdbCombinedModelsArrayOwner).GetMethod(
                    "TargetRendererEnableStateIsOwned",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(targetRendererStateOwned);

                MethodInfo updateBlocks = typeof(CulledGameObjectManager).GetMethod(
                    "CullAndUncullDistantDungeonBlocks",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(updateBlocks);
                float range = CulledGameObjectManager.UnscaledBlockRange * MeshReader.GlobalScale;
                Assert.AreEqual(CulledGameObjectManager.ScaledBlockRange, range, 0.0001f);
                float blockZ = 1024f * MeshReader.GlobalScale;
                float verticalOffset = 250f;
                Vector3 farPosition = new Vector3(-range * 1.01f, verticalOffset, blockZ);
                Vector3 hysteresisPosition = new Vector3(-range * 0.95f, verticalOffset, blockZ);
                Vector3 nearPosition = new Vector3(-range * 0.89f, verticalOffset, blockZ);

                MeshRenderer presentationBefore;
                Mesh meshBefore;
                Assert.IsTrue(arrayOwner.TryGetOptimizedPresentation(out presentationBefore, out meshBefore));
                Assert.AreSame(targetRenderer, presentationBefore);
                Assert.AreSame(ownedArrayMesh, meshBefore);
                string ownersBefore = PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary();

                for (int cycle = 0; cycle < 3; cycle++)
                {
                    updateBlocks.Invoke(manager, new object[] { farPosition, new[] { blockObject } });
                    Assert.IsTrue(blockObject.activeSelf, "Selective culling must never deactivate the DungeonBlock root.");
                    Assert.IsTrue(modelsNode.activeSelf);
                    Assert.IsTrue(actionModels.activeSelf);
                    Assert.IsFalse(semanticChild.activeSelf, "The legacy selective path disables non-model top-level children.");
                    Assert.IsTrue(semanticCollider.enabled);
                    Assert.IsFalse(semanticCollider.gameObject.activeInHierarchy);
                    Assert.IsFalse(sourceRenderer.enabled);
                    Assert.IsFalse(targetRenderer.enabled);
                    Assert.IsTrue(
                        (bool)targetRendererStateOwned.Invoke(arrayOwner, null),
                        "The array owner must accept its target renderer being disabled by its owning DungeonBlock culler.");
                    Assert.IsTrue(arrayOwner.enabled);
                    Assert.IsTrue(arrayOwner.IsInitialized);
                    Assert.IsTrue(arrayOwner.IsApplied);
                    Assert.IsTrue(manager.IsObjectCulled(blockObject));

                    updateBlocks.Invoke(manager, new object[] { hysteresisPosition, new[] { blockObject } });
                    Assert.IsTrue(manager.IsObjectCulled(blockObject), "A culled block remains culled in the 0.9R-to-R hysteresis band.");

                    updateBlocks.Invoke(manager, new object[] { nearPosition, new[] { blockObject } });
                    Assert.IsTrue(blockObject.activeSelf);
                    Assert.IsTrue(semanticChild.activeSelf);
                    Assert.IsTrue(semanticCollider.gameObject.activeInHierarchy);
                    Assert.IsFalse(sourceRenderer.enabled, "The array handoff keeps the stock source renderer suppressed.");
                    Assert.IsFalse(actionRenderer.enabled, "The action renderer's original state must be restored exactly.");
                    Assert.IsTrue(targetRenderer.enabled, "The same array target is restored after unculling.");
                    Assert.IsTrue(arrayOwner.enabled);
                    Assert.IsTrue(arrayOwner.IsInitialized);
                    Assert.IsTrue(arrayOwner.IsApplied);
                    Assert.IsFalse(manager.IsObjectCulled(blockObject));
                    targetRenderer.enabled = false;
                    Assert.IsFalse(
                        (bool)targetRendererStateOwned.Invoke(arrayOwner, null),
                        "A disabled array target is not owner-approved after DungeonBlock culling releases the block.");
                    targetRenderer.enabled = true;

                    MeshRenderer presentationAfter;
                    Mesh meshAfter;
                    Assert.IsTrue(arrayOwner.TryGetOptimizedPresentation(out presentationAfter, out meshAfter));
                    Assert.AreSame(targetRenderer, presentationAfter);
                    Assert.AreSame(ownedArrayMesh, meshAfter);
                    Assert.AreEqual(ownersBefore, PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary());
                }
            }
            finally
            {
                if (managerObject != null)
                {
                    CulledGameObjectManager cleanupManager =
                        managerObject.GetComponent<CulledGameObjectManager>();
                    MethodInfo cleanup = typeof(CulledGameObjectManager).GetMethod(
                        "UnCullAllObjects",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    if (cleanupManager != null && cleanup != null)
                        cleanup.Invoke(cleanupManager, null);
                }
                if (arrayOwner != null)
                {
                    SetPrivateField(arrayOwner, "applied", false);
                    SetPrivateField(arrayOwner, "initialized", false);
                }
                if (ownedArrayMesh != null)
                    Object.DestroyImmediate(ownedArrayMesh);
                if (dungeonObject != null)
                    Object.DestroyImmediate(dungeonObject);
                if (managerObject != null)
                    Object.DestroyImmediate(managerObject);
                if (playerObject != null)
                    Object.DestroyImmediate(playerObject);
                if (gameManagerObject != null)
                    Object.DestroyImmediate(gameManagerObject);

                gameManagerInstanceField.SetValue(null, originalGameManager);
                cullerInstanceField.SetValue(null, originalCuller);
            }
        }
        [Test]
        public void VisibilitySnapshotReadsCullerOwnershipWithoutMutatingObjects()
        {
            GameObject managerObject = new GameObject("Legacy Culler Diagnostic Test");
            GameObject target = new GameObject("Legacy Culler Owned Test Object");
            try
            {
                CulledGameObjectManager manager =
                    managerObject.AddComponent<CulledGameObjectManager>();
                FieldInfo ownershipField = typeof(CulledGameObjectManager).GetField(
                    "culledObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(ownershipField);

                var ownership =
                    (Dictionary<int, CulledGameObject>)ownershipField.GetValue(manager);
                ownership.Add(
                    target.GetInstanceID(),
                    new CulledGameObject
                    {
                        gameObject = target,
                        category = CulledGameObjectCategory.Billboard,
                    });

                Transform originalParent = target.transform.parent;
                Vector3 originalPosition = target.transform.position;
                bool managerEnabled = manager.enabled;
                bool targetActive = target.activeSelf;
                CulledGameObjectManager.DiagnosticSnapshot before =
                    manager.GetDiagnosticSnapshot();

                Assert.AreEqual(1, before.OwnedObjects);
                Assert.AreEqual(1, before.OwnedBillboards);
                LogAssert.Expect(
                    LogType.Log,
                    new Regex("visibility\\.snapshot label=culler-contract .*legacy\\.owned=1"));
                PortableRuntimeV2VisibilityDiagnosticSnapshot.CaptureAndLog(
                    "culler-contract");

                CulledGameObjectManager.DiagnosticSnapshot after =
                    manager.GetDiagnosticSnapshot();
                Assert.AreEqual(before.OwnedObjects, after.OwnedObjects);
                Assert.AreEqual(before.OwnedBillboards, after.OwnedBillboards);
                Assert.AreSame(originalParent, target.transform.parent);
                Assert.AreEqual(originalPosition, target.transform.position);
                Assert.AreEqual(managerEnabled, manager.enabled);
                Assert.AreEqual(targetActive, target.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(managerObject);
            }
        }

        [Test]
        public void DisablingTheMatureCullerRestoresOwnedRootsAndLeavesNoCulledChildren()
        {
            GameObject managerObject = new GameObject("Legacy Culler Restore Contract Manager");
            GameObject originalParent = new GameObject("Legacy Culler Restore Contract Original Parent");
            GameObject target = new GameObject("Legacy Culler Restore Contract Target");
            try
            {
                target.transform.SetParent(originalParent.transform, false);
                Vector3 originalLocalPosition = new Vector3(2.0f, 3.0f, 4.0f);
                Quaternion originalLocalRotation = Quaternion.Euler(5.0f, 6.0f, 7.0f);
                target.transform.localPosition = originalLocalPosition;
                target.transform.localRotation = originalLocalRotation;

                CulledGameObjectManager manager =
                    managerObject.AddComponent<CulledGameObjectManager>();
                Assert.IsNotNull(manager, "The contract manager was destroyed during initialization.");
                MethodInfo awake = typeof(CulledGameObjectManager).GetMethod(
                    "Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(awake);
                awake.Invoke(manager, null);

                FieldInfo parentField = typeof(CulledGameObjectManager).GetField(
                    "culledObjectsParent",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo ownershipField = typeof(CulledGameObjectManager).GetField(
                    "culledObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(parentField);
                Assert.IsNotNull(ownershipField);
                GameObject culledParent = (GameObject)parentField.GetValue(manager);
                var ownership = (Dictionary<int, CulledGameObject>)ownershipField.GetValue(manager);
                Assert.IsNotNull(culledParent, "The manager did not create its CulledObjects parent.");
                Assert.IsNotNull(ownership, "The manager did not create its ownership dictionary.");

                target.transform.SetParent(culledParent.transform, true);
                ownership.Add(
                    target.GetInstanceID(),
                    new CulledGameObject
                    {
                        gameObject = target,
                        category = CulledGameObjectCategory.Billboard,
                        originalParent = originalParent.transform,
                        originalLocalPosition = originalLocalPosition,
                        originalLocalRotation = originalLocalRotation,
                        wasOriginalParentNull = false,
                    });

                MethodInfo unCullAll = typeof(CulledGameObjectManager).GetMethod(
                    "UnCullAllObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(unCullAll);
                unCullAll.Invoke(manager, null);

                Assert.AreEqual(0, ownership.Count);
                Assert.AreEqual(0, culledParent.transform.childCount);
                Assert.AreSame(originalParent.transform, target.transform.parent);
                Assert.AreEqual(originalLocalPosition, target.transform.localPosition);
                Assert.AreEqual(originalLocalRotation, target.transform.localRotation);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(originalParent);
                Object.DestroyImmediate(managerObject);
            }
        }

        [Test]
        public void LoadEventRestoresOwnedRootsAndEmptiesCulledChildrenWhenFeatureIsDisabled()
        {
            GameObject managerObject = new GameObject("Legacy Culler Load Contract Manager");
            GameObject originalParent = new GameObject("Legacy Culler Load Contract Original Parent");
            GameObject target = new GameObject("Legacy Culler Load Contract Target");
            bool originalCullingSetting = DaggerfallUnity.Settings.EnableObjectCulling;
            try
            {
                DaggerfallUnity.Settings.EnableObjectCulling = false;
                target.transform.SetParent(originalParent.transform, false);
                Vector3 originalLocalPosition = new Vector3(3.0f, 4.0f, 5.0f);
                Quaternion originalLocalRotation = Quaternion.Euler(8.0f, 9.0f, 10.0f);
                target.transform.localPosition = originalLocalPosition;
                target.transform.localRotation = originalLocalRotation;

                CulledGameObjectManager manager =
                    managerObject.AddComponent<CulledGameObjectManager>();
                Assert.IsNotNull(manager);
                MethodInfo awake = typeof(CulledGameObjectManager).GetMethod(
                    "Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(awake);
                awake.Invoke(manager, null);

                FieldInfo parentField = typeof(CulledGameObjectManager).GetField(
                    "culledObjectsParent",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo ownershipField = typeof(CulledGameObjectManager).GetField(
                    "culledObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(parentField);
                Assert.IsNotNull(ownershipField);
                GameObject culledParent = (GameObject)parentField.GetValue(manager);
                var ownership = (Dictionary<int, CulledGameObject>)ownershipField.GetValue(manager);
                Assert.IsNotNull(culledParent);
                Assert.IsNotNull(ownership);

                target.transform.SetParent(culledParent.transform, true);
                ownership.Add(
                    target.GetInstanceID(),
                    new CulledGameObject
                    {
                        gameObject = target,
                        category = CulledGameObjectCategory.Billboard,
                        originalParent = originalParent.transform,
                        originalLocalPosition = originalLocalPosition,
                        originalLocalRotation = originalLocalRotation,
                        wasOriginalParentNull = false,
                    });

                MethodInfo onLoad = typeof(CulledGameObjectManager).GetMethod(
                    "OnLoadEvent",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(onLoad);
                ParameterInfo[] parameters = onLoad.GetParameters();
                object loadData = parameters[0].ParameterType.IsValueType
                    ? System.Activator.CreateInstance(parameters[0].ParameterType)
                    : null;
                onLoad.Invoke(manager, new[] { loadData });

                Assert.AreEqual(0, ownership.Count);
                Assert.AreEqual(0, culledParent.transform.childCount);
                Assert.AreSame(originalParent.transform, target.transform.parent);
                Assert.AreEqual(originalLocalPosition, target.transform.localPosition);
                Assert.AreEqual(originalLocalRotation, target.transform.localRotation);
            }
            finally
            {
                DaggerfallUnity.Settings.EnableObjectCulling = originalCullingSetting;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(originalParent);
                Object.DestroyImmediate(managerObject);
            }
        }

        [Test]
        public void PlayerContextTransitionPrunesOldOwnershipBeforeTheFullRefresh()
        {
            string source = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string update = ExtractBlock(source, "private void Update()", "public bool IsObjectCulled");
            string staleCleanup = ExtractBlock(
                source,
                "private void RemoveAnyDeletedObjectsFromCulledDictionary()",
                "private void CullAndUncullDistantObjects(");

            int cleanupIndex = update.IndexOf(
                "RemoveAnyDeletedObjectsFromCulledDictionary();",
                System.StringComparison.Ordinal);
            int transitionIndex = update.IndexOf(
                "GameManager.Instance.IsPlayerInside != wasPlayerInside",
                System.StringComparison.Ordinal);
            int refreshIndex = update.IndexOf(
                "UpdateAllCullableObjects(playerPosition)",
                System.StringComparison.Ordinal);

            Assert.That(cleanupIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(transitionIndex, Is.GreaterThan(cleanupIndex));
            Assert.That(refreshIndex, Is.GreaterThan(transitionIndex));
            StringAssert.Contains(
                "kvp.Value.wasObjectInside != GameManager.Instance.IsPlayerInside",
                staleCleanup);
            StringAssert.Contains("keysToRemove.Add(kvp.Key)", staleCleanup);
            StringAssert.Contains("Destroy(culledObjects[k].gameObject)", staleCleanup);
            StringAssert.Contains("culledObjects.Remove(k)", staleCleanup);
            StringAssert.Contains("keysToRemove.Clear()", staleCleanup);
        }

        [Test]
        public void MatureBillboardCullLeavesAppliedRdbArrayOwnerAndTargetUntouched()
        {
            Assert.IsTrue(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                    CulledGameObjectCategory.Billboard,
                    true,
                    true));
            Assert.IsFalse(
                PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategory(
                    CulledGameObjectCategory.DungeonBlock,
                    true,
                    true,
                    PortableRuntimeV2PortableHandheldProfile.LegacyObjectDistanceCullingQualificationAllNonBlockMask));

            FieldInfo gameManagerInstanceField = typeof(GameManager).GetField(
                "instance",
                BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo cullerInstanceField = typeof(CulledGameObjectManager).GetField(
                "<Instance>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(gameManagerInstanceField);
            Assert.IsNotNull(cullerInstanceField);
            GameManager originalGameManager = (GameManager)gameManagerInstanceField.GetValue(null);
            CulledGameObjectManager originalCuller =
                (CulledGameObjectManager)cullerInstanceField.GetValue(null);

            GameObject gameManagerObject = null;
            GameObject playerObject = null;
            GameObject managerObject = null;
            GameObject modelsNode = null;
            GameObject sourceObject = null;
            GameObject arrayTarget = null;
            GameObject billboard = null;
            Mesh ownedArrayMesh = null;
            PortableRuntimeV2RdbCombinedModelsArrayOwner arrayOwner = null;

            try
            {
                gameManagerInstanceField.SetValue(null, null);
                cullerInstanceField.SetValue(null, null);

                gameManagerObject = new GameObject("Non-block array-ownership test GameManager");
                GameManager gameManager = gameManagerObject.AddComponent<GameManager>();
                playerObject = new GameObject("Non-block array-ownership test player");
                PlayerEnterExit enterExit = playerObject.AddComponent<PlayerEnterExit>();
                gameManager.PlayerObject = playerObject;
                gameManager.PlayerEnterExit = enterExit;
                gameManagerInstanceField.SetValue(null, gameManager);

                managerObject = new GameObject("Non-block array-ownership test culler");
                CulledGameObjectManager manager =
                    managerObject.AddComponent<CulledGameObjectManager>();
                MethodInfo awake = typeof(CulledGameObjectManager).GetMethod(
                    "Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(awake);
                if (CulledGameObjectManager.Instance != manager)
                    awake.Invoke(manager, null);

                FieldInfo parentField = typeof(CulledGameObjectManager).GetField(
                    "culledObjectsParent",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(parentField);
                GameObject culledParent = (GameObject)parentField.GetValue(manager);
                Assert.IsNotNull(culledParent);

                modelsNode = new GameObject("Models");
                sourceObject = new GameObject("CombinedModels source");
                sourceObject.transform.SetParent(modelsNode.transform, false);
                MeshFilter sourceFilter = sourceObject.AddComponent<MeshFilter>();
                MeshRenderer sourceRenderer = sourceObject.AddComponent<MeshRenderer>();
                arrayTarget = new GameObject("CombinedModels array target");
                arrayTarget.transform.SetParent(modelsNode.transform, false);
                MeshFilter targetFilter = arrayTarget.AddComponent<MeshFilter>();
                MeshRenderer targetRenderer = arrayTarget.AddComponent<MeshRenderer>();
                ownedArrayMesh = new Mesh { name = "Synthetic owned RDB array mesh" };
                sourceFilter.sharedMesh = ownedArrayMesh;
                targetFilter.sharedMesh = ownedArrayMesh;
                sourceRenderer.enabled = false;
                targetRenderer.enabled = true;

                arrayOwner = modelsNode.AddComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
                SetPrivateField(arrayOwner, "canonicalBlockName", "Synthetic RDB owner");
                SetPrivateField(arrayOwner, "sourceGameObject", sourceObject);
                SetPrivateField(arrayOwner, "sourceMeshFilter", sourceFilter);
                SetPrivateField(arrayOwner, "sourceMeshRenderer", sourceRenderer);
                SetPrivateField(arrayOwner, "targetGameObject", arrayTarget);
                SetPrivateField(arrayOwner, "targetMeshFilter", targetFilter);
                SetPrivateField(arrayOwner, "targetMeshRenderer", targetRenderer);
                SetPrivateField(arrayOwner, "targetMesh", ownedArrayMesh);
                SetPrivateField(arrayOwner, "sourceSlotCount", 1);
                SetPrivateField(arrayOwner, "arrayBackedSlotCount", 1);
                SetPrivateField(arrayOwner, "outputSlotCount", 1);
                SetPrivateField(arrayOwner, "initialized", true);
                SetPrivateField(arrayOwner, "applied", true);

                string ownerBeforeCull =
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary();
                MeshRenderer presentationBefore;
                Mesh meshBefore;
                Assert.IsTrue(arrayOwner.TryGetOptimizedPresentation(out presentationBefore, out meshBefore));
                Assert.AreSame(targetRenderer, presentationBefore);
                Assert.AreSame(ownedArrayMesh, meshBefore);

                billboard = new GameObject("Registered distant billboard");
                billboard.transform.position = new Vector3(200f, 0f, 0f);
                MethodInfo cullNonBlockObjects = typeof(CulledGameObjectManager).GetMethod(
                    "CullAndUncullDistantObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(cullNonBlockObjects);
                cullNonBlockObjects.Invoke(
                    manager,
                    new object[]
                    {
                        Vector3.zero,
                        new[] { billboard },
                        CulledGameObjectCategory.Billboard,
                        150f * 150f,
                    });

                Assert.IsTrue(manager.IsObjectCulled(billboard));
                Assert.IsFalse(manager.IsObjectCulled(arrayTarget));
                Assert.AreSame(culledParent.transform, billboard.transform.parent);
                Assert.AreSame(modelsNode.transform, arrayTarget.transform.parent);
                Assert.AreSame(sourceObject.transform, sourceRenderer.transform);
                Assert.IsTrue(arrayOwner.IsApplied);
                Assert.IsFalse(sourceRenderer.enabled);
                Assert.IsTrue(targetRenderer.enabled);
                Assert.AreEqual(
                    ownerBeforeCull,
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.BuildDiagnosticsSummary());
                MeshRenderer presentationAfter;
                Mesh meshAfter;
                Assert.IsTrue(arrayOwner.TryGetOptimizedPresentation(out presentationAfter, out meshAfter));
                Assert.AreSame(targetRenderer, presentationAfter);
                Assert.AreSame(ownedArrayMesh, meshAfter);

                MethodInfo unCullAll = typeof(CulledGameObjectManager).GetMethod(
                    "UnCullAllObjects",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(unCullAll);
                unCullAll.Invoke(manager, null);
                Assert.IsFalse(manager.IsObjectCulled(billboard));
                Assert.AreEqual(0, culledParent.transform.childCount);
            }
            finally
            {
                if (arrayOwner != null)
                {
                    SetPrivateField(arrayOwner, "applied", false);
                    SetPrivateField(arrayOwner, "initialized", false);
                }
                if (ownedArrayMesh != null)
                    Object.DestroyImmediate(ownedArrayMesh);
                if (billboard != null)
                    Object.DestroyImmediate(billboard);
                if (modelsNode != null)
                    Object.DestroyImmediate(modelsNode);
                if (managerObject != null)
                    Object.DestroyImmediate(managerObject);
                if (playerObject != null)
                    Object.DestroyImmediate(playerObject);
                if (gameManagerObject != null)
                    Object.DestroyImmediate(gameManagerObject);

                gameManagerInstanceField.SetValue(null, originalGameManager);
                cullerInstanceField.SetValue(null, originalCuller);
            }
        }

        [Test]
        public void HandheldPolicyDoesNotTouchControllerMappingsAndUsesBoundedStationaryTrigger()
        {
            string policy = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2PortableHandheldProfile.cs");
            StringAssert.DoesNotContain("InputManager", policy);
            StringAssert.DoesNotContain("KeyCode", policy);
            StringAssert.DoesNotContain("SetJoystickUIBinding", policy);

            string diagnostics = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2FrameWorkDiagnostics.cs");
            StringAssert.StartsWith(
                "#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS",
                diagnostics);
            StringAssert.Contains("AutoArmStationarySeconds = 8.0f", diagnostics);
            StringAssert.Contains("stationarySeconds >= AutoArmStationarySeconds", diagnostics);
            StringAssert.Contains("reason: \"auto-stationary-exterior\"", diagnostics);
            StringAssert.Contains(
                "CaptureAndLog(\n                        \"auto-stationary-exterior\")",
                diagnostics);
            StringAssert.DoesNotContain("JoystickButton", diagnostics);
            StringAssert.DoesNotContain("Start+Select", diagnostics);
        }

        [Test]
        public void FrameWorkSnapshotRemainsBoundsOnlyAndTierInspectionIsReadOnly()
        {
            string snapshot = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2VisibilityDiagnosticSnapshot.cs");
            StringAssert.Contains("boundsCandidatesOnly=true", snapshot);
            StringAssert.Contains("GetVisibilityDiagnosticState", snapshot);
            StringAssert.Contains("requestedTier", snapshot);
            StringAssert.Contains("CandidateSourceSubmeshSlots", snapshot);
            StringAssert.DoesNotContain("SetActive(", snapshot);
            StringAssert.DoesNotContain("Renderer.enabled =", snapshot);
        }

        private static string ReadProjectFile(string relativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(projectRoot, relativePath));
        }

        private static string ExtractBlock(
            string source,
            string startMarker,
            string endMarker)
        {
            int start = source.IndexOf(startMarker, System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "Missing source marker: " + startMarker);
            int end = source.IndexOf(endMarker, start + startMarker.Length, System.StringComparison.Ordinal);
            Assert.That(end, Is.GreaterThan(start), "Missing source marker: " + endMarker);
            return source.Substring(start, end - start);
        }

        private static void AssertQueryOverloads(System.Type type, string methodName, BindingFlags flags)
        {
            MethodInfo parameterless = type.GetMethod(methodName, flags, null, System.Type.EmptyTypes, null);
            MethodInfo withBoolean = type.GetMethod(methodName, flags, null, new[] { typeof(bool) }, null);

            Assert.IsNotNull(parameterless, type.FullName + "." + methodName + "() is missing.");
            Assert.IsNotNull(withBoolean, type.FullName + "." + methodName + "(bool) is missing.");
            Assert.IsFalse(
                withBoolean.GetParameters()[0].IsOptional,
                type.FullName + "." + methodName + "(bool) must remain an explicit overload.");
        }

        private static void SetPrivateField<T>(object target, string fieldName, T value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing private field: " + target.GetType().FullName + "." + fieldName);
            field.SetValue(target, value);
        }
    }
}
#endif
