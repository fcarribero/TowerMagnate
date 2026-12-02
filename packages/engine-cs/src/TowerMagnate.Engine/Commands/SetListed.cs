using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/set-listed.ts.</summary>
    public static class SetListed
    {
        private static bool IsListable(string type) => type == "condo" || type == "office" || type == "retail-shop";

        /// <summary>
        /// Lists a condo, office or shop (built or still a site) on the market or takes it off. Prospects only take a listed unit.
        /// A rented unit that is unlisted keeps its tenant until the week ends, then the lease ends.
        /// A sold condo cannot change.
        /// </summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var set = (SetListedCommand)command;
            if (set.UnitId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (context.State.Sites.TryGetValue(set.UnitId, out var site))
            {
                if (!IsListable(site.Type)) return Structure.Reject(ErrorCodes.NotPriced);
                site.Listed = set.Listed;
                return Structure.Accept();
            }
            if (!context.State.Units.TryGetValue(set.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (!IsListable(unit.Type)) return Structure.Reject(ErrorCodes.NotPriced);
            if (unit.Type == "condo" && unit.Sale != null) return Structure.Reject(ErrorCodes.PriceLocked);
            unit.Listed = set.Listed;
            return Structure.Accept();
        }
    }
}
