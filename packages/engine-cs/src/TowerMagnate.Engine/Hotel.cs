using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The result of a check-in (TS `CheckInResult`): `Reason` is set only when it was refused.</summary>
    public sealed class CheckInResult
    {
        private CheckInResult(bool checkedIn, double nights, string? reason)
        {
            CheckedIn = checkedIn;
            Nights = nights;
            Reason = reason;
        }

        public bool CheckedIn { get; }
        /// <summary>Nights of the stay; 0 when refused.</summary>
        public double Nights { get; }
        /// <summary>"outsideCheckInHours" or "roomNotClean" when refused, else null.</summary>
        public string? Reason { get; }

        public static CheckInResult Accepted(double nights) => new CheckInResult(true, nights, null);

        public static CheckInResult Refused(string reason) => new CheckInResult(false, 0, reason);
    }

    /// <summary>Port of hotel.ts.</summary>
    public static class Hotel
    {
        public static bool IsRoom(Unit unit) => Balance.HotelNightlyPrice.ContainsKey(unit.Type) && unit.Hotel != null;

        /// <summary>Draws a stay length of 1 to 4 nights with the weights of HOTEL_STAY_NIGHT_WEIGHTS.</summary>
        public static double DrawStayNights(RngState rng)
        {
            var roll = Rng.NextInt(rng, 0, 99);
            var weights = Balance.HotelStayNightWeights;
            for (var index = 0; index < weights.Length; index++)
            {
                if (roll < weights[index]) return index + 1;
                roll -= weights[index];
            }
            return weights.Length;
        }

        /// <summary>Percent chance of a booking at the room's daily roll (people.md 8.1).</summary>
        public static double BookingChance(Unit room)
        {
            var chances = Balance.HotelBookingChance;
            switch (room.Evaluation)
            {
                case "good": return chances.Good;
                case "fair": return chances.Fair;
                case "poor": return chances.Poor;
                default: return chances.Ungraded;
            }
        }

        /// <summary>
        /// One booking roll for a room by its stored grade; true books it. `demand` scales the chance, as
        /// the hotel reputation does, and the chance stays at most 100.
        /// </summary>
        public static bool RollBooking(RngState rng, Unit room, double demand = 1) =>
            Rng.NextInt(rng, 0, 99) < JsMath.Min(100, BookingChance(room) * demand);

        private static bool IsCheckInTime(double step)
        {
            var date = Calendar.DateOfStep(step);
            var from = Balance.HotelCheckInHours.From;
            var until = Balance.HotelCheckInHours.Until;
            return date.Hour >= from && (date.Hour < until || (date.Hour == until && date.Minute == 0));
        }

        /// <summary>
        /// The minute of the day a stay ends on its last day, drawn from the room and the check-in step
        /// alone (no rng draw): between 07:00 and 10:00, both included.
        /// </summary>
        public static double CheckOutMinuteOf(double roomNumber, double checkInStep)
        {
            unchecked
            {
                var hash = JsMath.Imul(JsMath.ToInt32(roomNumber) ^ (int)0x9e3779b9, (int)0x85ebca6b) ^
                    JsMath.Imul(JsMath.ToInt32(checkInStep), (int)0xc2b2ae35);
                hash = JsMath.Imul(hash ^ (int)((uint)hash >> 15), 0x2c1b3c6d);
                hash = JsMath.Imul(hash ^ (int)((uint)hash >> 12), 0x297a2d39);
                var result = (uint)(hash ^ (int)((uint)hash >> 15));
                var earliest = Balance.HotelCheckOutEarliestHour * 60;
                return earliest + (result % (Balance.HotelCheckOutHour * 60 - earliest + 1));
            }
        }

        /// <summary>The step a stay ends: the check-out minute of the last day, `nights` days after check-in.</summary>
        public static double StayEndStep(double checkInStep, double nights, double? checkOutMinute = null)
        {
            var minute = checkOutMinute ?? Balance.HotelCheckOutHour * 60;
            var checkInDay = Math.Floor(checkInStep / Clock.StepsPerDay);
            return (checkInDay + nights) * Clock.StepsPerDay + minute * Calendar.StepsPerMinute;
        }

        public static void SetRoomState(StepContext context, Unit room, string state)
        {
            room.Hotel!.State = state;
            context.Events.Add(new RoomStateChangedEvent { Step = context.State.Step, UnitId = room.Id, State = state });
        }

        /// <summary>
        /// Checks a party into a room at the current step. The stay is charged at check-out, at the price
        /// set now. Called by the guest routine and by tests. A refused check-in changes nothing. The VIP
        /// passes `nights` and draws no stay length (economy E-23).
        /// </summary>
        public static CheckInResult CheckIn(StepContext context, string roomId, double? nights = null)
        {
            if (!context.State.Units.TryGetValue(roomId, out var room) || !IsRoom(room))
            {
                throw new InvalidOperationException("Unit " + roomId + " is not a hotel room");
            }
            var step = context.State.Step;
            if (!IsCheckInTime(step)) return CheckInResult.Refused("outsideCheckInHours");
            if (room.Hotel!.State != "clean") return CheckInResult.Refused("roomNotClean");
            var hotel = room.Hotel;
            var stayNights = nights ?? DrawStayNights(context.State.Rng);
            hotel.StayRate = room.Price;
            // The VIP keeps the latest hour; every other stay draws its own check-out time.
            double? checkOutMinute = nights == null ? CheckOutMinuteOf(Units.UnitNumber(room.Id), step) : (double?)null;
            hotel.StayEndStep = StayEndStep(step, stayNights, checkOutMinute);
            hotel.CheckInStep = step;
            hotel.PaidRatio = Pricing.PriceRatio(room);
            hotel.ArrivalStep = null;
            hotel.RollDue = false;
            UnitEvaluation.ClearUnitLedger(context.State, room.Id);
            room.Used = true;
            context.Events.Add(new HotelCheckInEvent { Step = step, UnitId = room.Id, Nights = stayNights });
            SetRoomState(context, room, "occupied");
            return CheckInResult.Accepted(stayNights);
        }

        /// <summary>A maid finished cleaning the room: it is clean, counts no dirty checks and may roll for a booking.</summary>
        public static void FinishCleaning(StepContext context, string roomId)
        {
            if (!context.State.Units.TryGetValue(roomId, out var room) || !IsRoom(room) || room.Hotel!.State != "dirty")
            {
                throw new InvalidOperationException("Unit " + roomId + " is not a dirty hotel room");
            }
            room.Hotel.DirtyChecks = 0;
            room.Hotel.RollDue = true;
            SetRoomState(context, room, "clean");
        }

        /// <summary>Nights between the check-in day and the check-out day of the stay that ends now.</summary>
        private static double StayNightsOf(Unit room)
        {
            var checkInStep = room.Hotel!.CheckInStep;
            var stayEndStep = room.Hotel.StayEndStep;
            if (checkInStep == null || stayEndStep == null) return 1;
            var days = Math.Floor(stayEndStep.Value / Clock.StepsPerDay) - Math.Floor(checkInStep.Value / Clock.StepsPerDay);
            return JsMath.Max(1, days);
        }

        /// <summary>The guests leave in the morning and pay for every night they stayed.</summary>
        private static void CheckOut(StepContext context, Unit room)
        {
            UnitEvaluation.StoreGrade(context.State, room);
            var nights = StayNightsOf(room);
            // A stay from an older save has no rate: it was paid at check-in.
            var rate = room.Hotel!.StayRate ?? 0;
            var paid = rate > 0
                ? Money.CreditMoney(context.State, "hotel", Milestones.WithMilestoneBonus(context.State, room.Type, nights * rate))
                : 0;
            room.Hotel.StayEndStep = null;
            room.Hotel.StayRate = null;
            context.Events.Add(new HotelCheckOutEvent { Step = context.State.Step, UnitId = room.Id, Nights = nights, Paid = paid });
            if (paid > 0) Money.PushUnitMoney(context, room.Id, paid, "hotel");
            SetRoomState(context, room, "dirty");
            HotelGuestTrip.ReleaseStayGuests(context, Units.UnitNumber(room.Id));
        }

        /// <summary>Shared by every tower; read-only, so no caller can add to it.</summary>
        private static readonly IReadOnlyList<Unit> NoRooms = Array.Empty<Unit>();

        /// <summary>
        /// Runs every step, so it walks the units without building a list unless a stay ends. The
        /// caller indexes it rather than use foreach, which would box an enumerator on every call.
        /// </summary>
        private static IReadOnlyList<Unit> StayersEndingAt(double step, JsRecord<Unit> units)
        {
            List<Unit>? rooms = null;
            foreach (var unit in units.Values)
            {
                if (unit.Hotel?.StayEndStep != step || !IsRoom(unit)) continue;
                rooms ??= new List<Unit>();
                rooms.Add(unit);
            }
            if (rooms == null) return NoRooms;
            JsArray.StableSort(rooms, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return rooms;
        }

        /// <summary>Ends each stay at its check-out time and leaves the room dirty, in order of unit id.</summary>
        public static SimulationSystem CreateHotelSystem() => context =>
        {
            var ending = StayersEndingAt(context.State.Step, context.State.Units);
            for (var index = 0; index < ending.Count; index++)
            {
                var room = ending[index];
                CheckOut(context, room);
            }
        };
    }
}
