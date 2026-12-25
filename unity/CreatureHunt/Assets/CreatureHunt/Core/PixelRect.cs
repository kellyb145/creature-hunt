namespace CreatureHunt.Core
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
}
