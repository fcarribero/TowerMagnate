using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/buy-upgrade.ts.</summary>
    public static class BuyUpgrade
    {
        /// <summary>
        /// Buys the next level of one upgrade for a built unit. The price is paid at once; the level is
        /// stored on the unit. A unit with no upgrade by that name, or one that is at its top level, is refused.
        /// </summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var buy = (BuyUpgradeCommand)command;
            if (buy.UnitId == null || buy.UpgradeId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            if (buy.UnitId.StartsWith("l", System.StringComparison.Ordinal)) return BuyLobbyUpgrade(context, buy);
            if (!context.State.Units.TryGetValue(buy.UnitId, out var unit)) return Structure.Reject(ErrorCodes.UnknownEntity);
            var definition = Balance.UpgradesOf(unit.Type).FirstOrDefault(item => item.Id == buy.UpgradeId);
            if (definition == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            double level = 0;
            unit.Upgrades?.TryGetValue(definition.Id, out level);
            if (level >= definition.MaxLevel) return Structure.Reject(ErrorCodes.InvalidCommand);
            var price = Balance.UpgradePrice(unit.Type, level);
            var paymentError = Structure.PayForConstruction(context.State, price);
            if (paymentError != null) return Structure.Reject(paymentError);
            var upgrades = new JsRecord<double>();
            if (unit.Upgrades != null)
            {
                foreach (var entry in unit.Upgrades.Entries.ToList()) upgrades.Set(entry.Key, entry.Value);
            }
            upgrades.Set(definition.Id, level + 1);
            unit.Upgrades = upgrades;
            // More guards come in on their shift from now on, not only from the next 00:00 roster check.
            if (unit.Type == "security" && definition.Id == "guards") Police.TopUpOffice(context.State, unit);
            return Structure.Accept(price);
        }

        /// <summary>A lobby upgrade: the lobby is named by its base level and first column, its price by its cells.</summary>
        private static CommandOutcome BuyLobbyUpgrade(CommandContext context, BuyUpgradeCommand buy)
        {
            var lobby = Lobbies.FindLobby(context.State.Grid, buy.UnitId);
            if (lobby == null) return Structure.Reject(ErrorCodes.UnknownEntity);
            var definition = Balance.UpgradesOf("lobby").FirstOrDefault(item => item.Id == buy.UpgradeId);
            if (definition == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            Lobbies.LobbyUpgradesOf(context.State, lobby).TryGetValue(definition.Id, out var level);
            if (level >= definition.MaxLevel) return Structure.Reject(ErrorCodes.InvalidCommand);
            var price = Balance.LobbyUpgradePrice(Lobbies.LobbyCells(lobby), level);
            var paymentError = Structure.PayForConstruction(context.State, price);
            if (paymentError != null) return Structure.Reject(paymentError);
            Lobbies.SetLobbyUpgrade(context.State, lobby, definition.Id, level + 1);
            return Structure.Accept(price);
        }
    }
}
