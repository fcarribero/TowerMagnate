using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of films.ts: the cinema's film age, its show cap, the changeFilm command and the film news.</summary>
    public static class Films
    {
        private static double DayOf(double step) => Math.Floor(step / Clock.StepsPerDay);

        /// <summary>Whole days since the cinema's film started, 0 on the start day; null for any other unit.</summary>
        public static double? FilmAgeDays(TowerState state, Unit unit)
        {
            if (unit.Type != "cinema" || unit.Venue == null) return null;
            var startStep = unit.Venue.FilmChangedAtStep ?? unit.PlacedAtStep;
            return DayOf(state.Step) - DayOf(startStep);
        }

        /// <summary>The most people a show admits for a film of this age.</summary>
        public static double CinemaShowCap(double ageDays)
        {
            var cap = Balance.CinemaShowCaps.Length > 0 ? Balance.CinemaShowCaps[0].Cap : 0;
            foreach (var band in Balance.CinemaShowCaps)
            {
                if (ageDays >= band.FromAgeDays) cap = band.Cap;
            }
            return cap;
        }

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

        private static bool AsksForNewFilm(double ageDays)
        {
            var overdueDays = ageDays - Balance.CinemaChangeFilmFromAgeDays;
            return overdueDays >= 0 && overdueDays % Balance.CinemaChangeFilmRepeatDays == 0;
        }

        public static readonly ScheduledHook FilmNewsHook = new ScheduledHook(
            "cinema-film-news",
            HookSchedule.EveryDay(8, 0),
            (context, _) =>
            {
                foreach (var unit in context.State.Units.Values)
                {
                    var age = FilmAgeDays(context.State, unit);
                    if (age != null && AsksForNewFilm(age.Value))
                    {
                        context.Events.AddRange(News.EmitNews(context.State, "news.cinemaChangeFilm", new NewsTarget { UnitId = unit.Id }));
                    }
                }
            });
    }
}
