// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Skips the per-frame billboard facing while the camera has not moved.
    ///
    /// Every billboard re-faces the camera each Update. A dungeon holds hundreds
    /// of them, so every frame rewrites hundreds of transforms even when the
    /// player stands still. That keeps Unity re-deciding dynamic batches (the
    /// draw count jitters by tens per second) and costs CPU for a picture that
    /// cannot change.
    ///
    /// The gate is one shared check: when neither the position nor the rotation
    /// moved beyond a small epsilon, nothing needs to re-face. Lab switch
    /// DFU_BILLBOARD_STATIC_FACING=1 turns it on so it can be A/B measured.
    /// </summary>
    internal static class PortableRuntimeV2BillboardGate
    {
        private const string Variable = "DFU_BILLBOARD_STATIC_FACING";
        private const float PositionEpsilonSquared = 0.0001f; // 1 cm
        private const float AngleEpsilonDegrees = 0.5f;

        private static int enabledState = -1;
        private static int forcedState = -1;
        private static Vector3 lastPosition;
        private static Quaternion lastRotation;
        private static bool hasSample;

        internal static int ForcedState
        {
            get { return forcedState; }
            set { forcedState = value; }
        }

        internal static bool Enabled
        {
            get
            {
                if (forcedState >= 0)
                    return forcedState == 1;
                if (enabledState < 0)
                    enabledState = System.Environment.GetEnvironmentVariable(Variable) == "1" ? 1 : 0;
                return enabledState == 1;
            }
        }

        /// <summary>
        /// True when billboards must re-face the camera this frame.
        /// </summary>
        internal static bool ShouldRefresh(Camera camera)
        {
            if (!Enabled || camera == null)
                return true;

            Transform cameraTransform = camera.transform;
            Vector3 position = cameraTransform.position;
            Quaternion rotation = cameraTransform.rotation;

            if (hasSample &&
                (position - lastPosition).sqrMagnitude < PositionEpsilonSquared &&
                Quaternion.Angle(rotation, lastRotation) < AngleEpsilonDegrees)
                return false;

            lastPosition = position;
            lastRotation = rotation;
            hasSample = true;
            return true;
        }
    }
}
