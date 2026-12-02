using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of films.ts. PARTIAL: only the `changeFilm` command handler, which Task 11 registers; the film
    /// age caps, the news hook and the rest come with Task 12.
    /// </summary>
    public static class Films
    {
        public static CommandOutcome ChangeFilm(CommandContext context, Command command)
        {
            var state = context.State;
            var change = (ChangeFilmCommand)command;
            if (change.UnitId == null) return CommandOutcome.Rejected(ErrorCodes.InvalidCommand);
            if (!state.Units.TryGetValue(change.UnitId, out var unit)) return CommandOutcome.Rejected(ErrorCodes.UnknownEntity);
            if (unit.Type != "cinema" || unit.Venue == null) return CommandOutcome.Rejected(ErrorCodes.NotACinema);
            if (state.Money < 0) return CommandOutcome.Rejected(ErrorCodes.NegativeBalance);
            if (state.Money < Balance.CinemaMovieChangeCost) return CommandOutcome.Rejected(ErrorCodes.InsufficientFunds);

            Money.ChargeMoney(state, "films", Balance.CinemaMovieChangeCost);
            unit.Venue.FilmChangedAtStep = state.Step;
            Money.RecordUnitMoney(state, unit.Id, "films", -Balance.CinemaMovieChangeCost);
            return Structure.Accept(Balance.CinemaMovieChangeCost);
        }
    }
}
