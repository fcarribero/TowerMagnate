using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/build-lobby.ts.</summary>
    public static class BuildLobby
    {
        private static readonly double[] LobbyHeights = { 1, 2, 3 };
        public static readonly double[] SkyLobbyLevels = Balance.TowerLayout.SkyLobbyFloors;

        private static bool IsLobbyHeight(double value) => Array.IndexOf(LobbyHeights, value) >= 0;

        private static bool IsMainLobbyLevel(double level) => level == Balance.TowerLayout.MainLobbyFloor;

        private static bool IsLobbyLevel(double level) => IsMainLobbyLevel(level) || Array.IndexOf(SkyLobbyLevels, level) >= 0;

        /// <summary>The lobby level and the levels above it that a lobby of this height covers.</summary>
        public static List<double> LobbyRows(double level, double height)
        {
            var rows = new List<double> { level };
            double? row = level;
            while (rows.Count < height)
            {
                row = Levels.LevelAbove(row.Value);
                if (row == null) break;
                rows.Add(row.Value);
            }
            return rows;
        }

        public static double? HeightOnLevel(GridState grid, double level)
        {
            if (IsMainLobbyLevel(level)) return grid.MainLobbyHeight;
            return grid.SkyLobbyHeights.TryGetValue(JsNumber.ToJsString(level), out var height) ? height : (double?)null;
        }

        private static void RecordHeight(GridState grid, double level, double height)
        {
            if (IsMainLobbyLevel(level))
            {
                grid.MainLobbyHeight = height;
            }
            else
            {
                grid.SkyLobbyHeights.Set(JsNumber.ToJsString(level), height);
            }
        }

        private static ColumnSpan? MainLobbyExtent(GridState grid)
        {
            if (!grid.Levels.TryGetValue(JsNumber.ToJsString(Balance.TowerLayout.MainLobbyFloor), out var row)) return null;
            var lobbySpans = row.Structure.Where(span => span.Kind == "lobby").ToList();
            if (lobbySpans.Count == 0) return null;
            return new ColumnSpan { X0 = lobbySpans[0].X0, X1 = lobbySpans[lobbySpans.Count - 1].X1 };
        }

        /// <summary>C-19: a new main lobby run must touch or overlap the lobby already there.</summary>
        private static bool TouchesMainLobby(GridState grid, double x0, double x1)
        {
            var extent = MainLobbyExtent(grid);
            return extent == null || (x0 <= extent.X1 + 1 && x1 >= extent.X0 - 1);
        }

        /// <summary>C-18 and C-19, in the order of construction spec section 9.</summary>
        private static string? LobbyRuleError(GridState grid, double level, double height, double x0, double x1)
        {
            var existingHeight = HeightOnLevel(grid, level);
            if (existingHeight != null && existingHeight.Value != height) return ErrorCodes.LobbyHeightMismatch;
            if (IsMainLobbyLevel(level) && !TouchesMainLobby(grid, x0, x1)) return ErrorCodes.LobbyNotContiguous;
            return null;
        }

        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var build = (BuildLobbyCommand)command;
            var level = build.Level;
            var x0 = build.X0;
            var x1 = build.X1;
            var height = build.Height;
            if (!Structure.IsInteger(level) || !Structure.IsInteger(x0) || !Structure.IsInteger(x1) || x1 < x0 || !IsLobbyHeight(height))
            {
                return Structure.Reject(ErrorCodes.InvalidCommand);
            }
            var balanceError = Structure.NegativeBalanceError(context.State);
            if (balanceError != null) return Structure.Reject(balanceError);
            var boundsError = Grid.SpanError(level, x0, x1);
            if (boundsError != null) return Structure.Reject(boundsError);
            if (!IsLobbyLevel(level)) return Structure.Reject(ErrorCodes.LobbyFloorNotAllowed);

            var grid = context.State.Grid;
            var rows = LobbyRows(level, height);
            var columns = Structure.ColumnsBetween(x0, x1).Where(x => Grid.StructureAt(grid, level, x) != "lobby").ToList();
            var runs = Structure.ColumnRuns(columns);
            var occupied = runs.Any(run => rows.Any(row => !Grid.IsBackSpanFree(grid, row, run.X0, run.X1)));
            if (occupied) return Structure.Reject(ErrorCodes.CellOccupied);
            if (columns.Count == 0) return Structure.Reject(ErrorCodes.NothingToBuild);
            if (!columns.TrueForAll(x => Structure.IsSupported(grid, level, x))) return Structure.Reject(ErrorCodes.NoSupport);
            var ruleError = LobbyRuleError(grid, level, height, x0, x1);
            if (ruleError != null) return Structure.Reject(ruleError);

            var cost = columns.Count * rows.Count * Structure.PricePerCell("lobby");
            var paymentError = Structure.PayForConstruction(context.State, cost);
            if (paymentError != null) return Structure.Reject(paymentError);

            foreach (var row in rows)
            {
                foreach (var run in runs) Grid.SetStructure(grid, row, run.X0, run.X1, "lobby");
            }
            RecordHeight(grid, level, height);
            return Structure.Accept(cost);
        }
    }
}
