// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using System;
using System.IO;
using System.Collections;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements a user interface window for native Daggerfall 320x200 screens.
    /// Also provides some control helpers common to UI windows.
    /// </summary>
    public abstract class DaggerfallBaseWindow : UserInterfaceWindow
    {
        bool isSetup;
        DaggerfallUnity dfUnity;
        Panel nativePanel = new Panel();

        protected ToolTip defaultToolTip = null;
        protected bool allowFreeScaling = true;

        Panel buttonHintPanel = null;
        Panel buttonHintBackground = null;
        readonly System.Collections.Generic.List<TextLabel> buttonHintGlyphLabels =
            new System.Collections.Generic.List<TextLabel>();
        readonly System.Collections.Generic.List<TextLabel> buttonHintVerbLabels =
            new System.Collections.Generic.List<TextLabel>();
        ButtonHintProfile buttonHintProfile = null;
        ButtonHintSegment[] buttonHintSegments = null;
        DaggerfallFont buttonHintFont = null;
        bool buttonHintsEnsured = false;
        float buttonHintAppliedScale;
        float buttonHintMaxScale;
        float buttonHintMaxWidth;
        bool buttonHintSdf;
        Vector2 buttonHintFirstLabelSize;
        // Wide-screen no-room toggle (HideWhenNoRoom profiles): hints
        // start hidden where the bar would overlap the panel, Select
        // toggles them.  Preference is per window instance and resets
        // on fresh push and on entering the roomy regime.
        bool buttonHintUserVisible;
        bool buttonHintVisibleNow = true;
        bool buttonHintHasRoom = true;
        bool buttonHintCovered;
        int buttonHintLastTopFrame = -1;

        /// <summary>
        /// Optional dynamic hint segments for windows whose controls change
        /// with state.  Null keeps the registered profile segments.  Return
        /// cached static arrays: the comparison in Update is by reference.
        /// </summary>
        protected virtual ButtonHintSegment[] ButtonHintSegmentsOverride
        {
            get { return null; }
        }

        public DaggerfallBaseWindow(IUserInterfaceManager uiManager, int screenWidth = 320, int screenHeight = 200)
            : base(uiManager)
        {
            // Parent panel
            parentPanel.Components.Add(nativePanel);
            parentPanel.BackgroundColor = Color.black;

            // Native panel
            nativePanel.HorizontalAlignment = HorizontalAlignment.Center;
            nativePanel.VerticalAlignment = VerticalAlignment.Middle;
            nativePanel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            nativePanel.Size = new Vector2(screenWidth, screenHeight);
            nativePanel.AutoSize = AutoSizeModes.ScaleToFit;

            // Setup default tooltip
            if (DaggerfallUnity.Settings.EnableToolTips)
            {
                defaultToolTip = new ToolTip();
                defaultToolTip.ToolTipDelay = DaggerfallUnity.Settings.ToolTipDelayInSeconds;
                defaultToolTip.BackgroundColor = DaggerfallUnity.Settings.ToolTipBackgroundColor;
                defaultToolTip.TextColor = DaggerfallUnity.Settings.ToolTipTextColor;
                defaultToolTip.Parent = nativePanel;
            }
        }

        protected DaggerfallUnity DaggerfallUnity
        {
            get { return (dfUnity != null) ? dfUnity : dfUnity = DaggerfallUnity.Instance; }
        }

        public bool IsSetup
        {
            get { return isSetup; }
            protected set { isSetup = value; }
        }

        public Panel NativePanel
        {
            get { return nativePanel; }
        }

        public override void Update()
        {
            // DaggerfallUnity must be ready
            if (dfUnity == null)
                dfUnity = DaggerfallUnity.Instance;
            if (!dfUnity.IsReady)
                return;

            // Handle retro mode UI scaling
            if (DaggerfallUnity.Settings.RetroRenderingMode != 0 && DaggerfallUnity.Settings.RetroModeAspectCorrection != 0 && allowFreeScaling)
                nativePanel.AutoSize = AutoSizeModes.ScaleFreely;
            else
                nativePanel.AutoSize = AutoSizeModes.ScaleToFit;

            // Must be setup
            if (!isSetup)
            {
                Setup();
                isSetup = true;
                UpdateButtonHints();
                return;
            }

            base.Update();
            UpdateButtonHints();

            // Update tooltip last
            if (defaultToolTip != null)
                defaultToolTip.Update();
        }

        public override void Draw()
        {
            // A popup draws its previous window before itself; only the
            // topmost window may show its hints.
            if (buttonHintPanel != null)
            {
                bool isTop = uiManager != null && uiManager.TopWindow == Value;
                // Latch covered-by-popup so the fresh-push reset in
                // UpdateButtonHints preserves the user's toggle when a
                // transient popup closes.
                buttonHintCovered = !isTop;
                buttonHintPanel.Enabled = isTop && buttonHintVisibleNow;
            }

            base.Draw();

            // Draw tooltip last
            if (defaultToolTip != null)
                defaultToolTip.Draw();
        }

        void UpdateButtonHints()
        {
            EnsureButtonHints();
            if (buttonHintPanel == null)
                return;

            ButtonHintSegment[] segments =
                ButtonHintSegmentsOverride ?? buttonHintProfile.Segments;
            if (!ReferenceEquals(segments, buttonHintSegments))
                SetButtonHints(segments);

            // Keep glyph size and background in sync with resolution and
            // font-mode changes instead of freezing them at creation.
            bool sdf = buttonHintFont != null && buttonHintFont.IsSDFCapable;
            if (sdf != buttonHintSdf)
            {
                buttonHintMaxScale = 0f;
                buttonHintMaxWidth = 0f;
            }
            float scale = ComputeButtonHintScale();
            if (scale != buttonHintAppliedScale)
            {
                ApplyButtonHintScale(scale);
                SyncButtonHintSize();
            }
            else if (sdf != buttonHintSdf ||
                     buttonHintPanel.Size.x > AScreen.width ||
                     (buttonHintGlyphLabels.Count > 0 &&
                      buttonHintGlyphLabels[0].Size != buttonHintFirstLabelSize))
            {
                SyncButtonHintSize();
            }
            buttonHintSdf = sdf;

            // Wide-screen toggle: where the bar fits neither below nor
            // above the native panel without overlapping it (Layout's
            // own clamp condition), HideWhenNoRoom profiles start
            // hidden and Select toggles them.  Roomy aspects and
            // non-opt-in profiles keep today's behaviour.  Computed
            // after Sync (Size.y is current) and every frame, so a
            // resize takes effect the same frame.
            if (buttonHintLastTopFrame >= 0 &&
                Time.frameCount - buttonHintLastTopFrame > 1 &&
                !buttonHintCovered)
            {
                // Persistent window instances keep hint fields across
                // close/reopen; a frame gap with no covered Draw means
                // a fresh push, so reset to the hidden default.
                buttonHintUserVisible = false;
            }
            buttonHintLastTopFrame = Time.frameCount;
            buttonHintCovered = false;

            {
                Rect nativeRect = nativePanel.Rectangle;
                float barHeight = buttonHintPanel.Size.y;
                bool valid = barHeight > 0f && nativeRect.width > 0f &&
                    nativeRect.height > 0f && AScreen.width > 0 &&
                    AScreen.height > 0;
                if (!valid)
                {
                    buttonHintVisibleNow = true;
                }
                else
                {
                    bool hasRoom =
                        AScreen.height - (nativeRect.yMax + 4f) >= barHeight ||
                        nativeRect.yMin - 4f >= barHeight;
                    if (hasRoom != buttonHintHasRoom)
                    {
                        // The preference only lives while constrained;
                        // a trip through the roomy regime resets it.
                        buttonHintUserVisible = false;
                        buttonHintHasRoom = hasRoom;
                    }
                    bool toggleable = buttonHintProfile != null &&
                        buttonHintProfile.HideWhenNoRoom;
                    bool isTop = uiManager != null &&
                        uiManager.TopWindow == Value;
                    if (isTop && !hasRoom && toggleable &&
                        SelectHintTogglePressed())
                    {
                        buttonHintUserVisible = !buttonHintUserVisible;
                    }
                    bool visible = hasRoom || !toggleable ||
                        buttonHintUserVisible;
                    if (visible && !buttonHintVisibleNow)
                    {
                        // Label metrics can go stale while the panel is
                        // disabled (the Draw-fed refresh never runs); one
                        // Sync on show re-measures before Layout.
                        SyncButtonHintSize();
                    }
                    buttonHintVisibleNow = visible;
                }
            }

            // Layout is recomputed from the native rectangle every frame so
            // any resolution keeps the bar on screen.
            PortableRuntimeV2ButtonHints.Layout(buttonHintPanel,
                buttonHintProfile.Anchor, nativePanel.Rectangle,
                AScreen.width, AScreen.height);
        }

        static bool SelectHintTogglePressed()
        {
            // Android guest: physical Select (KEYCODE_BUTTON_SELECT 109)
            // reaches Unity as JoystickButton11.  JoystickButton8 is L3
            // on both device and Editor — never use it for Select.
            if (Input.GetKeyDown(KeyCode.JoystickButton11))
                return true;
#if UNITY_EDITOR
            // Windows Editor/XInput pad reports Back as JoystickButton6;
            // F9 is a keyboard fallback (QuickSave is inert while a
            // window is open).  Neither is polled in player builds.
            return Input.GetKeyDown(KeyCode.JoystickButton6) ||
                Input.GetKeyDown(KeyCode.F9);
#else
            return false;
#endif
        }

        float ComputeButtonHintScale()
        {
            // Match the native panel's physical scale (which already accounts
            // for aspect and custom rects), capped like the window text.
            Rect rect = nativePanel.Rectangle;
            float logicalWidth = nativePanel.Size.x;
            float scale = logicalWidth > 0f
                ? rect.width / logicalWidth
                : AScreen.width / 320f;
            // Larger than the window text for handheld readability.  The
            // wizard screens already scale their text, so they keep the
            // smaller boost and rely on the screen-bottom layout fallback.
            float globalMultiplier = buttonHintProfile.ScaleMultiplier > 1f ? 1.1f : 1.25f;
            float desired = Mathf.Clamp(scale, 1f, 3f) *
                buttonHintProfile.ScaleMultiplier * globalMultiplier;
            if (buttonHintMaxScale > 0f && buttonHintMaxWidth == AScreen.width)
                desired = Mathf.Min(desired, buttonHintMaxScale);
            return desired;
        }

        void ApplyButtonHintScale(float scale)
        {
            buttonHintAppliedScale = scale;
            for (int i = 0; i < buttonHintGlyphLabels.Count; i++)
            {
                buttonHintGlyphLabels[i].TextScale = scale;
                buttonHintVerbLabels[i].TextScale = scale;
            }
        }

        void EnsureButtonHints()
        {
            if (buttonHintsEnsured)
                return;

            buttonHintProfile = PortableRuntimeV2ButtonHints.ForWindow(this);
            if (buttonHintProfile == null)
            {
                buttonHintsEnsured = true;
                return;
            }

            // Fetch the font before latching: a one-time failure here must
            // not permanently suppress hints for this window instance.
            try
            {
                buttonHintFont = DaggerfallUI.DefaultFont;
            }
            catch (Exception)
            {
                buttonHintFont = null;
                return;
            }
            if (buttonHintFont == null)
                return;
            buttonHintsEnsured = true;
            buttonHintAppliedScale = ComputeButtonHintScale();
            buttonHintSdf = buttonHintFont.IsSDFCapable;

            // Alignment stays None: Left/Top would make GetRectangle discard
            // the Position that Layout assigns every frame.
            buttonHintPanel = new Panel();
            buttonHintPanel.Name = "ButtonHintBar";

            buttonHintBackground = new Panel();
            buttonHintBackground.BackgroundColor = new Color(0f, 0f, 0f, 0.8f);
            buttonHintPanel.Components.Add(buttonHintBackground);

            parentPanel.Components.Add(buttonHintPanel);
            SetButtonHints(ButtonHintSegmentsOverride ?? buttonHintProfile.Segments);
        }

        TextLabel CreateButtonHintLabel(Color color)
        {
            TextLabel label = new TextLabel(buttonHintFont);
            label.TextScale = buttonHintAppliedScale;
            label.TextColor = color;
            label.Enabled = false;
            buttonHintPanel.Components.Add(label);
            return label;
        }

        void SetButtonHints(ButtonHintSegment[] segments)
        {
            buttonHintSegments = segments;
            buttonHintMaxScale = 0f;
            buttonHintMaxWidth = 0f;
            while (buttonHintGlyphLabels.Count < segments.Length)
            {
                buttonHintGlyphLabels.Add(
                    CreateButtonHintLabel(DaggerfallUI.DaggerfallDefaultTextColor));
                buttonHintVerbLabels.Add(
                    CreateButtonHintLabel(DaggerfallUI.DaggerfallInfoPanelTextColor));
            }

            for (int i = 0; i < buttonHintGlyphLabels.Count; i++)
            {
                bool active = i < segments.Length;
                buttonHintGlyphLabels[i].Enabled = active;
                buttonHintVerbLabels[i].Enabled = active;
                if (active)
                {
                    buttonHintGlyphLabels[i].Text = segments[i].Glyph;
                    buttonHintVerbLabels[i].Text = segments[i].Verb;
                }
            }
            SyncButtonHintSize();
        }

        void SyncButtonHintSize()
        {
            if (buttonHintGlyphLabels.Count > 0)
            {
                // Prime LocalScale before measuring (single-line path does
                // not query Rectangle itself).
                _ = buttonHintGlyphLabels[0].Rectangle;
            }

            // Measure with current font-mode metrics, not the cached layout
            // from before an SDF toggle (Draw would refresh too late).
            for (int i = 0; i < buttonHintGlyphLabels.Count; i++)
            {
                buttonHintGlyphLabels[i].RefreshLayout();
                buttonHintVerbLabels[i].RefreshLayout();
            }

            float padX = 6f * buttonHintAppliedScale;
            float padY = 3f * buttonHintAppliedScale;
            float gapGlyphVerb = 3f * buttonHintAppliedScale;
            float gapBetween = 9f * buttonHintAppliedScale;
            float x = padX;
            float height = 0f;
            int count = buttonHintSegments != null ? buttonHintSegments.Length : 0;
            for (int i = 0; i < count; i++)
            {
                TextLabel glyph = buttonHintGlyphLabels[i];
                TextLabel verb = buttonHintVerbLabels[i];
                glyph.Position = new Vector2(x, padY);
                x += glyph.TextWidth + gapGlyphVerb;
                verb.Position = new Vector2(x, padY);
                x += verb.TextWidth;
                if (i + 1 < count)
                    x += gapBetween;
                height = Mathf.Max(height, glyph.TextHeight, verb.TextHeight);
            }

            float width = count > 0 ? x + padX : padX * 2f;
            height += padY * 2f;

            // Long hints shrink to the screen instead of clipping on the
            // right; the fit scale is remembered until the text changes.
            if (count > 0 && width > AScreen.width && buttonHintAppliedScale > 0.1f)
            {
                float fit = Mathf.Max(0.1f, buttonHintAppliedScale * AScreen.width / width);
                if (fit < buttonHintAppliedScale * 0.999f)
                {
                    buttonHintMaxScale = fit;
                    buttonHintMaxWidth = AScreen.width;
                    ApplyButtonHintScale(fit);
                    SyncButtonHintSize();
                    return;
                }
            }

            buttonHintBackground.Position = Vector2.zero;
            buttonHintBackground.Size = new Vector2(width, height);
            buttonHintPanel.Size = new Vector2(width, height);
            if (buttonHintGlyphLabels.Count > 0)
                buttonHintFirstLabelSize = buttonHintGlyphLabels[0].Size;
        }

        protected abstract void Setup();
    }
}