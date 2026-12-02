using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/scenario.test.ts.</summary>
    public class ScenarioTests
    {
        [Fact(DisplayName = "runs the requested number of days from a fresh tower")]
        public void RunsDays()
        {
            var run = Scenario.RunScenario(new ScenarioSetup { Seed = 3, Days = 7 });
            Assert.Equal(7 * Clock.StepsPerDay, run.State.Step);
        }

        [Fact(DisplayName = "feeds each scripted command in on its day")]
        public void FeedsScriptedCommands()
        {
            var seenAtStep = new List<double>();
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>
                {
                    ["buildFloor"] = (context, _) =>
                    {
                        seenAtStep.Add(context.State.Step);
                        return CommandOutcome.Accepted(0, 0, new List<EngineEvent>());
                    },
                },
                Array.Empty<SimulationSystem>()));
            var command = new BuildFloorCommand { Level = 1, X0 = 0, X1 = 3 };
            var run = Scenario.RunScenario(new ScenarioSetup
            {
                Days = 3,
                Engine = engine,
                Script = new[] { new ScriptedCommand(0, command), new ScriptedCommand(2, command) },
            });
            Assert.Equal(new[] { 0, 2 * Clock.StepsPerDay }, seenAtStep);
            Assert.Equal(new[] { "s1", "s2" }, run.Results.Select(result => result.Id));
        }

        [Fact(DisplayName = "refuses a scripted command after the last day")]
        public void RefusesLateCommand()
        {
            var command = new BuildFloorCommand { Level = 1, X0 = 0, X1 = 3 };
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                Scenario.RunScenario(new ScenarioSetup { Days = 2, Script = new[] { new ScriptedCommand(2, command) } }));
        }

        [Fact(DisplayName = "starts from a given tower and counts days from its step")]
        public void StartsFromTower()
        {
            var tower = Scenario.RunScenario(new ScenarioSetup { Days = 1 }).State;
            var run = Scenario.RunScenario(new ScenarioSetup { Tower = tower, Days = 2 });
            Assert.Equal(3 * Clock.StepsPerDay, run.State.Step);
        }

        [Fact(DisplayName = "refuses both a starting tower and a seed")]
        public void RefusesTowerAndSeed()
        {
            var tower = Scenario.RunScenario(new ScenarioSetup { Days = 0 }).State;
            var error = Assert.Throws<ArgumentException>(() => Scenario.RunScenario(new ScenarioSetup { Tower = tower, Seed = 2, Days = 1 }));
            Assert.Contains("not both", error.Message);
        }
    }

    /// <summary>Port of testing/tower-builder.test.ts.</summary>
    public class TowerBuilderTests
    {
        private static TowerPlan Plan(double floorCount, double x0, double x1, params PlannedUnit[] units)
        {
            var plan = TowerBuilder.PlainTowerPlan(floorCount, x0, x1);
            plan.Units.AddRange(units);
            return plan;
        }

        private static string? OccupantText(TowerState state, double level, double x)
        {
            var occupant = Grid.OccupantAt(state.Grid, level, x);
            return occupant switch
            {
                null => null,
                UnitOccupant unit => "unit:" + unit.Id,
                ShaftOccupant shaft => "shaft:" + shaft.Id,
                _ => occupant.Kind,
            };
        }

        [Fact(DisplayName = "lays a main lobby on level 1 and floors above it")]
        public void LaysLobbyAndFloors()
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(3, 100, 139)).State;
            Assert.Equal("lobby", Grid.StructureAt(state.Grid, 1, 100));
            Assert.Equal("floor", Grid.StructureAt(state.Grid, 3, 139));
            Assert.Null(Grid.StructureAt(state.Grid, 4, 120));
            Assert.Equal(1, state.Grid.MainLobbyHeight);
        }

        [Fact(DisplayName = "crosses from basements to level 1 without a level 0")]
        public void CrossesFromBasements()
        {
            var state = TowerBuilder.BuildTower(new TowerPlan
            {
                Floors = new List<PlannedFloors> { new PlannedFloors { From = -2, To = 2, X0 = 0, X1 = 9 } },
            }).State;
            var levels = state.Grid.Levels.Keys.Select(key => double.Parse(key, CultureInfo.InvariantCulture)).OrderBy(level => level);
            Assert.Equal(new double[] { -2, -1, 1, 2 }, levels);
        }

        [Fact(DisplayName = "places units with their catalog width and hands out ids in order")]
        public void PlacesUnits()
        {
            var plan = Plan(2, 100, 139, new PlannedUnit { Type = "office", Level = 2, X = 110 });
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 2 });
            var built = TowerBuilder.BuildTower(plan);
            Assert.Equal(new[] { "u1" }, built.UnitIds);
            Assert.Equal(new[] { "s2" }, built.ShaftIds);
            Assert.Equal("unit:u1", OccupantText(built.State, 2, 118));
            Assert.Null(OccupantText(built.State, 2, 119));
            Assert.Equal("shaft:s2", OccupantText(built.State, 1, 103));
            Assert.Null(OccupantText(built.State, 1, 104));
            Assert.Equal(3, built.State.NextId);
        }

        [Fact(DisplayName = "gives multi-level units every level they cover")]
        public void MultiLevelUnits()
        {
            var state = TowerBuilder.BuildTower(Plan(3, 100, 139, new PlannedUnit { Type = "cinema", Level = 2, X = 100 })).State;
            Assert.Equal("unit:u1", OccupantText(state, 2, 100));
            Assert.Equal("unit:u1", OccupantText(state, 3, 100));
        }

        [Fact(DisplayName = "refuses a unit with no floor under it")]
        public void RefusesUnitWithoutFloor()
        {
            var error = Assert.ThrowsAny<Exception>(() => TowerBuilder.BuildTower(Plan(2, 100, 109, new PlannedUnit { Type = "office", Level = 2, X = 105 })));
            Assert.Contains("has no floor", error.Message);
        }

        [Fact(DisplayName = "refuses units that overlap")]
        public void RefusesOverlap()
        {
            var error = Assert.ThrowsAny<Exception>(() => TowerBuilder.BuildTower(Plan(
                2, 100, 139,
                new PlannedUnit { Type = "office", Level = 2, X = 100 },
                new PlannedUnit { Type = "office", Level = 2, X = 108 })));
            Assert.Contains("already occupied", error.Message);
        }

        [Fact(DisplayName = "refuses shafts as units")]
        public void RefusesShaftAsUnit()
        {
            var error = Assert.ThrowsAny<Exception>(() => TowerBuilder.BuildTower(Plan(2, 100, 139, new PlannedUnit { Type = "standard-elevator", Level = 1, X = 100 })));
            Assert.Contains("plan it as a shaft", error.Message);
        }
    }

    /// <summary>Port of testing/economy-scenario.test.ts.</summary>
    public class EconomyScenarioHelperTests
    {
        private static CategoryChanges Changes(params (string Category, double Amount)[] entries)
        {
            var changes = new CategoryChanges();
            foreach (var (category, amount) in entries) changes[category] = amount;
            return changes;
        }

        private static EconomyDay Day(int index, double balance, CategoryChanges changes) => new EconomyDay
        {
            Day = index,
            FirstStep = index * 8640 + 1,
            LastStep = (index + 1) * 8640,
            Balance = balance,
            Changes = changes,
        };

        [Fact(DisplayName = "reports what each category moved inside one week")]
        public void ChangesInsideWeek()
        {
            var before = Money.CreateLedger();
            before.CurrentWeek["rent"].Income = 10_000;
            var after = Money.CreateLedger();
            after.CurrentWeek["rent"].Income = 25_000;
            after.CurrentWeek["venues"].Expense = -3_000;
            Assert.Equal(Changes(("rent", 15_000), ("venues", -3_000)), EconomyScenario.LedgerChanges(before, after, false));
        }

        [Fact(DisplayName = "adds the rolled week and the new week when a Monday falls inside the span")]
        public void ChangesAcrossWeekRoll()
        {
            var before = Money.CreateLedger();
            before.CurrentWeek["hotel"].Income = 4_000;
            var after = Money.CreateLedger();
            after.PreviousWeek["hotel"].Income = 10_000;
            after.CurrentWeek["upkeep"].Expense = -131_000;
            Assert.Equal(Changes(("hotel", 6_000), ("upkeep", -131_000)), EconomyScenario.LedgerChanges(before, after, true));
        }

        [Fact(DisplayName = "is null when every day matches")]
        public void NullWhenMatching()
        {
            var days = new[] { Day(0, 100, Changes(("rent", 100))) };
            Assert.Null(EconomyScenario.FirstLedgerMismatch(days, new[] { new ExpectedDay { Balance = 100, Changes = Changes(("rent", 100)) } }));
        }

        [Fact(DisplayName = "names the first wrong day and the category that differs")]
        public void NamesFirstWrongDay()
        {
            var actual = new[] { Day(0, 100, Changes(("rent", 100))), Day(1, 150, Changes(("hotel", 50))), Day(2, 0, Changes()) };
            var expected = new[]
            {
                new ExpectedDay { Balance = 100, Changes = Changes(("rent", 100)) },
                new ExpectedDay { Balance = 160, Changes = Changes(("hotel", 60)) },
                new ExpectedDay { Balance = 1, Changes = Changes() },
            };
            var diff = EconomyScenario.FirstLedgerMismatch(actual, expected);
            Assert.Contains("day 1 (tuesday, steps 8641 to 17280)", diff);
            Assert.Contains("hotel          expected 60, got 50   <- differs", diff);
            Assert.Contains("balance        expected 160, got 150   <- differs", diff);
            Assert.DoesNotContain("day 2", diff);
        }

        [Fact(DisplayName = "says so when the run has a different number of days")]
        public void DifferentDayCount()
        {
            Assert.Equal(
                "Expected 1 days, the run has 0",
                EconomyScenario.FirstLedgerMismatch(Array.Empty<EconomyDay>(), new[] { new ExpectedDay { Balance = 0, Changes = Changes() } }));
        }
    }
}
