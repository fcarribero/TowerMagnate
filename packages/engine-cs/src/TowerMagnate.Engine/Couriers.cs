using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What a courier is doing: its phase ("toOffice", "atDoor" or "leaving"), side and send block.</summary>
    public sealed class CourierTrip
    {
        public CourierTrip(string phase, bool onRight, double sentBlock)
        {
            Phase = phase;
            OnRight = onRight;
            SentBlock = sentBlock;
        }

        public string Phase { get; }
        public bool OnRight { get; }
        /// <summary>Absolute block number in which the courier was sent.</summary>
        public double SentBlock { get; }

        public CourierTrip WithPhase(string phase) => new CourierTrip(phase, OnRight, SentBlock);
    }

    /// <summary>When an office opens and closes on one day, in minutes of the day.</summary>
    public readonly struct OfficeHours
    {
        public OfficeHours(double open, double close)
        {
            Open = open;
            Close = close;
        }

        public double Open { get; }
        public double Close { get; }
    }

    /// <summary>The courier hooks, one per block of the sending window, and the courier system.</summary>
    public sealed class CourierDemand
    {
        public CourierDemand(IReadOnlyList<ScheduledHook> hooks, SimulationSystem system)
        {
            Hooks = hooks;
            System = system;
        }

        public IReadOnlyList<ScheduledHook> Hooks { get; }
        public SimulationSystem System { get; }
    }

    /// <summary>Port of couriers.ts.</summary>
    public static class Couriers
    {
        private static readonly double CourierKind = Array.IndexOf(Shared.People.PersonKinds, "courier");

        private const double BlockSteps = Balance.CourierBlockMinutes * Calendar.StepsPerMinute;
        private static readonly double BlocksPerDay = Clock.StepsPerDay / BlockSteps;

        /// <summary>The first block hook: the earliest any office can start sending (opens early, plus the margin).</summary>
        private const double FirstSendingMinute =
            Balance.CourierOfficeOpenMinute - Balance.CourierHoursJitterMinutes + Balance.CourierMarginMinutes;

        private static readonly string[] Phases = { "toOffice", "atDoor", "leaving" };

        /// <summary>What a courier is doing, kept in the person's `trip` number: ((sent block * 2) + side) * 3 + phase + 1.</summary>
        public static double EncodeCourierTrip(CourierTrip trip)
        {
            var side = trip.OnRight ? 1 : 0;
            return (trip.SentBlock * 2 + side) * Phases.Length + Array.IndexOf(Phases, trip.Phase) + 1;
        }

        public static CourierTrip? CourierTripAt(PersonPool pool, int slot)
        {
            if (pool.Kind[slot] != CourierKind) return null;
            var packed = pool.Trip[slot];
            if (packed == People.NoTrip) return null;
            var index = (packed - 1) % Phases.Length;
            if (index < 0 || !JsMath.IsInteger(index)) return null;
            var phase = Phases[(int)index];
            var rest = Math.Floor((packed - 1) / Phases.Length);
            return new CourierTrip(phase, rest % 2 == 1, Math.Floor(rest / 2));
        }

        /// <summary>
        /// A pure 32-bit hash of integers, with no RNG state: the same inputs always give the same value,
        /// so courier decisions never move the simulation's random stream.
        /// </summary>
        public static double KeyedHash(params double[] keys)
        {
            var value = 0x9e3779b9u;
            foreach (var key in keys)
            {
                value = unchecked((uint)JsMath.Imul(unchecked((int)(value ^ JsMath.ToUint32(key))), unchecked((int)0x85ebca6bu)));
                value ^= value >> 13;
                value = unchecked((uint)JsMath.Imul(unchecked((int)value), unchecked((int)0xc2b2ae35u)));
                value ^= value >> 16;
            }
            return value;
        }

        /// <summary>A float in [0, 1) from `KeyedHash`.</summary>
        public static double KeyedUnit(params double[] keys) => KeyedHash(keys) / 4294967296.0;

        private const double CourierSalt = 0x636f7572;

        /// <summary>Whether this office wants a courier in this block of this day. Pure: depends on nothing else.</summary>
        public static bool OfficeWantsCourier(double unit, double day, double block) =>
            KeyedUnit(CourierSalt, unit, day, block) < Balance.CourierChancePerBlock;

        /// <summary>Minutes of drift, from -jitter to +jitter, that an office has on this day for one end of its hours.</summary>
        private static double HoursDrift(double unit, double day, double end)
        {
            var spread = 2 * Balance.CourierHoursJitterMinutes + 1;
            return Math.Floor(KeyedUnit(CourierSalt, unit, day, 1000 + end) * spread) - Balance.CourierHoursJitterMinutes;
        }

        /// <summary>When this office opens and closes on this day: the nominal hours, a little early or late.</summary>
        public static OfficeHours OfficeHours(double unit, double day) =>
            new OfficeHours(
                Balance.CourierOfficeOpenMinute + HoursDrift(unit, day, 0),
                Balance.CourierOfficeCloseMinute + HoursDrift(unit, day, 1));

        /// <summary>True for the minutes in which a courier may be sent: office open, minus the margin at both ends.</summary>
        public static bool IsCourierSendingMinute(double minuteOfDay, OfficeHours hours) =>
            minuteOfDay >= hours.Open + Balance.CourierMarginMinutes &&
            minuteOfDay < hours.Close - Balance.CourierMarginMinutes;

        /// <summary>An office is open to deliveries when a tenant has it, on weekdays.</summary>
        private static bool IsOfficeOpen(Unit unit, double weekday) =>
            unit.Type == "office" && unit.Lease != null && !Calendar.IsWeekendDay(weekday);

        private static HashSet<double> OfficesWithCouriers(PersonPool pool)
        {
            var busy = new HashSet<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] == CourierKind) busy.Add(pool.HomeUnit[slot]);
            }
            return busy;
        }

        private static void SetTrip(TowerState state, int slot, CourierTrip trip) =>
            state.People.Trip[slot] = EncodeCourierTrip(trip);

        private static TrekPlace? EntranceTrekPlace(TowerState state, bool onRight)
        {
            var place = OfficeRoutine.EntrancePlace(state, onRight);
            return place == null ? (TrekPlace?)null : new TrekPlace(place.Value.Level, place.Value.Column);
        }

        private static void SendCourier(StepContext context, Unit unit, double block)
        {
            var state = context.State;
            var day = Math.Floor(state.Step / Clock.StepsPerDay);
            var number = Units.UnitNumber(unit.Id);
            var onRight = KeyedHash(CourierSalt, number, day, block, 1) % 2 == 1;
            if (OfficeRoutine.EntrancePlace(state, onRight) == null) return;
            var street = Street.StreetPlace(onRight);
            var personId = People.AddPerson(state, new NewPerson
            {
                Kind = "courier",
                HomeUnit = number,
                Level = street.Level,
                Column = street.Column,
                NameSeed = KeyedHash(CourierSalt, number, day, block, 2),
            });
            var slot = People.SlotOfPerson(state.People, personId);
            SetTrip(state, slot, new CourierTrip("toOffice", onRight, day * BlocksPerDay + block));
            if (!Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(unit))) People.RemovePerson(state, personId);
        }

        /// <summary>Removes couriers that stopped walking, have no route or have been out too long.</summary>
        private static void DropStuckCouriers(StepContext context, double currentBlock)
        {
            var state = context.State;
            var pool = state.People;
            var gone = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] != CourierKind) continue;
                var trip = CourierTripAt(pool, slot);
                var stranded = trip != null && trip.Phase != "atDoor" && !Trek.IsOnTrek(pool, slot);
                var lost = Trek.TrekPhaseAt(pool, slot) == "noRoute";
                var old = trip != null && currentBlock - trip.SentBlock >= Balance.CourierGiveUpBlocks;
                if (trip == null || stranded || lost || old) gone.Add(pool.Id[slot]);
            }
            foreach (var personId in gone)
            {
                var slot = People.SlotOfPerson(pool, personId);
                if (slot >= 0 && Trek.IsOnTrek(pool, slot)) Trek.CancelTrek(context, slot);
                People.RemovePerson(state, personId);
            }
        }

        private static void RollForCouriers(StepContext context, HookOccurrence occurrence)
        {
            var state = context.State;
            var stepOfDay = state.Step % Clock.StepsPerDay;
            var block = Math.Floor(stepOfDay / BlockSteps);
            DropStuckCouriers(context, occurrence.DayNumber * BlocksPerDay + block);
            var minute = Math.Floor(stepOfDay / Calendar.StepsPerMinute);
            var busy = OfficesWithCouriers(state.People);
            var offices = state.Units.Values
                .Where(unit => IsOfficeOpen(unit, occurrence.Weekday))
                .Where(unit => IsCourierSendingMinute(minute, OfficeHours(Units.UnitNumber(unit.Id), occurrence.DayNumber)))
                .Where(unit => !busy.Contains(Units.UnitNumber(unit.Id)))
                .Where(unit => OfficeWantsCourier(Units.UnitNumber(unit.Id), occurrence.DayNumber, block))
                .ToList();
            JsArray.StableSort(offices, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            foreach (var unit in offices) SendCourier(context, unit, block);
        }

        /// <summary>Starts the walk back to the entrance the courier came in by; with no way out they leave at once.</summary>
        private static void WalkOut(StepContext context, int slot, CourierTrip trip)
        {
            var state = context.State;
            var pool = state.People;
            var entrance = EntranceTrekPlace(state, trip.OnRight);
            SetTrip(state, slot, trip.WithPhase("leaving"));
            pool.DueStep[slot] = People.NothingDue;
            if (entrance == null || !Trek.StartTrek(context, slot, entrance.Value, Street.StreetColumn(trip.OnRight)))
            {
                People.RemovePerson(state, pool.Id[slot]);
            }
        }

        private static void AdvanceCourier(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            if (pool.Kind[slot] != CourierKind) return;
            var trip = CourierTripAt(pool, slot);
            if (trip == null)
            {
                People.RemovePerson(state, pool.Id[slot]);
                return;
            }
            switch (trip.Phase)
            {
                case "toOffice":
                {
                    var unitId = "u" + JsNumber.ToJsString(pool.HomeUnit[slot]);
                    if (!state.Units.TryGetValue(unitId, out var unit) || unit.Type != "office")
                    {
                        WalkOut(context, slot, trip);
                        return;
                    }
                    SetTrip(state, slot, trip.WithPhase("atDoor"));
                    pool.DueStep[slot] = state.Step + Balance.CourierDwellSteps;
                    return;
                }
                case "atDoor":
                    WalkOut(context, slot, trip);
                    return;
                case "leaving":
                    People.RemovePerson(state, pool.Id[slot]);
                    return;
            }
        }

        /// <summary>
        /// Couriers (people spec 23): a hook every block rolls each occupied office once inside the sending
        /// window and clears stuck couriers; the system walks each courier in, waits at the door and out.
        /// </summary>
        public static CourierDemand CreateCouriers()
        {
            var hooks = new List<ScheduledHook>();
            const double lastMinute = Balance.CourierOfficeCloseMinute + Balance.CourierMarginMinutes;
            for (var minute = FirstSendingMinute; minute <= lastMinute; minute += Balance.CourierBlockMinutes)
            {
                hooks.Add(new ScheduledHook(
                    "courier-block-" + JsNumber.ToJsString(minute),
                    HookSchedule.EveryDay(Math.Floor(minute / 60), minute % 60),
                    RollForCouriers));
            }
            return new CourierDemand(hooks, People.CreatePeopleSystem(AdvanceCourier));
        }
    }
}
