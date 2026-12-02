using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of condos.test.ts. The C# step changes the state in place, so values read before a step are kept in locals.</summary>
    public class CondosTests
    {
        private static readonly double Check = 4 * Leases.StepsPerWeek;
        private const double SaleStep = 1_000;

        private static (TowerState Tower, string UnitId) CondoTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units.Add(new PlannedUnit { Type = "condo", X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        internal static SimulationSystem SaleAt(string unitId, params double[] steps) => context =>
        {
            if (steps.Contains(context.State.Step)) Condos.SellCondo(context, unitId);
        };

        private static (TowerState Tower, string UnitId, Engine Engine) CondoRun(double[]? sellAt = null, TenantEvaluator? evaluate = null)
        {
            var (tower, unitId) = CondoTower();
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[]
            {
                SaleAt(unitId, sellAt ?? new[] { SaleStep }),
                Condos.CreateCondoSystem(evaluate),
            }));
            return (tower, unitId, engine);
        }

        private static StepResult Run(Engine engine, TowerState state, double steps) =>
            engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps);

        [Theory(DisplayName = "credits the %s price once and records it")]
        [InlineData("high", 230_000)]
        [InlineData("normal", 175_000)]
        [InlineData("low", 115_000)]
        [InlineData("minimum", 45_000)]
        public void CreditsPrice(string priceLevel, double price)
        {
            _ = priceLevel;
            var (tower, unitId, engine) = CondoRun();
            tower.Units[unitId].Price = price;
            var startMoney = tower.Money;
            var run = Run(engine, tower, SaleStep + 100);
            Assert.Equal(price, run.State.Money - startMoney);
            Assert.Equal(price, run.State.Ledger.CurrentWeek["condoSales"].Income);
            var condo = run.State.Units[unitId];
            Assert.True(condo.Used);
            Assert.Equal(price, condo.Sale?.Price);
            Assert.Equal(SaleStep, condo.Sale?.AnchorStep);
            Assert.Equal(SaleStep + Check, condo.Sale?.NextEvaluationStep);
            var sold = Assert.Single(run.Events.OfType<CondoSoldEvent>());
            Assert.Equal(SaleStep, sold.Step);
            Assert.Equal(unitId, sold.UnitId);
        }

        [Fact(DisplayName = "gives a sold condo a new furniture seed from the step it was sold")]
        public void FurnitureSeed()
        {
            var (tower, unitId, engine) = CondoRun();
            var condo = tower.Units[unitId];
            var (x, level) = (condo.X, condo.Level);
            var state = Run(engine, tower, SaleStep + 1).State;
            Assert.Equal(Units.LookSeed(unitId, x, level, SaleStep), state.Units[unitId].Look);
        }

        [Fact(DisplayName = "refuses to sell a unit that is not a condo or already has owners")]
        public void RefusesSale()
        {
            var (tower, unitId) = CondoTower();
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units.Add(new PlannedUnit { Type = "office", X = 0, Level = 2 });
            var office = TowerBuilder.BuildTower(plan);
            var context = new StepContext(tower);
            Condos.SellCondo(context, unitId);
            Assert.Contains("already has owners", Assert.Throws<InvalidOperationException>(() => Condos.SellCondo(context, unitId)).Message);
            var officeContext = new StepContext(office.State);
            Assert.Contains("not a condo", Assert.Throws<InvalidOperationException>(() => Condos.SellCondo(officeContext, office.UnitIds[0])).Message);
        }

        [Fact(DisplayName = "falls exactly at S + k x 241,920 and keeps good or fair owners")]
        public void EvaluationSteps()
        {
            var evaluations = 0;
            var (tower, unitId, engine) = CondoRun(evaluate: (_, __) =>
            {
                evaluations += 1;
                return "fair";
            });
            var beforeFirst = Run(engine, tower, SaleStep + Check - 1).State;
            Assert.Equal(0, evaluations);
            var afterFirst = Run(engine, beforeFirst, 1).State;
            Assert.Equal(1, evaluations);
            Assert.Equal(SaleStep + 2 * Check, afterFirst.Units[unitId].Sale?.NextEvaluationStep);
            var moneyAfterFirst = afterFirst.Money;
            var afterSecond = Run(engine, afterFirst, Check).State;
            Assert.Equal(2, evaluations);
            Assert.Equal(moneyAfterFirst, afterSecond.Money);
        }

        [Fact(DisplayName = "keeps the owners while there is no evaluation yet")]
        public void KeepsOwnersWithoutEvaluation()
        {
            var (tower, unitId, engine) = CondoRun();
            var state = Run(engine, tower, SaleStep + Check + 10).State;
            Assert.NotNull(state.Units[unitId].Sale);
        }

        [Fact(DisplayName = "refunds the recorded price on a poor evaluation, even into the negative")]
        public void RefundsOnPoor()
        {
            var (tower, unitId, engine) = CondoRun(evaluate: (_, __) => "poor");
            var sold = Run(engine, tower, SaleStep + 1).State;
            sold.Money = 0;
            sold.Units[unitId].Price = Shared.Pricing.PriceOfLevel("condo", "minimum");
            var run = Run(engine, sold, Check);
            Assert.Equal(-175_000, run.State.Money);
            Assert.Equal(-175_000, run.State.Ledger.CurrentWeek["condoBuybacks"].Expense);
            Assert.Null(run.State.Units[unitId].Sale);
            Assert.Equal(new[] { "unitMoney", "condoVacated", "news", "news" }, run.Events.Select(e => e.Type));
            var money = Assert.IsType<UnitMoneyEvent>(run.Events[0]);
            Assert.Equal(unitId, money.UnitId);
            Assert.Equal("condoBuyback", money.Reason);
            Assert.True(money.Amount < 0);
            var buyback = Assert.IsType<NewsEvent>(run.Events[2]);
            Assert.Equal("news.condoBuyback", buyback.Key);
            Assert.Equal(unitId, buyback.UnitId);
            Assert.Equal("news.balanceNegative", Assert.IsType<NewsEvent>(run.Events[3]).Key);
        }

        [Fact(DisplayName = "anchors a new sale at its own step")]
        public void NewSaleAnchor()
        {
            var resale = SaleStep + Check + 50;
            var (tower, unitId, engine) = CondoRun(sellAt: new[] { SaleStep, resale }, evaluate: (_, __) => "poor");
            var state = Run(engine, tower, resale + 1).State;
            var sale = state.Units[unitId].Sale;
            Assert.NotNull(sale);
            Assert.Equal(175_000, sale!.Price);
            Assert.Equal(resale, sale.AnchorStep);
            Assert.Equal(resale + Check, sale.NextEvaluationStep);
        }
    }
}
