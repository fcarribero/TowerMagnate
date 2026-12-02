using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of resident-routine.test.ts.</summary>
    public class ResidentRoutineTests
    {
        private static readonly double[] Seeds = { 1, 2, 3, 4, 5 };
        private const int Condos = 100;
        private const int CondosPerFloor = 5;
        private const int SpanDays = 28;
        private const double MaxSafeInteger = 9007199254740991;

        public sealed class Sighting
        {
            public double PersonId;
            public double Weekday;
            public double MinuteOfDay;
            public ResidentRoutineData Routine = null!;
        }

        public sealed class Visit
        {
            public double PersonId;
            public double Weekday;
            public string Type = "";
            public double Minutes;
        }

        private sealed class Recorder
        {
            public readonly List<Sighting> Sightings = new List<Sighting>();
            public readonly List<Visit> Visits = new List<Visit>();
            private List<(int Slot, double Weekday)> _due = new List<(int, double)>();

            public SimulationSystem Before => context =>
            {
                _due = new List<(int, double)>();
                var state = context.State;
                var pool = state.People;
                var weekday = Math.Floor(state.Step / Clock.StepsPerDay) % 7;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    if (pool.DueStep[slot] != state.Step) continue;
                    var routine = ResidentRoutine.DecodeResidentRoutine(TripOf(pool, slot));
                    if (routine == null) continue;
                    _due.Add((slot, weekday));
                    Sightings.Add(new Sighting
                    {
                        PersonId = pool.Id[slot],
                        Weekday = weekday,
                        MinuteOfDay = Math.Floor((state.Step % Clock.StepsPerDay) / Calendar.StepsPerMinute),
                        Routine = routine,
                    });
                }
            };

            public SimulationSystem After => context =>
            {
                var state = context.State;
                var pool = state.People;
                foreach (var (slot, weekday) in _due)
                {
                    var routine = ResidentRoutine.DecodeResidentRoutine(TripOf(pool, slot));
                    if (routine?.Phase != "atVenue") continue;
                    var type = state.Units.TryGetValue("u" + JsNumber.ToJsString(routine.Venue), out var unit) ? unit.Type : "";
                    Visits.Add(new Visit
                    {
                        PersonId = pool.Id[slot],
                        Weekday = weekday,
                        Type = type,
                        Minutes = (pool.DueStep[slot] - state.Step) / Calendar.StepsPerMinute,
                    });
                }
            };
        }

        private static double TripOf(PersonPool pool, int slot) => slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip;

        public sealed class CondoTower
        {
            public TowerState State = null!;
            public List<string> CondoIds = new List<string>();
        }

        private static readonly (string Type, double Level, double X)[] VenueLayout =
        {
            ("fast-food", 2, 0),
            ("restaurant", 2, 32),
            ("retail-shop", 2, 56),
            ("fast-food", 2, 16),
            ("retail-shop", 3, 0),
            ("retail-shop", 3, 12),
        };

        private static CondoTower MakeCondoTower(double seed, int condos)
        {
            var plan = new TowerPlan { Seed = seed, Lobby = (0, 79, null) };
            foreach (var venue in VenueLayout) plan.Units.Add(new PlannedUnit { Type = venue.Type, Level = venue.Level, X = venue.X });
            for (var index = 0; index < condos; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "condo", Level = 4 + Math.Floor((double)index / CondosPerFloor), X = (index % CondosPerFloor) * 16 });
            }
            var top = 4 + Math.Ceiling((double)condos / CondosPerFloor);
            plan.Floors.Add(new PlannedFloors { From = 2, To = top, X0 = 0, X1 = 79 });
            var built = TowerBuilder.BuildTower(plan);
            for (var index = 0; index < VenueLayout.Length; index++)
            {
                if (VenueLayout[index].Type == "retail-shop" && built.State.Units.TryGetValue(built.UnitIds[index], out var unit))
                {
                    unit.Lease = new Lease { AnchorStep = 0, NextDueStep = MaxSafeInteger, WeekVisits = 0, Rent = 10_000 };
                }
            }
            return new CondoTower { State = built.State, CondoIds = built.UnitIds.Skip(VenueLayout.Length).ToList() };
        }

        private static void Populate(CondoTower tower)
        {
            foreach (var condoId in tower.CondoIds) People.AddPeopleForUnit(tower.State, condoId);
        }

        private static (TowerState State, List<Sighting> Sightings, List<Visit> Visits) Run(TowerState state, double steps, RoutineRoutes? routes = null)
        {
            var watch = new Recorder();
            var routine = ResidentRoutine.CreateResidentRoutine(routes ?? OfficeRoutine.StraightLineRoutes);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[]
                {
                    Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routine.PlanHook }),
                    watch.Before,
                    routine.System,
                    watch.After,
                }));
            var result = engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps);
            return (result.State, watch.Sightings, watch.Visits);
        }

        private static void ExpectShare(double observed, double total, double expected)
        {
            Assert.True(Math.Abs(observed / total - expected) <= 0.03, $"share {observed}/{total} vs {expected}");
            Assert.True(Math.Abs(observed - total * expected) <= total * expected * 0.05, $"count {observed} vs {total * expected}");
        }

        private static void ExpectWindowShares(List<double> minutes, IReadOnlyList<WindowPart> parts)
        {
            foreach (var part in parts)
            {
                var inPart = minutes.Count(minute => minute >= part.From && minute < part.To);
                ExpectShare(inPart, minutes.Count, part.Weight / 100);
            }
            var inside = parts.Sum(part => minutes.Count(minute => minute >= part.From && minute < part.To));
            Assert.Equal(minutes.Count, inside);
        }

        private static void AssertSameRoutine(ResidentRoutineData expected, ResidentRoutineData? actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Plan, actual!.Plan);
            Assert.Equal(expected.Phase, actual.Phase);
            Assert.Equal(expected.Venue, actual.Venue);
            Assert.Equal(expected.Slots, actual.Slots);
        }

        [Fact(DisplayName = "round-trips the largest routine inside the safe integer range")]
        public void RoundTripsLargest()
        {
            var routine = new ResidentRoutineData { Plan = "weekend", Phase = "fromVenue", Venue = 99_999, Slots = new double[] { 1440, 1440, 1440 } };
            var packed = ResidentRoutine.EncodeResidentRoutine(routine);
            Assert.True(JsMath.IsInteger(packed) && Math.Abs(packed) <= MaxSafeInteger);
            AssertSameRoutine(routine, ResidentRoutine.DecodeResidentRoutine(packed));
        }

        [Fact(DisplayName = "gives no routine for the empty trip")]
        public void NoRoutineForEmptyTrip() => Assert.Null(ResidentRoutine.DecodeResidentRoutine(People.NoTrip));

        /// <summary>The four weeks of residents, run once for the tests that read them.</summary>
        public sealed class FourWeeks
        {
            public readonly List<Sighting> Outs = new List<Sighting>();
            public readonly List<double> Returns = new List<double>();
            public readonly List<double> Leaves = new List<double>();
            public readonly List<double> Morning = new List<double>();
            public readonly List<double> Afternoon = new List<double>();
            public readonly List<double> WeekdayShopping = new List<double>();
            public readonly List<Visit> Visits = new List<Visit>();
            public double WeekdayResidentDays;
            public double WeekendResidentDays;
            public double SaturdayOuts;
            public double StayerDays;
            public double StayerShops;
            public double StayerDinners;
            public double WorkerDinners;
            public double SkippedDinners;
            public readonly List<string> Choices = new List<string>();
            public double WeekendDinners;
            public double WeekendMornings;
            public double WeekendAfternoons;
            public double SightedWeekend;

            public FourWeeks()
            {
                foreach (var seed in Seeds)
                {
                    var tower = MakeCondoTower(seed, Condos);
                    Populate(tower);
                    var result = Run(tower.State, (SpanDays + 1) * Clock.StepsPerDay - 1);
                    Visits.AddRange(result.Visits);
                    WeekdayResidentDays += 300 * 20;
                    WeekendResidentDays += 300 * (4 + 4 * 0.7);
                    foreach (var sighting in result.Sightings)
                    {
                        var routine = sighting.Routine;
                        var minuteOfDay = sighting.MinuteOfDay;
                        var weekday = sighting.Weekday;
                        var first = Array.FindIndex(routine.Slots, slot => slot - 1 == minuteOfDay);
                        var home = routine.Phase == "home";
                        if (home && routine.Plan == "works" && first == 0)
                        {
                            if (weekday == 5) SaturdayOuts += 1;
                            else
                            {
                                Leaves.Add(minuteOfDay);
                                Outs.Add(new Sighting { PersonId = 0, Weekday = weekday, MinuteOfDay = minuteOfDay, Routine = routine });
                            }
                        }
                        if (routine.Phase == "outside")
                        {
                            if (weekday < 5) Returns.Add(minuteOfDay);
                            if (routine.Slots[2] != 0 && routine.Slots[2] - 1 < minuteOfDay) SkippedDinners += 1;
                        }
                        if (routine.Phase == "toVenue" && tower.State.Units.TryGetValue("u" + JsNumber.ToJsString(routine.Venue), out var venue))
                        {
                            Choices.Add(venue.Type);
                        }
                        if (!home) continue;
                        if (routine.Plan == "staysHome" && first == 0)
                        {
                            StayerShops += 1;
                            WeekdayShopping.Add(minuteOfDay);
                        }
                        if (routine.Plan == "staysHome" && first == 2) StayerDinners += 1;
                        if (routine.Plan == "works" && first == 2) WorkerDinners += 1;
                        if (routine.Plan == "weekend")
                        {
                            SightedWeekend += 1;
                            if (first == 0)
                            {
                                WeekendMornings += 1;
                                Morning.Add(minuteOfDay);
                            }
                            if (first == 1)
                            {
                                WeekendAfternoons += 1;
                                Afternoon.Add(minuteOfDay);
                            }
                            if (first == 2) WeekendDinners += 1;
                        }
                    }
                }
                StayerDays = WeekdayResidentDays - Outs.Count;
            }
        }

        public sealed class FourWeeksOfResidents : IClassFixture<FourWeeks>
        {
            private readonly FourWeeks _weeks;

            public FourWeeksOfResidents(FourWeeks weeks) => _weeks = weeks;

            [Fact(DisplayName = "has 300 residents in every seed")]
            public void ThreeHundredResidents()
            {
                Assert.Equal(300, Condos * 3);
                Assert.Equal(Seeds.Length * 300 * 20, _weeks.WeekdayResidentDays);
            }

            [Fact(DisplayName = "sends 70% of the residents out on weekdays")]
            public void SeventyPercentOut() => ExpectShare(_weeks.Outs.Count, _weeks.WeekdayResidentDays, 0.7);

            [Fact(DisplayName = "draws leave times in the window, pushed later when the resident wakes up late")]
            public void LeaveTimesInWindow()
            {
                var first = PeopleSchedules.ResidentLeave[0].From;
                var last = PeopleSchedules.ResidentLeave[PeopleSchedules.ResidentLeave.Length - 1].To;
                Assert.NotEmpty(_weeks.Leaves);
                foreach (var minute in _weeks.Leaves)
                {
                    Assert.True(minute >= first);
                    Assert.True(minute < last);
                }
            }

            [Fact(DisplayName = "sends 30% of the residents to work on Saturday and nobody on Sunday")]
            public void SaturdayWork()
            {
                ExpectShare(_weeks.SaturdayOuts, Seeds.Length * 300 * 4, 0.3);
                Assert.Empty(_weeks.Outs.Where(out_ => out_.Weekday == 6));
            }

            [Fact(DisplayName = "brings every resident who left back inside the return window")]
            public void ReturnWindow()
            {
                Assert.Equal(_weeks.Outs.Count, _weeks.Returns.Count);
                ExpectWindowShares(_weeks.Returns, PeopleSchedules.ResidentReturn);
            }

            [Fact(DisplayName = "sends 60% of the stay-at-home residents shopping, in the weighted window")]
            public void StayersShopping()
            {
                ExpectShare(_weeks.StayerShops, _weeks.StayerDays, 0.6);
                ExpectWindowShares(_weeks.WeekdayShopping, PeopleSchedules.ResidentWeekdayShopping);
            }

            [Fact(DisplayName = "draws dinner for 15% of the weekday residents, skipping the ones still outside")]
            public void WeekdayDinners()
            {
                Assert.True(_weeks.SkippedDinners > 0);
                ExpectShare(_weeks.StayerDinners + _weeks.WorkerDinners + _weeks.SkippedDinners, _weeks.WeekdayResidentDays, 0.15);
            }

            [Fact(DisplayName = "gives weekend residents a 60% morning trip, 60% afternoon trip and 25% dinner")]
            public void WeekendTrips()
            {
                Assert.True(_weeks.SightedWeekend > 0);
                ExpectShare(_weeks.WeekendMornings, _weeks.WeekendResidentDays, 0.6);
                ExpectShare(_weeks.WeekendAfternoons, _weeks.WeekendResidentDays, 0.6);
                ExpectShare(_weeks.WeekendDinners, _weeks.WeekendResidentDays, 0.25);
                ExpectWindowShares(_weeks.Morning, PeopleSchedules.ResidentWeekendMorning);
                ExpectWindowShares(_weeks.Afternoon, PeopleSchedules.ResidentWeekendAfternoon);
            }

            [Fact(DisplayName = "splits outings 60% retail and 40% fast food")]
            public void OutingSplit()
            {
                var outings = _weeks.Choices.Where(type => type != "restaurant").ToList();
                var retail = outings.Count(type => type == "retail-shop");
                ExpectShare(retail, outings.Count, 0.6);
            }

            [Fact(DisplayName = "keeps visits at exactly 45 minutes for retail and fast food and 60 for the restaurant")]
            public void VisitLengths()
            {
                Assert.NotEmpty(_weeks.Visits);
                foreach (var visit in _weeks.Visits) Assert.Equal(PeopleSchedules.VenueVisitMinutes[visit.Type], visit.Minutes);
                Assert.Contains(_weeks.Visits, visit => visit.Type == "restaurant");
            }
        }

        private const double MorningTrip = 10 * 60 + 1;
        private const double AfternoonTrip = 10 * 60 + 31;
        private static readonly double SaturdayStart = 5 * Clock.StepsPerDay;

        private static (TowerState State, List<Visit> Visits, List<Visit> AllVisits, List<Sighting> Sightings) WeekendResident(
            double[] slots, RoutineRoutes routes, CondoTower? tower = null)
        {
            tower ??= MakeCondoTower(21, 1);
            People.AddPeopleForUnit(tower.State, tower.CondoIds[0]);
            var pool = tower.State.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                pool.Trip[slot] = ResidentRoutine.EncodeResidentRoutine(new ResidentRoutineData { Plan = "weekend", Phase = "home", Venue = 0, Slots = slots });
                pool.DueStep[slot] = SaturdayStart + (slots[0] - 1) * Calendar.StepsPerMinute;
            }
            tower.State.Step = SaturdayStart;
            var watch = new Recorder();
            var routine = ResidentRoutine.CreateResidentRoutine(routes);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { watch.Before, routine.System, watch.After }));
            var firstId = pool.Id[0];
            var result = engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay - 1));
            return (result.State, watch.Visits.Where(visit => visit.PersonId == firstId).ToList(), watch.Visits, watch.Sightings);
        }

        [Fact(DisplayName = "skips the afternoon trip when the morning trip has not finished")]
        public void SkipsAfternoonTrip()
        {
            RoutineRoutes slowRoutes = (_, __, ___, ____) => 3 * 60 * Calendar.StepsPerMinute;
            var result = WeekendResident(new[] { MorningTrip, AfternoonTrip, 0 }, slowRoutes);
            Assert.Single(result.Visits);
        }

        [Fact(DisplayName = "makes both trips when the first one is back in time")]
        public void MakesBothTrips()
        {
            var result = WeekendResident(new[] { MorningTrip, 14 * 60 + 1, 0 }, OfficeRoutine.StraightLineRoutes);
            Assert.Equal(2, result.Visits.Count);
        }

        [Fact(DisplayName = "adds every visit to the day count of the venue it went to")]
        public void CountsEveryVisit()
        {
            var result = WeekendResident(new[] { MorningTrip, 14 * 60 + 1, 0 }, OfficeRoutine.StraightLineRoutes);
            var counted = result.State.Units.Values.Sum(unit => unit.Venue?.CountToday ?? 0);
            Assert.NotEmpty(result.AllVisits);
            Assert.Equal(result.AllVisits.Count, counted);
        }

        [Fact(DisplayName = "skips a dinner that comes while the resident is still outside")]
        public void SkipsDinnerWhileOutside()
        {
            var tower = MakeCondoTower(22, 1);
            People.AddPeopleForUnit(tower.State, tower.CondoIds[0]);
            var pool = tower.State.People;
            const double returnMinute = 20 * 60 + 31;
            const double dinnerMinute = 20 * 60 + 1;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                pool.Trip[slot] = ResidentRoutine.EncodeResidentRoutine(new ResidentRoutineData
                {
                    Plan = "works",
                    Phase = "outside",
                    Venue = 0,
                    Slots = new[] { 0, returnMinute, dinnerMinute },
                });
                pool.DueStep[slot] = (returnMinute - 1) * Calendar.StepsPerMinute;
            }
            var result = Run(tower.State, Clock.StepsPerDay - 1);
            Assert.Empty(result.Visits);
        }

        [Fact(DisplayName = "skips a trip when no venue of the type is open")]
        public void SkipsTripWithoutVenue()
        {
            var tower = MakeCondoTower(23, 1);
            // TS builds a new units object with only the condos.
            var condos = new JsRecord<Unit>();
            foreach (var entry in tower.State.Units.Entries)
            {
                if (entry.Value.Type == "condo") condos.Set(entry.Key, entry.Value);
            }
            tower.State.Units = condos;
            var result = WeekendResident(new[] { MorningTrip, 0, 0 }, OfficeRoutine.StraightLineRoutes, tower);
            Assert.Empty(result.Visits);
            var bedTime = SaturdayStart + 22 * 60 * Calendar.StepsPerMinute;
            Assert.True(result.State.People.DueStep.All(due => due >= bedTime && due != People.NothingDue));
        }

        [Fact(DisplayName = "gives a resident created during the day no routine until the next 00:00")]
        public void NoRoutineUntilMidnight()
        {
            var tower = MakeCondoTower(31, 1);
            var routine = ResidentRoutine.CreateResidentRoutine(OfficeRoutine.StraightLineRoutes);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { routine.PlanHook }), routine.System }));
            var early = engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay / 2)).State;
            People.AddPeopleForUnit(early, tower.CondoIds[0]);
            Assert.True(early.People.Trip.All(trip => trip == People.NoTrip));
            var later = engine.Step(early, Array.Empty<QueuedCommand>(), (int)(Clock.StepsPerDay / 2 + 2)).State;
            Assert.Contains(later.People.Trip, trip => trip != People.NoTrip);
        }

        [Fact(DisplayName = "counts every resident who goes into a shop on that shop lease")]
        public void CountsShopVisitsOnLease()
        {
            var tower = MakeCondoTower(Seeds[0], 30);
            Populate(tower);
            var result = Run(tower.State, 2 * Clock.StepsPerDay);
            var shopVisits = result.Visits.Count(visit => visit.Type == "retail-shop");
            var counted = result.State.Units.Values.Where(unit => unit.Type == "retail-shop").Sum(unit => unit.Lease?.WeekVisits ?? 0);
            Assert.True(shopVisits > 0);
            Assert.Equal(shopVisits, counted);
        }

        private sealed class Change
        {
            public double PersonId;
            public double Step;
            public string From = "";
            public string To = "";
        }

        private static (List<Change> Changes, SimulationSystem System) WatchPhases()
        {
            var changes = new List<Change>();
            var last = new Dictionary<double, string>();
            SimulationSystem system = context =>
            {
                var pool = context.State.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var phase = ResidentRoutine.DecodeResidentRoutine(TripOf(pool, slot))?.Phase ?? "none";
                    var id = pool.Id[slot];
                    var before = last.TryGetValue(id, out var seen) ? seen : "none";
                    if (before != phase) changes.Add(new Change { PersonId = id, Step = context.State.Step, From = before, To = phase });
                    last[id] = phase;
                }
            };
            return (changes, system);
        }

        private static List<Change> RunWeeks(double seed, double days)
        {
            var tower = MakeCondoTower(seed, 20);
            Populate(tower);
            var watch = WatchPhases();
            var routine = ResidentRoutine.CreateResidentRoutine(OfficeRoutine.StraightLineRoutes);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { routine.PlanHook }), routine.System, watch.System }));
            engine.Step(tower.State, Array.Empty<QueuedCommand>(), (int)(days * Clock.StepsPerDay));
            return watch.Changes;
        }

        private static double MinuteOf(double step) => Math.Floor((step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        [Fact(DisplayName = "packs a sleeping routine with no intentions into a number that is not zero")]
        public void PacksSleeping()
        {
            var routine = new ResidentRoutineData { Plan = "works", Phase = "sleeping", Venue = 0, Slots = new double[] { 0, 0, 0 } };
            var packed = ResidentRoutine.EncodeResidentRoutine(routine);
            Assert.NotEqual(People.NoTrip, packed);
            AssertSameRoutine(routine, ResidentRoutine.DecodeResidentRoutine(packed));
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "puts residents to bed at night and wakes them in the morning")]
        public void BedAndWake()
        {
            var changes = RunWeeks(41, 14);
            var beds = changes.Where(change => change.To == "sleeping").ToList();
            var wakes = changes.Where(change => change.From == "sleeping").ToList();
            Assert.True(beds.Count > 500);
            Assert.True(wakes.Count > 500);
            foreach (var bed in beds)
            {
                var minute = MinuteOf(bed.Step);
                Assert.True(minute >= 22 * 60 || minute < 2 * 60 + 30);
            }
            foreach (var wake in wakes)
            {
                var minute = MinuteOf(wake.Step);
                Assert.True(minute >= 5 * 60 + 30);
                Assert.True(minute < 9 * 60 + 30);
            }
        }

        [Fact(DisplayName = "starts nothing for at least 20 minutes after waking")]
        public void NothingAfterWaking()
        {
            var changes = RunWeeks(42, 14);
            foreach (var wake in changes.Where(change => change.From == "sleeping"))
            {
                var next = changes.FirstOrDefault(change =>
                    change.PersonId == wake.PersonId && change.Step > wake.Step && change.From == "home" && change.To != "sleeping");
                if (next != null) Assert.True(next.Step - wake.Step >= 20 * Calendar.StepsPerMinute);
            }
        }

        [Fact(DisplayName = "keeps a sleeper asleep through the 00:00 plan")]
        public void SleeperStaysAsleep()
        {
            var tower = MakeCondoTower(43, 1);
            People.AddPeopleForUnit(tower.State, tower.CondoIds[0]);
            var pool = tower.State.People;
            var wakeStep = Clock.StepsPerDay + 6 * 60 * Calendar.StepsPerMinute;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                pool.Trip[slot] = ResidentRoutine.EncodeResidentRoutine(new ResidentRoutineData { Plan = "works", Phase = "sleeping", Venue = 0, Slots = new double[] { 0, 0, 0 } });
                pool.DueStep[slot] = wakeStep;
            }
            tower.State.Step = Clock.StepsPerDay - 10;
            var routine = ResidentRoutine.CreateResidentRoutine(OfficeRoutine.StraightLineRoutes);
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { routine.PlanHook }), routine.System }));
            var after = engine.Step(tower.State, Array.Empty<QueuedCommand>(), 20).State;
            for (var slot = 0; slot < after.People.Id.Count; slot++)
            {
                Assert.Equal("sleeping", ResidentRoutine.DecodeResidentRoutine(TripOf(after.People, slot))?.Phase);
                Assert.Equal(wakeStep, after.People.DueStep[slot]);
            }
        }
    }
}
