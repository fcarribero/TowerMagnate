using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of the engine pricing.ts. The shared price tables are `Shared.Pricing`; inside namespace
    /// TowerMagnate.Engine the name `Pricing` is this class, so reach those through `Shared.Pricing`.
    /// </summary>
    public static class Pricing
    {
        /// <summary>Price over appraisal; 1 when the unit has no appraisal yet.</summary>
        public static double PriceRatio(Unit unit) => unit.Appraisal > 0 ? unit.Price / unit.Appraisal : 1;

        /// <summary>
        /// Where the four old price levels sit as a ratio of the unit type's "normal" price. A price at
        /// the appraisal of a base-priced tower has the ratio 1.
        /// </summary>
        public static double LevelRatio(string type, string level)
        {
            var table = Shared.Pricing.BasePriceTable(type);
            return table != null ? table.Of(level) / table.Normal : 1;
        }

        private static readonly string[] Ascending = { "minimum", "low", "normal", "high" };

        /// <summary>
        /// A value the old design gave to each price level, worked out for any price. It follows the
        /// four old values in a straight line between their ratios and stays flat beyond the ends, so
        /// the four old prices still give exactly the old values.
        /// </summary>
        public static double ByPriceRatio(string type, PriceTable values, double ratio)
        {
            var levels = Ascending;
            var first = levels[0];
            var last = levels[levels.Length - 1];
            if (ratio <= LevelRatio(type, first)) return values.Of(first);
            if (ratio >= LevelRatio(type, last)) return values.Of(last);
            for (var index = 1; index < levels.Length; index++)
            {
                var upper = levels[index];
                var lower = levels[index - 1];
                var to = LevelRatio(type, upper);
                var from = LevelRatio(type, lower);
                if (ratio <= to)
                {
                    var share = (ratio - from) / (to - from);
                    return values.Of(lower) + (values.Of(upper) - values.Of(lower)) * share;
                }
            }
            return values.Of(last);
        }
    }
}
