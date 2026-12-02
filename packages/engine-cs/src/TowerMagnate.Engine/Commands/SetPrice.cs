using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/set-price.ts.</summary>
    public static class SetPrice
    {
        /// <summary>
        /// Economy 3: free at any balance. Any whole price from priceBounds is allowed. Leases and
        /// check-ins read the price when they happen.
        /// </summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var set = (SetPriceCommand)command;
            if (set.UnitId == null || !JsMath.IsInteger(set.Price)) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            if (state.Sites.TryGetValue(set.UnitId, out var site))
            {
                if (!Shared.Pricing.IsPricedType(site.Type)) return Structure.Reject(ErrorCodes.NotPriced);
                var bounds = Shared.Pricing.PriceBounds(site.Type);
                if (set.Price < bounds.Min || set.Price > bounds.Max) return Structure.Reject(ErrorCodes.InvalidCommand);
                site.Price = set.Price;
                return Structure.Accept();
            }
            if (!state.Units.TryGetValue(set.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            // One price for every space (people spec 17.4): setting it on any space sets it on all of them.
            if (unit.Type == "parking-space")
            {
                if (set.Price > Balance.ParkingPriceMax) return Structure.Reject(ErrorCodes.InvalidCommand);
                state.Parking.Price = set.Price;
                return Structure.Accept();
            }
            if (!Shared.Pricing.IsPricedType(unit.Type)) return Structure.Reject(ErrorCodes.NotPriced);
            if (unit.Type == "condo" && unit.Sale != null) return Structure.Reject(ErrorCodes.PriceLocked);
            var (min, max) = Shared.Pricing.PriceBounds(unit.Type);
            if (set.Price < min || set.Price > max) return Structure.Reject(ErrorCodes.InvalidCommand);

            unit.Price = set.Price;
            return Structure.Accept();
        }
    }
}
