using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/set-venue-hours.ts (`setVenueHours` and `setVenueEnabled`).</summary>
    public static class SetVenueHours
    {
        /// <summary>Sets a fast food's opening and closing hour; it takes effect from the next day's plan.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var set = (SetVenueHoursCommand)command;
            if (set.UnitId == null || !PeopleSchedules.IsValidVenueHours(new VenueHours { Open = set.Open, Close = set.Close }))
            {
                return Structure.Reject(ErrorCodes.InvalidCommand);
            }
            if (!context.State.Units.TryGetValue(set.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (unit.Type != "fast-food") return Structure.Reject(ErrorCodes.InvalidCommand);
            unit.Hours = new VenueHours { Open = set.Open, Close = set.Close };
            return Structure.Accept();
        }

        /// <summary>Turns a fast food on or off. The switch applies from the next 00:00 (venue-staff.ts).</summary>
        public static CommandOutcome HandleEnabled(CommandContext context, Command command)
        {
            var set = (SetVenueEnabledCommand)command;
            if (set.UnitId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (!context.State.Units.TryGetValue(set.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (unit.Type != "fast-food") return Structure.Reject(ErrorCodes.InvalidCommand);
            unit.Enabled = set.Enabled;
            return Structure.Accept();
        }
    }
}
