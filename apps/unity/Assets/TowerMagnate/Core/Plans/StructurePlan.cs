using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of structurePlan.ts: everything drawn in one level row, from the row marks around it. The
    /// source is read by dense level index; PlanRow converts its level once and every neighbor is the
    /// adjacent index.
    /// </summary>
    public static class StructurePlan
    {
        public const int EdgeWidth = 5;
        public const int SlabHeight = Metrics.SlabHeight;
        /// <summary>Height of the bottom edge of a wall picture over the lobby floor, above the wainscot.</summary>
        public const int PictureBottomAboveFloor = 15;
        /// <summary>Width in tiles of the door sprite at each end of the main lobby.</summary>
        public const int DoorTiles = 2;
        public const int RoofHeight = 6;
        /// <summary>How far the exterior wall rises above the roof, about the waist of a person.</summary>
        public const int ParapetHeight = 12;
        public const int ColumnEveryTiles = 4;
        public const int MaxLobbyHeight = 3;

        /// <summary>Prefix of the subjects that are sprites of the rooftop atlas.</summary>
        public const string RooftopSubjectPrefix = "rooftop/";
        /// <summary>Prefix of the subjects that are sprites of the lobby atlas.</summary>
        public const string LobbySubjectPrefix = "lobby/";

        internal const int SubwayLevel = -10;
        internal const int MainLobbyLevel = 1;
        const int TopIndex = 113;
        static readonly int MainLobbyIndex = WorldMap.LevelIndex(MainLobbyLevel);
        internal static readonly int[] SkyLobbyLevels = { 15, 30, 45, 60, 75, 90 };

        readonly struct Run
        {
            public readonly char Cell;
            public readonly int From;
            public readonly int To;

            public Run(char cell, int from, int to)
            {
                Cell = cell;
                From = from;
                To = to;
            }
        }

        /// <summary>The unbuilt soil of a basement level: one picture per level, soil-1 to soil-9, that blends into the next.</summary>
        public static string SoilSubject(int level) => "soil-" + Math.Min(Math.Max(-level, 1), 9);

        /// <summary>Everything drawn in one level row. Level 0 does not exist and gets nothing.</summary>
        public static List<StructurePiece> PlanRow(int level, StructureSource source)
        {
            if (level == 0 || level < WorldMap.LowestLevel || level > WorldMap.HighestLevel) return new List<StructurePiece>();
            var index = WorldMap.LevelIndex(level);
            if (level == SubwayLevel) return PlanSubwayTunnel();
            if (level < 0) return PlanBasement(level, RowAt(source, index), CoveredAt(source, index));
            return PlanAboveGround(level, index, source);
        }

        /// <summary>The levels whose drawing depends on this level's row: itself, the roof below it and the lobby under it.</summary>
        public static int[] LevelsAffectedBy(int level)
        {
            var affected = new List<int> { level };
            var below = level == 1 ? -1 : level - 1;
            // As structurePlan.ts: level 1's roof below is a basement and is not added.
            if (below >= WorldMap.LowestLevel && below > 0) Add(affected, below);
            if (level > MainLobbyLevel && level <= MainLobbyLevel + MaxLobbyHeight) Add(affected, MainLobbyLevel);
            if (level == MainLobbyLevel)
            {
                Add(affected, MainLobbyLevel + 1);
                Add(affected, MainLobbyLevel + 2);
            }
            return affected.ToArray();
        }

        static void Add(List<int> levels, int level)
        {
            if (!levels.Contains(level)) levels.Add(level);
        }

        static string? RowAt(StructureSource source, int index) => index < 0 || index > TopIndex ? null : source.Row(index);

        static string? CoveredAt(StructureSource source, int index) => index < 0 || index > TopIndex ? null : source.Covered?.Invoke(index);

        static List<StructurePiece> PlanSubwayTunnel()
        {
            var pieces = new List<StructurePiece> { new StructurePiece("subway-tunnel", 0, 0, Metrics.WorldWidth) };
            for (var column = ColumnEveryTiles; column < Metrics.TowerWidthTiles - 1; column += ColumnEveryTiles)
            {
                pieces.Add(new StructurePiece("subway-tunnel-lamp", column * Metrics.TileWidth, 0));
            }
            pieces.Add(new StructurePiece("subway-tunnel-edge-left", 0, 0));
            pieces.Add(new StructurePiece("subway-tunnel-edge-right", (Metrics.TowerWidthTiles - 1) * Metrics.TileWidth, 0));
            return pieces;
        }

        static List<StructurePiece> PlanBasement(int level, string? row, string? covered)
        {
            var pieces = new List<StructurePiece> { new StructurePiece(SoilSubject(level), 0, 0, Metrics.WorldWidth) };
            foreach (var run in BuiltRuns(row))
            {
                if (run.Cell == 'r') BareRun("ruins", run.From, run.To, null, pieces);
                else BareRun("basement", run.From, run.To, covered, pieces);
                pieces.Add(new StructurePiece("basement-edge-left", run.From * Metrics.TileWidth - EdgeWidth, 0));
                pieces.Add(new StructurePiece("basement-edge-right", (run.To + 1) * Metrics.TileWidth, 0));
            }
            return pieces;
        }

        static List<StructurePiece> PlanAboveGround(int level, int index, StructureSource source)
        {
            var row = DrawnRow(level, index, source);
            var pieces = new List<StructurePiece>();
            if (row == null) return pieces;
            var covered = CoveredAt(source, index);
            foreach (var run in BuiltRuns(row))
            {
                if (run.Cell == 'l') LobbyRun(level, run, source, pieces);
                else BareRun(run.Cell == 'r' ? "ruins" : "floor", run.From, run.To, run.Cell == 'r' ? null : covered, pieces);
            }
            var built = new bool[row.Length];
            for (var column = 0; column < row.Length; column++) built[column] = IsBuilt(row[column]);
            foreach (var run in RunsWhere(built))
            {
                pieces.Add(new StructurePiece("edge-left", run.from * Metrics.TileWidth - EdgeWidth, 0));
                pieces.Add(new StructurePiece("edge-right", (run.to + 1) * Metrics.TileWidth, 0));
            }
            Roofs(level, index, row, source, pieces);
            return pieces;
        }

        /// <summary>
        /// The row as this level draws it. The upper rows of a tall main lobby are drawn by the level 1
        /// sprite, so their lobby cells count as empty here. So do the cells under a rooftop unit: it is
        /// an open deck on the roof, with no walls, roof or roof props of the floor around it.
        /// </summary>
        static string? DrawnRow(int level, int index, StructureSource source)
        {
            var built = RowAt(source, index);
            var covered = CoveredAt(source, index);
            var row = built;
            if (built != null && covered != null && covered.IndexOf('o') >= 0)
            {
                var chars = built.ToCharArray();
                for (var column = 0; column < chars.Length; column++)
                {
                    if (column < covered.Length && covered[column] == 'o') chars[column] = '.';
                }
                row = new string(chars);
            }
            var height = source.MainLobbyHeight ?? 1;
            if (row == null || level <= MainLobbyLevel || level >= MainLobbyLevel + height) return row;
            var lobbyRow = RowAt(source, MainLobbyIndex) ?? "";
            var drawn = row.ToCharArray();
            for (var column = 0; column < drawn.Length; column++)
            {
                if (drawn[column] == 'l' && column < lobbyRow.Length && lobbyRow[column] == 'l') drawn[column] = '.';
            }
            return new string(drawn);
        }

        static void LobbyRun(int level, Run run, StructureSource source, List<StructurePiece> pieces)
        {
            if (level == MainLobbyLevel)
            {
                var height = source.MainLobbyHeight ?? 1;
                pieces.Add(TiledRun("lobby-" + height + "-wall", run.From, run.To, Metrics.FloorHeight - height * Metrics.FloorHeight));
                LobbyDoors(run, pieces);
                LobbyProps(level, run, LobbyPlan.MainLobbyEndMarginTiles, null, pieces);
                LobbyPictures(level, run, LobbyPlan.MainLobbyEndMarginTiles, pieces);
                return;
            }
            if (Array.IndexOf(SkyLobbyLevels, level) >= 0)
            {
                pieces.Add(TiledRun("sky-lobby", run.From, run.To, 0));
                LobbyProps(level, run, null, LobbyPlan.SkyKinds, pieces);
                return;
            }
            pieces.Add(TiledRun("lobby-1-wall", run.From, run.To, 0));
            LobbyProps(level, run, null, null, pieces);
            LobbyPictures(level, run, null, pieces);
        }

        /// <summary>Props stand on the floor line of the bottom row, where the doors stand.</summary>
        static void LobbyProps(int level, Run run, int? endMargin, PropKind[]? kinds, List<StructurePiece> pieces)
        {
            foreach (var prop in LobbyPlan.Props(level, run.From, run.To, endMargin ?? LobbyPlan.DefaultEndMarginTiles, kinds))
            {
                pieces.Add(new StructurePiece(LobbySubjectPrefix + prop.Kind, prop.Column * Metrics.TileWidth, Metrics.FloorHeight - SlabHeight, null, true));
            }
        }

        /// <summary>Pictures hang on the wall with their bottom edge above the wainscot.</summary>
        static void LobbyPictures(int level, Run run, int? endMargin, List<StructurePiece> pieces)
        {
            foreach (var picture in LobbyPlan.Pictures(level, run.From, run.To, endMargin ?? LobbyPlan.DefaultEndMarginTiles))
            {
                pieces.Add(new StructurePiece(
                    LobbySubjectPrefix + picture.Kind,
                    picture.Column * Metrics.TileWidth,
                    Metrics.FloorHeight - SlabHeight - PictureBottomAboveFloor,
                    null,
                    true));
            }
        }

        /// <summary>A building door at each end of a main lobby run wide enough for two.</summary>
        static void LobbyDoors(Run run, List<StructurePiece> pieces)
        {
            if (run.To - run.From + 1 < 2 * DoorTiles + 2) return;
            var y = Metrics.FloorHeight - SlabHeight;
            pieces.Add(new StructurePiece("lobby-door-left", run.From * Metrics.TileWidth, y, null, true));
            pieces.Add(new StructurePiece("lobby-door-right", (run.To + 1 - DoorTiles) * Metrics.TileWidth, y, null, true));
        }

        /// <summary>A run without the cells that a unit covers; its sprite brings its own floor.</summary>
        static void BareRun(string subject, int from, int to, string? covered, List<StructurePiece> pieces)
        {
            if (covered == null)
            {
                pieces.Add(TiledRun(subject, from, to, 0));
                return;
            }
            var open = new bool[to - from + 1];
            for (var column = from; column <= to; column++) open[column - from] = column >= covered.Length || covered[column] != 'u';
            foreach (var piece in RunsWhere(open)) pieces.Add(TiledRun(subject, from + piece.from, from + piece.to, 0));
        }

        static StructurePiece TiledRun(string subject, int from, int to, int y) =>
            new StructurePiece(subject, from * Metrics.TileWidth, y, (to - from + 1) * Metrics.TileWidth);

        /// <summary>A parapet sits on every drawn column whose cell above is empty.</summary>
        static void Roofs(int level, int index, string row, StructureSource source, List<StructurePiece> pieces)
        {
            var topIndex = RoofIndexAbove(level, index, row, source);
            var above = RowAt(source, topIndex) ?? "";
            var exposed = new bool[row.Length];
            for (var column = 0; column < row.Length; column++) exposed[column] = IsBuilt(row[column]) && !IsBuilt(CellOr(above, column, '.'));
            // Zero for a normal roof; a tall main lobby puts it higher, so the roof of level 1 sits above its top row.
            var y = (index + 1 - topIndex) * Metrics.FloorHeight - RoofHeight;
            foreach (var run in RunsWhere(exposed))
            {
                pieces.Add(TiledRun("roof", run.from, run.to, y));
                pieces.Add(new StructurePiece("roof-left", run.from * Metrics.TileWidth - EdgeWidth, y));
                pieces.Add(new StructurePiece("roof-right", (run.to + 1) * Metrics.TileWidth, y));
                // Only an outer wall rises: where the row goes on past the run, a taller part stands there.
                if (!IsBuilt(CellOr(row, run.from - 1, '.')))
                {
                    pieces.Add(new StructurePiece("parapet-left", run.from * Metrics.TileWidth - EdgeWidth, y - ParapetHeight));
                }
                if (!IsBuilt(CellOr(row, run.to + 1, '.')))
                {
                    pieces.Add(new StructurePiece("parapet-right", (run.to + 1) * Metrics.TileWidth, y - ParapetHeight));
                }
            }
            RooftopProps(level, row, above, y, pieces);
        }

        /// <summary>Props stand on the parapet of every free roof span; ruins get none.</summary>
        static void RooftopProps(int level, string row, string above, int roofY, List<StructurePiece> pieces)
        {
            var free = new bool[row.Length];
            for (var column = 0; column < row.Length; column++)
            {
                free[column] = IsBuilt(row[column]) && row[column] != 'r' && !IsBuilt(CellOr(above, column, '.'));
            }
            foreach (var run in RunsWhere(free))
            {
                foreach (var prop in RooftopPlan.Props(level, run.from, run.to))
                {
                    pieces.Add(new StructurePiece(RooftopSubjectPrefix + prop.Kind, prop.Column * Metrics.TileWidth, roofY, null, true));
                }
            }
        }

        /// <summary>The dense index just above the drawn top of this row; a tall main lobby reaches higher. May be past the top level.</summary>
        static int RoofIndexAbove(int level, int index, string row, StructureSource source)
        {
            if (level == MainLobbyLevel && row.IndexOf('l') >= 0) return MainLobbyIndex + (source.MainLobbyHeight ?? 1);
            return index + 1;
        }

        static char CellOr(string row, int column, char fallback) => column >= 0 && column < row.Length ? row[column] : fallback;

        static bool IsBuilt(char cell) => cell != '.';

        static List<Run> BuiltRuns(string? row)
        {
            var runs = new List<Run>();
            if (row == null) return runs;
            var column = 0;
            while (column < row.Length)
            {
                var cell = row[column];
                var end = column;
                while (end + 1 < row.Length && row[end + 1] == cell) end++;
                if (IsBuilt(cell)) runs.Add(new Run(cell, column, end));
                column = end + 1;
            }
            return runs;
        }

        static List<(int from, int to)> RunsWhere(bool[] flags)
        {
            var runs = new List<(int from, int to)>();
            var start = -1;
            for (var column = 0; column <= flags.Length; column++)
            {
                var on = column < flags.Length && flags[column];
                if (on && start < 0)
                {
                    start = column;
                }
                else if (!on && start >= 0)
                {
                    runs.Add((start, column - 1));
                    start = -1;
                }
            }
            return runs;
        }
    }
}
