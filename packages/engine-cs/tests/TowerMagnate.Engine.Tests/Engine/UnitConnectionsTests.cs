using System.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// C#-only: unit-connections.ts has no test file of its own; commands/basement-rules.test.ts uses it
    /// (BasementRulesTests). These cover the same ramp case and a unit with no route.
    /// </summary>
    public class UnitConnectionsTests
    {
        [Fact(DisplayName = "connects ramps on S1 and each ramp right below a connected one in its column")]
        public void ConnectsRamps()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 374);
            plan.Floors.Add(new PlannedFloors { From = -4, To = -1, X0 = 0, X1 = 374 });
            plan.Units.Add(new PlannedUnit { Type = "parking-ramp", Level = -1, X = 10 });
            plan.Units.Add(new PlannedUnit { Type = "parking-ramp", Level = -2, X = 10 });
            plan.Units.Add(new PlannedUnit { Type = "parking-ramp", Level = -4, X = 10 });
            plan.Units.Add(new PlannedUnit { Type = "parking-ramp", Level = -2, X = 40 });
            var built = TowerBuilder.BuildTower(plan);
            var ramps = Parking.ConnectedRamps(built.State).Select(ramp => (ramp.X, ramp.Level)).ToList();
            Assert.Equal(new[] { (10.0, -1.0), (10.0, -2.0) }, ramps);
            Assert.Equal(new[] { built.UnitIds[2], built.UnitIds[3] }, UnitConnections.DisconnectedUnits(built.State));
        }

        [Fact(DisplayName = "marks a unit whose door no route reaches from the street")]
        public void MarksUnitWithoutRoute()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 374);
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 3, X = 100 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 200, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            Assert.Equal(new[] { built.UnitIds[1] }, UnitConnections.DisconnectedUnits(built.State));
        }

        [Fact(DisplayName = "marks every visited unit while the tower has no main lobby")]
        public void NoLobby()
        {
            var plan = new TowerPlan();
            plan.Floors.Add(new PlannedFloors { From = 2, To = 2, X0 = 0, X1 = 374 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 100 });
            var built = TowerBuilder.BuildTower(plan);
            Assert.Equal(new[] { built.UnitIds[0] }, UnitConnections.DisconnectedUnits(built.State));
        }
    }
}
