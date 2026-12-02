using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of upkeep.ts.</summary>
    public static class Upkeep
    {
        private static readonly double[] LobbyLevels =
            new[] { Balance.TowerLayout.MainLobbyFloor }.Concat(Balance.TowerLayout.SkyLobbyFloors).ToArray();

        /// <summary>Lobby columns, main and sky: only the lobby's base level counts, its height does not.</summary>
        private static double CountLobbyColumns(TowerState state)
        {
            double columns = 0;
            foreach (var level in LobbyLevels)
            {
                if (!state.Grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row)) continue;
                foreach (var span in row.Structure)
                {
                    if (span.Kind == "lobby") columns += span.X1 - span.X0 + 1;
                }
            }
            return columns;
        }

        /// <summary>How many of each chargeable item exist, in any state. Elevators count cars, not shafts.</summary>
        private static Dictionary<string, double> CountUpkeepItems(TowerState state)
        {
            // Only looked up by type, never enumerated.
            var counts = new Dictionary<string, double>();
            void Add(string type, double amount) => counts[type] = (counts.TryGetValue(type, out var count) ? count : 0) + amount;
            foreach (var unit in state.Units.Values) Add(unit.Type, 1);
            foreach (var transport in state.Transports.Values)
            {
                if (transport.Type == "escalator") Add("escalator", 1);
            }
            foreach (var shaft in state.Shafts.Values) Add(Shared.Units.ShaftUnitTypes[shaft.Type], shaft.Cars.Count);
            Add("lobby", CountLobbyColumns(state));
            return counts;
        }

        /// <summary>The flat weekly upkeep of one unit of `type` at a star rating, before any opening-hours part.</summary>
        public static double AmountAtStars(string type, double stars)
        {
            double amount = 0;
            foreach (var tier in Balance.WeeklyUpkeep[type].AmountByStars)
            {
                if (stars >= tier.MinStars) amount = tier.Amount;
            }
            return amount;
        }

        /// <summary>
        /// Upkeep of a commercial type that depends on its opening hours: the hours a day each unit is
        /// open (the fast food uses the hours the player set) times the type's rate. A unit that is not
        /// active today is shut all day and adds nothing.
        /// </summary>
        private static double OpenHoursUpkeep(TowerState state, string type)
        {
            if (!Balance.OpenHourWeeklyUpkeep.TryGetValue(type, out var rate)) return 0;
            double hours = 0;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type != type || !unit.ActiveToday) continue;
                hours += OpenHoursOf(unit);
            }
            return JsMath.Round(hours * rate);
        }

        private static double OpenHoursOf(Unit unit)
        {
            var open = PeopleSchedules.VenueHoursOf(unit.Type, unit.Hours);
            return (open.Close - open.Open) / 60;
        }

        /// <summary>Charges one upkeep entry per item type with a non-zero total.</summary>
        public static void ChargeWeeklyUpkeep(TowerState state)
        {
            var counts = CountUpkeepItems(state);
            foreach (var type in Shared.Units.UnitTypes)
            {
                var count = counts.TryGetValue(type, out var found) ? found : 0;
                var total = count * AmountAtStars(type, state.Stars) + OpenHoursUpkeep(state, type);
                if (total > 0) Money.ChargeMoney(state, "upkeep", total);
            }
            RecordUnitUpkeep(state);
        }

        /// <summary>Each unit's own part of the charge goes into its week totals, for its unit window.</summary>
        private static void RecordUnitUpkeep(TowerState state)
        {
            // Object.values snapshot: RecordUnitMoney never adds or removes units, but keep the TS order.
            foreach (var unit in state.Units.Values.ToList())
            {
                if (Balance.WeeklyUpkeep[unit.Type].Basis != "per-unit") continue;
                var hasRate = Balance.OpenHourWeeklyUpkeep.TryGetValue(unit.Type, out var rate);
                var hours = hasRate && unit.ActiveToday ? JsMath.Round(OpenHoursOf(unit) * rate) : 0;
                var amount = AmountAtStars(unit.Type, state.Stars) + hours;
                if (amount > 0) Money.RecordUnitMoney(state, unit.Id, "upkeep", -amount);
            }
        }

        /// <summary>Listed after the ledger week roll, so the upkeep lands in the week it pays for.</summary>
        public static readonly ScheduledHook WeeklyUpkeepHook = new ScheduledHook(
            "weekly-upkeep",
            HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0),
            (context, _) =>
            {
                var balanceBefore = context.State.Money;
                ChargeWeeklyUpkeep(context.State);
                context.UpkeepCharged = balanceBefore - context.State.Money;
                if (balanceBefore >= 0 && context.State.Money < 0)
                {
                    context.Events.AddRange(News.EmitNews(context.State, "news.upkeepNegative"));
                }
            });
    }
}
