using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>
    /// Port of events/vip.test.ts. The C# step changes its input in place, so random states TS reads
    /// from the input after a step are kept before the step here.
    /// </summary>
    public class VipTests
    {
        private const double Tuesday = 1;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        /// <summary>Suites on level 2 from x 20, a restaurant at x 150, stairs at x 4 unless unreachable.</summary>
        private static (TowerState State, List<string> Suites) VipTower(int suites = 1, bool reachable = true, double stars = 3)
        {
            var plan = TowerBuilder.PlainTowerPlan(2, 0, 200);
            plan.Seed = 3;
            for (var index = 0; index < suites; index++) plan.Units.Add(new PlannedUnit { Type = "suite", X = 20 + index * 10, Level = 2 });
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 20 + suites * 10 + 4, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            if (reachable) RoutingTowers.AddFlight(built.State, "stairs", 4, 1);
            built.State.Stars = stars;
            return (built.State, built.UnitIds.Take(suites).ToList());
        }

        private static StepContext ContextOf(TowerState state) => new StepContext(state);

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) => ProgressNews.NewsKeys(events);

        private static string RngJson(RngState rng) => JsonConvert.SerializeObject(rng);

        private static readonly Engine EventsOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(), new[] { TowerMagnate.Engine.Events.EventsPhase }));

        private static readonly Engine BookingOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(), new[] { Scheduler.CreateScheduler(new[] { Vip.VipBookingHook }) }));

        private static StepResult Run(TowerState state, double steps) => Step.Run(state, new QueuedCommand[0], (int)steps);

        /// <summary>Runs the 00:00 events phase of `days` days from Tuesday, forgetting each visit it opens.</summary>
        private static int MidnightRolls(double stars, int days)
        {
            var state = VipTower(stars: stars).State;
            var visits = 0;
            for (var day = 0; day < days; day++)
            {
                state.VipVisit = null;
                state.Step = At(Tuesday + day, 0) - 1;
                var rngBefore = RngJson(state.Rng);
                state = EventsOnly.Step(state, new QueuedCommand[0], 1).State;
                if (state.VipVisit != null) visits += 1;
                if (stars != 3) Assert.Equal(rngBefore, RngJson(state.Rng));
            }
            return visits;
        }

        private static List<double> CheckIns(IEnumerable<EngineEvent> events) =>
            events.OfType<HotelCheckInEvent>().Select(checkIn => checkIn.Nights).ToList();

        private static int VipSlot(TowerState state)
        {
            var personId = state.VipVisit?.PersonId;
            return personId == null ? -1 : People.SlotOfPerson(state.People, personId.Value);
        }

        [Theory(DisplayName = "never rolls at stars")]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        public void NeverRolls(double stars) => Assert.Equal(0, MidnightRolls(stars, 50));

        [Fact(DisplayName = "opens about one visit every 5 days at 3 stars over 900 days")]
        public void OneEveryFiveDays()
        {
            var visits = MidnightRolls(3, 900);
            Assert.True(visits >= 150);
            Assert.True(visits <= 210);
        }

        [Fact(DisplayName = "has chances of 8, 12 ... 84 percent for rolls 1 to 20 and 100 on roll 21")]
        public void Chances()
        {
            var chances = Enumerable.Range(0, 21).Select(dryDays => Vip.VipRollPercent(dryDays)).ToList();
            Assert.Equal(Enumerable.Range(0, 20).Select(i => 8.0 + 4 * i).ToList(), chances.Take(20).ToList());
            Assert.Equal(100, chances[20]);
        }

        [Fact(DisplayName = "waits 5.16 days on average and visits every tower by day 21 over 1,000 towers")]
        public void AverageWait()
        {
            var totalWait = 0;
            for (var seed = 1; seed <= 1000; seed++)
            {
                var state = VipTower().State;
                state.Rng = State.CreateTower(seed).Rng;
                var wait = 0;
                while (state.VipVisit == null)
                {
                    wait += 1;
                    state.Step = At(Tuesday + wait, 0) - 1;
                    state = EventsOnly.Step(state, new QueuedCommand[0], 1).State;
                }
                totalWait += wait;
                Assert.True(wait <= 21);
            }
            Assert.True(totalWait / 1000.0 > 4.86);
            Assert.True(totalWait / 1000.0 < 5.46);
        }

        [Fact(DisplayName = "counts failed rolls and resets the counter on a VIP day")]
        public void DryDayCounter()
        {
            var state = VipTower().State;
            state.VipDryDays = 20;
            state.Step = At(Tuesday, 0) - 1;
            var after = EventsOnly.Step(state, new QueuedCommand[0], 1).State;
            Assert.NotNull(after.VipVisit);
            Assert.Equal(0, after.VipDryDays);
            var dry = VipTower().State;
            dry.Step = At(Tuesday, 0) - 1;
            dry.VipDryDays = 0;
            var rolled = dry;
            for (var day = 0; day < 40 && rolled.VipVisit == null; day++)
            {
                var before = rolled.VipDryDays;
                rolled.Step = At(Tuesday + day, 0) - 1;
                rolled = EventsOnly.Step(rolled, new QueuedCommand[0], 1).State;
                if (rolled.VipVisit == null) Assert.Equal(before + 1, rolled.VipDryDays);
            }
            Assert.Equal(0, rolled.VipDryDays);
        }

        [Fact(DisplayName = "keeps the counter when the rating is not 3 stars")]
        public void KeepsCounter()
        {
            var state = VipTower(stars: 2).State;
            state.VipDryDays = 7;
            state.Step = At(Tuesday, 0) - 1;
            Assert.Equal(7, EventsOnly.Step(state, new QueuedCommand[0], 1).State.VipDryDays);
        }

        [Fact(DisplayName = "is the same for the same seed")]
        public void SameSeed()
        {
            string RunOnce()
            {
                var state = VipTower().State;
                state.Step = At(Tuesday, 0) - 1;
                return Serialization.SerializeState(EventsOnly.Step(state, new QueuedCommand[0], 1).State);
            }
            Assert.Equal(RunOnce(), RunOnce());
        }

        [Fact(DisplayName = "does not roll while a visit is in progress")]
        public void NoRollDuringVisit()
        {
            var state = VipTower().State;
            var visit = Vip.OpenVipVisit(state, Tuesday + 1);
            state.Step = At(Tuesday + 1, 0) - 1;
            var rngBefore = RngJson(state.Rng);
            var after = EventsOnly.Step(state, new QueuedCommand[0], 1).State;
            Assert.Equal(rngBefore, RngJson(after.Rng));
            Assert.Equal(0, after.VipDryDays);
            Assert.Null(Vip.OpenVipVisit(after, Tuesday + 1));
            Assert.Equal(3, visit?.StartedAtStars);
        }

        [Fact(DisplayName = "books today when forced before 12:00 and tomorrow after")]
        public void ForcedBooking()
        {
            var state = VipTower().State;
            state.Step = At(Tuesday, 11, 59);
            Assert.Equal(Tuesday, Vip.OpenVipVisitNow(state)?.Day);
            state.VipVisit = null;
            state.Step = At(Tuesday, 12);
            Assert.Equal(Tuesday + 1, Vip.OpenVipVisitNow(state)?.Day);
        }

        [Fact(DisplayName = "books the clean free suite with the lowest unit id")]
        public void BooksLowestFreeSuite()
        {
            var (state, suites) = VipTower(suites: 3);
            string first = suites[0], second = suites[1];
            var busy = state.Units[first].Hotel;
            if (busy != null) busy.ArrivalStep = At(Tuesday, 15);
            Vip.OpenVipVisit(state, Tuesday);
            state.Step = At(Tuesday, 12) - 1;
            var result = BookingOnly.Step(state, new QueuedCommand[0], 1);
            Assert.Equal(second, result.State.VipVisit?.UnitId);
            var arrival = result.State.Units[second].Hotel?.ArrivalStep ?? 0;
            Assert.True(arrival >= At(Tuesday, 17));
            Assert.True(arrival < At(Tuesday, 21));
            Assert.Equal(new List<string> { "news.vipArrives" }, NewsKeys(result.Events));
        }

        [Fact(DisplayName = "fails with no clean free suite and leaves the flag alone")]
        public void NoCleanSuite()
        {
            var (state, suites) = VipTower();
            var room = state.Units[suites[0]].Hotel;
            if (room != null) room.State = "dirty";
            state.VipApproved = true;
            Vip.OpenVipVisit(state, Tuesday);
            state.Step = At(Tuesday, 12) - 1;
            var result = BookingOnly.Step(state, new QueuedCommand[0], 1);
            Assert.Null(result.State.VipVisit);
            Assert.True(result.State.VipApproved);
            Assert.Equal(new List<string> { "news.vipNoSuite" }, NewsKeys(result.Events));
        }

        [Fact(DisplayName = "leaves the suite of the state it was given unchanged")]
        public void SuiteObjectUnchanged()
        {
            // TS copies a unit before it writes it, so the input state keeps its suite. The C# step
            // changes the state in place by design, so this steps a clone and checks the original.
            var (state, suites) = VipTower();
            Vip.OpenVipVisit(state, Tuesday);
            state.Step = At(Tuesday, 12) - 1;
            var before = JsonConvert.SerializeObject(state.Units[suites[0]], Serialization.Settings);
            var after = BookingOnly.Step(state.Clone(), new QueuedCommand[0], 1).State;
            Assert.NotNull(after.Units[suites[0]].Hotel?.ArrivalStep);
            Assert.Equal(before, JsonConvert.SerializeObject(state.Units[suites[0]], Serialization.Settings));
        }

        [Fact(DisplayName = "books before the hotel rolls of the same step")]
        public void BooksBeforeHotelRolls()
        {
            var (state, suites) = VipTower();
            Vip.OpenVipVisit(state, Tuesday);
            state.Step = At(Tuesday, 12) - 1;
            Assert.Equal(suites[0], Run(state, 1).State.VipVisit?.UnitId);
        }

        private static TowerState VisitWithStress(double stress, double startedAtStars = 3)
        {
            var state = VipTower().State;
            var visit = Vip.OpenVipVisit(state, Tuesday)!;
            visit.StartedAtStars = startedAtStars;
            visit.UnitId = "u1";
            visit.PersonId = 99;
            state.TripLedger.Set("99", new List<double> { 10, stress - 1, 20, stress + 1, 30, stress });
            return state;
        }

        [Fact(DisplayName = "approves at an average of 89 steps and sets the flag")]
        public void ApprovesAt89()
        {
            var state = VisitWithStress(89);
            var run = ContextOf(state);
            Vip.VipLeftTower(run, 99, true);
            Assert.Equal("approved", state.VipVisit?.Outcome);
            Assert.True(state.VipApproved);
            Assert.Equal(new List<string> { "news.vipApproved" }, NewsKeys(run.Events));
        }

        [Fact(DisplayName = "rejects at an average of 90 steps")]
        public void RejectsAt90()
        {
            var state = VisitWithStress(90);
            var run = ContextOf(state);
            Vip.VipLeftTower(run, 99, true);
            Assert.Equal("rejected", state.VipVisit?.Outcome);
            Assert.False(state.VipApproved);
            Assert.Equal(new List<string> { "news.vipRejected" }, NewsKeys(run.Events));
        }

        [Fact(DisplayName = "rejects a calm VIP who did not leave through an entrance")]
        public void RejectsWithoutEntrance()
        {
            var state = VisitWithStress(10);
            Vip.VipLeftTower(ContextOf(state), 99, false);
            Assert.Equal("rejected", state.VipVisit?.Outcome);
        }

        [Fact(DisplayName = "does not set the flag for a visit that started at another rating")]
        public void OtherRating()
        {
            var state = VisitWithStress(10, 4);
            Vip.VipLeftTower(ContextOf(state), 99, true);
            Assert.Equal("approved", state.VipVisit?.Outcome);
            Assert.False(state.VipApproved);
        }

        [Fact(DisplayName = "never clears the flag on a rejection and judges a visit once")]
        public void JudgesOnce()
        {
            var state = VisitWithStress(200);
            state.VipApproved = true;
            var run = ContextOf(state);
            Vip.EndVipVisit(run, false);
            Vip.EndVipVisit(run, true);
            Assert.Equal("rejected", state.VipVisit?.Outcome);
            Assert.True(state.VipApproved);
            Assert.Equal(new List<string> { "news.vipRejected" }, NewsKeys(run.Events));
        }

        /// <summary>Opens a visit for Tuesday and runs the tower from just before its 12:00 booking.</summary>
        private static (TowerState State, List<string> Suites) StartVisit(bool reachable = true)
        {
            var tower = VipTower(reachable: reachable);
            Vip.OpenVipVisit(tower.State, Tuesday);
            tower.State.Step = At(Tuesday, 12) - 1;
            return tower;
        }

        [Fact(DisplayName = "comes, pays one night, dines, leaves the next morning and approves the visit")]
        public void FullStay()
        {
            var (start, suites) = StartVisit();
            var suite = suites[0];
            var state = Run(start, At(Tuesday, 17) - start.Step).State;
            var phases = new HashSet<string>();
            double populationWhileIn = 0;
            var events = new List<EngineEvent>();
            while (state.Step < At(Tuesday + 1, 11))
            {
                var result = Run(state, Calendar.StepsPerMinute);
                state = result.State;
                events.AddRange(result.Events);
                var slot = VipSlot(state);
                if (slot < 0) continue;
                Assert.Equal(HotelGuestTrip.VipKind, state.People.Kind[slot]);
                var phase = HotelGuestTrip.GuestRoutineAt(state.People, slot)?.Phase;
                if (phase != null) phases.Add(phase);
                if (state.Units[suite].Hotel?.StayEndStep != null) populationWhileIn = Population.PopulationOf(state).Hotel;
            }
            Assert.Contains("atVenue", phases);
            Assert.Equal(1, populationWhileIn);
            Assert.True(state.VipApproved);
            Assert.Contains("news.vipApproved", NewsKeys(events));
            Assert.Null(state.VipVisit);
            Assert.Equal(new List<double> { 1 }, CheckIns(events));
            Assert.Equal(0, state.Parking.Spaces.Count);
        }

        [Fact(DisplayName = "rejects a VIP who cannot reach the suite by 23:00")]
        public void UnreachableSuite()
        {
            var (start, suites) = StartVisit(reachable: false);
            var result = Run(start, At(Tuesday, 23, 1) - start.Step);
            Assert.Contains("news.vipRejected", NewsKeys(result.Events));
            Assert.False(result.State.VipApproved);
            Assert.Null(result.State.VipVisit);
            Assert.Null(result.State.Units[suites[0]].Hotel?.StayEndStep);
        }

        [Fact(DisplayName = "rejects the visit when the suite is demolished during the stay")]
        public void SuiteDemolished()
        {
            var (start, suites) = StartVisit();
            var suite = suites[0];
            var state = Run(start, At(Tuesday, 22) - start.Step).State;
            Assert.NotNull(state.Units[suite].Hotel?.StayEndStep);
            var demolish = new QueuedCommand { Id = "c1", Command = new DemolishCommand { Target = new DemolishUnit { Id = suite } } };
            var result = Step.Run(state, new[] { demolish }, 1);
            state = result.State;
            Assert.True(result.Results[0].Ok);
            Assert.Contains("news.vipRejected", NewsKeys(result.Events));
            Assert.False(state.VipApproved);
            Assert.Null(state.VipVisit);
        }

        [Fact(DisplayName = "still pays the suite on a visit after approval and leaves the flag set")]
        public void PaysAfterApproval()
        {
            var (start, _) = StartVisit();
            start.VipApproved = true;
            var result = Run(start, At(Tuesday, 22) - start.Step);
            Assert.NotNull(result.State.VipVisit?.PersonId);
            Assert.Equal(new List<double> { 1 }, CheckIns(result.Events));
            var later = Run(result.State, At(Tuesday + 1, 11) - result.State.Step);
            Assert.True(later.State.VipApproved);
            var checkOut = Assert.Single(later.Events.OfType<HotelCheckOutEvent>());
            Assert.Equal(1, checkOut.Nights);
            Assert.Equal(Balance.HotelNightlyPrice["suite"].Normal, checkOut.Paid);
        }

        private static TowerPlan SubwayPlan(double seed, IEnumerable<PlannedUnit> extraRooms)
        {
            var plan = new TowerPlan
            {
                Seed = seed,
                Lobby = (0, 200, null),
                Floors =
                {
                    new PlannedFloors { From = 2, To = 2, X0 = 0, X1 = 200 },
                    new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = 200 },
                },
                Units = { new PlannedUnit { Type = "suite", X = 20, Level = 2 } },
                Shafts = { new PlannedShaft { Type = "standard", X = 124, Bottom = -7, Top = 2 } },
            };
            plan.Units.AddRange(extraRooms);
            plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 150, Level = 2 });
            plan.Units.Add(new PlannedUnit { Type = "subway-station", X = 10, Level = -9 });
            return plan;
        }

        [Fact(DisplayName = "never uses the subway, arriving or leaving, with a station in the tower")]
        public void NeverSubway()
        {
            for (var seed = 1; seed <= 12; seed++)
            {
                var built = TowerBuilder.BuildTower(SubwayPlan(seed, new PlannedUnit[0]));
                Assert.Equal(3, built.UnitIds.Count);
                var state = built.State;
                state.Stars = 3;
                Vip.OpenVipVisit(state, Tuesday);
                state.Step = At(Tuesday, 12) - 1;
                var current = state;
                var seen = false;
                while (current.Step < At(Tuesday + 1, 11))
                {
                    current = Run(current, Calendar.StepsPerMinute).State;
                    var slot = VipSlot(current);
                    if (slot < 0) continue;
                    seen = true;
                    Assert.True(current.People.Level[slot] >= 1);
                }
                Assert.True(seen);
            }
        }

        [Fact(DisplayName = "stays on the street while other hotel guests in the same tower use the subway")]
        public void StreetWhileOthersUseSubway()
        {
            var rooms = Enumerable.Range(0, 8)
                .Select(index => new PlannedUnit { Type = index % 2 == 0 ? "single-room" : "double-room", X = 40 + index * 10, Level = 2 })
                .ToList();
            var guestsBySubway = 0;
            var visitsSeen = 0;
            for (var seed = 1; seed <= 12; seed++)
            {
                var state = TowerBuilder.BuildTower(SubwayPlan(seed, rooms)).State;
                state.Stars = 3;
                Vip.OpenVipVisit(state, Tuesday);
                state.Step = At(Tuesday, 12) - 1;
                var current = state;
                var vipSeen = false;
                var subwayGuests = new HashSet<double>();
                while (current.Step < At(Tuesday + 1, 11))
                {
                    current = Run(current, Calendar.StepsPerMinute).State;
                    var vip = VipSlot(current);
                    var pool = current.People;
                    for (var slot = 0; slot < pool.Id.Count; slot++)
                    {
                        if (HotelGuestTrip.GuestRoutineAt(pool, slot) == null) continue;
                        if (slot == vip)
                        {
                            vipSeen = true;
                            Assert.True(pool.Level[slot] >= 1);
                        }
                        else if (pool.Level[slot] < 0)
                        {
                            subwayGuests.Add(pool.Id[slot]);
                        }
                    }
                }
                if (vipSeen) visitsSeen += 1;
                guestsBySubway += subwayGuests.Count;
            }
            Assert.True(visitsSeen >= 10);
            Assert.True(guestsBySubway > 0);
        }
    }
}
