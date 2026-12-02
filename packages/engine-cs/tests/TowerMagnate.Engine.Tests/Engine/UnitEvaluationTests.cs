using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class UnitEvaluationTests
    {
        private const double EvaluationStep = 10 * Clock.StepsPerDay;
        private const double Week = 7 * Clock.StepsPerDay;

        private static (TowerState State, List<Unit> Units) TowerWith(params PlannedUnit[] placements)
        {
            var plan = TowerBuilder.PlainTowerPlan(20, 0, 299);
            plan.Units.AddRange(placements);
            var built = TowerBuilder.BuildTower(plan);
            built.State.Step = EvaluationStep;
            return (built.State, built.UnitIds.Select(id => built.State.Units[id]).ToList());
        }

        private static PlannedUnit Placed(string type, double level, double x) => new PlannedUnit { Type = type, Level = level, X = x };

        /// <summary>Files `count` trips of equal stress that ended inside the week before the evaluation step.</summary>
        private static void FileTrips(TowerState state, Unit unit, int count, double total)
        {
            for (var index = 0; index < count; index++)
            {
                var endStep = EvaluationStep - 1 - index * 100;
                UnitEvaluation.FileUnitTrip(state, unit, endStep, total / count);
            }
        }

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        // condo evaluation (10.4)

        private static (TowerState State, Unit Condo) SoldCondo()
        {
            var (state, units) = TowerWith(Placed("condo", 20, 200), Placed("single-room", 20, 240));
            var condo = units[0];
            condo.Price = Shared.Pricing.PriceOfLevel("condo", "low");
            condo.Sale = new CondoSale { Price = 1, AnchorStep = 0, NextEvaluationStep = EvaluationStep };
            return (state, condo);
        }

        [Fact(DisplayName = "takes the single room at gap 24 as noise and grades the fair price against the base price")]
        public void CondoNoiseFromSingleRoom()
        {
            var (state, condo) = SoldCondo();
            FileTrips(state, condo, 54, 5_940);
            Assert.Equal(110, UnitEvaluation.UnitBase(state, condo));
            // 110 steps is a score of 4.57, 5.57 with the noise: 18.4% off the base price, v = 0.82.
            var fair = JsMath.Round(Shared.Pricing.PriceOfLevel("condo", "normal") * (1 - (50 * 2.5729) / 7 / 100));
            Assert.Equal("fair", UnitEvaluation.StoreGrade(state, condo));
            Assert.Equal("fair", condo.Evaluation);
            Vitest.ToBeCloseTo(fair, condo.Appraisal, -1);
        }

        [Fact(DisplayName = "grades the same whatever the condo sold for")]
        public void SameGradeWhateverSalePrice()
        {
            var (state, condo) = SoldCondo();
            FileTrips(state, condo, 54, 8_100);
            state.Stars = 3;
            var grades = new[] { 1, Shared.Pricing.PriceOfLevel("condo", "normal"), Shared.Pricing.PriceOfLevel("condo", "high") * 10 }
                .Select(price =>
                {
                    condo.Price = price;
                    return UnitEvaluation.StoreGrade(state, condo);
                })
                .ToList();
            Assert.Single(grades.Distinct());
        }

        [Fact(DisplayName = "is poor at 3 stars and fair at 4 with a fair price 0.75 of the base price")]
        public void PoorAtThreeFairAtFour()
        {
            var (state, condo) = SoldCondo();
            // A score near 7.4 takes about 31% off at 3 stars and about 27% off at 4.
            FileTrips(state, condo, 54, 54 * 230);
            state.Stars = 3;
            Assert.Equal("poor", UnitEvaluation.StoreGrade(state, condo));
            state.Stars = 4;
            Assert.Equal("fair", UnitEvaluation.StoreGrade(state, condo));
        }

        // hotel room evaluation (10.5)

        private const double Monday = 8;
        private const double Wednesday = 10;

        private static (TowerState State, Unit Room) StayedRoom(double officeX)
        {
            var (state, units) = TowerWith(Placed("double-room", 16, 50), Placed("office", 16, officeX));
            var room = units[0];
            room.Hotel = new HotelRoom
            {
                State = "occupied",
                StayEndStep = At(Wednesday, 10),
                CheckInStep = At(Monday, 17),
                PaidRatio = 1.5,
                StayRate = 3_500,
                ArrivalStep = null,
                RollDue = false,
                DirtyChecks = 0,
            };
            room.Price = Shared.Pricing.PriceOfLevel("double-room", "low");
            var trips = new[]
            {
                (At(Monday, 18, 40), 40.0),
                (At(Monday, 20, 5), 30.0),
                (At(Monday, 21, 12), 26.0),
                (At(Monday, 18, 40), 40.0),
                (At(Wednesday, 9, 20), 34.0),
                (At(Wednesday, 10, 3), 50.0),
            };
            foreach (var (endStep, stress) in trips) UnitEvaluation.FileUnitTrip(state, room, endStep, stress);
            state.Step = At(Wednesday, 10);
            state.Stars = 3;
            return (state, room);
        }

        // B = 34 is a score of 1.72. At 3 stars the fair price is 3,624 without noise and 3,324 with
        // the office close by (+1 to the score). The stay paid 3,500 a night.
        [Fact(DisplayName = "counts the stay up to its end, so B = 34 and the grade is fair with the office at gap 14")]
        public void CountsStayUpToEnd()
        {
            var (state, room) = StayedRoom(70);
            Assert.Equal(34, UnitEvaluation.UnitBase(state, room));
            Assert.Equal("fair", UnitEvaluation.StoreGrade(state, room));
            Assert.Equal(3_324, room.Appraisal);
        }

        [Fact(DisplayName = "uses the rate the stay paid, not the price set now")]
        public void UsesStayRate()
        {
            var (state, room) = StayedRoom(70);
            room.Price = Shared.Pricing.PriceOfLevel("double-room", "minimum");
            Assert.Equal("fair", UnitEvaluation.StoreGrade(state, room));
        }

        [Fact(DisplayName = "is good with the office at gap 21")]
        public void GoodWithOfficeAtGap21()
        {
            var (state, room) = StayedRoom(77);
            Assert.Equal("good", UnitEvaluation.StoreGrade(state, room));
            Assert.Equal(3_624, room.Appraisal);
        }

        [Fact(DisplayName = "has no base before the first stay")]
        public void NoBaseBeforeFirstStay()
        {
            var (state, units) = TowerWith(Placed("suite", 5, 50));
            Assert.Equal(0, UnitEvaluation.UnitBase(state, units[0]));
        }

        // retail shop evaluation (10.6)

        [Fact(DisplayName = "is poor at alto, fair at normal and good at minimo with B = 81")]
        public void ShopGradesByPrice()
        {
            var (state, units) = TowerWith(Placed("retail-shop", 3, 40));
            var shop = units[0];
            shop.Lease = new Lease { AnchorStep = 0, NextDueStep = EvaluationStep, WeekVisits = 0, Rent = 10_000 };
            FileTrips(state, shop, 180, 14_580);
            Assert.Equal(81, UnitEvaluation.UnitBase(state, shop));
            // 81 steps is a score of 3.62: the fair price is 4.5% under the base price, plus 1% for the
            // shop itself as an amenity, 14,482.
            shop.Price = Shared.Pricing.PriceOfLevel("retail-shop", "high");
            Assert.Equal("poor", UnitEvaluation.StoreGrade(state, shop));
            Assert.Equal(14_482, shop.Appraisal);
            shop.Price = Shared.Pricing.PriceOfLevel("retail-shop", "normal");
            Assert.Equal("fair", UnitEvaluation.StoreGrade(state, shop));
            shop.Price = Shared.Pricing.PriceOfLevel("retail-shop", "minimum");
            Assert.Equal("good", UnitEvaluation.StoreGrade(state, shop));
        }

        // window of offices, shops and condos

        [Fact(DisplayName = "counts a trip ended 60,480 steps before the step and not one ended at the step")]
        public void WindowEdges()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            UnitEvaluation.FileUnitTrip(state, office, EvaluationStep - Balance.StressWindowSteps - 1, 500);
            UnitEvaluation.FileUnitTrip(state, office, EvaluationStep - Balance.StressWindowSteps, 100);
            UnitEvaluation.FileUnitTrip(state, office, EvaluationStep, 900);
            Assert.Equal(100, UnitEvaluation.UnitBase(state, office));
        }

        [Fact(DisplayName = "drops trips that left every window when a new one is filed")]
        public void DropsOldTrips()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            UnitEvaluation.FileUnitTrip(state, office, 10, 50);
            UnitEvaluation.FileUnitTrip(state, office, 10 + Balance.StressWindowSteps + 1, 70);
            Assert.Equal(new[] { 10 + Balance.StressWindowSteps + 1, 70 }, state.UnitLedger[office.Id]);
        }

        [Fact(DisplayName = "gives B = 0 with no trips")]
        public void ZeroWithNoTrips()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            Assert.Equal(0, UnitEvaluation.UnitBase(state, units[0]));
        }

        [Fact(DisplayName = "starts over when the ledger is cleared")]
        public void StartsOverWhenCleared()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            FileTrips(state, office, 3, 300);
            UnitEvaluation.ClearUnitLedger(state, office.Id);
            Assert.Equal(0, UnitEvaluation.UnitBase(state, office));
            Assert.Equal(0, state.UnitLedger.Count);
        }

        // daily grade at 00:00

        private static (TowerState State, Unit Office) LeasedOffice()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            office.Lease = new Lease
            {
                AnchorStep = 0,
                NextDueStep = EvaluationStep + 7 * Clock.StepsPerDay,
                WeekVisits = 0,
                Rent = 10_000,
            };
            return (state, office);
        }

        [Fact(DisplayName = "keeps the last grade when the window has no trips")]
        public void KeepsLastGrade()
        {
            var (state, office) = LeasedOffice();
            office.Evaluation = "poor";
            UnitEvaluation.StoreDailyGrade(state, office);
            Assert.Equal("poor", office.Evaluation);
        }

        [Fact(DisplayName = "grades a tenant who has no trips yet from the tower score, so it is never unevaluated")]
        public void GradesFromTowerScore()
        {
            var (state, office) = LeasedOffice();
            Assert.Null(office.Evaluation);
            UnitEvaluation.StoreDailyGrade(state, office);
            Assert.Equal("good", office.Evaluation);
        }

        [Fact(DisplayName = "clears the grade of a unit with no tenant")]
        public void ClearsGradeWithoutTenant()
        {
            var (state, office) = LeasedOffice();
            office.Lease = null;
            office.Evaluation = "fair";
            UnitEvaluation.StoreDailyGrade(state, office);
            Assert.Null(office.Evaluation);
        }

        [Fact(DisplayName = "shows a price change at the next 00:00")]
        public void PriceChangeAtMidnight()
        {
            var (state, office) = LeasedOffice();
            // 30 steps a trip is a score of 1.54: the fair price is 11,460, so normal is good and high poor.
            FileTrips(state, office, 10, 300);
            state.Step = EvaluationStep - 1;
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { UnitEvaluation.CreateDailyGradeSystem() }));
            var none = new List<QueuedCommand>();
            var first = engine.Step(state, none, 1).State;
            Assert.Equal("good", first.Units[office.Id].Evaluation);

            first.Units[office.Id].Price = Shared.Pricing.PriceOfLevel("office", "high");
            var beforeMidnight = engine.Step(first, none, (int)Clock.StepsPerDay - 1).State;
            Assert.Equal("good", beforeMidnight.Units[office.Id].Evaluation);
            var atMidnight = engine.Step(beforeMidnight, none, 1).State;
            Assert.Equal("poor", atMidnight.Units[office.Id].Evaluation);
        }

        [Fact(DisplayName = "leaves hotel rooms to their stay end")]
        public void LeavesHotelRooms()
        {
            var (state, units) = TowerWith(Placed("suite", 5, 40));
            var suite = units[0];
            suite.Evaluation = "poor";
            UnitEvaluation.StoreDailyGrade(state, suite);
            Assert.Equal("poor", suite.Evaluation);
        }

        // filing trips

        [Fact(DisplayName = "files a finished trip of an office worker in the office ledger")]
        public void FilesOfficeWorkerTrip()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            var homeUnit = Units.UnitNumber(office.Id);
            People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = homeUnit, Level = 3, Column = 41 });
            state.People.TripSum[0] = 75;
            TripLedger.RecordTrip(state, 0);
            Assert.Equal(new[] { EvaluationStep, 75 }, state.UnitLedger[office.Id]);
        }

        private static (TowerState State, Unit Condo, Unit Shop, Unit FastFood, double PersonId) ResidentAtShop()
        {
            var (state, units) = TowerWith(Placed("condo", 3, 0), Placed("retail-shop", 3, 40), Placed("fast-food", 3, 80));
            var (condo, shop, fastFood) = (units[0], units[1], units[2]);
            People.AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = Units.UnitNumber(condo.Id), Level = 3, Column = 41 });
            return (state, condo, shop, fastFood, state.People.Id[0]);
        }

        [Fact(DisplayName = "files the trip a resident ended at a shop door in the shop ledger")]
        public void FilesShopVisit()
        {
            var (state, _, shop, _, personId) = ResidentAtShop();
            state.People.TripSum[0] = 60;
            TripLedger.RecordTrip(state, 0);
            UnitEvaluation.FileShopVisit(state, shop, personId);
            Assert.Equal(new[] { EvaluationStep, 60 }, state.UnitLedger[shop.Id]);
        }

        [Fact(DisplayName = "files nothing for a visit with no trip ended at this step")]
        public void FilesNothingWithoutTrip()
        {
            var (state, _, shop, _, personId) = ResidentAtShop();
            state.People.TripSum[0] = 60;
            TripLedger.RecordTrip(state, 0);
            state.Step += 1;
            UnitEvaluation.FileShopVisit(state, shop, personId);
            Assert.False(state.UnitLedger.ContainsKey(shop.Id));
        }

        [Fact(DisplayName = "files nothing at a venue that is not a shop")]
        public void FilesNothingAtOtherVenue()
        {
            var (state, _, _, fastFood, personId) = ResidentAtShop();
            state.People.TripSum[0] = 60;
            TripLedger.RecordTrip(state, 0);
            UnitEvaluation.FileShopVisit(state, fastFood, personId);
            Assert.False(state.UnitLedger.ContainsKey(fastFood.Id));
        }

        // grades at lease end, condo evaluation and stay end

        [Fact(DisplayName = "grades an office at its weekly end with B = 0 when it has no trips")]
        public void GradesOfficeAtWeeklyEnd()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            var termEnd = Week;
            office.Lease = new Lease { AnchorStep = 0, NextDueStep = termEnd, WeekVisits = 0, Rent = 10_000 };
            state.Step = termEnd - 1;
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[] { Leases.CreateLeaseSystem() }));
            var after = engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal("good", after.Units[office.Id].Evaluation);
        }

        [Fact(DisplayName = "clears the ledger when a new tenant moves in and the grade when the tenant leaves")]
        public void ClearsLedgerOnMoveIn()
        {
            var (state, units) = TowerWith(Placed("office", 3, 40));
            var office = units[0];
            FileTrips(state, office, 2, 200);
            Leases.MoveInTenant(new StepContext(state), office.Id);
            Assert.False(state.UnitLedger.ContainsKey(office.Id));

            office.Evaluation = "good";
            var termEnd = office.Lease!.AnchorStep + Week;
            UnitEvaluation.FileUnitTrip(state, office, termEnd - 10, 2_000);
            office.Lease.NextDueStep = termEnd;
            state.Step = termEnd - 1;
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Leases.CreateLeaseSystem((_, unit) => unit.Evaluation) }));
            var after = engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Null(after.Units[office.Id].Lease);
            Assert.Null(after.Units[office.Id].Evaluation);
        }

        [Fact(DisplayName = "grades a condo at its evaluation step and clears the ledger on a sale")]
        public void GradesCondoAtEvaluation()
        {
            var (state, units) = TowerWith(Placed("condo", 5, 40));
            var condo = units[0];
            FileTrips(state, condo, 2, 2_000);
            Condos.SellCondo(new StepContext(state), condo.Id);
            Assert.False(state.UnitLedger.ContainsKey(condo.Id));

            var evaluationStep = condo.Sale!.NextEvaluationStep;
            UnitEvaluation.FileUnitTrip(state, condo, evaluationStep - 10, 100);
            state.Step = evaluationStep - 1;
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[] { Condos.CreateCondoSystem() }));
            var after = engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal("fair", after.Units[condo.Id].Evaluation);
        }
    }
}
