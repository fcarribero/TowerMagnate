using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of leases.test.ts. The C# step changes the state in place, so values read before a step are kept in locals.</summary>
    public class LeasesTests
    {
        private const double Tuesday0912 = 8_640 + 9 * 360 + 12 * 6;
        /// <summary>Rent is counted from 07:00 of the day the contract starts.</summary>
        private const double Tuesday07 = 8_640 + 7 * 360;
        private static readonly double Week = Leases.StepsPerWeek;

        internal static (TowerState Tower, string UnitId) TowerWithOneUnit(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units.Add(new PlannedUnit { Type = type, X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        internal static SimulationSystem MoveInSystem(string unitId, double at) => context =>
        {
            if (context.State.Step == at) Leases.MoveInTenant(context, unitId);
        };

        /// <summary>Scripted customers: each lease week's visits arrive together, one step after it starts.</summary>
        private static SimulationSystem CustomersSystem(string unitId, double moveInAt, Func<double, double> weeklyVisits) => context =>
        {
            if (!context.State.Units.TryGetValue(unitId, out var unit)) return;
            var lease = unit.Lease;
            if (lease == null || context.State.Step != lease.NextDueStep - Week + 1) return;
            var week = JsMath.Max(0, JsMath.Round((lease.AnchorStep - moveInAt) / Week));
            var visits = weeklyVisits(week);
            for (var visit = 0; visit < visits; visit++) Leases.RecordShopVisit(context.State, unit);
        };

        private static Func<double, double> Visits(params double[] weeks) => week => week < weeks.Length ? weeks[(int)week] : 0;

        private static (TowerState Tower, string UnitId, Engine Engine) LeaseRun(
            double moveInAt = Tuesday0912, TenantEvaluator? evaluate = null, string type = "office", Func<double, double>? weeklyVisits = null)
        {
            var visits = weeklyVisits ?? (type == "retail-shop" ? (Func<double, double>)(_ => 70) : _ => 0);
            var (tower, unitId) = TowerWithOneUnit(type);
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[]
            {
                MoveInSystem(unitId, moveInAt),
                Leases.CreateLeaseSystem(evaluate),
                CustomersSystem(unitId, moveInAt, visits),
            }));
            return (tower, unitId, engine);
        }

        private static StepResult Run(Engine engine, TowerState state, double steps) =>
            engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps);

        private static TenantEvaluator Always(string? evaluation) => (_, __) => evaluation;

        private static List<string> NewsOf(IEnumerable<EngineEvent> events) => events.OfType<NewsEvent>().Select(news => news.Key).ToList();

        private static void AssertLeaseEnded(EngineEvent engineEvent, double step, string unitId)
        {
            var ended = Assert.IsType<LeaseEndedEvent>(engineEvent);
            Assert.Equal(step, ended.Step);
            Assert.Equal(unitId, ended.UnitId);
        }

        private static void AssertNews(EngineEvent engineEvent, double step, string key, string unitId)
        {
            var news = Assert.IsType<NewsEvent>(engineEvent);
            Assert.Equal(step, news.Step);
            Assert.Equal(key, news.Key);
            Assert.Equal(unitId, news.UnitId);
            Assert.Equal("{}", Newtonsoft.Json.JsonConvert.SerializeObject(news.Params, Serialization.Settings));
        }

        private static void AssertLease(Lease? lease, double anchorStep, double nextDueStep, double weekVisits, double rent)
        {
            Assert.NotNull(lease);
            Assert.Equal(anchorStep, lease!.AnchorStep);
            Assert.Equal(nextDueStep, lease.NextDueStep);
            Assert.Equal(weekVisits, lease.WeekVisits);
            Assert.Equal(rent, lease.Rent);
        }

        [Fact(DisplayName = "pays $10,000 at move-in and every week at the same weekday and minute")]
        public void PaysEveryWeek()
        {
            var (tower, _, engine) = LeaseRun();
            var payments = new List<double>();
            var state = tower;
            for (var s = 0; s < 4; s++)
            {
                var due = s == 0 ? Tuesday0912 : Tuesday07 + s * Week;
                state = Run(engine, state, due - 1 - state.Step).State;
                var moneyBefore = state.Money;
                state = Run(engine, state, 1).State;
                Assert.Equal(10_000, state.Money - moneyBefore);
                payments.Add(state.Step);
            }
            Assert.Equal(new double[] { 1, 1, 1, 1 }, payments.Select(step => Calendar.DateOfStep(step).Weekday));
            Assert.Equal(Enumerable.Repeat(Tuesday07 % 8_640, 3), payments.Skip(1).Select(step => step % 8_640));
            Assert.Equal(new[] { Tuesday0912 }.Concat(new[] { 1, 2, 3 }.Select(week => Tuesday07 + week * Week)), payments);
        }

        [Fact(DisplayName = "collects five payments and four weekly renewals over five weeks")]
        public void FiveWeeks()
        {
            var (tower, unitId, engine) = LeaseRun();
            var startMoney = tower.Money;
            var run = Run(engine, tower, Tuesday07 + 5 * Week - 1);
            var types = run.Events.Select(e => e.Type).ToList();
            Assert.Single(types, type => type == "leaseSigned");
            Assert.Equal(4, types.Count(type => type == "leaseRenewed"));
            Assert.Equal(5 * 10_000, run.State.Money - startMoney);
            AssertLease(run.State.Units[unitId].Lease, Tuesday07 + 4 * Week, Tuesday07 + 5 * Week, 0, 10_000);
        }

        [Fact(DisplayName = "books rent under the rent ledger category")]
        public void BooksRent()
        {
            var (tower, _, engine) = LeaseRun(moveInAt: 1);
            var run = Run(engine, tower, 1);
            Assert.Equal(10_000, run.State.Ledger.CurrentWeek["rent"].Income);
        }

        [Fact(DisplayName = "marks the unit used and emits leaseSigned at move-in")]
        public void MarksUsed()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: 5);
            var run = Run(engine, tower, 5);
            Assert.True(run.State.Units[unitId].Used);
            Assert.Contains(run.Events, e => e is LeaseSignedEvent signed && signed.Step == 5 && signed.UnitId == unitId);
            Assert.Contains(run.Events, e => e is UnitMoneyEvent money && money.UnitId == unitId && money.Reason == "rent");
        }

        [Fact(DisplayName = "gives an office a new furniture seed when a tenant signs and keeps it on renewal")]
        public void FurnitureSeed()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: 10, evaluate: Always("good"));
            var unit = tower.Units[unitId];
            var (x, level) = (unit.X, unit.Level);
            var signed = Run(engine, tower, 11).State;
            var look = signed.Units[unitId].Look;
            Assert.Equal(Units.LookSeed(unitId, x, level, 10), look);
            var renewed = Run(engine, signed, 10 + Week + 1 - signed.Step).State;
            Assert.True(renewed.Units[unitId].Lease?.AnchorStep > 10);
            Assert.Equal(look, renewed.Units[unitId].Look);
        }

        [Fact(DisplayName = "keeps the week paid at the old price and charges the new price at the next weekly renewal")]
        public void NewPriceAtRenewal()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: 10);
            var startMoney = tower.Money;
            var signed = Run(engine, tower, 20).State;
            signed.Units[unitId].Price = 15_000;
            var before = Run(engine, signed, 10 + Week - 1 - signed.Step).State;
            Assert.Equal(10_000, before.Money - startMoney);
            Assert.Equal(10_000, before.Units[unitId].Lease?.Rent);
            var moneyBefore = before.Money;
            var after = Run(engine, before, 1).State;
            Assert.Equal(15_000, after.Money - moneyBefore);
            Assert.Equal(15_000, after.Units[unitId].Lease?.Rent);
        }

        [Fact(DisplayName = "renews on good or fair and pays the new week at once")]
        public void RenewsOnGoodOrFair()
        {
            foreach (var evaluation in new[] { "good", "fair" })
            {
                var (tower, unitId, engine) = LeaseRun(moveInAt: 10, evaluate: Always(evaluation));
                var before = Run(engine, tower, 10 + Week - 1);
                var moneyBefore = before.State.Money;
                var after = Run(engine, before.State, 1);
                Assert.Equal(10_000, after.State.Money - moneyBefore);
                Assert.Contains(after.Events, e => e is LeaseRenewedEvent renewed && renewed.Step == 10 + Week && renewed.UnitId == unitId);
            }
        }

        [Fact(DisplayName = "lets the tenant leave on a poor evaluation without paying")]
        public void LeavesOnPoor()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: 10, evaluate: Always("poor"));
            var before = Run(engine, tower, 10 + Week - 1);
            var moneyBefore = before.State.Money;
            var after = Run(engine, before.State, 1);
            Assert.Equal(moneyBefore, after.State.Money);
            Assert.Null(after.State.Units[unitId].Lease);
            Assert.Equal(2, after.Events.Count);
            AssertLeaseEnded(after.Events[0], 10 + Week, unitId);
            AssertNews(after.Events[1], 10 + Week, "news.officeLeft", unitId);
            var moneyAfter = after.State.Money;
            var later = Run(engine, after.State, 2 * Week);
            Assert.Equal(moneyAfter, later.State.Money);
        }

        [Fact(DisplayName = "takes the people of a tenant out of the tower when the lease ends")]
        public void TakesPeopleOut()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: 10, evaluate: Always("poor"));
            var moved = Run(engine, tower, 11);
            People.AddPeopleForUnit(moved.State, unitId);
            Assert.True(People.CountPeopleOfUnit(moved.State.People, unitId) > 0);
            var after = Run(engine, moved.State, Week);
            Assert.Null(after.State.Units[unitId].Lease);
            Assert.Equal(0, People.CountPeopleOfUnit(after.State.People, unitId));
        }

        [Fact(DisplayName = "charges a shop at bajo $10,000 a week and reports its own news on leaving")]
        public void ShopAtLow()
        {
            var (tower, unitId, engine) = LeaseRun(type: "retail-shop", moveInAt: 10, evaluate: Always("poor"));
            tower.Units[unitId].Price = 10_000;
            var startMoney = tower.Money;
            var run = Run(engine, tower, 10 + Week);
            Assert.Equal(10_000, run.State.Money - startMoney);
            AssertNews(run.Events[run.Events.Count - 1], 10 + Week, "news.shopLeftEvaluation", unitId);
        }

        [Fact(DisplayName = "takes a new tenant the same day with a new anchor")]
        public void NewTenantSameDay()
        {
            var leaveAt = 10 + Week;
            var (tower, unitId) = TowerWithOneUnit("office");
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[]
            {
                MoveInSystem(unitId, 10),
                Leases.CreateLeaseSystem(Always("poor")),
                MoveInSystem(unitId, leaveAt + 360),
            }));
            var run = Run(engine, tower, leaveAt + 360);
            AssertLease(run.State.Units[unitId].Lease, leaveAt + 360, leaveAt + 360 + Week, 0, 10_000);
        }

        [Fact(DisplayName = "earns nothing without a tenant")]
        public void EarnsNothing()
        {
            var (tower, _, engine) = LeaseRun(moveInAt: -1);
            var startMoney = tower.Money;
            var run = Run(engine, tower, 2 * Week);
            Assert.Equal(startMoney, run.State.Money);
        }

        [Fact(DisplayName = "refuses a move-in on a unit that is not an office or shop, or already rented")]
        public void RefusesMoveIn()
        {
            var (tower, unitId) = TowerWithOneUnit("office");
            var context = new StepContext(tower);
            Assert.ThrowsAny<Exception>(() => Leases.MoveInTenant(context, "u999"));
            Leases.MoveInTenant(context, unitId);
            Assert.ThrowsAny<Exception>(() => Leases.MoveInTenant(context, unitId));
        }

        private const double MoveIn = 10;

        [Fact(DisplayName = "lets a shop with 69 visits leave at the payment step without paying")]
        public void ShopWith69Leaves()
        {
            var (tower, unitId, engine) = LeaseRun(type: "retail-shop", moveInAt: MoveIn, weeklyVisits: _ => 69);
            var before = Run(engine, tower, MoveIn + Week - 1).State;
            var moneyBefore = before.Money;
            var run = Run(engine, before, 1);
            Assert.Equal(moneyBefore, run.State.Money);
            Assert.Null(run.State.Units[unitId].Lease);
            Assert.Equal(2, run.Events.Count);
            AssertLeaseEnded(run.Events[0], MoveIn + Week, unitId);
            AssertNews(run.Events[1], MoveIn + Week, "news.shopLeftNoCustomers", unitId);
        }

        [Fact(DisplayName = "keeps a shop with 70 visits, which pays, and lets it leave a later week with 69")]
        public void ShopWith70Stays()
        {
            var (tower, unitId, engine) = LeaseRun(type: "retail-shop", moveInAt: MoveIn, weeklyVisits: Visits(70, 69));
            var startMoney = tower.Money;
            var firstWeek = Run(engine, tower, MoveIn + Week);
            Assert.Equal(2 * 15_000, firstWeek.State.Money - startMoney);
            Assert.Equal(0, firstWeek.State.Units[unitId].Lease?.WeekVisits);
            Assert.Equal(15_000, firstWeek.State.Units[unitId].Lease?.Rent);
            var moneyAfterFirst = firstWeek.State.Money;
            var secondWeek = Run(engine, firstWeek.State, Week);
            Assert.Equal(moneyAfterFirst, secondWeek.State.Money);
            Assert.Equal(new[] { "news.shopLeftNoCustomers" }, NewsOf(secondWeek.Events));
        }

        [Fact(DisplayName = "checks the visits before the weekly evaluation, which then does not run")]
        public void ChecksVisitsFirst()
        {
            var evaluations = 0;
            var (tower, unitId, engine) = LeaseRun(type: "retail-shop", moveInAt: MoveIn, weeklyVisits: Visits(70, 69), evaluate: (_, __) =>
            {
                evaluations += 1;
                return "good";
            });
            var run = Run(engine, tower, MoveIn + 2 * Week);
            Assert.Equal(1, evaluations);
            Assert.Null(run.State.Units[unitId].Lease);
            Assert.Equal(new[] { "news.shopLeftNoCustomers" }, NewsOf(run.Events));
        }

        [Fact(DisplayName = "never checks at the move-in step")]
        public void NeverChecksAtMoveIn()
        {
            var (tower, unitId, engine) = LeaseRun(type: "retail-shop", moveInAt: MoveIn, weeklyVisits: _ => 0);
            var startMoney = tower.Money;
            var run = Run(engine, tower, MoveIn);
            Assert.Equal(15_000, run.State.Money - startMoney);
            Assert.NotNull(run.State.Units[unitId].Lease);
        }

        [Fact(DisplayName = "never lets an office leave early, even with no visits")]
        public void OfficeNeverLeavesEarly()
        {
            var (tower, unitId, engine) = LeaseRun(moveInAt: MoveIn, weeklyVisits: _ => 0);
            var startMoney = tower.Money;
            var run = Run(engine, tower, MoveIn + 3 * Week);
            Assert.Equal(4 * 10_000, run.State.Money - startMoney);
            Assert.NotNull(run.State.Units[unitId].Lease);
        }

        [Fact(DisplayName = "counts visits only for a shop with a tenant")]
        public void CountsVisitsWithTenant()
        {
            var (tower, unitId) = TowerWithOneUnit("retail-shop");
            var shop = tower.Units[unitId];
            Leases.RecordShopVisit(tower, shop);
            Assert.Null(shop.Lease);
            Leases.MoveInTenant(new StepContext(tower), unitId);
            Leases.RecordShopVisit(tower, shop);
            Assert.Equal(1, tower.Units[unitId].Lease?.WeekVisits);
        }
    }
}
