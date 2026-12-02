using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/configure-shaft.ts.</summary>
    public static class ConfigureShaft
    {
        /// <summary>ELEVATOR_MODES (engine.ts): the modes a band can run.</summary>
        private static readonly string[] ElevatorModes = { "normal", "expressUp", "expressDown" };

        private static bool IsBand(ShaftBand? band) =>
            band != null &&
            band.Mode != null && Array.IndexOf(ElevatorModes, band.Mode) >= 0 &&
            Array.IndexOf(Balance.DwellSecondsOptions, band.DwellSeconds) >= 0 &&
            Structure.IsInteger(band.ResponseDistance) &&
            band.ResponseDistance >= Balance.ResponseDistanceMin &&
            band.ResponseDistance <= Balance.ResponseDistanceMax;

        private static bool IsDay(List<ShaftBand>? value) =>
            value != null && value.Count == Balance.ElevatorBandStarts.Length && value.TrueForAll(IsBand);

        /// <summary>Elevators 5, in the order the errors are reported.</summary>
        private static string? SettingsError(Shaft shaft, List<double> stops, List<double> carHomes, ShaftSchedule schedule)
        {
            var outsideRange = stops.Exists(level => !Shafts.IsInsideShaft(shaft, level));
            var notExpress = shaft.Type == "express" && stops.Exists(level => !Shafts.IsExpressStop(level));
            if (notExpress) return ErrorCodes.ExpressStopNotAllowed;
            var homesAreStops = carHomes.TrueForAll(home => stops.Contains(home));
            var valid =
                !outsideRange &&
                stops.Count > 0 &&
                new HashSet<double>(stops).Count == stops.Count &&
                carHomes.Count == shaft.Cars.Count &&
                homesAreStops &&
                IsDay(schedule.Weekday) &&
                IsDay(schedule.Weekend);
            return valid ? null : ErrorCodes.InvalidSchedule;
        }

        private static bool IsLevelList(List<double>? value) => value != null && value.TrueForAll(Structure.IsInteger);

        /// <summary>Nearest enabled stop by floors; a tie goes to the stop ahead in the car's direction.</summary>
        private static double NearestStop(List<double> stops, double from, double ahead)
        {
            if (stops.Count == 0) throw new InvalidOperationException("Reduce of empty array with no initial value");
            double Distance(double level) => Math.Abs(Levels.LevelToIndex(level) - Levels.LevelToIndex(from));
            bool AheadOf(double level) => JsMath.Sign(Levels.LevelToIndex(level) - Levels.LevelToIndex(from)) == ahead;
            var best = stops[0];
            for (var index = 1; index < stops.Count; index++)
            {
                var level = stops[index];
                if (Distance(level) != Distance(best))
                {
                    best = Distance(level) < Distance(best) ? level : best;
                }
                else
                {
                    best = AheadOf(level) && !AheadOf(best) ? level : best;
                }
            }
            return best;
        }

        private static int ByLevel(double a, double b)
        {
            var difference = Levels.LevelToIndex(a) - Levels.LevelToIndex(b);
            return difference < 0 ? -1 : difference > 0 ? 1 : 0;
        }

        /// <summary>Elevators 9.1: calls at a disabled stop are gone and riders bound for it get the nearest stop.</summary>
        public static void ApplyStops(Shaft shaft, List<double> stops)
        {
            var disabled = shaft.Stops.Where(level => !stops.Contains(level)).ToList();
            var queues = new JsRecord<StopQueues>();
            foreach (var entry in shaft.Queues.Entries.ToList())
            {
                var level = double.Parse(entry.Key, CultureInfo.InvariantCulture);
                if (!disabled.Contains(level)) queues.Set(entry.Key, entry.Value);
            }
            shaft.Queues = queues;
            foreach (var car in shaft.Cars)
            {
                car.Assigned = car.Assigned.Where(call => stops.Contains(call.Level)).ToList();
                RedirectRiders(car, stops);
            }
            var sorted = new List<double>(stops);
            JsArray.StableSort(sorted, ByLevel);
            shaft.Stops = sorted;
        }

        private static void RedirectRiders(ElevatorCar car, List<double> stops)
        {
            double ahead = car.Direction == "down" ? -1 : 1;
            foreach (var trip in car.Trips)
            {
                if (!stops.Contains(trip.Destination)) trip.Destination = NearestStop(stops, trip.Destination, ahead);
            }
        }

        /// <summary>Elevators 5: replaces stops, car homes and the band schedule together. Free at any balance.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var configure = (ConfigureShaftCommand)command;
            var stops = configure.Stops;
            var carHomes = configure.CarHomes;
            var schedule = configure.Schedule;
            var shape = IsLevelList(stops) && IsLevelList(carHomes);
            if (configure.ShaftId == null || !shape || schedule == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (!context.State.Shafts.TryGetValue(configure.ShaftId, out var shaft)) return Structure.Reject(ErrorCodes.UnknownEntity);
            var error = SettingsError(shaft, stops, carHomes, schedule);
            if (error != null) return Structure.Reject(error);
            ApplyStops(shaft, stops);
            for (var index = 0; index < shaft.Cars.Count; index++) shaft.Cars[index].HomeLevel = carHomes[index];
            shaft.Schedule = new ShaftSchedule
            {
                Weekday = schedule.Weekday.Select(CopyBand).ToList(),
                Weekend = schedule.Weekend.Select(CopyBand).ToList(),
            };
            return Structure.Accept();
        }

        private static ShaftBand CopyBand(ShaftBand band) => new ShaftBand
        {
            Mode = band.Mode,
            DwellSeconds = band.DwellSeconds,
            ResponseDistance = band.ResponseDistance,
        };

        /// <summary>
        /// Switches a shaft off or back on. Off, no route uses it: people walking to it or waiting in its
        /// queues plan again (trek routing 8.4), the cars drop their pending calls and stand still, and
        /// riders already in a car finish their ride. Free at any balance.
        /// </summary>
        public static CommandOutcome HandleSetEnabled(CommandContext context, Command command)
        {
            var set = (SetShaftEnabledCommand)command;
            if (set.ShaftId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (!context.State.Shafts.TryGetValue(set.ShaftId, out var shaft)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (set.Enabled)
            {
                shaft.Disabled = null;
            }
            else
            {
                shaft.Disabled = true;
                shaft.Queues = new JsRecord<StopQueues>();
                foreach (var car in shaft.Cars) car.Assigned = new List<HallCall>();
            }
            return Structure.Accept();
        }
    }
}
