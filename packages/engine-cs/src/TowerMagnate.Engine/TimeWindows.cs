using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of time-windows.ts.</summary>
    public static class TimeWindows
    {
        /// <summary>
        /// Draws a whole minute of the day from a weighted window (people spec 1.1): one draw for the
        /// part by weight, then one for the minute inside the part.
        /// </summary>
        public static double DrawMinuteFromWindow(RngState rng, IReadOnlyList<WindowPart> parts)
        {
            var part = DrawPart(rng, parts);
            return Rng.NextInt(rng, part.From, part.To - 1);
        }

        private static WindowPart DrawPart(RngState rng, IReadOnlyList<WindowPart> parts)
        {
            double totalWeight = 0;
            foreach (var part in parts) totalWeight += part.Weight;
            var remaining = Rng.NextInt(rng, 1, totalWeight);
            foreach (var part in parts)
            {
                remaining -= part.Weight;
                if (remaining <= 0) return part;
            }
            throw new ArgumentOutOfRangeException(nameof(parts), "A time window needs at least one part with weight");
        }
    }
}
