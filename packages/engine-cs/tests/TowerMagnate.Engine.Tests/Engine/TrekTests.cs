using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.TrekTestKit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of trek.test.ts.</summary>
    public class TrekTests
    {
        private static readonly Engine TrekEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { Trek.CreateTrekSystem() }));

        private const double LobbyLeft = 0;
        private const double LobbyRight = 99;
        private const double FlightX = 20;
        /// <summary>People walk to the left foot of a flight and get off at its right end.</summary>
        private const double FlightFoot = FlightX;
        private const double StairsTop = FlightX + 3;
        private const double EscalatorTop = FlightX + 7;

        private sealed class Flight
        {
            public Flight(string type, double from, double to)
            {
                Type = type;
                From = from;
                To = to;
            }

            public string Type { get; }
            public double From { get; }
            public double To { get; }
        }

        private static TowerState BuildTestTower(double floors, Flight[]? flights = null, PlannedShaft[]? shafts = null)
        {
            var plan = TowerBuilder.PlainTowerPlan(floors, LobbyLeft, LobbyRight);
            plan.Shafts = new List<PlannedShaft>(shafts ?? new PlannedShaft[0]);
            var state = TowerBuilder.BuildTower(plan).State;
            foreach (var flight in flights ?? new Flight[0])
            {
                for (var level = flight.From; level < flight.To; level++) RoutingTowers.AddFlight(state, flight.Type, FlightX, level);
            }
            return state;
        }

        /// <summary>Starts a trip for the person and reports whether a route exists.</summary>
        private static bool SendTo(TowerState state, double personId, double level, double column) =>
            Trek.StartTrek(ContextOf(state), People.SlotOfPerson(state.People, personId), new TrekPlace(level, column));

        private sealed class View
        {
            public double Level;
            public double Column;
            public string Phase = "";
            public double DueStep;
        }

        private static View ViewOf(TowerState state, double personId)
        {
            var pool = state.People;
            var slot = People.SlotOfPerson(pool, personId);
            return new View { Level = pool.Level[slot], Column = pool.Column[slot], Phase = Trek.TrekPhaseAt(pool, slot), DueStep = pool.DueStep[slot] };
        }

        private static TowerState RunSteps(TowerState state, int steps) => StepCopy(TrekEngine, state, steps);

        private static Shaft ShaftAt(TowerState state, int index) => state.Shafts.Values.ElementAt(index);

        private static List<QueueEntry> QueueOf(TowerState state, double level, string direction)
        {
            var built = ShaftAt(state, 0);
            if (!built.Queues.TryGetValue(JsNumber.ToJsString(level), out var stop)) return new List<QueueEntry>();
            return direction == "up" ? stop.Up : stop.Down;
        }

        private static List<QueueEntry> Crowd(int length, int firstId, double destination)
        {
            var crowd = new List<QueueEntry>();
            for (var index = 0; index < length; index++)
            {
                crowd.Add(new QueueEntry { Person = "p" + (firstId + index), Destination = destination, JoinedStep = 0 });
            }
            return crowd;
        }

        // lines for the elevator

        private static readonly PlannedShaft[] LineShafts = { new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 4 } };

        [Fact(DisplayName = "makes people queued for the same ride stand in a line away from the shaft")]
        public void QueuedPeopleStandInALine()
        {
            var state = BuildTestTower(4, shafts: LineShafts);
            var ids = new[] { 30.0, 31, 32 }.Select(column => AddWalker(state, 1, column)).ToList();
            foreach (var id in ids) SendTo(state, id, 3, 40);
            var after = RunSteps(state, 80);
            var columns = ids.Select(id => ViewOf(after, id)).ToList();
            Assert.True(columns.All(person => person.Phase == "queued"));
            var sorted = columns.Select(person => person.Column).OrderBy(column => column).ToList();
            Assert.Equal(3, new HashSet<double>(sorted).Count);
            Assert.Equal(2, sorted.Max() - sorted.Min());
        }

        [Fact(DisplayName = "puts the up line on the right of the shaft and the down line on the left")]
        public void UpLineRightDownLineLeft()
        {
            var state = BuildTestTower(4, shafts: LineShafts);
            var up = AddWalker(state, 2, 62);
            var down = AddWalker(state, 3, 62);
            SendTo(state, up, 3, 40);
            SendTo(state, down, 2, 40);
            var first = ViewOf(RunSteps(state, 40), up).Column;
            Assert.True(first >= ViewOf(RunSteps(state, 40), down).Column);
        }

        // walking in a crowd

        [Fact(DisplayName = "lets two people walking in opposite directions cross")]
        public void OppositeWalkersCross()
        {
            var state = BuildTestTower(2);
            var east = AddWalker(state, 1, 10);
            var west = AddWalker(state, 1, 14);
            SendTo(state, east, 1, 14);
            SendTo(state, west, 1, 10);
            var after = RunSteps(state, 4);
            Assert.Equal(14, ViewOf(after, east).Column);
            Assert.Equal(10, ViewOf(after, west).Column);
        }

        [Fact(DisplayName = "keeps a walker behind the one ahead going the same way and never shares a cell")]
        public void WalkerStaysBehind()
        {
            var state = BuildTestTower(2);
            var front = AddWalker(state, 1, 11);
            var back = AddWalker(state, 1, 10);
            SendTo(state, front, 1, 30);
            SendTo(state, back, 1, 30);
            var now = state;
            for (var step = 0; step < 8; step++)
            {
                now = RunSteps(now, 1);
                Assert.True(ViewOf(now, back).Column < ViewOf(now, front).Column);
            }
            Assert.Equal(19, ViewOf(now, front).Column);
            Assert.Equal(18, ViewOf(now, back).Column);
        }

        [Fact(DisplayName = "makes a walker wait while the one ahead is stopped by a one-cell gap")]
        public void WalkerWaitsBehindStopped()
        {
            var state = BuildTestTower(2);
            var front = AddWalker(state, 1, 10);
            var back = AddWalker(state, 1, 10);
            SendTo(state, front, 1, 20);
            SendTo(state, back, 1, 20);
            var after = RunSteps(state, 1);
            Assert.Equal(11, ViewOf(after, front).Column);
            Assert.Equal(10, ViewOf(after, back).Column);
        }

        // walking

        [Fact(DisplayName = "moves one column per step and arrives on the exact step")]
        public void MovesOneColumnPerStep()
        {
            var state = BuildTestTower(2);
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 1, 40));

            var midway = ViewOf(RunSteps(state, 12), id);
            Assert.Equal(22, midway.Column);
            Assert.Equal("walkingToDestination", midway.Phase);

            var arrived = ViewOf(RunSteps(state, 30), id);
            Assert.Equal(40, arrived.Column);
            Assert.Equal("idle", arrived.Phase);
            Assert.Equal(30, arrived.DueStep);
        }

        [Fact(DisplayName = "walks left as well as right")]
        public void WalksLeft()
        {
            var state = BuildTestTower(2);
            var id = AddWalker(state, 1, 60);
            SendTo(state, id, 1, 55);
            var view = ViewOf(RunSteps(state, 5), id);
            Assert.Equal(55, view.Column);
            Assert.Equal(5, view.DueStep);
        }

        [Fact(DisplayName = "finishes at once for someone already at the destination")]
        public void FinishesAtOnce()
        {
            var state = BuildTestTower(2);
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 1, 10));
            var view = ViewOf(state, id);
            Assert.Equal("idle", view.Phase);
            Assert.Equal(state.Step, view.DueStep);
        }

        // stairs and escalators

        [Fact(DisplayName = "walks to the flight, climbs flight by flight and walks to the destination")]
        public void ClimbsFlightByFlight()
        {
            var state = BuildTestTower(4, new[] { new Flight("stairs", 1, 3) });
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 3, 50));

            var atFlight = ViewOf(RunSteps(state, 14), id);
            Assert.Equal(FlightFoot, atFlight.Column);
            Assert.Equal("onStairs", atFlight.Phase);

            var afterFirst = ViewOf(RunSteps(state, 14 + (int)Balance.StairFlightSteps), id);
            Assert.Equal(2, afterFirst.Level);
            Assert.Equal("onStairs", afterFirst.Phase);

            var walkingOn = ViewOf(RunSteps(state, 14 + 2 * (int)Balance.StairFlightSteps + 1), id);
            Assert.Equal(3, walkingOn.Level);
            Assert.Equal(StairsTop + 2, walkingOn.Column);

            var arrivalStep = 14 + 2 * (int)Balance.StairFlightSteps + 26;
            var arrived = ViewOf(RunSteps(state, arrivalStep), id);
            Assert.Equal(3, arrived.Level);
            Assert.Equal(50, arrived.Column);
            Assert.Equal("idle", arrived.Phase);
            Assert.Equal(arrivalStep, arrived.DueStep);
        }

        [Fact(DisplayName = "keeps the last horizontal facing on the stairs and after arriving")]
        public void KeepsFacing()
        {
            var state = BuildTestTower(4, new[] { new Flight("stairs", 1, 3) });
            var id = AddWalker(state, 1, 90);
            double Facing(TowerState tower) => tower.People.Facing[People.SlotOfPerson(tower.People, id)];
            Assert.Equal(0, Facing(state));
            SendTo(state, id, 3, StairsTop);

            var walking = RunSteps(state, 5);
            Assert.Equal(1, Facing(walking));
            var onStairs = RunSteps(state, (int)(90 - FlightFoot + 2));
            Assert.Equal("onStairs", ViewOf(onStairs, id).Phase);
            Assert.Equal(1, Facing(onStairs));
            var arrived = RunSteps(state, (int)(90 - FlightFoot + 2 * Balance.StairFlightSteps + 3 + 5));
            Assert.Equal("idle", ViewOf(arrived, id).Phase);
            Assert.Equal(1, Facing(arrived));
        }

        [Fact(DisplayName = "walks to the top end of a flight to go down and gets off at its foot")]
        public void WalksToTopToGoDown()
        {
            var state = BuildTestTower(3, new[] { new Flight("stairs", 1, 2) });
            var id = AddWalker(state, 2, 10);
            Assert.True(SendTo(state, id, 1, 5));

            var atTop = ViewOf(RunSteps(state, (int)(StairsTop - 10 + 1)), id);
            Assert.Equal(2, atTop.Level);
            Assert.Equal(StairsTop, atTop.Column);
            Assert.Equal("onStairs", atTop.Phase);
            var stillOn = ViewOf(RunSteps(state, (int)(StairsTop - 10 + Balance.StairFlightSteps - 1)), id);
            Assert.Equal(2, stillOn.Level);
            Assert.Equal(StairsTop, stillOn.Column);
            Assert.Equal("onStairs", stillOn.Phase);
            var off = ViewOf(RunSteps(state, (int)(StairsTop - 10 + Balance.StairFlightSteps + 2)), id);
            Assert.Equal(1, off.Level);
            Assert.True(off.Column <= FlightFoot);
        }

        [Fact(DisplayName = "rides an escalator flight in six steps")]
        public void RidesEscalatorInSixSteps()
        {
            var state = BuildTestTower(2, new[] { new Flight("escalator", 1, 2) });
            var id = AddWalker(state, 1, FlightFoot);
            SendTo(state, id, 2, EscalatorTop);

            var before = ViewOf(RunSteps(state, (int)Balance.EscalatorFlightSteps - 1), id);
            Assert.Equal(1, before.Level);
            Assert.Equal("onEscalator", before.Phase);
            var after = ViewOf(RunSteps(state, (int)Balance.EscalatorFlightSteps), id);
            Assert.Equal(2, after.Level);
            Assert.Equal(EscalatorTop, after.Column);
            Assert.Equal("idle", after.Phase);
            Assert.Equal(Balance.EscalatorFlightSteps, after.DueStep);
        }

        [Fact(DisplayName = "climbs 4 floors on stairs and finds no route for a fifth")]
        public void FourStairFloors()
        {
            var state = BuildTestTower(6, new[] { new Flight("stairs", 1, 6) });
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 5, 10));
            Assert.False(SendTo(state, id, 6, 10));
            Assert.Equal("idle", ViewOf(state, id).Phase);
        }

        [Fact(DisplayName = "climbs 7 floors on escalators and finds no route for an eighth")]
        public void SevenEscalatorFloors()
        {
            var state = BuildTestTower(9, new[] { new Flight("escalator", 1, 9) });
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 8, 10));
            Assert.False(SendTo(state, id, 9, 10));
        }

        [Fact(DisplayName = "keeps the budget across flights of one trip")]
        public void KeepsBudgetAcrossFlights()
        {
            var state = BuildTestTower(8, new[] { new Flight("escalator", 1, 6), new Flight("stairs", 6, 8) });
            var id = AddWalker(state, 1, FlightFoot);
            Assert.True(SendTo(state, id, 8, StairsTop));
            // Each flight after the first starts with a walk from the top of the last one back to its foot.
            var backToFoot = (EscalatorTop - FlightFoot) * 4 + (EscalatorTop - FlightFoot);
            var total = 5 * Balance.EscalatorFlightSteps + 2 * Balance.StairFlightSteps + backToFoot + (StairsTop - FlightFoot);
            var view = ViewOf(RunSteps(state, (int)total), id);
            Assert.Equal(8, view.Level);
            Assert.Equal("idle", view.Phase);
        }

        // elevator queues

        private static PlannedShaft QueueShaft(double top = 4) => new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = top };
        private const double ShaftColumn = 62;

        [Fact(DisplayName = "walks to the shaft and joins the queue for the direction of the ride")]
        public void JoinsQueueForDirection()
        {
            var state = BuildTestTower(4, shafts: new[] { QueueShaft() });
            var id = AddWalker(state, 1, 10);
            Assert.True(SendTo(state, id, 3, 30));

            var waiting = RunSteps(state, (int)(ShaftColumn - 10));
            var view = ViewOf(waiting, id);
            Assert.Equal(ShaftColumn, view.Column);
            Assert.Equal("queued", view.Phase);
            var queue = QueueOf(waiting, 1, "up");
            Assert.Single(queue);
            Assert.Equal(People.PersonEntityId(id), queue[0].Person);
            Assert.Equal(3, queue[0].Destination);
            Assert.Equal(ShaftColumn - 10, queue[0].JoinedStep);
            Assert.Equal("queued", ViewOf(RunSteps(waiting, 500), id).Phase);
        }

        [Fact(DisplayName = "queues for the down direction when the destination is below")]
        public void QueuesDown()
        {
            var state = BuildTestTower(4, shafts: new[] { QueueShaft() });
            var id = AddWalker(state, 3, 62);
            SendTo(state, id, 1, 62);
            Assert.Equal("queued", ViewOf(state, id).Phase);
            Assert.Single(QueueOf(state, 3, "down"));
        }

        [Fact(DisplayName = "waits beside a full queue and joins when there is room")]
        public void WaitsBesideFullQueue()
        {
            var state = BuildTestTower(4, shafts: new[] { QueueShaft() });
            var built = ShaftAt(state, 0);
            built.Queues.Set("1", new StopQueues { Up = Crowd((int)Balance.ElevatorQueueCapacity, 1000, 4), Down = new List<QueueEntry>() });
            var id = AddWalker(state, 1, ShaftColumn);
            SendTo(state, id, 3, 30);
            Assert.Equal("waitingBesideQueue", ViewOf(state, id).Phase);

            var stillWaiting = RunSteps(state, (int)Balance.FullQueueRecheckSteps);
            Assert.Equal("waitingBesideQueue", ViewOf(stillWaiting, id).Phase);

            var room = stillWaiting.Clone();
            ShaftAt(room, 0).Queues["1"].Up.RemoveAt(0);
            var joined = RunSteps(room, (int)Balance.FullQueueRecheckSteps);
            Assert.Equal("queued", ViewOf(joined, id).Phase);
            Assert.Equal((int)Balance.ElevatorQueueCapacity, QueueOf(joined, 1, "up").Count);
        }

        [Fact(DisplayName = "lets people beside a full queue join one by one while there is room")]
        public void JoinOneByOne()
        {
            var state = BuildTestTower(4, shafts: new[] { QueueShaft() });
            var built = ShaftAt(state, 0);
            built.Queues.Set("1", new StopQueues { Up = Crowd((int)Balance.ElevatorQueueCapacity, 1000, 4), Down = new List<QueueEntry>() });
            var waiters = new[] { 1, 2, 3 }.Select(_ => AddWalker(state, 1, ShaftColumn)).ToList();
            foreach (var id in waiters) SendTo(state, id, 3, 30);
            Assert.Equal(Enumerable.Repeat("waitingBesideQueue", 3), waiters.Select(id => ViewOf(state, id).Phase));

            var room = state.Clone();
            ShaftAt(room, 0).Queues["1"].Up.RemoveRange(0, 2);
            var after = RunSteps(room, (int)Balance.FullQueueRecheckSteps);
            Assert.Equal(new[] { "queued", "queued", "waitingBesideQueue" }, waiters.Select(id => ViewOf(after, id).Phase));
            Assert.Equal((int)Balance.ElevatorQueueCapacity, QueueOf(after, 1, "up").Count);
        }

        [Fact(DisplayName = "leaves the queue when the trip is cancelled")]
        public void LeavesQueueOnCancel()
        {
            var state = BuildTestTower(4, shafts: new[] { QueueShaft() });
            var id = AddWalker(state, 1, ShaftColumn);
            SendTo(state, id, 3, 30);
            Trek.CancelTrek(ContextOf(state), People.SlotOfPerson(state.People, id));
            Assert.Empty(QueueOf(state, 1, "up"));
            var view = ViewOf(state, id);
            Assert.Equal("idle", view.Phase);
            Assert.Equal(People.NothingDue, view.DueStep);
        }

        [Fact(DisplayName = "sends maids to the elevator before two stair floors")]
        public void MaidsTakeElevator()
        {
            var state = BuildTestTower(3, new[] { new Flight("stairs", 1, 3) }, new[] { QueueShaft(3) });
            var id = AddWalker(state, 1, 10, "maid");
            SendTo(state, id, 3, 10);
            Assert.Equal("walkingToShaft", ViewOf(state, id).Phase);
        }

        // full queue recheck rule (routing 8.3)

        private static PlannedShaft[] RecheckShafts() => new[]
        {
            new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 4 },
            new PlannedShaft { Type = "standard", X = 70, Bottom = 1, Top = 4 },
            new PlannedShaft { Type = "standard", X = 80, Bottom = 1, Top = 4 },
        };

        private const double First = 62;
        private const double Second = 72;
        private const double Third = 82;
        private const int ArrivalStep = 7;
        private static readonly int ThirdRecheckStep = ArrivalStep + (int)(Balance.FullQueueStayRechecks * Balance.FullQueueRecheckSteps);
        private static readonly int RecheckSteps = (int)Balance.FullQueueRecheckSteps;
        private static readonly int Capacity = (int)Balance.ElevatorQueueCapacity;

        private static void SetQueue(TowerState state, int shaftIndex, int length)
        {
            var built = ShaftAt(state, shaftIndex);
            built.Queues.Set("1", new StopQueues { Up = Crowd(length, 5000 + shaftIndex * 100, 4), Down = new List<QueueEntry>() });
        }

        /// <summary>Only the shafts at these indexes have a full queue.</summary>
        private static void FillOnly(TowerState state, params int[] full)
        {
            var count = state.Shafts.Keys.Count();
            for (var index = 0; index < count; index++) SetQueue(state, index, full.Contains(index) ? Capacity : 0);
        }

        /// <summary>The person plans for the first shaft, whose queue then fills up while they walk to it.</summary>
        private static (TowerState State, double Id) WaiterWalkingToFirstShaft(PlannedShaft[]? shafts = null, Flight[]? flights = null)
        {
            var state = BuildTestTower(4, flights, shafts ?? RecheckShafts());
            var id = AddWalker(state, 1, First - ArrivalStep);
            SendTo(state, id, 3, 30);
            FillOnly(state, 0);
            return (state, id);
        }

        private sealed class PoolView
        {
            public double Switches;
            public double LeftShafts;
            public double HeadingTo;
        }

        private static PoolView PoolOf(TowerState state, double id)
        {
            var people = state.People;
            var slot = People.SlotOfPerson(people, id);
            return new PoolView { Switches = people.TripSwitches[slot], LeftShafts = people.LeftShafts[slot], HeadingTo = people.LegColumn[slot] };
        }

        private static TowerState RunUntilHeadingTo(TowerState state, double id, double column, int limit = 80)
        {
            var now = state;
            for (var count = 0; count < limit && PoolOf(now, id).HeadingTo != column; count++) now = RunSteps(now, 1);
            return now;
        }

        [Fact(DisplayName = "only looks at its own queue for the first two rechecks")]
        public void OnlyOwnQueueFirstTwoRechecks()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var beforeThird = RunSteps(state, ThirdRecheckStep - 1);
            var view = ViewOf(beforeThird, id);
            Assert.Equal(First, view.Column);
            Assert.Equal("waitingBesideQueue", view.Phase);
            Assert.Equal(0, PoolOf(beforeThird, id).Switches);
            Assert.Equal(First, PoolOf(beforeThird, id).HeadingTo);
        }

        [Fact(DisplayName = "switches at the third recheck to a ride that costs 500 less than waiting")]
        public void SwitchesAtThirdRecheck()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var switched = RunSteps(state, ThirdRecheckStep);
            Assert.Equal("walkingToShaft", ViewOf(switched, id).Phase);
            Assert.Equal(1, PoolOf(switched, id).Switches);
            Assert.Equal(Second, PoolOf(switched, id).HeadingTo);
        }

        [Fact(DisplayName = "joins at once when the queue has room at the first recheck")]
        public void JoinsAtFirstRecheck()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var arrived = RunSteps(state, ArrivalStep);
            SetQueue(arrived, 0, Capacity - 1);
            var joined = RunSteps(arrived, RecheckSteps);
            Assert.Equal("queued", ViewOf(joined, id).Phase);
            Assert.Equal(0, PoolOf(joined, id).Switches);
        }

        [Fact(DisplayName = "keeps waiting when the other way is also a full queue")]
        public void KeepsWaitingWhenOtherWayFull()
        {
            var (state, id) = WaiterWalkingToFirstShaft(
                new[] { RecheckShafts()[0], new PlannedShaft { Type = "standard", X = 70, Bottom = 1, Top = 2 } },
                new[] { new Flight("stairs", 2, 3) });
            SetQueue(state, 1, Capacity);
            var waited = RunSteps(state, ThirdRecheckStep + 5 * RecheckSteps);
            var view = ViewOf(waited, id);
            Assert.Equal(First, view.Column);
            Assert.Equal("waitingBesideQueue", view.Phase);
            Assert.Equal(0, PoolOf(waited, id).Switches);
        }

        [Fact(DisplayName = "never goes back to a shaft it left, and stops switching after two")]
        public void NeverGoesBack()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var now = RunUntilHeadingTo(state, id, Second);
            FillOnly(now, 1);
            now = RunUntilHeadingTo(now, id, Third);
            Assert.Equal(2, PoolOf(now, id).Switches);
            Assert.Equal(Third, PoolOf(now, id).HeadingTo);

            FillOnly(now, 2);
            var waited = RunSteps(now, 20 * RecheckSteps);
            var view = ViewOf(waited, id);
            Assert.Equal(Third, view.Column);
            Assert.Equal("waitingBesideQueue", view.Phase);
            Assert.Equal(2, PoolOf(waited, id).Switches);

            SetQueue(waited, 2, Capacity - 1);
            Assert.Equal("queued", ViewOf(RunSteps(waited, RecheckSteps), id).Phase);
        }

        [Fact(DisplayName = "keeps the switch count and the left shafts that still run when the trip re-plans")]
        public void KeepsSwitchCountOnReplan()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var walking = RunUntilHeadingTo(state, id, Second);
            FillOnly(walking, 1);
            var arrived = RunSteps(walking, (int)(Second - First));
            Assert.Equal("waitingBesideQueue", ViewOf(arrived, id).Phase);
            var leftBefore = PoolOf(arrived, id).LeftShafts;
            Assert.NotEqual(0, leftBefore);

            var waitedAt = ShaftAt(arrived, 1);
            arrived.Shafts.Remove(waitedAt.Id);
            var replanned = RunSteps(arrived, 1);
            Assert.Equal(1, PoolOf(replanned, id).Switches);
            Assert.Equal(leftBefore, PoolOf(replanned, id).LeftShafts);
        }

        [Fact(DisplayName = "drops a left shaft that was demolished when the trip re-plans")]
        public void DropsDemolishedLeftShaft()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var walking = RunUntilHeadingTo(state, id, Second);
            FillOnly(walking, 1);
            var arrived = RunSteps(walking, (int)(Second - First));
            Assert.NotEqual(0, PoolOf(arrived, id).LeftShafts);

            var leftShaft = ShaftAt(arrived, 0);
            var waitedAt = ShaftAt(arrived, 1);
            arrived.Shafts.Remove(leftShaft.Id);
            arrived.Shafts.Remove(waitedAt.Id);
            var replanned = RunSteps(arrived, 1);
            Assert.Equal(1, PoolOf(replanned, id).Switches);
            Assert.Equal(0, PoolOf(replanned, id).LeftShafts);
        }

        [Fact(DisplayName = "does not head back to a shaft it left after a re-plan")]
        public void DoesNotHeadBack()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var walking = RunUntilHeadingTo(state, id, Second);
            FillOnly(walking, 1);
            var arrived = RunSteps(walking, (int)(Second - First));
            Assert.NotEqual(0, PoolOf(arrived, id).LeftShafts);

            var waitedAt = ShaftAt(arrived, 1);
            arrived.Shafts.Remove(waitedAt.Id);
            FillOnly(arrived);
            var replanned = RunSteps(arrived, 1);
            Assert.NotEqual(First, PoolOf(replanned, id).HeadingTo);
        }

        [Fact(DisplayName = "counts switches again in a second trip of the same person")]
        public void CountsSwitchesAgain()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var walking = RunUntilHeadingTo(state, id, Second);
            Assert.Equal(1, PoolOf(walking, id).Switches);

            FillOnly(walking);
            var now = walking;
            for (var count = 0; count < 100 && ViewOf(now, id).Phase != "queued"; count++) now = RunSteps(now, 1);
            Trek.BoardRider(ContextOf(now), People.PersonEntityId(id));
            Trek.AlightRider(ContextOf(now), People.PersonEntityId(id), 3);
            now = RunSteps(now, 80);
            Assert.Equal(3, ViewOf(now, id).Level);
            Assert.Equal(30, ViewOf(now, id).Column);
            Assert.Equal(0, PoolOf(now, id).Switches);
            Assert.Equal(0, PoolOf(now, id).LeftShafts);

            Assert.True(SendTo(now, id, 1, 30));
            var firstShaft = ShaftAt(now, 0);
            firstShaft.Queues.Set("3", new StopQueues { Up = new List<QueueEntry>(), Down = Crowd(Capacity, 7000, 1) });
            var again = RunUntilHeadingTo(now, id, Second, 120);
            Assert.Equal(1, PoolOf(again, id).Switches);
            Assert.Equal(Second, PoolOf(again, id).HeadingTo);
        }

        [Fact(DisplayName = "starts every trip with no switches and no left shafts")]
        public void StartsEveryTripClean()
        {
            var (state, id) = WaiterWalkingToFirstShaft();
            var walking = RunUntilHeadingTo(state, id, Second);
            Assert.Equal(1, PoolOf(walking, id).Switches);
            Trek.CancelTrek(ContextOf(walking), People.SlotOfPerson(walking.People, id));
            Assert.Equal(0, PoolOf(walking, id).Switches);
            Assert.Equal(0, PoolOf(walking, id).LeftShafts);
        }

        // determinism

        private static TowerState CrowdedRun()
        {
            var state = BuildTestTower(
                6,
                new[] { new Flight("stairs", 1, 3), new Flight("escalator", 3, 6) },
                new[] { new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 6 } });
            for (var index = 0; index < 60; index++)
            {
                var id = AddWalker(state, 1, (index * 7) % 90);
                SendTo(state, id, 2 + (index % 5), (index * 13) % 90);
            }
            return RunSteps(state, 400);
        }

        [Fact(DisplayName = "gives the same state for the same tower and trips")]
        public void Deterministic()
        {
            Assert.Equal(Hash.HashState(CrowdedRun()), Hash.HashState(CrowdedRun()));
        }

        // crowd used by bench:trek

        [Fact(DisplayName = "starts every walker on a trip and moves them when the trek system runs")]
        public void CrowdMoves()
        {
            var state = TrekCrowd(50);
            var context = ContextOf(state);
            var before = state.People.Column.Take(50).ToList();
            Assert.DoesNotContain(false, Enumerable.Range(0, 50).Select(slot => Trek.IsOnTrek(state.People, slot)));
            context.State.Step += 1;
            Trek.CreateTrekSystem()(context);
            Assert.NotEqual(before, state.People.Column.Take(50).ToList());
        }

        // broken legs

        private static readonly PlannedShaft BrokenShaft = new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 3 };

        private static string StairsAt(TowerState state, double level)
        {
            foreach (var flight in state.Transports.Values)
            {
                if (flight.Level == level && flight.Type == "stairs") return flight.Id;
            }
            throw new InvalidOperationException("No stairs at level " + level);
        }

        private static List<EngineEvent> EventsOf(TowerState state, int steps, string type) =>
            StepCopyResult(TrekEngine, state, steps).Events.Where(engineEvent => engineEvent.Type == type).ToList();

        [Fact(DisplayName = "re-plans when the stairs being walked to are demolished and takes the other stairs")]
        public void ReplansWhenStairsDemolished()
        {
            var state = BuildTestTower(2, new[] { new Flight("stairs", 1, 2) });
            RoutingTowers.AddFlight(state, "stairs", 60, 1);
            var id = AddWalker(state, 1, 10);
            SendTo(state, id, 2, 30);
            var walking = RunSteps(state, 3);
            Assert.Equal("walkingToStairs", ViewOf(walking, id).Phase);

            walking.Transports.Remove(StairsAt(walking, 1));
            var rerouted = RunSteps(walking, 1);
            Assert.Equal("walkingToStairs", ViewOf(rerouted, id).Phase);
            var arrived = ViewOf(RunSteps(rerouted, 200), id);
            Assert.Equal(2, arrived.Level);
            Assert.Equal(30, arrived.Column);
            Assert.Equal("idle", arrived.Phase);
        }

        [Fact(DisplayName = "puts a person on a demolished flight on its other level and re-plans there")]
        public void PersonOnDemolishedFlight()
        {
            var state = BuildTestTower(3, new[] { new Flight("stairs", 1, 3) });
            var id = AddWalker(state, 1, FlightFoot);
            SendTo(state, id, 3, 30);
            Assert.Equal("onStairs", ViewOf(state, id).Phase);

            state.Transports.Remove(StairsAt(state, 1));
            var after = RunSteps(state, 1);
            Assert.Equal(2, ViewOf(after, id).Level);
            Assert.Equal("onStairs", ViewOf(after, id).Phase);
            var arrived = ViewOf(RunSteps(after, 100), id);
            Assert.Equal(3, arrived.Level);
            Assert.Equal(30, arrived.Column);
            Assert.Equal("idle", arrived.Phase);
        }

        [Fact(DisplayName = "waits and searches again after the retry delay when no route is left")]
        public void WaitsAndSearchesAgain()
        {
            var state = BuildTestTower(2, new[] { new Flight("stairs", 1, 2) });
            var id = AddWalker(state, 1, 10);
            SendTo(state, id, 2, 30);
            state.Transports.Remove(StairsAt(state, 1));

            Assert.Single(EventsOf(state, 1, "routeSearchFailed"));
            var waiting = RunSteps(state, 1);
            Assert.Equal("noRoute", ViewOf(waiting, id).Phase);

            Assert.Single(EventsOf(waiting, (int)PeopleSchedules.RouteRetrySteps, "routeSearchFailed"));

            RoutingTowers.AddFlight(waiting, "stairs", FlightX, 1);
            var found = ViewOf(RunSteps(waiting, (int)PeopleSchedules.RouteRetrySteps + 100), id);
            Assert.Equal(2, found.Level);
            Assert.Equal(30, found.Column);
            Assert.Equal("idle", found.Phase);
        }

        [Fact(DisplayName = "takes people out of the queue when the shaft is demolished")]
        public void TakesPeopleOutOfQueue()
        {
            var state = BuildTestTower(3, new[] { new Flight("stairs", 1, 3) }, new[] { BrokenShaft });
            var id = AddWalker(state, 1, ShaftColumn);
            state.People.Energy[People.SlotOfPerson(state.People, id)] = 1_000;
            SendTo(state, id, 3, ShaftColumn);
            Assert.Equal("queued", ViewOf(state, id).Phase);

            var built = ShaftAt(state, 0);
            state.Shafts.Remove(built.Id);
            var after = RunSteps(state, 1);
            Assert.NotEqual("queued", ViewOf(after, id).Phase);
            var arrived = ViewOf(RunSteps(after, 400), id);
            Assert.Equal(3, arrived.Level);
            Assert.Equal(ShaftColumn, arrived.Column);
            Assert.Equal("idle", arrived.Phase);
        }

        [Fact(DisplayName = "re-plans when the stop being queued at is disabled")]
        public void ReplansWhenStopDisabled()
        {
            var state = BuildTestTower(3, new[] { new Flight("stairs", 1, 3) }, new[] { BrokenShaft });
            var id = AddWalker(state, 1, ShaftColumn);
            SendTo(state, id, 3, ShaftColumn);
            var built = ShaftAt(state, 0);
            built.Stops = built.Stops.Where(level => level != 1).ToList();

            var after = RunSteps(state, 1);
            Assert.NotEqual("queued", ViewOf(after, id).Phase);
            var stop = ShaftAt(after, 0).Queues.TryGetValue("1", out var queues) ? queues.Up : new List<QueueEntry>();
            Assert.Empty(stop);
        }
    }
}
