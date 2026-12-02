using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of venue-staff.test.ts.</summary>
    public class VenueStaffTests
    {
        private static readonly double StaffKind = Array.IndexOf(Shared.People.PersonKinds, "staff");
        private const double Day = 1;
        private const int StepsPerMinute = (int)Calendar.StepsPerMinute;

        private static VenueStaffEntry StaffOf(string type) => PeopleSchedules.VenueStaff[type];

        private static (TowerState State, string Id) VenueTower(string type)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = type, X = 40, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            var id = built.UnitIds[0];
            if (type == "retail-shop")
            {
                built.State.Units[id].Lease = new Lease { AnchorStep = 0, NextDueStep = Clock.StepsPerDay * 30, WeekVisits = 0, Rent = 10_000 };
            }
            VenueStaff.AddCrew(built.State, id, planToday: false);
            return (built.State, id);
        }

        private static List<int> StaffSlots(TowerState state)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < state.People.Kind.Count; slot++)
            {
                if (state.People.Kind[slot] == StaffKind) slots.Add(slot);
            }
            return slots;
        }

        private static List<string?> Phases(TowerState state) =>
            StaffSlots(state).Select(slot => VenueStaff.StaffRoutineAt(state.People, slot)?.Phase).ToList();

        private static double GarbageOf(TowerState state, string id) =>
            state.Units.TryGetValue(id, out var unit) ? unit.Venue?.Garbage ?? 0 : 0;

        /// <summary>Runs from 00:00 of Day, one minute at a time, calling `watch` after each minute until `untilHour`.</summary>
        private static TowerState RunDay(TowerState start, double untilHour, Action<TowerState, double> watch)
        {
            var state = start.Clone();
            state.Step = Day * Clock.StepsPerDay - 1;
            state = Step.Run(state, Array.Empty<QueuedCommand>(), 1).State;
            var end = Day * Clock.StepsPerDay + untilHour * Calendar.StepsPerHour;
            while (state.Step < end)
            {
                state = Step.Run(state, Array.Empty<QueuedCommand>(), StepsPerMinute).State;
                watch(state, Math.Floor((state.Step % Clock.StepsPerDay) / Calendar.StepsPerMinute));
            }
            return state;
        }

        private static void Nothing(TowerState state, double minute) { }

        [Fact(DisplayName = "round-trips every phase and entrance")]
        public void RoundTrips()
        {
            foreach (var phase in new[] { "outside", "walkingIn", "working", "toPile", "carrying", "leaving" })
            {
                foreach (var entranceOnRight in new[] { false, true })
                {
                    var decoded = VenueStaff.DecodeStaffRoutine(VenueStaff.EncodeStaffRoutine(new StaffRoutine(phase, entranceOnRight)))!;
                    Assert.Equal(phase, decoded.Phase);
                    Assert.Equal(entranceOnRight, decoded.EntranceOnRight);
                }
            }
            Assert.Null(VenueStaff.DecodeStaffRoutine(0));
        }

        [Fact(DisplayName = "is hired to the size of the type, and only once")]
        public void HiredOnce()
        {
            var (state, id) = VenueTower("fast-food");
            Assert.Equal(StaffOf("fast-food").Crew, VenueStaff.CrewOf(state, state.Units[id]));
            Assert.Empty(VenueStaff.AddCrew(state, id));
        }

        [Fact(DisplayName = "counts as staffed when the venue has no crew at all")]
        public void StaffedWithoutCrew()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 40, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            Assert.True(VenueStaff.IsVenueStaffed(built.State, built.State.Units[built.UnitIds[0]]));
        }

        [Fact(DisplayName = "opens only once every crew member is inside, and keeps the others out of sight")]
        public void OpensWhenAllInside()
        {
            var (state, id) = VenueTower("cinema");
            var firstStaffed = -1.0;
            var sawPartial = false;
            // The crew walks in from the map edge, up to about an hour after their arrival time.
            RunDay(state, 16, (now, minute) =>
            {
                if (!now.Units.TryGetValue(id, out var unit)) return;
                var nowPhases = Phases(now);
                var working = nowPhases.Count(phase => phase == "working");
                var staffed = VenueStaff.IsVenueStaffed(now, unit);
                if (staffed) Assert.Equal(StaffOf("cinema").Crew, working);
                else if (working > 0) sawPartial = true;
                if (staffed && firstStaffed < 0) firstStaffed = minute;
                var slots = StaffSlots(now);
                for (var index = 0; index < slots.Count; index++)
                {
                    if (nowPhases[index] == "outside") Assert.True(OutsideTower.IsOutsideTower(now.People, slots[index]));
                }
            });
            Assert.True(firstStaffed >= StaffOf("cinema").Open - 60);
            Assert.True(firstStaffed <= StaffOf("cinema").Open + 120);
            Assert.True(sawPartial);
        }

        [Fact(DisplayName = "leaves the pile of a restaurant for the cleaners and sends everyone out with no bags")]
        public void RestaurantPile()
        {
            var (state, id) = VenueTower("restaurant");
            double pile = 0;
            var carried = false;
            var end = RunDay(state, 25, (now, _) =>
            {
                pile = Math.Max(pile, GarbageOf(now, id));
                carried = carried || StaffSlots(now).Any(slot => VenueStaff.IsCarryingBag(now.People, slot));
            });
            Assert.Equal(StaffOf("restaurant").Bags, pile);
            Assert.False(carried);
            Assert.Equal(StaffOf("restaurant").Bags, GarbageOf(end, id));
            foreach (var slot in StaffSlots(end)) Assert.True(OutsideTower.IsOutsideTower(end.People, slot));
        }

        [Fact(DisplayName = "keeps the crew working while a customer is still inside, then closes")]
        public void WaitsForLastCustomer()
        {
            var (state, id) = VenueTower("restaurant");
            var venue = Units.UnitNumber(id);
            var tower = RunDay(state, 22, Nothing);
            var customer = People.AddPerson(tower, new NewPerson { Kind = "customer", HomeUnit = venue, Level = 1, Column = 45 });
            var customerSlot = tower.People.Id.IndexOf(customer);
            tower.People.Trip[customerSlot] = VenueVisitors.EncodeCustomerTrip(new CustomerTrip("atVenue", CustomerEntrance.Street(false)));
            tower.People.DueStep[customerSlot] = -1;
            var pastClosing = Day * Clock.StepsPerDay + 23 * Calendar.StepsPerHour + 10 * Calendar.StepsPerMinute;
            double pile = 0;
            while (tower.Step < pastClosing)
            {
                tower = Step.Run(tower, Array.Empty<QueuedCommand>(), StepsPerMinute).State;
                pile = Math.Max(pile, GarbageOf(tower, id));
            }
            Assert.Equal(0, pile);
            Assert.True(Phases(tower).All(phase => phase == "working"));
            People.RemovePerson(tower, customer);
            var after = Step.Run(tower, Array.Empty<QueuedCommand>(), 2 * (int)Calendar.StepsPerHour).State;
            foreach (var slot in StaffSlots(after)) Assert.True(OutsideTower.IsOutsideTower(after.People, slot));
        }

        [Fact(DisplayName = "keeps a cinema pile through the new day, since only cleaners carry bags out")]
        public void CinemaPileKept()
        {
            var (state, id) = VenueTower("cinema");
            var carried = false;
            var end = RunDay(state, 26, (now, _) =>
            {
                carried = carried || StaffSlots(now).Any(slot => VenueStaff.IsCarryingBag(now.People, slot));
            });
            Assert.False(carried);
            Assert.Equal(StaffOf("cinema").Bags, GarbageOf(end, id));
        }

        [Fact(DisplayName = "posts a notice when a venue leaves garbage and the tower has no cleaning room")]
        public void GarbageNotice()
        {
            var (state, _) = VenueTower("restaurant");
            var end = RunDay(state, 25, Nothing);
            Assert.Contains("news.garbageNoCleaning", end.Notices.Select(notice => notice.Key));
        }

        [Fact(DisplayName = "posts the garbage notice once a day, however many venues close")]
        public void GarbageNoticeOncePerDay()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 40, Level = 1 });
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 70, Level = 1 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 100, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            foreach (var id in built.UnitIds) VenueStaff.AddCrew(built.State, id, planToday: false);
            var end = RunDay(built.State, 24 * 4, Nothing);
            var days = end.Notices
                .Where(notice => notice.Key == "news.garbageNoCleaning")
                .Select(notice => Math.Floor(notice.Step / Clock.StepsPerDay));
            Assert.Equal(new double[] { 1, 2, 3, 4 }, days);
        }

        // The garbage notice comes with each day's first pile, however the days are cut into step
        // calls. These tests run only the crew, so nothing else writes the venue.

        private static Engine CrewOnly()
        {
            var crew = VenueStaff.CreateVenueStaff();
            return Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { crew.PlanHook }), Trek.CreateTrekSystem(), crew.System }));
        }

        private static List<double> GarbageNoticeDays(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>()
                .Where(news => news.Key == "news.garbageNoCleaning")
                .Select(news => Math.Floor(news.Step / Clock.StepsPerDay))
                .ToList();

        /// <summary>A restaurant crew at 00:00 of Day, on a state that a step call returned.</summary>
        private static TowerState SteppedAtDayStart(Engine engine)
        {
            var (state, _) = VenueTower("restaurant");
            state.Step = Day * Clock.StepsPerDay - 1;
            return engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
        }

        [Fact(DisplayName = "posts the garbage notice for each day's pile in a step call of two days")]
        public void GarbageNoticeEachDayOfOneStepCall()
        {
            var engine = CrewOnly();
            var state = SteppedAtDayStart(engine);
            var run = engine.Step(state, Array.Empty<QueuedCommand>(), (int)(2 * Clock.StepsPerDay));
            Assert.Equal(StaffOf("restaurant").Bags, GarbageOf(run.State, VenueTower("restaurant").Id));
            Assert.Equal(new double[] { Day, Day + 1 }, GarbageNoticeDays(run.Events));
        }

        [Fact(DisplayName = "posts the garbage notice for each pile made in its own step call")]
        public void GarbageNoticeOncePerCallAcrossCalls()
        {
            var engine = CrewOnly();
            var state = SteppedAtDayStart(engine);
            var days = new List<double>();
            for (var day = 0; day < 2; day++)
            {
                days.AddRange(GarbageNoticeDays(engine.Step(state, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay).Events));
            }
            Assert.Equal(new double[] { Day, Day + 1 }, days);
        }

        [Fact(DisplayName = "posts the garbage notice in a step call on a loaded state")]
        public void GarbageNoticeOnLoadedState()
        {
            var engine = CrewOnly();
            var loaded = Serialization.FromGzip(Serialization.ToGzip(SteppedAtDayStart(engine)));
            var run = engine.Step(loaded, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay);
            Assert.Equal(StaffOf("restaurant").Bags, GarbageOf(run.State, VenueTower("restaurant").Id));
            Assert.Equal(new double[] { Day }, GarbageNoticeDays(run.Events));
        }

        [Fact(DisplayName = "posts the garbage notice in a step call where an accepted command came first")]
        public void GarbageNoticeAfterCommand()
        {
            var crew = VenueStaff.CreateVenueStaff();
            var engine = Step.CreateEngine(new EngineRules(
                Commands.TowerCommandHandlers,
                new[] { Scheduler.CreateScheduler(new[] { crew.PlanHook }), Trek.CreateTrekSystem(), crew.System }));
            var (start, id) = VenueTower("restaurant");
            start.Step = Day * Clock.StepsPerDay - 1;
            var state = engine.Step(start, Array.Empty<QueuedCommand>(), 1).State;
            var rename = new QueuedCommand { Id = "c1", Command = new RenameUnitCommand { UnitId = id, Name = "Diner" } };
            var run = engine.Step(state, new[] { rename }, (int)Clock.StepsPerDay);
            Assert.True(run.Results[0].Ok);
            Assert.Equal(StaffOf("restaurant").Bags, GarbageOf(run.State, id));
            Assert.Equal(new double[] { Day }, GarbageNoticeDays(run.Events));
        }

        [Fact(DisplayName = "posts the garbage notice for a venue finished earlier in the same step call")]
        public void GarbageNoticeForVenueFinishedInCall()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 40, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            var id = built.UnitIds[0];
            var state = built.State;
            var unit = state.Units[id];
            state.Units.Remove(id);
            state.Sites.Set(id, new ConstructionSite { Id = id, Type = unit.Type, X = unit.X, Level = unit.Level });
            var finishAt = Day * Clock.StepsPerDay + 60;
            var crew = VenueStaff.CreateVenueStaff();
            SimulationSystem finisher = context =>
            {
                if (context.State.Step == finishAt) Construction.CompleteSite(context.State, id);
            };
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { crew.PlanHook }), finisher, Trek.CreateTrekSystem(), crew.System }));
            state.Step = Day * Clock.StepsPerDay - 1;
            state = engine.Step(state, Array.Empty<QueuedCommand>(), 1).State;
            var run = engine.Step(state, Array.Empty<QueuedCommand>(), (int)Clock.StepsPerDay);
            Assert.Equal(StaffOf("restaurant").Bags, GarbageOf(run.State, id));
            Assert.Equal(new double[] { Day }, GarbageNoticeDays(run.Events));
        }

        [Fact(DisplayName = "posts the garbage notice the same way whether the day is one step call or many")]
        public void GarbageNoticeWhateverTheCalls()
        {
            var (state, _) = VenueTower("restaurant");
            var start = state.Clone();
            start.Step = Day * Clock.StepsPerDay - 1;
            static List<double> NoticeSteps(TowerState end) =>
                end.Notices.Where(notice => notice.Key == "news.garbageNoCleaning").Select(notice => notice.Step).ToList();
            var whole = Step.Run(start.Clone(), Array.Empty<QueuedCommand>(), (int)(1 + Clock.StepsPerDay)).State;
            var byMinute = RunDay(start, 24, Nothing);
            Assert.Equal(whole.Step, byMinute.Step);
            Assert.Single(NoticeSteps(whole));
            Assert.Equal(NoticeSteps(whole), NoticeSteps(byMinute));
        }

        [Fact(DisplayName = "posts no garbage notice when the tower has a cleaning room")]
        public void NoNoticeWithCleaningRoom()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 40, Level = 1 });
            plan.Units.Add(new PlannedUnit { Type = "cleaning-room", X = 10, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            VenueStaff.AddCrew(built.State, built.UnitIds[0], planToday: false);
            var end = RunDay(built.State, 25, Nothing);
            Assert.DoesNotContain("news.garbageNoCleaning", end.Notices.Select(notice => notice.Key));
        }

        [Fact(DisplayName = "lets a shop crew leave without any bags")]
        public void ShopCrewNoBags()
        {
            var (state, id) = VenueTower("retail-shop");
            var carried = false;
            var end = RunDay(state, 22, (now, _) =>
            {
                Assert.Equal(0, GarbageOf(now, id));
                carried = carried || StaffSlots(now).Any(slot => VenueStaff.IsCarryingBag(now.People, slot));
            });
            Assert.False(carried);
            foreach (var slot in StaffSlots(end)) Assert.True(OutsideTower.IsOutsideTower(end.People, slot));
        }

        [Fact(DisplayName = "tops up a venue that has no crew at 00:00 and plans its arrival")]
        public void TopsUpAtMidnight()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Units.Add(new PlannedUnit { Type = "party-hall", X = 40, Level = 1 });
            var built = TowerBuilder.BuildTower(plan);
            var id = built.UnitIds[0];
            Assert.Empty(StaffSlots(built.State));
            var after = RunDay(built.State, 1, Nothing);
            Assert.Equal(StaffOf("party-hall").Crew, StaffSlots(after).Count);
            Assert.True(Phases(after).All(phase => phase == "outside"));
            Assert.Equal(StaffOf("party-hall").Crew, VenueStaff.CrewOf(after, after.Units[id]));
        }
    }
}
