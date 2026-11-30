using System;
using System.Collections;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    public sealed class PortableRuntimeV2DaggerfallBillboardOptimizationTests
    {
        private static readonly BindingFlags InstancePrivate =
            BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject sourceObject;
        private DaggerfallBillboard billboard;
        private GameObject cameraObject;
        private Camera camera;
        private bool originalOptimizationEnabled;

        [SetUp]
        public void SetUp()
        {
            originalOptimizationEnabled = PortableRuntimeV2DaggerfallBillboardOptimization.Enabled;
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = false;
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();

            sourceObject = new GameObject("Daggerfall billboard orientation test");
            billboard = sourceObject.AddComponent<DaggerfallBillboard>();
            SetPrivateField(billboard, "meshRenderer", sourceObject.GetComponent<MeshRenderer>());
            SetPrivateField(billboard, "meshFilter", sourceObject.GetComponent<MeshFilter>());

            cameraObject = new GameObject("Daggerfall billboard camera test");
            camera = cameraObject.AddComponent<Camera>();
            SetPrivateField(billboard, "mainCamera", camera);

            BillboardSummary summary = (BillboardSummary)typeof(Billboard)
                .GetField("summary", InstancePrivate).GetValue(billboard);
            summary.FlatType = FlatTypes.Decoration;
            typeof(Billboard).GetField("summary", InstancePrivate).SetValue(billboard, summary);

            sourceObject.transform.position = new Vector3(4.25f, 1.5f, -7.75f);
            sourceObject.transform.rotation = Quaternion.Euler(12f, 37f, 2f);
            MarkCandidate(billboard);
        }

        [TearDown]
        public void TearDown()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = originalOptimizationEnabled;
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();
            if (sourceObject)
                UnityEngine.Object.DestroyImmediate(sourceObject);
            if (cameraObject)
                UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        [Test]
        public void OptimizationOffMatchesRepeatedStockLookAt()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = false;
            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                for (int i = 0; i < 6; i++)
                {
                    ApplyStockOrientation(referenceObject.transform, camera, false);
                    ApplyBillboardOrientation(true);
                }

                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(6, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
                Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .SkippedRedundantOrientations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
            }
        }

        [Test]
        public void UnchangedCameraSkipsOnlyCachedIdenticalOrientationsAndPreservesChangedFlag()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();

            for (int i = 0; i < 20; i++)
            {
                billboard.transform.hasChanged = false;
                ApplyBillboardOrientation(true);
                Assert.IsTrue(billboard.transform.hasChanged);
            }

            var counters = PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters();
            Assert.AreEqual(0, counters.OrientationCalculations);
            Assert.AreEqual(0, counters.TransformRotationWrites);
            Assert.AreEqual(20, counters.SkippedRedundantOrientations);
            Assert.AreEqual(20, counters.StockOrientationEqual);
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, 0f)]
        [TestCase(17f, 63f, 29f)]
        public void CameraRotationRecomputesStockResultOnTheFirstUpdate(
            float pitch,
            float yaw,
            float roll)
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();
            camera.transform.rotation = Quaternion.Euler(pitch, yaw, roll);

            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                ApplyStockOrientation(referenceObject.transform, camera, billboard.FaceY);
                ApplyBillboardOrientation(true);

                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
                Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .SkippedRedundantOrientations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FaceYProducesTheStockOrientation(bool faceY)
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            billboard.FaceY = faceY;
            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                ApplyStockOrientation(referenceObject.transform, camera, faceY);
                ApplyBillboardOrientation(true);
                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
            }
        }

        [TestCase("translation")]
        [TestCase("rotation")]
        [TestCase("scale")]
        public void ParentTransformChangeInvalidatesBeforeTheNextStockUpdate(string change)
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            GameObject parentObject = new GameObject("Billboard parent");
            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                billboard.transform.SetParent(parentObject.transform, false);
                billboard.transform.localPosition = new Vector3(2f, 3f, 4f);
                billboard.transform.localRotation = Quaternion.Euler(5f, 10f, 15f);
                billboard.transform.localScale = Vector3.one;
                referenceObject.transform.SetParent(parentObject.transform, false);
                referenceObject.transform.localPosition = billboard.transform.localPosition;
                referenceObject.transform.localRotation = billboard.transform.localRotation;
                referenceObject.transform.localScale = billboard.transform.localScale;
                MarkCandidate(billboard);
                ApplyBillboardOrientation(true);
                PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();

                if (change == "translation")
                    parentObject.transform.position += new Vector3(3f, -1f, 2f);
                else if (change == "rotation")
                    parentObject.transform.rotation = Quaternion.Euler(0f, 23f, 0f);
                else
                    parentObject.transform.localScale = new Vector3(1.2f, 0.8f, 1.4f);

                ApplyStockOrientation(referenceObject.transform, camera, billboard.FaceY);
                ApplyBillboardOrientation(true);
                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
                Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .SkippedRedundantOrientations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
                UnityEngine.Object.DestroyImmediate(parentObject);
            }
        }

        [TestCase("position")]
        [TestCase("rotation")]
        [TestCase("scale")]
        public void ExternalSourceTransformMutationCannotLeaveAStaleOrientation(string change)
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();
            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                if (change == "position")
                    billboard.transform.localPosition += new Vector3(1f, 0.5f, -0.25f);
                else if (change == "rotation")
                    billboard.transform.localRotation = Quaternion.Euler(23f, 34f, 45f);
                else
                    billboard.transform.localScale = new Vector3(1.5f, 0.75f, 1.25f);

                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                ApplyStockOrientation(referenceObject.transform, camera, billboard.FaceY);
                ApplyBillboardOrientation(true);

                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
                Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .SkippedRedundantOrientations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
            }
        }

        [Test]
        public void CameraReplacementInvalidatesTheCachedOrientation()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();
            GameObject replacementObject = new GameObject("Replacement billboard camera");
            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                Camera replacement = replacementObject.AddComponent<Camera>();
                replacement.transform.rotation = camera.transform.rotation;
                SetPrivateField(billboard, "mainCamera", replacement);
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                ApplyStockOrientation(referenceObject.transform, replacement, billboard.FaceY);
                ApplyBillboardOrientation(true);

                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
                UnityEngine.Object.DestroyImmediate(replacementObject);
            }
        }

        [Test]
        public void DisableAndReEnableResetsTheCandidateCache()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            InvokePrivate(billboard, "OnDisable");
            InvokePrivate(billboard, "OnEnable");
            PortableRuntimeV2DaggerfallBillboardOptimization.ResetCounters();

            ApplyBillboardOrientation(true);

            Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                .OrientationCalculations);
            Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                .SkippedRedundantOrientations);
        }

        [Test]
        public void NewInstanceAfterResetDoesNotReuseAnotherInstancesCache()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            ApplyBillboardOrientation(true);
            GameObject nextObject = new GameObject("Next scene billboard");
            try
            {
                DaggerfallBillboard nextBillboard = nextObject.AddComponent<DaggerfallBillboard>();
                nextObject.transform.position = billboard.transform.position;
                SetPrivateField(nextBillboard, "meshRenderer", nextObject.GetComponent<MeshRenderer>());
                SetPrivateField(nextBillboard, "mainCamera", camera);
                BillboardSummary nextSummary = (BillboardSummary)typeof(Billboard)
                    .GetField("summary", InstancePrivate).GetValue(nextBillboard);
                nextSummary.FlatType = FlatTypes.Decoration;
                typeof(Billboard).GetField("summary", InstancePrivate).SetValue(nextBillboard, nextSummary);
                MarkCandidate(nextBillboard);
                InvokeOrientation(nextBillboard, true);

                Assert.AreEqual(billboard.transform.rotation, nextBillboard.transform.rotation);
                Assert.AreEqual(2, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(nextObject);
            }
        }

        [Test]
        public void UnknownAndCustomComponentsRemainOnTheStockPath()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            sourceObject.AddComponent<BoxCollider>();
            MarkCandidate(billboard);
            Assert.IsFalse((bool)typeof(DaggerfallBillboard)
                .GetField("exteriorStaticOrientationCandidate", InstancePrivate).GetValue(billboard));

            GameObject referenceObject = new GameObject("Stock billboard reference");
            try
            {
                referenceObject.transform.position = billboard.transform.position;
                referenceObject.transform.rotation = billboard.transform.rotation;
                ApplyStockOrientation(referenceObject.transform, camera, billboard.FaceY);
                ApplyBillboardOrientation(true);
                AssertQuaternionExactly(referenceObject.transform.rotation, billboard.transform.rotation);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .OrientationCalculations);
                Assert.AreEqual(0, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .SkippedRedundantOrientations);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(referenceObject);
            }
        }

        [Test]
        public void ImportedModTextureCannotEnterTheCandidate()
        {
            BillboardSummary summary = (BillboardSummary)typeof(Billboard)
                .GetField("summary", InstancePrivate).GetValue(billboard);
            summary.ImportedTextures.HasImportedTextures = true;
            typeof(Billboard).GetField("summary", InstancePrivate).SetValue(billboard, summary);
            MarkCandidate(billboard);

            Assert.IsFalse((bool)typeof(DaggerfallBillboard)
                .GetField("exteriorStaticOrientationCandidate", InstancePrivate).GetValue(billboard));
        }

        [Test]
        public void AnimationCoroutineStillAdvancesWithCandidateEnabled()
        {
            PortableRuntimeV2DaggerfallBillboardOptimization.Enabled = true;
            Mesh mesh = new Mesh();
            mesh.vertices = new[]
            {
                Vector3.zero, Vector3.right, Vector3.up, Vector3.one,
            };
            mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            billboard.GetComponent<MeshFilter>().sharedMesh = mesh;

            BillboardSummary summary = (BillboardSummary)typeof(Billboard)
                .GetField("summary", InstancePrivate).GetValue(billboard);
            summary.AnimatedMaterial = true;
            summary.Archive = 777;
            summary.Record = 0;
            summary.CurrentFrame = 0;
            summary.AtlasRects = new[]
            {
                new Rect(0.1f, 0.2f, 0.25f, 0.3f),
                new Rect(0.5f, 0.4f, 0.2f, 0.25f),
            };
            summary.AtlasIndices = new[]
            {
                new RecordIndex { startIndex = 0, frameCount = 2 },
            };
            typeof(Billboard).GetField("summary", InstancePrivate).SetValue(billboard, summary);

            ApplyBillboardOrientation(true);
            ApplyBillboardOrientation(true);

            IEnumerator animation = (IEnumerator)typeof(DaggerfallBillboard)
                .GetMethod("AnimateBillboard", InstancePrivate).Invoke(billboard, null);
            try
            {
                Assert.IsTrue(animation.MoveNext());
                Assert.AreEqual(1, billboard.Summary.CurrentFrame);
                Assert.AreEqual(4, billboard.GetComponent<MeshFilter>().sharedMesh.uv.Length);
                Assert.AreEqual(1, PortableRuntimeV2DaggerfallBillboardOptimization.ReadCounters()
                    .AnimationTicks);
            }
            finally
            {
                (animation as IDisposable)?.Dispose();
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        private void ApplyBillboardOrientation(bool isPlaying)
        {
            InvokeOrientation(billboard, isPlaying);
        }

        private static void InvokeOrientation(DaggerfallBillboard target, bool isPlaying)
        {
            typeof(DaggerfallBillboard).GetMethod("UpdateBillboardOrientation", InstancePrivate)
                .Invoke(target, new object[] { isPlaying });
        }

        private static void MarkCandidate(DaggerfallBillboard target)
        {
            typeof(DaggerfallBillboard).GetMethod(
                "MarkExteriorStaticOrientationCandidate", InstancePrivate)
                .Invoke(target, null);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            target.GetType().GetMethod(methodName, InstancePrivate).Invoke(target, null);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            target.GetType().GetField(fieldName, InstancePrivate).SetValue(target, value);
        }

        private static void ApplyStockOrientation(Transform target, Camera sourceCamera, bool faceY)
        {
            float y = faceY ? sourceCamera.transform.forward.y : 0f;
            Vector3 viewDirection = -new Vector3(
                sourceCamera.transform.forward.x,
                y,
                sourceCamera.transform.forward.z);
            target.LookAt(target.position + viewDirection);
        }

        private static void AssertQuaternionExactly(Quaternion expected, Quaternion actual)
        {
            Assert.IsTrue(expected.Equals(actual), "Expected " + expected + " but got " + actual + ".");
        }
    }
}
