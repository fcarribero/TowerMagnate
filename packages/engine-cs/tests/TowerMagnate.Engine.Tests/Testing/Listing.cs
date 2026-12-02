using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/listing.ts.</summary>
    internal static class Listing
    {
        private static bool IsListable(string type) => type == "condo" || type == "office" || type == "retail-shop";

        /// <summary>
        /// Commands that put every unlisted condo, office and shop (sites included) on the market. A new
        /// unit starts unlisted, so scripted towers and bots send these to get tenants and buyers.
        /// </summary>
        public static List<Command> ListingCommands(TowerState state)
        {
            var commands = new List<Command>();
            foreach (var site in state.Sites.Values)
            {
                if (IsListable(site.Type) && site.Listed != true)
                {
                    commands.Add(new SetListedCommand { UnitId = site.Id, Listed = true });
                }
            }
            foreach (var unit in state.Units.Values)
            {
                if (IsListable(unit.Type) && !unit.Listed && unit.Sale == null)
                {
                    commands.Add(new SetListedCommand { UnitId = unit.Id, Listed = true });
                }
            }
            return commands;
        }
    }
}
