using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/rename-unit.ts.</summary>
    public static class RenameUnit
    {
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var rename = (RenameUnitCommand)command;
            if (rename.UnitId == null || rename.Name == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (!context.State.Units.TryGetValue(rename.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);

            unit.Name = Names.NormalizeName(rename.Name);
            return CommandOutcome.Accepted(0, 0, new List<EngineEvent>
            {
                new UnitRenamedEvent { UnitId = unit.Id, Name = unit.Name },
            });
        }
    }
}
