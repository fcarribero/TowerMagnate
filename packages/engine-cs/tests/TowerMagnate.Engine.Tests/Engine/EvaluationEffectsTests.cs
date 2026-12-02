using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of evaluation-effects.test.ts.</summary>
    public class EvaluationEffectsTests
    {
        private static readonly double WeekEnd = Leases.StepsPerWeek;
        private static readonly double CondoCheck = Balance.CondoEvaluationWeeks * Leases.StepsPerWeek;
        private const double OfficeX = 40;
        private const double OfficeLastColumn = OfficeX + 8;
        private const int Trips = 20;

        private static (TowerState State, List<Unit> Units) TowerWith(params (string Type, double X)[] placements)
        {
            var plan = TowerBuilder.PlainTowerPlan(5, 0, 299);
            foreach (var (type, x) in placements) plan.Units.Add(new PlannedUnit { Type = type, X = x, Level = 3 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds.Select(id => built.State.Units[id]).ToList());
        }

        /// <summary>Files trips of the same stress that ended in the week before `decisionStep`.</summary>
        private static void FileTrips(TowerState state, Unit unit, double decisionStep, double stress)
        {
            for (var trip = Trips; trip > 0; trip--) UnitEvaluation.FileUnitTrip(state, unit, decisionStep - trip * 100, stress);
        }

        /// <summary>A tenant whose week ends at the next step, with trips of `stress` in its window.</summary>
        private static (TowerState State, Unit Unit) LeaseEndingNext(string type, double stress, params (string Type, double X)[] others)
        {
            var (state, units) = TowerWith(new[] { (type, OfficeX) }.Concat(others).ToArray());
            var unit = units[0];
            unit.Lease = new Lease { AnchorStep = 0, NextDueStep = WeekEnd, WeekVisits = Balance.ShopEarlyLeaveMinVisits, Rent = 10_000 };
            FileTrips(state, unit, WeekEnd, stress);
            state.Step = WeekEnd - 1;
            return (state, unit);
        }

        private static readonly Engine DecisionEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Leases.CreateLeaseSystem(UnitEvaluation.StoredGrade), Condos.CreateCondoSystem(UnitEvaluation.StoredGrade) }));

        private static StepResult StepOnce(TowerState state) => DecisionEngine.Step(state, Array.Empty<QueuedCommand>(), 1);

        private static List<string> NewsKeys(StepResult result) => result.Events.OfType<NewsEvent>().Select(news => news.Key).ToList();

        // The C# step changes its input in place, so each test keeps the money from before the step.

        [Fact(DisplayName = "renews for another week with a fast food next door, since office workers do not mind noise")]
        public void OfficeRenewsNextToFastFood()
        {
            var (state, unit) = LeaseEndingNext("office", 130, ("fast-food", OfficeLastColumn + 1));
            var moneyBefore = state.Money;
            var result = StepOnce(state);
            var office = result.State.Units[unit.Id];
            Assert.Equal("fair", office.Evaluation);
            Assert.NotNull(office.Lease);
            Assert.Equal(
                (WeekEnd, WeekEnd + Leases.StepsPerWeek, 0d, 10_000d),
                (office.Lease!.AnchorStep, office.Lease.NextDueStep, office.Lease.WeekVisits, office.Lease.Rent));
            Assert.Equal(Balance.WeeklyRent["office"].Normal, result.State.Money - moneyBefore);
            Assert.Empty(NewsKeys(result));
        }

        [Fact(DisplayName = "is poor at 3 stars and fair at 4 with the rent between 25% and 43% over the fair price")]
        public void OfficeGradeByStars()
        {
            // 300 steps is a score of 8.1: the fair price is 71.5% of the rent at 3 stars, 75.5% at 4.
            var outcomes = new[] { 3d, 4d }.Select(stars =>
            {
                var (state, unit) = LeaseEndingNext("office", 300);
                state.Stars = stars;
                return StepOnce(state).State.Units[unit.Id];
            }).ToList();
            Assert.Equal(new[] { false, true }, outcomes.Select(office => office.Lease != null).ToArray());
            Assert.Equal("fair", outcomes[1].Evaluation);
        }

        [Fact(DisplayName = "renews an office moved to minimo before its weekly end and charges the minimo week")]
        public void OfficeMovedToMinimo()
        {
            var (state, unit) = LeaseEndingNext("office", 300);
            unit.Price = Balance.WeeklyRent["office"].Minimum;
            var moneyBefore = state.Money;
            var result = StepOnce(state);
            Assert.Equal(WeekEnd, result.State.Units[unit.Id].Lease?.AnchorStep);
            Assert.Equal("good", result.State.Units[unit.Id].Evaluation);
            Assert.Equal(Balance.WeeklyRent["office"].Minimum, result.State.Money - moneyBefore);
        }

        [Fact(DisplayName = "lets the same office go at normal price")]
        public void OfficeLeavesAtNormalPrice()
        {
            var (state, unit) = LeaseEndingNext("office", 300);
            Assert.Null(StepOnce(state).State.Units[unit.Id].Lease);
        }

        [Fact(DisplayName = "lets a poor shop go with its own notice and renews a fair one")]
        public void ShopWeeklyEnd()
        {
            var poor = LeaseEndingNext("retail-shop", 200);
            var poorResult = StepOnce(poor.State);
            Assert.Null(poorResult.State.Units[poor.Unit.Id].Lease);
            Assert.Equal(new[] { "news.shopLeftEvaluation" }, NewsKeys(poorResult));

            var fair = LeaseEndingNext("retail-shop", 100);
            var moneyBefore = fair.State.Money;
            var fairResult = StepOnce(fair.State);
            Assert.Equal(WeekEnd, fairResult.State.Units[fair.Unit.Id].Lease?.AnchorStep);
            Assert.Equal(Balance.WeeklyRent["retail-shop"].Normal, fairResult.State.Money - moneyBefore);
        }

        private const double SalePrice = 175_000;

        private static (TowerState State, Unit Condo) CondoDueNext(double stress)
        {
            var (state, units) = TowerWith(("condo", OfficeX));
            var condo = units[0];
            condo.Sale = new CondoSale { Price = SalePrice, AnchorStep = 0, NextEvaluationStep = CondoCheck };
            FileTrips(state, condo, CondoCheck, stress);
            state.Step = CondoCheck - 1;
            return (state, condo);
        }

        [Fact(DisplayName = "buys back a poor condo, refunds the sale price and puts it up for sale")]
        public void CondoBuyback()
        {
            var (state, condo) = CondoDueNext(200);
            var moneyBefore = state.Money;
            var result = StepOnce(state);
            var after = result.State.Units[condo.Id];
            Assert.Null(after.Sale);
            Assert.Null(after.Evaluation);
            Assert.Equal(SalePrice, moneyBefore - result.State.Money);
            Assert.Equal(new[] { "news.condoBuyback" }, NewsKeys(result));
        }

        [Fact(DisplayName = "keeps fair owners until the next evaluation 4 weeks later")]
        public void CondoKeepsFairOwners()
        {
            var (state, condo) = CondoDueNext(100);
            var moneyBefore = state.Money;
            var result = StepOnce(state);
            var after = result.State.Units[condo.Id];
            Assert.Equal("fair", after.Evaluation);
            Assert.Equal(2 * CondoCheck, after.Sale?.NextEvaluationStep);
            Assert.Equal(moneyBefore, result.State.Money);
        }

        [Fact(DisplayName = "ends a poor office lease in the full simulation")]
        public void FullSimulationEndsPoorLease()
        {
            var (state, unit) = LeaseEndingNext("office", 300);
            var result = Step.Run(state, Array.Empty<QueuedCommand>(), 1);
            Assert.Null(result.State.Units[unit.Id].Lease);
            Assert.Contains("news.officeLeft", NewsKeys(result));
        }

        private const int Rolls = 1_000;

        private static readonly (string? Evaluation, double Percent)[] Expected =
        {
            ("good", 90),
            ("fair", 70),
            ("poor", 40),
            (null, 80),
        };

        private static Unit RoomGraded(string? evaluation)
        {
            var room = TowerWith(("single-room", OfficeX)).Units[0];
            room.Evaluation = evaluation;
            return room;
        }

        [Fact(DisplayName = "reads the chance from the stored grade")]
        public void BookingChanceFromGrade()
        {
            foreach (var (evaluation, percent) in Expected) Assert.Equal(percent, Hotel.BookingChance(RoomGraded(evaluation)));
        }

        [Theory(DisplayName = "books within 3 points of each chance over 1,000 rolls with seed %i")]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void BooksWithinThreePoints(int seed)
        {
            foreach (var (evaluation, percent) in Expected)
            {
                var room = RoomGraded(evaluation);
                var rng = Rng.CreateRng(seed);
                var booked = 0;
                for (var roll = 0; roll < Rolls; roll++)
                {
                    if (Hotel.RollBooking(rng, room)) booked++;
                }
                Assert.True(Math.Abs(booked * 100.0 / Rolls - percent) <= 3);
            }
        }
    }
}
