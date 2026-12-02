using System;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Port of ledger.ts constants. The class is not named Ledger because the state's `Ledger` class
    /// already has that name.
    /// </summary>
    public static class LedgerCategories
    {
        /// <summary>LEDGER_CATEGORIES: economy spec table 9.1, in the order the finance window lists them.</summary>
        public static readonly string[] All =
        {
            "rent",
            "hotel",
            "condoSales",
            "venues",
            "events",
            "construction",
            "upkeep",
            "condoBuybacks",
            "films",
            "parking",
        };

        public static bool IsLedgerCategory(string? value) => value != null && Array.IndexOf(All, value) >= 0;
    }
}
