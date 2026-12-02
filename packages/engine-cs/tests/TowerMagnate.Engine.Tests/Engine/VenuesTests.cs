using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of venues.test.ts.</summary>
    public class VenuesTests
    {
        private static readonly Engine PayoutEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(Venues.VenuePayoutHooks) }));

        private const double StartMoney = 1_000_000;
        private static readonly double StepsPerMinute = Calendar.StepsPerHour / 60;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * StepsPerMinute;

        private static double Pays(string type) => Balance.VenuePayoutHours[type].Pays;

        private static (TowerState Tower, string Id) TowerWith(string type, double placedAtStep = 0)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = type, X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            built.State.Money = StartMoney;
            var id = built.UnitIds[0];
            built.State.Units[id].PlacedAtStep = placedAtStep;
            return (built.State, id);
        }

        private static void SetCounts(TowerState tower, string id, double visits, double evening = 0)
        {
            var venue = tower.Units[id].Venue ?? throw new InvalidOperationException("not a venue");
            venue.Visits = visits;
            venue.EveningShowVisits = evening;
        }

        /// <summary>Runs from a few steps before the payout hour through its first step.</summary>
        private static TowerState RunThroughPayout(TowerState tower, string type, double day = 1)
        {
            var state = tower.Clone();
            state.Step = At(day, Pays(type)) - 5;
            return PayoutEngine.Step(state, Array.Empty<QueuedCommand>(), 6).State;
        }

        private static readonly (string Type, double[] Customers)[] Boundaries =
        {
            ("fast-food", new double[] { 0, 24, 25, 34, 35, 49, 50 }),
            ("restaurant", new double[] { 0, 24, 25, 34, 35, 49, 50 }),
            ("party-hall", new double[] { 0, 24, 25, 39, 40 }),
            ("cinema", new double[] { 0, 39, 40, 79, 80, 99, 100 }),
        };

        private static readonly string[] VenueTypes = Boundaries.Select(entry => entry.Type).ToArray();

        /// <summary>Hand-worked results of a fast food and a restaurant: a straight line between the bracket amounts.</summary>
        private static readonly Dictionary<string, Dictionary<double, double>> RunningResults = new Dictionary<string, Dictionary<double, double>>
        {
            ["fast-food"] = new Dictionary<double, double> { [0] = -3_000, [24] = 1_800, [25] = 2_000, [34] = 2_900, [35] = 3_000, [49] = 4_867, [50] = 5_000 },
            ["restaurant"] = new Dictionary<double, double> { [0] = -6_000, [24] = 3_600, [25] = 4_000, [34] = 5_800, [35] = 6_000, [49] = 9_733, [50] = 10_000 },
        };

        private static double ExpectedAmount(string type, double customers)
        {
            if (RunningResults.TryGetValue(type, out var running) && running.TryGetValue(customers, out var result)) return result;
            return Balance.DailyIncomeBrackets[type].Where(bracket => customers >= bracket.MinCustomers).Last().Amount;
        }

        private static List<(string Key, string? UnitId)> NewsOf(StepResult result) =>
            result.Events.OfType<NewsEvent>().Select(news => (news.Key, news.UnitId)).ToList();

        private static List<(string Key, string? UnitId)> Expected(bool reported, string key, string id) =>
            reported ? new List<(string, string?)> { (key, id) } : new List<(string, string?)>();

        [Fact(DisplayName = "adds the income of each customer: $200 each from -$3,000 up to the first bracket")]
        public void RunningResultOfFastFood()
        {
            var (tower, id) = TowerWith("fast-food");
            foreach (var (customers, result) in new (double, double)[] { (0, -3_000), (1, -2_800), (10, -1_000), (15, 0) })
            {
                SetCounts(tower, id, customers);
                Assert.Equal(result, Venues.FoodVenueSummary(tower, tower.Units[id])?.ResultToday);
            }
        }

        public static IEnumerable<object[]> BoundaryCases() =>
            Boundaries.SelectMany(entry => entry.Customers.Select(customers => new object[] { entry.Type, customers }));

        [Theory(DisplayName = "pays a venue with %i customers by the table")]
        [MemberData(nameof(BoundaryCases))]
        public void PaysByTable(string type, double customers)
        {
            var (tower, id) = TowerWith(type);
            // A cinema's customers are the average of two shows, so both shows get the same audience.
            SetCounts(tower, id, customers, type == "cinema" ? customers : 0);
            var after = RunThroughPayout(tower, type);
            var amount = ExpectedAmount(type, customers);
            Assert.Equal(StartMoney + amount, after.Money);
            Assert.Equal(Math.Max(amount, 0), after.Ledger.CurrentWeek["venues"].Income);
            Assert.Equal(Math.Min(amount, 0), after.Ledger.CurrentWeek["venues"].Expense);
        }

        [Theory(DisplayName = "%s with %i visits reports a loss notice: %s")]
        [InlineData("fast-food", "news.fastFoodLoss", 14, true)]
        [InlineData("fast-food", "news.fastFoodLoss", 15, false)]
        [InlineData("restaurant", "news.restaurantLoss", 14, true)]
        [InlineData("restaurant", "news.restaurantLoss", 15, false)]
        public void LossNotice(string type, string key, double visits, bool reported)
        {
            var (tower, id) = TowerWith(type);
            SetCounts(tower, id, visits);
            var state = tower.Clone();
            state.Step = At(1, Pays(type)) - 5;
            Assert.Equal(Expected(reported, key, id), NewsOf(PayoutEngine.Step(state, Array.Empty<QueuedCommand>(), 6)));
        }

        [Fact(DisplayName = "reports no notice for a venue that was not open that day")]
        public void NoNoticeWhenNotOpen()
        {
            var late = TowerWith("fast-food", At(1, 8, 1));
            var state = late.Tower.Clone();
            state.Step = At(1, 20) - 5;
            Assert.Empty(PayoutEngine.Step(state, Array.Empty<QueuedCommand>(), 6).Events);
        }

        [Theory(DisplayName = "%s with %i and %i visits reports its notice: %s")]
        [InlineData("cinema", "news.cinemaLowAudience", 0, 79, true)]
        [InlineData("cinema", "news.cinemaLowAudience", 40, 40, false)]
        [InlineData("cinema", "news.cinemaLowAudience", 40, 39, true)]
        [InlineData("party-hall", "news.partyHallEmpty", 24, 0, true)]
        [InlineData("party-hall", "news.partyHallEmpty", 25, 0, false)]
        public void ShowNotice(string type, string key, double visits, double evening, bool reported)
        {
            var (tower, id) = TowerWith(type);
            SetCounts(tower, id, visits, evening);
            var state = tower.Clone();
            state.Step = At(1, Pays(type)) - 5;
            Assert.Equal(Expected(reported, key, id), NewsOf(PayoutEngine.Step(state, Array.Empty<QueuedCommand>(), 6)));
        }

        [Fact(DisplayName = "reports no cinema notice once the film is 56 days old")]
        public void NoCinemaNoticeForOldFilm()
        {
            var (tower, id) = TowerWith("cinema");
            tower.Units[id].Venue!.FilmChangedAtStep = At(1, 0) - 56 * Clock.StepsPerDay;
            var state = tower.Clone();
            state.Step = At(1, Pays("cinema")) - 5;
            Assert.Empty(NewsOf(PayoutEngine.Step(state, Array.Empty<QueuedCommand>(), 6)));
        }

        [Fact(DisplayName = "averages the two cinema shows and rounds down")]
        public void AveragesCinemaShows()
        {
            var (tower, id) = TowerWith("cinema");
            SetCounts(tower, id, 80, 79);
            Assert.Equal(StartMoney + 2_000, RunThroughPayout(tower, "cinema").Money);
            SetCounts(tower, id, 100, 99);
            Assert.Equal(StartMoney + 10_000, RunThroughPayout(tower, "cinema").Money);
        }

        [Theory(DisplayName = "pays %s once, at the first step of its payout hour")]
        [InlineData("fast-food")]
        [InlineData("restaurant")]
        [InlineData("party-hall")]
        [InlineData("cinema")]
        public void PaysOnce(string type)
        {
            var (tower, id) = TowerWith(type);
            SetCounts(tower, id, 100, 100);
            var payStep = At(1, Pays(type));
            var before = tower.Clone();
            before.Step = payStep - 2;
            var early = PayoutEngine.Step(before, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal(payStep - 1, early.Step);
            Assert.Equal(StartMoney, early.Money);
            var onTime = PayoutEngine.Step(early, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal(payStep, onTime.Step);
            Assert.NotEqual(StartMoney, onTime.Money);
            var paid = onTime.Money;
            Assert.Equal(paid, PayoutEngine.Step(onTime, Array.Empty<QueuedCommand>(), (int)Calendar.StepsPerHour).State.Money);
        }

        [Fact(DisplayName = "gives no payout the day a fast food is placed after it opened")]
        public void NoPayoutWhenPlacedLate()
        {
            var (tower, id) = TowerWith("fast-food", At(1, 8, 1));
            var after = RunThroughPayout(tower, "fast-food");
            Assert.Equal(StartMoney, after.Money);
            var yesterday = after.Units[id].Venue!.Yesterday!;
            Assert.Equal(0, yesterday.Visits);
            Assert.Null(yesterday.Result);
        }

        [Fact(DisplayName = "charges a fast food placed exactly at opening time")]
        public void ChargesAtOpening()
        {
            var (tower, _) = TowerWith("fast-food", At(1, 8));
            Assert.Equal(StartMoney - 3_000, RunThroughPayout(tower, "fast-food").Money);
        }

        [Fact(DisplayName = "gives no payout the day a cinema is placed after the 14:00 show starts")]
        public void NoCinemaPayoutWhenPlacedLate()
        {
            var (tower, id) = TowerWith("cinema", At(1, 14, 1));
            SetCounts(tower, id, 200, 200);
            Assert.Equal(StartMoney, RunThroughPayout(tower, "cinema").Money);
        }

        [Fact(DisplayName = "pays on the next day after a late placement")]
        public void PaysNextDay()
        {
            var (tower, _) = TowerWith("fast-food", At(1, 8, 1));
            Assert.Equal(StartMoney - 3_000, RunThroughPayout(tower, "fast-food", 2).Money);
        }

        [Fact(DisplayName = "lets a restaurant loss take the balance below zero")]
        public void LossBelowZero()
        {
            var (tower, _) = TowerWith("restaurant");
            tower.Money = 2_000;
            Assert.Equal(-4_000, RunThroughPayout(tower, "restaurant").Money);
        }

        [Fact(DisplayName = "pays one entry per venue of the type")]
        public void OneEntryPerVenue()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 0, Level = 2 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 20, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            built.State.Money = StartMoney;
            SetCounts(built.State, built.UnitIds[0], 50);
            var after = RunThroughPayout(built.State, "fast-food");
            Assert.Equal(StartMoney + 5_000 - 3_000, after.Money);
        }

        [Fact(DisplayName = "keeps yesterday and starts a new count after the payout")]
        public void KeepsYesterday()
        {
            var (tower, id) = TowerWith("party-hall");
            SetCounts(tower, id, 30);
            var venue = RunThroughPayout(tower, "party-hall").Units[id].Venue!;
            Assert.Equal(0, venue.Visits);
            Assert.Equal(0, venue.EveningShowVisits);
            Assert.Equal(30, venue.Yesterday!.Visits);
            Assert.Equal(5_000, venue.Yesterday.Result);
        }

        private static bool Visit(TowerState tower, string id, double hour, double minute = 0)
        {
            tower.Step = At(1, hour, minute);
            return Venues.RecordVenueVisit(tower, id);
        }

        [Fact(DisplayName = "counts visits that start between opening and payout")]
        public void CountsBetweenOpeningAndPayout()
        {
            var (tower, id) = TowerWith("fast-food");
            Assert.False(Visit(tower, id, 7, 59));
            Assert.True(Visit(tower, id, 8));
            Assert.True(Visit(tower, id, 19, 59));
            Assert.False(Visit(tower, id, 20));
            Assert.Equal(2, tower.Units[id].Venue!.Visits);
        }

        [Fact(DisplayName = "counts a cinema entry only during the two show windows")]
        public void CinemaShowWindows()
        {
            var (tower, id) = TowerWith("cinema");
            Assert.False(Visit(tower, id, 13, 59));
            Assert.True(Visit(tower, id, 14));
            Assert.True(Visit(tower, id, 15, 59));
            Assert.False(Visit(tower, id, 17));
            Assert.True(Visit(tower, id, 19));
            Assert.False(Visit(tower, id, 21));
            Assert.Equal(2, tower.Units[id].Venue!.Visits);
            Assert.Equal(1, tower.Units[id].Venue!.EveningShowVisits);
        }

        [Fact(DisplayName = "counts retail shop visits from 10:00 to 20:00 only while the shop has a tenant")]
        public void RetailShopVisits()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            var id = built.UnitIds[0];
            Assert.False(Visit(state, id, 12));
            state.Units[id].Lease = new Lease { AnchorStep = 0, NextDueStep = At(8, 0) };
            Assert.False(Visit(state, id, 9, 59));
            Assert.True(Visit(state, id, 10));
            Assert.True(Visit(state, id, 19, 59));
            Assert.False(Visit(state, id, 20));
            Assert.Equal(0, state.Units[id].Venue!.Visits);
            Assert.Equal(2, state.Units[id].Venue!.CountToday);
            Assert.True(state.Units[id].Used);
        }

        [Fact(DisplayName = "adds the trip stress of counted visits that were walked")]
        public void AddsTripStress()
        {
            var (tower, id) = TowerWith("restaurant");
            tower.Step = At(1, 18);
            Assert.True(Venues.RecordVenueVisit(tower, id, 120));
            Assert.True(Venues.RecordVenueVisit(tower, id, 30));
            Assert.True(Venues.RecordVenueVisit(tower, id));
            tower.Step = At(1, 23);
            Assert.False(Venues.RecordVenueVisit(tower, id, 500));
            var venue = tower.Units[id].Venue!;
            Assert.Equal(3, venue.Visits);
            Assert.Equal(3, venue.CountToday);
            Assert.Equal(150, venue.StressSum);
            Assert.Equal(2, venue.StressTrips);
        }

        [Fact(DisplayName = "rolls the day over into the previous-day count with the average stress")]
        public void RollsTheDay()
        {
            var venue = Units.NewVenueDay();
            venue.CountToday = 9;
            venue.StressSum = 301;
            venue.StressTrips = 3;
            Assert.Equal(100, Venues.RollVenueDay(venue));
            Assert.Equal(0, venue.CountToday);
            Assert.Equal(9, venue.PreviousDayCount);
            Assert.Equal(0, venue.StressSum);
            Assert.Null(Venues.RollVenueDay(venue));
            Assert.Equal(0, venue.PreviousDayCount);
        }

        [Fact(DisplayName = "refuses a unit that is not a venue")]
        public void RefusesNonVenue()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = "office", X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            var error = Assert.Throws<InvalidOperationException>(() => Venues.RecordVenueVisit(built.State, built.UnitIds[0]));
            Assert.Contains("not a food", error.Message);
        }

        private static BuiltTower ScenarioTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(10, 0, 120);
            for (var index = 0; index < VenueTypes.Length; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = VenueTypes[index], X = 0, Level = index * 2 + 2 });
            }
            var built = TowerBuilder.BuildTower(plan);
            built.State.Money = StartMoney;
            var counts = new Dictionary<string, (double, double)>
            {
                ["fast-food"] = (40, 0),
                ["restaurant"] = (10, 0),
                ["party-hall"] = (45, 0),
                ["cinema"] = (90, 70),
            };
            for (var index = 0; index < VenueTypes.Length; index++)
            {
                var (visits, evening) = counts[VenueTypes[index]];
                SetCounts(built.State, built.UnitIds[index], visits, evening);
            }
            built.State.Step = At(1, 0);
            return built;
        }

        [Fact(DisplayName = "pays each venue its table amount at its payout step")]
        public void ScenarioPayments()
        {
            var tower = ScenarioTower().State;
            var payments = new List<(double Step, double Amount)>();
            while (tower.Step < At(2, 0))
            {
                var money = tower.Money;
                tower = Step.Run(tower, Array.Empty<QueuedCommand>(), 1).State;
                if (tower.Money != money) payments.Add((tower.Step, tower.Money - money));
            }
            Assert.Equal(new List<(double, double)>
            {
                (At(1, 17), 10_000),
                (At(1, 20), 3_667),
                (At(1, 21), 10_000),
                (At(1, 23), -2_000),
            }, payments);
            Assert.Equal(23_667, tower.Ledger.CurrentWeek["venues"].Income);
        }

        [Fact(DisplayName = "reports each venue day result as unit money, negative for a loss")]
        public void ScenarioUnitMoney()
        {
            var built = ScenarioTower();
            var run = Step.Run(built.State, Array.Empty<QueuedCommand>(), (int)(At(2, 0) - At(1, 0)));
            var money = run.Events.OfType<UnitMoneyEvent>().Select(item => (item.UnitId, item.Amount)).ToList();
            Assert.Equal(4, money.Count);
            Assert.Equal(new double[] { -2_000, 3_667, 10_000, 10_000 }, money.Select(item => item.Amount).OrderBy(amount => amount));
            Assert.Equal(new HashSet<string>(built.UnitIds), new HashSet<string>(money.Select(item => item.UnitId)));
        }

        [Fact(DisplayName = "counts visits by hour and averages the last finished days")]
        public void SummaryByHour()
        {
            var (tower, id) = TowerWith("fast-food");
            var venue = tower.Units[id].Venue!;
            tower.Step = At(1, 9, 10);
            Venues.RecordVenueVisit(tower, id);
            Venues.RecordVenueVisit(tower, id);
            tower.Step = At(1, 11);
            Venues.RecordVenueVisit(tower, id);
            var first = Venues.FoodVenueSummary(tower, tower.Units[id])!;
            Assert.Equal(3, first.Served);
            Assert.Equal(8, first.Opens);
            Assert.Equal(20, first.Closes);
            Assert.Equal(-2_400, first.ResultToday);
            Assert.Equal(new double[] { 0, 2, 0, 1 }, first.Today);
            Assert.Empty(first.Average);

            Venues.RollVenueDay(venue);
            // TS sets hourly[9] on an empty array; the holes before it read as 0.
            venue.Hourly = Enumerable.Repeat(0.0, 9).Append(4).ToList();
            Venues.RollVenueDay(venue);
            tower.Step = At(2, 10);
            var summary = Venues.FoodVenueSummary(tower, tower.Units[id])!;
            Assert.Equal(new double[] { 0, 3, 0 }, summary.Average.Take(3));
            Assert.Equal(new double[] { 0, 0, 0 }, summary.Today);
            Assert.Equal(12, summary.Average.Count);
        }

        [Fact(DisplayName = "reads a venue saved without hourly counts as empty")]
        public void SummaryWithoutHourly()
        {
            var (tower, id) = TowerWith("restaurant");
            tower.Step = At(1, 18);
            var summary = Venues.FoodVenueSummary(tower, tower.Units[id]);
            Assert.Equal(new double[] { 0, 0 }, summary!.Today);
            Assert.Null(Venues.FoodVenueSummary(tower, Units.NewUnit("u9", "office", 0, 1)));
        }
    }
}
