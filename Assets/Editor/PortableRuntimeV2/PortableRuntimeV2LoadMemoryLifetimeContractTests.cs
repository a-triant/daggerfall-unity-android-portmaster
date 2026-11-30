#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2LoadMemoryLifetimeContractTests
    {
        [Test]
        public void ForcedUnusedAssetCollectionPublishesBarrierBeforeScheduling()
        {
            string source = ReadSource("Assets/Scripts/Internal/DaggerfallGC.cs");
            int request = source.IndexOf(
                "private static void ForcedUnloadUnusedAssets()",
                StringComparison.Ordinal);
            int flag = source.IndexOf("isUnloadingAssets = true;", request, StringComparison.Ordinal);
            int schedule = source.IndexOf(
                "CoroutineManager.Instance.StartCoroutine(ForcedUnloadUnusedAssets_Coroutine());",
                request,
                StringComparison.Ordinal);

            Assert.GreaterOrEqual(request, 0);
            Assert.Greater(flag, request);
            Assert.Greater(schedule, flag);
            StringAssert.Contains(
                "public static bool IsUnloadingAssets { get { return isUnloadingAssets; } }",
                source);
        }

        [Test]
        public void InitialWorldAllocationWaitsForUnusedAssetCollection()
        {
            string source = ReadSource("Assets/Scripts/Terrain/StreamingWorld.cs");
            int barrier = source.IndexOf(
                "if (DaggerfallGC.IsUnloadingAssets && init)",
                StringComparison.Ordinal);
            int updateWorld = source.IndexOf("UpdateWorld();", barrier, StringComparison.Ordinal);
            int initPlayerTerrain = source.IndexOf("InitPlayerTerrain();", barrier, StringComparison.Ordinal);

            Assert.GreaterOrEqual(barrier, 0);
            Assert.Greater(updateWorld, barrier);
            Assert.Greater(initPlayerTerrain, barrier);
            StringAssert.Contains(
                "DaggerfallGC.ThrottledUnloadUnusedAssets(true, true, 1);",
                source);
        }

        private static string ReadSource(string relativePath)
        {
            string projectRoot = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
            return File.ReadAllText(Path.Combine(
                projectRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
#endif
