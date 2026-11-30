#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public sealed class PortableRuntimeV2StageDR5BContentEpochContractTests
    {
        [Test]
        public void NewOwnerStartsInvalid()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            Assert.IsFalse(owner.HasObservedContent);
            Assert.AreEqual(0UL, owner.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Unknown, owner.CurrentSeason);
        }

        [Test]
        public void FirstValidWinterObservationCreatesRevisionOne()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            Assert.IsTrue(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.Winter, owner.CurrentSeason);
        }

        [Test]
        public void RepeatedWinterObservationDoesNotAdvance()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
            Assert.IsFalse(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void WinterToSummerAdvancesExactlyOnce()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
            Assert.IsTrue(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective));
            Assert.AreEqual(2UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void SpringSummerFallCollapseToSummerEffective()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            Assert.IsTrue(owner.ObserveMonth(2, out _));
            for (int month = 3; month <= 10; month++)
                Assert.IsFalse(owner.ObserveMonth(month, out _));
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective, owner.CurrentSeason);
        }

        [Test]
        public void SummerToWinterAdvancesExactlyOnce()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveMonth(5, out _);
            Assert.IsTrue(owner.ObserveMonth(11, out _));
            Assert.AreEqual(2UL, owner.CurrentRevision.Value);
            Assert.IsFalse(owner.ObserveMonth(0, out _));
            Assert.AreEqual(2UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void ManagerConstructionDoesNotCreateOrResetTheSharedTracker()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
            using (PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(new EmptyProvider()))
            {
                Assert.AreEqual(1UL, owner.CurrentRevision.Value);
            }
            StringAssert.DoesNotContain(
                "new PortableRuntimeV2ExteriorVisualContentTracker",
                ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs"));
        }

        [Test]
        public void ManagerDisposeDoesNotResetTheSharedRevision()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorShadowManager manager =
                new PortableRuntimeV2ExteriorShadowManager(new EmptyProvider());
            manager.RetireAll();
            manager.Dispose();
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
            Assert.AreEqual(PortableRuntimeV2ExteriorSeason.SummerEffective, owner.CurrentSeason);
        }

        [Test]
        public void MultipleConsumersCaptureTheSameContentRevision()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
            PortableRuntimeV2ExteriorVisualContentToken first = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
            PortableRuntimeV2ExteriorVisualContentToken second = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(2), new VisibilityRevision(3)));
            Assert.AreEqual(first.ContentRevision, second.ContentRevision);
            Assert.AreEqual(first.EffectiveSeason, second.EffectiveSeason);
            Assert.AreEqual(1UL, second.ContentRevision.Value);
        }

        [Test]
        public void OneEffectiveTransitionNotifiesAllConsumersOnce()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            int firstConsumerNotifications = 0;
            int secondConsumerNotifications = 0;
            owner.ContentChanged += change => firstConsumerNotifications++;
            owner.ContentChanged += change => secondConsumerNotifications++;

            Assert.IsTrue(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.IsFalse(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.AreEqual(1, firstConsumerNotifications);
            Assert.AreEqual(1, secondConsumerNotifications);

            Assert.IsTrue(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective));
            Assert.AreEqual(2, firstConsumerNotifications);
            Assert.AreEqual(2, secondConsumerNotifications);
            Assert.AreEqual(2UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void WorldGenerationChangeDoesNotAdvanceContentRevision()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter);
            PortableRuntimeV2ExteriorVisualContentToken first = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
            PortableRuntimeV2ExteriorVisualContentToken second = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(2), new VisibilityRevision(2)));
            Assert.AreEqual(first.ContentRevision, second.ContentRevision);
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void VisibilityChangeDoesNotAdvanceContentRevision()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken first = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)));
            PortableRuntimeV2ExteriorVisualContentToken second = owner.Capture(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(2)));
            Assert.AreEqual(first.ContentRevision, second.ContentRevision);
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);
        }

        [Test]
        public void D3ACurrentLiveBuildReadsTheSharedOwner()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("PortableRuntimeV2ExteriorVisualContentAuthority.Capture", source);
            StringAssert.Contains("token.ContentRevision.Value != target.ExteriorVisualContentRevision", source);
            StringAssert.Contains("validation.ExteriorVisualContentRevision = currentContentToken.ContentRevision.Value", source);
            StringAssert.DoesNotContain("new PortableRuntimeV2ExteriorVisualContentTracker", source);
        }

        [Test]
        public void PreparedPayloadRetainsTheManagerSharedToken()
        {
            string adapter = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3AEditorAdapter.cs");
            string manager = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs");
            StringAssert.Contains("Token = token", adapter);
            StringAssert.Contains("payload.Token.HasSameWorldAndContentEpoch(request.Token)", manager);
            StringAssert.Contains("PortableRuntimeV2ExteriorVisualContentAuthority.Capture", manager);
        }

        [Test]
        public void PacketRetainsThePreparedSharedToken()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorSubmissionPacket.cs");
            StringAssert.Contains("Token = payload.Token", source);
            StringAssert.Contains("ExteriorVisualContentRevision = payload.Token.ContentRevision", source);
        }

        [Test]
        public void D5ACurrentTargetCarriesTheSameContentToken()
        {
            string source = ReadSource(
                "Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR3CLiveShadowHarness.cs");
            StringAssert.Contains("EnsureCurrentExteriorContentObserved", source);
            StringAssert.Contains("validation.ExteriorVisualContentRevision = currentContentToken.ContentRevision.Value", source);
            StringAssert.Contains("snapshot.ExteriorVisualContentRevision = diagnosticTarget.ExteriorVisualContentRevision", source);
        }

        [Test]
        public void RepeatedEnsureReportsReadinessAfterSameSeasonNoOp()
        {
            PortableRuntimeV2ExteriorVisualContentStateOwner owner =
                new PortableRuntimeV2ExteriorVisualContentStateOwner();
            Assert.IsTrue(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.IsFalse(owner.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.Winter));
            Assert.IsTrue(owner.HasObservedContent);
            Assert.AreEqual(1UL, owner.CurrentRevision.Value);

            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            int start = source.IndexOf(
                "public bool EnsureCurrentExteriorContentObserved(out string error)",
                StringComparison.Ordinal);
            int end = source.IndexOf(
                "public PortableRuntimeV2ExteriorVisualContentToken Capture(",
                start,
                StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            Assert.Greater(end, start);
            string method = source.Substring(start, end - start);
            StringAssert.Contains("ObserveMonth(dfUnity.WorldTime.Now.Month, out error);", method);
            StringAssert.Contains("if (!HasObservedContent)", method);
            StringAssert.Contains("return true;", method);
            StringAssert.DoesNotContain(
                "return ObserveMonth(dfUnity.WorldTime.Now.Month, out error);",
                method);
        }

        [Test]
        public void D5ARejectsAnUninitializedContentRevision()
        {
            PortableRuntimeV2ExteriorVisualContentToken token = MakeToken(
                PortableRuntimeV2ExteriorSeason.Winter,
                0);
            Assert.IsFalse(token.IsValid);
            StringAssert.Contains(
                "snapshot.ExteriorVisualContentRevision == 0",
                ReadSource("Assets/Editor/PortableRuntimeV2/PortableRuntimeV2StageDR5AEditorBridge.cs"));
        }

        [Test]
        public void StaleContentRevisionIsNotTheCurrentEpoch()
        {
            PortableRuntimeV2ExteriorVisualContentToken current = MakeToken(
                PortableRuntimeV2ExteriorSeason.Winter,
                2);
            PortableRuntimeV2ExteriorVisualContentToken stale = MakeToken(
                PortableRuntimeV2ExteriorSeason.Winter,
                1);
            Assert.IsFalse(current.HasSameWorldAndContentEpoch(stale));
        }

        [Test]
        public void EffectiveSeasonMismatchIsNotTheCurrentEpoch()
        {
            PortableRuntimeV2ExteriorVisualContentToken winter = MakeToken(
                PortableRuntimeV2ExteriorSeason.Winter,
                2);
            PortableRuntimeV2ExteriorVisualContentToken summer = MakeToken(
                PortableRuntimeV2ExteriorSeason.SummerEffective,
                2);
            Assert.IsFalse(winter.HasSameWorldAndContentEpoch(summer));
        }

        [Test]
        public void ContentInitializationHasNoGraphicsOrOwnershipAllocation()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            string[] forbidden =
            {
                "new Mesh",
                "new Texture2D",
                "new Material",
                "new GameObject",
                "new Renderer",
                "PortableRuntimeV2Ownership",
                ".Acquire("
            };
            for (int i = 0; i < forbidden.Length; i++)
                StringAssert.DoesNotContain(forbidden[i], source);
        }

        [Test]
        public void ProductionContentOwnerHasNoUnityEditorDependency()
        {
            StringAssert.DoesNotContain(
                "UnityEditor",
                ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs"));
            StringAssert.DoesNotContain(
                "UnityEditor",
                ReadSource("Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs"));
        }

        [Test]
        public void ContentOwnerHasNoPersistencePath()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            StringAssert.DoesNotContain("SessionState", source);
            StringAssert.DoesNotContain("PlayerPrefs", source);
            StringAssert.DoesNotContain("File.", source);
            StringAssert.DoesNotContain("FileStream", source);
        }

        [Test]
        public void ContentOwnerHasNoPerFramePolling()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            StringAssert.DoesNotContain("Update(", source);
            StringAssert.DoesNotContain("InvokeRepeating", source);
            StringAssert.DoesNotContain("StartCoroutine", source);
        }

        [Test]
        public void WorldTimeHasExactlyOneProductionContentObserver()
        {
            string owner = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            string manager = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorShadowManager.cs");
            string lifecycle = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2LifecycleObserver.cs");
            Assert.AreEqual(1, Count(owner, "WorldTime.OnNewMonth +="));
            Assert.AreEqual(1, Count(owner, "WorldTime.OnNewMonth -="));
            StringAssert.DoesNotContain("WorldTime.OnNewMonth", manager);
            StringAssert.DoesNotContain("WorldTime.OnNewMonth", lifecycle);
        }

        [Test]
        public void ProductionHasOnlyOneContentTrackerConstruction()
        {
            int constructionCount = 0;
            string[] files = Directory.GetFiles(
                Path.Combine(ProjectRoot(), "Assets", "Scripts", "PortableRuntimeV2"),
                "*.cs",
                SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
                constructionCount += Count(File.ReadAllText(files[i]),
                    "new PortableRuntimeV2ExteriorVisualContentTracker");
            Assert.AreEqual(1, constructionCount);
        }

        [Test]
        public void LifecycleObserverInitializesTheOwnerAtNaturalBoundaries()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2LifecycleObserver.cs");
            Assert.AreEqual(4, Count(source, "EnsureExteriorContentObserved();"));
            StringAssert.Contains("DaggerfallUnity_OnReady", source);
            StringAssert.Contains("StreamingWorld_OnReady", source);
            StringAssert.Contains("SaveLoadCompleted", source);
        }

        [Test]
        public void RuntimeResetDoesNotPersistTheContentEpoch()
        {
            string source = ReadSource(
                "Assets/Scripts/PortableRuntimeV2/PortableRuntimeV2ExteriorVisualContentAuthority.cs");
            StringAssert.Contains("SubsystemRegistration", source);
            StringAssert.Contains("owner = new PortableRuntimeV2ExteriorVisualContentStateOwner()", source);
            StringAssert.Contains("owner.StopObservation()", source);
        }

        private static PortableRuntimeV2ExteriorVisualContentToken MakeToken(
            PortableRuntimeV2ExteriorSeason season,
            ulong revision)
        {
            return new PortableRuntimeV2ExteriorVisualContentToken(
                new PortableRuntimeV2GenerationToken(new WorldGenerationId(1), new VisibilityRevision(1)),
                season,
                new PortableRuntimeV2ExteriorVisualContentRevision(revision));
        }

        private static string ProjectRoot()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }

        private static string ReadSource(string relativePath)
        {
            return File.ReadAllText(Path.Combine(
                ProjectRoot(),
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static int Count(string source, string value)
        {
            int count = 0;
            int offset = 0;
            while (true)
            {
                int index = source.IndexOf(value, offset, StringComparison.Ordinal);
                if (index < 0)
                    return count;
                count++;
                offset = index + value.Length;
            }
        }

        private sealed class EmptyProvider : IPortableRuntimeV2ExteriorH1PreparedPayloadProvider
        {
            public bool TryGetPreparedPayload(
                PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
                out PortableRuntimeV2ExteriorH1PreparedPayload payload,
                out string error)
            {
                payload = null;
                error = "No test payload is expected.";
                return false;
            }
        }
    }
}
#endif
