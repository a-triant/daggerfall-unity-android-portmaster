using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2ExteriorSourceCensusContractTests
    {
        [Test]
        public void EnumeratesSubrecordObjectsAndMiscPropsWithDistinctLocatorsAndIds()
        {
            DFBlock block = MakeBlock();
            PortableRuntimeV2ExteriorSourceCensusContext context = MakeContext();
            FakeClassifier classifier = new FakeClassifier();
            classifier.Set(100, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
            classifier.Set(101, PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback);
            classifier.Set(102, PortableRuntimeV2ExteriorSourceClassification.Incomplete);

            PortableRuntimeV2ExteriorSourceCensusResult result =
                PortableRuntimeV2ExteriorSourceCensus.Build(block, context, classifier);

            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete, result.Status);
            Assert.AreEqual(3, result.Records.Count);
            Assert.AreEqual(1, result.PageCompatibleCount);
            Assert.AreEqual(1, result.ExactStockFallbackCount);
            Assert.AreEqual(1, result.IncompleteCount);
            Assert.AreEqual(0, result.RejectedCount);
            Assert.IsFalse(result.CanGrantVisualAuthority);
            Assert.IsFalse(result.HasExactEffectiveTextureIdentity);

            PortableRuntimeV2ExteriorSourceCensusRecord subrecordCandidate = result.Records[0];
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCollection.SubrecordObject,
                subrecordCandidate.Locator.Collection);
            Assert.AreEqual(0, subrecordCandidate.Locator.RecordIndex);
            Assert.AreEqual(0, subrecordCandidate.Locator.PlacementIndex);
            Assert.AreEqual(100u, subrecordCandidate.Locator.ModelId);
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceClassification.PageCompatible,
                subrecordCandidate.Classification);

            PortableRuntimeV2ExteriorSourceCensusRecord subrecordFallback = result.Records[1];
            Assert.AreEqual(1, subrecordFallback.Locator.PlacementIndex);
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback,
                subrecordFallback.Classification);

            PortableRuntimeV2ExteriorSourceCensusRecord misc = result.Records[2];
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCollection.Misc3dObject,
                misc.Locator.Collection);
            Assert.AreEqual(-1, misc.Locator.RecordIndex);
            Assert.AreEqual(0, misc.Locator.PlacementIndex);
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceClassification.Incomplete,
                misc.Classification);
            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCensus.MiscPortableRecordSourceIndex,
                misc.RecordId.SourceRecordIndex);
            Assert.AreEqual(-1, misc.SourceId.RecordIndex);
        }

        [Test]
        public void SubrecordPortableRecordIdMatchesStageBRecordId()
        {
            DFBlock block = MakeBlock();
            PortableRuntimeV2ExteriorSourceCensusContext context = MakeContext();
            FakeClassifier classifier = new FakeClassifier();
            classifier.Set(100, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
            classifier.Set(101, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
            classifier.Set(102, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);

            PortableRuntimeV2ExteriorSourceCensusResult result =
                PortableRuntimeV2ExteriorSourceCensus.Build(block, context, classifier);
            PortableRuntimeV2RecordId actual = result.Records[0].RecordId;
            PortableRuntimeV2RecordId expected = new PortableRuntimeV2RecordId(
                PortableRuntimeV2RecordDomain.ExteriorRmb,
                context.MapId,
                context.RegionIndex,
                context.LocationIndex,
                block.Index,
                0,
                100,
                100,
                0);

            Assert.AreEqual(expected, actual);
            Assert.IsTrue(result.IsComplete);
        }

        [Test]
        public void FullSourceIdentityIsDeterministicAndIncludesCollectionPlacementAndContentVersion()
        {
            DFBlock block = MakeBlock();
            PortableRuntimeV2ExteriorSourceCensusContext context = MakeContext();
            PortableRuntimeV2ExteriorSourceRecordId first = new PortableRuntimeV2ExteriorSourceRecordId(
                context, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 0, 100);
            PortableRuntimeV2ExteriorSourceRecordId same = new PortableRuntimeV2ExteriorSourceRecordId(
                context, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 0, 100);
            PortableRuntimeV2ExteriorSourceRecordId misc = new PortableRuntimeV2ExteriorSourceRecordId(
                context, block, PortableRuntimeV2ExteriorSourceCollection.Misc3dObject, -1, 0, 100);
            PortableRuntimeV2ExteriorSourceCensusContext nextVersion = context;
            nextVersion.ContentIdentityVersion++;
            PortableRuntimeV2ExteriorSourceRecordId changedContent = new PortableRuntimeV2ExteriorSourceRecordId(
                nextVersion, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 0, 100);
            PortableRuntimeV2ExteriorSourceCensusContext otherLocation = context;
            otherLocation.LayoutX++;
            PortableRuntimeV2ExteriorSourceRecordId changedLocation = new PortableRuntimeV2ExteriorSourceRecordId(
                otherLocation, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 0, 100);
            PortableRuntimeV2ExteriorSourceRecordId changedPlacement = new PortableRuntimeV2ExteriorSourceRecordId(
                context, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 1, 100);
            PortableRuntimeV2ExteriorSourceRecordId changedModel = new PortableRuntimeV2ExteriorSourceRecordId(
                context, block, PortableRuntimeV2ExteriorSourceCollection.SubrecordObject, 0, 0, 101);

            Assert.IsTrue(first.IsValid);
            Assert.AreEqual(first, same);
            Assert.AreEqual(first.StableHash, same.StableHash);
            Assert.AreNotEqual(first, misc);
            Assert.AreNotEqual(first.StableHash, misc.StableHash);
            Assert.AreNotEqual(first, changedContent);
            Assert.AreNotEqual(first.StableHash, changedContent.StableHash);
            Assert.AreNotEqual(first, changedLocation);
            Assert.AreNotEqual(first, changedPlacement);
            Assert.AreNotEqual(first, changedModel);
        }

        [Test]
        public void MissingOrMismatchedSourceArraysFailClosedWithoutLosingObservedRecords()
        {
            DFBlock block = MakeBlock();
            block.RmbBlock.FldHeader.NumMisc3dObjectRecords = 0;
            FakeClassifier classifier = new FakeClassifier();
            classifier.Set(100, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
            classifier.Set(101, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
            classifier.Set(102, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);

            PortableRuntimeV2ExteriorSourceCensusResult result =
                PortableRuntimeV2ExteriorSourceCensus.Build(block, MakeContext(), classifier);

            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete, result.Status);
            Assert.AreEqual(3, result.Records.Count);
            Assert.IsFalse(result.CanGrantVisualAuthority);
            StringAssert.Contains("miscellaneous 3D object array", result.Reason);
        }

        [Test]
        public void ExcessiveSubrecordCountRejectsWholeCensusBeforeReturningPartialRecords()
        {
            DFBlock block = MakeBlock();
            block.RmbBlock.SubRecords = new DFBlock.RmbSubRecord[
                PortableRuntimeV2ExteriorSourceCensus.MaximumSubrecordCount + 1];
            block.RmbBlock.FldHeader.NumBlockDataRecords = (byte)block.RmbBlock.SubRecords.Length;

            PortableRuntimeV2ExteriorSourceCensusResult result =
                PortableRuntimeV2ExteriorSourceCensus.Build(block, MakeContext(), new FakeClassifier());

            Assert.AreEqual(PortableRuntimeV2ExteriorSourceCensusStatus.Incomplete, result.Status);
            Assert.AreEqual(0, result.Records.Count);
            Assert.IsFalse(result.CanGrantVisualAuthority);
            StringAssert.Contains("subrecord count", result.Reason);
        }

        [Test]
        public void CensusDoesNotChangeSceneRendererState()
        {
            GameObject go = new GameObject("PortableRuntimeV2 census renderer contract");
            try
            {
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.enabled = true;
                FakeClassifier classifier = new FakeClassifier();
                classifier.Set(100, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);
                classifier.Set(101, PortableRuntimeV2ExteriorSourceClassification.ExactStockFallback);
                classifier.Set(102, PortableRuntimeV2ExteriorSourceClassification.PageCompatible);

                PortableRuntimeV2ExteriorSourceCensus.Build(MakeBlock(), MakeContext(), classifier);

                Assert.IsTrue(renderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static DFBlock MakeBlock()
        {
            DFBlock.RmbBlock3dObjectRecord first = new DFBlock.RmbBlock3dObjectRecord { ModelIdNum = 100 };
            DFBlock.RmbBlock3dObjectRecord second = new DFBlock.RmbBlock3dObjectRecord { ModelIdNum = 101 };
            DFBlock.RmbBlock3dObjectRecord prop = new DFBlock.RmbBlock3dObjectRecord { ModelIdNum = 102 };
            return new DFBlock
            {
                Type = DFBlock.BlockTypes.Rmb,
                Index = 17,
                Name = "TEST.RMB",
                RmbBlock = new DFBlock.RmbBlockDesc
                {
                    FldHeader = new DFBlock.RmbBlockFld
                    {
                        NumBlockDataRecords = 1,
                        NumMisc3dObjectRecords = 1,
                    },
                    SubRecords = new[]
                    {
                        new DFBlock.RmbSubRecord
                        {
                            Exterior = new DFBlock.RmbBlockData
                            {
                                Header = new DFBlock.RmbBlockHeader { Num3dObjectRecords = 2 },
                                Block3dObjectRecords = new[] { first, second },
                            },
                        },
                    },
                    Misc3dObjectRecords = new[] { prop },
                },
            };
        }

        private static PortableRuntimeV2ExteriorSourceCensusContext MakeContext()
        {
            return new PortableRuntimeV2ExteriorSourceCensusContext
            {
                WorldGenerationId = new WorldGenerationId(4),
                MapId = 1291010263,
                RegionIndex = 3,
                LocationIndex = 8,
                LayoutX = 2,
                LayoutY = 1,
                ContentIdentityVersion = 7,
                BlockToWorldMatrix = Matrix4x4.identity,
            };
        }

        private sealed class FakeClassifier : IPortableRuntimeV2ExteriorSourceCensusClassifier
        {
            private readonly Dictionary<uint, PortableRuntimeV2ExteriorSourceClassification> classifications =
                new Dictionary<uint, PortableRuntimeV2ExteriorSourceClassification>();

            public void Set(uint modelId, PortableRuntimeV2ExteriorSourceClassification classification)
            {
                classifications[modelId] = classification;
            }

            public PortableRuntimeV2ExteriorSourceClassification Classify(
                DFBlock.RmbBlock3dObjectRecord source,
                Matrix4x4 modelTransform,
                Matrix4x4 blockToWorldMatrix,
                out string reason)
            {
                PortableRuntimeV2ExteriorSourceClassification classification;
                if (!classifications.TryGetValue(source.ModelIdNum, out classification))
                    classification = PortableRuntimeV2ExteriorSourceClassification.Incomplete;
                reason = "Contract fixture classification.";
                return classification;
            }
        }
    }
}
