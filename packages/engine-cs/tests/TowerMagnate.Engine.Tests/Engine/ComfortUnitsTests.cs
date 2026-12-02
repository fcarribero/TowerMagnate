using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class ComfortUnitsTests
    {
        // vitest toBeCloseTo(x): the difference is under 0.005.
        private static void CloseTo(double expected, double actual) =>
            Assert.True(Math.Abs(expected - actual) < 0.005, "expected " + expected + " got " + actual);

        // Stand-ins for heat.ts (emptyHeat, addWithFade with no fade, valueAt), which is Task 8.
        private static void AddRow(JsRecord<List<double>> rows, double level, double from, double to, double amount)
        {
            var key = JsNumber.ToJsString(level);
            if (!rows.TryGetValue(key, out var row))
            {
                row = Enumerable.Repeat(0.0, (int)(Levels.LastColumn + 1)).ToList();
                rows.Set(key, row);
            }
            for (var column = (int)from; column <= to; column++) row[column] += amount;
        }

        private static double ValueAt(JsRecord<List<double>> rows, double level, double column) =>
            rows.TryGetValue(JsNumber.ToJsString(level), out var row) && column < row.Count ? row[(int)column] : 0;

        private static TowerState TowerWith(params (string Id, string Type, double Level, double X)[] units)
        {
            var heat = new HeatMaps();
            AddRow(heat.Noise, 3, 0, 200, 10);
            AddRow(heat.Dirt, 3, 0, 200, 2);
            var state = new TowerState { Step = 6, NextId = 100, Heat = heat };
            foreach (var unit in units) state.Units.Set(unit.Id, Units.NewUnit(unit.Id, unit.Type, unit.X, unit.Level));
            return state;
        }

        [Fact(DisplayName = "halve the stress felt in their cells and fade back to full over their radius")]
        public void HalvesStress()
        {
            var tower = TowerWith(("u1", "garden", 3, 50));
            // The TS test also reads cellStressPerMinute (Task 8: lobbies); only the calm factor is checked here.
            Assert.Equal(0.5, ComfortUnits.CalmAt(tower, 3, 55));
            // garden is 12 wide: columns 50 to 61; its calm reaches 8 more columns on each side
            var cells = Balance.ComfortAura["garden"].Cells;
            CloseTo(0.5 + 0.5 * (1 / (cells + 1)), ComfortUnits.CalmAt(tower, 3, 62));
            Assert.True(ComfortUnits.CalmAt(tower, 3, 61 + cells) < 1);
            Assert.Equal(1, ComfortUnits.CalmAt(tower, 3, 62 + cells));
            Assert.Equal(1, ComfortUnits.CalmAt(tower, 3, 49 - cells));
            // other levels do not feel it
            Assert.Equal(1, ComfortUnits.CalmAt(tower, 4, 55));
            Assert.Equal(1, ComfortUnits.CalmAt(tower, 3, 150));
        }

        [Fact(DisplayName = "take the lower factor where two of them overlap")]
        public void TakeLowerFactor()
        {
            var tower = TowerWith(("u1", "garden", 3, 50), ("u2", "lounge", 3, 64));
            Assert.True(ComfortUnits.CalmAt(tower, 3, 63) < ComfortUnits.CalmAt(TowerWith(("u1", "garden", 3, 50)), 3, 63));
        }

        [Fact(DisplayName = "has a library take some noise out of its cells each minute")]
        public void LibraryTakesNoise()
        {
            var tower = TowerWith(("u1", "library", 3, 50));
            var noise = tower.Heat!.Noise;
            ComfortUnits.AbsorbNoise(tower, noise);
            CloseTo(10 * Balance.LibraryNoiseKeep, ValueAt(noise, 3, 55));
            Assert.True(ValueAt(noise, 3, 66) > 10 * Balance.LibraryNoiseKeep);
            Assert.True(ValueAt(noise, 3, 66) < 10);
            Assert.Equal(10, ValueAt(noise, 3, 150));
            // dirt is not touched
            Assert.Equal(2, ValueAt(tower.Heat!.Dirt, 3, 55));
        }

        [Fact(DisplayName = "does nothing in a tower with none of them")]
        public void DoesNothingWithout()
        {
            var tower = TowerWith(("u1", "office", 3, 50));
            var cells = ComfortUnits.BuildComfortCells(tower);
            Assert.Equal(0, cells.Calm.Count);
            Assert.Equal(0, cells.NoiseKeep.Count);
            var noise = tower.Heat!.Noise;
            ComfortUnits.AbsorbNoise(tower, noise);
            Assert.Equal(10, ValueAt(noise, 3, 55));
        }
    }
}
