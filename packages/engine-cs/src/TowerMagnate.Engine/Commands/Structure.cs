using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of commands/structure.ts: the checks and the payment that the construction commands share,
    /// plus the two outcome helpers every handler uses.
    /// </summary>
    public static class Structure
    {
        /// <summary>An accepted outcome with no events.</summary>
        internal static CommandOutcome Accept(double cost = 0, double refund = 0) =>
            CommandOutcome.Accepted(cost, refund, new List<EngineEvent>());

        /// <summary>A rejected outcome with the error code.</summary>
        internal static CommandOutcome Reject(string error) => CommandOutcome.Rejected(error);

        /// <summary>Floor, lobby, or a cell covered by a unit (construction spec section 1).</summary>
        public static bool HasStructure(GridState grid, double level, double x) =>
            Grid.StructureAt(grid, level, x) != null || Grid.OccupantAt(grid, level, x)?.Kind == "unit";

        /// <summary>C-03 and C-04: above ground a cell rests on the one below, a basement hangs from the one above.</summary>
        public static bool IsSupported(GridState grid, double level, double x)
        {
            if (level == Balance.TowerLayout.MainLobbyFloor) return true;
            var neighbour = level > 0 ? Levels.LevelBelow(level) : Levels.LevelAbove(level);
            return neighbour != null && HasStructure(grid, neighbour.Value, x);
        }

        /// <summary>Groups sorted, distinct columns into runs of consecutive columns.</summary>
        public static List<ColumnSpan> ColumnRuns(IEnumerable<double> columns)
        {
            var runs = new List<ColumnSpan>();
            foreach (var x in columns)
            {
                var last = runs.Count > 0 ? runs[runs.Count - 1] : null;
                if (last != null && last.X1 + 1 == x)
                {
                    last.X1 = x;
                }
                else
                {
                    runs.Add(new ColumnSpan { X0 = x, X1 = x });
                }
            }
            return runs;
        }

        public static List<double> ColumnsBetween(double x0, double x1)
        {
            var columns = new List<double>();
            for (var x = x0; x <= x1; x++) columns.Add(x);
            return columns;
        }

        public static double PricePerCell(string unitType)
        {
            if (!(Balance.UnitCatalog[unitType].Cost is PerCellCost cost))
            {
                throw new InvalidOperationException(unitType + " is not priced per cell");
            }
            return cost.Amount;
        }

        public static bool IsInteger(double value) => JsMath.IsInteger(value);

        /// <summary>C-54: no construction at all while the balance is below zero.</summary>
        public static string? NegativeBalanceError(TowerState state) =>
            state.Money < 0 ? ErrorCodes.NegativeBalance : null;

        /// <summary>C-55: the last check of a construction command. Charges the cost when the balance covers it.</summary>
        public static string? PayForConstruction(TowerState state, double cost)
        {
            var fundsError = Money.ConstructionFundsError(state, cost);
            if (fundsError != null) return fundsError;
            Money.ChargeMoney(state, "construction", cost);
            return null;
        }
    }
}
