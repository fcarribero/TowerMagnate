using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The prospect roll hooks and the system that settles prospects (TS `ProspectDemand`).</summary>
    public sealed class ProspectDemand
    {
        public ProspectDemand(IReadOnlyList<ScheduledHook> rollHooks, SimulationSystem system)
        {
            RollHooks = rollHooks;
            System = system;
        }

        public IReadOnlyList<ScheduledHook> RollHooks { get; }
        public SimulationSystem System { get; }
    }

    /// <summary>Port of prospects.ts: prospects for vacant offices, shops and condos (people spec 18).</summary>
    public static class Prospects
    {
        private static readonly double ProspectKind = Array.IndexOf(Shared.People.PersonKinds, "prospect");
        private static readonly double ResidentKind = Array.IndexOf(Shared.People.PersonKinds, "resident");
        private static readonly double CondoHousehold = People.UnitPeople("condo")?.Count ?? 1;

        /// <summary>PROSPECT_CHANCE as the price table `byPriceRatio` reads.</summary>
        private static readonly PriceTable ProspectChance = new PriceTable
        {
            High = PeopleSchedules.ProspectChance["high"],
            Normal = PeopleSchedules.ProspectChance["normal"],
            Low = PeopleSchedules.ProspectChance["low"],
            Minimum = PeopleSchedules.ProspectChance["minimum"],
        };

        private static bool IsVacant(Unit unit)
        {
            if (unit.Type == "condo") return unit.Sale == null;
            return Leases.IsLeasable(unit) && unit.Lease == null;
        }

        /// <summary>Free and listed: only a unit on the market gets prospects and can be sold or rented.</summary>
        private static bool IsOnMarket(Unit unit) => unit.Listed && IsVacant(unit);

        private static bool RollsToday(Unit unit, HookOccurrence occurrence) =>
            unit.Type != "office" || !Calendar.IsWeekendDay(occurrence.Weekday);

        /// <summary>
        /// Drops prospects that stopped walking before they arrived (a stair or shaft they needed is gone),
        /// so their unit can roll again, and returns the units that still have a prospect on the way.
        /// </summary>
        private static HashSet<double> UnitsWithProspects(TowerState state)
        {
            var pool = state.People;
            var onTheWay = new HashSet<double>();
            var stranded = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] != ProspectKind) continue;
                if (Trek.IsOnTrek(pool, slot)) onTheWay.Add(pool.HomeUnit[slot]);
                else stranded.Add(pool.Id[slot]);
            }
            foreach (var personId in stranded) People.RemovePerson(state, personId);
            return onTheWay;
        }

        private static void SendProspect(StepContext context, Unit unit)
        {
            var state = context.State;
            var onRight = Rng.Chance(state.Rng, 0.5);
            if (OfficeRoutine.EntrancePlace(state, onRight) == null) return;
            var entrance = Street.StreetPlace(onRight);
            var number = Units.UnitNumber(unit.Id);
            double adults = 1;
            double children = 0;
            if (unit.Type == "condo")
            {
                var household = Children.RollCondoHousehold(number, state.Step);
                adults = household.Adults;
                children = household.Children;
            }
            var arrived = new List<double>();
            // Children are made first so they exist when their guardian queues for a car; they never start
            // a trek, they copy the guardian (children.ts).
            for (var index = 0; index < children; index++)
            {
                arrived.Add(People.AddPerson(state, new NewPerson
                {
                    Kind = "child",
                    HomeUnit = number,
                    Level = entrance.Level,
                    Column = entrance.Column,
                    NameSeed = Children.ChildNameSeed(number, state.Step, index),
                }));
            }
            for (var index = 0; index < adults; index++)
            {
                var personId = People.AddPerson(state, new NewPerson
                {
                    Kind = "prospect",
                    HomeUnit = number,
                    Level = entrance.Level,
                    Column = entrance.Column,
                });
                arrived.Add(personId);
                var slot = People.SlotOfPerson(state.People, personId);
                if (!Trek.StartTrek(context, slot, OfficeRoutine.UnitTrekPlace(unit)))
                {
                    foreach (var id in arrived) People.RemovePerson(state, id);
                    return;
                }
            }
        }

        /// <summary>One hourly roll: every vacant unit without a prospect rolls once, in increasing unit id.</summary>
        private static void RollForProspects(StepContext context, HookOccurrence occurrence, bool leasing)
        {
            var state = context.State;
            var waiting = UnitsWithProspects(state);
            var vacant = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if ((unit.Type != "condo") != leasing) continue;
                if (!IsOnMarket(unit) || !RollsToday(unit, occurrence)) continue;
                if (waiting.Contains(Units.UnitNumber(unit.Id))) continue;
                vacant.Add(unit);
            }
            JsArray.StableSort(vacant, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            foreach (var unit in vacant)
            {
                var odds = JsMath.Min(
                    1,
                    Pricing.ByPriceRatio(unit.Type, ProspectChance, Pricing.PriceRatio(unit))
                    * Reputation.ReputationDemandFactor(state, unit.Type));
                if (Rng.Chance(state.Rng, odds)) SendProspect(context, unit);
            }
        }

        /// <summary>Residents of a condo, counting the prospects of its household who are still walking in.</summary>
        private static double HouseholdOf(TowerState state, Unit unit)
        {
            var pool = state.People;
            var home = Units.UnitNumber(unit.Id);
            double count = 0;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var kind = pool.Kind[slot];
                if (pool.HomeUnit[slot] == home && (kind == ResidentKind || kind == ProspectKind)) count += 1;
            }
            return count;
        }

        private static void SettleProspect(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            var personId = pool.Id[slot];
            var unitId = "u" + JsNumber.ToJsString(pool.HomeUnit[slot]);
            var unit = state.Units.TryGetValue(unitId, out var found) ? found : null;
            if (unit?.Type == "condo" && !IsVacant(unit) && HouseholdOf(state, unit) <= CondoHousehold)
            {
                // The rest of the household walks in with the buyer and moves in as each one arrives.
                pool.Kind[slot] = ResidentKind;
                pool.DueStep[slot] = People.NothingDue;
                return;
            }
            if (unit == null || !IsOnMarket(unit))
            {
                People.RemovePerson(state, personId);
                return;
            }
            if (unit.Type == "condo")
            {
                Condos.SellCondo(context, unit.Id);
                pool.Kind[slot] = ResidentKind;
                pool.DueStep[slot] = People.NothingDue;
                return;
            }
            if (!Leases.IsInLeaseWindow(state.Step - Street.StreetWalkAllowance(state)))
            {
                // New contracts only start inside the lease window; a prospect who comes late goes away.
                // The walk in from the map edge does not count against the prospect.
                People.RemovePerson(state, personId);
                return;
            }
            Leases.MoveInTenant(context, unit.Id);
            People.RemovePerson(state, personId);
            if (unit.Type == "office") People.AddPeopleForUnit(state, unit.Id);
        }

        /// <summary>People spec 4.1: at 03:00 every prospect still on the way leaves the simulation.</summary>
        private static void SendProspectsHome(StepContext context)
        {
            var pool = context.State.People;
            var leaving = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] == ProspectKind) leaving.Add(pool.Id[slot]);
            }
            foreach (var personId in leaving) People.RemovePerson(context.State, personId);
        }

        /// <summary>Hourly prospect rolls from 08:00 to 18:00 and the system that moves tenants in on arrival.</summary>
        public static ProspectDemand CreateProspectDemand()
        {
            var rollHooks = new List<ScheduledHook>();
            for (var hour = PeopleSchedules.ProspectRollHours.First; hour <= PeopleSchedules.ProspectRollHours.Last; hour++)
            {
                rollHooks.Add(new ScheduledHook(
                    "prospect-rolls-" + JsNumber.ToJsString(hour),
                    HookSchedule.EveryDay(hour, 0),
                    (context, occurrence) => RollForProspects(context, occurrence, false)));
            }
            var from = Balance.LeaseWindowHours.From;
            var until = Balance.LeaseWindowHours.Until;
            for (var at = from * 60; at < until * 60 - 30; at += Balance.LeaseProspectRollMinutes)
            {
                var hour = Math.Floor(at / 60);
                var minute = at % 60;
                rollHooks.Add(new ScheduledHook(
                    "prospect-lease-rolls-" + JsNumber.ToJsString(hour) + "-" + JsNumber.ToJsString(minute),
                    HookSchedule.EveryDay(hour, minute),
                    (context, occurrence) => RollForProspects(context, occurrence, true)));
            }
            var system = People.CreatePeopleSystem((context, slot) =>
            {
                if (context.State.People.Kind[slot] == ProspectKind) SettleProspect(context, slot);
            });
            rollHooks.Add(new ScheduledHook(
                "prospect-night-leave",
                HookSchedule.EveryDay(3, 0),
                (context, _) => SendProspectsHome(context)));
            return new ProspectDemand(rollHooks, system);
        }
    }
}
