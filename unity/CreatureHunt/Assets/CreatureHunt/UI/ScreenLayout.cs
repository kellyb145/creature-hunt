using System;

namespace CreatureHunt.UI
{
    /// <summary>A rectangle in screen pixels, measured from the bottom left like Unity's screen.</summary>
    public readonly struct PixelRect
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Width;
        public readonly float Height;

        public PixelRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Right => X + Width;
        public float Top => Y + Height;

        public bool Contains(float x, float y) => x >= X && x <= Right && y >= Y && y <= Top;

        public bool Overlaps(PixelRect other) => X < other.Right && other.X < Right && Y < other.Top && other.Y < Top;

        public bool IsInside(PixelRect area) => X >= area.X - 0.01f && Y >= area.Y - 0.01f && Right <= area.Right + 0.01f && Top <= area.Top + 0.01f;

        public override string ToString() => $"({X:0},{Y:0} {Width:0}x{Height:0})";
    }

    public sealed class ScreenLayoutResult
    {
        /// <summary>One per ScreenButton, in the order of that enum.</summary>
        public PixelRect[] Buttons;
        public PixelRect Message;
        public PixelRect Why;
        public PixelRect Status;

        /// <summary>The small button to the game, in the top right corner.</summary>
        public PixelRect Back;

        public float ButtonFontSize;
        public float MessageFontSize;
        public float SmallFontSize;
    }

    /// <summary>
    /// Where everything goes, worked out from the iPad's safe area, so one layout fits the 10.2-inch and the 11-inch iPad in
    /// either orientation. Two rows of four buttons along the bottom; the message at the top; the middle stays free for the dot.
    /// </summary>
    public static class ScreenLayout
    {
        const float MinButtonHeight = 88f;

        public static ScreenLayoutResult Compute(PixelRect area)
        {
            float unit = Math.Min(area.Width, area.Height);
            float margin = 0.02f * unit;
            float gap = 0.012f * unit;
            float buttonHeight = Math.Max(0.1f * unit, MinButtonHeight);
            float buttonWidth = (area.Width - 2 * margin - 3 * gap) / 4f;
            float lineHeight = 0.035f * unit;

            float lowRow = area.Y + margin;
            float highRow = lowRow + buttonHeight + gap;
            PixelRect Cell(int column, float y) => new PixelRect(area.X + margin + column * (buttonWidth + gap), y, buttonWidth, buttonHeight);

            var buttons = new PixelRect[Enum.GetValues(typeof(ScreenButton)).Length];
            buttons[(int)ScreenButton.Scan] = Cell(0, lowRow);
            buttons[(int)ScreenButton.SaveRoom] = Cell(1, lowRow);
            buttons[(int)ScreenButton.ReopenRoom] = Cell(2, lowRow);
            buttons[(int)ScreenButton.Results] = Cell(3, lowRow);
            buttons[(int)ScreenButton.Host] = Cell(0, highRow);
            buttons[(int)ScreenButton.Join] = Cell(1, highRow);
            buttons[(int)ScreenButton.PlaceCreature] = Cell(2, highRow);
            buttons[(int)ScreenButton.Measure] = Cell(3, highRow);

            float width = area.Width - 2 * margin;
            float statusY = highRow + buttonHeight + gap;
            float whyY = statusY + lineHeight;
            float messageHeight = 0.12f * unit;
            float backWidth = 0.2f * unit, backHeight = 0.07f * unit;

            return new ScreenLayoutResult
            {
                Buttons = buttons,
                Status = new PixelRect(area.X + margin, statusY, width, lineHeight),
                Why = new PixelRect(area.X + margin, whyY, width, 2 * lineHeight),
                Message = new PixelRect(area.X + margin, area.Top - margin - messageHeight, width - backWidth - gap, messageHeight),
                Back = new PixelRect(area.Right - margin - backWidth, area.Top - margin - backHeight, backWidth, backHeight),
                ButtonFontSize = buttonHeight * 0.26f,
                MessageFontSize = 0.03f * unit,
                SmallFontSize = 0.022f * unit,
            };
        }
    }
}
