using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of films.test.ts.</summary>
    public class FilmsTests
    {
        private static readonly Engine FilmEngine = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            new[] { Scheduler.CreateScheduler(new[] { Films.FilmNewsHook }) }));

        private static (TowerState Tower, string UnitId) TowerWith(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = type, X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds[0]);
        }

        private static Unit UnitOf(TowerState tower, string unitId) =>
            tower.Units.TryGetValue(unitId, out var unit) ? unit : throw new InvalidOperationException("Unit " + unitId + " is missing");

        private static VenueDay VenueOf(TowerState tower, string unitId) =>
            UnitOf(tower, unitId).Venue ?? throw new InvalidOperationException("Unit " + unitId + " keeps no venue counts");

        private static double CinemaAgeOf(TowerState tower, string unitId) =>
            Films.FilmAgeDays(tower, UnitOf(tower, unitId)) ?? throw new InvalidOperationException("Unit " + unitId + " is not a cinema");

        private static QueuedCommand ChangeFilmCommand(string unitId) =>
            new QueuedCommand { Id = "c1", Command = new ChangeFilmCommand { UnitId = unitId } };

        /// <summary>The days on which the cinema's film news is sent; only the step of the hook is simulated.</summary>
        private static List<double> NewsDays(TowerState tower, string unitId, int days)
        {
            var hookStepOfDay = 8 * Calendar.StepsPerHour;
            var newsDaysSeen = new List<double>();
            var state = tower;
            for (var day = 0; day < days; day++)
            {
                state.Step = day * Clock.StepsPerDay + hookStepOfDay - 1;
                var result = FilmEngine.Step(state, Array.Empty<QueuedCommand>(), 1);
                state = result.State;
                if (result.Events.Any(engineEvent => engineEvent is NewsEvent news && news.UnitId == unitId)) newsDaysSeen.Add(day);
            }
            return newsDaysSeen;
        }

        private static StepResult Run(TowerState tower, string unitId) =>
            FilmEngine.Step(tower, new[] { ChangeFilmCommand(unitId) }, 0);

        [Theory(DisplayName = "caps a film of %i days at %i")]
        [InlineData(0, 120)]
        [InlineData(13, 120)]
        [InlineData(14, 100)]
        [InlineData(27, 100)]
        [InlineData(28, 85)]
        [InlineData(41, 85)]
        [InlineData(42, 65)]
        [InlineData(55, 65)]
        [InlineData(56, 35)]
        [InlineData(200, 35)]
        public void CapsFilm(double age, double cap) => Assert.Equal(cap, Films.CinemaShowCap(age));

        [Fact(DisplayName = "starts at 0 on the day the cinema is placed and counts whole days")]
        public void StartsAtZero()
        {
            var (tower, unitId) = TowerWith("cinema");
            Assert.Equal(0, CinemaAgeOf(tower, unitId));
            tower.Step = Clock.StepsPerDay - 1;
            Assert.Equal(0, CinemaAgeOf(tower, unitId));
            tower.Step = Clock.StepsPerDay;
            Assert.Equal(1, CinemaAgeOf(tower, unitId));
        }

        [Fact(DisplayName = "is null for a unit that is not a cinema")]
        public void NullForOtherUnits()
        {
            var (tower, unitId) = TowerWith("office");
            Assert.Null(Films.FilmAgeDays(tower, UnitOf(tower, unitId)));
        }

        private static (TowerState Tower, string UnitId) ReadyCinema(double money, double day = 20)
        {
            var (tower, unitId) = TowerWith("cinema");
            tower.Money = money;
            tower.Step = day * Clock.StepsPerDay + 5;
            return (tower, unitId);
        }

        [Fact(DisplayName = "charges 300,000 under films and returns the age to 0")]
        public void ChargesAndResets()
        {
            var (tower, unitId) = ReadyCinema(1_000_000);
            Assert.Equal(100, Films.CinemaShowCap(CinemaAgeOf(tower, unitId)));
            var result = Run(tower, unitId);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(Balance.CinemaMovieChangeCost, result.Results[0].Cost);
            Assert.Equal(700_000, result.State.Money);
            Assert.Equal(-300_000, result.State.Ledger.CurrentWeek["films"].Expense);
            Assert.Equal(0, CinemaAgeOf(result.State, unitId));
            Assert.Equal(120, Films.CinemaShowCap(CinemaAgeOf(result.State, unitId)));
        }

        [Fact(DisplayName = "accepts a balance of exactly 300,000")]
        public void AcceptsExactBalance()
        {
            var (tower, unitId) = ReadyCinema(300_000);
            var result = Run(tower, unitId);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(0, result.State.Money);
        }

        [Fact(DisplayName = "refuses 299,999 with INSUFFICIENT_FUNDS and changes nothing")]
        public void RefusesShortBalance()
        {
            var (tower, unitId) = ReadyCinema(299_999);
            var result = Run(tower, unitId);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("INSUFFICIENT_FUNDS", result.Results[0].Error);
            Assert.Equal(299_999, result.State.Money);
            Assert.Equal(20, CinemaAgeOf(result.State, unitId));
        }

        [Fact(DisplayName = "refuses a negative balance with NEGATIVE_BALANCE")]
        public void RefusesNegativeBalance()
        {
            var (tower, unitId) = ReadyCinema(-1);
            var result = Run(tower, unitId);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("NEGATIVE_BALANCE", result.Results[0].Error);
        }

        [Fact(DisplayName = "refuses a unit that is not a cinema with NOT_A_CINEMA")]
        public void RefusesOtherUnit()
        {
            var (tower, unitId) = TowerWith("office");
            tower.Money = 1_000_000;
            var result = Run(tower, unitId);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("NOT_A_CINEMA", result.Results[0].Error);
        }

        [Fact(DisplayName = "refuses an unknown id with UNKNOWN_ENTITY")]
        public void RefusesUnknownId()
        {
            var (tower, _) = ReadyCinema(1_000_000);
            var result = Run(tower, "u999");
            Assert.False(result.Results[0].Ok);
            Assert.Equal("UNKNOWN_ENTITY", result.Results[0].Error);
        }

        [Fact(DisplayName = "does not touch the visits of a show that is running")]
        public void KeepsRunningVisits()
        {
            var (tower, unitId) = ReadyCinema(1_000_000);
            VenueOf(tower, unitId).Visits = 77;
            var result = Run(tower, unitId);
            Assert.Equal(77, result.State.Units[unitId].Venue!.Visits);
        }

        [Fact(DisplayName = "is sent on days 56, 63 and 70 of the same film and not on day 57")]
        public void NewsOnDays()
        {
            var (tower, unitId) = TowerWith("cinema");
            Assert.Equal(new double[] { 56, 63, 70 }, NewsDays(tower, unitId, 71));
        }

        [Fact(DisplayName = "restarts the count after a film change")]
        public void RestartsAfterChange()
        {
            var (tower, unitId) = TowerWith("cinema");
            VenueOf(tower, unitId).FilmChangedAtStep = 30 * Clock.StepsPerDay;
            Assert.Equal(new double[] { 86 }, NewsDays(tower, unitId, 90));
        }

        [Fact(DisplayName = "is not sent for other units")]
        public void NotForOtherUnits()
        {
            var (tower, unitId) = TowerWith("office");
            Assert.Empty(NewsDays(tower, unitId, 60));
        }
    }
}
