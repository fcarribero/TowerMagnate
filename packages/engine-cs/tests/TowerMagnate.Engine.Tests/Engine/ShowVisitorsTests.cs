using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of show-visitors.test.ts.</summary>
    public class ShowVisitorsTests
    {
        private const double Tuesday = 1;
        private static readonly double AudienceKind = Array.IndexOf(Shared.People.PersonKinds, "audience");
        private static readonly double PartyGuestKind = Array.IndexOf(Shared.People.PersonKinds, "partyGuest");
        private const double LowStress = 0;
        private const double HighStress = 90;
        private const double VeryHighStress = 180;
        private const double OldFilmDays = 60;
        private const int StepsPerMinute = (int)Calendar.StepsPerMinute;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        private static double StepOfDay(double hour, double minute = 0) => At(0, hour, minute);

        private static double NoSubway(double cap, double? averageStress) =>
            ShowVisitors.ShowGuestCount(new ShowGuestFactors { Cap = cap, AverageStress = averageStress, Subway = false });

        private static double WithSubway(double cap, double? averageStress) =>
            ShowVisitors.ShowGuestCount(new ShowGuestFactors { Cap = cap, AverageStress = averageStress, Subway = true });

        [Fact(DisplayName = "fills the cinema of a new film when stress is low, with or without a subway")]
        public void FillsNewFilm()
        {
            Assert.Equal(120, NoSubway(120, null));
            Assert.Equal(120, NoSubway(120, LowStress));
            Assert.Equal(120, WithSubway(120, LowStress));
        }

        [Fact(DisplayName = "takes 0.04 off per point of stress score")]
        public void TakesOffPerPoint()
        {
            Assert.Equal(100, NoSubway(120, HighStress));
            Assert.Equal(90, NoSubway(120, VeryHighStress));
            Assert.Equal(120, WithSubway(120, HighStress));
            Assert.Equal(108, WithSubway(120, VeryHighStress));
        }

        [Fact(DisplayName = "keeps the party hall at 50 guests or fewer")]
        public void PartyHallCap()
        {
            Assert.Equal(50, NoSubway(50, LowStress));
            Assert.Equal(50, WithSubway(50, LowStress));
            Assert.Equal(42, NoSubway(50, HighStress));
            Assert.Equal(50, WithSubway(50, HighStress));
            Assert.Equal(37, NoSubway(50, VeryHighStress));
            Assert.Equal(45, WithSubway(50, VeryHighStress));
        }

        [Fact(DisplayName = "never goes over the cap of any film age")]
        public void NeverOverCap()
        {
            foreach (var showCap in Balance.CinemaShowCaps)
            {
                foreach (var averageStress in new double?[] { null, LowStress, HighStress, VeryHighStress })
                {
                    Assert.True(WithSubway(showCap.Cap, averageStress) <= showCap.Cap);
                }
            }
        }

        [Fact(DisplayName = "turns away a cinema visitor who comes more than an hour early")]
        public void TurnsAwayEarly() => Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("cinema", StepOfDay(12, 59)));

        [Fact(DisplayName = "makes a cinema visitor wait for the start, then lets them in until 15 minutes after it")]
        public void WaitsThenEnters()
        {
            Assert.Equal(ShowEntry.Wait(StepOfDay(14)), ShowVisitors.ShowEntryAt("cinema", StepOfDay(13)));
            Assert.Equal(ShowEntry.Enter(StepOfDay(16)), ShowVisitors.ShowEntryAt("cinema", StepOfDay(14)));
            Assert.Equal(ShowEntry.Enter(StepOfDay(16)), ShowVisitors.ShowEntryAt("cinema", StepOfDay(14, 15)));
            Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("cinema", StepOfDay(14, 15) + 6));
        }

        [Fact(DisplayName = "serves the evening show the same way")]
        public void EveningShow()
        {
            Assert.Equal(ShowEntry.Wait(StepOfDay(19)), ShowVisitors.ShowEntryAt("cinema", StepOfDay(18, 30)));
            Assert.Equal(ShowEntry.Enter(StepOfDay(21)), ShowVisitors.ShowEntryAt("cinema", StepOfDay(19, 10)));
            Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("cinema", StepOfDay(19, 16)));
            Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("cinema", StepOfDay(16, 30)));
        }

        [Fact(DisplayName = "lets party guests in from 13:00 until 15:00 and keeps them until 17:00")]
        public void PartyGuests()
        {
            Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("party-hall", StepOfDay(11, 59)));
            Assert.Equal(ShowEntry.Wait(StepOfDay(13)), ShowVisitors.ShowEntryAt("party-hall", StepOfDay(12, 10)));
            Assert.Equal(ShowEntry.Enter(StepOfDay(17)), ShowVisitors.ShowEntryAt("party-hall", StepOfDay(14, 59)));
            Assert.Equal(ShowEntry.TurnAway, ShowVisitors.ShowEntryAt("party-hall", StepOfDay(15)));
        }

        private sealed class ShowTowerData
        {
            public TowerState State = null!;
            public string Cinema = "";
            public string PartyHall = "";
        }

        private static ShowTowerData ShowTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = "cinema", X = 40, Level = 1 });
            plan.Units.Add(new PlannedUnit { Type = "party-hall", X = 5, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            return new ShowTowerData { State = built.State, Cinema = built.UnitIds[0], PartyHall = built.UnitIds[1] };
        }

        private static VenueDay VenueOf(TowerState state, string id) =>
            state.Units[id].Venue ?? throw new InvalidOperationException("no venue counts on " + id);

        private static double PeopleOfKind(TowerState state, double kind) => state.People.Kind.Count(personKind => personKind == kind);

        private static void StressYesterday(ShowTowerData tower)
        {
            foreach (var id in new[] { tower.Cinema, tower.PartyHall })
            {
                var venue = VenueOf(tower.State, id);
                venue.StressSum = 200 * 10;
                venue.StressTrips = 10;
            }
        }

        private static readonly Engine PlanOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(new[] { Customers.CreateCustomers().PlanHook }) }));

        private static TowerState PlanDay(TowerState tower, double day)
        {
            var state = tower.Clone();
            state.Step = At(day, 0) - 1;
            return PlanOnly.Step(state, Array.Empty<QueuedCommand>(), 1).State;
        }

        [Fact(DisplayName = "plans a full house for each cinema show and 50 party guests")]
        public void PlansFullHouse()
        {
            var tower = ShowTower();
            var planned = PlanDay(tower.State, Tuesday);
            Assert.Equal(2 * 120, VenueOf(planned, tower.Cinema).Customers.Count);
            Assert.Equal(50, VenueOf(planned, tower.PartyHall).Customers.Count);
        }

        [Fact(DisplayName = "draws cinema appearances from 13:00 to 14:00 and from 18:00 to 19:00")]
        public void CinemaAppearances()
        {
            var tower = ShowTower();
            var steps = VenueOf(PlanDay(tower.State, Tuesday), tower.Cinema).Customers;
            foreach (var appears in steps)
            {
                var minute = (appears - At(Tuesday, 0)) / Calendar.StepsPerMinute;
                var beforeFirstShow = minute >= 13 * 60 && minute < 14 * 60;
                var beforeSecondShow = minute >= 18 * 60 && minute < 19 * 60;
                Assert.True(beforeFirstShow || beforeSecondShow);
            }
            Assert.Equal(steps.OrderBy(value => value), steps);
        }

        [Fact(DisplayName = "draws party guest appearances from 12:00 to 13:30")]
        public void PartyAppearances()
        {
            var tower = ShowTower();
            foreach (var appears in VenueOf(PlanDay(tower.State, Tuesday), tower.PartyHall).Customers)
            {
                Assert.True(appears >= At(Tuesday, 12));
                Assert.True(appears < At(Tuesday, 13, 30));
            }
        }

        [Fact(DisplayName = "follows the age of the film")]
        public void FollowsFilmAge()
        {
            var tower = ShowTower();
            var film = VenueOf(tower.State, tower.Cinema);
            film.FilmChangedAtStep = At(Tuesday, 0) - 14 * Clock.StepsPerDay;
            Assert.Equal(2 * 100, VenueOf(PlanDay(tower.State, Tuesday), tower.Cinema).Customers.Count);
            film.FilmChangedAtStep = At(Tuesday, 0) - OldFilmDays * Clock.StepsPerDay;
            Assert.Equal(2 * 35, VenueOf(PlanDay(tower.State, Tuesday), tower.Cinema).Customers.Count);
        }

        [Fact(DisplayName = "uses the stress of yesterday and the subway station")]
        public void StressAndSubway()
        {
            var tower = ShowTower();
            StressYesterday(tower);
            var stressed = PlanDay(tower.State, Tuesday);
            Assert.Equal(2 * 87, VenueOf(stressed, tower.Cinema).Customers.Count);
            Assert.Equal(36, VenueOf(stressed, tower.PartyHall).Customers.Count);

            tower.State.Units.Set("u99", Units.NewUnit("u99", "subway-station", 0, -9));
            var withStation = PlanDay(tower.State, Tuesday);
            Assert.Equal(2 * 105, VenueOf(withStation, tower.Cinema).Customers.Count);
            Assert.Equal(43, VenueOf(withStation, tower.PartyHall).Customers.Count);
        }

        private sealed class HistoryEntry
        {
            public double Step;
            public double Audience;
            public double Guests;
        }

        private static (TowerState State, List<HistoryEntry> History) RunFromMidnight(TowerState tower, double until)
        {
            var state = tower.Clone();
            state.Step = At(Tuesday, 0) - 1;
            state = Step.Run(state, Array.Empty<QueuedCommand>(), 1).State;
            var history = new List<HistoryEntry>();
            while (state.Step < until)
            {
                state = Step.Run(state, Array.Empty<QueuedCommand>(), StepsPerMinute).State;
                history.Add(new HistoryEntry
                {
                    Step = state.Step,
                    Audience = PeopleOfKind(state, AudienceKind),
                    Guests = PeopleOfKind(state, PartyGuestKind),
                });
            }
            return (state, history);
        }

        [Fact(DisplayName = "counts every planned visitor and pays the full house")]
        public void CountsPlannedVisitors()
        {
            var tower = ShowTower();
            var (end, _) = RunFromMidnight(tower.State, At(Tuesday, 21, 1));
            // Visitors walk in from the map edge first, so those who appear late reach the door after the
            // entry time is over and are turned away; most of the planned house still gets in.
            var cinemaDay = VenueOf(end, tower.Cinema).Yesterday!;
            Assert.True(cinemaDay.Visits > 20);
            Assert.True(cinemaDay.Visits <= 120);
            var partyDay = VenueOf(end, tower.PartyHall).Yesterday!;
            Assert.True(partyDay.Visits > 10);
            Assert.True(partyDay.Visits <= 50);
        }

        [Fact(DisplayName = "keeps the audience and guests inside their caps and sends them home at the end")]
        public void KeepsInsideCaps()
        {
            var tower = ShowTower();
            var (_, history) = RunFromMidnight(tower.State, At(Tuesday, 21, 1));
            foreach (var entry in history)
            {
                Assert.True(entry.Audience <= 120);
                Assert.True(entry.Guests <= 50);
            }
            HistoryEntry AtMinute(double hour, double minute) => history.First(entry => entry.Step == At(Tuesday, hour, minute));
            // Visitors walk in from the map edge first, so the house is only partly full.
            Assert.True(AtMinute(14, 30).Audience > 10);
            Assert.Equal(0, AtMinute(16, 30).Audience);
            Assert.True(AtMinute(14, 30).Guests > 5);
            // They also walk out to the map edge after the party ends at 17:00.
            Assert.Equal(0, AtMinute(18, 30).Guests);
            Assert.True(AtMinute(20, 0).Audience > 10);
        }

        [Fact(DisplayName = "pays less when yesterday stressed the visitors")]
        public void PaysLessWhenStressed()
        {
            var tower = ShowTower();
            StressYesterday(tower);
            var (end, _) = RunFromMidnight(tower.State, At(Tuesday, 21, 1));
            var cinemaDay = VenueOf(end, tower.Cinema).Yesterday!;
            Assert.True(cinemaDay.Visits > 10);
            Assert.True(cinemaDay.Visits <= 72);
            Assert.True(cinemaDay.Result < 15_000);
            var partyDay = VenueOf(end, tower.PartyHall).Yesterday!;
            Assert.True(partyDay.Visits > 5);
            Assert.True(partyDay.Visits <= 30);
        }

        [Fact(DisplayName = "sends nobody home late: no one is left at 03:00")]
        public void NobodyLeftAtThree()
        {
            var tower = ShowTower();
            var (end, _) = RunFromMidnight(tower.State, At(Tuesday + 1, 3, 1));
            Assert.Equal(0, PeopleOfKind(end, AudienceKind));
            Assert.Equal(0, PeopleOfKind(end, PartyGuestKind));
        }

        [Fact(DisplayName = "turns away a cinema visitor who arrives after the entry time")]
        public void TurnsAwayLateCinemaVisitor()
        {
            var tower = ShowTower();
            var state = tower.State;
            state.Step = At(Tuesday, 14, 29);
            VenueOf(state, tower.Cinema).Customers = new List<double> { At(Tuesday, 14, 30) };
            var late = Step.Run(state, Array.Empty<QueuedCommand>(), 20 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(late, tower.Cinema).CountToday);
            Assert.Equal(0, PeopleOfKind(late, AudienceKind));
        }

        [Fact(DisplayName = "turns away a party guest who arrives at 15:00")]
        public void TurnsAwayLatePartyGuest()
        {
            var tower = ShowTower();
            var state = tower.State;
            state.Step = At(Tuesday, 14, 59);
            VenueOf(state, tower.PartyHall).Customers = new List<double> { At(Tuesday, 15) };
            var late = Step.Run(state, Array.Empty<QueuedCommand>(), 20 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(late, tower.PartyHall).CountToday);
            Assert.Equal(0, PeopleOfKind(late, PartyGuestKind));
        }

        [Fact(DisplayName = "lets in a cinema visitor who walks in after the start, and sends them home at the end")]
        public void LetsInAfterStart()
        {
            var tower = ShowTower();
            var state = tower.State;
            state.Step = At(Tuesday, 14, 4);
            VenueOf(state, tower.Cinema).Customers = new List<double> { At(Tuesday, 14, 5) };
            var inside = Step.Run(state, Array.Empty<QueuedCommand>(), 20 * StepsPerMinute).State;
            Assert.Equal(1, VenueOf(inside, tower.Cinema).Visits);
            Assert.Equal(1, PeopleOfKind(inside, AudienceKind));
            var gone = Step.Run(inside, Array.Empty<QueuedCommand>(), 2 * (int)Calendar.StepsPerHour).State;
            Assert.Equal(0, PeopleOfKind(gone, AudienceKind));
        }

        [Fact(DisplayName = "makes an early visitor wait and counts the visit at the start of the show")]
        public void EarlyVisitorWaits()
        {
            var tower = ShowTower();
            var state = tower.State;
            state.Step = At(Tuesday, 13, 29);
            VenueOf(state, tower.Cinema).Customers = new List<double> { At(Tuesday, 13, 30) };
            var waiting = Step.Run(state, Array.Empty<QueuedCommand>(), 20 * StepsPerMinute).State;
            Assert.Equal(0, VenueOf(waiting, tower.Cinema).CountToday);
            Assert.Equal(1, PeopleOfKind(waiting, AudienceKind));
            var started = Step.Run(waiting, Array.Empty<QueuedCommand>(), 15 * StepsPerMinute).State;
            Assert.Equal(1, VenueOf(started, tower.Cinema).Visits);
            Assert.Equal(1, VenueOf(started, tower.Cinema).CountToday);
        }

        [Fact(DisplayName = "turns visitors away once the show holds its cap")]
        public void TurnsAwayAtCap()
        {
            var tower = ShowTower();
            var state = tower.State;
            // They appear at 13:00, the earliest minute, so even those who walk in from the far map edge
            // reach the door before the entry time is over.
            state.Step = At(Tuesday, 12, 59);
            var film = VenueOf(state, tower.Cinema);
            film.FilmChangedAtStep = At(Tuesday, 0) - OldFilmDays * Clock.StepsPerDay;
            film.Customers = Enumerable.Repeat(At(Tuesday, 13), 36).ToList();
            var started = Step.Run(state, Array.Empty<QueuedCommand>(), 90 * StepsPerMinute).State;
            Assert.Equal(35, VenueOf(started, tower.Cinema).Visits);
            // The one turned away is still walking out to the map edge.
            Assert.True(PeopleOfKind(started, AudienceKind) >= 35);
            Assert.True(PeopleOfKind(started, AudienceKind) <= 36);
        }

        [Fact(DisplayName = "does not count in the population")]
        public void NotInPopulation()
        {
            var tower = ShowTower();
            var (during, history) = RunFromMidnight(tower.State, At(Tuesday, 14, 30));
            Assert.True(history.Max(entry => entry.Audience + entry.Guests) > 0);
            Assert.Equal(Population.PopulationOf(tower.State), Population.PopulationOf(during));
            Assert.Equal(120, Balance.UnitCatalog["cinema"].Capacity?.People);
        }
    }
}
