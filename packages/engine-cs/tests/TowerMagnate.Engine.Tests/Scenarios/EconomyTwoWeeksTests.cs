using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    /// <summary>The economy tower, its script and the expected days of scenarios/economy-two-weeks.test.ts.</summary>
    internal static class EconomyTwoWeeks
    {
        public const double WeekSteps = 60_480;
        public const int Days = 14;
        private const double X = 100;

        public static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        internal sealed class EconomyUnits
        {
            public string OfficeA = "", OfficeB = "", Shop = "", FastFood = "", Restaurant = "", CondoA = "", CondoB = "",
                Single = "", Double = "", Suite = "", PartyHall = "", Cinema = "";
        }

        /// <summary>
        /// Lobby on 80 columns, three floors of units, two-floor party hall and cinema on top, and one
        /// standard shaft with 3 cars. Upkeep at 3 stars: 95,900 a week.
        /// </summary>
        public static (TowerState Tower, EconomyUnits Units) EconomyTower()
        {
            var built = TowerBuilder.BuildTower(new TowerPlan
            {
                Seed = 1,
                Lobby = (X, X + 79, null),
                Floors = new List<PlannedFloors> { new PlannedFloors { From = 2, To = 5, X0 = X, X1 = X + 79 } },
                Units = new List<PlannedUnit>
                {
                    new PlannedUnit { Type = "office", Level = 2, X = X + 10 },
                    new PlannedUnit { Type = "office", Level = 2, X = X + 19 },
                    new PlannedUnit { Type = "retail-shop", Level = 2, X = X + 28 },
                    new PlannedUnit { Type = "fast-food", Level = 2, X = X + 40 },
                    new PlannedUnit { Type = "restaurant", Level = 2, X = X + 56 },
                    new PlannedUnit { Type = "condo", Level = 3, X = X + 10 },
                    new PlannedUnit { Type = "condo", Level = 3, X = X + 26 },
                    new PlannedUnit { Type = "single-room", Level = 3, X = X + 42 },
                    new PlannedUnit { Type = "double-room", Level = 3, X = X + 46 },
                    new PlannedUnit { Type = "suite", Level = 3, X = X + 52 },
                    new PlannedUnit { Type = "party-hall", Level = 4, X = X + 10 },
                    new PlannedUnit { Type = "cinema", Level = 4, X = X + 34 },
                },
                Shafts = new List<PlannedShaft> { new PlannedShaft { Type = "standard", X = X, Bottom = 1, Top = 5 } },
            });
            var state = built.State;
            var shaft = state.Shafts[built.ShaftIds[0]];
            shaft.Cars.Add(Shafts.IdleCar(1, 0, 0));
            shaft.Cars.Add(Shafts.IdleCar(1, 0, 0));
            state.Stars = 3;
            var ids = built.UnitIds;
            var units = new EconomyUnits
            {
                OfficeA = ids[0], OfficeB = ids[1], Shop = ids[2], FastFood = ids[3], Restaurant = ids[4], CondoA = ids[5],
                CondoB = ids[6], Single = ids[7], Double = ids[8], Suite = ids[9], PartyHall = ids[10], Cinema = ids[11],
            };
            return (state, units);
        }

        /// <summary>Every stay is one night: 15 check-in attempts, 2 refused, 13 stays.</summary>
        public static readonly double[] SeedOneNights = Enumerable.Repeat(1.0, 13).ToArray();

        /// <summary>Counted visits per day: fast food, restaurant, party hall, matinee, evening.</summary>
        private static readonly double[][] VenueVisits =
        {
            new double[] { 20, 50, 40, 120, 120 },
            new double[] { 25, 10, 24, 100, 99 },
            new double[] { 34, 35, 25, 80, 81 },
            new double[] { 35, 25, 39, 79, 80 },
            new double[] { 49, 0, 50, 40, 41 },
            new double[] { 50, 60, 0, 39, 40 },
            new double[] { 60, 34, 45, 0, 0 },
            new double[] { 0, 49, 30, 120, 80 },
            new double[] { 24, 24, 40, 60, 60 },
            new double[] { 30, 50, 10, 100, 101 },
            new double[] { 40, 35, 25, 10, 120 },
            new double[] { 55, 25, 40, 90, 90 },
            new double[] { 10, 12, 39, 119, 80 },
            new double[] { 50, 70, 50, 120, 120 },
        };

        /// <summary>Enough customers that the shop's first week passes the early-leave check (economy 4.3).</summary>
        private const double ShopVisitsADay = 15;

        private static DayCommand SetPrice(double day, string unitId, string type, string level) =>
            new DayCommand(day, new SetPriceCommand { UnitId = unitId, Price = Shared.Pricing.PriceOfLevel(type, level) });

        public static EconomyScript EconomyScriptFor(EconomyUnits units)
        {
            TimedEconomyAction Act(double step, EconomyAction action) => new TimedEconomyAction(step, action);
            var actions = new List<TimedEconomyAction>
            {
                Act(At(0, 9), EconomyAction.MoveIn(units.OfficeA)),
                Act(At(2, 14, 30), EconomyAction.MoveIn(units.OfficeB)),
                Act(At(6, 23, 59), EconomyAction.MoveIn(units.Shop)),
                Act(At(1, 10), EconomyAction.SellCondo(units.CondoA)),
                Act(At(10, 18), EconomyAction.SellCondo(units.CondoB)),

                Act(At(0, 12), EconomyAction.CheckIn(units.Single)),
                Act(At(0, 15), EconomyAction.CheckIn(units.Double)),
                Act(At(0, 23), EconomyAction.CheckIn(units.Suite)),
                Act(At(1, 14), EconomyAction.CheckIn(units.Single)),
                Act(At(2, 12), EconomyAction.CheckIn(units.Single)),
                Act(At(3, 11, 59), EconomyAction.CheckIn(units.Double)),
                Act(At(3, 13), EconomyAction.CheckIn(units.Double)),
                Act(At(4, 20), EconomyAction.CheckIn(units.Suite)),
                Act(At(5, 18), EconomyAction.CheckIn(units.Double)),
                Act(At(6, 12), EconomyAction.CheckIn(units.Single)),
                Act(At(6, 23, 1), EconomyAction.CheckIn(units.Suite)),
                Act(At(7, 12, 30), EconomyAction.CheckIn(units.Suite)),
                Act(At(8, 16), EconomyAction.CheckIn(units.Double)),
                Act(At(9, 12), EconomyAction.CheckIn(units.Single)),
                Act(At(11, 22), EconomyAction.CheckIn(units.Suite)),

                Act(At(3, 7), EconomyAction.Visits(units.FastFood, 5)),
                Act(At(3, 20, 30), EconomyAction.Visits(units.FastFood, 5)),
                Act(At(1, 16), EconomyAction.Visits(units.Restaurant, 30)),
                Act(At(0, 17), EconomyAction.Visits(units.Cinema, 10)),
            };
            for (var day = 7; day <= 12; day++) actions.Add(Act(At(day, 12), EconomyAction.Visits(units.Shop, ShopVisitsADay)));
            for (var day = 0; day < VenueVisits.Length; day++)
            {
                var counts = VenueVisits[day];
                actions.Add(Act(At(day, 12), EconomyAction.Visits(units.FastFood, counts[0])));
                actions.Add(Act(At(day, 19), EconomyAction.Visits(units.Restaurant, counts[1])));
                actions.Add(Act(At(day, 14), EconomyAction.Visits(units.PartyHall, counts[2])));
                actions.Add(Act(At(day, 14, 30), EconomyAction.Visits(units.Cinema, counts[3])));
                actions.Add(Act(At(day, 19, 30), EconomyAction.Visits(units.Cinema, counts[4])));
            }

            var commands = new List<DayCommand>
            {
                SetPrice(0, units.OfficeB, "office", "high"),
                SetPrice(3, units.CondoB, "condo", "high"),
                SetPrice(4, units.CondoA, "condo", "high"),
                SetPrice(5, units.Single, "single-room", "high"),
                SetPrice(8, units.OfficeB, "office", "low"),
                SetPrice(10, units.Suite, "suite", "low"),
            };
            return new EconomyScript(actions, commands);
        }

        private static ExpectedDay Expected(double balance, params (string Category, double Amount)[] changes)
        {
            var day = new ExpectedDay { Balance = balance };
            foreach (var (category, amount) in changes) day.Changes[category] = amount;
            return day;
        }

        /// <summary>Hand-computed from docs/design/economy.md; see the TS test for the working.</summary>
        public static readonly ExpectedDay[] ExpectedDays =
        {
            Expected(2_046_000, ("rent", 10_000), ("venues", 36_000)),
            Expected(2_242_000, ("condoSales", 175_000), ("hotel", 11_000), ("venues", 10_000)),
            Expected(2_282_900, ("rent", 15_000), ("hotel", 2_000), ("venues", 23_900)),
            Expected(2_298_900, ("hotel", 2_000), ("venues", 14_000)),
            Expected(2_312_767, ("hotel", 3_000), ("venues", 10_867)),
            Expected(2_333_767, ("hotel", 6_000), ("venues", 15_000)),
            Expected(2_276_667, ("rent", 15_000), ("hotel", 3_000), ("venues", 20_800), ("upkeep", -95_900)),
            Expected(2_316_400, ("rent", 10_000), ("hotel", 3_000), ("venues", 26_733)),
            Expected(2_339_800, ("hotel", 6_000), ("venues", 17_400)),
            Expected(2_375_300, ("rent", 5_000), ("hotel", 3_000), ("venues", 27_500)),
            Expected(2_624_967, ("condoSales", 230_000), ("hotel", 3_000), ("venues", 16_667)),
            Expected(2_653_967, ("venues", 29_000)),
            Expected(2_670_767, ("hotel", 4_000), ("venues", 12_800)),
            Expected(2_629_867, ("rent", 15_000), ("venues", 40_000), ("upkeep", -95_900)),
        };

        /// <summary>A week of totals with every category, the given lines filled in.</summary>
        public static JsRecord<CategoryTotals> WeekTotals(params (string Category, double Income, double Expense)[] lines)
        {
            var totals = new JsRecord<CategoryTotals>();
            foreach (var category in LedgerCategories.All)
            {
                var line = lines.FirstOrDefault(entry => entry.Category == category);
                totals.Set(category, new CategoryTotals { Income = line.Category == null ? 0 : line.Income, Expense = line.Category == null ? 0 : line.Expense });
            }
            return totals;
        }

        public static readonly JsRecord<CategoryTotals> WeekOne = WeekTotals(
            ("rent", 40_000, 0),
            ("hotel", 27_000, 0),
            ("condoSales", 175_000, 0),
            ("venues", 138_567, -8_000));

        public static readonly JsRecord<CategoryTotals> WeekTwo = WeekTotals(
            ("rent", 30_000, 0),
            ("hotel", 19_000, 0),
            ("condoSales", 230_000, 0),
            ("venues", 175_300, -5_200),
            ("upkeep", 0, -95_900));

        public static readonly JsRecord<CategoryTotals> UpkeepOnly = WeekTotals(("upkeep", 0, -95_900));

        public static EconomyRun RunTwoWeeks()
        {
            var (tower, units) = EconomyTower();
            return EconomyScenario.RunEconomyScenario(tower, EconomyScriptFor(units), Days);
        }

        public static string Json(object value) => JsonConvert.SerializeObject(value, Serialization.Settings);
    }

    public sealed class EconomyTwoWeeksFixture
    {
        internal EconomyRun Run { get; } = EconomyTwoWeeks.RunTwoWeeks();
    }

    /// <summary>Port of scenarios/economy-two-weeks.test.ts, "scenario: economy over two game weeks".</summary>
    [Trait("Category", "Slow")]
    public class EconomyTwoWeeksTests : IClassFixture<EconomyTwoWeeksFixture>
    {
        private readonly EconomyRun _run;

        public EconomyTwoWeeksTests(EconomyTwoWeeksFixture fixture)
        {
            _run = fixture.Run;
        }

        [Fact(DisplayName = "ends 14 days at step 120,960")]
        public void EndsAtStep()
        {
            Assert.Equal(2 * EconomyTwoWeeks.WeekSteps, _run.State.Step);
        }

        [Fact(DisplayName = "matches the hand-computed balance and categories at the end of every day")]
        public void MatchesExpectedDays()
        {
            var mismatch = EconomyScenario.FirstLedgerMismatch(_run.Days, EconomyTwoWeeks.ExpectedDays);
            Assert.True(mismatch == null, mismatch);
        }

        [Fact(DisplayName = "draws the stay lengths the hotel lines assume")]
        public void DrawsStayLengths()
        {
            var nights = _run.Events.OfType<HotelCheckInEvent>().Select(engineEvent => engineEvent.Nights);
            Assert.Equal(EconomyTwoWeeks.SeedOneNights, nights);
        }

        [Fact(DisplayName = "accepts every price change except the sold condo")]
        public void AcceptsPriceChanges()
        {
            Assert.Equal(
                new[] { "ok", "ok", "PRICE_LOCKED", "ok", "ok", "ok" },
                _run.Results.Select(result => result.Ok ? "ok" : result.Error));
        }

        [Fact(DisplayName = "keeps week two in previous week and only its upkeep in the new week")]
        public void KeepsWeekTwo()
        {
            Assert.Equal(EconomyTwoWeeks.Json(EconomyTwoWeeks.WeekTwo), EconomyTwoWeeks.Json(_run.State.Ledger.PreviousWeek));
            Assert.Equal(EconomyTwoWeeks.Json(EconomyTwoWeeks.UpkeepOnly), EconomyTwoWeeks.Json(_run.State.Ledger.CurrentWeek));
        }

        [Fact(DisplayName = "gives identical results on a second run")]
        public void SecondRun()
        {
            var second = EconomyTwoWeeks.RunTwoWeeks();
            Assert.Equal(EconomyTwoWeeks.Json(_run.Days), EconomyTwoWeeks.Json(second.Days));
            Assert.Equal(Hash.HashState(_run.State), Hash.HashState(second.State));
        }
    }

    /// <summary>Port of scenarios/economy-two-weeks.test.ts, "scenario: economy week boundary at step 60,480".</summary>
    public class EconomyWeekBoundaryTests
    {
        [Fact(DisplayName = "moves week one to previous week before charging upkeep")]
        public void MovesWeekOne()
        {
            var (tower, units) = EconomyTwoWeeks.EconomyTower();
            var script = EconomyTwoWeeks.EconomyScriptFor(units);
            var firstSixDays = EconomyScenario.RunEconomyScenario(tower, script, 6).State;
            var engine = EconomyScenario.CreateEconomyEngine(script.Actions);

            var sunday = engine.Step(firstSixDays, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay - 1).State;
            Assert.Equal(EconomyTwoWeeks.WeekSteps - 1, sunday.Step);
            Assert.Equal(EconomyTwoWeeks.Json(EconomyTwoWeeks.WeekOne), EconomyTwoWeeks.Json(sunday.Ledger.CurrentWeek));
            Assert.Equal(2_372_567, sunday.Money);

            var monday = engine.Step(sunday, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal(EconomyTwoWeeks.Json(EconomyTwoWeeks.WeekOne), EconomyTwoWeeks.Json(monday.Ledger.PreviousWeek));
            Assert.Equal(EconomyTwoWeeks.Json(EconomyTwoWeeks.UpkeepOnly), EconomyTwoWeeks.Json(monday.Ledger.CurrentWeek));
            Assert.Equal(2_276_667, monday.Money);
        }
    }
}
