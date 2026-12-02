using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of hotel.test.ts.</summary>
    public class HotelTests
    {
        private const double Wednesday = 2;

        private static double At(double dayNumber, double hour, double minute = 0) =>
            dayNumber * Clock.StepsPerDay + Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 1, Day = 1, Hour = hour, Minute = minute });

        private static (TowerState Tower, List<string> RoomIds) TowerWithRooms(params string[] types)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            for (var index = 0; index < types.Length; index++) plan.Units.Add(new PlannedUnit { Type = types[index], X = index * 12, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            return (built.State, built.UnitIds);
        }

        internal static HotelRoom RoomIn(string state, double? stayEndStep = null) => new HotelRoom
        {
            State = state,
            StayEndStep = stayEndStep,
            CheckInStep = null,
            PaidRatio = null,
            ArrivalStep = null,
            RollDue = false,
            DirtyChecks = 0,
        };

        private sealed class Attempt
        {
            public Attempt(CheckInResult result, TowerState state, List<EngineEvent> events)
            {
                Result = result;
                State = state;
                Events = events;
            }

            public CheckInResult Result { get; }
            public TowerState State { get; }
            public List<EngineEvent> Events { get; }
        }

        private static Attempt TryCheckIn(TowerState tower, string roomId, double step)
        {
            var context = new StepContext(tower.Clone());
            context.State.Step = step;
            var result = Hotel.CheckIn(context, roomId);
            return new Attempt(result, context.State, context.Events);
        }

        private static Attempt CheckInWithSeed(TowerState tower, string roomId, double step, double seed = 1)
        {
            var seeded = tower.Clone();
            seeded.Rng = Rng.CreateRng(seed);
            return TryCheckIn(seeded, roomId, step);
        }

        /// <summary>The check-out step of a stay checked in at `checkInStep`: the next day, at the drawn minute.</summary>
        private static double CheckOutStep(string roomId, double checkInStep)
        {
            var day = Math.Floor(checkInStep / Clock.StepsPerDay) + 1;
            return day * Clock.StepsPerDay + Hotel.CheckOutMinuteOf(Units.UnitNumber(roomId), checkInStep) * Calendar.StepsPerMinute;
        }

        private static Engine HotelEngine() => Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(), new[] { Hotel.CreateHotelSystem() }));

        private static StepResult Run(Engine engine, TowerState state, double steps) =>
            engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps);

        [Fact(DisplayName = "charges nothing at check-in and the one night at the drawn check-out time the next morning")]
        public void ChargesAtCheckOut()
        {
            var (tower, roomIds) = TowerWithRooms("suite");
            var roomId = roomIds[0];
            var attempt = CheckInWithSeed(tower, roomId, At(Wednesday, 15));
            var state = attempt.State;

            Assert.True(attempt.Result.CheckedIn);
            Assert.Equal(1, attempt.Result.Nights);
            Assert.Equal(tower.Money, state.Money);
            Assert.Equal(0, state.Ledger.CurrentWeek["hotel"].Income);
            Assert.True(state.Units[roomId].Used);
            var hotel = state.Units[roomId].Hotel!;
            Assert.Equal("occupied", hotel.State);
            Assert.Equal(CheckOutStep(roomId, At(Wednesday, 15)), hotel.StayEndStep);
            Assert.Equal(At(Wednesday, 15), hotel.CheckInStep);
            Assert.Equal(1, hotel.PaidRatio);
            Assert.Equal(6_000, hotel.StayRate);
            Assert.Null(hotel.ArrivalStep);
            Assert.False(hotel.RollDue);
            Assert.Equal(0, hotel.DirtyChecks);
            Assert.Equal(Calendar.Weekdays.Thursday, Calendar.WeekdayOfDay(Wednesday + 1));
            Assert.Equal(new[] { "hotelCheckIn", "roomStateChanged" }, attempt.Events.Select(e => e.Type));

            var moneyBefore = state.Money;
            var engine = HotelEngine();
            var checkOut = CheckOutStep(roomId, At(Wednesday, 15));
            var justBefore = Run(engine, state, checkOut - 1 - state.Step);
            Assert.Equal("occupied", justBefore.State.Units[roomId].Hotel?.State);

            var atCheckOut = Run(engine, justBefore.State, 1);
            Assert.Equal(checkOut, atCheckOut.State.Step);
            Assert.Equal("dirty", atCheckOut.State.Units[roomId].Hotel?.State);
            Assert.Null(atCheckOut.State.Units[roomId].Hotel?.StayEndStep);
            Assert.Equal("good", atCheckOut.State.Units[roomId].Evaluation);
            Assert.Equal(new[] { "hotelCheckOut", "unitMoney", "roomStateChanged" }, atCheckOut.Events.Select(e => e.Type));
            var checkOutEvent = atCheckOut.Events.OfType<HotelCheckOutEvent>().First();
            Assert.Equal(1, checkOutEvent.Nights);
            Assert.Equal(6_000, checkOutEvent.Paid);
            var money = atCheckOut.Events.OfType<UnitMoneyEvent>().First();
            Assert.Equal(roomId, money.UnitId);
            Assert.Equal("hotel", money.Reason);
            Assert.Equal(6_000, atCheckOut.State.Money - moneyBefore);
            Assert.Equal(6_000, atCheckOut.State.Ledger.CurrentWeek["hotel"].Income);
        }

        [Theory(DisplayName = "locks the $%i nightly price of a %s at check-in")]
        [InlineData("single-room", "minimum", 500)]
        [InlineData("double-room", "low", 2_000)]
        [InlineData("single-room", "high", 3_000)]
        public void LocksNightlyPrice(string type, string label, double price)
        {
            _ = label;
            var (tower, roomIds) = TowerWithRooms(type);
            var roomId = roomIds[0];
            tower.Units[roomId].Price = price;
            var attempt = CheckInWithSeed(tower, roomId, At(Wednesday, 12));
            Assert.True(attempt.Result.CheckedIn);
            Assert.Equal(1, attempt.Result.Nights);
            Assert.Equal(price, attempt.State.Units[roomId].Hotel?.StayRate);
        }

        [Fact(DisplayName = "accepts 12:00 and 23:00 and refuses 11:59 and 23:01")]
        public void CheckInHours()
        {
            var (tower, roomIds) = TowerWithRooms("single-room");
            var roomId = roomIds[0];
            var early = TryCheckIn(tower, roomId, At(Wednesday, 11, 59)).Result;
            Assert.False(early.CheckedIn);
            Assert.Equal("outsideCheckInHours", early.Reason);
            Assert.True(TryCheckIn(tower, roomId, At(Wednesday, 12)).Result.CheckedIn);
            Assert.True(TryCheckIn(tower, roomId, At(Wednesday, 23)).Result.CheckedIn);
            var late = TryCheckIn(tower, roomId, At(Wednesday, 23, 1)).Result;
            Assert.False(late.CheckedIn);
            Assert.Equal("outsideCheckInHours", late.Reason);
        }

        [Fact(DisplayName = "changes nothing when a check-in is refused")]
        public void RefusalChangesNothing()
        {
            var (tower, roomIds) = TowerWithRooms("suite");
            var step = At(Wednesday, 23, 1);
            var refused = TryCheckIn(tower, roomIds[0], step);
            var expected = tower.Clone();
            expected.Step = step;
            Assert.Equal(Hash.HashState(expected), Hash.HashState(refused.State));
            Assert.Empty(refused.Events);
        }

        [Theory(DisplayName = "refuses a %s room")]
        [InlineData("dirty")]
        [InlineData("occupied")]
        [InlineData("infested")]
        public void RefusesRoom(string state)
        {
            var (tower, roomIds) = TowerWithRooms("double-room");
            var roomId = roomIds[0];
            tower.Units[roomId].Hotel = RoomIn(state, state == "occupied" ? 99_999 : (double?)null);
            var attempt = TryCheckIn(tower, roomId, At(Wednesday, 15));
            Assert.False(attempt.Result.CheckedIn);
            Assert.Equal("roomNotClean", attempt.Result.Reason);
            Assert.Equal(tower.Money, attempt.State.Money);
        }

        [Fact(DisplayName = "takes a room again once it is clean")]
        public void TakesRoomOnceClean()
        {
            var (tower, roomIds) = TowerWithRooms("single-room");
            var roomId = roomIds[0];
            tower.Units[roomId].Hotel = RoomIn("dirty");
            Assert.False(TryCheckIn(tower, roomId, At(Wednesday, 15)).Result.CheckedIn);
            tower.Units[roomId].Hotel = RoomIn("clean");
            Assert.True(TryCheckIn(tower, roomId, At(Wednesday, 15)).Result.CheckedIn);
        }

        [Fact(DisplayName = "throws for a unit that is not a hotel room")]
        public void ThrowsForOffice()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 40);
            plan.Units.Add(new PlannedUnit { Type = "office", X = 0, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            var error = Assert.Throws<InvalidOperationException>(() => Hotel.CheckIn(new StepContext(built.State), built.UnitIds[0]));
            Assert.Contains("not a hotel room", error.Message);
        }

        [Fact(DisplayName = "draws each stay a check-out time between 07:00 and 10:00 from the room and the check-in step")]
        public void CheckOutTimeRange()
        {
            var (tower, roomIds) = TowerWithRooms("single-room", "double-room", "suite");
            var minutes = new HashSet<double>();
            foreach (var roomId in roomIds)
            {
                for (var day = 0; day < 40; day++)
                {
                    var attempt = CheckInWithSeed(tower, roomId, At(day, 12 + (day % 10)));
                    var end = attempt.State.Units[roomId].Hotel!.StayEndStep!.Value;
                    var minute = (end % Clock.StepsPerDay) / Calendar.StepsPerMinute;
                    Assert.True(minute >= 7 * 60);
                    Assert.True(minute <= 10 * 60);
                    Assert.Equal(day + 1, Math.Floor(end / Clock.StepsPerDay));
                    minutes.Add(minute);
                }
            }
            Assert.True(minutes.Count > 30);
        }

        [Fact(DisplayName = "draws the same minute for the same room and check-in step and frees the room at it")]
        public void SameMinuteForSameStay()
        {
            var (tower, roomIds) = TowerWithRooms("single-room");
            var roomId = roomIds[0];
            var first = CheckInWithSeed(tower, roomId, At(Wednesday, 14));
            var second = CheckInWithSeed(tower, roomId, At(Wednesday, 14));
            Assert.Equal(second.State.Units[roomId].Hotel?.StayEndStep, first.State.Units[roomId].Hotel?.StayEndStep);
            var end = first.State.Units[roomId].Hotel!.StayEndStep!.Value;
            var engine = HotelEngine();
            var before = Run(engine, first.State, end - 1 - first.State.Step);
            Assert.Equal("occupied", before.State.Units[roomId].Hotel?.State);
            var at10 = Run(engine, before.State, 1);
            Assert.Equal("dirty", at10.State.Units[roomId].Hotel?.State);
            Assert.Contains(at10.Events, e => e.Type == "hotelCheckOut");
        }

        [Fact(DisplayName = "is one night for every draw and consumes one rng draw")]
        public void OneNightOneDraw()
        {
            var rng = Rng.CreateRng(2024);
            var reference = Rng.CreateRng(2024);
            for (var draw = 0; draw < 200; draw++)
            {
                Assert.Equal(1, Hotel.DrawStayNights(rng));
                Rng.NextInt(reference, 0, 99);
            }
            Assert.Equal(reference.A, rng.A);
            Assert.Equal(reference.B, rng.B);
            Assert.Equal(reference.C, rng.C);
            Assert.Equal(reference.D, rng.D);
        }

        [Fact(DisplayName = "gives the same draws for the same seed")]
        public void SameDrawsForSameSeed()
        {
            List<double> Draws(double seed)
            {
                var rng = Rng.CreateRng(seed);
                return Enumerable.Range(0, 200).Select(_ => Hotel.DrawStayNights(rng)).ToList();
            }
            Assert.Equal(Draws(77), Draws(77));
            Assert.Equal(new[] { 1.0 }, Draws(78).Distinct());
        }

        [Fact(DisplayName = "checks out stays that end at the same step in order of unit id")]
        public void CheckOutOrder()
        {
            var (tower, roomIds) = TowerWithRooms("single-room", "double-room");
            var end = At(Wednesday + 1, 10);
            foreach (var id in roomIds) tower.Units[id].Hotel = RoomIn("occupied", end);
            tower.Step = end - 1;
            var events = Run(HotelEngine(), tower, 1).Events;
            Assert.Equal(roomIds, events.OfType<HotelCheckOutEvent>().Select(e => e.UnitId));
        }

        [Fact(DisplayName = "matches the hotel ledger to the nightly prices over 7 days with manual cleaning")]
        public void WeekScenario()
        {
            var (tower, roomIds) = TowerWithRooms("single-room", "double-room", "suite");
            var startMoney = tower.Money;
            var nightly = new double[] { 2_000, 3_000, 6_000 };
            var engine = HotelEngine();
            var state = tower;
            var pending = new Dictionary<string, double>();
            double expected = 0;
            var stays = 0;
            for (var day = 0; day < 8; day++)
            {
                var noon = At(day, 12);
                var stepped = Run(engine, state, noon - state.Step);
                state = stepped.State;
                foreach (var checkOut in stepped.Events.OfType<HotelCheckOutEvent>())
                {
                    Assert.Equal(pending[checkOut.UnitId], checkOut.Paid);
                    expected += checkOut.Paid;
                }
                if (day == 7) break;
                for (var index = 0; index < roomIds.Count; index++)
                {
                    var roomId = roomIds[index];
                    if (state.Units[roomId].Hotel?.State == "dirty") state.Units[roomId].Hotel = RoomIn("clean");
                    var result = Hotel.CheckIn(new StepContext(state), roomId);
                    if (result.CheckedIn)
                    {
                        pending[roomId] = result.Nights * nightly[index];
                        stays++;
                    }
                }
            }
            Assert.True(stays >= 3);
            Assert.Equal(expected, state.Ledger.CurrentWeek["hotel"].Income);
            Assert.Equal(expected, state.Money - startMoney);
        }
    }
}
