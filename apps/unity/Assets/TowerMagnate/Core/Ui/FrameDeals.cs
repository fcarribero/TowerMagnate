using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The Topadora's IUnitDeals on the main thread: answers from the DealsBlock of the newest
    /// running frame, which UiStateRefresher fills on the simulation thread. Without a running frame
    /// no unit counts as rented and a buyback offers 0.
    /// </summary>
    public sealed class FrameDeals : IUnitDeals
    {
        readonly Func<RenderFrame?> frame;

        /// <param name="frame">The newest taken frame, or null; frames that are not Running are not read.</param>
        public FrameDeals(Func<RenderFrame?> frame)
        {
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
        }

        public bool TryLeaseRent(string unitId, out double weeklyRent)
        {
            weeklyRent = 0;
            var deals = Deals();
            return deals != null && unitId != null && deals.LeaseRents.TryGetValue(unitId, out weeklyRent);
        }

        public double BuyBackPrice(string unitId)
        {
            var deals = Deals();
            return deals != null && unitId != null && deals.BuyBackPrices.TryGetValue(unitId, out var price) ? price : 0;
        }

        DealsBlock? Deals()
        {
            var current = frame();
            return current != null && current.Phase == HostPhase.Running ? current.Ui.Deals : null;
        }
    }
}
