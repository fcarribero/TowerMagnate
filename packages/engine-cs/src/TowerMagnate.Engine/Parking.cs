using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of parking.ts. Only `Unpark`, which people.ts needs to remove a person, and `Touches`,
    /// `ConnectedRamps` and `ConnectedSpaces`, which unit-connections needs; the rest of the module
    /// comes with Task 12.
    /// </summary>
    public static class Parking
    {
        /// <summary>
        /// The person's vehicle leaves the tower and their space is free again. The stay is paid on the
        /// way out: every hour begun costs the parking price (people spec 17.4).
        /// </summary>
        public static void Unpark(TowerState state, double personId)
        {
            var parking = state.Parking;
            var key = JsNumber.ToJsString(personId);
            if (!parking.Spaces.ContainsKey(key)) return;
            var since = parking.ParkedAt.TryGetValue(key, out var parkedAt) ? parkedAt : state.Step;
            parking.Spaces.Remove(key);
            parking.ParkedAt.Remove(key);
            var fee = Math.Ceiling(JsMath.Max(0, state.Step - since) / Calendar.StepsPerHour) * parking.Price;
            if (fee <= 0) return;
            Money.CreditMoney(state, "parking", fee);
        }

        public static bool Touches(Unit a, Unit b) =>
            a.Level == b.Level &&
            (a.X + Balance.UnitCatalog[a.Type].Width == b.X || b.X + Balance.UnitCatalog[b.Type].Width == a.X);

        /// <summary>
        /// Ramps cars can drive down to: the ramps on S1, which meet the street, and every ramp in the same
        /// column directly below a ramp that is reached (C-47).
        /// </summary>
        public static List<Unit> ConnectedRamps(TowerState state)
        {
            var ramps = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "parking-ramp") ramps.Add(unit);
            }
            var reached = new List<Unit>();
            var frontier = ramps.FindAll(ramp => ramp.Level == -1);
            while (frontier.Count > 0)
            {
                foreach (var ramp in frontier)
                {
                    if (!reached.Contains(ramp)) reached.Add(ramp);
                }
                var from = frontier;
                frontier = ramps.FindAll(ramp =>
                    !reached.Contains(ramp) &&
                    from.Exists(above => above.X == ramp.X && above.Level - 1 == ramp.Level));
            }
            JsArray.StableSort(reached, (a, b) => CompareNumbers(Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id)));
            return reached;
        }

        /// <summary>
        /// Spaces that touch a connected ramp on their level, directly or through a chain of spaces
        /// (C-48). Only these can be parked in.
        /// </summary>
        public static List<Unit> ConnectedSpaces(TowerState state)
        {
            var spaces = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "parking-space") spaces.Add(unit);
            }
            var reached = new List<Unit>();
            var frontier = ConnectedRamps(state);
            while (frontier.Count > 0)
            {
                var current = frontier;
                var next = spaces.FindAll(space => !reached.Contains(space) && current.Exists(from => Touches(from, space)));
                foreach (var space in next) reached.Add(space);
                frontier = next;
            }
            JsArray.StableSort(reached, (a, b) => CompareNumbers(Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id)));
            return reached;
        }

        private static int CompareNumbers(double difference) => difference < 0 ? -1 : difference > 0 ? 1 : 0;
    }
}
