using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>Port of apps/web/src/render/flightMotion.ts: where a person on stairs or an escalator stands.</summary>
    public static class FlightMotion
    {
        /// <summary>
        /// Pixels of flat landing on each side of an escalator sprite; the climb takes the pixels
        /// between, one pixel up for each pixel along (`ESCALATOR_LANDING_PX` and `ESCALATOR_RISE_PX`).
        /// </summary>
        const double EscalatorLandingPx = 2 * Metrics.TileWidth;
        const double EscalatorRisePx = Metrics.FloorHeight;

        /// <summary>
        /// The span whose columns hold a person who stands on the flight at `levelIndex` (a dense
        /// index): the flight starting on that level going up, or on the level below going down. A
        /// column of slack on each side, as `findFlightSpan`.
        /// </summary>
        public static FlightSpan? FindSpan(IReadOnlyDictionary<int, FlightSpan[]> spansByLowerIndex, int levelIndex, bool up, double x)
        {
            var lower = up ? levelIndex : levelIndex - 1;
            if (!spansByLowerIndex.TryGetValue(lower, out var spans)) return null;
            foreach (var span in spans)
            {
                if (x >= span.X - 1 && x < span.X + span.Width + 1) return span;
            }
            return null;
        }

        /// <summary>
        /// Where a person is on a flight that rises from the bottom left to the top right
        /// (`flightPose`). Stairs are a steady climb over the flight's columns and one level. An
        /// escalator is flat over its first 2 columns, climbs over the middle ones and is flat over
        /// the last 2. Going down is the same line walked the other way. `progress` is 0 at the
        /// entry and 1 at the exit.
        /// </summary>
        public static FlightPose Pose(FlightSpan span, bool up, double progress)
        {
            var along = Math.Min(Math.Max(progress, 0), 1);
            var reach = span.Width - 1;
            if (up) return new FlightPose(span.X + along * reach, span.LowerIndex + Climbed(span, reach, along), false);
            return new FlightPose(span.X + (1 - along) * reach, span.LowerIndex + Climbed(span, reach, 1 - along), true);
        }

        /// <summary>
        /// The fraction of a floor climbed at `fraction` of the way along. For an escalator it is read
        /// at the feet, half a tile right of the person's x, so the feet stay on the drawn deck row.
        /// </summary>
        static double Climbed(FlightSpan span, int reach, double fraction)
        {
            if (!span.Escalator) return fraction;
            var feetPx = Metrics.TileWidth / 2.0 + fraction * reach * Metrics.TileWidth;
            var rise = Math.Min(Math.Max(feetPx - EscalatorLandingPx, 0), EscalatorRisePx);
            return rise / Metrics.FloorHeight;
        }
    }
}
