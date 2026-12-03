namespace TowerMagnate.Client.Core
{
    public enum PlacementKind : byte
    {
        Blast,
        Helicopter,
        Water,
        Santa,
    }

    /// <summary>
    /// A sprite of a transient effect at a world position (SpritePlacement of eventPlan.ts). On a level,
    /// X is world art pixels and Y art pixels down from the top of the level. In the sky (Sky true, the
    /// TS level null) Y is world art pixels down from the top of the world, as levelTop measures it.
    /// </summary>
    public struct SpritePlacement
    {
        public PlacementKind Kind;
        public bool Sky;
        public int Level;
        public int X;
        public int Y;
        public string Sprite;

        /// <summary>The key of eventPlan.ts, for tests. Allocates.</summary>
        public string Key => Kind switch
        {
            PlacementKind.Blast => "blast:" + Level + ":" + X / Metrics.TileWidth,
            PlacementKind.Helicopter => "helicopter",
            PlacementKind.Water => "water",
            _ => "santa",
        };
    }
}
