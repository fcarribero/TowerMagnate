using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of office-routine.test.ts.</summary>
    public class OfficeRoutineTests
    {
        private static readonly double[] Seeds = { 1, 2, 3, 4, 5 };

        internal sealed class Sighting
        {
            public double PersonId;
            public double Step;
            public double MinuteOfDay;
            public double Weekday;
            public OfficeRoutineData Routine = null!;
        }

        internal sealed class OfficeTower
        {
            public TowerState State = null!;
            public List<string> OfficeIds = new List<string>();
            public List<string> FastFoodIds = new List<string>();
        }

        internal static OfficeTower MakeOfficeTower(double seed, int offices, int fastFoods = 1)
        {
            const int officesPerFloor = 8;
            var fastFoodColumns = new double[] { 0, 16, 32, 48, 64 };
            var topFloor = 3 + Math.Ceiling((double)offices / officesPerFloor);
            var plan = new TowerPlan
            {
                Seed = seed,
                Lobby = (0, 79, null),
                Floors = { new PlannedFloors { From = 2, To = topFloor, X0 = 0, X1 = 79 } },
            };
            for (var index = 0; index < fastFoods; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 2, X = index < fastFoodColumns.Length ? fastFoodColumns[index] : 0 });
            }
            for (var index = 0; index < offices; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "office", Level = 3 + Math.Floor((double)index / officesPerFloor), X = (index % officesPerFloor) * 9 });
            }
            var built = TowerBuilder.BuildTower(plan);
            return new OfficeTower
            {
                State = built.State,
                FastFoodIds = built.UnitIds.Take(fastFoods).ToList(),
                OfficeIds = built.UnitIds.Skip(fastFoods).ToList(),
            };
        }

        private static void Populate(OfficeTower tower)
        {
            foreach (var officeId in tower.OfficeIds) People.AddPeopleForUnit(tower.State, officeId);
        }

        /// <summary>Records who has something due at each step, before the routine handles it.</summary>
        private static SimulationSystem Observer(List<Sighting> sightings) => context =>
        {
            var state = context.State;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.DueStep[slot] != state.Step) continue;
                var routine = OfficeRoutine.DecodeRoutine(slot < pool.Trip.Count ? pool.Trip[slot] : 0);
                if (routine == null) continue;
                var stepOfDay = state.Step % Clock.StepsPerDay;
                sightings.Add(new Sighting
                {
                    PersonId = pool.Id[slot],
                    Step = state.Step,
                    MinuteOfDay = Math.Floor(stepOfDay / Calendar.StepsPerMinute),
                    Weekday = Math.Floor(state.Step / Clock.StepsPerDay) % 7,
                    Routine = routine,
                });
            }
        };

        private static Engine EngineWith(RoutineRoutes routes, List<Sighting> sightings)
        {
            var routine = OfficeRoutine.CreateOfficeRoutine(routes);
            return Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[]
                {
                    Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routine.PlanHook }),
                    Observer(sightings),
                    routine.System,
                }));
        }

        private static (TowerState State, List<Sighting> Sightings) RunSteps(TowerState state, double steps, RoutineRoutes? routes = null)
        {
            var sightings = new List<Sighting>();
            var result = EngineWith(routes ?? OfficeRoutine.StraightLineRoutes, sightings).Step(state, Array.Empty<QueuedCommand>(), (int)steps);
            return (result.State, sightings);
        }

        private static List<Sighting> Only(IEnumerable<Sighting> sightings, string phase) =>
            sightings.Where(sighting => sighting.Routine.Phase == phase).ToList();

        private static double Share(double count, double total) => count / total;

        private static void ExpectWindowShares(List<double> minutes, IReadOnlyList<WindowPart> parts)
        {
            var counts = parts.Select(part => minutes.Count(minute => minute >= part.From && minute < part.To)).ToList();
            Assert.Equal(minutes.Count, counts.Sum());
            for (var index = 0; index < parts.Count; index++)
            {
                var part = parts[index];
                var expected = minutes.Count * part.Weight / 100;
                var observed = counts[index];
                Assert.True(Math.Abs(Share(observed, minutes.Count) - part.Weight / 100) <= 0.03);
                Assert.True(Math.Abs(observed - expected) <= expected * 0.05);
            }
        }

        private static bool NothingDue(TowerState state) => state.People.DueStep.All(due => due == People.NothingDue);

        private static void AssertSameRoutine(OfficeRoutineData expected, OfficeRoutineData? actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Phase, actual!.Phase);
            Assert.Equal(expected.LunchHandled, actual.LunchHandled);
            Assert.Equal(expected.EntranceOnRight, actual.EntranceOnRight);
            Assert.Equal(expected.Venue, actual.Venue);
            Assert.Equal(expected.Medical, actual.Medical);
            Assert.Equal(expected.LunchMinute, actual.LunchMinute);
            Assert.Equal(expected.LeaveMinute, actual.LeaveMinute);
        }

        [Fact(DisplayName = "draws whole minutes inside the window")]
        public void DrawsWholeMinutes()
        {
            var rng = Rng.CreateRng(3);
            for (var draw = 0; draw < 500; draw++)
            {
                var minute = TimeWindows.DrawMinuteFromWindow(rng, PeopleSchedules.OfficeWorkerArrival);
                Assert.Equal(Math.Floor(minute), minute);
                Assert.True(minute >= 7 * 60 + 30);
                Assert.True(minute < 9 * 60 + 30);
            }
        }

        [Fact(DisplayName = "survives packing and unpacking")]
        public void SurvivesPacking()
        {
            var routine = new OfficeRoutineData
            {
                Phase = "atLunch",
                LunchHandled = true,
                EntranceOnRight = true,
                Venue = 912,
                Medical = false,
                LunchMinute = 775,
                LeaveMinute = 1139,
            };
            AssertSameRoutine(routine, OfficeRoutine.DecodeRoutine(OfficeRoutine.EncodeRoutine(routine)));
        }

        [Fact(DisplayName = "is never zero, which means no routine")]
        public void NeverZero()
        {
            var routine = new OfficeRoutineData { Phase = "waitingToArrive" };
            Assert.True(OfficeRoutine.EncodeRoutine(routine) > 0);
            Assert.Null(OfficeRoutine.DecodeRoutine(0));
        }

        /// <summary>The two weeks of 300 office workers, run once for the seven tests that read them.</summary>
        public sealed class TwoWeeks
        {
            public readonly List<double> Arrivals = new List<double>();
            public readonly List<double> LunchDepartures = new List<double>();
            public readonly List<double> Leaves = new List<double>();
            public int WeekdayWorkerDays;
            public int Lunches;
            public int WeekendSightings;
            public int TooFarLunch;

            public TwoWeeks()
            {
                foreach (var seed in Seeds)
                {
                    var tower = MakeOfficeTower(seed, 50, 5);
                    Populate(tower);
                    var (_, sightings) = RunSteps(tower.State, 15 * Clock.StepsPerDay);
                    foreach (var sighting in Only(sightings, "waitingToArrive"))
                    {
                        Arrivals.Add(sighting.MinuteOfDay);
                        WeekdayWorkerDays += 1;
                    }
                    foreach (var sighting in Only(sightings, "toLunch"))
                    {
                        if (!tower.FastFoodIds.Contains("u" + JsNumber.ToJsString(sighting.Routine.Venue))) TooFarLunch += 1;
                    }
                    Lunches += Only(sightings, "atLunch").Count;
                    foreach (var sighting in Only(sightings, "atOffice"))
                    {
                        if (!sighting.Routine.LunchHandled) LunchDepartures.Add(sighting.MinuteOfDay);
                    }
                    foreach (var sighting in sightings)
                    {
                        if (sighting.Weekday >= 5) WeekendSightings += 1;
                        var isLeaveStart = sighting.Routine.Phase == "atOffice" && sighting.Routine.LunchHandled && sighting.MinuteOfDay >= 17 * 60;
                        if (isLeaveStart) Leaves.Add(sighting.MinuteOfDay);
                    }
                }
            }
        }

        public sealed class TwoWeeksOfWorkers : IClassFixture<TwoWeeks>
        {
            private readonly TwoWeeks _weeks;

            public TwoWeeksOfWorkers(TwoWeeks weeks) => _weeks = weeks;

            [Fact(DisplayName = "has 300 workers a seed over ten weekdays, the first of them a Tuesday")]
            public void ThreeHundredWorkers() => Assert.Equal(Seeds.Length * 300 * 10, _weeks.WeekdayWorkerDays);

            [Fact(DisplayName = "draws arrival times from the weighted window")]
            public void ArrivalWindow()
            {
                Assert.Equal(_weeks.WeekdayWorkerDays, _weeks.Arrivals.Count);
                ExpectWindowShares(_weeks.Arrivals, PeopleSchedules.OfficeWorkerArrival);
            }

            [Fact(DisplayName = "sends 80% of the workers to lunch")]
            public void EightyPercentLunch()
            {
                Assert.True(Math.Abs(Share(_weeks.Lunches, _weeks.WeekdayWorkerDays) - 0.8) <= 0.03);
                Assert.True(Math.Abs(_weeks.Lunches - _weeks.WeekdayWorkerDays * 0.8) <= _weeks.WeekdayWorkerDays * 0.8 * 0.05);
            }

            [Fact(DisplayName = "draws lunch departures from the weighted window")]
            public void LunchWindow()
            {
                Assert.Equal(_weeks.WeekdayWorkerDays, _weeks.LunchDepartures.Count);
                ExpectWindowShares(_weeks.LunchDepartures, PeopleSchedules.OfficeWorkerLunchDeparture);
            }

            [Fact(DisplayName = "draws leave times from the weighted window")]
            public void LeaveWindow()
            {
                Assert.Equal(_weeks.WeekdayWorkerDays, _weeks.Leaves.Count);
                ExpectWindowShares(_weeks.Leaves, PeopleSchedules.OfficeWorkerLeave);
            }

            [Fact(DisplayName = "never moves a worker on Saturday or Sunday")]
            public void NoWeekend() => Assert.Equal(0, _weeks.WeekendSightings);

            [Fact(DisplayName = "sends lunch to a fast food")]
            public void LunchAtFastFood()
            {
                Assert.True(_weeks.Lunches > 0);
                Assert.Equal(0, _weeks.TooFarLunch);
            }
        }

        private static (OfficeTower Tower, TowerState State, List<Sighting> Sightings, int Workers) OneOfficeDay(RoutineRoutes planner, int fastFoods = 1)
        {
            var tower = MakeOfficeTower(11, 2, fastFoods);
            Populate(tower);
            var (state, sightings) = RunSteps(tower.State, 2 * Clock.StepsPerDay - 1, planner);
            return (tower, state, sightings, 12);
        }

        private static RoutineRoutes LongWalkToOffice(double steps) => (state, from, to, context) =>
            from.Level == 1 && to.Level > 2 ? steps : OfficeRoutine.StraightLineRoutes(state, from, to, context);

        [Fact(DisplayName = "skips lunch when the worker is not at the office yet")]
        public void SkipsLunchWhenNotAtOffice()
        {
            var day = OneOfficeDay(LongWalkToOffice(6 * 360));
            Assert.Empty(Only(day.Sightings, "toLunch"));
            Assert.Empty(Only(day.Sightings, "atLunch"));
            Assert.NotEmpty(Only(day.Sightings, "walkingIn"));
            Assert.True(NothingDue(day.State));
        }

        [Fact(DisplayName = "gives up the arrival when the leave time passes first")]
        public void GivesUpArrival()
        {
            var day = OneOfficeDay(LongWalkToOffice(14 * 360));
            Assert.Equal(day.Workers, Only(day.Sightings, "givingUpArrival").Count);
            Assert.Empty(Only(day.Sightings, "walkingIn"));
            Assert.Empty(Only(day.Sightings, "atOffice"));
            Assert.True(NothingDue(day.State));
        }

        [Fact(DisplayName = "retries a worker with no route and gives up once the leave time is near")]
        public void RetriesWithoutRoute()
        {
            var day = OneOfficeDay((_, __, ___, ____) => null);
            var firstDay = day.Sightings.Where(sighting => sighting.Step < Clock.StepsPerDay * 2).ToList();
            Assert.True(Only(firstDay, "waitingToArrive").Count > day.Workers);
            Assert.NotEmpty(Only(firstDay, "givingUpArrival"));
            Assert.Empty(Only(firstDay, "atOffice"));
        }

        [Fact(DisplayName = "keeps the worker at the office when lunch finds no fast food")]
        public void NoFastFood()
        {
            var day = OneOfficeDay(OfficeRoutine.StraightLineRoutes, fastFoods: 0);
            Assert.Empty(Only(day.Sightings, "toLunch"));
            Assert.Equal(day.Workers, Only(day.Sightings, "leaving").Count);
            Assert.True(NothingDue(day.State));
        }

        [Fact(DisplayName = "keeps the worker at the office when no fast food is reachable")]
        public void NoReachableFastFood()
        {
            RoutineRoutes planner = (state, from, to, context) =>
                to.Level == 2 ? null : OfficeRoutine.StraightLineRoutes(state, from, to, context);
            var day = OneOfficeDay(planner);
            Assert.Empty(Only(day.Sightings, "toLunch"));
            Assert.Equal(day.Workers, Only(day.Sightings, "leaving").Count);
        }

        [Fact(DisplayName = "picks a reachable fast food over one with no route")]
        public void PicksReachableFastFood()
        {
            var tower = MakeOfficeTower(12, 4, 2);
            Populate(tower);
            var unreachable = tower.FastFoodIds[0];
            var reachable = tower.FastFoodIds[1];
            var unreachableColumn = tower.State.Units.TryGetValue(unreachable, out var unit) ? unit.X : -1;
            RoutineRoutes planner = (state, from, to, context) =>
                to.Level == 2 && to.Column <= unreachableColumn + 8 ? null : OfficeRoutine.StraightLineRoutes(state, from, to, context);
            var (_, sightings) = RunSteps(tower.State, 2 * Clock.StepsPerDay - 1, planner);
            var lunches = Only(sightings, "toLunch");
            Assert.NotEmpty(lunches);
            foreach (var lunch in lunches) Assert.Equal(reachable, "u" + JsNumber.ToJsString(lunch.Routine.Venue));
        }

        [Fact(DisplayName = "brings a worker back from lunch and leaves at once when the leave time has passed")]
        public void BackFromLunchLeavesAtOnce()
        {
            RoutineRoutes slowToFastFood = (state, from, to, context) =>
                from.Level > 2 && to.Level == 2 ? 7 * 360 : OfficeRoutine.StraightLineRoutes(state, from, to, context);
            var day = OneOfficeDay(slowToFastFood);
            var returns = Only(day.Sightings, "backFromLunch");
            var exits = Only(day.Sightings, "leaving");
            const double longestWalkOut = 79 + 6 * 10;
            Assert.NotEmpty(returns);
            foreach (var back in returns)
            {
                var exit = exits.FirstOrDefault(candidate => candidate.PersonId == back.PersonId);
                Assert.NotNull(exit);
                Assert.True(exit!.Step - back.Step <= longestWalkOut);
            }
        }

        private static RoutineRoutes WalkToFastFood(double steps) => (state, from, to, context) =>
            from.Level > 2 && to.Level == 2 ? steps : OfficeRoutine.StraightLineRoutes(state, from, to, context);

        private static (List<Sighting> Sightings, double MostEating, TowerState State) CrowdedDay(RoutineRoutes planner)
        {
            var tower = MakeOfficeTower(21, 100);
            Populate(tower);
            var venue = Units.UnitNumber(tower.FastFoodIds[0]);
            var sightings = new List<Sighting>();
            double mostEating = 0;
            SimulationSystem counter = context =>
            {
                double eating = 0;
                var pool = context.State.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var routine = OfficeRoutine.DecodeRoutine(slot < pool.Trip.Count ? pool.Trip[slot] : 0);
                    if (routine?.Phase == "atLunch" && routine.Venue == venue) eating += 1;
                }
                mostEating = Math.Max(mostEating, eating);
            };
            var routines = OfficeRoutine.CreateOfficeRoutine(planner);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[]
                {
                    Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routines.PlanHook }),
                    Observer(sightings),
                    routines.System,
                    counter,
                }));
            var state = engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay - 1)).State;
            return (sightings, mostEating, state);
        }

        [Fact(DisplayName = "never has more people inside than the capacity")]
        public void NeverOverCapacity()
        {
            var day = CrowdedDay(OfficeRoutine.StraightLineRoutes);
            Assert.True(Only(day.Sightings, "toLunch").Count > PeopleSchedules.FastFoodCapacity);
            Assert.Equal(PeopleSchedules.FastFoodCapacity, day.MostEating);
        }

        [Fact(DisplayName = "turns back a worker who finds the fast food full on arrival and returns them to the desk")]
        public void TurnsBackWhenFull()
        {
            var day = CrowdedDay(WalkToFastFood(5 * 360));
            var startedLunch = Only(day.Sightings, "toLunch");
            var finishedLunch = Only(day.Sightings, "atLunch");
            Assert.True(day.MostEating <= PeopleSchedules.FastFoodCapacity);
            Assert.True(finishedLunch.Count < startedLunch.Count);
            var counted = day.State.Units.Values.Sum(unit => unit.Venue?.CountToday ?? 0);
            Assert.Equal(finishedLunch.Count, counted);
            Assert.Equal(startedLunch.Count, Only(day.Sightings, "backFromLunch").Count);
            Assert.True(NothingDue(day.State));
        }

        private static bool AnyoneIn(TowerState state, string phase) =>
            state.People.Trip.Any(trip => OfficeRoutine.DecodeRoutine(trip)?.Phase == phase);

        private static (TowerState State, List<Sighting> Sightings) RemoveFastFoodWhen(string phase)
        {
            var walkToFastFood = WalkToFastFood(3 * 360);
            var tower = MakeOfficeTower(31, 4);
            Populate(tower);
            var engine = EngineWith(walkToFastFood, new List<Sighting>());
            var state = tower.State;
            while (!AnyoneIn(state, phase))
            {
                state = engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
                Assert.True(state.Step < 2 * Clock.StepsPerDay);
            }
            // TS builds a new units object without the fast foods.
            var kept = new JsRecord<Unit>();
            foreach (var entry in state.Units.Entries)
            {
                if (!tower.FastFoodIds.Contains(entry.Key)) kept.Set(entry.Key, entry.Value);
            }
            state.Units = kept;
            var sightings = new List<Sighting>();
            var rest = EngineWith(walkToFastFood, sightings).Step(state, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay - 1 - state.Step));
            return (rest.State, sightings);
        }

        [Fact(DisplayName = "sends a worker back to the desk when the venue disappears during the walk")]
        public void VenueGoneDuringWalk()
        {
            var (state, sightings) = RemoveFastFoodWhen("toLunch");
            Assert.Empty(Only(sightings, "atLunch"));
            Assert.NotEmpty(Only(sightings, "leaving"));
            Assert.True(NothingDue(state));
        }

        [Fact(DisplayName = "sends a worker back to the desk when the venue disappears during the meal")]
        public void VenueGoneDuringMeal()
        {
            var (state, sightings) = RemoveFastFoodWhen("atLunch");
            Assert.NotEmpty(Only(sightings, "leaving"));
            Assert.True(NothingDue(state));
        }

        [Fact(DisplayName = "start on the next weekday")]
        public void StartNextWeekday()
        {
            var tower = MakeOfficeTower(21, 1);
            const int stepsToFridayNoon = (4 * 24 + 12) * 360;
            var engine = EngineWith(OfficeRoutine.StraightLineRoutes, new List<Sighting>());
            var beforeTenant = engine.Step(tower.State, Array.Empty<QueuedCommand>(), stepsToFridayNoon).State;
            People.AddPeopleForUnit(beforeTenant, tower.OfficeIds[0]);
            var sightings = new List<Sighting>();
            var weekend = EngineWith(OfficeRoutine.StraightLineRoutes, sightings).Step(beforeTenant, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay * 3.5));
            var monday = sightings.Where(sighting => sighting.Weekday == 0).ToList();
            Assert.Empty(sightings.Where(sighting => sighting.Weekday != 0));
            Assert.Equal(6, Only(monday, "waitingToArrive").Count);
            Assert.Equal(6, weekend.State.People.Id.Count);
        }

        [Fact(DisplayName = "start the next day when the tenant comes after the plans were drawn")]
        public void StartNextDayAfterPlans()
        {
            var tower = MakeOfficeTower(22, 1);
            var engine = EngineWith(OfficeRoutine.StraightLineRoutes, new List<Sighting>());
            var mondayMorning = engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay + 6 * 360)).State;
            People.AddPeopleForUnit(mondayMorning, tower.OfficeIds[0]);
            var sightings = new List<Sighting>();
            EngineWith(OfficeRoutine.StraightLineRoutes, sightings).Step(mondayMorning, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay - 6 * 360));
            Assert.Empty(sightings);
        }

        [Fact(DisplayName = "continues with the same people, plans and state hash")]
        public void CopyMidDay()
        {
            var tower = MakeOfficeTower(31, 10);
            Populate(tower);
            var engine = EngineWith(OfficeRoutine.StraightLineRoutes, new List<Sighting>());
            var midLunch = engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay + 12.75 * 360)).State;
            var restored = State.CloneState(midLunch);
            var original = engine.Step(midLunch, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay));
            var afterRestore = engine.Step(restored, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay));
            Assert.Equal(Hash.HashState(original.State), Hash.HashState(afterRestore.State));
        }

        private static Engine TrekEngine(List<Sighting> sightings)
        {
            var routine = OfficeRoutine.CreateOfficeRoutine(
                (_, from, to, __) => Math.Abs(from.Column - to.Column) + 6 * Math.Abs(from.Level - to.Level),
                treks: true);
            return Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[]
                {
                    Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routine.PlanHook }),
                    Trek.CreateTrekSystem(),
                    Observer(sightings),
                    routine.System,
                }));
        }

        private static TowerState TowerWithStairs(bool withStairs)
        {
            var tower = MakeOfficeTower(41, 1, 0);
            if (withStairs)
            {
                RoutingTowers.AddFlight(tower.State, "stairs", 40, 1);
                RoutingTowers.AddFlight(tower.State, "stairs", 40, 2);
            }
            Populate(tower);
            return tower.State;
        }

        [Fact(DisplayName = "walk from the lobby up the stairs to the desk and sit there")]
        public void WalkUpStairs()
        {
            var state = TowerWithStairs(true);
            var levels = new HashSet<double>();
            var sightings = new List<Sighting>();
            var engine = TrekEngine(sightings);
            var current = engine.Step(state, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay).State;
            for (var minute = 10; minute <= 12 * 60; minute += 10)
            {
                current = engine.Step(current, Array.Empty<QueuedCommand>(), 60).State;
                foreach (var level in current.People.Level) levels.Add(level);
            }
            var pool = current.People;
            Assert.Contains(2.0, levels);
            Assert.Equal(pool.Id.Count, Only(sightings, "walkingIn").Count);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                Assert.Equal(3, pool.Level[slot]);
                Assert.Equal("idle", Trek.TrekPhaseAt(pool, slot));
            }
        }

        [Fact(DisplayName = "leave the tower again at the end of the day")]
        public void LeaveAtEndOfDay()
        {
            var state = TowerWithStairs(true);
            var sightings = new List<Sighting>();
            var result = TrekEngine(sightings).Step(state, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay - 360));
            Assert.Equal(result.State.People.Id.Count, Only(sightings, "leaving").Count);
            Assert.True(NothingDue(result.State));
            Assert.True(result.State.People.Level.All(level => level == 1));
        }

        [Fact(DisplayName = "never reach the desk when no stairs connect the floors")]
        public void NoStairsNoDesk()
        {
            var state = TowerWithStairs(false);
            var sightings = new List<Sighting>();
            var result = TrekEngine(sightings).Step(state, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay - 360));
            Assert.Empty(Only(sightings, "walkingIn"));
            Assert.NotEmpty(Only(sightings, "givingUpArrival"));
            Assert.True(NothingDue(result.State));
        }

        [Fact(DisplayName = "give the same state for the same seed")]
        public void SameSeedSameState()
        {
            string Run() => Hash.HashState(TrekEngine(new List<Sighting>()).Step(TowerWithStairs(true), Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay)).State);
            Assert.Equal(Run(), Run());
        }
    }
}
