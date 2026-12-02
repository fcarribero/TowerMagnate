using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests.Testing
{
    /// <summary>What tenant demand, buyers, guests and customers would do, played without people.</summary>
    internal sealed class EconomyAction
    {
        public EconomyAction(string kind, string unitId, double count = 0)
        {
            Kind = kind;
            UnitId = unitId;
            Count = count;
        }

        /// <summary>"moveIn", "sellCondo", "checkIn" or "visits".</summary>
        public string Kind { get; }
        public string UnitId { get; }
        /// <summary>Only for "visits".</summary>
        public double Count { get; }

        public static EconomyAction MoveIn(string unitId) => new EconomyAction("moveIn", unitId);
        public static EconomyAction SellCondo(string unitId) => new EconomyAction("sellCondo", unitId);
        public static EconomyAction CheckIn(string unitId) => new EconomyAction("checkIn", unitId);
        public static EconomyAction Visits(string unitId, double count) => new EconomyAction("visits", unitId, count);
    }

    internal sealed class TimedEconomyAction
    {
        public TimedEconomyAction(double step, EconomyAction action)
        {
            Step = step;
            Action = action;
        }

        public double Step { get; }
        public EconomyAction Action { get; }
    }

    internal sealed class DayCommand
    {
        public DayCommand(double day, Command command)
        {
            Day = day;
            Command = command;
        }

        /// <summary>Whole days after step 0; the command goes in at 00:00 of that day.</summary>
        public double Day { get; }
        public Command Command { get; }
    }

    internal sealed class EconomyScript
    {
        public EconomyScript(IReadOnlyList<TimedEconomyAction> actions, IReadOnlyList<DayCommand> commands)
        {
            Actions = actions;
            Commands = commands;
        }

        public IReadOnlyList<TimedEconomyAction> Actions { get; }
        public IReadOnlyList<DayCommand> Commands { get; }
    }

    /// <summary>Net change per ledger category; categories that did not move are left out.</summary>
    internal sealed class CategoryChanges : Dictionary<string, double>
    {
        public double Of(string category) => TryGetValue(category, out var value) ? value : 0;
    }

    internal class ExpectedDay
    {
        public double Balance { get; set; }
        public CategoryChanges Changes { get; set; } = new CategoryChanges();
    }

    internal sealed class EconomyDay : ExpectedDay
    {
        public double Day { get; set; }
        public double FirstStep { get; set; }
        public double LastStep { get; set; }
    }

    internal sealed class EconomyRun
    {
        public List<EconomyDay> Days { get; } = new List<EconomyDay>();
        public TowerState State { get; set; } = null!;
        public List<CommandResult> Results { get; } = new List<CommandResult>();
        public List<EngineEvent> Events { get; } = new List<EngineEvent>();
    }

    /// <summary>Port of testing/economy-scenario.ts.</summary>
    internal static class EconomyScenario
    {
        private const double HousekeepingHour = 11;

        /// <summary>Cleans every dirty room at 11:00, the job housekeeping staff do in the full game.</summary>
        private static readonly ScheduledHook ScriptedHousekeeping = new ScheduledHook(
            "scripted-housekeeping",
            HookSchedule.EveryDay(HousekeepingHour, 0),
            (context, _) =>
            {
                foreach (var unit in context.State.Units.Values.ToList())
                {
                    if (unit.Hotel?.State == "dirty") unit.Hotel.State = "clean";
                }
            });

        private static void Perform(StepContext context, EconomyAction action)
        {
            switch (action.Kind)
            {
                case "moveIn":
                    Leases.MoveInTenant(context, action.UnitId);
                    return;
                case "sellCondo":
                    Condos.SellCondo(context, action.UnitId);
                    return;
                case "checkIn":
                    Hotel.CheckIn(context, action.UnitId);
                    return;
                case "visits":
                    for (var visit = 0; visit < action.Count; visit++) Venues.RecordVenueVisit(context.State, action.UnitId);
                    return;
                default:
                    throw new InvalidOperationException("Unknown economy action " + action.Kind);
            }
        }

        private static SimulationSystem ScriptedActions(IReadOnlyList<TimedEconomyAction> actions)
        {
            // Only looked up by step, never enumerated.
            var actionsByStep = new Dictionary<double, List<EconomyAction>>();
            foreach (var timed in actions)
            {
                if (!actionsByStep.TryGetValue(timed.Step, out var due))
                {
                    due = new List<EconomyAction>();
                    actionsByStep[timed.Step] = due;
                }
                due.Add(timed.Action);
            }
            return context =>
            {
                if (!actionsByStep.TryGetValue(context.State.Step, out var due)) return;
                foreach (var action in due) Perform(context, action);
            };
        }

        /// <summary>The money systems of the tower engine, in the same order, plus the scripted actions.</summary>
        public static Engine CreateEconomyEngine(IReadOnlyList<TimedEconomyAction> actions)
        {
            var hooks = new List<ScheduledHook> { Money.LedgerWeekRollHook, Upkeep.WeeklyUpkeepHook };
            hooks.AddRange(Venues.VenuePayoutHooks);
            hooks.Add(ScriptedHousekeeping);
            return Step.CreateEngine(new EngineRules(
                Commands.TowerCommandHandlers,
                new[]
                {
                    Scheduler.CreateScheduler(hooks),
                    Leases.CreateLeaseSystem(),
                    Hotel.CreateHotelSystem(),
                    Condos.CreateCondoSystem(),
                    ScriptedActions(actions),
                }));
        }

        private static double Net(CategoryTotals totals) => totals.Income + totals.Expense;

        /// <summary>What each category moved between two ledgers, counting a week roll in between.</summary>
        public static CategoryChanges LedgerChanges(Ledger before, Ledger after, bool weekRolled)
        {
            var changes = new CategoryChanges();
            foreach (var category in LedgerCategories.All)
            {
                var startOfSpan = Net(before.CurrentWeek[category]);
                var endOfSpan = Net(after.CurrentWeek[category]);
                var change = weekRolled
                    ? Net(after.PreviousWeek[category]) - startOfSpan + endOfSpan
                    : endOfSpan - startOfSpan;
                if (change != 0) changes[category] = change;
            }
            return changes;
        }

        private static bool WeekRolledBetween(double fromStep, double toStep) =>
            Math.Floor(toStep / Leases.StepsPerWeek) > Math.Floor(fromStep / Leases.StepsPerWeek);

        private static List<QueuedCommand> CommandsForDay(EconomyScript script, double day)
        {
            var commands = new List<QueuedCommand>();
            foreach (var entry in script.Commands.Where(entry => entry.Day == day))
            {
                commands.Add(new QueuedCommand { Id = "day" + JsNumber.ToJsString(day) + "-" + (commands.Count + 1), Command = entry.Command });
            }
            return commands;
        }

        /// <summary>
        /// Runs the tower day by day. Each day's commands go in first, then 8,640 steps run, so a day's
        /// record ends with the first step of the next day, where Monday's week roll and upkeep fall.
        /// </summary>
        public static EconomyRun RunEconomyScenario(TowerState tower, EconomyScript script, int dayCount)
        {
            var engine = CreateEconomyEngine(script.Actions);
            var run = new EconomyRun();
            var state = tower;
            for (var day = 0; day < dayCount; day++)
            {
                // The C# engine changes the state in place, so keep what the day starts from.
                var stepBefore = state.Step;
                var ledgerBefore = state.Clone().Ledger;
                var outcome = engine.Step(state, CommandsForDay(script, day), (int)Clock.StepsPerDay);
                run.Days.Add(new EconomyDay
                {
                    Day = day,
                    FirstStep = stepBefore + 1,
                    LastStep = outcome.State.Step,
                    Balance = outcome.State.Money,
                    Changes = LedgerChanges(ledgerBefore, outcome.State.Ledger, WeekRolledBetween(stepBefore, outcome.State.Step)),
                });
                run.Results.AddRange(outcome.Results);
                run.Events.AddRange(outcome.Events);
                state = outcome.State;
            }
            run.State = state;
            return run;
        }

        private static readonly string[] WeekdayNames = { "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday" };

        private static string DayLabel(EconomyDay day)
        {
            var weekday = WeekdayNames[(int)Calendar.WeekdayOfDay(day.Day)];
            return "day " + JsNumber.ToJsString(day.Day) + " (" + weekday + ", steps " + JsNumber.ToJsString(day.FirstStep) + " to " + JsNumber.ToJsString(day.LastStep) + ")";
        }

        private static bool Differs(EconomyDay actual, ExpectedDay expected)
        {
            if (actual.Balance != expected.Balance) return true;
            return LedgerCategories.All.Any(category => actual.Changes.Of(category) != expected.Changes.Of(category));
        }

        private static string DiffLine(string name, double expected, double actual)
        {
            var marker = expected == actual ? "" : "   <- differs";
            return "  " + name.PadRight(14) + " expected " + JsNumber.ToJsString(expected) + ", got " + JsNumber.ToJsString(actual) + marker;
        }

        private static string DescribeDiff(EconomyDay actual, ExpectedDay expected)
        {
            var lines = new List<string> { "Ledger differs on " + DayLabel(actual) };
            foreach (var category in LedgerCategories.All)
            {
                var want = expected.Changes.Of(category);
                var got = actual.Changes.Of(category);
                if (want != 0 || got != 0) lines.Add(DiffLine(category, want, got));
            }
            lines.Add(DiffLine("balance", expected.Balance, actual.Balance));
            return string.Join("\n", lines);
        }

        /// <summary>The per-category diff of the first day that does not match, or null when every day does.</summary>
        public static string? FirstLedgerMismatch(IReadOnlyList<EconomyDay> actual, IReadOnlyList<ExpectedDay> expected)
        {
            if (actual.Count != expected.Count) return "Expected " + expected.Count + " days, the run has " + actual.Count;
            for (var index = 0; index < expected.Count; index++)
            {
                if (Differs(actual[index], expected[index])) return DescribeDiff(actual[index], expected[index]);
            }
            return null;
        }
    }
}
