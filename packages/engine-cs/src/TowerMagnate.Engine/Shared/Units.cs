namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of units.ts: the unit type names and the shaft maps. The unit types are plain strings, as in the state.</summary>
    public static class Units
    {
        public static readonly string[] UnitTypes =
        {
            "floor",
            "lobby",
            "stairs",
            "escalator",
            "standard-elevator",
            "office",
            "condo",
            "fast-food",
            "single-room",
            "double-room",
            "suite",
            "housekeeping",
            "security",
            "service-elevator",
            "restaurant",
            "retail-shop",
            "cinema",
            "party-hall",
            "express-elevator",
            "medical-center",
            "parking-ramp",
            "parking-space",
            "recycling-center",
            "subway-station",
            "cathedral",
            "obrador",
            "cleaning-room",
            "garden",
            "lounge",
            "library",
            "gym",
            "daycare",
            "spa",
            "coworking",
            "data-center",
            "terrace",
            "viewpoint",
            "rooftop-pool",
            "helipad",
        };

        public static readonly string[] PriceLevels = { "high", "normal", "low", "minimum" };

        public static readonly string[] ShaftTypes = { "standard", "service", "express" };

        public static readonly JsRecord<string> ShaftUnitTypes = Records.Of<string>(
            ("standard", "standard-elevator"),
            ("service", "service-elevator"),
            ("express", "express-elevator"));
    }
}
