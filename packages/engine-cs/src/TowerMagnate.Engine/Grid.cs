using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of grid.ts. Levels are plain numbers; the row of a level is stored under the key
    /// `String(level)`. The functions change the grid in place, as the TS ones do.
    /// </summary>
    public static class Grid
    {
        public static GridState CreateGrid() => new GridState();

        /// <summary>C-02: the subway tunnel level is reserved, anything else off the grid is out of bounds.</summary>
        public static string? LevelError(double level)
        {
            if (level == Levels.LowestLevel) return "LEVEL_RESERVED";
            if (!Levels.IsLevel(level)) return "OUT_OF_BOUNDS";
            return null;
        }

        /// <summary>C-01 and C-02 for a run of cells on one level.</summary>
        public static string? SpanError(double level, double x0, double x1)
        {
            var error = LevelError(level);
            if (error != null) return error;
            if (!Levels.IsColumn(x0) || !Levels.IsColumn(x1)) return "OUT_OF_BOUNDS";
            if (x0 > x1) return "INVALID_COMMAND";
            return null;
        }

        private static string Key(double level) => JsNumber.ToJsString(level);

        private static LevelRow? RowOf(GridState grid, double level) =>
            grid.Levels.TryGetValue(Key(level), out var row) ? row : null;

        public static string? StructureAt(GridState grid, double level, double x)
        {
            var row = RowOf(grid, level);
            if (row == null) return null;
            foreach (var candidate in row.Structure)
            {
                if (Covers(candidate, x)) return candidate.Kind;
            }
            return null;
        }

        public static double CellsWithoutStructure(GridState grid, double level, double x0, double x1)
        {
            double covered = 0;
            var row = RowOf(grid, level);
            if (row != null)
            {
                foreach (var span in row.Structure) covered += OverlapLength(span, x0, x1);
            }
            return x1 - x0 + 1 - covered;
        }

        public static void SetStructure(GridState grid, double level, double x0, double x1, string kind)
        {
            AssertSpan(level, x0, x1);
            var row = RowFor(grid, level);
            var kept = CutOut(row.Structure, x0, x1);
            kept.Add(new StructureSpan { Kind = kind, X0 = x0, X1 = x1 });
            JsArray.StableSort(kept, ByStartColumn);
            row.Structure = MergeAdjacent(kept);
        }

        public static void ClearStructure(GridState grid, double level, double x0, double x1)
        {
            AssertSpan(level, x0, x1);
            var row = RowOf(grid, level);
            if (row == null) return;
            row.Structure = CutOut(row.Structure, x0, x1);
            DropRowIfEmpty(grid, level);
        }

        /// <summary>
        /// The grid has two layers. The back layer holds units, lobbies and ruins. The front layer holds
        /// stairs, escalators and elevator shafts, which pass over the back layer. Things of the same layer
        /// never share a cell.
        /// </summary>
        public static bool IsOverlay(OccupantRef occupant) => occupant.Kind == "transport" || occupant.Kind == "shaft";

        /// <summary>What fills a cell: the back layer first (unit or ruins), then a stair or shaft over it.</summary>
        public static OccupantRef? OccupantAt(GridState grid, double level, double x)
        {
            var row = RowOf(grid, level);
            if (row == null) return null;
            OccupantSpan? first = null;
            foreach (var candidate in row.Occupants)
            {
                if (!Covers(candidate, x)) continue;
                if (first == null) first = candidate;
                if (!IsOverlay(candidate.Occupant)) return candidate.Occupant;
            }
            return first?.Occupant;
        }

        /// <summary>Every occupant on the level that shares at least one cell with x0..x1.</summary>
        public static List<OccupantSpan> OverlappingOccupants(GridState grid, double level, double x0, double x1)
        {
            var overlapping = new List<OccupantSpan>();
            var row = RowOf(grid, level);
            if (row == null) return overlapping;
            foreach (var span in row.Occupants)
            {
                if (span.X0 > x1) break;
                if (span.X1 >= x0) overlapping.Add(span);
            }
            return overlapping;
        }

        public static bool IsSpanFree(GridState grid, double level, double x0, double x1) =>
            OverlappingOccupants(grid, level, x0, x1).Count == 0;

        /// <summary>Whether the back layer (units, lobbies, ruins) is empty on x0..x1; stairs and shafts pass over it.</summary>
        public static bool IsBackSpanFree(GridState grid, double level, double x0, double x1)
        {
            foreach (var span in OverlappingOccupants(grid, level, x0, x1))
            {
                if (!IsOverlay(span.Occupant)) return false;
            }
            return true;
        }

        public static void AddOccupant(GridState grid, double level, double x0, double x1, OccupantRef occupant)
        {
            AssertSpan(level, x0, x1);
            var clashes = false;
            foreach (var span in OverlappingOccupants(grid, level, x0, x1))
            {
                if (IsOverlay(occupant) == IsOverlay(span.Occupant)) clashes = true;
            }
            if (clashes)
            {
                throw new InvalidOperationException("Cells " + JsNumber.ToJsString(x0) + ".." + JsNumber.ToJsString(x1) + " on level " + JsNumber.ToJsString(level) + " are already occupied");
            }
            var row = RowFor(grid, level);
            row.Occupants.Add(new OccupantSpan { X0 = x0, X1 = x1, Occupant = occupant });
            JsArray.StableSort(row.Occupants, ByStartColumn);
        }

        /// <summary>Removes every span of the occupant on the level and returns how many cells it freed.</summary>
        public static double RemoveOccupant(GridState grid, double level, OccupantRef occupant)
        {
            var row = RowOf(grid, level);
            if (row == null) return 0;
            double freed = 0;
            var kept = new List<OccupantSpan>();
            foreach (var span in row.Occupants)
            {
                if (!SameOccupant(span.Occupant, occupant))
                {
                    kept.Add(span);
                    continue;
                }
                freed += span.X1 - span.X0 + 1;
            }
            row.Occupants = kept;
            DropRowIfEmpty(grid, level);
            return freed;
        }

        /// <summary>Frees the single cell x on the level if ruins stand there; other ruins on the level stay.</summary>
        public static bool ClearRuinsAt(GridState grid, double level, double x)
        {
            var row = RowOf(grid, level);
            if (row == null) return false;
            // A shaft or stairs may cover the same cell, so look for the ruins span itself.
            OccupantSpan? span = null;
            foreach (var candidate in row.Occupants)
            {
                if (candidate.Occupant.Kind == "ruins" && Covers(candidate, x))
                {
                    span = candidate;
                    break;
                }
            }
            if (span == null) return false;
            var rest = new List<OccupantSpan>();
            foreach (var candidate in row.Occupants)
            {
                if (!ReferenceEquals(candidate, span)) rest.Add(candidate);
            }
            if (span.X0 < x) rest.Add(new OccupantSpan { X0 = span.X0, X1 = x - 1, Occupant = span.Occupant });
            if (span.X1 > x) rest.Add(new OccupantSpan { X0 = x + 1, X1 = span.X1, Occupant = span.Occupant });
            JsArray.StableSort(rest, ByStartColumn);
            row.Occupants = rest;
            DropRowIfEmpty(grid, level);
            return true;
        }

        private static string? OccupantId(OccupantRef occupant)
        {
            switch (occupant)
            {
                case UnitOccupant unit: return unit.Id;
                case TransportOccupant transport: return transport.Id;
                case ShaftOccupant shaft: return shaft.Id;
                default: return null;
            }
        }

        private static bool SameOccupant(OccupantRef a, OccupantRef b)
        {
            if (a.Kind == "ruins" || b.Kind == "ruins") return a.Kind == b.Kind;
            if (a.Kind != b.Kind || OccupantId(a) != OccupantId(b)) return false;
            if (a is TransportOccupant ta && b is TransportOccupant tb) return ta.Part == tb.Part;
            return true;
        }

        private static LevelRow RowFor(GridState grid, double level)
        {
            var row = RowOf(grid, level);
            if (row == null)
            {
                row = new LevelRow();
                grid.Levels.Set(Key(level), row);
            }
            return row;
        }

        private static void DropRowIfEmpty(GridState grid, double level)
        {
            var row = RowOf(grid, level);
            if (row != null && row.Structure.Count == 0 && row.Occupants.Count == 0)
            {
                grid.Levels.Remove(Key(level));
            }
        }

        /// <summary>Returns the spans with the cells x0..x1 removed, splitting any span that straddles them.</summary>
        private static List<StructureSpan> CutOut(List<StructureSpan> spans, double x0, double x1)
        {
            var kept = new List<StructureSpan>();
            foreach (var span in spans)
            {
                if (span.X1 < x0 || span.X0 > x1)
                {
                    kept.Add(span);
                    continue;
                }
                if (span.X0 < x0) kept.Add(new StructureSpan { Kind = span.Kind, X0 = span.X0, X1 = x0 - 1 });
                if (span.X1 > x1) kept.Add(new StructureSpan { Kind = span.Kind, X0 = x1 + 1, X1 = span.X1 });
            }
            return kept;
        }

        private static List<StructureSpan> MergeAdjacent(List<StructureSpan> sorted)
        {
            var merged = new List<StructureSpan>();
            foreach (var span in sorted)
            {
                var last = merged.Count > 0 ? merged[merged.Count - 1] : null;
                if (last != null && last.Kind == span.Kind && last.X1 + 1 == span.X0)
                {
                    last.X1 = span.X1;
                }
                else
                {
                    merged.Add(new StructureSpan { Kind = span.Kind, X0 = span.X0, X1 = span.X1 });
                }
            }
            return merged;
        }

        private static bool Covers(ColumnSpan span, double x) => span.X0 <= x && x <= span.X1;

        private static double OverlapLength(ColumnSpan span, double x0, double x1) =>
            JsMath.Max(0, JsMath.Min(span.X1, x1) - JsMath.Max(span.X0, x0) + 1);

        private static int ByStartColumn(ColumnSpan a, ColumnSpan b)
        {
            var difference = a.X0 - b.X0;
            return difference < 0 ? -1 : difference > 0 ? 1 : 0;
        }

        private static void AssertSpan(double level, double x0, double x1)
        {
            var error = SpanError(level, x0, x1);
            if (error != null)
            {
                throw new ArgumentOutOfRangeException(nameof(level), "Cells " + JsNumber.ToJsString(x0) + ".." + JsNumber.ToJsString(x1) + " on level " + JsNumber.ToJsString(level) + " are not on the grid (" + error + ")");
            }
        }

        /// <summary>
        /// A rooftop unit sits on the top of the tower where it stands: nothing is built on the level above
        /// any of its columns, neither floor nor unit.
        /// </summary>
        public static bool IsOpenAbove(GridState grid, double level, double x0, double x1)
        {
            var above = level + 1;
            for (var x = x0; x <= x1; x++)
            {
                if (StructureAt(grid, above, x) != null || OccupantAt(grid, above, x) != null) return false;
            }
            return true;
        }
    }
}
