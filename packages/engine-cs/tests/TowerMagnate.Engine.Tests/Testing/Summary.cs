using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class TowerSummary
    {
        public double Day { get; set; }
        public List<double> BuiltLevels { get; set; } = new List<double>();
        public List<string> UnitIds { get; set; } = new List<string>();
        public List<string> ShaftIds { get; set; } = new List<string>();
    }

    /// <summary>Port of testing/summary.ts.</summary>
    internal static class Summary
    {
        /// <summary>What a scenario usually asserts on, read from the state in a stable order.</summary>
        public static TowerSummary SummarizeTower(TowerState state)
        {
            var builtLevels = new List<double>();
            var unitIds = new List<string>();
            var shaftIds = new List<string>();
            foreach (var entry in state.Grid.Levels.Entries)
            {
                var row = entry.Value;
                if (row == null) continue;
                if (row.Structure.Count > 0) builtLevels.Add(double.Parse(entry.Key, CultureInfo.InvariantCulture));
                foreach (var span in row.Occupants)
                {
                    if (span.Occupant is UnitOccupant unit && !unitIds.Contains(unit.Id)) unitIds.Add(unit.Id);
                    if (span.Occupant is ShaftOccupant shaft && !shaftIds.Contains(shaft.Id)) shaftIds.Add(shaft.Id);
                }
            }
            JsArray.StableSort(builtLevels, (a, b) => Math.Sign(a - b));
            JsArray.StableSort(unitIds, ByIdNumber);
            JsArray.StableSort(shaftIds, ByIdNumber);
            return new TowerSummary
            {
                Day = Math.Floor(state.Step / Clock.StepsPerDay),
                BuiltLevels = builtLevels,
                UnitIds = unitIds,
                ShaftIds = shaftIds,
            };
        }

        private static int ByIdNumber(string a, string b) =>
            Math.Sign(double.Parse(a.Substring(1), CultureInfo.InvariantCulture) - double.Parse(b.Substring(1), CultureInfo.InvariantCulture));
    }
}
