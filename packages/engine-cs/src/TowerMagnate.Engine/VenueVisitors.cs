namespace TowerMagnate.Engine
{
    /// <summary>
    /// How an outside customer comes in: by the street, at the left or right end of the lobby, or by
    /// the subway at a station column (TS `CustomerEntrance`, a union on `kind`).
    /// </summary>
    public sealed class CustomerEntrance
    {
        private CustomerEntrance(string kind, bool onRight, double column)
        {
            Kind = kind;
            OnRight = onRight;
            Column = column;
        }

        /// <summary>"street" or "subway".</summary>
        public string Kind { get; }
        /// <summary>Street entrances only.</summary>
        public bool OnRight { get; }
        /// <summary>Subway entrances only.</summary>
        public double Column { get; }

        public static CustomerEntrance Street(bool onRight) => new CustomerEntrance("street", onRight, 0);

        public static CustomerEntrance Subway(double column) => new CustomerEntrance("subway", false, column);
    }

    /// <summary>
    /// Port of venue-visitors.ts. So far only the `CustomerEntrance` type above, which outside-entrances
    /// needs (Task 10); the visitors themselves come with Task 12.
    /// </summary>
    public static class VenueVisitors
    {
    }
}
