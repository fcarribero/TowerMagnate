using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/build-floor.ts.</summary>
    public static class BuildFloor
    {
        /// <summary>Cells of the run that would get new floor: no structure and nothing on them but a shaft.</summary>
        private static List<double> NewFloorColumns(GridState grid, double level, double x0, double x1)
        {
            var columns = new List<double>();
            foreach (var x in Structure.ColumnsBetween(x0, x1))
            {
                var occupant = Grid.OccupantAt(grid, level, x);
                if (Grid.StructureAt(grid, level, x) == null && (occupant == null || occupant.Kind == "shaft")) columns.Add(x);
            }
            return columns;
        }

        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var build = (BuildFloorCommand)command;
            var level = build.Level;
            var x0 = build.X0;
            var x1 = build.X1;
            if (!Structure.IsInteger(level) || !Structure.IsInteger(x0) || !Structure.IsInteger(x1) || x1 < x0)
            {
                return Structure.Reject(ErrorCodes.InvalidCommand);
            }
            var balanceError = Structure.NegativeBalanceError(context.State);
            if (balanceError != null) return Structure.Reject(balanceError);
            var boundsError = Grid.SpanError(level, x0, x1);
            if (boundsError != null) return Structure.Reject(boundsError);
            if (level == Balance.TowerLayout.MainLobbyFloor) return Structure.Reject(ErrorCodes.LobbyLevelOnly);
            if (level > Levels.CathedralBottomLevel) return Structure.Reject(ErrorCodes.CathedralLevelOnly);

            var grid = context.State.Grid;
            var columns = NewFloorColumns(grid, level, x0, x1);
            if (columns.Count == 0) return Structure.Reject(ErrorCodes.NothingToBuild);
            if (!columns.TrueForAll(x => Structure.IsSupported(grid, level, x))) return Structure.Reject(ErrorCodes.NoSupport);

            var paidPerCell = Structure.PricePerCell("floor");
            var cost = columns.Count * paidPerCell;
            var paymentError = Structure.PayForConstruction(context.State, cost);
            if (paymentError != null) return Structure.Reject(paymentError);

            foreach (var run in Structure.ColumnRuns(columns))
            {
                Grid.SetStructure(grid, level, run.X0, run.X1, "floor");
            }
            return Structure.Accept(cost);
        }
    }
}
