// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>Where a hint bar anchors relative to the window's native panel.</summary>
    internal enum ButtonHintAnchor
    {
        BottomCenter,
        BottomLeft,
        BottomRight,
        TopCenter,
    }

    /// <summary>One glyph + verb pair, e.g. ("Y", "Remove").</summary>
    public struct ButtonHintSegment
    {
        internal readonly string Glyph;
        internal readonly string Verb;

        internal ButtonHintSegment(string glyph, string verb)
        {
            Glyph = glyph;
            Verb = verb;
        }
    }

    /// <summary>One window's controller hints: segments and placement.</summary>
    internal sealed class ButtonHintProfile
    {
        internal readonly ButtonHintSegment[] Segments;
        internal readonly ButtonHintAnchor Anchor;
        internal readonly float ScaleMultiplier;
        // Wide screens where the bar has no room below the panel:
        // start hidden and let Select toggle (see DaggerfallBaseWindow).
        internal readonly bool HideWhenNoRoom;

        internal ButtonHintProfile(ButtonHintSegment[] segments,
            ButtonHintAnchor anchor = ButtonHintAnchor.BottomCenter,
            float scaleMultiplier = 1f, bool hideWhenNoRoom = false)
        {
            Segments = segments;
            Anchor = anchor;
            ScaleMultiplier = scaleMultiplier;
            HideWhenNoRoom = hideWhenNoRoom;
        }
    }

    /// <summary>
    /// Contextual controller hints shown beside the active window.  The
    /// handheld mapping is not discoverable from the game itself: the right
    /// stick scrolls some windows, the shoulders change meaning per menu,
    /// and the travel map zooms with Y.  Each registered window declares
    /// only the controls that work there; unregistered windows (including
    /// the HUD) show nothing.  Dynamic windows override the segment list
    /// from their own state (see DaggerfallBaseWindow.ButtonHintSegmentsOverride).
    ///
    /// Entries mirror the native snap layer, which owns the actual routes:
    /// inventory/trade categories and actions, talk topic and tone, spellbook
    /// reorder, automap rotate/zoom, travel-map zoom toggle and pan.
    /// </summary>
    internal static class PortableRuntimeV2ButtonHints
    {
        private static Dictionary<Type, ButtonHintProfile> profiles;

        internal static ButtonHintProfile ForWindow(UserInterfaceWindow window)
        {
            if (window == null)
                return null;

            if (profiles == null)
                Build();

            ButtonHintProfile profile;
            if (profiles.TryGetValue(window.GetType(), out profile))
                return profile;

            // Subclasses inherit the nearest registered base profile (trade
            // windows are inventory windows), stopping at the popup base.
            for (Type type = window.GetType().BaseType;
                 type != null && type != typeof(DaggerfallPopupWindow) &&
                 type != typeof(DaggerfallBaseWindow);
                 type = type.BaseType)
            {
                if (profiles.TryGetValue(type, out profile))
                    return profile;
            }
            return null;
        }

        private static ButtonHintSegment S(string glyph, string verb)
        {
            return new ButtonHintSegment(glyph, verb);
        }

        private static void Add(Dictionary<Type, ButtonHintProfile> map, Type type,
            params ButtonHintSegment[] segments)
        {
            map[type] = new ButtonHintProfile(segments);
        }

        private static void AddHide(Dictionary<Type, ButtonHintProfile> map, Type type,
            params ButtonHintSegment[] segments)
        {
            map[type] = new ButtonHintProfile(segments,
                ButtonHintAnchor.BottomCenter, 1f, true);
        }

        private static void AddScaled(Dictionary<Type, ButtonHintProfile> map, Type type,
            float scaleMultiplier, params ButtonHintSegment[] segments)
        {
            map[type] = new ButtonHintProfile(segments,
                ButtonHintAnchor.BottomCenter, scaleMultiplier);
        }

        private static void Build()
        {
            profiles = new Dictionary<Type, ButtonHintProfile>();
            Dictionary<Type, ButtonHintProfile> map = profiles;

            AddHide(map, typeof(DaggerfallInventoryWindow),
                S("L1/L2", "Tabs"), S("R1/R2", "Action"), S("Y", "Drop/Pick"),
                S("A", "Equip"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallTradeWindow),
                S("Left-Stick", "Cursor"), S("L1/L2", "Tabs"), S("A", "Select"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallBankingWindow),
                S("Left-Stick", "Cursor"), S("A", "Choose"), S("Type", "Amount + Enter"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallItemMakerWindow),
                S("Left-Stick", "Cursor"), S("L1/L2", "Tabs"), S("A", "Select/Activate"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallTalkWindow),
                S("L1/L2", "Topic"), S("R1/R2", "Tone"), S("R-Stick", "Scroll"),
                S("A", "Select"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallTravelMapWindow),
                S("Left-Stick", "Cursor"), S("A", "Open Region"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallAutomapWindow),
                S("R-Stick", "Move"), S("L1/L2", "Rotate"), S("R1/R2", "Zoom"), S("B", "Close"));
            AddHide(map, typeof(DaggerfallExteriorAutomapWindow),
                S("R-Stick", "Move"), S("L1/L2", "Rotate"), S("R1/R2", "Zoom"), S("B", "Close"));
            AddHide(map, typeof(DaggerfallSpellBookWindow),
                S("A", "Cast"), S("L1/R1", "Reorder"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallUnitySaveGameWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallQuestJournalWindow),
                S("Y", "Switch"), S("R-Stick", "Scroll"), S("B", "Close"));
            AddHide(map, typeof(DaggerfallPlayerHistoryWindow),
                S("R-Stick", "Page"), S("B", "Close"));
            AddHide(map, typeof(DaggerfallCharacterSheetWindow),
                S("DPad", "Select"), S("B", "Close"));
            Add(map, typeof(DaggerfallPauseOptionsWindow),
                S("A", "Select"), S("B", "Back"));
            Add(map, typeof(DaggerfallListPickerWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallSpellMakerWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(DaggerfallEffectSettingsEditorWindow),
                S("DPad", "Select"), S("A", "Change"), S("B", "Back"));
            AddHide(map, typeof(SpellIconPickerWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(DaggerfallPotionMakerWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(DaggerfallTavernWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(DaggerfallBankPurchasePopUp),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(DaggerfallTravelPopUp),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(DaggerfallTransportWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Close"));
            Add(map, typeof(DaggerfallRestWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Close"));
            Add(map, typeof(GameEffectsConfigWindow),
                S("DPad", "Select"), S("A", "Change"), S("B", "Back"));
            Add(map, typeof(ColorPicker),
                S("DPad", "Select"), S("A", "Change"), S("B", "Back"));
            Add(map, typeof(DaggerfallMessageBox),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));

            // The Setup Wizard and Advanced Settings deliberately show no
            // hint bar: their own text is scaled up and the bar would
            // overlap the bottom controls.

            // Character creation.  The name field owns its hints through the
            // on-screen keyboard, so it is deliberately not registered.
            Add(map, typeof(CreateCharClassSelect),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(CreateCharRaceSelect),
                S("DPad", "Select"), S("A", "Pick"), S("B", "Exit"));
            AddHide(map, typeof(CreateCharFaceSelect),
                S("DPad", "Prev/Next"), S("A", "Press"), S("B", "Back"));
            AddHide(map, typeof(CreateCharSummary),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(CreateCharAddBonusStats),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(CreateCharAddBonusSkills),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(CreateCharCustomClass),
                S("DPad", "Select"), S("A", "Choose/Exit"), S("B", "Back"));
            AddHide(map, typeof(CreateCharClassQuestions),
                S("DPad", "Select"), S("A", "Answer"), S("B", "Back"));
            AddHide(map, typeof(CreateCharBiography),
                S("DPad", "Select"), S("A", "Answer"), S("B", "Back"));
            Add(map, typeof(CreateCharChooseBio),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(CreateCharChooseClassGen),
                S("DPad", "Select"), S("A", "Choose"));
            AddHide(map, typeof(CreateCharReflexSelect),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            AddHide(map, typeof(CreateCharSpecialAdvantageWindow),
                S("DPad", "Select"), S("A", "Confirm"), S("B", "Back"));
            Add(map, typeof(CreateCharReputationWindow),
                S("DPad", "Select"), S("A", "Change"), S("B", "Back"));
        }

        internal static void Layout(Panel container,
            ButtonHintAnchor anchor, Rect nativeRect, float screenWidth,
            float screenHeight)
        {
            float width = container.Size.x;
            float height = container.Size.y;
            float x;
            float y;

            switch (anchor)
            {
                case ButtonHintAnchor.BottomLeft:
                    x = nativeRect.xMin + 4f;
                    y = nativeRect.yMax + 4f;
                    if (y + height > screenHeight)
                        y = Mathf.Max(0f, screenHeight - height);
                    break;
                case ButtonHintAnchor.BottomRight:
                    x = nativeRect.xMax - width - 4f;
                    y = nativeRect.yMax + 4f;
                    if (y + height > screenHeight)
                        y = Mathf.Max(0f, screenHeight - height);
                    break;
                case ButtonHintAnchor.TopCenter:
                    x = nativeRect.x + (nativeRect.width - width) * 0.5f;
                    y = nativeRect.yMin - height - 4f;
                    if (y < 0f)
                        y = nativeRect.yMin + 4f;
                    break;
                default: // ButtonHintAnchor.BottomCenter
                    x = nativeRect.x + (nativeRect.width - width) * 0.5f;
                    y = nativeRect.yMax + 4f;
                    if (y + height > screenHeight)
                        y = Mathf.Max(0f, screenHeight - height);
                    break;
            }

            if (x < 0f)
                x = 0f;
            else if (x + width > screenWidth)
                x = Mathf.Max(0f, screenWidth - width);
            if (y < 0f)
                y = 0f;
            else if (y + height > screenHeight)
                y = Mathf.Max(0f, screenHeight - height);

            // Position is parent-relative; the parent-full-rect origin is
            // not the screen origin under retro custom rects.
            Rect parentRect = container.Parent != null
                ? container.Parent.Rectangle
                : new Rect(0f, 0f, screenWidth, screenHeight);
            container.Position = new Vector2(
                x - parentRect.xMin, y - parentRect.yMin);
        }
    }
}
