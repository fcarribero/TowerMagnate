using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Rows of 32-bit floats by level, in the order the levels were first added (a JS Map). The TS rows
    /// are `Float32Array`, so every stored value is rounded to a 32-bit float; that rounding is part
    /// of the result and is kept here, the only place the library uses `float`.
    /// </summary>
    public sealed class LevelRows
    {
        private readonly Dictionary<double, float[]> _rows = new Dictionary<double, float[]>();
        private readonly List<double> _order = new List<double>();

        public int Count => _rows.Count;

        /// <summary>The levels in insertion order.</summary>
        public IReadOnlyList<double> Levels => _order;

        public bool TryGetValue(double level, out float[] row) => _rows.TryGetValue(level, out row!);

        public float[] Get(double level) => _rows[level];

        internal void Add(double level, float[] row)
        {
            _rows[level] = row;
            _order.Add(level);
        }
    }

    /// <summary>
    /// The calm of the gardens, lounges and libraries of a tower (service-units 3), as a factor per cell:
    /// 1 where no such unit is near, less near one. Libraries also have a factor for the noise they take
    /// out of their cells each minute.
    /// </summary>
    public sealed class ComfortCells
    {
        public ComfortCells(LevelRows calm, LevelRows noiseKeep)
        {
            Calm = calm;
            NoiseKeep = noiseKeep;
        }

        /// <summary>Stress factor per cell, by level; a level with no comfort unit near has no row.</summary>
        public LevelRows Calm { get; }

        /// <summary>Share of the noise kept each minute, by level; only the levels of libraries.</summary>
        public LevelRows NoiseKeep { get; }
    }

    /// <summary>Port of comfort-units.ts.</summary>
    public static class ComfortUnits
    {
        private static readonly int Columns = (int)Levels.LastColumn + 1;
        private const double StepsPerMinuteValue = 6;

        /// <summary>A unit removed in a record that was already copied is caught within this many game minutes.</summary>
        private const double RefreshMinutes = 10;

        private static readonly ComfortCells None = new ComfortCells(new LevelRows(), new LevelRows());

        private static float[] RowOf(LevelRows rows, double level)
        {
            if (!rows.TryGetValue(level, out var row))
            {
                row = new float[Columns];
                for (var column = 0; column < row.Length; column++) row[column] = 1f;
                rows.Add(level, row);
            }
            return row;
        }

        private static void Lower(float[] row, double column, double value)
        {
            if (column < 0 || column > Levels.LastColumn) return;
            var index = (int)column;
            if (value < (double)row[index]) row[index] = (float)value;
        }

        /// <summary>
        /// Lowers `row` to `factor` from `from` to `to`, and on each side over `fade` columns to a factor that
        /// rises in a straight line back to 1. Where two units overlap the lower factor counts.
        /// </summary>
        private static void LowerWithFade(float[] row, double from, double to, double factor, double fade)
        {
            for (var column = from; column <= to; column++) Lower(row, column, factor);
            for (double d = 1; d <= fade; d++)
            {
                var value = factor + (1 - factor) * (d / (fade + 1));
                Lower(row, from - d, value);
                Lower(row, to + d, value);
            }
        }

        public static ComfortCells BuildComfortCells(TowerState state)
        {
            ComfortCells? cells = null;
            foreach (var unit in state.Units.Values)
            {
                if (!Balance.ComfortAura.TryGetValue(unit.Type, out var aura)) continue;
                if (cells == null) cells = new ComfortCells(new LevelRows(), new LevelRows());
                var last = unit.X + Balance.UnitCatalog[unit.Type].Width - 1;
                LowerWithFade(RowOf(cells.Calm, unit.Level), unit.X, last, aura.Calm, aura.Cells);
                if (unit.Type == "library")
                {
                    LowerWithFade(RowOf(cells.NoiseKeep, unit.Level), unit.X, last, Balance.LibraryNoiseKeep, aura.Cells);
                }
            }
            return cells ?? None;
        }

        private sealed class Memo
        {
            public Memo(double nextId, double minute, ComfortCells cells)
            {
                NextId = nextId;
                Minute = minute;
                Cells = cells;
            }

            public double NextId { get; }
            public double Minute { get; }
            public ComfortCells Cells { get; }
        }

        private static readonly ConditionalWeakTable<JsRecord<Unit>, Memo> Cache = new ConditionalWeakTable<JsRecord<Unit>, Memo>();

        /// <summary>
        /// The comfort cells of the tower. They are worked out again for a new units record, when a unit was
        /// added, and every few game minutes, which catches a unit demolished in a record already copied.
        /// </summary>
        public static ComfortCells ComfortCellsOf(TowerState state)
        {
            // A bare state made for a test may have no units at all.
            if (state.Units == null) return None;
            var minute = Math.Floor(state.Step / StepsPerMinuteValue);
            if (Cache.TryGetValue(state.Units, out var kept) &&
                kept.NextId == state.NextId &&
                minute >= kept.Minute &&
                minute - kept.Minute < RefreshMinutes)
            {
                return kept.Cells;
            }
            var cells = BuildComfortCells(state);
            Cache.Remove(state.Units);
            Cache.Add(state.Units, new Memo(state.NextId, minute, cells));
            return cells;
        }

        /// <summary>The factor on the stress felt in a cell: 1 unless a garden, lounge or library is near.</summary>
        public static double CalmAt(TowerState state, double level, double column)
        {
            var calm = ComfortCellsOf(state).Calm;
            if (calm.Count == 0) return 1;
            // A typed array read outside its range, or at a fractional index, is undefined: the factor is 1.
            if (calm.TryGetValue(level, out var row) && JsMath.IsInteger(column) && column >= 0 && column < row.Length)
            {
                return row[(int)column];
            }
            return 1;
        }

        /// <summary>Once a game minute each library takes a share of the noise out of the cells around it.</summary>
        public static void AbsorbNoise(TowerState state, JsRecord<List<double>> noise)
        {
            var noiseKeep = ComfortCellsOf(state).NoiseKeep;
            foreach (var level in noiseKeep.Levels)
            {
                var keep = noiseKeep.Get(level);
                if (!noise.TryGetValue(JsNumber.ToJsString(level), out var row)) continue;
                for (var column = 0; column < row.Count; column++)
                {
                    if (column >= keep.Length) continue;
                    double factor = keep[column];
                    if (factor < 1) row[column] = row[column] * factor;
                }
            }
        }
    }
}
