using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/set-price.test.ts.</summary>
    public class SetPriceTests
    {
        private static (TowerState Tower, string UnitId) TowerWith(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units = new List<PlannedUnit> { new PlannedUnit { Type = type, X = 0, Level = 2 } };
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        private static QueuedCommand SetPrice(string unitId, double price) =>
            new QueuedCommand { Id = "c1", Command = new SetPriceCommand { UnitId = unitId, Price = price } };

        /// <summary>Steps a copy, so the tower passed in stays as it was, as in TS.</summary>
        private static StepResult StepOf(TowerState tower, params QueuedCommand[] commands) =>
            Step.Run(tower.Clone(), commands, 0);

        [Theory(DisplayName = "changes the price of a %s at no cost")]
        [InlineData("office")]
        [InlineData("retail-shop")]
        [InlineData("single-room")]
        [InlineData("condo")]
        public void ChangesPriceForFree(string type)
        {
            var (tower, unitId) = TowerWith(type);
            var (min, _) = Shared.Pricing.PriceBounds(type);
            var run = StepOf(tower, SetPrice(unitId, min + 1));
            var only = Assert.Single(run.Results);
            Assert.Equal(("c1", true, 0d, 0d, 0d), (only.Id, only.Ok, only.Step, only.Cost ?? -1, only.Refund ?? -1));
            Assert.Equal(min + 1, run.State.Units[unitId].Price);
            Assert.Equal(tower.Money, run.State.Money);
        }

        [Fact(DisplayName = "accepts the bounds and refuses a whole price just outside them")]
        public void AcceptsBounds()
        {
            var (tower, unitId) = TowerWith("office");
            var (min, max) = Shared.Pricing.PriceBounds("office");
            Assert.Equal(4_000, min);
            Assert.Equal(25_000, max);
            Assert.True(StepOf(tower, SetPrice(unitId, min)).Results[0].Ok);
            Assert.True(StepOf(tower, SetPrice(unitId, max)).Results[0].Ok);
            var below = StepOf(tower, SetPrice(unitId, min - 1)).Results[0];
            Assert.False(below.Ok);
            Assert.Equal("INVALID_COMMAND", below.Error);
            var above = StepOf(tower, SetPrice(unitId, max + 1)).Results[0];
            Assert.False(above.Ok);
            Assert.Equal("INVALID_COMMAND", above.Error);
        }

        [Fact(DisplayName = "refuses a price with a fraction")]
        public void RefusesFraction()
        {
            var (tower, unitId) = TowerWith("office");
            var result = StepOf(tower, SetPrice(unitId, 10_000.5)).Results[0];
            Assert.False(result.Ok);
            Assert.Equal("INVALID_COMMAND", result.Error);
        }

        [Fact(DisplayName = "works with a negative balance and charges nothing")]
        public void WorksInDebt()
        {
            var (tower, unitId) = TowerWith("office");
            tower.Money = -1;
            var run = StepOf(tower, SetPrice(unitId, 5_000));
            Assert.True(run.Results[0].Ok);
            Assert.Equal(0, run.Results[0].Cost);
            Assert.Equal(-1, run.State.Money);
            Assert.Equal(5_000, run.State.Units[unitId].Price);
        }

        [Fact(DisplayName = "refuses a sold condo with PRICE_LOCKED")]
        public void RefusesSoldCondo()
        {
            var (tower, unitId) = TowerWith("condo");
            tower.Units[unitId].Sale = new CondoSale { Price = 150_000, AnchorStep = 0, NextEvaluationStep = 7 * Clock.StepsPerDay };
            var run = StepOf(tower, SetPrice(unitId, 200_000));
            Assert.False(run.Results[0].Ok);
            Assert.Equal("PRICE_LOCKED", run.Results[0].Error);
            Assert.Equal(175_000, run.State.Units[unitId].Price);
        }

        [Fact(DisplayName = "refuses a unit without a price with NOT_PRICED")]
        public void RefusesUnpricedUnit()
        {
            var (tower, unitId) = TowerWith("fast-food");
            var result = StepOf(tower, SetPrice(unitId, 5_000)).Results[0];
            Assert.False(result.Ok);
            Assert.Equal("NOT_PRICED", result.Error);
        }

        [Fact(DisplayName = "refuses an unknown id with UNKNOWN_ENTITY")]
        public void RefusesUnknownId()
        {
            var (tower, _) = TowerWith("office");
            var result = StepOf(tower, SetPrice("u999", 5_000)).Results[0];
            Assert.False(result.Ok);
            Assert.Equal("UNKNOWN_ENTITY", result.Error);
        }

        [Fact(DisplayName = "does not evaluate the unit")]
        public void DoesNotEvaluate()
        {
            var (tower, unitId) = TowerWith("office");
            Assert.Empty(StepOf(tower, SetPrice(unitId, 15_000)).Events);
        }

        [Fact(DisplayName = "charges the new price at the next weekly renewal")]
        public void ChargesNewPriceAtRenewal()
        {
            var (tower, unitId) = TowerWith("office");
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler> { ["setPrice"] = Commands.TowerCommandHandlers["setPrice"] },
                new SimulationSystem[]
                {
                    context =>
                    {
                        if (context.State.Step == 100) Leases.MoveInTenant(context, unitId);
                    },
                    Leases.CreateLeaseSystem(),
                }));
            var moved = engine.Step(tower, Array.Empty<QueuedCommand>(), 101).State;
            var raised = engine.Step(moved, new[] { SetPrice(unitId, 15_000) }, 1).State;
            var due = raised.Units[unitId].Lease?.NextDueStep ?? 0;
            var beforePayment = engine.Step(raised, Array.Empty<QueuedCommand>(), (int)(due - raised.Step - 1)).State;
            // The C# step changes its input in place, so the values before the payment are kept first.
            var rentBefore = beforePayment.Units[unitId].Lease?.Rent;
            var moneyBefore = beforePayment.Money;
            var afterPayment = engine.Step(beforePayment, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal(10_000, rentBefore);
            Assert.Equal(15_000, afterPayment.Money - moneyBefore);
            Assert.Equal(15_000, afterPayment.Units[unitId].Lease?.Rent);
        }

        // on a construction site

        private static (TowerState Tower, string SiteId) WithSite(string type)
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(3, 0, 40)).State;
            const string siteId = "u900";
            state.Sites.Set(siteId, new ConstructionSite { Id = siteId, Type = type, X = 0, Level = 2, Paid = 0, PlacedAtStep = 0, Points = 0 });
            return (state, siteId);
        }

        [Theory(DisplayName = "stores the price of a %s site")]
        [InlineData("office")]
        [InlineData("condo")]
        [InlineData("single-room")]
        public void StoresSitePrice(string type)
        {
            var (tower, siteId) = WithSite(type);
            var (min, max) = Shared.Pricing.PriceBounds(type);
            var run = StepOf(tower, SetPrice(siteId, min + 1));
            Assert.True(run.Results[0].Ok);
            Assert.Equal(0, run.Results[0].Cost);
            Assert.Equal(min + 1, run.State.Sites[siteId].Price);
            Assert.True(StepOf(tower, SetPrice(siteId, max)).Results[0].Ok);
            var above = StepOf(tower, SetPrice(siteId, max + 1)).Results[0];
            Assert.False(above.Ok);
            Assert.Equal("INVALID_COMMAND", above.Error);
            var below = StepOf(tower, SetPrice(siteId, min - 1)).Results[0];
            Assert.False(below.Ok);
            Assert.Equal("INVALID_COMMAND", below.Error);
        }

        [Fact(DisplayName = "refuses a site of a type with no price")]
        public void RefusesUnpricedSite()
        {
            var (tower, siteId) = WithSite("security");
            var result = StepOf(tower, SetPrice(siteId, 100)).Results[0];
            Assert.False(result.Ok);
            Assert.Equal("NOT_PRICED", result.Error);
        }

        [Fact(DisplayName = "gives the finished unit the chosen price, and the appraisal when none was chosen")]
        public void FinishedUnitPrice()
        {
            var chosen = WithSite("office");
            chosen.Tower.Sites[chosen.SiteId].Price = 9_999;
            Construction.CompleteSite(chosen.Tower, chosen.SiteId);
            Assert.Equal(9_999, chosen.Tower.Units[chosen.SiteId].Price);

            var plain = WithSite("office");
            Construction.CompleteSite(plain.Tower, plain.SiteId);
            var built = plain.Tower.Units[plain.SiteId];
            Assert.Equal(built.Appraisal, built.Price);
        }
    }
}
