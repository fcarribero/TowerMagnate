using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of hotel-guests.test.ts.</summary>
    public class HotelGuestsTests
    {
        private const double Tuesday = 1;
        private static readonly string[] RoomTypes = { "single-room", "double-room", "suite" };
        private const int RoomsPerLevel = 10;

        internal static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        internal static double MinuteOf(double stepNumber) =>
            Math.Floor((stepNumber % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        internal static HotelRoom HotelOf(TowerState tower, string id)
        {
            var hotel = tower.Units.TryGetValue(id, out var unit) ? unit.Hotel : null;
            if (hotel == null) throw new InvalidOperationException(id + " is not a hotel room");
            return hotel;
        }

        private static List<string> RoomIds(TowerState tower) =>
            tower.Units.Values.Where(unit => unit.Hotel != null).Select(unit => unit.Id).ToList();

        private static StepResult Run(Engine engine, TowerState state, double steps) =>
            engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps);

        private static StepResult RunTower(TowerState state, double steps) =>
            Step.Run(state, Array.Empty<QueuedCommand>(), (int)steps);

        /// <summary>Ten rooms a level from level 2 up, over a lobby, reachable by stairs unless `reachable` is false.</summary>
        internal static (TowerState State, List<string> Rooms) HotelTower(int rooms = 10, double seed = 1, bool reachable = true, bool venues = false)
        {
            var levels = 1 + Math.Ceiling(rooms / (double)RoomsPerLevel);
            var plan = TowerBuilder.PlainTowerPlan(levels, 0, venues ? 200 : 20 + RoomsPerLevel * 10);
            plan.Seed = seed;
            for (var index = 0; index < rooms; index++)
            {
                plan.Units.Add(new PlannedUnit
                {
                    Type = RoomTypes[index % RoomTypes.Length],
                    X = 20 + (index % RoomsPerLevel) * 10,
                    Level = 2 + Math.Floor(index / (double)RoomsPerLevel),
                });
            }
            if (venues)
            {
                plan.Units.Add(new PlannedUnit { Type = "restaurant", X = 150, Level = 2 });
                plan.Units.Add(new PlannedUnit { Type = "fast-food", X = 180, Level = 2 });
            }
            var built = TowerBuilder.BuildTower(plan);
            if (reachable) RoutingTowers.AddFlight(built.State, "stairs", 4, 1);
            return (built.State, built.UnitIds);
        }

        private static readonly Engine BookingOnly = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new[] { Scheduler.CreateScheduler(new[] { HotelGuests.CreateHotelGuests().BookingHook }) }));

        /// <summary>Runs the 12:00 roll `rounds` times over every room with the given grade, counting bookings.</summary>
        private static (int Rolls, List<double> Arrivals) NoonRolls(string? grade, int rounds)
        {
            var state = HotelTower(rooms: 50, seed: 7).State;
            var arrivals = new List<double>();
            var rolls = 0;
            for (var round = 0; round < rounds; round++)
            {
                foreach (var id in RoomIds(state))
                {
                    var unit = state.Units[id];
                    unit.Evaluation = grade;
                    unit.Hotel!.ArrivalStep = null;
                    unit.Hotel.RollDue = false;
                }
                state.Step = At(Tuesday + round, 12) - 1;
                state = Run(BookingOnly, state, 1).State;
                foreach (var id in RoomIds(state))
                {
                    rolls += 1;
                    var arrival = HotelOf(state, id).ArrivalStep;
                    if (arrival != null) arrivals.Add(arrival.Value);
                }
            }
            return (rolls, arrivals);
        }

        private static double Share(double count, double total) => 100 * count / total;

        [Theory(DisplayName = "books %s rooms within 3 points of %i%%")]
        [InlineData("good", 90)]
        [InlineData("fair", 70)]
        [InlineData("poor", 40)]
        [InlineData(null, 80)]
        public void BookingShare(string? grade, double percent)
        {
            var (rolls, arrivals) = NoonRolls(grade, 40);
            Assert.Equal(2000, rolls);
            Assert.True(Math.Abs(Share(arrivals.Count, rolls) - percent) <= 3);
        }

        [Fact(DisplayName = "draws 12:00 arrivals 25/55/20 over 12:00-17:00, 17:00-21:00 and 21:00-22:30")]
        public void NoonArrivalWindow()
        {
            var bookings = NoonRolls("good", 23).Arrivals.Take(1000).ToList();
            Assert.Equal(1000, bookings.Count);
            var minutes = bookings.Select(MinuteOf).ToList();
            var early = minutes.Count(minute => minute >= 12 * 60 && minute < 17 * 60);
            var evening = minutes.Count(minute => minute >= 17 * 60 && minute < 21 * 60);
            var late = minutes.Count(minute => minute >= 21 * 60 && minute < 22 * 60 + 30);
            Assert.Equal(1000, early + evening + late);
            Assert.True(Math.Abs(Share(early, 1000) - 25) <= 3);
            Assert.True(Math.Abs(Share(evening, 1000) - 55) <= 3);
            Assert.True(Math.Abs(Share(late, 1000) - 20) <= 3);
            Assert.True(bookings.All(arrival => arrival % Calendar.StepsPerMinute == 0));
        }

        [Fact(DisplayName = "never books a dirty, occupied or infested room, nor one already booked")]
        public void NeverBooksUnavailableRooms()
        {
            var built = HotelTower(rooms: 4);
            var state = built.State;
            var (dirty, occupied, infested, booked) = (built.Rooms[0], built.Rooms[1], built.Rooms[2], built.Rooms[3]);
            HotelOf(state, dirty).State = "dirty";
            HotelOf(state, occupied).State = "occupied";
            HotelOf(state, occupied).StayEndStep = At(9, 10);
            HotelOf(state, infested).State = "infested";
            HotelOf(state, booked).ArrivalStep = At(Tuesday, 20);
            for (var day = Tuesday; day < Tuesday + 30; day++)
            {
                state.Step = At(day, 12) - 1;
                state = Run(BookingOnly, state, 1).State;
            }
            Assert.Null(HotelOf(state, dirty).ArrivalStep);
            Assert.Null(HotelOf(state, occupied).ArrivalStep);
            Assert.Null(HotelOf(state, infested).ArrivalStep);
            Assert.Equal(At(Tuesday, 20), HotelOf(state, booked).ArrivalStep);
        }

        private static readonly Engine LateRolls = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(), new[] { HotelGuests.CreateHotelGuests().System }));

        [Fact(DisplayName = "rolls a room that becomes clean at 15:00 at once, arriving in [15:30, 22:30)")]
        public void LateRoll()
        {
            var minutes = new List<double>();
            for (var seed = 1; minutes.Count < 200; seed++)
            {
                var (state, rooms) = HotelTower(rooms: 1, seed: seed);
                state.Step = At(Tuesday, 15) - 1;
                var after = Run(LateRolls, state, 1).State;
                var hotel = HotelOf(after, rooms[0]);
                Assert.False(hotel.RollDue);
                if (hotel.ArrivalStep != null) minutes.Add(MinuteOf(hotel.ArrivalStep.Value));
            }
            Assert.True(minutes.Min() >= 15 * 60 + 30);
            Assert.True(minutes.Max() < 22 * 60 + 30);
        }

        [Fact(DisplayName = "waits for the next 12:00 when the room becomes clean at 21:00 or later")]
        public void WaitsForNoon()
        {
            var guests = HotelGuests.CreateHotelGuests();
            var rollsOnly = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(new[] { guests.BookingHook }), guests.System }));
            var (state, rooms) = HotelTower(rooms: 1);
            var room = rooms[0];
            state.Step = At(Tuesday, 21) - 1;
            var beforeNoon = Run(rollsOnly, state, At(Tuesday + 1, 12) - 1 - state.Step).State;
            Assert.True(HotelOf(beforeNoon, room).RollDue);
            Assert.Null(HotelOf(beforeNoon, room).ArrivalStep);
            var atNoon = Run(rollsOnly, beforeNoon, 1).State;
            Assert.False(HotelOf(atNoon, room).RollDue);
        }

        private static void ExpectSameRoutine(GuestRoutine expected, GuestRoutine? actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Phase, actual!.Phase);
            Assert.Equal(expected.Venue, actual.Venue);
            Assert.Equal(expected.Slots, actual.Slots);
        }

        [Fact(DisplayName = "round-trips every phase with the largest slots and venue")]
        public void RoutineRoundTrip()
        {
            var routine = new GuestRoutine { Phase = "leaveRetry", Venue = 99_999, Slots = new double[] { 1440, 1440, 1440 } };
            ExpectSameRoutine(routine, HotelGuestTrip.DecodeGuestRoutine(HotelGuestTrip.EncodeGuestRoutine(routine)));
            var arriving = new GuestRoutine { Phase = "arriving", Venue = 0, Slots = new double[] { 0, 0, 0 } };
            ExpectSameRoutine(arriving, HotelGuestTrip.DecodeGuestRoutine(HotelGuestTrip.EncodeGuestRoutine(arriving)));
        }

        [Fact(DisplayName = "packs a sleeping routine with no intentions into a number that is not zero")]
        public void SleepingRoutineIsNotZero()
        {
            var routine = new GuestRoutine { Phase = "sleeping", Venue = 0, Slots = new double[] { 0, 0, 0 } };
            var packed = HotelGuestTrip.EncodeGuestRoutine(routine);
            Assert.NotEqual(0, packed);
            ExpectSameRoutine(routine, HotelGuestTrip.DecodeGuestRoutine(packed));
        }

        internal sealed class StayWatch
        {
            public List<(string Room, double Step)> CheckIns { get; } = new List<(string, double)>();
            public List<(string Room, double Step)> CheckOuts { get; } = new List<(string, double)>();
            /// <summary>Steps at which a guest on the check-out day started walking out.</summary>
            public List<double> Departures { get; } = new List<double>();
            /// <summary>Steps at which a guest appeared at the entrance.</summary>
            public List<double> Arrivals { get; } = new List<double>();
            /// <summary>Steps at which a guest started each phase.</summary>
            public List<(string Phase, double Step)> PhaseStarts { get; } = new List<(string, double)>();
            /// <summary>Any step at which a dirty or infested room held a booking.</summary>
            public int DirtyBookings { get; set; }
        }

        /// <summary>Every day at 11:00 a stand-in for the maids cleans every dirty room.</summary>
        internal static readonly SimulationSystem CleanAtEleven = context =>
        {
            var state = context.State;
            if (state.Step % Clock.StepsPerDay != At(0, 11)) return;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Hotel?.State != "dirty") continue;
                unit.Hotel.State = "clean";
                unit.Hotel.RollDue = true;
            }
        };

        private static SimulationSystem Watcher(StayWatch watch)
        {
            var previousIds = new HashSet<double>();
            var departed = new HashSet<double>();
            var phases = new Dictionary<double, string>();
            return context =>
            {
                var state = context.State;
                foreach (var engineEvent in context.Events)
                {
                    if (engineEvent is HotelCheckInEvent checkIn) watch.CheckIns.Add((checkIn.UnitId, checkIn.Step));
                    if (engineEvent is HotelCheckOutEvent checkOut) watch.CheckOuts.Add((checkOut.UnitId, checkOut.Step));
                }
                context.Events.Clear();
                var pool = state.People;
                var ids = new HashSet<double>();
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var routine = HotelGuestTrip.GuestRoutineAt(pool, slot);
                    if (routine == null) continue;
                    var id = pool.Id[slot];
                    ids.Add(id);
                    if (!previousIds.Contains(id)) watch.Arrivals.Add(state.Step);
                    if (!phases.TryGetValue(id, out var phase) || phase != routine.Phase)
                    {
                        phases[id] = routine.Phase;
                        watch.PhaseStarts.Add((routine.Phase, state.Step));
                    }
                    if (routine.Phase == "leaving" && departed.Add(id)) watch.Departures.Add(state.Step);
                }
                previousIds = ids;
                foreach (var unit in state.Units.Values)
                {
                    var hotel = unit.Hotel;
                    if (hotel != null && hotel.State != "clean" && hotel.ArrivalStep != null) watch.DirtyBookings += 1;
                }
            };
        }

        internal static (StayWatch Watch, TowerState State) RunHotelWeek(TowerState tower, int days, bool cleaning = true)
        {
            var watch = new StayWatch();
            var systems = new List<SimulationSystem>();
            if (cleaning) systems.Add(CleanAtEleven);
            systems.AddRange(Step.TowerSystems);
            systems.Add(Watcher(watch));
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), systems));
            var result = engine.RunDays(tower, days);
            return (watch, result.State);
        }

        public sealed class WeekOfGuests
        {
            internal readonly StayWatch Watch;
            internal readonly TowerState State;

            public WeekOfGuests()
            {
                var tower = HotelTower(rooms: 10, seed: 3).State;
                (Watch, State) = RunHotelWeek(tower, 7);
            }
        }

        public sealed class HotelGuestsOverAWeek : IClassFixture<WeekOfGuests>
        {
            private readonly WeekOfGuests _week;

            public HotelGuestsOverAWeek(WeekOfGuests week) => _week = week;

            [Fact(DisplayName = "checks parties in from 12:00 to 22:30 and never books a dirty room")]
            public void CheckInWindow()
            {
                var watch = _week.Watch;
                Assert.True(watch.CheckIns.Count > 10);
                foreach (var (_, checkIn) in watch.CheckIns)
                {
                    Assert.True(MinuteOf(checkIn) >= 12 * 60);
                    Assert.True(MinuteOf(checkIn) < 23 * 60);
                }
                foreach (var arrival in watch.Arrivals)
                {
                    Assert.True(MinuteOf(arrival) >= 12 * 60);
                    Assert.True(MinuteOf(arrival) < 22 * 60 + 30);
                }
                Assert.Equal(0, watch.DirtyBookings);
            }

            [Fact(DisplayName = "ends every stay between 07:00 and 10:00 with guests walking out from 06:50 to 10:00")]
            public void CheckOutWindow()
            {
                var watch = _week.Watch;
                Assert.True(watch.CheckOuts.Count > 5);
                var minutes = new HashSet<double>();
                foreach (var (_, checkOut) in watch.CheckOuts)
                {
                    Assert.True(MinuteOf(checkOut) >= 7 * 60);
                    Assert.True(MinuteOf(checkOut) <= 10 * 60);
                    minutes.Add(MinuteOf(checkOut));
                }
                Assert.True(minutes.Count > 1);
                Assert.True(watch.Departures.Count > 5);
                foreach (var departure in watch.Departures)
                {
                    Assert.True(MinuteOf(departure) >= 6 * 60 + 50);
                    Assert.True(MinuteOf(departure) <= 10 * 60);
                }
            }

            [Fact(DisplayName = "files the guests trips of each stay in the room ledger")]
            public void FilesStayTrips()
            {
                var state = _week.State;
                var lastCheckIn = new Dictionary<string, double>();
                var order = new List<string>();
                foreach (var (room, checkIn) in _week.Watch.CheckIns)
                {
                    if (!lastCheckIn.ContainsKey(room)) order.Add(room);
                    lastCheckIn[room] = checkIn;
                }
                foreach (var room in order)
                {
                    var checkIn = lastCheckIn[room];
                    var ledger = state.UnitLedger.TryGetValue(room, out var found) ? found : new List<double>();
                    var ends = ledger.Where((_, index) => index % 2 == 0).ToList();
                    Assert.NotEmpty(ends);
                    Assert.True(ends.All(end => end >= checkIn));
                    Assert.Contains(checkIn, ends);
                }
                var graded = _week.Watch.CheckOuts.Select(checkOut => state.Units.TryGetValue(checkOut.Room, out var unit) ? unit.Evaluation : null);
                Assert.True(graded.All(grade => grade != null));
            }

            [Fact(DisplayName = "holds only the guests of rooms with a stay at the end of the week")]
            public void OnlyStayingGuests()
            {
                var state = _week.State;
                var pool = state.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var routine = HotelGuestTrip.GuestRoutineAt(pool, slot);
                    if (routine == null) continue;
                    state.Units.TryGetValue("u" + JsNumber.ToJsString(pool.HomeUnit[slot]), out var room);
                    Assert.NotNull(room?.Hotel?.StayEndStep);
                }
            }
        }

        [Fact(DisplayName = "gives up at 23:00 unpaid, and the room rolls again at 12:00 next day")]
        public void NoRouteGivesUp()
        {
            var (tower, rooms) = HotelTower(rooms: 1, reachable: false, seed: 2);
            var room = rooms[0];
            var state = tower;
            var bookedDay = -1;
            for (var day = 0; day < 5 && bookedDay < 0; day++)
            {
                state = RunTower(state, At(day, 12) + 1 - state.Step).State;
                if (HotelOf(state, room).ArrivalStep != null) bookedDay = day;
            }
            Assert.True(bookedDay >= 0);
            var arrival = HotelOf(state, room).ArrivalStep!.Value;
            state = RunTower(state, arrival + 1 - state.Step).State;
            var guests = state.People.Id.Count;
            Assert.Equal(Balance.HotelPartySize["single-room"], guests);
            var money = state.Money;

            state = RunTower(state, At(bookedDay, 23) - 1 - state.Step).State;
            Assert.Equal(guests, state.People.Id.Count);
            state = RunTower(state, 1).State;
            Assert.Empty(state.People.Id);
            var hotel = HotelOf(state, room);
            Assert.Equal("clean", hotel.State);
            Assert.Null(hotel.ArrivalStep);
            Assert.Null(hotel.StayEndStep);
            Assert.Equal(money, state.Money);
            Assert.Equal(0, state.Ledger.CurrentWeek["hotel"].Income);

            state = RunTower(state, At(bookedDay + 1, 12) - 1 - state.Step).State;
            Assert.Null(HotelOf(state, room).ArrivalStep);
            var rolled = Enumerable.Range(0, 10).Select(seed =>
            {
                var copy = state.Clone();
                copy.Rng = Rng.CreateRng(seed + 1);
                return RunTower(copy, 1).State;
            }).ToList();
            Assert.Contains(rolled, after => HotelOf(after, room).ArrivalStep != null);
        }

        public sealed class WeekOfOutings
        {
            internal readonly StayWatch Watch;
            internal readonly TowerState State;

            public WeekOfOutings()
            {
                var tower = HotelTower(rooms: 10, seed: 5, venues: true).State;
                (Watch, State) = RunHotelWeek(tower, 7);
            }

            internal List<double> StartsOf(string phase) =>
                Watch.PhaseStarts.Where(start => start.Phase == phase).Select(start => MinuteOf(start.Step)).ToList();
        }

        public sealed class GuestOutings : IClassFixture<WeekOfOutings>
        {
            private readonly WeekOfOutings _week;

            public GuestOutings(WeekOfOutings week) => _week = week;

            [Fact(DisplayName = "goes out to eat from 12:30 to 21:30 and the venues count the visits")]
            public void EveningOutings()
            {
                var outings = _week.StartsOf("toVenue");
                Assert.True(outings.Count > 5);
                foreach (var minute in outings)
                {
                    Assert.True(minute >= 12 * 60 + 30);
                    Assert.True(minute < 21 * 60 + 30);
                }
                var visits = _week.State.Units.Values.Sum(unit => (unit.Venue?.Yesterday?.Visits ?? 0) + (unit.Venue?.Visits ?? 0));
                Assert.True(visits > 0);
            }

            [Fact(DisplayName = "has no morning day out, because every stay is one night and ends at check-out")]
            public void NoDayOut()
            {
                Assert.Empty(_week.StartsOf("toExit"));
                Assert.Empty(_week.StartsOf("toRoom"));
            }
        }

        private const double Right = 130;
        private const double SubwayLevel = -7;

        /// <summary>Ten rooms on level 2 and, below the lobby, a station reached by an elevator, or no station.</summary>
        private static TowerState SubwayHotel(bool station, bool reachable = true)
        {
            var plan = new TowerPlan { Seed = 6, Lobby = (0, Right, null) };
            plan.Floors.Add(new PlannedFloors { From = 2, To = 2, X0 = 0, X1 = Right });
            plan.Floors.Add(new PlannedFloors { From = -9, To = -1, X0 = 0, X1 = Right });
            for (var index = 0; index < 10; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = RoomTypes[index % RoomTypes.Length], X = 20 + index * 10, Level = 2 });
            }
            if (station) plan.Units.Add(new PlannedUnit { Type = "subway-station", X = 10, Level = -9 });
            if (reachable) plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 124, Bottom = -7, Top = 2 });
            return TowerBuilder.BuildTower(plan).State;
        }

        private sealed class EntranceLog
        {
            public List<(double Level, double Room)> Arrivals { get; } = new List<(double, double)>();
            public List<double> Exits { get; } = new List<double>();
            public List<string> CheckIns { get; } = new List<string>();
        }

        /// <summary>Where each guest appears, the level of each walk out, and the rooms that checked in.</summary>
        private static SimulationSystem EntranceWatcher(EntranceLog log)
        {
            var seen = new Dictionary<double, (double Level, string Phase)>();
            var seenOrder = new List<double>();
            return context =>
            {
                var state = context.State;
                foreach (var engineEvent in context.Events)
                {
                    if (engineEvent is HotelCheckInEvent checkIn) log.CheckIns.Add(checkIn.UnitId);
                }
                context.Events.Clear();
                var pool = state.People;
                var present = new HashSet<double>();
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var routine = HotelGuestTrip.GuestRoutineAt(pool, slot);
                    if (routine == null) continue;
                    var id = pool.Id[slot];
                    var level = pool.Level[slot];
                    present.Add(id);
                    var known = seen.TryGetValue(id, out var before);
                    if (!known)
                    {
                        log.Arrivals.Add((level, pool.HomeUnit[slot]));
                        seenOrder.Add(id);
                    }
                    if (routine.Phase == "outside" && (!known || before.Phase != "outside")) log.Exits.Add(level);
                    seen[id] = (level, routine.Phase);
                }
                foreach (var id in seenOrder.ToList())
                {
                    if (present.Contains(id)) continue;
                    if (seen[id].Phase == "leaving") log.Exits.Add(seen[id].Level);
                    seen.Remove(id);
                    seenOrder.Remove(id);
                }
            };
        }

        private static (EntranceLog Log, TowerState State) RunDays(TowerState tower, int days)
        {
            var log = new EntranceLog();
            var systems = new List<SimulationSystem> { CleanAtEleven };
            systems.AddRange(Step.TowerSystems);
            systems.Add(EntranceWatcher(log));
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), systems));
            return (log, engine.RunDays(tower, days).State);
        }

        private static EntranceLog RunWeek(bool station) => RunDays(SubwayHotel(station), 7).Log;

        [Fact(DisplayName = "brings some guests in and out by subway, and they still check in")]
        public void SubwayGuests()
        {
            var log = RunWeek(true);
            var bySubway = log.Arrivals.Where(arrival => arrival.Level == SubwayLevel).ToList();
            Assert.NotEmpty(bySubway);
            Assert.True(bySubway.Count < log.Arrivals.Count);
            Assert.True(log.Exits.Count(level => level == SubwayLevel) > 0);
            var checkedInRooms = new HashSet<double>(log.CheckIns.Select(id => double.Parse(id.Substring(1), System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Contains(bySubway, arrival => checkedInRooms.Contains(arrival.Room));
        }

        [Fact(DisplayName = "brings every guest by street without a station, still checking parties in")]
        public void StreetGuests()
        {
            var log = RunWeek(false);
            Assert.True(log.CheckIns.Count > 10);
            Assert.True(log.Arrivals.All(arrival => arrival.Level == 1));
            Assert.True(log.Exits.All(level => level == 1));
        }

        [Fact(DisplayName = "gives up at 23:00 when the rooms cannot be reached from any entrance")]
        public void UnreachableRooms()
        {
            var (log, state) = RunDays(SubwayHotel(true, false), 3);
            Assert.NotEmpty(log.Arrivals);
            Assert.Empty(log.CheckIns);
            Assert.Empty(state.People.Id);
        }

        /// <summary>One suite on level 2 and a basement with a ramp and `spaces` parking spaces, at 3 stars.</summary>
        private static (TowerState State, string Suite, List<string> Spaces) SuiteParkingTower(int spaces)
        {
            var plan = new TowerPlan { Seed = 4, Lobby = (0, 79, null) };
            plan.Floors.Add(new PlannedFloors { From = 2, To = 2, X0 = 0, X1 = 79 });
            plan.Floors.Add(new PlannedFloors { From = -1, To = -1, X0 = 0, X1 = 79 });
            plan.Units.Add(new PlannedUnit { Type = "suite", Level = 2, X = 20 });
            plan.Units.Add(new PlannedUnit { Type = "parking-ramp", Level = -1, X = 0 });
            for (var index = 0; index < spaces; index++)
            {
                plan.Units.Add(new PlannedUnit { Type = "parking-space", Level = -1, X = 16 + index * 4 });
            }
            var built = TowerBuilder.BuildTower(plan);
            RoutingTowers.AddFlight(built.State, "stairs", 4, 1);
            built.State.Stars = 3;
            return (built.State, built.UnitIds[0], built.UnitIds.Skip(2).ToList());
        }

        /// <summary>Runs to the suite party's arrival, parks guest 1's car in `space`, then runs to check-in.</summary>
        private static (TowerState State, double Driver) CheckInDriver(TowerState tower, string suite, double space)
        {
            var state = tower;
            for (var day = 0; day < 10 && HotelOf(state, suite).ArrivalStep == null; day++)
            {
                state = RunTower(state, At(day, 12) + 1 - state.Step).State;
            }
            var arrival = HotelOf(state, suite).ArrivalStep;
            if (arrival == null) throw new InvalidOperationException("The suite was never booked");
            state = RunTower(state, arrival.Value + 1 - state.Step).State;
            var driver = state.People.Id[0];
            state.Parking.Spaces.Set(JsNumber.ToJsString(driver), space);
            var lastMinute = At(Math.Floor(arrival.Value / Clock.StepsPerDay), 23);
            while (HotelOf(state, suite).StayEndStep == null && state.Step < lastMinute)
            {
                state = RunTower(state, 1).State;
            }
            Assert.NotNull(HotelOf(state, suite).StayEndStep);
            return (state, driver);
        }

        [Fact(DisplayName = "keeps the space through the stay and leaves with the car at check-out")]
        public void SuiteDriver()
        {
            var (tower, suite, spaces) = SuiteParkingTower(2);
            var firstSpace = Units.UnitNumber(spaces[0]);
            var (checkedIn, driver) = CheckInDriver(tower, suite, firstSpace);
            var driverKey = JsNumber.ToJsString(driver);
            Assert.True(checkedIn.Parking.Spaces.TryGetValue(driverKey, out var parked));
            Assert.Equal(firstSpace, parked);

            var stayEnd = HotelOf(checkedIn, suite).StayEndStep!.Value;
            var after = RunTower(checkedIn, stayEnd + 1 - checkedIn.Step).State;
            Assert.Null(HotelOf(after, suite).StayEndStep);
            Assert.False(after.Parking.Spaces.ContainsKey(driverKey));
            Assert.DoesNotContain(firstSpace, after.Parking.Spaces.Values);
        }

        public sealed class GuestSleepRun
        {
            internal readonly List<double> Sleepers = new List<double>();
            internal readonly List<double> InsideMidday = new List<double>();
            internal readonly StayWatch Log;

            public GuestSleepRun()
            {
                var tower = HotelTower(rooms: 10, seed: 5, venues: true).State;
                SimulationSystem watch = context =>
                {
                    var state = context.State;
                    var pool = state.People;
                    for (var slot = 0; slot < pool.Id.Count; slot++)
                    {
                        var phase = HotelGuestTrip.GuestRoutineAt(pool, slot)?.Phase;
                        if (phase == null) continue;
                        var minute = MinuteOf(state.Step);
                        if (phase == "sleeping" && state.Step % Calendar.StepsPerMinute == 0) Sleepers.Add(minute);
                        var stayIn = phase == "room" || phase == "sleeping";
                        if (stayIn && minute >= 10 * 60 + 30 && minute < 13 * 60) InsideMidday.Add(state.Step);
                    }
                };
                var systems = new List<SimulationSystem>(Step.TowerSystems) { watch };
                var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), systems));
                // TS runs both from the same untouched tower; the C# step changes its input in place.
                Log = RunHotelWeek(tower.Clone(), 1).Watch;
                engine.RunDays(tower, 8);
            }
        }

        public sealed class GuestSleep : IClassFixture<GuestSleepRun>
        {
            private readonly GuestSleepRun _run;

            public GuestSleep(GuestSleepRun run) => _run = run;

            [Fact(DisplayName = "puts guests to sleep at night and not in the afternoon")]
            public void SleepsAtNight()
            {
                Assert.True(_run.Sleepers.Count > 100);
                foreach (var minute in _run.Sleepers) Assert.True(minute < 9 * 60 || minute >= 22 * 60);
                Assert.NotEmpty(_run.Log.CheckIns);
            }

            [Fact(DisplayName = "keeps every room empty from 10:30 to 13:00")]
            public void EmptyAtMidday() => Assert.Empty(_run.InsideMidday);
        }
    }
}
