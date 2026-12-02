using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of condos.ts.</summary>
    public static class Condos
    {
        private static readonly double EvaluationIntervalSteps = Balance.CondoEvaluationWeeks * Leases.StepsPerWeek;

        private static bool IsCondo(Unit unit) => unit.Type == "condo";

        /// <summary>E-24: the buyer pays the price set now; the sale price is locked in.</summary>
        public static void SellCondo(StepContext context, string unitId)
        {
            if (!context.State.Units.TryGetValue(unitId, out var unit) || !IsCondo(unit))
            {
                throw new InvalidOperationException("Unit " + unitId + " is not a condo");
            }
            if (unit.Sale != null) throw new InvalidOperationException("Condo " + unitId + " already has owners");
            StepCopy.WritableUnit(context.State, unit);
            var step = context.State.Step;
            var price = unit.Price;
            UnitEvaluation.ClearUnitLedger(context.State, unitId);
            var paid = Money.CreditMoney(context.State, "condoSales", Milestones.WithMilestoneBonus(context.State, unit.Type, price));
            Money.PushUnitMoney(context, unitId, paid, "sale");
            unit.Sale = new CondoSale
            {
                Price = price,
                AnchorStep = step,
                NextEvaluationStep = step + EvaluationIntervalSteps,
            };
            unit.Used = true;
            Units.ReseedLook(unit, step);
            context.Events.Add(new CondoSoldEvent { Step = step, UnitId = unitId });
        }

        /// <summary>E-26: the owners leave and get the recorded price back, even into a negative balance.</summary>
        private static void BuyBackCondo(StepContext context, Unit unit, CondoSale sale)
        {
            var step = context.State.Step;
            Money.ChargeMoney(context.State, "condoBuybacks", sale.Price);
            Money.PushUnitMoney(context, unit.Id, -sale.Price, "condoBuyback");
            unit.Sale = null;
            unit.Evaluation = null;
            context.Events.Add(new CondoVacatedEvent { Step = step, UnitId = unit.Id });
            context.Events.AddRange(News.EmitNews(context.State, "news.condoBuyback", new NewsTarget { UnitId = unit.Id }));
        }

        private static void EvaluateOwners(StepContext context, Unit unit, TenantEvaluator evaluate)
        {
            var sale = unit.Sale!;
            UnitEvaluation.StoreGrade(context.State, unit);
            if (evaluate(context.State, unit) == "poor") BuyBackCondo(context, unit, sale);
            else sale.NextEvaluationStep += EvaluationIntervalSteps;
        }

        private static List<Unit> CondosDueAt(StepContext context)
        {
            var due = new List<Unit>();
            foreach (var unit in context.State.Units.Values)
            {
                if (IsCondo(unit) && unit.Sale?.NextEvaluationStep == context.State.Step) due.Add(unit);
            }
            JsArray.StableSort(due, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return due;
        }

        /// <summary>Evaluates condo owners every 4 weeks after the sale, in order of unit id.</summary>
        public static SimulationSystem CreateCondoSystem(TenantEvaluator? evaluate = null)
        {
            var evaluator = evaluate ?? ((_, __) => null);
            return context =>
            {
                foreach (var unit in CondosDueAt(context))
                {
                    StepCopy.WritableUnit(context.State, unit);
                    EvaluateOwners(context, unit, evaluator);
                }
            };
        }
    }
}
