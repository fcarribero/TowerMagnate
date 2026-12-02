using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of unit-parking.ts. `UnitParking` of TS is the text "has" or "missing" here.</summary>
    public static class UnitParking
    {
        /// <summary>Whether the drivers of a unit find a parking space: "has".</summary>
        public const string Has = "has";
        /// <summary>Whether the drivers of a unit find a parking space: "missing".</summary>
        public const string Missing = "missing";

        /// <summary>Units whose people's parking counts for the unit: their office or hotel room.</summary>
        private static readonly double[] UnitDriverKinds =
        {
            Array.IndexOf(Shared.People.PersonKinds, "officeWorker"),
            Array.IndexOf(Shared.People.PersonKinds, "hotelGuest"),
        };

        private static bool IsDriverKind(double kind) => Array.IndexOf(UnitDriverKinds, kind) >= 0;

        /// <summary>
        /// The parking of each unit, by unit number (people spec 17.3): from 3 stars, a unit misses parking
        /// while any of its office workers or guests still feels a recent failure to park, for a full lot
        /// or a price they would not pay, and has it while one of them is parked. Units with neither, and
        /// every unit under 3 stars, are left out. The map is only looked up, never enumerated.
        /// </summary>
        public static Dictionary<double, string> ParkingByUnit(TowerState state)
        {
            var byUnit = new Dictionary<double, string>();
            if (state.Stars < 3) return byUnit;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsDriverKind(pool.Kind[slot])) continue;
                var unit = pool.HomeUnit[slot];
                if (unit <= 0) continue;
                var failed = pool.CauseParking[slot] + pool.CauseParkingPrice[slot];
                if (failed > 0) byUnit[unit] = Missing;
            }
            foreach (var person in state.Parking.Spaces.Keys)
            {
                var slot = People.SlotOfPerson(pool, double.Parse(person, System.Globalization.CultureInfo.InvariantCulture));
                if (slot < 0 || !IsDriverKind(pool.Kind[slot])) continue;
                var unit = pool.HomeUnit[slot];
                if (unit > 0 && !byUnit.ContainsKey(unit)) byUnit[unit] = Has;
            }
            return byUnit;
        }
    }
}
