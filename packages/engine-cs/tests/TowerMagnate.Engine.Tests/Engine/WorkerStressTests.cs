using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of worker-stress.test.ts.</summary>
    public class WorkerStressTests
    {
        private static List<double> Row(double value) => Enumerable.Repeat(value, (int)Levels.LastColumn + 1).ToList();

        /// <summary>A tower with level 2 covered in the given noise and dirt, an hour after a trip ended.</summary>
        private static BuiltTower Tower(double noise, double dirt, params PlannedUnit[] units)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.AddRange(units);
            var built = TowerBuilder.BuildTower(plan);
            var heat = new HeatMaps();
            heat.Noise.Set("2", Row(noise));
            heat.Dirt.Set("2", Row(dirt));
            built.State.Heat = heat;
            built.State.Step = 360;
            return built;
        }

        private static JsRecord<double> StayOf(TowerState state, string kind, double homeUnit = 0, double column = 50)
        {
            var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = homeUnit, Level = 2, Column = column });
            state.TripLedger.Set(JsNumber.ToJsString(id), new List<double> { 0, 0 });
            var slot = People.SlotOfPerson(state.People, id);
            TripLedger.AddStay(state, slot);
            return TripLedger.StressCausesOf(state.People, slot);
        }

        [Fact(DisplayName = "keeps noise and dirt as two causes")]
        public void KeepsTwoCauses()
        {
            Assert.Equal(0, StayOf(Tower(20, 0).State, "resident")["dirt"]);
            Assert.True(StayOf(Tower(20, 0).State, "resident")["noise"] > 0);
            Assert.Equal(0, StayOf(Tower(0, 3).State, "resident")["noise"]);
            Assert.True(StayOf(Tower(0, 3).State, "resident")["dirt"] > 0);
            var both = StayOf(Tower(20, 3).State, "resident");
            Assert.True(both["noise"] > 0);
            Assert.True(both["dirt"] > 0);
        }

        [Fact(DisplayName = "lets a resident feel the noise of the cell, but not an office worker")]
        public void OfficeWorkerFeelsNoNoise() => Assert.Equal(0, StayOf(Tower(20, 0).State, "officeWorker")["noise"]);

        [Fact(DisplayName = "spares a hotel guest the dirt of their own room, but not of the hall")]
        public void HotelGuestOwnRoom()
        {
            var built = Tower(0, 3, new PlannedUnit { Type = "single-room", Level = 2, X = 40 });
            var room = Units.UnitNumber(built.UnitIds[0]);
            Assert.Equal(0, StayOf(built.State, "hotelGuest", room, 41)["dirt"]);
            Assert.True(StayOf(built.State, "hotelGuest", room, 100)["dirt"] > 0);
        }
    }
}
