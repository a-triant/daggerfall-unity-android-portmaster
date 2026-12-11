using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development-only measurements and A/B switch for the exact exterior
    /// DaggerfallBillboard orientation reuse candidate. Shipping builds retain
    /// the stock path; only Editor/development builds can activate the candidate.
    /// </summary>
    public static class PortableRuntimeV2DaggerfallBillboardOptimization
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
#if UNITY_EDITOR
        private static bool enabled;
#else
        private static bool enabled = true;
#endif

        private static long updateCalls;
        private static long eligibleUpdateCalls;
        private static long ineligibleUpdateCalls;
        private static long orientationPathCalls;
        private static long orientationCalculations;
        private static long transformRotationWrites;
        private static long skippedRedundantOrientations;
        private static long cameraOrientationChanged;
        private static long cameraOrientationUnchanged;
        private static long parentTransformChanged;
        private static long parentTransformUnchanged;
        private static long stockOrientationEqual;
        private static long stockOrientationDifferent;
        private static long animationStarts;
        private static long animationTicks;
        private static long animationPresentationWrites;

        public static bool Enabled
        {
            get { return enabled; }
            set { enabled = value; }
        }

        public struct CounterSnapshot
        {
            public long UpdateCalls;
            public long EligibleUpdateCalls;
            public long IneligibleUpdateCalls;
            public long OrientationPathCalls;
            public long OrientationCalculations;
            public long TransformRotationWrites;
            public long SkippedRedundantOrientations;
            public long CameraOrientationChanged;
            public long CameraOrientationUnchanged;
            public long ParentTransformChanged;
            public long ParentTransformUnchanged;
            public long StockOrientationEqual;
            public long StockOrientationDifferent;
            public long AnimationStarts;
            public long AnimationTicks;
            public long AnimationPresentationWrites;
        }

        public static void ResetCounters()
        {
            updateCalls = 0;
            eligibleUpdateCalls = 0;
            ineligibleUpdateCalls = 0;
            orientationPathCalls = 0;
            orientationCalculations = 0;
            transformRotationWrites = 0;
            skippedRedundantOrientations = 0;
            cameraOrientationChanged = 0;
            cameraOrientationUnchanged = 0;
            parentTransformChanged = 0;
            parentTransformUnchanged = 0;
            stockOrientationEqual = 0;
            stockOrientationDifferent = 0;
            animationStarts = 0;
            animationTicks = 0;
            animationPresentationWrites = 0;
        }

        public static CounterSnapshot ReadCounters()
        {
            return new CounterSnapshot
            {
                UpdateCalls = updateCalls,
                EligibleUpdateCalls = eligibleUpdateCalls,
                IneligibleUpdateCalls = ineligibleUpdateCalls,
                OrientationPathCalls = orientationPathCalls,
                OrientationCalculations = orientationCalculations,
                TransformRotationWrites = transformRotationWrites,
                SkippedRedundantOrientations = skippedRedundantOrientations,
                CameraOrientationChanged = cameraOrientationChanged,
                CameraOrientationUnchanged = cameraOrientationUnchanged,
                ParentTransformChanged = parentTransformChanged,
                ParentTransformUnchanged = parentTransformUnchanged,
                StockOrientationEqual = stockOrientationEqual,
                StockOrientationDifferent = stockOrientationDifferent,
                AnimationStarts = animationStarts,
                AnimationTicks = animationTicks,
                AnimationPresentationWrites = animationPresentationWrites,
            };
        }

        internal static void RecordUpdate(bool eligible)
        {
            updateCalls++;
            if (eligible)
                eligibleUpdateCalls++;
            else
                ineligibleUpdateCalls++;
        }

        internal static void RecordOrientationPath(bool cameraChanged, bool parentChanged)
        {
            orientationPathCalls++;
            if (cameraChanged)
                cameraOrientationChanged++;
            else
                cameraOrientationUnchanged++;

            if (parentChanged)
                parentTransformChanged++;
            else
                parentTransformUnchanged++;
        }

        internal static void RecordOrientationCalculation(bool resultEqualsCurrent)
        {
            orientationCalculations++;
            transformRotationWrites++;
            if (resultEqualsCurrent)
                stockOrientationEqual++;
            else
                stockOrientationDifferent++;
        }

        internal static void RecordSkippedRedundantOrientation()
        {
            skippedRedundantOrientations++;
            stockOrientationEqual++;
        }

        internal static void RecordAnimationStart()
        {
            animationStarts++;
        }

        internal static void RecordAnimationTick()
        {
            animationTicks++;
            animationPresentationWrites++;
        }

