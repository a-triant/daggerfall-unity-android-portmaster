using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Keeps a weather particle volume parked in front of the player camera.
    ///
    /// The stock snow emitter covers a whole exterior cell, so most of its
    /// particles are never visible yet still simulate, collide and draw. The
    /// volume wrapper shrinks the emitter and follows the camera with a small
    /// forward offset, which keeps the same on-screen density for a fraction of
    /// the particles.
    ///
    /// Only the emitter origin moves: particles use world simulation space, so
    /// already spawned flakes keep falling in place and simply leave the volume
    /// over time. The volume is anchored so its top stays well above the camera
    /// and snow remains visible when the player looks up.
    /// </summary>
    internal sealed class RK3326WeatherVolumeFollower : MonoBehaviour
    {
        private float forwardOffset = 7f;
        private float volumeHeight = 60f;
        private float bottomOffset = 8f;
        private bool keepHeight;
        private Camera cachedCamera;

        internal void Configure(float offset, float height, float bottom, bool keepHeight = false)
        {
            forwardOffset = offset;
            volumeHeight = height;
            bottomOffset = bottom;
            this.keepHeight = keepHeight;
        }

        private void LateUpdate()
        {
            Camera camera = cachedCamera;
            if (camera == null)
            {
                camera = Camera.main;
                cachedCamera = camera;
                if (camera == null)
                    return;
            }

            Vector3 position = camera.transform.position;
            Vector3 forward = camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                forward.Normalize();
                position += forward * forwardOffset;
            }

            // The box is centred on its emitter, so lift it until its bottom
            // sits just below the camera and its top is overhead. Rain keeps
            // its authored height and only follows the player horizontally.
            if (!keepHeight)
            {
                position.y = camera.transform.position.y + volumeHeight * 0.5f - bottomOffset;
            }
            else
            {
                position.y = transform.position.y;
            }

            transform.position = position;
        }
    }
}
