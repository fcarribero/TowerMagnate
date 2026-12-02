using System.Collections.Generic;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>A stair's place on the grid: its leftmost column and its level.</summary>
    public readonly struct StairsSpan
    {
        public StairsSpan(double x, double level)
        {
            X = x;
            Level = level;
        }

        public double X { get; }
        public double Level { get; }
    }

    /// <summary>Port of stairs-spacing.ts.</summary>
    public static class StairsSpacing
    {
        /// <summary>Free columns that must separate two stairs on the same level.</summary>
        public const double MinStairsGap = 8;

        /// <summary>Whether stairs at `x` with `width` columns on `level` would sit closer than the minimum gap to any of `others`.</summary>
        public static bool StairsTooClose(IEnumerable<StairsSpan> others, double x, double width, double level)
        {
            foreach (var other in others)
            {
                if (other.Level != level) continue;
                var gap = x < other.X ? other.X - (x + width) : x - (other.X + width);
                if (gap < MinStairsGap) return true;
            }
            return false;
        }

        /// <summary>The same check against units; each one is taken as a span at its own column and level.</summary>
        public static bool StairsTooClose(IEnumerable<Unit> others, double x, double width, double level)
        {
            var spans = new List<StairsSpan>();
            foreach (var other in others) spans.Add(new StairsSpan(other.X, other.Level));
            return StairsTooClose(spans, x, width, level);
        }
    }
}
