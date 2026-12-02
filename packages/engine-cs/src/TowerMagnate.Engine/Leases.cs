using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Decides at the end of each week whether the tenant stays: "good", "fair" or "poor". Null means no evaluation yet: renew.</summary>
    public delegate string? TenantEvaluator(TowerState state, Unit unit);

    /// <summary>Port of leases.ts.</summary>
    public static class Leases
    {
        public static readonly double StepsPerWeek = Clock.StepsPerDay * Calendar.DaysPerWeek;

        private static readonly JsRecord<string> NewsOnLeaving = Records.Of<string>(
            ("office", "news.officeLeft"),
            ("retail-shop", "news.shopLeftEvaluation"));

        private const string NewsOnLeavingEarly = "news.shopLeftNoCustomers";

        public static bool IsLeasable(Unit unit) => Balance.WeeklyRent.ContainsKey(unit.Type);

        /// <summary>New contracts only start from 07:00 up to 09:00.</summary>
        public static bool IsInLeaseWindow(double step)
        {
            var hour = Calendar.DateOfStep(step).Hour;
            return hour >= Balance.LeaseWindowHours.From && hour < Balance.LeaseWindowHours.Until;
        }

        /// <summary>
        /// The step weekly rent is counted from: 07:00 of the day the term starts, so rent is always
        /// charged at 07:00 on the start weekday. A start before 07:00 (old saves only) counts from itself.
        /// </summary>
        private static double RentAnchorStep(double step)
        {
            var dayStart = step - (step % Clock.StepsPerDay);
            return JsMath.Min(step, dayStart + Balance.LeaseRentHour * Calendar.StepsPerHour);
        }

        /// <summary>E-10 and the renewal half of E-12: a new one-week term anchored now, its rent paid at once.</summary>
        private static void StartTerm(StepContext context, Unit unit, bool signed)
        {
            var step = context.State.Step;
            var anchorStep = RentAnchorStep(step);
            unit.Lease = new Lease
            {
                AnchorStep = anchorStep,
                NextDueStep = anchorStep + StepsPerWeek,
                WeekVisits = 0,
                Rent = unit.Price,
            };
            unit.Used = true;
            if (signed) Units.ReseedLook(unit, step);
            var rent = Money.CreditMoney(context.State, "rent", Milestones.WithMilestoneBonus(context.State, unit.Type, unit.Price));
            Money.PushUnitMoney(context, unit.Id, rent, "rent");
            VenueStaff.AddCrew(context.State, unit.Id);
            context.Events.Add(signed
                ? (EngineEvent)new LeaseSignedEvent { Step = step, UnitId = unit.Id }
                : new LeaseRenewedEvent { Step = step, UnitId = unit.Id });
        }

        private static void EndLease(StepContext context, Unit unit, string? newsKey)
        {
            var step = context.State.Step;
            unit.Lease = null;
            unit.Evaluation = null;
            // The tenant's people leave with them, so the empty unit has no workers walking in and out.
            People.RemovePeopleOfUnit(context.State, unit.Id);
            context.Events.Add(new LeaseEndedEvent { Step = step, UnitId = unit.Id });
            if (newsKey != null) context.Events.AddRange(News.EmitNews(context.State, newsKey, new NewsTarget { UnitId = unit.Id }));
        }

        /// <summary>
        /// Counts a customer visit that starts now inside a shop, for the early-leave check (economy 4.3).
        /// A shop without a tenant and any other unit count nothing.
        /// </summary>
        public static void RecordShopVisit(TowerState state, Unit unit)
        {
            if (unit.Type != "retail-shop" || unit.Lease == null) return;
            StepCopy.WritableUnit(state, unit);
            unit.Lease.WeekVisits += 1;
        }

        /// <summary>E-15: at every due step after move-in, a shop with too few customers that week leaves.</summary>
        private static bool HasTooFewCustomers(Unit unit, Lease lease) =>
            unit.Type == "retail-shop" && lease.WeekVisits < Balance.ShopEarlyLeaveMinVisits;

        /// <summary>Starts a lease at the current step. Called by tenant demand when a tenant moves in.</summary>
        public static void MoveInTenant(StepContext context, string unitId)
        {
            if (!context.State.Units.TryGetValue(unitId, out var unit) || !IsLeasable(unit))
            {
                throw new InvalidOperationException("Unit " + unitId + " is not an office or shop");
            }
            if (unit.Lease != null) throw new InvalidOperationException("Unit " + unitId + " already has a tenant");
            UnitEvaluation.ClearUnitLedger(context.State, unitId);
            StepCopy.WritableUnit(context.State, unit);
            StartTerm(context, unit, signed: true);
        }

        private static void SettleDueLease(StepContext context, Unit unit, TenantEvaluator evaluate)
        {
            var lease = unit.Lease!;
            if (HasTooFewCustomers(unit, lease))
            {
                EndLease(context, unit, NewsOnLeavingEarly);
                return;
            }
            UnitEvaluation.StoreGrade(context.State, unit);
            if (evaluate(context.State, unit) == "poor")
            {
                EndLease(context, unit, NewsOnLeaving[unit.Type]);
            }
            else if (!unit.Listed)
            {
                // The player took the unit off the market: the week runs out and the tenant leaves.
                EndLease(context, unit, null);
            }
            else
            {
                StartTerm(context, unit, signed: false);
            }
        }

        private static List<Unit> LeasesDueAt(TowerState state, double step)
        {
            var due = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (unit.Lease?.NextDueStep == step && IsLeasable(unit)) due.Add(unit);
            }
            JsArray.StableSort(due, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return due;
        }

        /// <summary>Runs the weekly renewal or leave decision and collects the rent, in order of unit id.</summary>
        public static SimulationSystem CreateLeaseSystem(TenantEvaluator? evaluate = null)
        {
            var evaluator = evaluate ?? ((_, __) => null);
            return context =>
            {
                foreach (var unit in LeasesDueAt(context.State, context.State.Step))
                {
                    StepCopy.WritableUnit(context.State, unit);
                    SettleDueLease(context, unit, evaluator);
                }
            };
        }
    }
}
