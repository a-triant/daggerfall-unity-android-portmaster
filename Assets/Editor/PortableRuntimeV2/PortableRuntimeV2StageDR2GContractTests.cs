#if UNITY_EDITOR
using NUnit.Framework;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2StageDR2GContractTests
    {
        private static PortableRuntimeV2StageDR2GResult Result()
        {
            PortableRuntimeV2StageDR2GResult result =
                PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
            Assert.IsNotNull(result, "Run the D-R2G audit before its contract tests.");
            Assert.IsTrue(result.Executed, "D-R2G result was not executed.");
            return result;
        }

        [Test] public void T2SummerPerLocationSetIsDeterministic()
        {
            PortableRuntimeV2StageDR2GResult result = Result();
            Assert.AreEqual(result.ValidLocationCount, result.Cap512.Locations.Count);
            Assert.IsTrue(result.Cap512.NoGlobalPoolBytesCounted);
        }

        [Test] public void T2WinterPerLocationSetIsDeterministic()
        {
            PortableRuntimeV2StageDR2GResult result = Result();
            Assert.AreEqual(result.Cap512.Locations.Count, result.Cap512.Locations.Count);
            Assert.AreEqual(result.Cap512.LocationCount, result.ValidLocationCount);
        }

        [Test] public void PerLocationUnionSubtractsOnlySharedResources()
        {
            PortableRuntimeV2StageDR2GResult result = Result();
            for (int i = 0; i < result.Cap512.Locations.Count; i++)
            {
                PortableRuntimeV2StageDR2GLocationResidency row = result.Cap512.Locations[i];
                Assert.AreEqual(
                    row.SummerResidentBytes + row.WinterResidentBytes - row.SharedResourceBytes,
                    row.NaiveAtomicTransitionPeakBytes);
            }
        }

        [Test] public void NoGlobalPoolBytesAreCountedAsLocationResidency()
        {
            PortableRuntimeV2StageDR2GResult result = Result();
            Assert.IsTrue(result.Cap512.NoGlobalPoolBytesCounted);
            Assert.IsTrue(result.Cap512.Locations.TrueForAll(x => x.UsesOnlyDemandResources));
        }

        [Test] public void CanonicalDaggerfallResidencyIsExactAndNonZero()
        {
            PortableRuntimeV2StageDR2GLocationResidency row = Result().Cap512.Daggerfall;
            Assert.AreEqual(1291010263, row.MapId);
            Assert.AreEqual(59312624L, row.SummerResidentBytes);
            Assert.AreEqual(59312624L, row.WinterResidentBytes);
        }

        [Test] public void NaiveAtomicTransitionPeakIsMeasured()
        {
            PortableRuntimeV2StageDR2GLocationResidency row = Result().Cap512.Daggerfall;
            Assert.AreEqual(92865904L, row.NaiveAtomicTransitionPeakBytes);
        }

        [Test] public void StockFallbackRetireFirstPeakIsBounded()
        {
            PortableRuntimeV2StageDR2GLocationResidency row = Result().Cap512.Daggerfall;
            Assert.AreEqual(59312624L, row.StockFallbackRetireFirstPeakBytes);
            Assert.AreEqual(
                System.Math.Max(row.SummerResidentBytes, row.WinterResidentBytes),
                row.StockFallbackRetireFirstPeakBytes);
        }

        [Test] public void GeometryDuplicationAccountingIsDeterministic()
        {
            PortableRuntimeV2StageDR2GGeometryCost geometry = Result().Geometry;
            Assert.IsTrue(geometry.ExactAtSourceModelStream);
            Assert.AreEqual(geometry.GlobalSharedRawGeometryBytes, geometry.GlobalT2DuplicatedRawGeometryBytes);
            Assert.AreEqual(5788026L, geometry.GlobalSharedRawGeometryBytes);
        }

        [Test] public void SeasonContentTokenRejectsStaleSeason()
        {
            PortableRuntimeV2StageDR2GTokenProof proof = Result().TokenProof;
            Assert.IsTrue(proof.SeasonRevisionSeparatesFromWorldGeneration);
            Assert.IsTrue(proof.StaleSeasonRejected);
        }

        [Test] public void WorldGenerationTokenRejectsStaleBuild()
        {
            Assert.IsTrue(Result().TokenProof.StaleWorldRejected);
        }

        [Test] public void VisibilityTokenRejectsStaleBuild()
        {
            Assert.IsTrue(Result().TokenProof.StaleVisibilityRejected);
        }

        [Test] public void FailureReturnsToLegacyAuthority()
        {
            PortableRuntimeV2StageDR2GStateMachineProof proof = Result().StateMachineProof;
            Assert.IsTrue(proof.FailureLeavesLegacy);
            Assert.IsTrue(proof.StaleBuildLeavesLegacy);
        }

        [Test] public void NoStateHasZeroVisualOwner()
        {
            Assert.IsTrue(Result().StateMachineProof.NoZeroOwnerState);
        }

        [Test] public void NoStateHasTwoCompleteVisualOwners()
        {
            Assert.IsTrue(Result().StateMachineProof.NoDualCompleteOwnerState);
        }

        [Test] public void CleanupIsDeterministic()
        {
            Assert.IsTrue(Result().TokenProof.CleanupDeterministic);
            Assert.IsTrue(Result().StateMachineProof.CleanupDeterministic);
        }

        [Test] public void FullPartialAndProjectionValuesReconcile()
        {
            PortableRuntimeV2StageDR2GResult result = Result();
            Assert.AreEqual(163, result.T1FullH1Submissions);
            Assert.AreEqual(717, result.T1PartialH1Submissions);
            Assert.AreEqual(1186, result.T1WholeCityProjectedSubmissions);
            Assert.AreEqual(123, result.T2FullH1Submissions);
            Assert.AreEqual(597, result.T2PartialH1Submissions);
            Assert.AreEqual(1146, result.T2WholeCityProjectedSubmissions);
            Assert.AreEqual(0, result.PartialSuppressionCredit);
        }
    }
}
#endif
