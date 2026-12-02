namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of the constants of people.ts. The pool itself is `PersonPool`.</summary>
    public static class People
    {
        /// <summary>Every kind of person in a tower, in a fixed order: index = stored code.</summary>
        public static readonly string[] PersonKinds =
        {
            "officeWorker",
            "resident",
            "hotelGuest",
            "customer",
            "audience",
            "partyGuest",
            "maid",
            "police",
            "vip",
            "weddingGuest",
            "prospect",
            "builder",
            "staff",
            "courier",
            "child",
            "cleaner",
            "doctor",
        };

        /// <summary>Why a person feels stress. `calm` is stress taken off by calm cells and cars, kept as a positive amount.</summary>
        public static readonly string[] StressCauses =
        {
            "wait",
            "ride",
            "stairs",
            "queue",
            "noRoute",
            "walk",
            "noise",
            "dirt",
            "calm",
            "parking",
            "parkingPrice",
        };

        /// <summary>The person pool array that keeps the running total of each cause.</summary>
        public static readonly JsRecord<string> StressCauseFields = Records.Of<string>(
            ("wait", "causeWait"),
            ("ride", "causeRide"),
            ("stairs", "causeStairs"),
            ("queue", "causeQueue"),
            ("noRoute", "causeNoRoute"),
            ("walk", "causeWalk"),
            ("noise", "causeNoise"),
            ("dirt", "causeDirt"),
            ("calm", "causeCalm"),
            ("parking", "causeParking"),
            ("parkingPrice", "causeParkingPrice"));
    }
}
