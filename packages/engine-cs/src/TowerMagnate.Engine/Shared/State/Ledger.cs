using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>Whole dollars. `Income` sums the positive entries, `Expense` the negative ones.</summary>
    public class CategoryTotals
    {
        public double Income { get; set; }
        public double Expense { get; set; }
    }

    /// <summary>
    /// The tower's finances. A week is a TS `Record&lt;LedgerCategory, CategoryTotals&gt;`, kept as a
    /// record keyed by category name.
    /// </summary>
    public class Ledger
    {
        public JsRecord<CategoryTotals> CurrentWeek { get; set; } = new JsRecord<CategoryTotals>();
        public JsRecord<CategoryTotals> PreviousWeek { get; set; } = new JsRecord<CategoryTotals>();
        /// <summary>Every category together since the last 00:00; missing in older saves.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public CategoryTotals? Today { get; set; }
        /// <summary>`Today` as it stood at the last 00:00; missing until the first day ends.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public CategoryTotals? Yesterday { get; set; }
    }

    /// <summary>One unit's share of the ledger: only the categories it has moved money in.</summary>
    public class UnitLedger
    {
        public JsRecord<CategoryTotals> CurrentWeek { get; set; } = new JsRecord<CategoryTotals>();
        public JsRecord<CategoryTotals> PreviousWeek { get; set; } = new JsRecord<CategoryTotals>();
    }
}
