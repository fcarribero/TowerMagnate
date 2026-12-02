using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of parking.ts: vehicles, parking spaces and the parking price (people spec 17).</summary>
    public static class Parking
    {
        private static readonly double OfficeWorkerKind = Array.IndexOf(Shared.People.PersonKinds, "officeWorker");
        private static readonly double HotelGuestKind = Array.IndexOf(Shared.People.PersonKinds, "hotelGuest");

        /// <summary>
        /// The chance of owning a vehicle by person kind (people spec 17.1). Residents, staff and the VIP
        /// never do. Only looked up, never enumerated.
        /// </summary>
        private static readonly Dictionary<double, double> VehicleChanceByKind = new Dictionary<double, double>
        {
            [OfficeWorkerKind] = Balance.OfficeWorkerVehicleChance,
            [HotelGuestKind] = Balance.VehicleChance,
            [Array.IndexOf(Shared.People.PersonKinds, "customer")] = Balance.VehicleChance,
            [Array.IndexOf(Shared.People.PersonKinds, "audience")] = Balance.VehicleChance,
            [Array.IndexOf(Shared.People.PersonKinds, "partyGuest")] = Balance.VehicleChance,
            [Array.IndexOf(Shared.People.PersonKinds, "weddingGuest")] = Balance.WeddingGuestVehicleChance,
        };

        private const double TwoToThe32 = 4294967296;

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

        /// <summary>
        /// Whether the person owns a vehicle. It is drawn once, from the person's name seed, so it stays
        /// the same for as long as the person exists (people spec 17.1).
        /// </summary>
        public static bool HasVehicle(PersonPool pool, int slot)
        {
            if (!VehicleChanceByKind.TryGetValue(pool.Kind[slot], out var vehicleChance)) return false;
            // Mixed so the draw does not follow the name the same seed picks.
            var seed = slot < pool.NameSeed.Count ? pool.NameSeed[slot] : 0;
            var mixed = JsMath.Imul(JsMath.ToInt32(seed) ^ unchecked((int)0x9e3779b9), unchecked((int)0x85ebca6b));
            mixed ^= (int)((uint)mixed >> 13);
            mixed = JsMath.Imul(mixed, unchecked((int)0xc2b2ae35));
            mixed ^= (int)((uint)mixed >> 16);
            return (uint)mixed / TwoToThe32 < vehicleChance;
        }

        /// <summary>Where a car stops in a space and its driver gets in or out (routing 1).</summary>
        public static TrekPlace SpacePlace(double level, double x) => new TrekPlace(level, x + 2);

        public static TrekPlace SpacePlace(Unit space) => SpacePlace(space.Level, space.X);

        /// <summary>The spot next to the person's parked vehicle, or null when they have none in the tower.</summary>
        public static TrekPlace? ParkedPlace(TowerState state, int slot)
        {
            if (!state.Parking.Spaces.TryGetValue(JsNumber.ToJsString(state.People.Id[slot]), out var space)) return null;
            if (!state.Units.TryGetValue("u" + JsNumber.ToJsString(space), out var unit)) return null;
            return unit.Type == "parking-space" ? SpacePlace(unit) : (TrekPlace?)null;
        }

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

        /// <summary>
        /// The chance that a driver is willing to pay for a space today (people spec 17.4). Free parking is
        /// always taken. A calm person pays up to the starting price without a second thought, and at twice
        /// that price takes it half the time. A very stressed person already balks at any price: half the
        /// starting price is a coin toss and the starting price is too much. Stress in between moves both
        /// points in a straight line.
        /// </summary>
        public static double ParkingWillingness(double price, double stressSteps)
        {
            if (price <= 0) return 1;
            var stressed = JsMath.Min(1, Shared.StressScore.Score(stressSteps) / Balance.StressScoreRedFrom);
            var dearness = price / Balance.ParkingHourlyPrice;
            var accepted = 1 - stressed;
            var slope = 0.5 + 0.5 * stressed;
            return JsMath.Min(1, JsMath.Max(0, 1 - slope * JsMath.Max(0, dearness - accepted)));
        }

        /// <summary>A draw from 0 to 1 that is the same all day for one person and new the next day.</summary>
        private static double DailyDraw(double personId, double day)
        {
            var mixed = JsMath.Imul(JsMath.ToInt32(personId) ^ 0x5bd1e995, unchecked((int)0x85ebca6b)) ^ JsMath.Imul(JsMath.ToInt32(day + 1), 0x27d4eb2d);
            mixed ^= (int)((uint)mixed >> 15);
            mixed = JsMath.Imul(mixed, unchecked((int)0xc2b2ae35));
            mixed ^= (int)((uint)mixed >> 13);
            mixed = JsMath.Imul(mixed, unchecked((int)0x85ebca6b));
            mixed ^= (int)((uint)mixed >> 16);
            return (uint)mixed / TwoToThe32;
        }

        /// <summary>Whether the driver takes a space today at the current price.</summary>
        private static bool WantsToPark(TowerState state, int slot)
        {
            var pool = state.People;
            var willing = ParkingWillingness(state.Parking.Price, slot < pool.Stress.Count ? pool.Stress[slot] : 0);
            if (willing >= 1) return true;
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            return DailyDraw(pool.Id[slot], day) < willing;
        }

        /// <summary>Today's parking notices; a new day starts them over.</summary>
        private static ParkingState NoticesToday(TowerState state)
        {
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            if (state.Parking.NoticeDay != day)
            {
                state.Parking = new ParkingState
                {
                    Spaces = state.Parking.Spaces,
                    ParkedAt = state.Parking.ParkedAt,
                    Price = state.Parking.Price,
                    NoticeDay = day,
                    Noticed = new List<string>(),
                };
            }
            return state.Parking;
        }

        private static string FailureNews(PersonPool pool, int slot, bool tooDear)
        {
            if (tooDear) return "news.parkingExpensive";
            var kind = pool.Kind[slot];
            if (kind == OfficeWorkerKind) return "news.parkingOffice";
            if (kind == HotelGuestKind) return "news.parkingSuite";
            return "news.parkingVisitors";
        }

        /// <summary>
        /// Every space taken, or a price the driver will not pay: the trip in weighs more, the star check
        /// sees a failure and the news says so once a day.
        /// </summary>
        private static void FailToPark(StepContext context, int slot, bool tooDear = false)
        {
            var state = context.State;
            TripLedger.AddParkingFailure(state.People, slot, tooDear ? "parkingPrice" : "parking");
            state.LastParkingFailureStep = state.Step;
            var key = FailureNews(state.People, slot, tooDear);
            var today = NoticesToday(state);
            if (today.Noticed.Contains(key)) return;
            today.Noticed.Add(key);
            context.Events.AddRange(News.EmitNews(state, key));
        }

        /// <summary>
        /// People spec 17.2: a person with a vehicle who comes in from outside parks in the free connected
        /// space with the lowest unit id and gets out next to it, at the returned spot. A driver who finds
        /// the price too high today (17.4), or every space taken, is a parking failure and null is
        /// returned: they come in like anyone else. Below 3 stars nobody drives in.
        /// </summary>
        public static TrekPlace? ParkOnArrival(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            if (state.Stars < 3 || !HasVehicle(pool, slot)) return null;
            var already = ParkedPlace(state, slot);
            if (already != null) return already;
            if (!WantsToPark(state, slot))
            {
                FailToPark(context, slot, true);
                return null;
            }
            var taken = new HashSet<double>(state.Parking.Spaces.Values);
            Unit? space = null;
            foreach (var unit in ConnectedSpaces(state))
            {
                if (taken.Contains(Units.UnitNumber(unit.Id))) continue;
                space = unit;
                break;
            }
            if (space == null)
            {
                FailToPark(context, slot);
                return null;
            }
            var key = JsNumber.ToJsString(pool.Id[slot]);
            state.Parking.Spaces.Set(key, Units.UnitNumber(space.Id));
            state.Parking.ParkedAt.Set(key, state.Step);
            // Each car that parks is another vehicle.
            StepCopy.WritableUnit(state, space);
            Units.ReseedLook(space, state.Step);
            return SpacePlace(space);
        }

        /// <summary>A space that no longer exists sends its vehicle away; the driver walks out by the street.</summary>
        public static void ReleaseParkingSpace(TowerState state, double space)
        {
            foreach (var entry in state.Parking.Spaces.Entries.ToList())
            {
                if (entry.Value == space) Unpark(state, double.Parse(entry.Key, CultureInfo.InvariantCulture));
            }
        }
    }
}
