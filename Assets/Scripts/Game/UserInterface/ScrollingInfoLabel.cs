// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:
// Multi-line item info label for the inventory panel.
//
// The classic info panel is far too narrow for a readable font: text at the
// default 5x7 size wrapped into two or three pieces per stat line and the panel
// became unreadable. This label does not wrap. Each game text line is drawn as
// one line; when a line is wider than the label it scrolls left until its end is
// visible, pauses, travels back, pauses, and repeats. Lines that fit never move.

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;

namespace DaggerfallWorkshop.Game.UserInterface
{
    public class ScrollingInfoLabel : BaseScreenComponent
    {
        const float scrollSpeed = 28f;   // classic pixels per second
        const float edgePause = 1.2f;    // seconds held at each end
        const float endPadding = 4f;     // gap between the line end and the right edge
        const float minOverflow = 1f;    // shorter overflows are not worth moving

        class ScrollLine
        {
            public TextLabel label;
            public float overflow;
            public float offset;
            public int phase;   // 0 hold at start, 1 to end, 2 hold at end, 3 back
            public float timer;
        }

        DaggerfallFont font;
        float textScale = 1f;
        int lineLeading = 0;
        Color textColor = DaggerfallUI.DaggerfallDefaultTextColor;
        Color shadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
        Vector2 shadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
        readonly List<ScrollLine> lines = new List<ScrollLine>();
        float lastAdvanceTime = -1f;
        // overflow is measured from Size and TextScale when a line is added, so a
        // label resized or rescaled afterwards (HUD scale, inventory panel) needs
        // the measurement taken again instead of scrolling by a stale amount.
        bool layoutDirty;

        public DaggerfallFont Font
        {
            get { return font != null ? font : DaggerfallUI.DefaultFont; }
            set { font = value; layoutDirty = true; }
        }

        public float TextScale
        {
            get { return textScale; }
            set { textScale = value; layoutDirty = true; }
        }

        public int LineLeading
        {
            get { return lineLeading; }
            set { lineLeading = value; layoutDirty = true; }
        }

        public int LineCount
        {
            get { return lines.Count; }
        }

        public override Vector2 Size
        {
            get { return base.Size; }
            set { base.Size = value; layoutDirty = true; }
        }

        public Color TextColor
        {
            get { return textColor; }
            set { textColor = value; }
        }

        public Color ShadowColor
        {
            get { return shadowColor; }
            set { shadowColor = value; }
        }

        public Vector2 ShadowPosition
        {
            get { return shadowPosition; }
            set { shadowPosition = value; }
        }

        /// <summary>
        /// Rebuilds the label from the same token stream the window already
        /// produces for the item info panel.
        /// </summary>
        public void SetText(TextFile.Token[] tokens)
        {
            Clear();

            if (tokens == null)
                return;

            StringBuilder current = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                TextFile.Token token = tokens[i];
                switch (token.formatting)
                {
                    case TextFile.Formatting.Text:
                    case TextFile.Formatting.TextHighlight:
                    case TextFile.Formatting.TextQuestion:
                    case TextFile.Formatting.TextAnswer:
                        if (token.text != null)
                            current.Append(token.text);
                        break;

                    case TextFile.Formatting.NewLine:
                    case TextFile.Formatting.Nothing:
                    case TextFile.Formatting.JustifyLeft:
                    case TextFile.Formatting.JustifyCenter:
                    case TextFile.Formatting.EndOfRecord:
                        AddLine(current.ToString());
                        current.Length = 0;
                        break;
                }
            }
            AddLine(current.ToString());
        }

        public void Clear()
        {
            lines.Clear();
            lastAdvanceTime = -1f;
        }

        // Advances the scroll state. Driven from Draw, not Update: Draw runs for
        // every visible frame of the inventory window, while component updates
        // depend on the whole window update path.
        void Advance(float dt)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                ScrollLine line = lines[i];
                if (line.overflow < minOverflow)
                    continue;

