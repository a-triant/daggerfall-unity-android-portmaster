#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
using System;
using UnityEngine;
namespace DaggerfallWorkshop.PortableRuntimeV2
{
    public sealed partial class PortableRuntimeV2OptimizationManager
    {
        // The Editor can supply a raw polling frame to exercise the actual
        // Update/release/focus/scroll path. No test backend exists in a player.
#if UNITY_EDITOR
        private static Func<KeyCode,bool> editorMenuHeld, editorMenuPressed;
        private static Func<string,float> editorMenuAxis;
        private static Func<int,bool> editorMenuMouse;
        private static Func<float> editorMenuTime, editorMenuDelta;
#endif
        private static bool ReadMenuKey(KeyCode key)
        {
#if UNITY_EDITOR
            if(editorMenuHeld!=null)return editorMenuHeld(key);
#endif
            return Input.GetKey(key);
        }
        private static bool ReadMenuKeyDown(KeyCode key)
        {
#if UNITY_EDITOR
            if(editorMenuPressed!=null)return editorMenuPressed(key);
#endif
            return Input.GetKeyDown(key);
        }
        private static float ReadMenuAxis(string axis)
        {
#if UNITY_EDITOR
            if(editorMenuAxis!=null)return editorMenuAxis(axis);
#endif
            return Input.GetAxisRaw(axis);
        }
        private static bool ReadMenuMouse(int button)
        {
#if UNITY_EDITOR
            if(editorMenuMouse!=null)return editorMenuMouse(button);
#endif
            return Input.GetMouseButton(button);
        }
        private static float ReadMenuTime()
        {
#if UNITY_EDITOR
            if(editorMenuTime!=null)return editorMenuTime();
#endif
            return Time.unscaledTime;
        }
        private static float ReadMenuDelta()
        {
#if UNITY_EDITOR
            if(editorMenuDelta!=null)return editorMenuDelta();
#endif
            return Time.unscaledDeltaTime;
        }
    }
}
#endif
