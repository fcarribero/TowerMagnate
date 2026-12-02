using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of the engine units.ts. The shared unit tables are `Shared.Units`; inside namespace
    /// TowerMagnate.Engine the name `Units` is this class, so reach those through `Shared.Units`.
    /// </summary>
    public static class Units
    {
        private static readonly string[] HotelRoomTypes = { "single-room", "double-room", "suite" };

        public static bool IsHotelRoomType(string type) => Array.IndexOf(HotelRoomTypes, type) >= 0;

        public static HotelRoom NewHotelRoom() => new HotelRoom
        {
            State = "clean",
            StayEndStep = null,
            CheckInStep = null,
            PaidRatio = null,
            ArrivalStep = null,
            RollDue = true,
            DirtyChecks = 0,
        };

        public static bool IsVenueType(string type) => Balance.VenuePayoutHours.ContainsKey(type);

        /// <summary>Units that keep daily visit counts: the paid venues and retail shops.</summary>
        public static bool HoldsVenueDay(string type) => IsVenueType(type) || type == "retail-shop";

        public static VenueDay NewVenueDay() => new VenueDay
        {
            Visits = 0,
            EveningShowVisits = 0,
            Yesterday = null,
            CountToday = 0,
            PreviousDayCount = 0,
            StressSum = 0,
            StressTrips = 0,
            Customers = new List<double>(),
            FilmChangedAtStep = null,
            Garbage = 0,
            GarbageDay = -1,
        };

        public static Unit NewUnit(string id, string type, double x, double level)
        {
            var price = Shared.Pricing.BasePrice(type);
            return new Unit
            {
                Id = id,
                Type = type,
                X = x,
                Level = level,
                Name = null,
                Price = price,
                Appraisal = price,
                // Offices go up for rent and condos for sale; shops wait until the player lists them.
                Listed = type == "office" || type == "condo",
                Enabled = true,
                ActiveToday = true,
                Hours = type == "fast-food"
                    ? new VenueHours { Open = PeopleSchedules.DefaultFastFoodHours.Open, Close = PeopleSchedules.DefaultFastFoodHours.Close }
                    : null,
                Paid = 0,
                PlacedAtStep = 0,
                Used = false,
                Lease = null,
                Sale = null,
                Hotel = IsHotelRoomType(type) ? NewHotelRoom() : null,
                Evaluation = null,
                Venue = HoldsVenueDay(type) ? NewVenueDay() : null,
            };
        }

        /// <summary>Unit types whose furniture the client builds from a seed (`Unit.Look`).</summary>
        public static readonly string[] SeededLookTypes =
        {
            "office",
            "condo",
            "housekeeping",
            "cleaning-room",
            "fast-food",
            "restaurant",
            "retail-shop",
            "security",
            "medical-center",
            "parking-space",
            "obrador",
            "library",
            "lounge",
            "coworking",
            "gym",
            "spa",
            "daycare",
            "viewpoint",
            "rooftop-pool",
            "terrace",
            "helipad",
        };

        /// <summary>
        /// The furniture seed of a unit: an FNV-1a hash of where and when it was built, so it does not
        /// draw from the tower's random generator and every game gets its own looks.
        /// </summary>
        public static double LookSeed(string id, double x, double level, double step)
        {
            var text = id + ":" + JsNumber.ToJsString(x) + ":" + JsNumber.ToJsString(level) + ":" + JsNumber.ToJsString(step);
            uint hash = 0x811c9dc5;
            for (var index = 0; index < text.Length; index++)
            {
                hash ^= text[index];
                hash = unchecked(hash * 0x01000193u);
            }
            return hash;
        }

        /// <summary>
        /// Gives a freshly built unit its furniture seed when its type has one. It sets the seed on the
        /// unit it is given and returns it: the TS callers pass a new object and drop the old one.
        /// </summary>
        public static Unit WithLook(Unit unit)
        {
            if (Array.IndexOf(SeededLookTypes, unit.Type) >= 0)
            {
                unit.Look = LookSeed(unit.Id, unit.X, unit.Level, unit.PlacedAtStep);
            }
            return unit;
        }

        /// <summary>
        /// Gives a unit a new furniture seed when a new occupant moves in: a new office tenant or new
        /// condo owners get a room arranged their own way. A renewed lease keeps the seed. The seed
        /// hashes the move-in step, so it draws nothing from the tower's random generator.
        /// </summary>
        public static void ReseedLook(Unit unit, double step)
        {
            if (Array.IndexOf(SeededLookTypes, unit.Type) >= 0)
            {
                unit.Look = LookSeed(unit.Id, unit.X, unit.Level, step);
            }
        }

        /// <summary>Numeric part of a unit id, so `u9` sorts before `u10`.</summary>
        public static double UnitNumber(string id)
        {
            // Number(id.slice(1)): an empty or blank text gives 0, other text that is not a number gives NaN.
            var text = id.Length > 0 ? id.Substring(1) : "";
            if (text.Trim().Length == 0) return 0;
            return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
                ? value
                : double.NaN;
        }
    }
}
