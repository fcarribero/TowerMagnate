using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one hotel guest is doing, kept in the person's `trip` number (people spec 8).</summary>
    public sealed class GuestRoutine
    {
        /// <summary>
        /// "arriving", "arrivalRetry", "room", "toExit", "outside", "toRoom", "toVenue", "atVenue",
        /// "fromVenue", "leaving", "leaveRetry" or "sleeping".
        /// </summary>
        public string Phase { get; set; } = "";
        /// <summary>Unit number of the venue being visited, or 0.</summary>
        public double Venue { get; set; }
        /// <summary>Leave, return and outing of the day. A value is a minute of the day plus one; 0 means none.</summary>
        public double[] Slots { get; set; } = new double[3];

        public GuestRoutine With(string phase) =>
            new GuestRoutine { Phase = phase, Venue = Venue, Slots = (double[])Slots.Clone() };
    }

    /// <summary>Port of hotel-guest-trip.ts.</summary>
    public static class HotelGuestTrip
    {
        public static readonly double HotelGuestKind = Array.IndexOf(Shared.People.PersonKinds, "hotelGuest");
        public static readonly double VipKind = Array.IndexOf(Shared.People.PersonKinds, "vip");

        /// <summary>
        /// Phases stored as their index plus one. `sleeping` is stored as 0, the one code the packing
        /// leaves free, so saves made before sleep existed still read the same.
        /// </summary>
        private static readonly string[] Phases =
        {
            "arriving",
            "arrivalRetry",
            "room",
            "toExit",
            "outside",
            "toRoom",
            "toVenue",
            "atVenue",
            "fromVenue",
            "leaving",
            "leaveRetry",
        };

        public const int LeaveSlot = 0;
        public const int ReturnSlot = 1;
        public const int OutingSlot = 2;
        public const double NoSlot = 0;

        private const double SlotRange = 1441;
        private const double VenueRange = 100_000;
        private const double PhaseRange = 12;
        private const double SleepingCode = 0;
        /// <summary>A sleeping routine keeps this venue so that its packed number is never 0, which means no trip.</summary>
        private const double SleepingMark = 1;

        /// <summary>Packs the routine into a positive integer; a routine always has a phase, so it is never 0.</summary>
        public static double EncodeGuestRoutine(GuestRoutine routine)
        {
            var packed = (routine.Slots[0] * SlotRange + routine.Slots[1]) * SlotRange + routine.Slots[2];
            var sleeping = routine.Phase == "sleeping";
            packed = packed * VenueRange + (sleeping ? SleepingMark : routine.Venue);
            return packed * PhaseRange + (sleeping ? SleepingCode : Array.IndexOf(Phases, routine.Phase) + 1);
        }

        /// <summary>The phase of a packed routine, or null (the `phase` of `DecodeGuestRoutine`, without the object).</summary>
        public static string? GuestPhaseOf(double trip)
        {
            if (trip == People.NoTrip) return null;
            var code = trip % PhaseRange;
            string? phase;
            if (code == SleepingCode)
            {
                phase = "sleeping";
            }
            else
            {
                var index = code - 1;
                phase = index >= 0 && index < Phases.Length && JsMath.IsInteger(index) ? Phases[(int)index] : null;
            }
            if (phase == null) return null;
            var rest = Math.Floor(trip / PhaseRange);
            rest = Math.Floor(rest / VenueRange);
            rest = Math.Floor(rest / SlotRange);
            var leave = Math.Floor(rest / SlotRange);
            if (leave >= SlotRange) return null;
            return phase;
        }

        public static GuestRoutine? DecodeGuestRoutine(double trip)
        {
            var phase = GuestPhaseOf(trip);
            if (phase == null) return null;
            var rest = Math.Floor(trip / PhaseRange);
            var venue = phase == "sleeping" ? 0 : rest % VenueRange;
            rest = Math.Floor(rest / VenueRange);
            var outing = rest % SlotRange;
            rest = Math.Floor(rest / SlotRange);
            var back = rest % SlotRange;
            var leave = Math.Floor(rest / SlotRange);
            return new GuestRoutine { Phase = phase, Venue = venue, Slots = new[] { leave, back, outing } };
        }

        /// <summary>Hotel guests and the VIP, who stays in a suite like a guest (people spec 9).</summary>
        public static bool IsHotelGuest(PersonPool pool, int slot) =>
            pool.Kind[slot] == HotelGuestKind || pool.Kind[slot] == VipKind;

        public static bool IsVip(PersonPool pool, int slot) => pool.Kind[slot] == VipKind;

        private static double TripAt(PersonPool pool, int slot) => slot >= 0 && slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        public static GuestRoutine? GuestRoutineAt(PersonPool pool, int slot)
        {
            if (!IsHotelGuest(pool, slot)) return null;
            return DecodeGuestRoutine(TripAt(pool, slot));
        }

        /// <summary>The phase of `GuestRoutineAt`, without building the routine.</summary>
        public static string? GuestPhaseAt(PersonPool pool, int slot) =>
            IsHotelGuest(pool, slot) ? GuestPhaseOf(TripAt(pool, slot)) : null;

        /// <summary>True for a hotel guest inside this venue right now; a guest on the way in does not count.</summary>
        public static bool IsGuestAtVenue(PersonPool pool, int slot, double venue)
        {
            var routine = GuestRoutineAt(pool, slot);
            return routine?.Phase == "atVenue" && routine.Venue == venue;
        }

        /// <summary>Guests who belong to the room, by person id.</summary>
        public static List<double> GuestsOfRoom(PersonPool pool, double roomNumber)
        {
            var guests = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (IsHotelGuest(pool, slot) && pool.HomeUnit[slot] == roomNumber) guests.Add(pool.Id[slot]);
            }
            return guests;
        }

        /// <summary>
        /// At the stay's end the guests stop belonging to the room (people spec 8.2). A guest on the way
        /// out keeps walking and leaves at the exit or with their vehicle; anyone else is removed at once,
        /// and their vehicle with them.
        /// </summary>
        public static void ReleaseStayGuests(StepContext context, double roomNumber)
        {
            var state = context.State;
            var pool = state.People;
            var removed = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!IsHotelGuest(pool, slot) || pool.HomeUnit[slot] != roomNumber) continue;
                if (Trek.IsOnTrek(pool, slot))
                {
                    pool.HomeUnit[slot] = People.NoHomeUnit;
                    var routine = DecodeGuestRoutine(TripAt(pool, slot));
                    if (routine != null) pool.Trip[slot] = EncodeGuestRoutine(routine.With("leaving"));
                    pool.DueStep[slot] = People.NothingDue;
                }
                else
                {
                    removed.Add(pool.Id[slot]);
                }
            }
            foreach (var personId in removed) People.RemovePerson(state, personId);
        }
    }
}
