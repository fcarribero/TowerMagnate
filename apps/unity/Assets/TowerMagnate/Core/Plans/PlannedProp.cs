namespace TowerMagnate.Client.Core
{
    /// <summary>A planned prop: its kind, the first tile column it covers and its width.</summary>
    public readonly struct PlannedProp
    {
        public readonly string Kind;
        public readonly int Column;
        public readonly int WidthTiles;

        public PlannedProp(string kind, int column, int widthTiles)
        {
            Kind = kind;
            Column = column;
            WidthTiles = widthTiles;
        }
    }
}
