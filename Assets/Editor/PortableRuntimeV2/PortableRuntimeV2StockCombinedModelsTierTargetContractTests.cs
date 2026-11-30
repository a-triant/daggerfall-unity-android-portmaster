#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using DaggerfallWorkshop;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StockCombinedModelsTierTargetContractTests
    {
        private GameObject sourceObject;
        private GameObject proxyObject;
        private Mesh sourceMesh;
        private Mesh proxyMesh;
        private Material stockMaterial;
        private int previousLiveProxyCount;
        private uint previousFarCacheRevision;

        [TearDown]
        public void TearDown()
        {
            if (sourceObject != null)
            {
                PortableRuntimeV2StockCombinedModelsTierTarget target =
                    sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
                if (target != null)
                    target.TryRestoreTierOwnership();
            }
            if (sourceObject != null)
                Object.DestroyImmediate(sourceObject);
            if (proxyObject != null)
                Object.DestroyImmediate(proxyObject);
            if (sourceMesh != null)
                Object.DestroyImmediate(sourceMesh);
            if (proxyMesh != null)
                Object.DestroyImmediate(proxyMesh);
            if (stockMaterial != null)
                Object.DestroyImmediate(stockMaterial);
            SetStaticField("liveFarProxyCount", previousLiveProxyCount);
            SetStaticField("farDeviceCacheRevision", previousFarCacheRevision);
            PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, null);
        }

        [SetUp]
        public void SetUp()
        {
            previousLiveProxyCount = GetStaticField<int>("liveFarProxyCount");
            previousFarCacheRevision = GetStaticField<uint>("farDeviceCacheRevision");
            PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, true);
        }

        [Test]
        public void FarProxyCyclesKeepExactlyOneVisibleRendererAndRestoreStockCollider()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetField(target, "farProxyUsesDeviceCache", true);
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshRenderer proxyRenderer = proxyObject.GetComponent<MeshRenderer>();
            MeshCollider sourceCollider = sourceObject.GetComponent<MeshCollider>();

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Near));
            Assert.IsTrue(sourceRenderer.enabled);
            Assert.IsFalse(proxyRenderer.enabled);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid));
            Assert.IsTrue(sourceRenderer.enabled);
            Assert.IsFalse(proxyRenderer.enabled,
                "Near and Mid share the same stock representation until a useful separate Mid exists.");

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsTrue(proxyRenderer.enabled,
                "The source is hidden only after the visible FAR proxy is enabled.");
            Assert.AreEqual(1, (sourceRenderer.enabled ? 1 : 0) + (proxyRenderer.enabled ? 1 : 0));

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid));
            Assert.IsTrue(sourceRenderer.enabled);
            Assert.IsFalse(proxyRenderer.enabled);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsTrue(proxyRenderer.enabled);
            Assert.AreEqual(1, (sourceRenderer.enabled ? 1 : 0) + (proxyRenderer.enabled ? 1 : 0));

            Assert.IsTrue(target.TryRestoreTierOwnership());
            Assert.IsTrue(sourceRenderer.enabled);
            Assert.IsTrue(proxyRenderer == null,
                "The owned FAR child and MeshRenderer must be destroyed on restore.");
            Assert.AreSame(sourceMesh, sourceObject.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreSame(sourceMesh, sourceCollider.sharedMesh);
            Assert.IsTrue(sourceCollider.enabled);
            Assert.AreEqual(previousLiveProxyCount,
                PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount);
            Assert.IsTrue(proxyMesh == null, "The target must destroy its owned generated Mesh on restore.");
        }

        [Test]
        public void FarDisabledKeepsTheStockRendererAndLeavesAnyProxyHidden()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, false);
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshRenderer proxyRenderer = proxyObject.GetComponent<MeshRenderer>();

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsTrue(sourceRenderer.enabled, "FAR OFF must keep the stock renderer visible.");
            Assert.IsFalse(proxyRenderer.enabled, "FAR OFF must never enable a FAR proxy.");
        }

        [Test]
        public void DeviceCacheProvenanceAllowsAValidatedFarProxyToActivate()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshRenderer proxyRenderer = proxyObject.GetComponent<MeshRenderer>();
            SetField(target, "farProxyUsesDeviceCache", true);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsFalse(sourceRenderer.enabled,
                "A proxy already validated and marked as device-cache-owned may replace the stock renderer.");
            Assert.IsTrue(proxyRenderer.enabled);
        }

        [Test]
        public void TurningFarOffAfterDeviceCacheActivationRestoresStockAndReenableRequiresFreshCacheRead()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshCollider sourceCollider = sourceObject.GetComponent<MeshCollider>();
            Mesh stockColliderMesh = sourceCollider.sharedMesh;
            bool stockColliderEnabled = sourceCollider.enabled;
            FieldInfo proxyObjectField = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                "farProxyObject", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo proxyMeshField = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                "farProxyMesh", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(proxyObjectField);
            Assert.IsNotNull(proxyMeshField);
            SetField(target, "farProxyUsesDeviceCache", true);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsTrue(proxyObject.GetComponent<MeshRenderer>().enabled);

            PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, false);
            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsTrue(sourceRenderer.enabled,
                "Turning FAR OFF after activation must restore the original stock renderer immediately.");
            Assert.IsNull(proxyObjectField.GetValue(target),
                "Turning FAR OFF must retire the in-memory proxy so it cannot bypass a later cache read.");
            Assert.IsNull(proxyMeshField.GetValue(target));
            Assert.AreSame(stockColliderMesh, sourceCollider.sharedMesh);
            Assert.AreEqual(stockColliderEnabled, sourceCollider.enabled);

            PortableRuntimeV2DeviceOptimizationSettings.SetEditorOverridesForContractTesting(null, true);
            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsTrue(sourceRenderer.enabled,
                "Re-enabling FAR must keep stock visible until the current device-cache record is revalidated.");
            Assert.IsNull(proxyObjectField.GetValue(target));
            Assert.IsNull(proxyMeshField.GetValue(target));

            MethodInfo build = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "TryBuildFarProxy", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(build);
            build.Invoke(target, null);
            Assert.IsTrue(sourceRenderer.enabled,
                "A missing current cache record after re-enable must continue to use the stock renderer.");
            Assert.IsNull(proxyObjectField.GetValue(target));
            Assert.IsNull(proxyMeshField.GetValue(target));
            Assert.AreSame(stockColliderMesh, sourceCollider.sharedMesh);
            Assert.AreEqual(stockColliderEnabled, sourceCollider.enabled);
        }

        [Test]
        public void MissingDeviceFarCacheKeepsStockRendererVisible()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshRenderer proxyRenderer = proxyObject.GetComponent<MeshRenderer>();
            MethodInfo build = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "TryBuildFarProxy", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(build);

            build.Invoke(target, null);

            Assert.IsTrue(sourceRenderer.enabled,
                "A missing or ineligible device cache must retain the stock renderer.");
            Assert.IsFalse(proxyRenderer.enabled,
                "A legacy/offline proxy must not be substituted when the device cache is rejected.");
            FieldInfo unavailable = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                "farBuildUnavailable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(unavailable);
            Assert.IsTrue((bool)unavailable.GetValue(target));
        }

        [Test]
        public void DeviceCacheMissIsRetriedAfterCacheRevisionChanges()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetField(target, "farProxyObject", null);
            SetField(target, "farProxyRenderer", null);
            SetField(target, "farProxyMesh", null);
            SetField(target, "farBuildUnavailable", true);
            SetField(target, "farBuildUnavailableCacheRevision", GetStaticField<uint>("farDeviceCacheRevision"));
            SetField(target, "lastFarFailure", new PortableRuntimeV2StockCombinedModelsFarFailureReport
            {
                Primary = PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable,
                ReasonMask = 1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.DeviceCacheUnavailable,
            });
            int pendingBefore = PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount;

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.AreEqual(pendingBefore, PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount,
                "A rejected cache must not cause repeated per-frame FAR retries.");
            Assert.IsTrue(sourceObject.GetComponent<MeshRenderer>().enabled,
                "A cache miss continues to show the stock renderer.");

            MethodInfo notifyCacheChanged = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "NotifyFarDeviceCacheMayHaveChanged", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(notifyCacheChanged);
            notifyCacheChanged.Invoke(null, null);
            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.AreEqual(pendingBefore + 1, PortableRuntimeV2StockCombinedModelsTierTarget.PendingFarBuildCount,
                "A new cache revision re-arms exactly one bounded FAR build attempt.");
            Assert.IsTrue(sourceObject.GetComponent<MeshRenderer>().enabled,
                "The stock renderer remains visible until a validated device-cache proxy is published.");
        }

        [Test]
        public void OfflineFarMeshIsRejectedAndSharedMeshSurvivesStockRestore()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            SetField(target, "farProxyMeshOwned", false);
            SetField(target, "farProxyUsesOfflineLod", true);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsTrue(sourceRenderer.enabled,
                "A packaged/offline FAR mesh must not replace the stock renderer without device-cache provenance.");
            Assert.IsTrue(proxyObject == null,
                "The rejected offline proxy object must be removed before any cache candidate is considered.");
            Assert.IsTrue(target.TryRestoreTierOwnership());
            Assert.IsNotNull(proxyMesh, "A shared Resources mesh must survive target teardown.");
            Assert.AreEqual("OwnedFarProxy", proxyMesh.name);
        }

        [Test]
        public void VisibilityLeaseComposesWithCurrentTierAndLeavesGameplayStateUntouched()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetField(target, "farProxyUsesDeviceCache", true);
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            MeshRenderer proxyRenderer = proxyObject.GetComponent<MeshRenderer>();
            MeshCollider sourceCollider = sourceObject.GetComponent<MeshCollider>();
            bool colliderEnabled = sourceCollider.enabled;
            Mesh colliderMesh = sourceCollider.sharedMesh;

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Near));
            Assert.IsTrue(target.TrySetVisibilitySuppressed(true));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsFalse(proxyRenderer.enabled);
            Assert.IsTrue(sourceObject.activeSelf);
            Assert.IsTrue(sourceCollider.enabled);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid));
            Assert.IsFalse(sourceRenderer.enabled,
                "Changing detail while occluded must not expose the stock renderer.");
            Assert.IsTrue(target.TrySetVisibilitySuppressed(false));
            Assert.IsTrue(sourceRenderer.enabled,
                "Releasing visibility must expose the current Mid stock representation.");
            Assert.IsFalse(proxyRenderer.enabled);

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsTrue(proxyRenderer.enabled);
            Assert.IsTrue(target.TrySetVisibilitySuppressed(true));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsFalse(proxyRenderer.enabled,
                "Occlusion must suppress the selected FAR proxy too.");

            Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Mid));
            Assert.IsFalse(sourceRenderer.enabled);
            Assert.IsTrue(target.TrySetVisibilitySuppressed(false));
            Assert.IsTrue(sourceRenderer.enabled,
                "Unoccluding after a tier transition must show the current stock tier.");
            Assert.IsFalse(proxyRenderer.enabled,
                "Unoccluding must not restore a stale FAR representation.");

            Assert.IsTrue(target.TrySetVisibilitySuppressed(true));
            Assert.IsTrue(target.TryRestoreTierOwnership());
            Assert.IsTrue(sourceObject.activeSelf,
                "Visibility ownership must never deactivate the gameplay-bearing block.");
            Assert.AreEqual(colliderEnabled, sourceCollider.enabled);
            Assert.AreSame(colliderMesh, sourceCollider.sharedMesh);
            Assert.IsTrue(sourceRenderer.enabled,
                "Tier-owner release must restore the original stock renderer state.");
        }

        [Test]
        public void VisibilityLeaseRefusesOutOfBandRendererOwnershipChanges()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();

            sourceRenderer.enabled = false;
            Assert.IsFalse(target.TrySetVisibilitySuppressed(true));
            Assert.IsFalse(sourceRenderer.enabled,
                "A conflicting renderer owner must not be overwritten by visibility.");
            Assert.IsFalse(proxyObject.GetComponent<MeshRenderer>().enabled);
        }

        [Test]
        public void ReleasingNearTargetDoesNotDecrementAnotherTargetsLiveProxyCount()
        {
            sourceObject = new GameObject("Near CombinedModels target");
            sourceObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetStaticField("liveFarProxyCount", previousLiveProxyCount + 1);
            MethodInfo release = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                "ReleaseFarProxy", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(release);

            release.Invoke(sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>(), null);

            Assert.AreEqual(previousLiveProxyCount + 1,
                PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount);
        }

        [Test]
        public void SourceMaterialChangeFailsClosedAfterOutOfBandOwnershipConflict()
        {
            CreateTargetAndProxy();
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.GetComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetField(target, "farProxyUsesDeviceCache", true);
            MeshRenderer sourceRenderer = sourceObject.GetComponent<MeshRenderer>();
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            Material externallyInstalledMaterial = new Material(shader);

            try
            {
                Assert.IsTrue(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
                Assert.IsFalse(sourceRenderer.enabled);
                Assert.IsTrue(proxyObject.GetComponent<MeshRenderer>().enabled);

                // A source material mutation bypasses tier ownership checks.
                // The stock climate hook must still make geometry visible and
                // retire the stale proxy before installing its replacement.
                sourceRenderer.sharedMaterial = externallyInstalledMaterial;
                target.BeforeSourceMaterialsChange();

                Assert.IsTrue(sourceRenderer.enabled);
                Assert.AreSame(externallyInstalledMaterial, sourceRenderer.sharedMaterial);
                Assert.IsTrue(proxyObject == null ||
                    !proxyObject.GetComponent<MeshRenderer>().enabled);
                Assert.AreEqual(previousLiveProxyCount,
                    PortableRuntimeV2StockCombinedModelsTierTarget.LiveFarProxyCount);
            }
            finally
            {
                Object.DestroyImmediate(externallyInstalledMaterial);
            }
        }

        [Test]
        public void EligibilityDiagnosticsUseDeterministicPrimaryAndSecondaryReasonsAndKeepStockVisible()
        {
            sourceObject = new GameObject("CombinedModels");
            MeshFilter filter = sourceObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = sourceObject.AddComponent<MeshRenderer>();
            sourceMesh = MakeTriangleMesh("DiagnosticCombinedModels");
            filter.sharedMesh = sourceMesh;
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            stockMaterial = new Material(shader);
            renderer.sharedMaterial = stockMaterial;
            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();

            PortableRuntimeV2StockCombinedModelsFarFailureReport first;
            PortableRuntimeV2StockCombinedModelsFarFailureReport second;
            Bounds bounds;
            PortableRuntimeV2StockCombinedModelsTierTarget.BeginEditorQualification();
            try
            {
                Assert.IsFalse(target.TryBeginTierOwnershipForDiagnostics(out bounds, out first));
                Assert.IsFalse(target.TryBeginTierOwnershipForDiagnostics(out bounds, out second));
            }
            finally
            {
                PortableRuntimeV2StockCombinedModelsTierTarget.EndEditorQualification();
            }

            Assert.AreEqual(
                PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingDaggerfallMesh,
                first.Primary,
                "The primary reason must follow the stable component-check order.");
            Assert.AreEqual(first.Primary, second.Primary);
            Assert.AreEqual(first.ReasonMask, second.ReasonMask);
            Assert.IsTrue(first.HasReason(
                PortableRuntimeV2StockCombinedModelsFarFailureReason.MissingDaggerfallMesh));
            Assert.IsTrue(first.HasReason(
                PortableRuntimeV2StockCombinedModelsFarFailureReason.TextureKeyCountMismatch));
            Assert.IsTrue(renderer.enabled,
                "An eligibility diagnostic failure must preserve stock visual authority.");
            Assert.IsFalse(target.TryApplyTier(PortableRuntimeV2ScreenSpaceTier.Far));
            Assert.IsTrue(renderer.enabled);
        }

        [Test]
        public void FarFailureDiagnosticsAreStructuredAndDoNotAddPerTargetHotPathLogs()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs"));

            StringAssert.Contains("public enum PortableRuntimeV2StockCombinedModelsFarFailureReason", source);
            StringAssert.Contains("public struct PortableRuntimeV2StockCombinedModelsFarFailureReport", source);
            StringAssert.Contains("public PortableRuntimeV2StockCombinedModelsFarFailureReport LastFarFailure", source);
            StringAssert.DoesNotContain("Debug.Log(", source);
            StringAssert.DoesNotContain("Debug.LogWarning(", source);
            StringAssert.DoesNotContain("Debug.LogError(", source);
        }

        [Test]
        public void RepeatedMaterialChangesCoalesceThePendingRegistrationCallback()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2StockCombinedModelsTierTarget.cs"))
                .Replace("\r\n", "\n");
            const string methodStartText = "private void ScheduleRegistrationAfterLayoutFrame()";
            int methodStart = source.IndexOf(methodStartText, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0);
            int bodyStart = source.IndexOf('{', methodStart);
            int methodEnd = source.IndexOf("\n        public bool TryBeginTierOwnership(", bodyStart,
                System.StringComparison.Ordinal);
            Assert.Greater(bodyStart, methodStart);
            Assert.Greater(methodEnd, bodyStart);

            string schedulingBody = source.Substring(bodyStart, methodEnd - bodyStart);
            int pendingRoutineCheck = schedulingBody.IndexOf(
                "if (registrationRoutine != null)", System.StringComparison.Ordinal);
            int coalescedTrace = schedulingBody.IndexOf(
                "RecordTierRegistrationTrace(\"registration-schedule-coalesced\")",
                System.StringComparison.Ordinal);
            int pendingRoutineReturn = schedulingBody.IndexOf(
                "return;", pendingRoutineCheck, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(pendingRoutineCheck, 0,
                "Repeated material changes must detect the already-pending registration coroutine.");
            Assert.GreaterOrEqual(coalescedTrace, pendingRoutineCheck,
                "Repeated material changes must retain the existing registration coroutine.");
            Assert.Greater(pendingRoutineReturn, coalescedTrace,
                "A coalesced callback must return without replacing the pending coroutine.");
            StringAssert.DoesNotContain("StopCoroutine(registrationRoutine)", schedulingBody,
                "Repeated material callbacks must not starve manager queue insertion.");
        }

        [Test]
        public void ActualManrasEmissionWindowSlotsPermitOnlyTheNarrowGenericFarFallback()
        {
            PortableRuntimeV2ExteriorFarPartialLodCatalog catalog =
                Resources.Load<PortableRuntimeV2ExteriorFarPartialLodCatalog>(
                    PortableRuntimeV2ExteriorFarPartialLodCatalog.ResourcesPath);
            Assert.IsNotNull(catalog, "The accepted partial FAR catalog must be present in Resources.");
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            Texture2D albedo = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            albedo.SetPixel(0, 0, Color.gray);
            albedo.Apply(false, false);
            List<Material> createdMaterials = new List<Material>();

            try
            {
                MethodInfo validator = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetMethod(
                    "IsSafeGenericFarWindowEmissionFailureSet",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(validator);
                int testedEntries = 0;

                foreach (PortableRuntimeV2ExteriorFarPartialLodCatalog.Entry entry in catalog.Entries)
                {
                    if (entry == null || entry.BlockName != "MANRAS00.RMB")
                        continue;

                    string[] keywordSignatures = entry.SourceMaterialKeywordSignatures;
                    string[] materialNames = entry.SourceMaterialNames;
                    Color[] emissionColors = entry.SourceMaterialEmissionColors;
                    int[] textureKeys = entry.SourceDefaultTextureKeys;
                    byte[] slotKinds = entry.SourceSlotKinds;
                    Assert.AreEqual(entry.SourceSubmeshCount, keywordSignatures.Length);
                    Assert.AreEqual(entry.SourceSubmeshCount, materialNames.Length);
                    Assert.AreEqual(entry.SourceSubmeshCount, emissionColors.Length);
                    Assert.AreEqual(entry.SourceSubmeshCount, textureKeys.Length);
                    Assert.AreEqual(entry.SourceSubmeshCount, slotKinds.Length);

                    List<int> emissionSlots = new List<int>();
                    ulong failureSlots = 0;
                    List<Material> materials = new List<Material>(entry.SourceSubmeshCount);
                    for (int slot = 0; slot < entry.SourceSubmeshCount; slot++)
                    {
                        Material material = new Material(shader);
                        createdMaterials.Add(material);
                        material.name = materialNames[slot];
                        if (material.HasProperty("_MainTex"))
                            material.SetTexture("_MainTex", albedo);
                        if (material.HasProperty("_EmissionColor"))
                            material.SetColor("_EmissionColor", emissionColors[slot]);
                        if (keywordSignatures[slot] == "_EMISSION")
                        {
                            material.EnableKeyword("_EMISSION");
                            emissionSlots.Add(slot);
                            failureSlots |= 1UL << slot;
                            Assert.AreEqual((byte)(PortableRuntimeV2ExteriorFarPartialSlotKind.DynamicWindow |
                                PortableRuntimeV2ExteriorFarPartialSlotKind.Emissive),
                                slotKinds[slot], "The catalog must classify every actual emissive slot.");
                        }
                        materials.Add(material);
                    }

                    CollectionAssert.AreEqual(new[] { 3, 7, 14, 18 }, emissionSlots,
                        "The live MANRAS00 source failure is pinned to its four reported _EMISSION slots.");
                    PortableRuntimeV2StockCombinedModelsFarFailureReport report =
                        new PortableRuntimeV2StockCombinedModelsFarFailureReport
                        {
                            Primary = PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords,
                            SlotIndex = 3,
                            FailureSlotMask = failureSlots,
                            ReasonMask =
                                (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedMaterialKeywords) |
                                (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.Emission) |
                                (1UL << (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.DynamicWindow),
                        };

                    object[] arguments =
                    {
                        report, materials, textureKeys, entry.Climate, entry.Season,
                    };
                    Assert.IsTrue((bool)validator.Invoke(null, arguments),
                        "Only the actual classified MANRAS00 _EMISSION windows qualify for no-glow generic FAR.");

                    foreach (int slot in emissionSlots)
                        materials[slot].SetColor("_EmissionColor", Color.black);
                    Assert.IsTrue((bool)validator.Invoke(null, arguments),
                        "Disabled stock windows retain _EMISSION with black color and must qualify for the same no-glow FAR policy.");
                    materials[3].SetColor("_EmissionColor", new Color(float.NaN, 0f, 0f));
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "Non-finite window material data must retain Stock fallback.");
                    foreach (int slot in emissionSlots)
                        materials[slot].SetColor("_EmissionColor", emissionColors[slot]);

                    report.ReasonMask |= 1UL <<
                        (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedShader;
                    arguments[0] = report;
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "An unrelated material failure must retain exact Stock fallback.");

                    report.ReasonMask &= ~(1UL <<
                        (int)PortableRuntimeV2StockCombinedModelsFarFailureReason.UnsupportedShader);
                    string validWindowMaterialName = materials[3].name;
                    materials[3].name = "mismatched window material identity";
                    arguments[0] = report;
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "A source material identity mismatch must retain exact Stock fallback.");
                    materials[3].name = validWindowMaterialName;

                    materials[3].EnableKeyword("_ALPHATEST_ON");
                    arguments[0] = report;
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "A second material keyword must remain unsupported.");

                    materials[3].DisableKeyword("_ALPHATEST_ON");
                    materials[0].SetColor("_EmissionColor", Color.white);
                    materials[0].EnableKeyword("_EMISSION");
                    report.FailureSlotMask |= 1UL;
                    arguments[0] = report;
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "An emissive non-window slot must retain exact Stock fallback.");

                    materials[0].DisableKeyword("_EMISSION");
                    report.FailureSlotMask = failureSlots | (1UL << 63);
                    arguments[0] = report;
                    Assert.IsFalse((bool)validator.Invoke(null, arguments),
                        "A source-level identity or geometry failure must retain exact Stock fallback.");

                    testedEntries++;
                }

                Assert.GreaterOrEqual(testedEntries, 2,
                    "Both accepted MANRAS00 window-style catalog entries must cover the real source case.");
            }
            finally
            {
                for (int i = 0; i < createdMaterials.Count; i++)
                    if (createdMaterials[i] != null)
                        Object.DestroyImmediate(createdMaterials[i]);
                Object.DestroyImmediate(albedo);
            }
        }

        [Test]
        public void FarRepresentativeColorAveragesEncodedSamplesInTheActiveColorSpace()
        {
            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator linear =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(ColorSpace.Linear);
            linear.Add(128, 128, 128);
            Color32 linearAverage;
            Assert.IsTrue(linear.TryGetAverage(out linearAverage));
            Assert.That(linearAverage.r, Is.InRange(54, 56));
            Assert.That(((Color)linearAverage).gamma.r, Is.EqualTo(128f / 255f).Within(0.01f),
                "The linear vertex value must reconstruct the original sRGB sample after output encoding.");

            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator gamma =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(ColorSpace.Gamma);
            gamma.Add(128, 128, 128);
            Color32 gammaAverage;
            Assert.IsTrue(gamma.TryGetAverage(out gammaAverage));
            Assert.AreEqual((byte)128, gammaAverage.r,
                "Gamma workflow must retain its existing encoded-color contract.");

            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator mixed =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(ColorSpace.Linear);
            mixed.Add(0, 0, 0);
            mixed.Add(128, 128, 128);
            Color32 linearMean;
            Assert.IsTrue(mixed.TryGetAverage(out linearMean));
            Assert.That(linearMean.r, Is.InRange(27, 29),
                "Samples must be decoded before averaging; averaging encoded bytes would produce 64.");

            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator repeated =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(ColorSpace.Linear);
            repeated.Add(0, 0, 0);
            repeated.Add(128, 128, 128);
            Color32 repeatedMean;
            Assert.IsTrue(repeated.TryGetAverage(out repeatedMean));
            Assert.AreEqual(linearMean, repeatedMean,
                "The same ordered samples must produce a deterministic representative color.");
        }

        [Test]
        public void FarRepresentativeColorDecodesMaterialTintOnceAndPreservesOpaqueAlpha()
        {
            PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator linear =
                new PortableRuntimeV2ExteriorFarProxyColor.AverageAccumulator(ColorSpace.Linear);
            linear.Add(128, 128, 128);
            Color32 linearAverage;
            Assert.IsTrue(linear.TryGetAverage(out linearAverage));

            Color32 tintedLinear = PortableRuntimeV2ExteriorFarProxyColor.ApplyMaterialTint(
                linearAverage, new Color(0.5f, 0.5f, 0.5f, 1f), ColorSpace.Linear);
            Assert.That(tintedLinear.r, Is.InRange(11, 13),
                "The sRGB tint must be decoded once before multiplying linear RGB.");
            Assert.AreEqual((byte)255, tintedLinear.a);

            Color32 tintedGamma = PortableRuntimeV2ExteriorFarProxyColor.ApplyMaterialTint(
                new Color32(128, 128, 128, 255),
                new Color(0.5f, 0.5f, 0.5f, 1f), ColorSpace.Gamma);
            Assert.That(tintedGamma.r, Is.InRange(63, 65));
            Assert.AreEqual((byte)255, tintedGamma.a);
        }

        [Test]
        public void FarShaderRemainsOpaqueSinglePassAndTextureFree()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string shader = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Shaders/PortableRuntimeV2RK3326ExteriorFarProxy.shader"));
            StringAssert.Contains("\"RenderType\" = \"Opaque\"", shader);
            StringAssert.Contains("Blend Off", shader);
            StringAssert.DoesNotContain("sampler2D", shader);
            StringAssert.DoesNotContain("tex2D(", shader);

            int passCount = 0;
            int cursor = 0;
            while ((cursor = shader.IndexOf("\n        Pass", cursor, System.StringComparison.Ordinal)) >= 0)
            {
                passCount++;
                cursor += 9;
            }
            Assert.AreEqual(1, passCount);
        }

        private void CreateTargetAndProxy()
        {
            sourceObject = new GameObject("CombinedModels");
            sourceObject.AddComponent<MeshFilter>();
            MeshRenderer sourceRenderer = sourceObject.AddComponent<MeshRenderer>();
            sourceObject.AddComponent<DaggerfallMesh>();
            MeshCollider collider = sourceObject.AddComponent<MeshCollider>();
            sourceMesh = MakeTriangleMesh("StockCombinedModels");
            proxyMesh = MakeTriangleMesh("OwnedFarProxy");
            sourceObject.GetComponent<MeshFilter>().sharedMesh = sourceMesh;
            collider.sharedMesh = sourceMesh;
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            stockMaterial = new Material(shader);
            sourceRenderer.sharedMaterial = stockMaterial;

            proxyObject = new GameObject("FAR proxy");
            proxyObject.transform.SetParent(sourceObject.transform, false);
            proxyObject.AddComponent<MeshFilter>().sharedMesh = proxyMesh;
            MeshRenderer proxyRenderer = proxyObject.AddComponent<MeshRenderer>();
            proxyRenderer.sharedMaterial = stockMaterial;
            proxyRenderer.enabled = false;

            PortableRuntimeV2StockCombinedModelsTierTarget target =
                sourceObject.AddComponent<PortableRuntimeV2StockCombinedModelsTierTarget>();
            SetField(target, "sourceRenderer", sourceRenderer);
            SetField(target, "sourceFilter", sourceObject.GetComponent<MeshFilter>());
            SetField(target, "sourceMesh", sourceMesh);
            SetField(target, "originalMaterials", new[] { stockMaterial });
            SetField(target, "farProxyObject", proxyObject);
            SetField(target, "farProxyRenderer", proxyRenderer);
            SetField(target, "farProxyMesh", proxyMesh);
            SetField(target, "farProxyMeshOwned", true);
            SetField(target, "hasOwnership", true);
            SetField(target, "expectedSourceEnabled", true);
            SetField(target, "expectedFarEnabled", false);
            SetField(target, "farProxyCounted", true);
            SetStaticField("liveFarProxyCount", previousLiveProxyCount + 1);
        }

        private static Mesh MakeTriangleMesh(string name)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static T GetStaticField<T>(string name)
        {
            FieldInfo field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (T)field.GetValue(null);
        }

        private static void SetStaticField(string name, object value)
        {
            FieldInfo field = typeof(PortableRuntimeV2StockCombinedModelsTierTarget).GetField(
                name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(null, value);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(
                name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(target, value);
        }
    }
}
#endif