                switch (line.phase)
                {
                    case 0: // hold at the start of the line
                        line.timer += dt;
                        if (line.timer >= edgePause)
                        {
                            line.phase = 1;
                            line.timer = 0f;
                        }
                        break;

                    case 1: // travel until the last character is visible
                        line.offset -= scrollSpeed * dt;
                        // Stop a few pixels past the overflow so the tail never
                        // sits flush against the panel border.
                        if (line.offset <= -(line.overflow + endPadding))
                        {
                            line.offset = -(line.overflow + endPadding);
                            line.phase = 2;
                            line.timer = 0f;
                        }
                        break;

                    case 2: // hold at the end of the line
                        line.timer += dt;
                        if (line.timer >= edgePause)
                        {
                            line.phase = 3;
                            line.timer = 0f;
                        }
                        break;

                    case 3: // travel back
                        line.offset += scrollSpeed * dt;
                        if (line.offset >= 0f)
                        {
                            line.offset = 0f;
                            line.phase = 0;
                            line.timer = 0f;
                        }
                        break;
                }

                // HorzPixelScrollOffset is added to the glyph position before the
                // text scale is applied, so a local-unit offset has to be
                // converted back into unscaled glyph pixels; otherwise the line
                // stops short of its own end by the scale factor.
                line.label.HorzPixelScrollOffset =
                    textScale > 0f ? line.offset / textScale : line.offset;
            }
        }

        public override void Draw()
        {
            base.Draw();

            if (layoutDirty)
                Relayout();

            float now = Time.unscaledTime;
            if (lastAdvanceTime < 0f)
                lastAdvanceTime = now;
            float dt = Mathf.Clamp(now - lastAdvanceTime, 0f, 0.1f);
            lastAdvanceTime = now;
            Advance(dt);

            for (int i = 0; i < lines.Count; i++)
            {
                ScrollLine line = lines[i];
                // Break on the bottom edge, not the top: a line whose top is
                // still inside the panel but whose glyphs cross the border would
                // otherwise render as a clipped sliver over the frame art.
                if (line.label.Position.y + line.label.TextHeight > Size.y)
                    break;
                line.label.Draw();
            }
        }

        void AddLine(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            float y = 0f;
            if (lines.Count > 0)
            {
                TextLabel previous = lines[lines.Count - 1].label;
                y = previous.Position.y + previous.TextHeight + lineLeading;
            }

            TextLabel label = new TextLabel();
            label.Parent = this; // establish parent before layout
            label.AutoSize = AutoSizeModes.None;
            label.Font = Font;
            label.TextScale = textScale;
            label.TextColor = textColor;
            label.ShadowColor = shadowColor;
            label.ShadowPosition = shadowPosition;
            label.WrapText = false;
            label.WrapWords = false;
            label.RestrictedRenderAreaCoordinateType = RestrictedRenderArea_CoordinateType.ParentCoordinates;
            label.RectRestrictedRenderArea = new Rect(0f, 0f, Size.x, Size.y);
            label.Position = new Vector2(0f, y);
            label.Text = text;

            ScrollLine line = new ScrollLine();
            line.label = label;
            line.overflow = Mathf.Max(0f, label.TextWidth - Size.x);
            line.offset = 0f;
            line.phase = 0;
            line.timer = 0f;
            lines.Add(line);
        }

        // Takes the measurements again after Size, TextScale, Font or LineLeading
        // changed.  overflow decides whether a line scrolls and how far, and the
        // line positions depend on each line's scaled height, so both have to be
        // recomputed instead of scrolling by the amount measured at AddLine.
        void Relayout()
        {
            layoutDirty = false;

            float y = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                ScrollLine line = lines[i];
                TextLabel label = line.label;
                label.Font = Font;
                label.TextScale = textScale;
                label.RectRestrictedRenderArea = new Rect(0f, 0f, Size.x, Size.y);
                label.Position = new Vector2(0f, y);

                line.overflow = Mathf.Max(0f, label.TextWidth - Size.x);
                if (line.overflow < minOverflow)
                {
                    // A line that fits now must stop travelling: leaving it
                    // mid-offset would cut off its own start.
                    line.offset = 0f;
                    line.phase = 0;
                    line.timer = 0f;
                }
                else
                {
                    line.offset = Mathf.Clamp(line.offset, -(line.overflow + endPadding), 0f);
                }

                // Same conversion Advance() applies: the offset is a local-unit
                // distance, the label takes unscaled glyph pixels.
                label.HorzPixelScrollOffset =
                    textScale > 0f ? line.offset / textScale : line.offset;

                y = label.Position.y + label.TextHeight + lineLeading;
            }
        }
    }
}
