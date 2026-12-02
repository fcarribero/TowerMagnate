using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NoiseTests
    {
        private sealed class Placement
        {
            public Placement(string type, double x, double level = 3)
            {
                Type = type;
                X = x;
                Level = level;
            }

            public string Type { get; }
            public double X { get; }
            public double Level { get; }
        }

        // The TS tests call buildTower (Task 15); TestTowers places the same lobby, floors and units.
        private static (TowerState State, List<string> UnitIds) BuildWide(IEnumerable<(string Type, double Level, double X)> units,
            params (double From, double To, double X0, double X1)[] floors)
        {
            var state = TestTowers.Empty();
            TestTowers.Lobby(state, 0, 374);
            foreach (var floor in floors) TestTowers.Floor(state, floor.From, floor.To, floor.X0, floor.X1);
            var ids = new List<string>();
            var number = 1;
            foreach (var unit in units)
            {
                var id = "u" + number++;
                TestTowers.AddUnit(state, id, unit.Type, unit.X, unit.Level);
                ids.Add(id);
            }
            return (state, ids);
        }

        /// <summary>Builds a wide tower with the unit under test at column 100 and returns its noise flag.</summary>
        private static bool NoisyWith(string unit, params Placement[] sources)
        {
            var units = new List<(string, double, double)> { (unit, 3, 100) };
            units.AddRange(sources.Select(s => (s.Type, s.Level, s.X)));
            var (state, ids) = BuildWide(units, (2, 6, 0, 374));
            var unitId = ids[0];
            var noisy = Noise.IsNoisy(state, state.Units[unitId]);
            Assert.Equal(noisy, Noise.NoisyUnitIds(state).Contains(unitId));
            return noisy;
        }

        private static double Width(string type) => Balance.UnitCatalog[type].Width;

        private static double RightOf(string unit, double gap) => 100 + Width(unit) + gap;

        private static double LeftOf(string source, double gap) => 100 - gap - Width(source);

        public static IEnumerable<object[]> Radii() => new[]
        {
            new object[] { "single-room", 20.0 },
            new object[] { "double-room", 20.0 },
            new object[] { "suite", 20.0 },
            new object[] { "condo", 30.0 },
        };

        [Theory(DisplayName = "is noisy inside the radius and quiet one past it, source on the right")]
        [MemberData(nameof(Radii))]
        public void RadiusRight(string unit, double radius)
        {
            Assert.True(NoisyWith(unit, new Placement("fast-food", RightOf(unit, radius - 1))));
            Assert.True(NoisyWith(unit, new Placement("fast-food", RightOf(unit, radius))));
            Assert.False(NoisyWith(unit, new Placement("fast-food", RightOf(unit, radius + 1))));
        }

        [Theory(DisplayName = "is noisy inside the radius and quiet one past it, source on the left")]
        [MemberData(nameof(Radii))]
        public void RadiusLeft(string unit, double radius)
        {
            Assert.True(NoisyWith(unit, new Placement("fast-food", LeftOf("fast-food", radius - 1))));
            Assert.True(NoisyWith(unit, new Placement("fast-food", LeftOf("fast-food", radius))));
            Assert.False(NoisyWith(unit, new Placement("fast-food", LeftOf("fast-food", radius + 1))));
        }

        [Theory(DisplayName = "is noisy for an adjacent source")]
        [MemberData(nameof(Radii))]
        public void AdjacentSource(string unit, double radius)
        {
            Assert.True(NoisyWith(unit, new Placement("fast-food", RightOf(unit, 0))));
        }

        [Fact(DisplayName = "never makes an office noisy, since office workers do not mind noise")]
        public void OfficeNeverNoisy()
        {
            Assert.False(NoisyWith("office", new Placement("fast-food", RightOf("office", 0))));
            Assert.False(NoisyWith("office", new Placement("cinema", RightOf("office", 0), 3)));
        }

        [Fact(DisplayName = "ignores a source on another level")]
        public void IgnoresOtherLevel()
        {
            Assert.False(NoisyWith("single-room", new Placement("fast-food", RightOf("single-room", 0), 4)));
        }

        [Fact(DisplayName = "counts a cinema on every level it covers")]
        public void CinemaEveryLevel()
        {
            var cinemaX = RightOf("single-room", 0);
            Assert.True(NoisyWith("single-room", new Placement("cinema", cinemaX, 2)));
            Assert.True(NoisyWith("single-room", new Placement("cinema", cinemaX, 3)));
            Assert.False(NoisyWith("single-room", new Placement("cinema", cinemaX, 1)));
        }

        [Fact(DisplayName = "counts a vacant source")]
        public void CountsVacantSource()
        {
            Assert.True(NoisyWith("single-room", new Placement("restaurant", RightOf("single-room", 5))));
        }

        [Fact(DisplayName = "does not count housekeeping or a retail shop for a hotel room")]
        public void NoHousekeepingNoise()
        {
            Assert.False(NoisyWith("single-room", new Placement("housekeeping", RightOf("single-room", 0))));
        }

        [Fact(DisplayName = "gives a retail shop no noise at all")]
        public void RetailShopNoNoise()
        {
            Assert.False(NoisyWith("retail-shop", new Placement("fast-food", RightOf("retail-shop", 0))));
        }

        [Fact(DisplayName = "lets an office disturb a hotel room")]
        public void OfficeDisturbsHotel()
        {
            Assert.True(NoisyWith("single-room", new Placement("office", RightOf("single-room", 0))));
        }

        [Fact(DisplayName = "lets hotel rooms disturb a condo")]
        public void HotelDisturbsCondo()
        {
            Assert.True(NoisyWith("condo", new Placement("suite", RightOf("condo", 0))));
        }

        [Fact(DisplayName = "stays a flag with five sources")]
        public void FlagWithFiveSources()
        {
            var sources = Enumerable.Range(0, 5).Select(index => new Placement("fast-food", RightOf("single-room", index * 16))).ToArray();
            Assert.True(NoisyWith("single-room", sources));
        }

        [Fact(DisplayName = "clears the step the source is demolished and returns when one is built")]
        public void ClearsOnDemolish()
        {
            var (state, ids) = BuildWide(
                new[] { ("single-room", 3.0, 100.0), ("fast-food", 3.0, RightOf("single-room", 19)) },
                (2, 6, 0, 374));
            var room = state.Units[ids[0]];
            var food = state.Units[ids[1]];
            Assert.True(Noise.IsNoisy(state, room));
            state.Units.Remove(ids[1]);
            Assert.False(Noise.IsNoisy(state, room));
            state.Units.Set(ids[1], food);
            Assert.True(Noise.IsNoisy(state, room));
        }

        private static bool CondoWithFastFood(params (double From, double To, double X0, double X1)[] floors)
        {
            var (state, ids) = BuildWide(
                new[] { ("condo", 3.0, 100.0), ("fast-food", 3.0, 100 + Width("condo") + 9) },
                floors);
            var condoId = ids[0];
            var noisy = Noise.IsNoisy(state, state.Units[condoId]);
            Assert.Equal(noisy, Noise.NoisyUnitIds(state).Contains(condoId));
            return noisy;
        }

        [Fact(DisplayName = "reaches a unit when every cell between them has floor")]
        public void ReachesOverFloor()
        {
            Assert.True(CondoWithFastFood((2, 6, 0, 374)));
        }

        [Fact(DisplayName = "stops at a cell with no floor between the source and the unit")]
        public void StopsAtMissingFloor()
        {
            var gapColumn = 100 + Width("condo") + 4;
            Assert.False(CondoWithFastFood((2, 6, 0, gapColumn - 1), (2, 6, gapColumn + 1, 374)));
        }
    }
}
