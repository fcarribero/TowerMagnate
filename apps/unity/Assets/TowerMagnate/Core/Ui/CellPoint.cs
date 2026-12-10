using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// A point on the tower front in cell coordinates: X in columns, fractional so a pick can test a
    /// person's 12 x 24 art pixel frame, and the level under the point.
    /// </summary>
    public readonly struct CellPoint
    {
        public readonly float X;
        public readonly int Level;

        public CellPoint(float x, int level)
        {
            X = x;
            Level = level;
        }

        /// <summary>The column the point is in.</summary>
        public int Column => (int)Math.Floor(X);

        public override string ToString() => "(" + X + ", " + Level + ")";
    }

    /// <summary>A rectangle of cells: the first column, the bottom level, the width in columns and the height in levels.</summary>
    public readonly struct CellRect : IEquatable<CellRect>
    {
        public readonly int X;
        public readonly int Level;
        public readonly int Width;
        public readonly int Floors;

        public CellRect(int x, int level, int width, int floors)
        {
            X = x;
            Level = level;
            Width = width;
            Floors = floors;
        }

        public bool Equals(CellRect other) => X == other.X && Level == other.Level && Width == other.Width && Floors == other.Floors;

        public override bool Equals(object? obj) => obj is CellRect other && Equals(other);

        public override int GetHashCode() => ((X * 397 ^ Level) * 397 ^ Width) * 397 ^ Floors;

        public override string ToString() => "x " + X + " level " + Level + " width " + Width + " floors " + Floors;
    }
}
