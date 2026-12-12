using System.Collections.Generic;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Collections PeopleViews.Collect clears and refills on every call, kept so a steady publish
    /// allocates nothing. One per thread that collects.
    /// </summary>
    public sealed class PeopleViewBuffers
    {
        /// <summary>Where each rider is, by person number.</summary>
        internal readonly Dictionary<double, RidePlace> Rides = new Dictionary<double, RidePlace>();
        /// <summary>Numbers of the units with someone asleep in bed.</summary>
        internal readonly HashSet<double> SleepingUnits = new HashSet<double>();

        /// <summary>What Grid.OccupantAt gives for every cell, by dense level index times the columns plus the column.</summary>
        readonly OccupantRef?[] cells = new OccupantRef?[LayoutSnapshot.LevelCount * WorldMap.Columns];
        object? cellsKey;
        object? cellsBuiltFor;

        /// <summary>The last stress steps seen in each slot and their level, as StressLevel is an exponential per call.</summary>
        double[] stressSeen = new double[0];
        byte[] stressLevelSeen = new byte[0];
        byte[] stressShadeSeen = new byte[0];

        bool[] asleep = new bool[0];
        readonly List<Shaft> shafts = new List<Shaft>();
        JsRecord<Shaft>? shaftsRecord;
        object? shaftsKey;

        internal struct RidePlace
        {
            public int ShaftX;
            public int CarLevel;
            public int RiderSlot;
            public uint CarKey;
            public byte ShaftType;
        }

        /// <summary>
        /// Lets Collect read occupants from a cell map built from the grid, rebuilt when `key`
        /// changes. The key must change whenever the grid's occupants do: the people builder passes
        /// the layout's rows, which are new on every layout build. Without a key every lookup reads
        /// the grid.
        /// </summary>
        public void UseCellMap(object key) => cellsKey = key;

        /// <summary>PeopleViews.StressLevel(steps), worked out again only when the slot's stress changed.</summary>
        internal byte StressLevelAt(int slot, double steps)
        {
            if (slot >= stressSeen.Length)
            {
                var size = System.Math.Max(256, stressSeen.Length);
                while (size <= slot) size *= 2;
                var seen = new double[size];
                System.Array.Copy(stressSeen, seen, stressSeen.Length);
                for (var index = stressSeen.Length; index < size; index++) seen[index] = double.NaN;
                System.Array.Resize(ref stressLevelSeen, size);
                System.Array.Resize(ref stressShadeSeen, size);
                stressSeen = seen;
            }
            // NaN never equals itself, so an unseen slot always computes.
            if (stressSeen[slot] == steps) return stressLevelSeen[slot];
            var level = PeopleViews.StressLevel(steps);
            stressSeen[slot] = steps;
            stressLevelSeen[slot] = level;
            stressShadeSeen[slot] = PeopleViews.StressShade(steps);
            return level;
        }

        /// <summary>PeopleViews.StressShade of the steps the last StressLevelAt of the slot saw.</summary>
        internal byte StressShadeAt(int slot) => stressShadeSeen[slot];

        /// <summary>An array of at least `count` entries for who is asleep, grown by doubling.</summary>
        internal bool[] AsleepBySlot(int count)
        {
            if (asleep.Length < count)
            {
                var size = System.Math.Max(256, asleep.Length);
                while (size < count) size *= 2;
                asleep = new bool[size];
            }
            return asleep;
        }

        /// <summary>
        /// The tower's shafts. With a cell map key they are listed again only when the key, the
        /// shaft record or its count changed (shafts change with the layout), so a steady collect
        /// makes no enumerator of the record.
        /// </summary>
        internal List<Shaft> ShaftsOf(TowerState state)
        {
            var record = state.Shafts;
            if (cellsKey == null || !ReferenceEquals(cellsKey, shaftsKey) || !ReferenceEquals(record, shaftsRecord) || record.Count != shafts.Count)
            {
                shafts.Clear();
                foreach (var shaft in record.Values) shafts.Add(shaft);
                shaftsKey = cellsKey;
                shaftsRecord = record;
            }
            return shafts;
        }

        /// <summary>Grid.OccupantAt for a whole level and column.</summary>
        internal OccupantRef? OccupantAt(GridState grid, int level, int column)
        {
            if (cellsKey == null || level == 0 || level < WorldMap.LowestLevel || level > WorldMap.HighestLevel || column < 0 || column >= WorldMap.Columns)
                return Grid.OccupantAt(grid, level, column);
            if (!ReferenceEquals(cellsKey, cellsBuiltFor)) BuildCells(grid);
            return cells[WorldMap.LevelIndex(level) * WorldMap.Columns + column];
        }

        /// <summary>
        /// Fills the cell map as Grid.OccupantAt reads the rows: in each cell the first unit or ruins
        /// span of the row's list that covers it, else the first stair or shaft span.
        /// </summary>
        void BuildCells(GridState grid)
        {
            System.Array.Clear(cells, 0, cells.Length);
            for (var level = WorldMap.LowestLevel; level <= WorldMap.HighestLevel; level++)
            {
                if (level == 0 || !grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row) || row == null) continue;
                var start = WorldMap.LevelIndex(level) * WorldMap.Columns;
                for (var overlays = 0; overlays < 2; overlays++)
                {
                    foreach (var span in row.Occupants)
                    {
                        if (Grid.IsOverlay(span.Occupant) != (overlays == 1)) continue;
                        var from = (int)System.Math.Max(0, System.Math.Ceiling(span.X0));
                        var to = (int)System.Math.Min(WorldMap.Columns - 1, System.Math.Floor(span.X1));
                        for (var column = from; column <= to; column++)
                        {
                            if (cells[start + column] == null) cells[start + column] = span.Occupant;
                        }
                    }
                }
            }
            cellsBuiltFor = cellsKey;
        }
    }
}
