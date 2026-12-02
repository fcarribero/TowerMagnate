using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of unit-use.test.ts.</summary>
    public class UnitUseTests
    {
        private static (TowerState State, Unit Condo) SoldCondo()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 2, X = 40 });
            var built = TowerBuilder.BuildTower(plan);
            var condo = built.State.Units[built.UnitIds[0]];
            condo.Sale = new CondoSale { Price = 80_000, AnchorStep = 0, NextEvaluationStep = 100_000 };
            return (built.State, condo);
        }

        private static int ResidentAt(TowerState state, Unit condo, double column, double level = 2)
        {
            People.AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = Units.UnitNumber(condo.Id), Level = level, Column = column });
            return state.People.Id.Count - 1;
        }

        private static double SleepingRoutine() => ResidentRoutine.EncodeResidentRoutine(new ResidentRoutineData
        {
            Plan = "works",
            Phase = "sleeping",
            Venue = 0,
            Slots = new double[] { 0, 0, 0 },
        });

        [Fact(DisplayName = "is a sold condo with one of its people awake inside it")]
        public void AwakeInsideIsInUse()
        {
            var (state, condo) = SoldCondo();
            ResidentAt(state, condo, 42);
            Assert.True(UnitUse.IsUnitInUse(state, condo, UnitUse.HomesInUse(state)));
        }

        [Fact(DisplayName = "is quiet when its people are all asleep")]
        public void AsleepIsQuiet()
        {
            var (state, condo) = SoldCondo();
            var slot = ResidentAt(state, condo, 42);
            state.People.Trip[slot] = SleepingRoutine();
            Assert.DoesNotContain(Units.UnitNumber(condo.Id), UnitUse.HomesInUse(state));
            Assert.False(UnitUse.IsUnitInUse(state, condo, UnitUse.HomesInUse(state)));
        }

        [Fact(DisplayName = "is quiet when nobody of it is inside it")]
        public void NobodyInsideIsQuiet()
        {
            var (state, condo) = SoldCondo();
            ResidentAt(state, condo, 100);
            Assert.False(UnitUse.IsUnitInUse(state, condo, UnitUse.HomesInUse(state)));
        }

        [Fact(DisplayName = "comes from people awake and not from people asleep")]
        public void StandNoise()
        {
            var (state, condo) = SoldCondo();
            var slot = ResidentAt(state, condo, 42);
            Assert.True(UnitUse.MakesStandNoise(state.People, slot));
            state.People.Trip[slot] = SleepingRoutine();
            Assert.False(UnitUse.MakesStandNoise(state.People, slot));
        }
    }
}
