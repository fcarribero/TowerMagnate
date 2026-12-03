namespace TowerMagnate.Client.Core
{
    /// <summary>A prop kind and its width in tiles; the sprite is "rooftop/kind" or "lobby/kind" in its atlas.</summary>
    public readonly struct PropKind
    {
        public readonly string Kind;
        public readonly int WidthTiles;
        /// <summary>Relative chance of being picked when it fits.</summary>
        public readonly int Weight;
        /// <summary>Lobby props only: also allowed in sky lobbies.</summary>
        public readonly bool Sky;

        public PropKind(string kind, int widthTiles, int weight, bool sky = false)
        {
            Kind = kind;
            WidthTiles = widthTiles;
            Weight = weight;
            Sky = sky;
        }
    }
}
