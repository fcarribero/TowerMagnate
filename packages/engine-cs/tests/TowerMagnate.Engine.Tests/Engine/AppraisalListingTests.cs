using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    public class AppraisalListingTests
    {
        private static (TowerState State, string Id) TowerWith(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 99);
            plan.Units.Add(new PlannedUnit { Type = type, X = 60, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        [Fact(DisplayName = "appraisal rises with the stars and the amenities, within the range")]
        public void RisesWithStars()
        {
            var (state, _) = TowerWith("office");
            state.Stars = 4;
            Assert.Equal(11_200, Appraisal.ComputeAppraisal(state, "office"));
            state.Stars = 6;
            var great = Appraisal.ComputeAppraisal(state, "office");
            Assert.True(great <= 10_000 * (Balance.AppraisalRangePercent.Max / 100));
            state.Stars = 1;
            Assert.True(Appraisal.ComputeAppraisal(state, "office") >= 10_000 * (Balance.AppraisalRangePercent.Min / 100));
        }

        [Fact(DisplayName = "appraisal counts amenity units but caps their effect")]
        public void CountsAmenities()
        {
            var (state, _) = TowerWith("office");
            var baseValue = Appraisal.ComputeAppraisal(state, "office");
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 370);
            for (var index = 0; index < 30; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "retail-shop", X = index * 12, Level = 2 });
            }
            var shops = TowerBuilder.BuildTower(plan).State;
            Assert.Equal(30, Appraisal.AppraisalFactorsOf(shops).Amenities);
            Assert.Equal(baseValue + 1_200, Appraisal.ComputeAppraisal(shops, "office"));
        }

        [Fact(DisplayName = "appraisal is stored every day at 00:00 and leaves the price alone")]
        public void StoredDaily()
        {
            var (state, id) = TowerWith("office");
            var unit = state.Units[id];
            state.Stars = 6;
            Appraisal.StoreDailyAppraisals(state);
            Assert.Equal(12_000, unit.Appraisal);
            Assert.Equal(10_000, unit.Price);
            Assert.Equal("low", Shared.Pricing.PriceBand(unit.Price, unit.Appraisal));
            Assert.Equal("normal", Shared.Pricing.PriceBand(12_000, 12_000));
            Assert.Equal("high", Shared.Pricing.PriceBand(12_700, 12_000));
        }

        [Fact(DisplayName = "lease window is open from 07:00 up to 09:00")]
        public void LeaseWindowOpen()
        {
            Assert.False(Leases.IsInLeaseWindow(7 * Calendar.StepsPerHour - 1));
            Assert.True(Leases.IsInLeaseWindow(7 * Calendar.StepsPerHour));
            Assert.True(Leases.IsInLeaseWindow(9 * Calendar.StepsPerHour - 1));
            Assert.False(Leases.IsInLeaseWindow(9 * Calendar.StepsPerHour));
        }

        [Fact(DisplayName = "lease window counts rent from 07:00 whatever the hour the contract started")]
        public void LeaseWindowRentFromSeven()
        {
            var (state, id) = TowerWith("office");
            var startMoney = state.Money;
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == 8 * Calendar.StepsPerHour + 40) Leases.MoveInTenant(context, id);
                    },
                    Leases.CreateLeaseSystem(),
                }));
            var moved = engine.Step(state, Array.Empty<QueuedCommand>(), (int)(8 * Calendar.StepsPerHour + 41)).State;
            var lease = moved.Units[id].Lease!;
            Assert.Equal(7 * Calendar.StepsPerHour, lease.AnchorStep);
            Assert.Equal(7 * Calendar.StepsPerHour + Leases.StepsPerWeek, lease.NextDueStep);
            Assert.Equal(10_000, moved.Money - startMoney);
        }

        private static readonly ProspectDemand Demand = Prospects.CreateProspectDemand();

        private static readonly Engine ProspectEngine = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            new[] { Scheduler.CreateScheduler(Demand.RollHooks), Trek.CreateTrekSystem(), Demand.System }));

        private static (TowerState State, string Id) TowerWithStairs(string type)
        {
            var built = TowerWith(type);
            RoutingTowers.AddFlight(built.State, "stairs", 20, 1);
            return built;
        }

        private static QueuedCommand SetListed(string unitId, bool listed) => Command(unitId, new SetListedCommand { UnitId = unitId, Listed = listed });

        [Fact(DisplayName = "listing keeps unlisted units off the market until the player lists them")]
        public void ListingKeepsUnlistedOff()
        {
            var noCommands = Array.Empty<QueuedCommand>();
            foreach (var type in new[] { "office", "condo" })
            {
                var (state, id) = TowerWithStairs(type);
                state.Units[id].Listed = false;
                var after = ProspectEngine.Step(state, noCommands, (int)(2 * Clock.StepsPerDay)).State;
                Assert.True(after.Units[id].Lease == null && after.Units[id].Sale == null);
                var listed = Step.Run(after, new[] { SetListed(id, true) }, 0);
                Assert.True(listed.Results[0].Ok);
                Assert.True(listed.State.Units[id].Listed);
                after = ProspectEngine.Step(listed.State, noCommands, (int)(6 * Clock.StepsPerDay)).State;
                Assert.True(after.Units[id].Lease != null || after.Units[id].Sale != null);
            }
        }

        [Fact(DisplayName = "listing refuses a sold condo and a unit that is not for rent or sale")]
        public void ListingRefuses()
        {
            var (state, id) = TowerWith("condo");
            state.Units[id].Sale = new CondoSale { Price = 1, AnchorStep = 0, NextEvaluationStep = Leases.StepsPerWeek };
            var sold = Step.Run(state, new[] { SetListed(id, false) }, 0);
            Assert.False(sold.Results[0].Ok);
            Assert.Equal("PRICE_LOCKED", sold.Results[0].Error);
            var food = TowerWith("fast-food");
            var other = Step.Run(food.State, new[] { SetListed(food.Id, true) }, 0);
            Assert.False(other.Results[0].Ok);
            Assert.Equal("NOT_PRICED", other.Results[0].Error);
        }

        [Fact(DisplayName = "listing lists a construction site so the finished unit starts listed")]
        public void ListingConstructionSite()
        {
            var (state, _) = TowerWith("office");
            state.Sites.Set("u50", new ConstructionSite { Id = "u50", Type = "office", X = 0, Level = 2, Paid = 0, PlacedAtStep = 0, Points = 0 });
            var result = Step.Run(state, new[] { SetListed("u50", true) }, 0);
            Assert.True(result.State.Sites["u50"].Listed == true);
        }

        [Fact(DisplayName = "listing ends the lease of an unlisted office at the end of the week, with no news")]
        public void ListingEndsUnlistedLease()
        {
            var (state, id) = TowerWith("office");
            var engine = Step.CreateEngine(new EngineRules(
                Commands.TowerCommandHandlers,
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == 10) Leases.MoveInTenant(context, id);
                    },
                    Leases.CreateLeaseSystem((_, _) => "good"),
                }));
            var moved = engine.Step(state, Array.Empty<QueuedCommand>(), 11).State;
            // TS steps `moved` twice; the C# step changes its input in place, so the first run takes a copy.
            var unlisted = engine.Step(moved.Clone(), new[] { SetListed(id, false) }, 0).State;
            var run = engine.Step(unlisted, Array.Empty<QueuedCommand>(), (int)(Leases.StepsPerWeek - 1));
            Assert.Null(run.State.Units[id].Lease);
            var types = run.Events.Select(engineEvent => engineEvent.Type).ToList();
            Assert.Contains("leaseEnded", types);
            Assert.DoesNotContain("news", types);
            var relisted = engine.Step(moved, new[] { SetListed(id, true) }, (int)(Leases.StepsPerWeek - 1));
            Assert.NotNull(relisted.State.Units[id].Lease);
        }

        private static QueuedCommand Command(string id, Command command) => new QueuedCommand { Id = "c", Command = command };

        [Fact(DisplayName = "fast food sets whole hours with close after open and refuses the rest")]
        public void FastFoodHours()
        {
            var (state, id) = TowerWith("fast-food");
            // The TS step leaves its input alone; the C# step changes it in place, so each send steps a copy.
            StepResult Send(double open, double close) =>
                Step.Run(state.Clone(), new[] { Command(id, new SetVenueHoursCommand { UnitId = id, Open = open, Close = close }) }, 0);
            var ok = Send(9, 18);
            Assert.True(ok.Results[0].Ok);
            Assert.Equal(9, ok.State.Units[id].Hours!.Open);
            Assert.Equal(18, ok.State.Units[id].Hours!.Close);
            Assert.Equal(8, state.Units[id].Hours!.Open);
            Assert.Equal(20, state.Units[id].Hours!.Close);
            foreach (var (open, close) in new (double, double)[] { (10, 10), (12, 9), (-1, 5), (0, 25), (8.5, 20) })
            {
                var result = Send(open, close).Results[0];
                Assert.False(result.Ok);
                Assert.Equal("INVALID_COMMAND", result.Error);
            }
            var office = TowerWith("office");
            var wrong = Step.Run(office.State, new[] { Command(office.Id, new SetVenueHoursCommand { UnitId = office.Id, Open = 9, Close = 18 }) }, 0);
            Assert.False(wrong.Results[0].Ok);
        }

        [Fact(DisplayName = "fast food switches off from the next 00:00 and removes the crew")]
        public void FastFoodSwitch()
        {
            var (state, id) = TowerWith("fast-food");
            var noCommands = Array.Empty<QueuedCommand>();
            var first = Step.Run(state, noCommands, (int)Clock.StepsPerDay).State;
            Assert.True(People.CountPeopleOfUnit(first.People, id) > 0);
            var off = Step.Run(first, new[] { Command(id, new SetVenueEnabledCommand { UnitId = id, Enabled = false }) }, 0);
            Assert.False(off.State.Units[id].Enabled);
            Assert.True(off.State.Units[id].ActiveToday);
            var next = Step.Run(off.State, noCommands, (int)Clock.StepsPerDay).State;
            Assert.False(next.Units[id].ActiveToday);
            Assert.Equal(0, People.CountPeopleOfUnit(next.People, id));
            Assert.Empty(next.Units[id].Venue!.Customers);
            var back = Step.Run(next, new[] { Command(id, new SetVenueEnabledCommand { UnitId = id, Enabled = true }) }, 0);
            Assert.False(back.State.Units[id].ActiveToday);
            var again = Step.Run(back.State, noCommands, (int)Clock.StepsPerDay).State;
            Assert.True(again.Units[id].ActiveToday);
            Assert.True(People.CountPeopleOfUnit(again.People, id) > 0);
        }

        [Fact(DisplayName = "fast food lists the crew and nobody inside before it opens")]
        public void FastFoodCrew()
        {
            var (state, id) = TowerWith("fast-food");
            var day = Step.Run(state, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay).State;
            var people = VenuePeople.VenuePeopleOf(day, day.Units[id]);
            Assert.Equal(4, people.Workers.Count);
            Assert.Empty(people.Customers);
        }
    }
}
