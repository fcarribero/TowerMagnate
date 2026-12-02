using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class UnitValueTests
    {
        private static (TowerState State, string Office) OfficeTower(bool withFastFood = false)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.Add(new PlannedUnit { Type = "office", X = 60, Level = 2 });
            if (withFastFood) plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 72, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            built.State.Step = 100_000;
            return (built.State, built.UnitIds[0]);
        }

        private static void FileTrips(TowerState state, string office, double stress)
        {
            var unit = state.Units[office];
            for (var trip = 0; trip < 4; trip++) UnitEvaluation.FileUnitTrip(state, unit, state.Step - 10 - trip, stress);
        }

        [Fact(DisplayName = "is +30 at a score of 0, 0 at 3 and -50 at 10, in straight lines")]
        public void OccupantPercentLines()
        {
            Assert.Equal(30, UnitValue.OccupantPercent(0));
            Vitest.ToBeCloseTo(15, UnitValue.OccupantPercent(1.5), 5);
            Assert.Equal(0, UnitValue.OccupantPercent(3));
            Vitest.ToBeCloseTo(-25, UnitValue.OccupantPercent(6.5), 5);
            Assert.Equal(-50, UnitValue.OccupantPercent(10));
        }

        [Fact(DisplayName = "is 3 with no trips filed and the score of the average trip otherwise")]
        public void TowerScoreNeutral()
        {
            var (state, _) = OfficeTower();
            Assert.Equal(3, UnitValue.TowerScore(state));
            state.TripLedger = new JsRecord<List<double>>();
            state.TripLedger.Set("1", new List<double> { 10, 100, 20, 260 });
            Vitest.ToBeCloseTo(StressScore.Score(180), UnitValue.TowerScore(state), 9);
        }

        [Fact(DisplayName = "is the score of the unit base when the unit has trips in its window")]
        public void ScoreOfUnitBase()
        {
            var (state, office) = OfficeTower();
            FileTrips(state, office, 90);
            Vitest.ToBeCloseTo(StressScore.Score(90), UnitValue.OccupantScore(state, state.Units[office]), 9);
        }

        [Fact(DisplayName = "falls back to the tower score with no trips in the window")]
        public void FallsBackToTowerScore()
        {
            var (state, office) = OfficeTower();
            state.TripLedger = new JsRecord<List<double>>();
            state.TripLedger.Set("1", new List<double> { 10, 180 });
            Vitest.ToBeCloseTo(StressScore.Score(180), UnitValue.OccupantScore(state, state.Units[office]), 9);
        }

        [Fact(DisplayName = "adds nothing for a noise source next to an office, since office workers do not mind noise")]
        public void NoNoiseForOffice()
        {
            var quiet = OfficeTower();
            var noisy = OfficeTower(true);
            FileTrips(quiet.State, quiet.Office, 90);
            FileTrips(noisy.State, noisy.Office, 90);
            Vitest.ToBeCloseTo(
                UnitValue.OccupantScore(quiet.State, quiet.State.Units[quiet.Office]),
                UnitValue.OccupantScore(noisy.State, noisy.State.Units[noisy.Office]),
                9);
        }

        [Fact(DisplayName = "is 30% over the base price when the occupants feel no stress")]
        public void ThirtyPercentOverBase()
        {
            var (state, office) = OfficeTower();
            FileTrips(state, office, 0);
            Assert.Equal(13_000, Appraisal.ComputeAppraisal(state, state.Units[office]));
        }

        [Fact(DisplayName = "falls with the occupants score, down to 60% of the base price")]
        public void FallsWithScore()
        {
            var (state, office) = OfficeTower();
            FileTrips(state, office, 180);
            var percent = 100 + UnitValue.OccupantPercent(StressScore.Score(180));
            Assert.Equal(JsMath.Round(100 * percent), Appraisal.ComputeAppraisal(state, state.Units[office]));
            FileTrips(state, office, 540);
            Assert.Equal(6_000, Appraisal.ComputeAppraisal(state, state.Units[office]));
        }

        [Fact(DisplayName = "is the base price for a unit with no trips in a tower with none")]
        public void BasePriceWithNoTrips()
        {
            var (state, office) = OfficeTower();
            Assert.Equal(10_000, Appraisal.ComputeAppraisal(state, state.Units[office]));
        }

        [Fact(DisplayName = "does not depend on the grade")]
        public void DoesNotDependOnGrade()
        {
            var (state, office) = OfficeTower();
            var unit = state.Units[office];
            unit.Evaluation = "good";
            var good = Appraisal.ComputeAppraisal(state, unit);
            unit.Evaluation = "poor";
            Assert.Equal(good, Appraisal.ComputeAppraisal(state, unit));
        }

        [Fact(DisplayName = "changes nothing when stored twice in a row")]
        public void StoredTwiceChangesNothing()
        {
            var (state, office) = OfficeTower();
            FileTrips(state, office, 120);
            Appraisal.StoreDailyAppraisals(state);
            var first = state.Units[office].Appraisal;
            Appraisal.StoreDailyAppraisals(state);
            Assert.Equal(first, state.Units[office].Appraisal);
        }

        /// <summary>An office worker who is parked (`space` above 0) or who lately found no space (`space` 0).</summary>
        private static (TowerState State, Unit Unit) WithDriver(double space, double stars)
        {
            var (state, office) = OfficeTower();
            state.Stars = stars;
            FileTrips(state, office, 0);
            var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = Units.UnitNumber(office), Level = 2, Column = 60 });
            if (space > 0) state.Parking.Spaces.Set(JsNumber.ToJsString(id), space);
            else state.People.CauseParking[state.People.Id.IndexOf(id)] = 180;
            return (state, state.Units[office]);
        }

        [Fact(DisplayName = "is missing while a worker of the unit feels a failure to park, and takes 10% off the fair price")]
        public void ParkingMissing()
        {
            var (state, unit) = WithDriver(0, 3);
            Assert.Equal("missing", UnitParking.ParkingByUnit(state)[Units.UnitNumber(unit.Id)]);
            Assert.Equal(13_000 + 800 - 1_000, Appraisal.ComputeAppraisal(state, unit));
        }

        [Fact(DisplayName = "is had while a worker of the unit is parked, with no change to the fair price")]
        public void ParkingHad()
        {
            var (state, unit) = WithDriver(7, 3);
            Assert.Equal("has", UnitParking.ParkingByUnit(state)[Units.UnitNumber(unit.Id)]);
            Assert.Equal(13_800, Appraisal.ComputeAppraisal(state, unit));
        }

        [Fact(DisplayName = "is asked by no unit under 3 stars or with no driver")]
        public void ParkingAskedByNoUnit()
        {
            Assert.Empty(UnitParking.ParkingByUnit(WithDriver(0, 2).State));
            var (state, office) = OfficeTower();
            state.Stars = 3;
            Assert.False(UnitParking.ParkingByUnit(state).ContainsKey(Units.UnitNumber(office)));
        }
    }
}
