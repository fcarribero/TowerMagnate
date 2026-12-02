using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of street.ts.</summary>
    public static class Street
    {
        /// <summary>The level of the main lobby, where the street meets the tower.</summary>
        public static readonly double StreetLevel = Balance.TowerLayout.MainLobbyFloor;

        /// <summary>The first and last column of the main lobby, or null while the tower has none.</summary>
        public static (double Left, double Right)? MainLobbyEnds(TowerState state)
        {
            double? left = null;
            double? right = null;
            if (state.Grid.Levels.TryGetValue(JsNumber.ToJsString(StreetLevel), out var row))
            {
                foreach (var span in row.Structure)
                {
                    if (span.Kind != "lobby") continue;
                    left = left == null ? span.X0 : JsMath.Min(left.Value, span.X0);
                    right = right == null ? span.X1 : JsMath.Max(right.Value, span.X1);
                }
            }
            return left == null || right == null ? ((double, double)?)null : (left.Value, right.Value);
        }

        /// <summary>The map edge on the ground level where people come in from and walk out to.</summary>
        public static double StreetColumn(bool onRight) => onRight ? Levels.LastColumn : 0;

        /// <summary>The place at the map edge where a person who comes in from the street first appears.</summary>
        public static (double Level, double Column) StreetPlace(bool onRight) => (StreetLevel, StreetColumn(onRight));

        /// <summary>The edge closest to a column.</summary>
        public static double NearestStreetColumn(double column) => column * 2 <= Levels.LastColumn ? 0 : Levels.LastColumn;

        /// <summary>
        /// The steps the longest walk from the map edge to a lobby end takes. Rules that give a time limit
        /// to people arriving from the street count from when they left the edge, so the walk is not
        /// held against them.
        /// </summary>
        public static double StreetWalkAllowance(TowerState state)
        {
            var ends = MainLobbyEnds(state);
            return ends == null ? 0 : JsMath.Max(ends.Value.Left, Levels.LastColumn - ends.Value.Right);
        }
    }
}
