using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The cells a shaft would cover: columns x..x + width - 1 on levels bottom..top.</summary>
    public sealed class ShaftRange
    {
        public double X { get; set; }
        public double Bottom { get; set; }
        public double Top { get; set; }

        public ShaftRange() { }

        public ShaftRange(double x, double bottom, double top)
        {
            X = x;
            Bottom = bottom;
            Top = top;
        }

        public static ShaftRange Of(Shaft shaft) => new ShaftRange(shaft.X, shaft.Bottom, shaft.Top);
    }

    public sealed class ShaftPrices
    {
        public ShaftPrices(double shaft, double car)
        {
            Shaft = shaft;
            Car = car;
        }

        public double Shaft { get; }
        public double Car { get; }
    }

    /// <summary>
    /// Port of commands/shafts.ts, pulled forward from Task 11 because the transport graph and the
    /// shafts of the test tower builder need it.
    /// </summary>
    public static class Shafts
    {
        /// <summary>C-39: columns that must stay free of other shafts between two shafts sharing a level.</summary>
        public const double MinShaftGap = 8;

        private static readonly double HighestShaftLevel = Levels.CathedralBottomLevel;

        private static UnitDefinition ShaftDefinition(string type) =>
            Balance.UnitCatalog[Shared.Units.ShaftUnitTypes[type]];

        public static double ShaftWidth(string type) => ShaftDefinition(type).Width;

        public static ShaftPrices ShaftPrices(string type)
        {
            if (!(ShaftDefinition(type).Cost is ShaftCost cost))
            {
                throw new InvalidOperationException(type + " elevator is not priced as a shaft");
            }
            return new ShaftPrices(cost.ShaftAmount, cost.PerCarAmount);
        }

        public static double MaxCarsPerShaft(string type) => ShaftDefinition(type).Placement.MaxCarsPerShaft ?? 1;

        private static double? MaxSpan(string type) =>
            ShaftDefinition(type).Height is ShaftHeight height ? height.MaxFloorsServed : (double?)null;

        /// <summary>C-38: express cars stop only in basements, the main lobby and the sky lobbies.</summary>
        public static bool IsExpressStop(double level) =>
            Levels.IsBasement(level) ||
            level == Balance.TowerLayout.MainLobbyFloor ||
            Array.IndexOf(Balance.TowerLayout.SkyLobbyFloors, level) >= 0;

        public static bool IsInsideShaft(ShaftRange shaft, double level) =>
            Levels.IsLevel(level) && level >= shaft.Bottom && level <= shaft.Top;

        public static bool IsInsideShaft(Shaft shaft, double level) =>
            Levels.IsLevel(level) && level >= shaft.Bottom && level <= shaft.Top;

        /// <summary>Every level from bottom to top, skipping level 0.</summary>
        public static List<double> ShaftLevels(ShaftRange range) => ShaftLevels(range.Bottom, range.Top);

        public static List<double> ShaftLevels(Shaft shaft) => ShaftLevels(shaft.Bottom, shaft.Top);

        private static List<double> ShaftLevels(double bottom, double top)
        {
            var levels = new List<double>();
            for (double? level = bottom; level != null && level.Value <= top;)
            {
                levels.Add(level.Value);
                level = Levels.LevelAbove(level.Value);
            }
            return levels;
        }

        public static ElevatorCar IdleCar(double homeLevel, double paid, double placedAtStep) => new ElevatorCar
        {
            HomeLevel = homeLevel,
            Level = homeLevel,
            Riders = new List<string>(),
            Trips = new List<RiderTrip>(),
            Phase = "idle",
            Direction = "idle",
            PhaseStepsLeft = 0,
            Assigned = new List<HallCall>(),
            Paid = paid,
            PlacedAtStep = placedAtStep,
        };

        /// <summary>C-35: free, in the back layer, or already taken by the shaft being resized.</summary>
        private static bool IsFreeForShaft(GridState grid, double level, double x0, double x1, string? self)
        {
            foreach (var span in Grid.OverlappingOccupants(grid, level, x0, x1))
            {
                var occupant = span.Occupant;
                var ownCell = occupant is ShaftOccupant shaft && shaft.Id == self;
                if (Grid.IsOverlay(occupant) && !ownCell) return false;
            }
            return true;
        }

        private static bool SharesLevel(ShaftRange range, Shaft other) =>
            range.Bottom <= other.Top && other.Bottom <= range.Top;

        private static double ColumnGap(ShaftRange range, double width, Shaft other)
        {
            if (range.X < other.X) return other.X - (range.X + width);
            return range.X - (other.X + ShaftWidth(other.Type));
        }

        private static string? BoundsError(ShaftRange range, double width)
        {
            var error = Grid.LevelError(range.Bottom) ?? Grid.LevelError(range.Top);
            if (error != null) return error;
            if (range.Bottom < Levels.LowestBuildableLevel || range.Top > HighestShaftLevel) return "OUT_OF_BOUNDS";
            if (!Levels.IsColumn(range.X) || !Levels.IsColumn(range.X + width - 1)) return "OUT_OF_BOUNDS";
            return null;
        }

        /// <summary>
        /// C-34 to C-39 in check order for a shaft of this type over the range. `self` is the shaft being
        /// resized, whose own cells and spacing do not count; null for a new shaft.
        /// </summary>
        public static string? ShaftRangeError(TowerState state, string type, ShaftRange range, string? self)
        {
            var width = ShaftWidth(type);
            var outOfBounds = BoundsError(range, width);
            if (outOfBounds != null) return outOfBounds;

            if (type == "express" && !(IsExpressStop(range.Bottom) && IsExpressStop(range.Top)))
            {
                return "EXPRESS_STOP_NOT_ALLOWED";
            }

            var grid = state.Grid;
            var x1 = range.X + width - 1;
            var levels = ShaftLevels(range);
            foreach (var level in levels)
            {
                if (!IsFreeForShaft(grid, level, range.X, x1, self)) return "CELL_OCCUPIED";
            }
            // A resize may reach levels that have no floor yet; only a new shaft needs structure (C-34).
            if (self == null)
            {
                foreach (var level in levels)
                {
                    if (Grid.CellsWithoutStructure(grid, level, range.X, x1) > 0) return "NO_FLOOR";
                }
            }

            var span = MaxSpan(type);
            if (span != null && levels.Count > span.Value) return "SHAFT_TOO_TALL";

            foreach (var other in state.Shafts.Values)
            {
                if (other.Id != self && SharesLevel(range, other) && ColumnGap(range, width, other) < MinShaftGap)
                {
                    return "SHAFT_TOO_CLOSE";
                }
            }
            return null;
        }

        /// <summary>Whether every cell behind the shaft on `level` has structure.</summary>
        public static bool IsBacked(GridState grid, string type, ShaftRange range, double level) =>
            Grid.CellsWithoutStructure(grid, level, range.X, range.X + ShaftWidth(type) - 1) == 0;

        /// <summary>
        /// Elevators 5: every level of the range with structure behind it is a stop; an express shaft
        /// stops only at express levels. Levels without structure start disabled.
        /// </summary>
        public static List<double> DefaultStops(string type, ShaftRange range, GridState? grid = null)
        {
            var levels = new List<double>();
            foreach (var level in ShaftLevels(range))
            {
                if (grid == null || IsBacked(grid, type, range, level)) levels.Add(level);
            }
            return type == "express" ? levels.FindAll(IsExpressStop) : levels;
        }

        /// <summary>
        /// Enables the stop of every shaft level that has structure behind it after a command and had
        /// none before. Stops the player turned off on levels that were already built stay off.
        /// </summary>
        public static void EnableNewlyBackedStops(TowerState before, TowerState after)
        {
            foreach (var shaft in after.Shafts.Values)
            {
                var range = ShaftRange.Of(shaft);
                var added = new List<double>();
                foreach (var level in ShaftLevels(shaft))
                {
                    if ((shaft.Type != "express" || IsExpressStop(level)) &&
                        !shaft.Stops.Contains(level) &&
                        IsBacked(after.Grid, shaft.Type, range, level) &&
                        !IsBacked(before.Grid, shaft.Type, range, level))
                    {
                        added.Add(level);
                    }
                }
                if (added.Count > 0)
                {
                    var stops = new List<double>(shaft.Stops);
                    stops.AddRange(added);
                    JsArray.StableSort(stops, (a, b) => Compare(Levels.LevelToIndex(a) - Levels.LevelToIndex(b)));
                    shaft.Stops = stops;
                }
            }
        }

        private static int Compare(double difference) => difference < 0 ? -1 : difference > 0 ? 1 : 0;

        private static ShaftBand DefaultBand() => new ShaftBand
        {
            Mode = Balance.DefaultElevatorMode,
            DwellSeconds = Balance.DefaultDwellSeconds,
            ResponseDistance = Balance.DefaultResponseDistance,
        };

        private static List<ShaftBand> Bands()
        {
            var bands = new List<ShaftBand>(Balance.ElevatorBandStarts.Length);
            for (var index = 0; index < Balance.ElevatorBandStarts.Length; index++) bands.Add(DefaultBand());
            return bands;
        }

        /// <summary>Elevators 7.2: every band of both day types runs normal, 30 s dwell, response distance 5.</summary>
        public static ShaftSchedule DefaultSchedule() => new ShaftSchedule { Weekday = Bands(), Weekend = Bands() };
    }
}
