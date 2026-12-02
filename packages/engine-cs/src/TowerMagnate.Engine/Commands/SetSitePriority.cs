using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/set-site-priority.ts.</summary>
    public static class SetSitePriority
    {
        /// <summary>Marks a construction site as a priority (or not): builders choose a priority site before the others.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var set = (SetSitePriorityCommand)command;
            if (set.UnitId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (!context.State.Sites.TryGetValue(set.UnitId, out var site)) return Structure.Reject(ErrorCodes.UnknownEntity);
            // Turning it off deletes the field, as TS does, so a site with no priority has none.
            site.Priority = set.Priority ? true : (bool?)null;
            return Structure.Accept();
        }
    }
}
