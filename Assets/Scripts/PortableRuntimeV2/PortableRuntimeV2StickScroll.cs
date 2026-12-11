// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// A window that can be scrolled by the right stick. Return false when the
    /// window cannot move any further in that direction, so the driver knows
    /// the input was not consumed.
    ///
    /// Public because the windows that implement it are public themselves.
    /// </summary>
    public interface IStickScrollable
    {
        bool StickScroll(int steps);
    }

    /// <summary>
    /// Routes the right stick to the window on top of the UI stack.
    ///
    /// On a 640x480 handheld the pagination arrows of the journal and the
    /// scrollbar of the dialogue history are awkward targets. Both windows
    /// already know how to move (the journal through its mouse-wheel paging,
    /// the talk window through ListBox.ScrollIndex in pixel mode), so this
    /// driver only has to read the stick and hand the step over.
    ///
    /// The stick is read as Axis5, the axis the camera binds to, with a dead
    /// zone, an initial delay and a repeat interval so a held stick pages at a
    /// readable speed. It only acts when the top window implements
    /// IStickScrollable, so gameplay and other windows are untouched.
    /// </summary>
    internal sealed class PortableRuntimeV2StickScrollDriver : MonoBehaviour
    {
        private const string AxisName = "Axis5";
        private const float DeadZone = 0.55f;
        private const float FirstRepeatDelay = 0.40f;
        private const float RepeatInterval = 0.14f;

        private static PortableRuntimeV2StickScrollDriver instance;
        private static bool axisUsable = true;

        private float nextRepeat;
        private int heldDirection;

        /// <summary>
        /// Installs the driver once. Called from the memory governor, which is
        /// already alive for the process lifetime.
        /// </summary>
        internal static void Install(Transform owner)
        {
            if (instance != null)
                return;

            GameObject host = new GameObject("Portable Runtime V2 Stick Scroll");
            host.hideFlags = HideFlags.HideInHierarchy;
            if (owner != null)
                host.transform.SetParent(owner, false);
            else
                DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2StickScrollDriver>();
        }

        private void Update()
        {
            float value = ReadAxis();
            int direction = 0;
            if (value > DeadZone)
                direction = 1;
            else if (value < -DeadZone)
                direction = -1;

            if (direction == 0)
            {
                heldDirection = 0;
                return;
            }

            float now = Time.unscaledTime;
            if (direction != heldDirection)
            {
                heldDirection = direction;
                nextRepeat = now + FirstRepeatDelay;
                HandOver(direction);
                return;
            }

            if (now < nextRepeat)
                return;

            nextRepeat = now + RepeatInterval;
            HandOver(direction);
        }

        private static void HandOver(int direction)
        {
            try
            {
                DaggerfallUI ui = DaggerfallUI.Instance;
                if (ui == null || ui.UserInterfaceManager == null)
                    return;

                IStickScrollable target = ui.UserInterfaceManager.TopWindow as IStickScrollable;
                if (target == null)
                    return;

                target.StickScroll(direction);
            }
            catch (System.Exception)
            {
            }
        }

        private static float ReadAxis()
        {
            if (!axisUsable)
                return 0f;

            try
            {
                return Input.GetAxis(AxisName);
            }
            catch (System.Exception)
            {
                // The axis is not defined in InputManager.asset on this build;
                // stop trying instead of throwing every frame.
                axisUsable = false;
                return 0f;
            }
        }
    }
}
