using System;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Port of levels.ts. A level is a floor number: -10 to -1 for basements, 1 to 104 above
    /// ground. There is no level 0.
    /// </summary>
    public static class Levels
    {
        public static readonly double LowestLevel = -Balance.TowerLayout.SubwayTunnelBasement;
        public static readonly double LowestBuildableLevel = -Balance.TowerLayout.UsableBasements;
        public static readonly double TopFloorLevel = Balance.TowerLayout.FloorsAboveGround;
        public static readonly double CathedralBottomLevel = TopFloorLevel + 1;
        public static readonly double HighestLevel = TopFloorLevel + CathedralFloors();
        public static readonly double LevelCount = HighestLevel - LowestLevel;

        public const double FirstColumn = 0;
        public static readonly double LastColumn = Balance.TowerLayout.SiteWidthCells - 1;

        private static double CathedralFloors()
        {
            if (!(Balance.UnitCatalog["cathedral"].Height is FixedHeight height))
            {
                throw new InvalidOperationException("The cathedral must have a fixed height");
            }
            return height.Floors;
        }

        private static bool IsInteger(double value) => !double.IsInfinity(value) && Math.Floor(value) == value;

        /// <summary>True for every level that exists in the grid, including the subway tunnel.</summary>
        public static bool IsLevel(double value) =>
            IsInteger(value) && value != 0 && value >= LowestLevel && value <= HighestLevel;

        public static bool IsColumn(double x) => IsInteger(x) && x >= FirstColumn && x <= LastColumn;

        public static bool IsBasement(double level) => level < 0;

        /// <summary>Dense index for arrays and interpolation: 0 for the lowest level, no gap at ground.</summary>
        public static double LevelToIndex(double level)
        {
            if (!IsLevel(level))
            {
                throw new ArgumentOutOfRangeException(nameof(level), "Level " + JsNumber.ToJsString(level) + " is outside the grid");
            }
            return level < 0 ? level - LowestLevel : level - LowestLevel - 1;
        }

        public static double IndexToLevel(double index)
        {
            if (!IsInteger(index) || index < 0 || index >= LevelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Level index " + JsNumber.ToJsString(index) + " is outside the grid");
            }
            var level = index + LowestLevel;
            return level < 0 ? level : level + 1;
        }

        /// <summary>The next level up, or null above the top of the grid. Level -1 is followed by level 1.</summary>
        public static double? LevelAbove(double level)
        {
            var index = LevelToIndex(level) + 1;
            return index < LevelCount ? IndexToLevel(index) : (double?)null;
        }

        /// <summary>The next level down, or null below the subway tunnel. Level 1 is followed by level -1.</summary>
        public static double? LevelBelow(double level)
        {
            var index = LevelToIndex(level) - 1;
            return index >= 0 ? IndexToLevel(index) : (double?)null;
        }

        /// <summary>"S1" to "S10" for basements, the plain number otherwise.</summary>
        public static string LevelLabel(double level) =>
            IsBasement(level) ? "S" + JsNumber.ToJsString(-level) : JsNumber.ToJsString(level);
    }
}
