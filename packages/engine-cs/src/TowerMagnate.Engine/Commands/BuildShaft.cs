using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/build-shaft.ts.</summary>
    public static class BuildShaft
    {
        private static bool IsLevelPair(double bottom, double top) =>
            Structure.IsInteger(bottom) && Structure.IsInteger(top) && bottom <= top;

        private static void Occupy(TowerState state, Shaft shaft)
        {
            var occupant = new ShaftOccupant { Id = shaft.Id };
            var x1 = shaft.X + Shafts.ShaftWidth(shaft.Type) - 1;
            foreach (var level in Shafts.ShaftLevels(shaft))
            {
                Grid.AddOccupant(state.Grid, level, shaft.X, x1, occupant);
            }
        }

        private static void Vacate(TowerState state, Shaft shaft)
        {
            var occupant = new ShaftOccupant { Id = shaft.Id };
            foreach (var level in Shafts.ShaftLevels(shaft))
            {
                Grid.RemoveOccupant(state.Grid, level, occupant);
            }
        }

        private static double ClampLevel(double level, ShaftRange range) => JsMath.Min(JsMath.Max(level, range.Bottom), range.Top);

        private static int ByLevel(double a, double b)
        {
            var difference = Levels.LevelToIndex(a) - Levels.LevelToIndex(b);
            return difference < 0 ? -1 : difference > 0 ? 1 : 0;
        }

        /// <summary>Elevators 9.3: new levels join the stops, levels outside the new range leave them.</summary>
        private static List<double> ResizedStops(Shaft shaft, ShaftRange previous, GridState grid)
        {
            var kept = shaft.Stops.Where(level => Shafts.IsInsideShaft(shaft, level));
            var added = Shafts.DefaultStops(shaft.Type, ShaftRange.Of(shaft), grid).Where(level => !Shafts.IsInsideShaft(previous, level));
            var stops = new List<double>(kept);
            stops.AddRange(added);
            JsArray.StableSort(stops, ByLevel);
            return stops;
        }

        /// <summary>The nearest stop to a level, the lower one on a tie.</summary>
        private static double NearestStop(List<double> stops, double level)
        {
            double Distance(double stop) => Math.Abs(Levels.LevelToIndex(stop) - Levels.LevelToIndex(level));
            var best = stops.Count > 0 ? stops[0] : level;
            foreach (var stop in stops)
            {
                if (Distance(stop) < Distance(best)) best = stop;
            }
            return best;
        }

        /// <summary>C-33 to C-40. Places the shaft with one idle car at the bottom level.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var build = (BuildShaftCommand)command;
            var x = build.X;
            var bottom = build.Bottom;
            var top = build.Top;
            if (build.ShaftType == null || Array.IndexOf(Shared.Units.ShaftTypes, build.ShaftType) < 0 || !Structure.IsInteger(x) || !IsLevelPair(bottom, top))
            {
                return Structure.Reject(ErrorCodes.InvalidCommand);
            }
            var state = context.State;
            var balanceError = Structure.NegativeBalanceError(state);
            if (balanceError != null) return Structure.Reject(balanceError);
            if (state.Shafts.Count >= Balance.TowerLimits["elevator-shafts"]) return Structure.Reject(ErrorCodes.LimitReached);
            var range = new ShaftRange(x, bottom, top);
            var rangeError = Shafts.ShaftRangeError(state, build.ShaftType, range, null);
            if (rangeError != null) return Structure.Reject(rangeError);

            var prices = Shafts.ShaftPrices(build.ShaftType);
            var cost = prices.Shaft + prices.Car;
            var paymentError = Structure.PayForConstruction(state, cost);
            if (paymentError != null) return Structure.Reject(paymentError);

            var shaft = new Shaft
            {
                Id = "s" + JsNumber.ToJsString(state.NextId),
                Type = build.ShaftType,
                X = x,
                Bottom = bottom,
                Top = top,
                Cars = new List<ElevatorCar> { Shafts.IdleCar(bottom, prices.Car, state.Step) },
                Stops = Shafts.DefaultStops(build.ShaftType, range, state.Grid),
                Schedule = Shafts.DefaultSchedule(),
                Queues = new JsRecord<StopQueues>(),
                Paid = prices.Shaft,
                PlacedAtStep = state.Step,
            };
            state.NextId += 1;
            state.Shafts.Set(shaft.Id, shaft);
            Occupy(state, shaft);
            return Structure.Accept(cost);
        }

        /// <summary>C-43 and C-44. Moves either end of the shaft for free; idle cars outside it move inside.</summary>
        public static CommandOutcome HandleResize(CommandContext context, Command command)
        {
            var resize = (ResizeShaftCommand)command;
            var bottom = resize.Bottom;
            var top = resize.Top;
            if (resize.ShaftId == null || !IsLevelPair(bottom, top)) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            var balanceError = Structure.NegativeBalanceError(state);
            if (balanceError != null) return Structure.Reject(balanceError);
            if (!state.Shafts.TryGetValue(resize.ShaftId, out var shaft)) return Structure.Reject(ErrorCodes.UnknownEntity);
            var range = new ShaftRange(shaft.X, bottom, top);
            var rangeError = Shafts.ShaftRangeError(state, shaft.Type, range, shaft.Id);
            if (rangeError != null) return Structure.Reject(rangeError);
            var strandsRiders = shaft.Cars.Exists(car => car.Riders.Count > 0 && !Shafts.IsInsideShaft(range, car.Level));
            if (strandsRiders) return Structure.Reject(ErrorCodes.ShaftInUse);

            var previous = ShaftRange.Of(shaft);
            Vacate(state, shaft);
            shaft.Bottom = bottom;
            shaft.Top = top;
            ConfigureShaft.ApplyStops(shaft, ResizedStops(shaft, previous, state.Grid));
            foreach (var car in shaft.Cars)
            {
                car.HomeLevel = NearestStop(shaft.Stops, car.HomeLevel);
                car.Level = ClampLevel(car.Level, range);
            }
            Occupy(state, shaft);
            return Structure.Accept();
        }
    }
}
