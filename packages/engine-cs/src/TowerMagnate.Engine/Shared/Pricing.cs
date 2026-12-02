namespace TowerMagnate.Engine.Shared
{
    /// <summary>Port of pricing.ts. Unit types are plain strings.</summary>
    public static class Pricing
    {
        public const string BandLow = "low";
        public const string BandNormal = "normal";
        public const string BandHigh = "high";

        /// <summary>
        /// The old four-level price table of a unit type: weekly rent, condo sale price or nightly
        /// rate. Its "normal" value is the base the appraisal and the price bounds start from.
        /// </summary>
        public static PriceTable? BasePriceTable(string type)
        {
            if (type == "condo") return Balance.CondoSalePrice;
            if (Balance.WeeklyRent.TryGetValue(type, out var rent)) return rent;
            if (Balance.HotelNightlyPrice.TryGetValue(type, out var nightly)) return nightly;
            return null;
        }

        public static bool IsPricedType(string type) => BasePriceTable(type) != null;

        /// <summary>The base ("normal") price of a priced unit type; 0 for a type with no price.</summary>
        public static double BasePrice(string type) => BasePriceTable(type)?.Normal ?? 0;

        /// <summary>Old price level to money, for saves that stored a level.</summary>
        public static double PriceOfLevel(string type, string level) => BasePriceTable(type)?.Of(level) ?? 0;

        /// <summary>The cheapest and dearest whole price a player can set on a unit of this type.</summary>
        public static (double Min, double Max) PriceBounds(string type)
        {
            var baseAmount = BasePrice(type);
            return (
                JsMath.Max(1, JsMath.Round(baseAmount * Balance.PriceBoundsPercent.Min / 100)),
                JsMath.Round(baseAmount * Balance.PriceBoundsPercent.Max / 100));
        }

        /// <summary>The range an appraisal is clamped to for this unit type.</summary>
        public static (double Min, double Max) AppraisalBounds(string type)
        {
            var baseAmount = BasePrice(type);
            return (
                JsMath.Round(baseAmount * Balance.AppraisalRangePercent.Min / 100),
                JsMath.Round(baseAmount * Balance.AppraisalRangePercent.Max / 100));
        }

        /// <summary>Low below 95% of the appraisal, high above 105%, normal in between.</summary>
        public static string PriceBand(double price, double appraisal)
        {
            var margin = Balance.PriceBandMarginPercent / 100;
            if (price < appraisal * (1 - margin)) return BandLow;
            if (price > appraisal * (1 + margin)) return BandHigh;
            return BandNormal;
        }
    }
}
