namespace TowerMagnate.Client.Core
{
    /// <summary>The evaluation grade the Evaluación overlay shows; None for a unit that is not evaluated or has no grade yet.</summary>
    public enum UnitGrade { None, Good, Fair, Poor }

    /// <summary>
    /// The band of a priced unit's price against its appraisal, as the Precios overlay shows it;
    /// None for a type with no price. The engine gives High, Normal or Low; Minimum is in the
    /// spec's legend only.
    /// </summary>
    public enum PriceLevel { None, High, Normal, Low, Minimum }

    /// <summary>A hotel room's state for the Hotel overlay; None for anything but a hotel room.</summary>
    public enum RoomState { None, Clean, Occupied, Dirty, Infested }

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
        /// <summary>The unit is on the market (Unit.Listed); a type that cannot be listed counts as listed, as planUnit reads a missing `listed`.</summary>
        public bool Listed;
        /// <summary>A tenant holds a lease: a retail shop without one is drawn empty.</summary>
        public bool Leased;
        /// <summary>The for rent tape: a listed office or retail shop that is drawn empty (planUnit's availability).</summary>
        public bool ForRent;
        /// <summary>The for sale tape: a listed condo that is drawn empty.</summary>
        public bool ForSale;
        /// <summary>Black garbage bags in the unit's pile, 0 for none.</summary>
        public byte Garbage;
        /// <summary>A crew venue (VENUE_STAFF) whose crew is not all inside: drawn closed or empty.</summary>
        public bool Crewless;
        /// <summary>A venue with opening hours that is outside them and serves nobody: drawn closed.</summary>
        public bool Closed;
        /// <summary>The overlays' values (the snapshot's overlays block): grade, price band and hotel room state.</summary>
        public UnitGrade Grade;
        public PriceLevel PriceLevel;
        public RoomState RoomState;

        public bool Sleeping => Variant == UnitVariant.Sleeping;
        public bool Disconnected => Variant == UnitVariant.Disconnected;
    }
}
