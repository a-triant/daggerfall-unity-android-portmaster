#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using DaggerfallWorkshop;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2RdbCombinedModelsArrayOwnerContractTests
    {
        private static string ProjectRoot
        {
            get { return Directory.GetParent(Application.dataPath).FullName; }
        }

        private static string OwnerSource
        {
            get { return ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RdbCombinedModelsArrayOwner.cs"); }
        }

        private static string AtlasSource
        {
            get { return ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2CombinedModelsAtlasTarget.cs"); }
        }

        private static string PageCacheSource
        {
            get { return ReadProjectFile("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RdbArrayPageResourceCache.cs"); }
        }

        private static string ReadProjectFile(string relativePath)
        {
            return File.ReadAllText(Path.Combine(ProjectRoot, relativePath));
        }

        private static string ExtractMethod(string source, string declaration)
        {
            int methodStart = source.IndexOf(declaration);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "Missing method " + declaration);
            int open = source.IndexOf('{', methodStart);
            Assert.That(open, Is.GreaterThan(methodStart));
            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                if (source[i] == '{')
                    depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(open, i - open + 1);
            }
            Assert.Fail("Unclosed method " + declaration);
            return string.Empty;
        }

        [Test]
        public void QualifiedAnimatedFallbackIdentityRemainsExplicit()
        {
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(87, 0, 0));
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(356, 0, 0));
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(356, 2, 0));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(87, 1, 0));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsExplicitLegacyFallbackIdentity(87, 0, 1));
        }

        [Test]
        public void StockRdbIdentityRequiresRdbNameShape()
        {
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCanonicalStockTemplateName("B0000080.RDB"));
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCanonicalStockTemplateName("Q0000001.RDB"));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCanonicalStockTemplateName("B0000080.RMB"));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCanonicalStockTemplateName("custom.RDB"));
        }

        [Test]
        public void UnknownModManagerStateFailsOpen()
        {
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCertifiedRuntimeModState(
                false, false, false, 0, false));
        }

        [Test]
        public void InjectionLoadedModsAndUninitializedManagerFailOpen()
        {
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCertifiedRuntimeModState(
                true, true, true, 0, true));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCertifiedRuntimeModState(
                false, true, true, 1, true));
            Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCertifiedRuntimeModState(
                false, true, false, 0, true));
        }

        [Test]
        public void InitializedEmptyModManagerIsCertified()
        {
            Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.IsCertifiedRuntimeModState(
                false, true, true, 0, false));
        }

        [Test]
        public void SuccessfulHandoffOnlySuppressesTheStockRenderer()
        {
            GameObject source;
            GameObject target;
            Mesh sourceMesh;
            Mesh targetMesh;
            Material targetMaterial;
            MeshCollider sourceCollider;
            CreateHandoffObjects(out source, out target, out sourceMesh, out targetMesh,
                out targetMaterial, out sourceCollider);
            try
            {
                MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
                MeshRenderer targetRenderer = target.GetComponent<MeshRenderer>();
                Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    sourceRenderer, true, targetRenderer));
                Assert.IsFalse(sourceRenderer.enabled);
                Assert.IsTrue(targetRenderer.enabled);
                Assert.IsTrue(source.activeSelf);
                Assert.AreSame(sourceMesh, source.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreSame(sourceMesh, sourceCollider.sharedMesh);
                Assert.IsTrue(sourceCollider.enabled);
            }
            finally
            {
                DestroyHandoffObjects(source, target, sourceMesh, targetMesh, targetMaterial);
            }
        }

        [Test]
        public void InvalidCandidateNeverDisablesTheStockRenderer()
        {
            GameObject source = new GameObject("stock-source");
            GameObject target = new GameObject("invalid-target");
            MeshRenderer sourceRenderer = source.AddComponent<MeshRenderer>();
            MeshRenderer targetRenderer = target.AddComponent<MeshRenderer>();
            targetRenderer.enabled = false;
            try
            {
                Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    sourceRenderer, true, targetRenderer));
                Assert.IsTrue(sourceRenderer.enabled);
                Assert.IsFalse(targetRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void DisabledStockRendererCannotCommitASecondHandoff()
        {
            GameObject source;
            GameObject target;
            Mesh sourceMesh;
            Mesh targetMesh;
            Material targetMaterial;
            MeshCollider sourceCollider;
            CreateHandoffObjects(out source, out target, out sourceMesh, out targetMesh,
                out targetMaterial, out sourceCollider);
            try
            {
                MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
                MeshRenderer targetRenderer = target.GetComponent<MeshRenderer>();
                sourceRenderer.enabled = false;
                Assert.IsFalse(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    sourceRenderer, true, targetRenderer));
                Assert.IsFalse(sourceRenderer.enabled);
                Assert.IsFalse(targetRenderer.enabled);
            }
            finally
            {
                DestroyHandoffObjects(source, target, sourceMesh, targetMesh, targetMaterial);
            }
        }

        [Test]
        public void FeatureOffRestoresStockBeforeDisablingCandidate()
        {
            GameObject source;
            GameObject target;
            Mesh sourceMesh;
            Mesh targetMesh;
            Material targetMaterial;
            MeshCollider sourceCollider;
            CreateHandoffObjects(out source, out target, out sourceMesh, out targetMesh,
                out targetMaterial, out sourceCollider);
            try
            {
                MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
                MeshRenderer targetRenderer = target.GetComponent<MeshRenderer>();
                Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    sourceRenderer, true, targetRenderer));
                PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreRendererHandoff(
                    sourceRenderer, true, targetRenderer);
                Assert.IsTrue(sourceRenderer.enabled);
                Assert.IsFalse(targetRenderer.enabled);
                Assert.AreSame(sourceMesh, sourceCollider.sharedMesh);
            }
            finally
            {
                DestroyHandoffObjects(source, target, sourceMesh, targetMesh, targetMaterial);
            }
        }

        [Test]
        public void HandoffPreservesSourceTransformAndGameplayComponents()
        {
            GameObject source;
            GameObject target;
            Mesh sourceMesh;
            Mesh targetMesh;
            Material targetMaterial;
            MeshCollider sourceCollider;
            CreateHandoffObjects(out source, out target, out sourceMesh, out targetMesh,
                out targetMaterial, out sourceCollider);
            try
            {
                source.transform.localPosition = new Vector3(3f, 4f, 5f);
                source.transform.localRotation = Quaternion.Euler(0f, 31f, 0f);
                source.transform.localScale = new Vector3(2f, 1f, 3f);
                Vector3 position = source.transform.localPosition;
                Quaternion rotation = source.transform.localRotation;
                Vector3 scale = source.transform.localScale;
                Assert.IsTrue(PortableRuntimeV2RdbCombinedModelsArrayOwner.TryCommitRendererHandoff(
                    source.GetComponent<MeshRenderer>(), true, target.GetComponent<MeshRenderer>()));
                Assert.AreEqual(position, source.transform.localPosition);
                Assert.AreEqual(rotation, source.transform.localRotation);
                Assert.AreEqual(scale, source.transform.localScale);
                Assert.AreSame(sourceMesh, source.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreSame(sourceCollider, source.GetComponent<MeshCollider>());
            }
            finally
            {
                DestroyHandoffObjects(source, target, sourceMesh, targetMesh, targetMaterial);
            }
        }

        [Test]
        public void DuplicateAttachmentReusesExactlyOneOwner()
        {
            GameObject models = new GameObject("Models");
            GameObject combined = new GameObject("CombinedModels");
            combined.transform.SetParent(models.transform, false);
            combined.AddComponent<DaggerfallMesh>();
            try
            {
                int[] table = new int[DungeonTextureTables.TableLength];
                PortableRuntimeV2RdbCombinedModelsArrayOwner first =
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.Attach(models.transform, "B0000080.RDB", combined, table);
                PortableRuntimeV2RdbCombinedModelsArrayOwner second =
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.Attach(models.transform, "B0000080.RDB", combined, table);
                Assert.IsNotNull(first);
                Assert.AreSame(first, second);
                Assert.AreEqual(1, models.GetComponents<PortableRuntimeV2RdbCombinedModelsArrayOwner>().Length);
            }
            finally
            {
                Object.DestroyImmediate(models);
            }
        }

        [Test]
        public void AutomapCombinedModelsAreRejectedByOwnerAttachment()
        {
            GameObject models = new GameObject("Models");
            GameObject combined = new GameObject("CombinedModels");
            combined.transform.SetParent(models.transform, false);
            combined.AddComponent<DaggerfallMesh>();
            combined.AddComponent<AutomapModel>();
            try
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner =
                    PortableRuntimeV2RdbCombinedModelsArrayOwner.Attach(
                        models.transform,
                        "B0000080.RDB",
                        combined,
                        new int[DungeonTextureTables.TableLength]);
                Assert.IsNull(owner);
                Assert.AreEqual(0, models.GetComponents<PortableRuntimeV2RdbCombinedModelsArrayOwner>().Length);
            }
            finally
            {
                Object.DestroyImmediate(models);
            }
        }

        [Test]
        public void DetachedBuilderNeverReplacesTheSourceMeshFilterMesh()
        {
            StringAssert.Contains("TryBuildDetachedRdbPresentation", AtlasSource);
            StringAssert.Contains("caller owns the returned mesh", AtlasSource);
            StringAssert.Contains("sourceMeshFilter.sharedMesh", AtlasSource);
            Assert.IsFalse(Regex.IsMatch(
                ExtractMethod(AtlasSource, "internal static bool TryBuildDetachedRdbPresentation("),
                @"sourceMeshFilter\.sharedMesh\s*=(?!=)"));
        }

        [Test]
        public void UnsupportedRdbCompatibilityFailsTheWholeCandidateOpen()
        {
            string builder = ExtractMethod(AtlasSource, "private static bool TryBuildAtlasPresentation(");
            StringAssert.Contains("if (rdbSource)", builder);
            StringAssert.Contains("SetDiagnosticBuildFailure(\"rdb-array-compatibility\")", builder);
            StringAssert.Contains("return false;", builder);
        }

        [Test]
        public void ExplicitFallbackSlotsRemainOnTheirStockMaterial()
        {
            string builder = ExtractMethod(AtlasSource, "private static bool TryBuildAtlasPresentation(");
            StringAssert.Contains("explicitRdbFallback", builder);
            int fallback = builder.IndexOf("if (explicitRdbFallback)");
            Assert.That(fallback, Is.GreaterThanOrEqualTo(0));
            Assert.That(builder.IndexOf("continue;", fallback), Is.GreaterThan(fallback));
            StringAssert.Contains("groupedMaterials.Add(", builder);
            StringAssert.Contains("Material groupMaterial = stockMaterials[slot];", builder);
        }

        [Test]
        public void EffectiveDungeonTextureTableIsValidatedAgainstTheSourceMaterial()
        {
            StringAssert.Contains("DungeonTextureTables.ApplyTextureTable(", AtlasSource);
            StringAssert.Contains("Material effectiveMaterial", AtlasSource);
            StringAssert.Contains("ReferenceEquals(sourceMaterial, effectiveMaterial)", AtlasSource);
        }

        [Test]
        public void CandidateMustReduceSubmeshesBeforeHandoff()
        {
            StringAssert.Contains("mesh.subMeshCount >= sourceMesh.subMeshCount", OwnerSource);
            StringAssert.Contains("resultMesh.subMeshCount >= stockMesh.subMeshCount", AtlasSource);
            StringAssert.Contains("TryCommitRendererHandoff(", OwnerSource);
        }

        [Test]
        public void GameplayRdbLayoutAttachesOwnerAfterDungeonMaterialsAreApplied()
        {
            string rdbSource = ReadProjectFile("Assets/Scripts/Utility/RDBLayout.cs");
            int setMaterials = rdbSource.IndexOf("SetDungeonTextures(textureTable)");
            int attachOwner = rdbSource.IndexOf("PortableRuntimeV2RdbCombinedModelsArrayOwner.Attach(", setMaterials);
            Assert.That(setMaterials, Is.GreaterThanOrEqualTo(0));
            Assert.That(attachOwner, Is.GreaterThan(setMaterials));
            StringAssert.Contains("if (!isAutomapRun)", rdbSource.Substring(setMaterials, attachOwner - setMaterials));
        }

        [Test]
        public void StockBlockIdentityIsConfirmedByTheRdbReader()
        {
            string validate = ExtractMethod(OwnerSource, "private bool TryValidateStockSource(");
            StringAssert.Contains("GetBlockIndex(canonicalBlockName)", validate);
            StringAssert.Contains("GetBlockName(stockBlockIndex)", validate);
            StringAssert.Contains("block-not-in-stock-rdb-corpus", validate);
        }

        [Test]
        public void FeatureOffRestorationVisitsEveryLiveOwner()
        {
            string refresh = ExtractMethod(OwnerSource, "private static void RefreshAllOwners(");
            StringAssert.Contains("owner.RetireCandidate(true)", refresh);
            StringAssert.Contains("if (enabled)", refresh);
        }

        [Test]
        public void MissingDungeonDeviceArrayCacheKeepsStockAndSkipsPcResources()
        {
            string ownerApply = ExtractMethod(OwnerSource, "private bool TryApplyPresentation()");
            StringAssert.DoesNotContain("device-rdb-array-cache-unavailable", ownerApply);
            StringAssert.Contains("TryBuildAndCommitPresentation()", ownerApply);
            StringAssert.Contains("RetireCandidate(true)", ownerApply);

            string rdbBuilder = ExtractMethod(
                AtlasSource, "internal static bool TryBuildDetachedRdbPresentation(");
            StringAssert.Contains("device-rdb-array-setting-off", rdbBuilder);
            StringAssert.Contains("GetValidRdbManifest()", rdbBuilder,
                "The path-only manifest provides source identities without loading PC page assets.");

            string acquire = ExtractMethod(PageCacheSource, "public static bool TryAcquire(");
            int runtimeGate = acquire.IndexOf("bool requireDeviceCache = Application.isPlaying", System.StringComparison.Ordinal);
            int deviceResolver = acquire.IndexOf("TryCreateDeviceCacheRdbPage(", System.StringComparison.Ordinal);
            int pcArrayLoad = acquire.IndexOf("LoadTextureArray(", System.StringComparison.Ordinal);
            Assert.That(runtimeGate, Is.GreaterThanOrEqualTo(0));
            Assert.That(deviceResolver, Is.GreaterThan(runtimeGate));
            Assert.That(pcArrayLoad, Is.GreaterThan(deviceResolver),
                "A Play Mode cache miss must return before loading a PC page resource.");
            StringAssert.Contains("return false;", acquire);

            string cookerSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs");
            StringAssert.Contains("PocCache.TryWrite(\"rdbarray\"", cookerSource);
            StringAssert.Contains("TryBuildRdbArrayCandidate(", cookerSource);

            string actionSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RdbActionModelVisual.cs");
            string actionApply = ExtractMethod(actionSource, "void ApplyFromStock()");
            int actionResourceLoad = actionApply.IndexOf("Resources.Load<PortableRuntimeV2RdbActionVisualCatalog>",
                System.StringComparison.Ordinal);
            Assert.That(actionResourceLoad, Is.GreaterThanOrEqualTo(0),
                "Runtime keeps the path-only action catalog as identity metadata.");
            StringAssert.Contains("if (!PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled)", actionApply);
            StringAssert.Contains("var arrayMaterial = Acquire(catalog, entry.Family, family);", actionApply);
            StringAssert.Contains(
                "SetEditorApplyOutcome(\"device-cache-family-acquisition-failed\"); RejectApply(); return;",
                actionApply,
                "A missing/rejected generated family must retain the stock action presentation and record its rejection.");

            string rejectApply = ExtractMethod(actionSource, "void RejectApply(");
            StringAssert.Contains("Retire();", rejectApply,
                "A rejected generated family must restore the complete stock action presentation.");
            StringAssert.Contains("[System.Diagnostics.Conditional(\"UNITY_EDITOR\")]", actionSource,
                "Per-owner rejection labels must compile out of Player builds.");

            string actionAcquire = ExtractMethod(actionSource, "static Material Acquire(");
            int deviceCacheRead = actionAcquire.IndexOf("TryCreateDeviceCacheActionFamily(", System.StringComparison.Ordinal);
            int pcMaterialLoad = actionAcquire.IndexOf("Resources.Load<Material>(family.ResourcePath)", System.StringComparison.Ordinal);
            Assert.That(actionAcquire.IndexOf("bool deviceGenerated = Application.isPlaying", System.StringComparison.Ordinal),
                Is.GreaterThanOrEqualTo(0));
            Assert.That(deviceCacheRead, Is.GreaterThanOrEqualTo(0));
            Assert.That(pcMaterialLoad, Is.GreaterThan(deviceCacheRead),
                "Play Mode must take the device-cache branch before the Editor-only PC material loader.");
        }

        [Test]
        public void DeviceArrayRefreshRestoresAllConsumersBeforeReplacingCachedPages()
        {
            string settingsSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2DeviceOptimizationSettings.cs");
            string setArray = ExtractMethod(settingsSource,
                "public static bool TrySetCombinedModelsArrayEnabled(");
            StringAssert.Contains("NotifyArrayCacheMayHaveChanged()", setArray,
                "A persisted ON/OFF change must reach targets already loaded in the scene.");

            string cookerSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RuntimeCookerPoc.cs");
            string refresh = ExtractMethod(cookerSource,
                "internal static void NotifyArrayCacheMayHaveChanged()");
            string arrayJob = ExtractMethod(cookerSource,
                "private IEnumerator RunArrayJob(JobOperation operation)");
            int prepareGate = arrayJob.IndexOf(
                "if (operation == JobOperation.Prepare)", System.StringComparison.Ordinal);
            int prepareRefresh = arrayJob.IndexOf(
                "NotifyArrayCacheMayHaveChanged()", System.StringComparison.Ordinal);
            Assert.That(prepareGate, Is.GreaterThanOrEqualTo(0));
            Assert.That(prepareRefresh, Is.GreaterThan(prepareGate),
                "Only a cache-writing Prepare completion may trigger automatic renderer installation.");
            string atlasRestore = "RestoreAllForDeviceArrayCacheRefresh()";
            string rdbRestore = "PortableRuntimeV2RdbCombinedModelsArrayOwner.RestoreAllForDeviceArrayCacheRefresh()";
            string actionRestore = "PortableRuntimeV2RdbActionModelVisual.RestoreAllForDeviceArrayCacheRefresh()";
            string cacheReset = "ResetDeviceCacheArrayResources()";
            string atlasRefresh = "ReloadCatalogAndRefreshTargets()";
            string rdbRefresh = "PortableRuntimeV2RdbCombinedModelsArrayOwner.RefreshForDeviceArrayCacheChange()";
            string actionRefresh = "PortableRuntimeV2RdbActionModelVisual.RefreshForDeviceArrayCacheChange()";
            int atlasRestoreAt = refresh.IndexOf(atlasRestore, System.StringComparison.Ordinal);
            int rdbRestoreAt = refresh.IndexOf(rdbRestore, System.StringComparison.Ordinal);
            int actionRestoreAt = refresh.IndexOf(actionRestore, System.StringComparison.Ordinal);
            int cacheResetAt = refresh.IndexOf(cacheReset, System.StringComparison.Ordinal);
            int atlasRefreshAt = refresh.IndexOf(atlasRefresh, System.StringComparison.Ordinal);
            int rdbRefreshAt = refresh.IndexOf(rdbRefresh, System.StringComparison.Ordinal);
            int actionRefreshAt = refresh.IndexOf(actionRefresh, System.StringComparison.Ordinal);
            Assert.That(atlasRestoreAt, Is.GreaterThanOrEqualTo(0));
            Assert.That(rdbRestoreAt, Is.GreaterThan(atlasRestoreAt));
            Assert.That(actionRestoreAt, Is.GreaterThan(rdbRestoreAt));
            Assert.That(cacheResetAt, Is.GreaterThan(actionRestoreAt));
            Assert.That(atlasRefreshAt, Is.GreaterThan(cacheResetAt));
            Assert.That(rdbRefreshAt, Is.GreaterThan(atlasRefreshAt));
            Assert.That(actionRefreshAt, Is.GreaterThan(rdbRefreshAt));

            string actionSource = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2RdbActionModelVisual.cs");
            StringAssert.Contains("static readonly List<PortableRuntimeV2RdbActionModelVisual> LiveOwners",
                actionSource);
            string actionRefreshMethod = ExtractMethod(actionSource,
                "internal static void RefreshForDeviceArrayCacheChange()");
            StringAssert.Contains("owner.ApplyFromStock()", actionRefreshMethod);
            StringAssert.Contains("owner.Retire()", actionRefreshMethod,
                "OFF must restore the stock action presentation.");
        }

        [Test]
        public void SourceMaterialChangesRetireThenRebuildTheOwnedTarget()
        {
            string meshSource = ReadProjectFile("Assets/Scripts/Internal/DaggerfallMesh.cs");
            StringAssert.Contains("rdbArrayOwner.BeforeSourceMaterialsChange(this)", meshSource);
            StringAssert.Contains("rdbArrayOwner.AfterSourceMaterialsChange(this)", meshSource);
            string before = ExtractMethod(OwnerSource, "public void BeforeSourceMaterialsChange(");
            StringAssert.Contains("RetireCandidate(true)", before);
        }

        [Test]
        public void OwnerDisableAndDestroyRetireTheirCandidate()
        {
            string onDisable = ExtractMethod(OwnerSource, "private void OnDisable()");
            string onDestroy = ExtractMethod(OwnerSource, "private void OnDestroy()");
            StringAssert.Contains("RetireCandidate(true, false, false)", onDisable);
            StringAssert.Contains("RetireCandidate(true, false, false)", onDestroy);
        }

        [Test]
        public void SelectiveDungeonBlockCullKeepsArrayOwnerOnItsModelsChild()
        {
            string layout = ReadProjectFile("Assets/Scripts/Utility/RDBLayout.cs");
            StringAssert.Contains("PortableRuntimeV2RdbCombinedModelsArrayOwner.Attach(", layout);
            StringAssert.Contains("modelsNode.transform", layout);

            string manager = ReadProjectFile("Assets/Android/Scripts/CulledGameObjectManager.cs");
            string cull = ExtractMethod(manager, "private bool CullDungeonBlock(GameObject dungeonBlock)");
            string selective = ExtractMethod(manager, "private void SetDungeonBlockCulled(GameObject block)");
            StringAssert.Contains("SetDungeonBlockCulled(culledObject.gameObject)", cull);
            StringAssert.DoesNotContain("SetActive(", cull);
            StringAssert.Contains("blockChild.SetActive(blockChild.name == \"Models\" || blockChild.name == \"Action Models\")", selective);
            StringAssert.DoesNotContain("IsDisabledByWholeDungeonBlockCulling", OwnerSource);
            StringAssert.DoesNotContain("IsSafeForDungeonBlockDeactivation", OwnerSource);
        }

        [Test]
        public void OwnedTargetIsRestoredBeforeItsMeshAndObjectAreDestroyed()
        {
            string retire = ExtractMethod(OwnerSource, "private void RetireCandidate(");
            int restore = retire.IndexOf("RestoreRendererHandoff(");
            int objectDestroy = retire.IndexOf("DestroyOwnedObject(targetGameObject");
            int meshDestroy = retire.IndexOf("DestroyMesh(targetMesh");
            Assert.That(restore, Is.GreaterThanOrEqualTo(0));
            Assert.That(objectDestroy, Is.GreaterThan(restore));
            Assert.That(meshDestroy, Is.GreaterThan(objectDestroy));
        }

        [Test]
        public void ColliderValidationUsesReusableListsAndSnapshotsEveryMeshCollider()
        {
            string capture = ExtractMethod(OwnerSource, "private void CaptureSourceAuthorityState(");
            string collision = ExtractMethod(OwnerSource, "private bool SourceCollisionStateMatches()");
            StringAssert.Contains("sourceGameObject.GetComponents(meshColliderScratch)", capture);
            StringAssert.Contains("sourceMeshColliders[i].sharedMesh", capture);
            StringAssert.Contains("sourceGameObject.GetComponents(meshColliderScratch)", collision);
            StringAssert.Contains("meshCollider.sharedMesh != colliderMeshes[i]", collision);
            StringAssert.DoesNotContain("GetComponents<Collider>()", collision);
        }

        [Test]
        public void OwnerOnlyDestroysItsDetachedTargetAndNeverTheSourceOrCollider()
        {
            string retire = ExtractMethod(OwnerSource, "private void RetireCandidate(");
            StringAssert.Contains("DestroyOwnedObject(targetGameObject", retire);
            StringAssert.Contains("DestroyMesh(targetMesh", retire);
            StringAssert.DoesNotContain("DestroyOwnedObject(sourceGameObject)", OwnerSource);
            StringAssert.DoesNotContain("DestroyMesh(colliderMesh)", OwnerSource);
        }

        [Test]
        public void StableValidationRechecksSourceAndTargetOwnershipWithoutChangingTransforms()
        {
            string validate = ExtractMethod(OwnerSource, "private bool ValidateAppliedOwnership()");
            StringAssert.Contains("SourceTransformMatches()", validate);
            StringAssert.Contains("TargetTransformMatches(targetGameObject)", validate);
            StringAssert.Contains("SourceCollisionStateMatches()", validate);
            StringAssert.Contains("sourceMeshFilter.sharedMesh != sourceMesh", validate);
        }

        [Test]
        public void StableAppliedValidationUsesReusableBuffersInsteadOfRecurringArrays()
        {
            string[] stableMethods =
            {
                "private void LateUpdate()",
                "private bool ValidateAppliedOwnership()",
                "private bool TargetRendererEnableStateIsOwned()",
                "private bool SourceCollisionStateMatches()",
                "private bool SourceTransformMatches()",
                "private bool TargetTransformMatches(GameObject candidate)",
                "private bool CurrentSourceMaterialsMatch(Material[] expected)",
                "private static bool MaterialArraysMatch(Renderer renderer, Material[] expected)",
                "private static bool IntArraysMatch(int[] first, int[] second)",
            };

            for (int i = 0; i < stableMethods.Length; i++)
            {
                string method = ExtractMethod(OwnerSource, stableMethods[i]);
                StringAssert.DoesNotContain("new ", method, stableMethods[i]);
                StringAssert.DoesNotContain("ToArray(", method, stableMethods[i]);
                StringAssert.DoesNotContain("GetComponents<", method, stableMethods[i]);
                StringAssert.DoesNotContain(".sharedMaterials", method, stableMethods[i]);
            }

            string collision = ExtractMethod(OwnerSource, "private bool SourceCollisionStateMatches()");
            StringAssert.Contains("GetComponents(colliderScratch)", collision);
            StringAssert.Contains("GetComponents(meshColliderScratch)", collision);
            StringAssert.Contains("private readonly List<Collider> colliderScratch", OwnerSource);
            StringAssert.Contains("private readonly List<MeshCollider> meshColliderScratch", OwnerSource);
            StringAssert.Contains("private static readonly List<Material> MaterialScratch", OwnerSource);
        }

        [Test]
        public void ExistingVisibilityEndpointFollowsTheOwnedArrayRendererAndRestoresStock()
        {
            string visibility = ReadProjectFile(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StaticGeometryVisibilityTarget.cs");
            StringAssert.Contains("rdbOwner.TryGetOptimizedPresentation(out renderer, out mesh)", visibility);
            StringAssert.Contains("targetRenderer = renderer", visibility);
            StringAssert.Contains("visibilityTarget.BeforeSourceMaterialsChange()", OwnerSource);
            StringAssert.Contains("visibilityTarget.AfterSourceMaterialsChange()", OwnerSource);
            StringAssert.Contains("VisibilitySuppressedRendererCount > 0", OwnerSource);
        }

        [Test]
        public void VisibilityRestoreQueuesOneDeferredRetryWithoutWeakeningRendererGate()
        {
            GameObject models = new GameObject("Models");
            Mesh geometry = new Mesh();
            try
            {
                PortableRuntimeV2RdbCombinedModelsArrayOwner owner =
                    models.AddComponent<PortableRuntimeV2RdbCombinedModelsArrayOwner>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var initialized = typeof(PortableRuntimeV2RdbCombinedModelsArrayOwner).GetField("initialized", flags);
                var pending = typeof(PortableRuntimeV2RdbCombinedModelsArrayOwner).GetField("visibilityRetryPending", flags);
                Assert.IsNotNull(initialized);
                Assert.IsNotNull(pending);
                initialized.SetValue(owner, true);

                GameObject rendererObject = new GameObject("VisibilityTarget");
                rendererObject.transform.SetParent(models.transform, false);
                rendererObject.SetActive(false);
                rendererObject.AddComponent<MeshFilter>().sharedMesh = geometry;
                MeshRenderer sourceRenderer = rendererObject.AddComponent<MeshRenderer>();
                PortableRuntimeV2StaticGeometryVisibilityTarget visibilityTarget =
                    rendererObject.AddComponent<PortableRuntimeV2StaticGeometryVisibilityTarget>();

                Assert.IsTrue(visibilityTarget.TrySetVisibilitySuppressed(true));
                Assert.IsFalse(sourceRenderer.enabled, "Suppression should disable the stock renderer.");
                Assert.IsFalse((bool)pending.GetValue(owner), "Suppression must not queue a restore retry.");

                Assert.IsTrue(visibilityTarget.TrySetVisibilitySuppressed(false));
                Assert.IsTrue(sourceRenderer.enabled, "Visibility restore should re-enable the stock renderer.");
                Assert.IsTrue((bool)pending.GetValue(owner), "A visibility restore should queue one retry.");

                Assert.IsTrue(visibilityTarget.TrySetVisibilitySuppressed(true));
                Assert.IsFalse((bool)pending.GetValue(owner), "A new suppression cancels a stale retry.");

                string lateUpdate = ExtractMethod(OwnerSource, "private void LateUpdate()");
                int pendingCheck = lateUpdate.IndexOf("if (visibilityRetryPending)", System.StringComparison.Ordinal);
                int deferredApply = lateUpdate.IndexOf("TryApplyPresentation()", pendingCheck, System.StringComparison.Ordinal);
                int readinessRetry = lateUpdate.IndexOf("readinessRetryAttempts < MaximumReadinessRetryAttempts", System.StringComparison.Ordinal);
                Assert.That(pendingCheck, Is.GreaterThanOrEqualTo(0));
                Assert.That(deferredApply, Is.GreaterThan(pendingCheck));
                Assert.That(readinessRetry, Is.GreaterThan(deferredApply));

                string validation = ExtractMethod(OwnerSource, "private bool TryValidateStockSource(");
                StringAssert.Contains("sourceMeshRenderer.enabled == false", validation,
                    "The stock-renderer gate remains strict; retry happens after visibility restores it.");
                string visibilitySource = ReadProjectFile(
                    "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StaticGeometryVisibilityTarget.cs");
                string setSuppression = ExtractMethod(visibilitySource, "public bool TrySetVisibilitySuppressed(");
                int stateSet = setSuppression.IndexOf("suppressed = value", System.StringComparison.Ordinal);
                int notifyAt = setSuppression.IndexOf("NotifyVisibilitySuppressionChanged(value)", System.StringComparison.Ordinal);
                Assert.That(notifyAt, Is.GreaterThan(stateSet));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(models);
                UnityEngine.Object.DestroyImmediate(geometry);
            }
        }

        [Test]
        public void DomainReloadAndPlayExitSynchronouslyRestoreStockAndRetireTargets()
        {
            string editorSource = ReadProjectFile(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2RdbCombinedModelsArrayMenu.cs");
            StringAssert.Contains("AssemblyReloadEvents.beforeAssemblyReload", editorSource);
            StringAssert.Contains("PlayModeStateChange.ExitingPlayMode", editorSource);
            string cleanup = ExtractMethod(OwnerSource, "public static void RestoreAllForEditorDomainReload()");
            StringAssert.Contains("RetireCandidate(true, true, false)", cleanup);
        }

        [Test]
        public void AutomapAndBlockIdentityFailuresLeaveStockSubmissionUntouched()
        {
            string validate = ExtractMethod(OwnerSource, "private bool TryValidateStockSource(");
            StringAssert.Contains("GetComponent<AutomapModel>() != null", validate);
            StringAssert.Contains("sourceGameObject.name != CombinedModelsName", validate);
            StringAssert.Contains("sourceBlock.gameObject.name != \"DaggerfallBlock [\" + canonicalBlockName + \"]\"", validate);
            StringAssert.Contains("lastRejectReason = \"source-identity-or-renderer-state\"", validate);
            StringAssert.Contains("lastRejectReason = \"dungeon-block-ownership\"", validate);
        }

        [Test]
        public void DetachedRdbBuilderLoadsThePathOnlyRdbManifest()
        {
            string builder = ExtractMethod(
                AtlasSource,
                "internal static bool TryBuildDetachedRdbPresentation(");
            StringAssert.Contains("GetValidRdbManifest()", builder);
            StringAssert.DoesNotContain("GetValidCatalog()", builder);
            StringAssert.Contains(
                "PortableRuntimeV2/RdbCombinedModels/GlobalRdbArrayDataset_v2/RdbCombinedModelsArrayManifest",
                AtlasSource);
            StringAssert.Contains("sharedRdbManifest.Validate(out error)", AtlasSource);
            string loader = ExtractMethod(
                AtlasSource,
                "private static PortableRuntimeV2RdbArrayResourceManifest GetValidRdbManifest()");
            StringAssert.Contains("RdbManifestResourcePath", loader);
            StringAssert.DoesNotContain("RdbCatalogResourcePath", loader);
        }

        [Test]
        public void RdbPageLeasesFollowRendererOwnershipAndFailedBuildKeepsStock()
        {
            string buildAndCommit = ExtractMethod(
                OwnerSource,
                "private bool TryBuildAndCommitPresentation()");
            int failedBuildGate = buildAndCommit.IndexOf("if (!built ||", System.StringComparison.Ordinal);
            int handoff = buildAndCommit.IndexOf("TryCommitRendererHandoff(", System.StringComparison.Ordinal);
            Assert.That(failedBuildGate, Is.GreaterThanOrEqualTo(0));
            Assert.That(handoff, Is.GreaterThan(failedBuildGate),
                "Stock remains authoritative until the detached candidate has passed its build and source checks.");
            StringAssert.Contains("targetPageResourceLeases = candidatePageResourceLeases", buildAndCommit);

            string retire = ExtractMethod(OwnerSource, "private void RetireCandidate(");
            int materialUnbind = retire.IndexOf(
                "targetMeshRenderer.sharedMaterials = Array.Empty<Material>()",
                System.StringComparison.Ordinal);
            int meshUnbind = retire.IndexOf(
                "targetMeshFilter.sharedMesh = null",
                System.StringComparison.Ordinal);
            int leaseRelease = retire.IndexOf("ReleasePageResourceLeases(targetPageResourceLeases)",
                System.StringComparison.Ordinal);
            Assert.That(materialUnbind, Is.GreaterThanOrEqualTo(0));
            Assert.That(meshUnbind, Is.GreaterThan(materialUnbind));
            Assert.That(leaseRelease, Is.GreaterThan(meshUnbind),
                "Resources are released only after the retiring renderer has stopped referencing them.");
        }

        [Test]
        public void RdbCatalogFailureReportsTheExactIdentityOrPagePredicate()
        {
            StringAssert.Contains("rdb-catalog-entry-miss:{0}:{1}:{2}", AtlasSource);
            StringAssert.Contains("rdb-catalog-contract:", AtlasSource);
            StringAssert.Contains("IsRdbArrayStorageFormatCompatible", AtlasSource);
            StringAssert.Contains("page-texture-format", AtlasSource);
            StringAssert.Contains("page-array-binding", AtlasSource);
        }

        [Test]
        public void RdbArrayStorageFormatConversionIsNarrowAndPreservesSrgbAlphaAndPrecision()
        {
            UnityEngine.Experimental.Rendering.GraphicsFormat argbSrgb =
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetGraphicsFormat(
                    TextureFormat.ARGB32,
                    true);
            UnityEngine.Experimental.Rendering.GraphicsFormat rgbaSrgb =
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetGraphicsFormat(
                    TextureFormat.RGBA32,
                    true);
            UnityEngine.Experimental.Rendering.GraphicsFormat rgbSrgb =
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.GetGraphicsFormat(
                    TextureFormat.RGB24,
                    true);

            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasRules.IsRdbArrayStorageFormatCompatible(
                TextureFormat.ARGB32, argbSrgb, true,
                TextureFormat.RGBA32, rgbaSrgb, true));
            Assert.IsTrue(PortableRuntimeV2CombinedModelsAtlasRules.IsRdbArrayStorageFormatCompatible(
                TextureFormat.RGBA32, rgbaSrgb, true,
                TextureFormat.RGBA32, rgbaSrgb, true));
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasRules.IsRdbArrayStorageFormatCompatible(
                TextureFormat.ARGB32, argbSrgb, true,
                TextureFormat.RGBA32, rgbaSrgb, false));
            Assert.IsFalse(PortableRuntimeV2CombinedModelsAtlasRules.IsRdbArrayStorageFormatCompatible(
                TextureFormat.ARGB32, argbSrgb, true,
                TextureFormat.RGB24, rgbSrgb, true));
        }

        [Test]
        public void ProductionRdbCatalogContainsTheValidatedGlobalDatasetAndFallbacks()
        {
            PortableRuntimeV2CombinedModelsAtlasCatalog catalog =
                Resources.Load<PortableRuntimeV2CombinedModelsAtlasCatalog>(
                    PortableRuntimeV2CombinedModelsAtlasTarget.RdbCatalogResourcePath);
            Assert.IsNotNull(catalog, "The production RDB resource catalog must be present.");
            Assert.AreEqual(PortableRuntimeV2CombinedModelsAtlasCatalog.RdbDatasetId, catalog.DatasetId);
            Assert.AreEqual(44, catalog.PageCount);
            Assert.AreEqual(297, catalog.EntryCount);
            string error;
            Assert.IsTrue(catalog.ValidateRdbCatalog(out error), error);

            HashSet<string> identities = new HashSet<string>(System.StringComparer.Ordinal);
            for (int i = 0; i < catalog.Entries.Count; i++)
            {
                PortableRuntimeV2CombinedModelsAtlasCatalog.Entry entry = catalog.Entries[i];
                identities.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}:{1}:{2}",
                    entry.TextureArchive,
                    entry.TextureRecord,
                    entry.Frame));
            }

            Assert.AreEqual(297, identities.Count);
            Assert.IsFalse(identities.Contains("87:0:0"));
            Assert.IsFalse(identities.Contains("356:0:0"));
            Assert.IsFalse(identities.Contains("356:2:0"));
            Assert.IsFalse(catalog.ValidateCatalog(out error),
                "The exterior validator must retain its unique-slice contract; RDB payload aliases use the RDB validator.");
        }

        private static void CreateHandoffObjects(
            out GameObject source,
            out GameObject target,
            out Mesh sourceMesh,
            out Mesh targetMesh,
            out Material targetMaterial,
            out MeshCollider sourceCollider)
        {
            source = new GameObject("stock-source");
            target = new GameObject("array-target");
            sourceMesh = CreateTriangleMesh("source-mesh");
            targetMesh = CreateTriangleMesh("target-mesh");
            Shader shader = Shader.Find("Sprites/Default");
            Assert.IsNotNull(shader);
            targetMaterial = new Material(shader);
            source.AddComponent<MeshFilter>().sharedMesh = sourceMesh;
            source.AddComponent<MeshRenderer>();
            sourceCollider = source.AddComponent<MeshCollider>();
            sourceCollider.sharedMesh = sourceMesh;
            target.AddComponent<MeshFilter>().sharedMesh = targetMesh;
            MeshRenderer targetRenderer = target.AddComponent<MeshRenderer>();
            targetRenderer.sharedMaterial = targetMaterial;
            targetRenderer.enabled = false;
        }

        private static Mesh CreateTriangleMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2 };
            return mesh;
        }

        private static void DestroyHandoffObjects(
            GameObject source,
            GameObject target,
            Mesh sourceMesh,
            Mesh targetMesh,
            Material targetMaterial)
        {
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(sourceMesh);
            Object.DestroyImmediate(targetMesh);
            Object.DestroyImmediate(targetMaterial);
        }
    }
}
#endif
