using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>The camera's numbers: distance for a zoom stop, visible area, limits, zoom anchoring and clip planes.</summary>
    public static class CameraMath
    {
        public const float DefaultFovDegrees = 10f;
        public static readonly int[] ZoomStops = { 1, 2, 3, 4 };
        public const float ZoomEaseSeconds = 0.15f;
        /// <summary>The highest zoom a screenshot may ask for, past the player's stops, to look at props up close.</summary>
        public const int CloseUpZoom = 8;
        public const float SideMarginColumns = 40f;
        public const float TopMarginUnits = 40f;

        const float RadiansPerDegree = (float)(Math.PI / 180.0);
        const float TowerCentreX = WorldMap.Columns / 2f;

        static float MinX => -SideMarginColumns;
        static float MaxX => WorldMap.Columns + SideMarginColumns;
        static float MinY => WorldMap.BedrockY;
        static float MaxY => WorldMap.FloorY(WorldMap.HighestLevel) + TopMarginUnits;

        static float HalfTan(float fovDegrees) => (float)Math.Tan(fovDegrees * RadiansPerDegree / 2.0);

        /// <summary>Camera distance to z = 0 that shows one art pixel (1/8 unit) as <paramref name="zoom"/> screen pixels.</summary>
        public static float DistanceForZoom(float screenHeightPixels, float zoom, float fovDegrees)
        {
            return screenHeightPixels / (8f * zoom) / 2f / HalfTan(fovDegrees);
        }

        /// <summary>Width and height in world units seen at z = 0.</summary>
        public static Vec2 VisibleSize(float screenWidth, float screenHeight, float distance, float fovDegrees)
        {
            var height = 2f * distance * HalfTan(fovDegrees);
            return new Vec2(height * screenWidth / screenHeight, height);
        }

        /// <summary>
        /// Keeps the visible rectangle inside x [-40, 415] and y [-44, 452]. An axis wider than its range
        /// is centred on the range. The bottom inset is a strip of screen covered by the UI: the rows above it
        /// may reach the bottom limit, so the camera may sit that much lower.
        /// </summary>
        public static Vec2 ClampCenter(Vec2 center, Vec2 visible, float bottomInsetUnits)
        {
            return new Vec2(
                ClampAxis(center.X, visible.X / 2f, MinX, MaxX, TowerCentreX),
                ClampAxis(center.Y, visible.Y / 2f, MinY - bottomInsetUnits, MaxY, (MinY + MaxY) / 2f - bottomInsetUnits / 2f));
        }

        static float ClampAxis(float value, float half, float min, float max, float whenTooWide)
        {
            var low = min + half;
            var high = max - half;
            if (low > high) return whenTooWide;
            return Math.Min(high, Math.Max(low, value));
        }

        /// <summary>The new centre after the distance changes, so the world point at the anchor stays under the same screen spot.</summary>
        public static Vec2 ZoomAround(Vec2 center, Vec2 anchorWorld, float fromDistance, float toDistance)
        {
            var scale = toDistance / fromDistance;
            return new Vec2(anchorWorld.X + (center.X - anchorWorld.X) * scale, anchorWorld.Y + (center.Y - anchorWorld.Y) * scale);
        }

        /// <summary>Tower centred sideways, with the ground and two basement floors in view: the bottom edge is half a unit under level -2.</summary>
        public static Vec2 StartCenter(Vec2 visible)
        {
            return new Vec2(TowerCentreX, WorldMap.FloorY(-2) - 0.5f + visible.Y / 2f);
        }

        public static (float near, float far) ClipPlanes(float distance)
        {
            return (Math.Max(0.3f, distance - 60f), distance + 4000f);
        }
    }
}
