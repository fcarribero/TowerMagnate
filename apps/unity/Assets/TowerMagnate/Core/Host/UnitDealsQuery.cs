using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The deals of a few units, read on the simulation thread when the Topadora is about to ask about
    /// them: the weekly rent of each lease and the buyback price of each condo (its appraisal, which
    /// BuyBackCondo checks the price against, as demolishPlan.ts reads unit.rent and unit.appraisal).
    /// Asked on demand so the publish path pays nothing for it.
    /// </summary>
    public sealed class UnitDealsQuery : SimQuery<UnitDeals>
    {
        const string CondoType = "condo";

        readonly string[] unitIds;

        public UnitDealsQuery(IReadOnlyList<string> unitIds)
        {
            if (unitIds == null) throw new ArgumentNullException(nameof(unitIds));
            this.unitIds = new string[unitIds.Count];
            for (var i = 0; i < this.unitIds.Length; i++) this.unitIds[i] = unitIds[i];
        }

        internal override UnitDeals Run(TowerState state)
        {
            var deals = new UnitDeals();
            foreach (var id in unitIds)
            {
                if (id == null || !state.Units.TryGetValue(id, out var unit) || unit == null) continue;
                if (unit.Lease != null) deals.LeaseRents[id] = unit.Lease.Rent;
                if (unit.Type == CondoType) deals.BuyBackPrices[id] = unit.Appraisal;
            }
            return deals;
        }
    }

    /// <summary>The answer of a UnitDealsQuery. A unit it does not list has no lease, and a buyback of it offers 0.</summary>
    public sealed class UnitDeals : IUnitDeals
    {
        /// <summary>Unit id to the weekly rent of its lease.</summary>
        public readonly Dictionary<string, double> LeaseRents = new Dictionary<string, double>();
        /// <summary>Unit id to today's appraisal, for condos.</summary>
        public readonly Dictionary<string, double> BuyBackPrices = new Dictionary<string, double>();

        public bool TryLeaseRent(string unitId, out double weeklyRent)
        {
            weeklyRent = 0;
            return unitId != null && LeaseRents.TryGetValue(unitId, out weeklyRent);
        }

        public double BuyBackPrice(string unitId) =>
            unitId != null && BuyBackPrices.TryGetValue(unitId, out var price) ? price : 0;
    }
}
