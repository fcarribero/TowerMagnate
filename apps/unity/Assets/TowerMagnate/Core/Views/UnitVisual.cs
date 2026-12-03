namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What the client draws for one built unit. Occupied and Inside mirror the fields of the same
    /// name in the web snapshot and can differ from Variant: a dirty hotel room can be occupied.
    /// Sleeping and disconnected have one source, Variant.
    /// </summary>
    public struct UnitVisual
    {
        public string Id;
        public string Type;
        public int X;
        public int Level;
        /// <summary>Width in cells.</summary>
        public int Width;
        /// <summary>Height in floors.</summary>
        public int Height;
        public UnitVariant Variant;
        public bool Occupied;
        public bool Inside;
        /// <summary>The seed the unit's furniture is built from: its look, or the fixed seed of its type (the three hotel room types); 0 for units drawn from fixed sprites.</summary>
        public int InteriorSeed;
        /// <summary>The unit has a look or its type a fixed seed, so InteriorSeed is a seed even when it is 0.</summary>
        public bool HasInteriorSeed;
        /// <summary>Index of the unit's toolbar category: structure 0, transport 1, offices and housing 2, hotel 3, commerce and entertainment 4, services 5.</summary>
        public byte Category;

        public bool Sleeping => Variant == UnitVariant.Sleeping;
        public bool Disconnected => Variant == UnitVariant.Disconnected;
    }
}
