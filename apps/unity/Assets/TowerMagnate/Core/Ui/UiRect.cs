using System;
using System.Globalization;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>A rectangle in UI pixels, x to the right and y down from the top left of the panel.</summary>
    public readonly struct UiRect : IEquatable<UiRect>
    {
        public readonly float X, Y, Width, Height;

        public UiRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Right => X + Width;

        public float Bottom => Y + Height;

        public UiRect At(float x, float y) => new UiRect(x, y, Width, Height);

        public UiRect Sized(float width, float height) => new UiRect(X, Y, width, height);

        public bool Overlaps(UiRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

        public bool Equals(UiRect other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;

        public override bool Equals(object? obj) => obj is UiRect other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

        public static bool operator ==(UiRect a, UiRect b) => a.Equals(b);

        public static bool operator !=(UiRect a, UiRect b) => !a.Equals(b);

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2} x {3})", X, Y, Width, Height);
    }
}
