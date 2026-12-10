using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Maps grid cells to world units. One unit is one column and 12 art pixels, a floor is 4 units,
    /// y = (levelIndex - 10) * 4, z grows away from the camera and the tower front is z = 0.
    /// Level 0 does not exist: level -1 sits directly under level 1.
    /// </summary>
    public static class WorldMap
    {
        public const int Columns = 375;
        public const int LowestLevel = -10;
        public const int HighestLevel = 104;
        public const float FloorHeight = 4f;
        public const float ArtPixel = 1f / 12f;
        public const float BedrockY = -44f;

        const int HighestIndex = 113;

        /// <summary>Dense row index: -10 is 0, -1 is 9, 1 is 10, 104 is 113.</summary>
        public static int LevelIndex(int level) => level < 0 ? level + 10 : level + 9;

        public static int LevelOfIndex(int index) => index < 10 ? index - 10 : index - 9;

        /// <summary>World y of the bottom of a floor.</summary>
        public static float FloorY(int level) => FloorYOfIndex(LevelIndex(level));

        public static float FloorYOfIndex(float index) => (index - 10f) * FloorHeight;

        /// <summary>The cell where a ray meets the tower front plane, if that is inside the tower.</summary>
        public static bool TryCellAt(Vec3 rayOrigin, Vec3 rayDirection, out int column, out int level)
        {
            column = 0;
            level = 0;
            if (!TryPointOnFront(rayOrigin, rayDirection, out var x, out var y)) return false;
            var col = (int)Math.Floor(x);
            var index = (int)Math.Floor(y / FloorHeight) + 10;
            if (col < 0 || col >= Columns || index < 0 || index > HighestIndex) return false;
            column = col;
            level = LevelOfIndex(index);
            return true;
        }

        /// <summary>
        /// The point where a ray meets z = 0. Only meaningful for a ray pointing toward the plane,
        /// which is the case for every camera ray; any other ray gives the origin's x and y.
        /// </summary>
        public static Vec3 PointOnFront(Vec3 rayOrigin, Vec3 rayDirection)
        {
            return TryPointOnFront(rayOrigin, rayDirection, out var x, out var y)
                ? new Vec3(x, y, 0f)
                : new Vec3(rayOrigin.X, rayOrigin.Y, 0f);
        }

        static bool TryPointOnFront(Vec3 origin, Vec3 direction, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            if (direction.Z <= 0f) return false;
            var t = -origin.Z / direction.Z;
            if (t < 0f) return false;
            x = origin.X + t * direction.X;
            y = origin.Y + t * direction.Y;
            return true;
        }
    }
}
