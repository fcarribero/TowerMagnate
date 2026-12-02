using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of routing/transport-graph.ts. Only `FloorIndex` so far, which the trip ledger needs; the
    /// graph itself comes with Task 9.
    /// </summary>
    public sealed partial class TransportGraph
    {
        /// <summary>Position counted in floors, with no level 0.</summary>
        public static double FloorIndex(double level) => Levels.IsBasement(level) ? level : level - 1;
    }
}
