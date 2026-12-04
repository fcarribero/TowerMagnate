namespace TowerMagnate.Client.Core
{
    /// <summary>A construction site: a unit that is paid for and not built yet.</summary>
    public struct SiteVisual
    {
        public string Id;
        public string Type;
        public int X;
        public int Level;
        public int Width;
        public int Height;
        /// <summary>Empty, or Disconnected when no route reaches the site.</summary>
        public UnitVariant Variant;
        /// <summary>Percent built, 0 to 100, rounded down.</summary>
        public int Percent;
        /// <summary>A venue type outside its opening hours: the site shows the closed unit, as planUnit draws it.</summary>
        public bool Closed;
        /// <summary>The band of the site's price against the appraisal of its type, for the Precios overlay; None for a type with no price or while another overlay is on.</summary>
        public PriceLevel PriceLevel;
    }
}
