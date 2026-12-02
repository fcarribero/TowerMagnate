using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/buy-back-condo.ts.</summary>
    public static class BuyBackCondo
    {
        /// <summary>
        /// Buys an owned condo back from its owners at today's appraisal. The owners move out at once, the
        /// sale price is reset to that appraisal and the condo comes off the market, so it stays empty
        /// until it is listed again or demolished.
        /// </summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var buy = (BuyBackCondoCommand)command;
            if (buy.UnitId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            if (!state.Units.TryGetValue(buy.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (unit.Type != "condo" || unit.Sale == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            var price = unit.Appraisal;
            if (buy.Price != price) return Structure.Reject(ErrorCodes.PriceChanged);
            var fundsError = Money.ConstructionFundsError(state, price);
            if (fundsError != null) return Structure.Reject(fundsError);
            Money.ChargeMoney(state, "condoBuybacks", price);
            unit.Sale = null;
            unit.Evaluation = null;
            unit.Listed = false;
            unit.Price = price;
            People.RemovePeopleOfUnit(state, unit.Id);
            return Structure.Accept(price);
        }
    }
}
