using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of upkeep.test.ts.</summary>
    public class UpkeepTests
    {
        private static readonly double FirstMonday = Leases.StepsPerWeek;
        /// <summary>No fire or bomb threat in the first two weeks, so only upkeep moves the balance.</summary>
        private const double QuietSeed = 2;

        private static void AddStandardCar(TowerState state)
        {
            foreach (var shaft in state.Shafts.Values)
            {
                if (shaft.Type != "standard" || shaft.Cars.Count == 0) continue;
                var car = shaft.Cars[0];
                shaft.Cars.Add(new ElevatorCar
                {
                    HomeLevel = car.HomeLevel,
                    Level = car.Level,
                    Riders = car.Riders,
                    Trips = car.Trips,
                    Phase = car.Phase,
                    Direction = car.Direction,
                    PhaseStepsLeft = car.PhaseStepsLeft,
                    Assigned = car.Assigned,
                    Paid = car.Paid,
                    PlacedAtStep = car.PlacedAtStep,
                });
            }
        }

        private static TowerState UpkeepTower(double stars, double money = 2_000_000)
        {
            var state = TowerBuilder.BuildTower(new TowerPlan
            {
                Lobby = (0, 9, null),
                Floors = { new PlannedFloors { From = 2, To = 10, X0 = 0, X1 = 49 } },
                Units = { new PlannedUnit { Type = "security", Level = 2, X = 30 } },
                Shafts =
                {
                    new PlannedShaft { Type = "standard", X = 10, Bottom = 2, Top = 10 },
                    new PlannedShaft { Type = "express", X = 14, Bottom = 2, Top = 10 },
                },
            }).State;
            AddStandardCar(state);
            state.Transports.Set("t1", new Transport { Id = "t1", Type = "escalator", X = 16, Level = 3, Paid = 0, PlacedAtStep = 0 });
            state.Stars = stars;
            state.Money = money;
            state.Rng = Rng.CreateRng(QuietSeed);
            return state;
        }

        private static StepResult RunToStep(TowerState state, double target) =>
            Step.Run(state, new List<QueuedCommand>(), (int)(target - state.Step));

        private static double UpkeepExpense(JsRecord<CategoryTotals> week) => week["upkeep"].Expense;

        [Fact(DisplayName = "charges nothing at step 0 and the day before the first Monday")]
        public void NothingBeforeMonday()
        {
            var state = RunToStep(UpkeepTower(3), FirstMonday - 1).State;
            Assert.Equal(2_000_000, state.Money);
            Assert.Equal(0, UpkeepExpense(state.Ledger.CurrentWeek));
        }

        [Fact(DisplayName = "charges $88,000 at 3 stars on the first Monday")]
        public void FirstMonday3Stars()
        {
            var state = RunToStep(UpkeepTower(3), FirstMonday).State;
            Assert.Equal(2_000_000 - 88_000, state.Money);
            Assert.Equal(-88_000, UpkeepExpense(state.Ledger.CurrentWeek));
        }

        [Fact(DisplayName = "charges the lobby at $1,000 a column at 4 stars")]
        public void LobbyAt4Stars()
        {
            var state = RunToStep(UpkeepTower(4), FirstMonday).State;
            Assert.Equal(2_000_000 - 95_000, state.Money);
        }

        [Fact(DisplayName = "charges again every following Monday and not in between")]
        public void EveryMonday()
        {
            var state = RunToStep(UpkeepTower(3), FirstMonday + 1).State;
            var secondWeek = RunToStep(state, 2 * FirstMonday - 1).State;
            Assert.Equal(2_000_000 - 88_000, secondWeek.Money);
            var monday = RunToStep(secondWeek, 2 * FirstMonday).State;
            Assert.Equal(2_000_000 - 176_000, monday.Money);
            Assert.Equal(-88_000, UpkeepExpense(monday.Ledger.PreviousWeek));
            Assert.Equal(-88_000, UpkeepExpense(monday.Ledger.CurrentWeek));
        }

        [Fact(DisplayName = "charges a full week for a car added one step before Monday")]
        public void CarAddedBeforeMonday()
        {
            var tower = UpkeepTower(3);
            var before = RunToStep(tower, FirstMonday - 1).State;
            AddStandardCar(before);
            var state = RunToStep(before, FirstMonday).State;
            Assert.Equal(2_000_000 - 98_000, state.Money);
        }

        [Fact(DisplayName = "charges hotel rooms, a party hall and the other flat items by type")]
        public void FlatItemsByType()
        {
            var tower = TowerBuilder.BuildTower(new TowerPlan
            {
                Lobby = (0, 59, null),
                Floors = { new PlannedFloors { From = 2, To = 5, X0 = 0, X1 = 59 } },
                Units =
                {
                    new PlannedUnit { Type = "single-room", Level = 2, X = 0 },
                    new PlannedUnit { Type = "double-room", Level = 2, X = 10 },
                    new PlannedUnit { Type = "suite", Level = 2, X = 20 },
                    new PlannedUnit { Type = "party-hall", Level = 3, X = 0 },
                    new PlannedUnit { Type = "office", Level = 2, X = 50 },
                },
            }).State;
            tower.Stars = 2;
            foreach (var unit in tower.Units.Values) unit.Listed = false;
            var state = RunToStep(tower, FirstMonday).State;
            Assert.Equal(2_000 + 3_000 + 10_000 + 20_000, 2_000_000 - state.Money);
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "applies in full into the negative and emits the news once")]
        public void IntoTheNegative()
        {
            var tower = UpkeepTower(3, 40_000);
            var result = RunToStep(tower, 2 * FirstMonday);
            Assert.Equal(40_000 - 176_000, result.State.Money);
            var news = result.Events.OfType<NewsEvent>()
                .Where(engineEvent => engineEvent.Key != "news.vipNoSuite" && !ProgressNews.IsProgressNews(engineEvent.Key))
                .ToList();
            var only = Assert.Single(news);
            Assert.Equal(FirstMonday, only.Step);
            Assert.Equal("news.upkeepNegative", only.Key);
            Assert.Null(only.UnitId);
            Assert.Equal("{}", Newtonsoft.Json.JsonConvert.SerializeObject(only.Params,
                new Newtonsoft.Json.JsonSerializerSettings { NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore }));
            Assert.DoesNotContain(news, engineEvent => engineEvent.Key == "news.balanceNegative");
        }

        [Fact(DisplayName = "ends at -$48,000 from $40,000 and records the whole week")]
        public void EndsNegative()
        {
            var state = RunToStep(UpkeepTower(3, 40_000), FirstMonday).State;
            Assert.Equal(-48_000, state.Money);
        }

        [Fact(DisplayName = "does not charge or emit news for an empty tower")]
        public void EmptyTower()
        {
            var result = Step.RunDays(TowerBuilder.BuildTower(new TowerPlan()).State, 15);
            Assert.Equal(0, UpkeepExpense(result.State.Ledger.PreviousWeek));
            Assert.Empty(ProgressNews.WithoutProgressNews(result.Events));
        }

        private static TowerState Shops()
        {
            var state = TowerBuilder.BuildTower(new TowerPlan
            {
                Lobby = (0, 59, null),
                Floors = { new PlannedFloors { From = 2, To = 3, X0 = 0, X1 = 59 } },
                Units =
                {
                    new PlannedUnit { Type = "fast-food", Level = 2, X = 0 },
                    new PlannedUnit { Type = "retail-shop", Level = 2, X = 20 },
                    new PlannedUnit { Type = "restaurant", Level = 3, X = 0 },
                },
            }).State;
            state.Money = 1_000_000;
            return state;
        }

        private static Unit UnitOf(TowerState state, string type) => state.Units.Values.First(unit => unit.Type == type);

        private static double Charged(TowerState state)
        {
            var before = state.Money;
            Upkeep.ChargeWeeklyUpkeep(state);
            return before - state.Money;
        }

        [Fact(DisplayName = "charges each daily open hour: 12 for a fast food, 10 for a shop, 6 for a restaurant")]
        public void ChargesOpenHours() => Assert.Equal(12 * 250 + 10 * 150 + 6 * 400, Charged(Shops()));

        [Fact(DisplayName = "charges less for a fast food the player opens fewer hours")]
        public void FewerHours()
        {
            var state = Shops();
            UnitOf(state, "fast-food").Hours = new VenueHours { Open = 10, Close = 14 };
            Assert.Equal(4 * 250 + 10 * 150 + 6 * 400, Charged(state));
        }

        [Fact(DisplayName = "charges nothing for a fast food that is shut all day")]
        public void ShutAllDay()
        {
            var state = Shops();
            UnitOf(state, "fast-food").ActiveToday = false;
            Assert.Equal(10 * 150 + 6 * 400, Charged(state));
        }
    }
}