#else
        public static bool Enabled { get { return false; } }
#endif

        private static readonly List<Component> componentScratch = new List<Component>(4);

        internal static bool IsExactExteriorStaticBillboard(DaggerfallBillboard billboard)
        {
            if (!billboard || billboard.GetType() != typeof(DaggerfallBillboard) ||
                (billboard.Summary.FlatType != FlatTypes.Nature &&
                 billboard.Summary.FlatType != FlatTypes.Decoration) ||
                billboard.Summary.ImportedTextures.HasImportedTextures ||
                billboard.transform.childCount != 0)
                return false;

            componentScratch.Clear();
            billboard.gameObject.GetComponents(typeof(Component), componentScratch);
            if (componentScratch.Count != 4)
                return false;

            bool foundBillboard = false;
            bool foundMeshFilter = false;
            bool foundMeshRenderer = false;
            bool foundTransform = false;
            for (int i = 0; i < componentScratch.Count; i++)
            {
                Component component = componentScratch[i];
                if (!component)
                    return false;

                if (component == billboard && component.GetType() == typeof(DaggerfallBillboard))
                    foundBillboard = true;
                else if (component.GetType() == typeof(MeshFilter))
                    foundMeshFilter = true;
                else if (component.GetType() == typeof(MeshRenderer))
                    foundMeshRenderer = true;
                else if (component.GetType() == typeof(Transform))
                    foundTransform = true;
                else
                    return false;
            }

            return foundBillboard && foundMeshFilter && foundMeshRenderer && foundTransform;
        }
    }

    /// <summary>
    /// Remembers only the inputs consumed by DaggerfallBillboard's stock
    /// LookAt path plus the transform hierarchy state used by its world write.
    /// </summary>
    public sealed class DaggerfallBillboardOrientationCache
    {
        private bool valid;
        private Camera camera;
        private Quaternion cameraRotation;
        private bool faceY;
        private Transform sourceParent;
        private Matrix4x4 parentLocalToWorld;
        private Vector3 sourcePosition;
        private Vector3 sourceLocalPosition;
        private Quaternion sourceRotation;
        private Quaternion sourceLocalRotation;
        private Vector3 sourceLocalScale;

        public void Reset()
        {
            valid = false;
            camera = null;
            sourceParent = null;
        }

        public bool IsRedundant(
            Transform source,
            Camera currentCamera,
            bool currentFaceY,
            Matrix4x4 currentParentLocalToWorld)
        {
            if (!valid || !source || !currentCamera || camera != currentCamera ||
                !cameraRotation.Equals(currentCamera.transform.rotation) ||
                faceY != currentFaceY || source.parent != sourceParent ||
                !MatricesExactlyEqual(parentLocalToWorld, currentParentLocalToWorld) ||
                !sourcePosition.Equals(source.position) ||
                !sourceLocalPosition.Equals(source.localPosition) ||
                !sourceRotation.Equals(source.rotation) ||
                !sourceLocalRotation.Equals(source.localRotation) ||
                !sourceLocalScale.Equals(source.localScale))
                return false;

            return true;
        }

        public void Capture(
            Transform source,
            Camera currentCamera,
            bool currentFaceY,
            Matrix4x4 currentParentLocalToWorld)
        {
            valid = source && currentCamera;
            if (!valid)
            {
                Reset();
                return;
            }

            camera = currentCamera;
            cameraRotation = currentCamera.transform.rotation;
            faceY = currentFaceY;
            sourceParent = source.parent;
            parentLocalToWorld = currentParentLocalToWorld;
            sourcePosition = source.position;
            sourceLocalPosition = source.localPosition;
            sourceRotation = source.rotation;
            sourceLocalRotation = source.localRotation;
            sourceLocalScale = source.localScale;
        }

        public static bool MatricesExactlyEqual(Matrix4x4 left, Matrix4x4 right)
        {
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    if (left[row, column] != right[row, column])
                        return false;
                }
            }

            return true;
        }
    }
}
