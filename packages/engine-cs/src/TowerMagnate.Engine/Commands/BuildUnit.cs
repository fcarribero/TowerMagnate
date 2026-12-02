using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/build-unit.ts.</summary>
    public static class BuildUnit
    {
        /// <summary>The cells a unit would cover: columns x0..x1 on every level, bottom level first.</summary>
        private sealed class Footprint
        {
            public double X0 { get; set; }
            public double X1 { get; set; }
            public double Bottom { get; set; }
            public double Top { get; set; }
            public List<double> Levels { get; set; } = new List<double>();
        }

        /// <summary>The unit types buildUnit takes: floors, lobbies and transport have their own commands.</summary>
        private static readonly string[] NotPlaceable =
        {
            "floor", "lobby", "stairs", "escalator", "standard-elevator", "service-elevator", "express-elevator",
        };

        /// <summary>PlaceableUnitTypeSchema.options: every unit type except the ones above, in catalog order.</summary>
        public static readonly string[] PlaceableUnitTypes =
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(Shared.Units.UnitTypes, type => Array.IndexOf(NotPlaceable, type) < 0));

        private static UnitDefinition? PlaceableDefinition(string? unitType)
        {
            if (unitType == null || Array.IndexOf(Shared.Units.UnitTypes, unitType) < 0 || Array.IndexOf(NotPlaceable, unitType) >= 0) return null;
            var definition = Balance.UnitCatalog[unitType];
            if (!(definition.Height is FixedHeight) || !(definition.Cost is PerUnitCost)) return null;
            return definition;
        }

        private static double FloorsOf(UnitDefinition definition) => definition.Height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;

        private static double UnitPrice(UnitDefinition definition) => definition.Cost is PerUnitCost perUnit ? perUnit.Amount : 0;

        /// <summary>C-01 and C-02 for the whole footprint: the footprint, or the error code.</summary>
        private static Footprint? FootprintFor(UnitDefinition definition, double x, double bottom, out string? error)
        {
            error = Grid.LevelError(bottom);
            if (error != null) return null;
            var x1 = x + definition.Width - 1;
            if (!Shared.Levels.IsColumn(x) || !Shared.Levels.IsColumn(x1))
            {
                error = ErrorCodes.OutOfBounds;
                return null;
            }

            var levels = new List<double> { bottom };
            var top = bottom;
            while (levels.Count < FloorsOf(definition))
            {
                var next = Shared.Levels.LevelAbove(top);
                if (next == null)
                {
                    error = ErrorCodes.OutOfBounds;
                    return null;
                }
                top = next.Value;
                levels.Add(top);
            }
            return new Footprint { X0 = x, X1 = x1, Bottom = bottom, Top = top, Levels = levels };
        }

        /// <summary>C-50 first, then C-06, C-07, C-08 and C-24 to C-26, in that order.</summary>
        private static string? ZoneError(string zone, Footprint footprint)
        {
            var bottom = footprint.Bottom;
            var top = footprint.Top;
            if (zone == "lowest-basement")
            {
                return bottom == Shared.Levels.LowestBuildableLevel ? null : ErrorCodes.SubwayPosition;
            }
            if (Shared.Levels.IsBasement(bottom) && !Shared.Levels.IsBasement(top)) return ErrorCodes.SpansGround;
            if (footprint.Levels.Contains(Balance.TowerLayout.MainLobbyFloor)) return ErrorCodes.LobbyLevelOnly;

            switch (zone)
            {
                case "above-ground":
                    if (Shared.Levels.IsBasement(bottom) || top > Shared.Levels.TopFloorLevel) return ErrorCodes.AboveGroundOnly;
                    break;
                case "basement":
                    if (!Shared.Levels.IsBasement(bottom)) return ErrorCodes.BasementOnly;
                    break;
                case "above-top-floor":
                    return bottom == Shared.Levels.CathedralBottomLevel ? null : ErrorCodes.CathedralPosition;
                case "rooftop":
                    if (Shared.Levels.IsBasement(bottom) || top > Shared.Levels.TopFloorLevel) return ErrorCodes.AboveGroundOnly;
                    break;
                case "any":
                case "lobby-floors":
                    break;
            }
            if (top >= Shared.Levels.CathedralBottomLevel) return ErrorCodes.CathedralLevelOnly;
            return null;
        }

        /// <summary>C-10: every cell must be free and not lobby.</summary>
        private static bool IsFootprintFree(GridState grid, Footprint footprint)
        {
            var x0 = footprint.X0;
            var x1 = footprint.X1;
            return footprint.Levels.TrueForAll(level =>
                Grid.IsBackSpanFree(grid, level, x0, x1) &&
                Structure.ColumnsBetween(x0, x1).TrueForAll(x => Grid.StructureAt(grid, level, x) != "lobby"));
        }

        /// <summary>C-05: above ground the bottom row rests on structure, a basement unit hangs from its top row.</summary>
        private static bool IsFootprintSupported(GridState grid, Footprint footprint)
        {
            var anchor = Shared.Levels.IsBasement(footprint.Bottom) ? footprint.Top : footprint.Bottom;
            return Structure.ColumnsBetween(footprint.X0, footprint.X1).TrueForAll(x => Structure.IsSupported(grid, anchor, x));
        }

        /// <summary>C-11: bottom-row cells with no structure get floor with the unit.</summary>
        private static List<double> AutoFloorColumns(GridState grid, Footprint footprint) =>
            Structure.ColumnsBetween(footprint.X0, footprint.X1).Where(x => !Structure.HasStructure(grid, footprint.Bottom, x)).ToList();

        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var build = (BuildUnitCommand)command;
            var x = build.X;
            var level = build.Level;
            var definition = PlaceableDefinition(build.UnitType);
            if (definition == null || !Structure.IsInteger(x) || !Structure.IsInteger(level)) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            var balanceError = Structure.NegativeBalanceError(state);
            if (balanceError != null) return Structure.Reject(balanceError);

            var lockError =
                UnitLimits.StarLockError(state, definition) ??
                UnitLimits.BombLockError(state, definition) ??
                UnitLimits.LimitError(state, definition);
            if (lockError != null) return Structure.Reject(lockError);

            var footprint = FootprintFor(definition, x, level, out var footprintError);
            if (footprint == null) return Structure.Reject(footprintError!);
            var zone = ZoneError(definition.Placement.Zone, footprint);
            if (zone != null) return Structure.Reject(zone);
            var grid = state.Grid;
            if (!IsFootprintFree(grid, footprint)) return Structure.Reject(ErrorCodes.CellOccupied);
            if (definition.Placement.Zone == "rooftop" && !Grid.IsOpenAbove(grid, footprint.Top, footprint.X0, footprint.X1))
            {
                return Structure.Reject(ErrorCodes.RooftopOnly);
            }
            if (!IsFootprintSupported(grid, footprint)) return Structure.Reject(ErrorCodes.NoSupport);

            var ruleError = BasementRules.BasementRuleError(state, definition.Type, x, level);
            if (ruleError != null) return Structure.Reject(ruleError);

            var newFloor = AutoFloorColumns(grid, footprint);
            var cost = UnitPrice(definition) + newFloor.Count * Structure.PricePerCell("floor");
            var paymentError = Structure.PayForConstruction(state, cost);
            if (paymentError != null) return Structure.Reject(paymentError);

            foreach (var run in Structure.ColumnRuns(newFloor)) Grid.SetStructure(grid, level, run.X0, run.X1, "floor");
            var id = "u" + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            foreach (var row in footprint.Levels) Grid.AddOccupant(grid, row, footprint.X0, footprint.X1, new UnitOccupant { Id = id });
            if (Construction.IsBuiltByCrew(definition.Type))
            {
                var site = new ConstructionSite
                {
                    Id = id,
                    Type = definition.Type,
                    X = x,
                    Level = level,
                    Paid = cost,
                    PlacedAtStep = state.Step,
                    Points = 0,
                };
                // The price is set once, at placement, so it does not follow the appraisal while the site is built.
                if (Shared.Pricing.IsPricedType(definition.Type)) site.Price = Appraisal.ComputeAppraisal(state, definition.Type);
                state.Sites.Set(id, site);
                return Structure.Accept(cost);
            }
            var built = Units.NewUnit(id, definition.Type, x, level);
            built.Paid = cost;
            built.PlacedAtStep = state.Step;
            // The look seed hashes the placement step, so it is set after the fields above.
            Units.WithLook(built);
            Appraisal.StartAtAppraisal(state, built);
            state.Units.Set(id, built);
            if (definition.Type == "security") People.AddPeopleForUnit(state, id);
            VenueStaff.AddCrew(state, id);
            return Structure.Accept(cost);
        }
    }
}
