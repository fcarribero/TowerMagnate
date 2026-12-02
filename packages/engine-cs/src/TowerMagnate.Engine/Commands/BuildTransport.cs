using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/build-transport.ts.</summary>
    public static class BuildTransport
    {
        private static readonly string[] TransportTypes = { "stairs", "escalator" };

        private static bool IsTransportPart(OccupantRef occupant, string part) =>
            occupant is TransportOccupant transport && transport.Part == part;

        private static bool HasStructureAcross(GridState grid, double level, double x0, double x1) =>
            Structure.ColumnsBetween(x0, x1).TrueForAll(x => Grid.StructureAt(grid, level, x) != null);

        /// <summary>
        /// C-28: floor, lobby, a unit or ruins. Stairs and escalators pass over the back layer. The landing
        /// of another transport can be stepped onto and built over. Another footprint or a shaft blocks it.
        /// </summary>
        private static string? FootprintError(GridState grid, double level, double x0, double x1)
        {
            var blocked = Grid.OverlappingOccupants(grid, level, x0, x1)
                .Any(span => Grid.IsOverlay(span.Occupant) && !IsTransportPart(span.Occupant, "landing"));
            if (blocked) return ErrorCodes.CellOccupied;
            return HasStructureAcross(grid, level, x0, x1) ? null : ErrorCodes.NoFloor;
        }

        /// <summary>C-29: structure on every landing cell, each free, in the back layer or the footprint of another transport.</summary>
        private static string? LandingError(GridState grid, double level, double x0, double x1)
        {
            var clear = Grid.OverlappingOccupants(grid, level, x0, x1)
                .All(span => !Grid.IsOverlay(span.Occupant) || IsTransportPart(span.Occupant, "footprint"));
            return clear && HasStructureAcross(grid, level, x0, x1) ? null : ErrorCodes.TransportLanding;
        }

        /// <summary>Footprint cells that were another transport's landing now belong to this footprint.</summary>
        private static void ClaimLandingCells(GridState grid, double level, double x0, double x1)
        {
            var claimed = Grid.OverlappingOccupants(grid, level, x0, x1)
                .Where(span => IsTransportPart(span.Occupant, "landing"))
                .Select(span => span.Occupant)
                .ToList();
            foreach (var occupant in claimed)
            {
                var landing = (TransportOccupant)occupant;
                var pieces = new List<ColumnSpan>();
                if (grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row))
                {
                    foreach (var span in row.Occupants)
                    {
                        if (span.Occupant is TransportOccupant other && other.Id == landing.Id && other.Part == "landing")
                        {
                            pieces.Add(new ColumnSpan { X0 = span.X0, X1 = span.X1 });
                        }
                    }
                }
                Grid.RemoveOccupant(grid, level, occupant);
                foreach (var piece in pieces)
                {
                    if (piece.X0 < x0) Grid.AddOccupant(grid, level, piece.X0, JsMath.Min(piece.X1, x0 - 1), occupant);
                    if (piece.X1 > x1) Grid.AddOccupant(grid, level, JsMath.Max(piece.X0, x1 + 1), piece.X1, occupant);
                }
            }
        }

        /// <summary>The landing cells that are not already the footprint of another transport.</summary>
        private static List<ColumnSpan> FreeLandingRuns(GridState grid, double level, double x0, double x1)
        {
            var taken = new HashSet<double>();
            foreach (var span in Grid.OverlappingOccupants(grid, level, x0, x1))
            {
                if (!Grid.IsOverlay(span.Occupant)) continue;
                foreach (var x in Structure.ColumnsBetween(JsMath.Max(span.X0, x0), JsMath.Min(span.X1, x1))) taken.Add(x);
            }
            var runs = new List<ColumnSpan>();
            foreach (var x in Structure.ColumnsBetween(x0, x1))
            {
                if (taken.Contains(x)) continue;
                var last = runs.Count > 0 ? runs[runs.Count - 1] : null;
                if (last != null && last.X1 + 1 == x) last.X1 = x;
                else runs.Add(new ColumnSpan { X0 = x, X1 = x });
            }
            return runs;
        }

        private static string? BoundsError(double level, double x0, double x1)
        {
            var error = Grid.LevelError(level);
            if (error != null) return error;
            return Levels.IsColumn(x0) && Levels.IsColumn(x1) && Levels.LevelAbove(level) != null ? null : ErrorCodes.OutOfBounds;
        }

        private static bool IsLimitReached(TowerState state) =>
            state.Transports.Count >= Balance.TowerLimits["stairs-and-escalators"];

        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var build = (BuildTransportCommand)command;
            var x = build.X;
            var level = build.Level;
            if (build.TransportType == null || Array.IndexOf(TransportTypes, build.TransportType) < 0 || !Structure.IsInteger(x) || !Structure.IsInteger(level))
            {
                return Structure.Reject(ErrorCodes.InvalidCommand);
            }
            var state = context.State;
            var balanceError = Structure.NegativeBalanceError(state);
            if (balanceError != null) return Structure.Reject(balanceError);
            if (IsLimitReached(state)) return Structure.Reject(ErrorCodes.LimitReached);

            var definition = Balance.UnitCatalog[build.TransportType];
            var x1 = x + definition.Width - 1;
            var outOfBounds = BoundsError(level, x, x1);
            if (outOfBounds != null) return Structure.Reject(outOfBounds);

            var grid = state.Grid;
            var landingLevel = Levels.LevelAbove(level)!.Value;
            var placementError = FootprintError(grid, level, x, x1) ?? LandingError(grid, landingLevel, x, x1);
            if (placementError != null) return Structure.Reject(placementError);
            var nearStairs = build.TransportType == "stairs" &&
                StairsSpacing.StairsTooClose(
                    state.Transports.Values.Where(other => other.Type == "stairs").Select(other => new StairsSpan(other.X, other.Level)).ToList(),
                    x,
                    definition.Width,
                    level);
            if (nearStairs) return Structure.Reject(ErrorCodes.StairsTooClose);

            var cost = definition.Cost is PerUnitCost perUnit ? perUnit.Amount : 0;
            var paymentError = Structure.PayForConstruction(state, cost);
            if (paymentError != null) return Structure.Reject(paymentError);

            var id = "t" + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            ClaimLandingCells(grid, level, x, x1);
            Grid.AddOccupant(grid, level, x, x1, new TransportOccupant { Id = id, Part = "footprint" });
            foreach (var run in FreeLandingRuns(grid, landingLevel, x, x1))
            {
                Grid.AddOccupant(grid, landingLevel, run.X0, run.X1, new TransportOccupant { Id = id, Part = "landing" });
            }
            state.Transports.Set(id, new Transport
            {
                Id = id,
                Type = build.TransportType,
                X = x,
                Level = level,
                Paid = cost,
                PlacedAtStep = state.Step,
            });
            return Structure.Accept(cost);
        }
    }
}
