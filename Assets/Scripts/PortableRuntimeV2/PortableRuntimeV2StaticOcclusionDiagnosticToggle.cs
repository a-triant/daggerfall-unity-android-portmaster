#if PORTABLE_RUNTIME_V2_STATIC_OCCLUSION_DIAGNOSTICS
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Release-equivalent touch-only A/B control for the static occlusion
    /// provider. It performs no census, input polling, or settings writes.
    /// </summary>
    internal sealed class PortableRuntimeV2StaticOcclusionDiagnosticToggle : MonoBehaviour
    {
        private const string OwnerName = "PortableRuntimeV2.StaticOcclusionToggle";
        private static PortableRuntimeV2StaticOcclusionDiagnosticToggle owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (owner != null)
                return;
            GameObject ownerObject = new GameObject(OwnerName);
            ownerObject.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(ownerObject);
            owner = ownerObject.AddComponent<PortableRuntimeV2StaticOcclusionDiagnosticToggle>();
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || !PortableRuntimeV2RK3326Profile.IsActive)
                return;

            const float width = 250f;
            const float height = 46f;
            Rect rect = new Rect(Mathf.Max(8f, Screen.width - width - 8f), 8f, width, height);
            bool enabled = PortableRuntimeV2RK3326Profile.VisibilityOcclusionEnabledForDiagnostics;
            if (GUI.Button(rect, enabled
                    ? "Static occlusion ON  (tap to turn off)"
                    : "Static occlusion OFF  (tap to turn on)"))
            {
                PortableRuntimeV2RK3326Profile.SetVisibilityOcclusionEnabledForDiagnostics(!enabled);
            }
        }
    }
}
#endif
