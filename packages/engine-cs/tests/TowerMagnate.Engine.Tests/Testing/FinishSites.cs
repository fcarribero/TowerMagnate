using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/finish-sites.ts.</summary>
    internal static class SiteFinisher
    {
        /// <summary>A copy of the tower where every construction site is finished, for tests that need the units.</summary>
        public static TowerState FinishSites(TowerState tower)
        {
            var ids = tower.Sites.Keys.ToList();
            if (ids.Count == 0) return tower;
            var copy = tower.Clone();
            foreach (var id in ids) Construction.CompleteSite(copy, id);
            return copy;
        }
    }
}
