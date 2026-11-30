// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Numidium
//
// Notes:
// Port: the history text is scaled with the same factor as the log book
// (DFU_TEXT_SCALE_HISTORY, default DFU_TEXT_SCALE_LOG) and word-wrapped to the
// book page, because the stock 5x7 glyphs are unreadable on the 640x480
// handheld. Paging now walks measured pages instead of a fixed 21 lines.
// The right stick pages the book through the shared stick-scroll driver.

using UnityEngine;
using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public class DaggerfallPlayerHistoryWindow : DaggerfallPopupWindow, IStickScrollable
    {
        const string nativeImgName = "LGBK00I0.IMG";
        const int extraLeading = 0;

        // Book page text area: the text starts at the stock position and is
        // wrapped to the page instead of running off the right edge.
        const int pageX = 20;
        const int pageY = 25;
        const int pageWidth = 272;
        const int pageBottom = 176;

        Texture2D nativeTexture;
        DaggerfallFont currentFont;
        List<TextLabel> pageLabels = new List<TextLabel>();
        List<int> pageStarts = new List<int>();
        int pageIndex = 0;
        float textScale = 1f;

        bool isCloseWindowDeferred = false;

        public int ClassId { get; protected set; }

        public DaggerfallPlayerHistoryWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
        }

        protected override void Setup()
        {
            // Load native texture
            nativeTexture = DaggerfallUI.GetTextureFromImg(nativeImgName);
            if (!nativeTexture)
                throw new Exception("DaggerfallPlayerHistoryWindow: Could not load native texture.");

            // Setup native panel background
            NativePanel.BackgroundTexture = nativeTexture;

            // Load default pixel font
            ChangeFont(DaggerfallFont.FontName.FONT0003);

            // Add buttons
            Button nextPageButton = DaggerfallUI.AddButton(new Rect(208, 188, 14, 8), NativePanel);
            nextPageButton.OnMouseClick += NextPageButton_OnMouseClick;
            nextPageButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.HistoryNextPage);

            Button previousPageButton = DaggerfallUI.AddButton(new Rect(181, 188, 14, 48), NativePanel);
            previousPageButton.OnMouseClick += PreviousPageButton_OnMouseClick;
            previousPageButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.HistoryPreviousPage);

            Button exitButton = DaggerfallUI.AddButton(new Rect(277, 187, 32, 10), NativePanel);
            exitButton.OnMouseClick += ExitButton_OnMouseClick;
            exitButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.HistoryExit);
            exitButton.OnKeyboardEvent += ExitButton_OnKeyboardEvent;

            BuildPages();
            LayoutPage();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);

            NativePanel.OnMouseScrollDown += NativePanel_OnMouseScrollDown;
            NativePanel.OnMouseScrollUp += NativePanel_OnMouseScrollUp;
        }

        private void NextPageButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (MoveNextPage())
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
                LayoutPage();
            }
        }

        private void PreviousPageButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (MovePreviousPage())
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
                LayoutPage();
            }
        }

        private void NativePanel_OnMouseScrollDown(BaseScreenComponent sender)
        {
            if (MoveNextPage())
            {
                LayoutPage();
            }
        }

        private void NativePanel_OnMouseScrollUp(BaseScreenComponent sender)
        {
            if (MovePreviousPage())
            {
                LayoutPage();
            }
        }

        private void ExitButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            pageIndex = 0; // Go back to the first page
            CloseWindow();
        }

        protected void ExitButton_OnKeyboardEvent(BaseScreenComponent sender, Event keyboardEvent)
        {
            if (keyboardEvent.type == EventType.KeyDown)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                isCloseWindowDeferred = true;
            }
            else if (keyboardEvent.type == EventType.KeyUp && isCloseWindowDeferred)
            {
                isCloseWindowDeferred = false;
                pageIndex = 0; // Go back to the first page
                CloseWindow();
            }
        }

        public override void OnPush()
        {
            if (IsSetup)
            {
                BuildPages();
                LayoutPage();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
            }
        }

        /// <summary>
        /// Right-stick paging. Same step as the page arrows and the mouse wheel,
        /// negated so a stick pushed up moves back, exactly like the log book.
        /// Returns false at the ends so the driver stops repeating.
        /// </summary>
        public bool StickScroll(int steps)
        {
            if (steps == 0)
                return false;

            bool moved = steps > 0 ? MovePreviousPage() : MoveNextPage();
            if (moved)
                LayoutPage();
            return moved;
        }

        /// <summary>
        /// Measures the wrapped back story and records the first entry of every
        /// page. Page height depends on the scaled text, so a fixed line count
        /// would either clip the last line or leave the page half empty.
        /// </summary>
        void BuildPages()
        {
            pageStarts.Clear();
            pageStarts.Add(0);

            textScale = PortableRuntimeV2TextScale.FactorFor("HISTORY");

            List<string> story = BackStory();
            if (story == null || story.Count == 0)
                return;

            TextLabel probe = new TextLabel(currentFont);
            probe.TextScale = textScale;
            probe.MaxWidth = pageWidth;
            probe.WrapText = true;
            probe.WrapWords = true;

            int start = 0;
            while (start < story.Count)
            {
                int height = 0;
                int index = start;
                while (index < story.Count)
                {
                    probe.Text = story[index];
                    int lineHeight = Mathf.Max(1, probe.TextHeight);
                    if (index > start && height + lineHeight > pageBottom - pageY)
                        break;
                    height += lineHeight + extraLeading;
                    index++;
                }
                if (index == start)
                    index = start + 1; // a single entry taller than the page
                if (index >= story.Count)
                    break;
                pageStarts.Add(index);
                start = index;
            }
        }

        void LayoutPage()
        {
            ClearPage();

            List<string> story = BackStory();
            if (story == null || story.Count == 0)
                return;

            pageIndex = Mathf.Clamp(pageIndex, 0, pageStarts.Count - 1);
            int start = pageStarts[pageIndex];
            int end = pageIndex + 1 < pageStarts.Count ? pageStarts[pageIndex + 1]
                                                       : story.Count;
            int y = pageY;

            for (int i = start; i < end && i < story.Count; i++)
            {
                TextLabel label = DaggerfallUI.AddTextLabel(currentFont, new Vector2(pageX, y), story[i], NativePanel);
                label.TextScale = textScale;
                label.MaxWidth = pageWidth;
                label.WrapText = true;
                label.WrapWords = true;
                label.HorizontalAlignment = HorizontalAlignment.None;
                label.TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
                label.ShadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
                label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
                pageLabels.Add(label);

                y += Mathf.Max(1, label.TextHeight) + extraLeading;
            }
        }

        List<string> BackStory()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return null;
            return GameManager.Instance.PlayerEntity.BackStory;
        }

        void ClearPage()
        {
            foreach (TextLabel label in pageLabels)
            {
                NativePanel.Components.Remove(label);
            }
            pageLabels.Clear();
        }

        void ChangeFont(DaggerfallFont.FontName fontName)
        {
            currentFont = DaggerfallUI.Instance.GetFont(fontName);
        }

        bool MoveNextPage()
        {
            if (pageIndex + 1 < pageStarts.Count)
            {
                pageIndex++;
                return true;
            }

            return false;
        }

        bool MovePreviousPage()
        {
            if (pageIndex > 0)
            {
                pageIndex--;
                return true;
            }

            return false;
        }
    }
}
