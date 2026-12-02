using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/destroyed-unit-save.test.ts.</summary>
    public class DestroyedUnitSaveTests
    {
        private const double Noon = Clock.StepsPerDay + 12 * Calendar.StepsPerHour;

        private sealed class DamagedTower
        {
            public TowerState State { get; set; } = null!;
            public List<string> Hit { get; set; } = new List<string>();
            public string Spared { get; set; } = "";
        }

        private static double FirstPersonOf(TowerState state, string id)
        {
            var home = People.ParseUnitNumber(id) ?? -1;
            var slot = state.People.HomeUnit.IndexOf(home);
            Assert.True(slot >= 0, id + " has nobody");
            return state.People.Id[slot];
        }

        /// <summary>
        /// An office with filed trips, a condo with residents, a hotel room with a stay and a parking
        /// space held by a worker of the spared office, all inside the blast box of a bomb on level 2.
        /// </summary>
        private static DamagedTower BuildDamagedTower()
        {
            var built = TowerBuilder.BuildTower(new TowerPlan
            {
                Lobby = (100, 199, null),
                Floors =
                {
                    new PlannedFloors { From = -1, To = -1, X0 = 100, X1 = 199 },
                    new PlannedFloors { From = 2, To = 12, X0 = 100, X1 = 199 },
                },
                Units =
                {
                    new PlannedUnit { Type = "office", Level = 2, X = 120 },
                    new PlannedUnit { Type = "condo", Level = 3, X = 120 },
                    new PlannedUnit { Type = "single-room", Level = 4, X = 120 },
                    new PlannedUnit { Type = "parking-space", Level = -1, X = 120 },
                    new PlannedUnit { Type = "office", Level = 12, X = 120 },
                },
            });
            var state = built.State;
            var ids = built.UnitIds;
            string office = ids[0], condo = ids[1], room = ids[2], space = ids[3], spared = ids[4];
            state.Step = Noon;
            state.Stars = 3;
            foreach (var id in new[] { office, condo, room, spared }) People.AddPeopleForUnit(state, id);
            state.UnitLedger.Set(office, new List<double> { Noon - 600, 40, Noon - 300, 25 });
            state.UnitLedger.Set(condo, new List<double> { Noon - 900, 10 });
            state.UnitLedger.Set(spared, new List<double> { Noon - 200, 30 });
            var hotel = state.Units[room].Hotel!;
            hotel.State = "occupied";
            hotel.CheckInStep = Noon - 60;
            hotel.StayEndStep = Noon + 9000;
            state.Parking.Spaces.Set(JsNumber.ToJsString(FirstPersonOf(state, spared)), People.ParseUnitNumber(space)!.Value);
            return new DamagedTower { State = state, Hit = new List<string> { office, condo, room, space }, Spared = spared };
        }

        private static void Destroy(string cause, DamagedTower tower)
        {
            if (cause == "a bomb")
            {
                Bomb.RuinBlastBox(tower.State, new BombCell { X = 125, Level = 2 });
                return;
            }
            foreach (var id in tower.Hit)
            {
                var unit = tower.State.Units[id];
                FireCells.BurnCell(tower.State, unit.Level, unit.X, FireCells.NoDamage());
            }
        }

        private static void ExpectNoReferenceTo(TowerState state, IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                Assert.False(state.Units.ContainsKey(id));
                Assert.False(state.UnitLedger.ContainsKey(id));
                var number = People.ParseUnitNumber(id)!.Value;
                Assert.DoesNotContain(number, state.People.HomeUnit);
                Assert.DoesNotContain(number, state.Parking.Spaces.Values);
            }
        }

        [Theory(DisplayName = "a tower after a cause destroys units: keeps no reference to the destroyed units")]
        [InlineData("a bomb")]
        [InlineData("a fire")]
        public void KeepsNoReference(string cause)
        {
            var tower = BuildDamagedTower();
            Destroy(cause, tower);
            ExpectNoReferenceTo(tower.State, tower.Hit);
            Assert.True(tower.State.Units.ContainsKey(tower.Spared));
            Assert.Equal(new List<double> { Noon - 200, 30 }, tower.State.UnitLedger[tower.Spared]);
            Assert.Equal(0, tower.State.Parking.Spaces.Count);
        }

        [Theory(DisplayName = "a tower after a cause destroys units: saves and loads to the same state hash")]
        [InlineData("a bomb")]
        [InlineData("a fire")]
        public void SavesAndLoads(string cause)
        {
            var tower = BuildDamagedTower();
            Destroy(cause, tower);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(tower.State));
            Assert.Equal(Hash.HashState(tower.State), Hash.HashState(restored));
        }
    }
}
