using System;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class GridTests
    {
        private static OccupantRef Office(double n) => new UnitOccupant { Id = "u" + JsNumber.ToJsString(n) };

        private static void AssertOccupant(OccupantRef expected, OccupantRef? actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(
                JsonConvert.SerializeObject(expected, Serialization.Settings),
                JsonConvert.SerializeObject(actual, Serialization.Settings));
        }

        private static void AssertStructure(GridState grid, double level, params (string Kind, double X0, double X1)[] expected)
        {
            var actual = grid.Levels[JsNumber.ToJsString(level)].Structure.Select(s => (s.Kind, s.X0, s.X1)).ToArray();
            Assert.Equal(expected, actual);
        }

        [Fact(DisplayName = "accepts the corner cells of the buildable grid")]
        public void AcceptsCorners()
        {
            Assert.Null(Grid.SpanError(1, 0, 0));
            Assert.Null(Grid.SpanError(1, 374, 374));
            Assert.Null(Grid.SpanError(100, 0, 374));
            Assert.Null(Grid.SpanError(-9, 0, 374));
            Assert.Null(Grid.SpanError(104, 0, 374));
        }

        [Fact(DisplayName = "rejects columns outside 0 to 374")]
        public void RejectsColumns()
        {
            Assert.Equal("OUT_OF_BOUNDS", Grid.SpanError(1, -1, 3));
            Assert.Equal("OUT_OF_BOUNDS", Grid.SpanError(1, 370, 375));
            Assert.Equal("OUT_OF_BOUNDS", Grid.SpanError(1, 0.5, 3));
        }

        [Fact(DisplayName = "reserves S10 and rejects levels off the grid")]
        public void ReservesS10()
        {
            Assert.Equal("LEVEL_RESERVED", Grid.LevelError(-10));
            Assert.Equal("OUT_OF_BOUNDS", Grid.LevelError(0));
            Assert.Equal("OUT_OF_BOUNDS", Grid.LevelError(-11));
            Assert.Equal("OUT_OF_BOUNDS", Grid.LevelError(105));
            Assert.Equal("LEVEL_RESERVED", Grid.SpanError(-10, 0, 0));
        }

        [Fact(DisplayName = "rejects a reversed span")]
        public void RejectsReversed()
        {
            Assert.Equal("INVALID_COMMAND", Grid.SpanError(5, 10, 9));
        }

        [Fact(DisplayName = "refuses to write outside the grid")]
        public void RefusesOutside()
        {
            var grid = Grid.CreateGrid();
            Assert.Throws<ArgumentOutOfRangeException>(() => Grid.SetStructure(grid, -10, 0, 3, "floor"));
            Assert.Throws<ArgumentOutOfRangeException>(() => Grid.SetStructure(grid, 1, 372, 375, "lobby"));
            Assert.Throws<ArgumentOutOfRangeException>(() => Grid.AddOccupant(grid, 0, 0, 3, Office(1)));
            Assert.Equal(0, grid.Levels.Count);
        }

        [Fact(DisplayName = "starts empty")]
        public void StartsEmpty()
        {
            var grid = Grid.CreateGrid();
            Assert.Null(Grid.StructureAt(grid, 1, 0));
            Assert.Equal(375, Grid.CellsWithoutStructure(grid, 1, 0, 374));
        }

        [Fact(DisplayName = "merges adjacent runs of the same kind")]
        public void MergesAdjacent()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, 2, 10, 19, "floor");
            Grid.SetStructure(grid, 2, 20, 29, "floor");
            Grid.SetStructure(grid, 2, 0, 9, "floor");
            AssertStructure(grid, 2, ("floor", 0, 29));
        }

        [Fact(DisplayName = "keeps different kinds apart and splits a run it overwrites")]
        public void KeepsKindsApart()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, 1, 0, 99, "floor");
            Grid.SetStructure(grid, 1, 40, 59, "lobby");
            AssertStructure(grid, 1, ("floor", 0, 39), ("lobby", 40, 59), ("floor", 60, 99));
            Assert.Equal("floor", Grid.StructureAt(grid, 1, 39));
            Assert.Equal("lobby", Grid.StructureAt(grid, 1, 40));
            Assert.Null(Grid.StructureAt(grid, 1, 100));
        }

        [Fact(DisplayName = "counts the cells of a run that still need floor")]
        public void CountsCellsNeedingFloor()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, 3, 5, 9, "floor");
            Grid.SetStructure(grid, 3, 20, 24, "floor");
            Assert.Equal(20, Grid.CellsWithoutStructure(grid, 3, 0, 29));
            Assert.Equal(0, Grid.CellsWithoutStructure(grid, 3, 5, 9));
            Assert.Equal(10, Grid.CellsWithoutStructure(grid, 3, 8, 21));
        }

        [Fact(DisplayName = "clears part of a run and drops a level that becomes empty")]
        public void ClearsPartOfRun()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, -9, 0, 374, "floor");
            Grid.ClearStructure(grid, -9, 100, 199);
            AssertStructure(grid, -9, ("floor", 0, 99), ("floor", 200, 374));
            Grid.ClearStructure(grid, -9, 0, 374);
            Assert.False(grid.Levels.ContainsKey("-9"));
        }

        [Fact(DisplayName = "handles the edge columns and the top floor")]
        public void HandlesEdges()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, 100, 0, 0, "floor");
            Grid.SetStructure(grid, 100, 374, 374, "floor");
            Assert.Equal("floor", Grid.StructureAt(grid, 100, 0));
            Assert.Null(Grid.StructureAt(grid, 100, 1));
            Assert.Equal("floor", Grid.StructureAt(grid, 100, 374));
            Assert.Equal(373, Grid.CellsWithoutStructure(grid, 100, 0, 374));
        }

        private static GridState GridWithOffices()
        {
            var grid = Grid.CreateGrid();
            Grid.AddOccupant(grid, 5, 0, 8, Office(1));
            Grid.AddOccupant(grid, 5, 20, 28, Office(2));
            Grid.AddOccupant(grid, 5, 366, 374, Office(3));
            return grid;
        }

        [Fact(DisplayName = "finds the occupant of a cell")]
        public void FindsOccupant()
        {
            var grid = GridWithOffices();
            AssertOccupant(Office(1), Grid.OccupantAt(grid, 5, 0));
            AssertOccupant(Office(1), Grid.OccupantAt(grid, 5, 8));
            Assert.Null(Grid.OccupantAt(grid, 5, 9));
            AssertOccupant(Office(3), Grid.OccupantAt(grid, 5, 374));
            Assert.Null(Grid.OccupantAt(grid, 6, 0));
        }

        [Fact(DisplayName = "returns every occupant that shares a cell with the query")]
        public void ReturnsOverlapping()
        {
            var grid = GridWithOffices();
            var found = Grid.OverlappingOccupants(grid, 5, 8, 20);
            Assert.Equal(2, found.Count);
            AssertOccupant(Office(1), found[0].Occupant);
            AssertOccupant(Office(2), found[1].Occupant);
            Assert.Empty(Grid.OverlappingOccupants(grid, 5, 9, 19));
            var last = Grid.OverlappingOccupants(grid, 5, 374, 374);
            Assert.Single(last);
            AssertOccupant(Office(3), last[0].Occupant);
        }

        [Fact(DisplayName = "treats touching spans as free")]
        public void TouchingSpansFree()
        {
            var grid = GridWithOffices();
            Assert.True(Grid.IsSpanFree(grid, 5, 9, 19));
            Assert.False(Grid.IsSpanFree(grid, 5, 9, 20));
        }

        [Fact(DisplayName = "keeps occupants sorted whatever the insertion order")]
        public void KeepsSorted()
        {
            var grid = GridWithOffices();
            Grid.AddOccupant(grid, 5, 10, 18, Office(4));
            Assert.Equal(new double[] { 0, 10, 20, 366 }, grid.Levels["5"].Occupants.Select(span => span.X0));
        }

        [Fact(DisplayName = "refuses to stack two occupants on one cell")]
        public void RefusesStacking()
        {
            var grid = GridWithOffices();
            var error = Assert.Throws<InvalidOperationException>(() => Grid.AddOccupant(grid, 5, 28, 36, Office(9)));
            Assert.Contains("already occupied", error.Message);
            Assert.Equal(3, grid.Levels["5"].Occupants.Count);
        }

        [Fact(DisplayName = "removes an occupant, frees its cells and keeps the others")]
        public void RemovesOccupant()
        {
            var grid = GridWithOffices();
            Assert.Equal(9, Grid.RemoveOccupant(grid, 5, Office(2)));
            Assert.True(Grid.IsSpanFree(grid, 5, 20, 28));
            AssertOccupant(Office(1), Grid.OccupantAt(grid, 5, 0));
            Assert.Equal(0, Grid.RemoveOccupant(grid, 5, Office(2)));
        }

        [Fact(DisplayName = "tells transport footprints and landings apart")]
        public void FootprintsAndLandings()
        {
            var grid = Grid.CreateGrid();
            var footprint = new TransportOccupant { Id = "t7", Part = "footprint" };
            var landing = new TransportOccupant { Id = "t7", Part = "landing" };
            Grid.AddOccupant(grid, 2, 0, 7, footprint);
            Grid.AddOccupant(grid, 2, 8, 9, landing);
            Grid.RemoveOccupant(grid, 2, landing);
            AssertOccupant(footprint, Grid.OccupantAt(grid, 2, 0));
            Assert.Null(Grid.OccupantAt(grid, 2, 8));
        }

        [Fact(DisplayName = "only looks at the occupants of the queried level")]
        public void OnlyQueriedLevel()
        {
            var grid = Grid.CreateGrid();
            for (double level = 2; level <= 100; level += 1)
            {
                for (double x = 0; x + 8 <= 374; x += 9)
                {
                    Grid.AddOccupant(grid, level, x, x + 8, Office(level * 1000 + x));
                }
            }
            Grid.AddOccupant(grid, -9, 100, 129, new ShaftOccupant { Id = "s1" });
            var found = Grid.OverlappingOccupants(grid, -9, 0, 374);
            Assert.Single(found);
            Assert.Equal(100, found[0].X0);
            Assert.Equal(129, found[0].X1);
            AssertOccupant(new ShaftOccupant { Id = "s1" }, found[0].Occupant);
            Assert.Empty(Grid.OverlappingOccupants(grid, 1, 0, 374));
        }

        [Fact(DisplayName = "drops a level once its last occupant and structure are gone")]
        public void DropsEmptyLevel()
        {
            var grid = Grid.CreateGrid();
            Grid.AddOccupant(grid, 50, 0, 3, new RuinsOccupant());
            Grid.RemoveOccupant(grid, 50, new RuinsOccupant());
            Assert.False(grid.Levels.ContainsKey("50"));
        }

        [Fact(DisplayName = "survives a JSON round trip and keeps answering queries")]
        public void SurvivesJsonRoundTrip()
        {
            var grid = Grid.CreateGrid();
            Grid.SetStructure(grid, 1, 0, 374, "lobby");
            Grid.SetStructure(grid, -9, 0, 50, "floor");
            Grid.AddOccupant(grid, -9, 0, 9, Office(1));
            Grid.AddOccupant(grid, 100, 360, 374, new ShaftOccupant { Id = "s2" });

            var text = JsonConvert.SerializeObject(grid, Serialization.Settings);
            var restored = JsonConvert.DeserializeObject<GridState>(text, Serialization.Settings)!;
            Assert.Equal(text, JsonConvert.SerializeObject(restored, Serialization.Settings));
            Assert.Equal("lobby", Grid.StructureAt(restored, 1, 374));
            AssertOccupant(Office(1), Grid.OccupantAt(restored, -9, 9));
            Assert.True(Grid.IsSpanFree(restored, 100, 359, 359));
            Assert.False(Grid.IsSpanFree(restored, 100, 359, 360));
        }

        [Fact(DisplayName = "clears the ruins cell even when a shaft span covers it and starts earlier")]
        public void ClearsRuinsBehindShaft()
        {
            var grid = Grid.CreateGrid();
            Grid.AddOccupant(grid, 3, 10, 13, new ShaftOccupant { Id = "s1" });
            Grid.AddOccupant(grid, 3, 11, 12, new RuinsOccupant());
            Assert.True(Grid.ClearRuinsAt(grid, 3, 11));
            AssertOccupant(new ShaftOccupant { Id = "s1" }, Grid.OccupantAt(grid, 3, 11));
            AssertOccupant(new RuinsOccupant(), Grid.OccupantAt(grid, 3, 12));
            Assert.True(Grid.ClearRuinsAt(grid, 3, 12));
            AssertOccupant(new ShaftOccupant { Id = "s1" }, Grid.OccupantAt(grid, 3, 12));
        }
    }
}
