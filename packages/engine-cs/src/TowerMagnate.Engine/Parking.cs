using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of parking.ts. Only `Unpark` so far, which people.ts needs to remove a person; the rest
    /// of the module comes with Task 12.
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
    }
}
