using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.TrekTestKit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of elevators.test.ts. The tests run the full tower step, as the TS file does.</summary>
    public class ElevatorsTests
    {
        private sealed class ShaftTower
        {
            public ShaftTower(TowerState state, string shaftId)
            {
                State = state;
                ShaftId = shaftId;
            }

            public TowerState State { get; set; }
            public string ShaftId { get; }
        }

        private static ShaftTower MakeShaftTower(string type, double top, double[]? homes = null)
        {
            var plan = TowerBuilder.PlainTowerPlan(top, 0, 60);
            plan.Shafts = new List<PlannedShaft> { new PlannedShaft { Type = type, X = 30, Bottom = 1, Top = top } };
            var built = TowerBuilder.BuildTower(plan);
            var shaftId = built.ShaftIds[0];
            var shaft = built.State.Shafts[shaftId];
            var first = shaft.Cars[0];
            shaft.Cars = (homes ?? new double[] { 1 }).Select(home =>
            {
                var car = CopyCar(first);
                car.HomeLevel = home;
                car.Level = home;
                return car;
            }).ToList();
            return new ShaftTower(built.State, shaftId);
        }

        private static Shaft ShaftOf(ShaftTower tower) => tower.State.Shafts[tower.ShaftId];

        private static ElevatorCar CarOf(ShaftTower tower, int index = 0) => ShaftOf(tower).Cars[index];

        private static int _nextPerson = 1;

        private static string NextPerson() => People.PersonEntityId(_nextPerson++);

        /// <summary>Someone joins a queue at `atStep` and the first elevator phase of that step runs.</summary>
        private static string CallAt(ShaftTower tower, double atStep, double level, string direction, double destination)
        {
            var person = NextPerson();
            tower.State.Step = atStep - 1;
            ElevatorQueues.JoinQueue(ShaftOf(tower), level, direction, person, destination, atStep);
            Run(tower, 1);
            return person;
        }

        private static List<EngineEvent> Run(ShaftTower tower, int steps)
        {
            var events = new List<EngineEvent>();
            for (var count = 0; count < steps; count++)
            {
                var result = Step.Run(tower.State, Array.Empty<QueuedCommand>(), 1);
                tower.State = result.State;
                events.AddRange(result.Events);
            }
            return events;
        }

        private static List<EngineEvent> RunTo(ShaftTower tower, double target) => Run(tower, (int)(target - tower.State.Step));

        private static List<RideFinishedEvent> Rides(List<EngineEvent> events) => events.OfType<RideFinishedEvent>().ToList();

        private static void LoadRiders(ElevatorCar car, params double[] destinations)
        {
            foreach (var destination in destinations)
            {
                car.Riders.Add(NextPerson());
                car.Trips.Add(new RiderTrip { Destination = destination, BoardedStep = 0, WaitSteps = 0 });
            }
        }

        private static void AssertCalls(ElevatorCar car, params (double Level, string Direction)[] expected)
        {
            Assert.Equal(expected.ToList(), car.Assigned.Select(call => (call.Level, call.Direction)).ToList());
        }

        // car motion

        [Fact(DisplayName = "carries one rider 29 floors in 34 steps on a standard car (elevators 13.1)")]
        public void CarriesOneRider()
        {
            var tower = MakeShaftTower("standard", 30);
            var rider = CallAt(tower, 1000, 1, "up", 30);

            var finished = Rides(RunTo(tower, 1040));
            var ride = Assert.Single(finished);
            Assert.Equal("rideFinished", ride.Type);
            Assert.Equal(1035, ride.Step);
            Assert.Equal(rider, ride.Person);
            Assert.Equal(tower.ShaftId, ride.ShaftId);
            Assert.Equal(0, ride.CarIndex);
            Assert.Equal(30, ride.Level);
            Assert.Equal(1, ride.WaitSteps);
            Assert.Equal(34, ride.RideSteps);
        }

        [Fact(DisplayName = "moves an express car 3 floors a step and arrives in 15 steps")]
        public void ExpressCar()
        {
            var tower = MakeShaftTower("express", 30);
            CallAt(tower, 1000, 1, "up", 30);

            var ride = Rides(RunTo(tower, 1040))[0];
            Assert.Equal(30, ride.Level);
            Assert.Equal(1016, ride.Step);
            Assert.Equal(15, ride.RideSteps);
        }

        [Fact(DisplayName = "keeps a car on whole levels and never past its stop")]
        public void WholeLevels()
        {
            var tower = MakeShaftTower("express", 30);
            CallAt(tower, 1000, 1, "up", 30);
            var positions = new List<double>();
            for (var count = 0; count < 20; count++)
            {
                Run(tower, 1);
                positions.Add(CarOf(tower).Level);
            }
            Assert.Equal(30, positions.Max());
            Assert.True(positions.All(JsMath.IsInteger));
        }

        [Fact(DisplayName = "opens, dwells for 3 steps and closes before moving")]
        public void OpensDwellsCloses()
        {
            var tower = MakeShaftTower("standard", 30);
            CallAt(tower, 1000, 1, "up", 30);
            var phases = new List<string>();
            for (var count = 0; count < 8; count++)
            {
                Run(tower, 1);
                phases.Add(CarOf(tower).Phase);
            }
            Assert.Equal(new[] { "dwelling", "dwelling", "dwelling", "closing", "idle", "moving", "moving", "moving" }, phases);
        }

        // dispatch

        [Fact(DisplayName = "sends the nearest free car within reach and holds the far call (elevators 13.2)")]
        public void NearestFreeCar()
        {
            var tower = MakeShaftTower("standard", 20, new double[] { 1, 12 });
            tower.State.Step = 4999;
            var p1 = NextPerson();
            var p2 = NextPerson();
            ElevatorQueues.JoinQueue(ShaftOf(tower), 8, "up", p1, 15, 5000);
            ElevatorQueues.JoinQueue(ShaftOf(tower), 18, "down", p2, 1, 5000);

            var finished = Rides(RunTo(tower, 5050));

            Assert.Equal(
                new[] { (p1, 1.0, 5017.0), (p2, 1.0, 5047.0) },
                finished.Select(ride => (ride.Person, ride.CarIndex, ride.Step)).ToArray());
            Assert.Equal(5, finished[0].WaitSteps);
            Assert.Equal(12, finished[0].RideSteps);
            Assert.Equal(25, finished[1].WaitSteps);
            Assert.Equal(22, finished[1].RideSteps);
        }

        [Fact(DisplayName = "lets a loaded car pick up a call ahead of it as a coming car (elevators 13.4, normal mode)")]
        public void LoadedCarPicksUpCallAhead()
        {
            var tower = MakeShaftTower("standard", 20, new double[] { 1, 1 });
            var loaded = CarOf(tower, 0);
            loaded.Level = 3;
            loaded.Direction = "up";
            loaded.Phase = "moving";
            LoadRiders(loaded, 6, 9, 15, 20);
            var waiting = CallAt(tower, 5000, 7, "up", 12);

            var finished = Rides(RunTo(tower, 5100));

            Assert.Equal(5003, finished.First(ride => ride.Level == 6).Step);
            var waitingRide = finished.First(ride => ride.Person == waiting);
            Assert.Equal(0, waitingRide.CarIndex);
            Assert.Equal(9, waitingRide.WaitSteps);
        }

        [Fact(DisplayName = "gives a far call to a free car only after 30 steps while another car is busy")]
        public void FarCallAfterPatience()
        {
            var tower = MakeShaftTower("standard", 40, new double[] { 1, 1 });
            var busy = CarOf(tower, 1);
            busy.Direction = "down";
            busy.Phase = "moving";
            busy.Level = 40;
            LoadRiders(busy, 1);
            CallAt(tower, 1000, 30, "up", 40);
            AssertCalls(CarOf(tower, 0));

            RunTo(tower, 1030);

            AssertCalls(CarOf(tower, 0), (30, "up"));
        }

        [Fact(DisplayName = "never boards more than 21 into a standard car and takes everyone")]
        public void NeverBoardsMoreThanCapacity()
        {
            var tower = MakeShaftTower("standard", 20, new double[] { 1, 1 });
            tower.State.Step = 999;
            for (var count = 0; count < 25; count++)
            {
                ElevatorQueues.JoinQueue(ShaftOf(tower), 1, "up", NextPerson(), 10, 1000);
            }

            var finished = Rides(RunTo(tower, 1100));

            Assert.Equal(25, finished.Count);
            var perCar = new[] { 0, 1 }.Select(index => finished.Count(ride => ride.CarIndex == index)).ToList();
            Assert.True(perCar.Max() <= 21);
            Assert.Equal(25, perCar[0] + perCar[1]);
        }

        [Fact(DisplayName = "boards one person per step and keeps the doors open until the line is in")]
        public void BoardsOnePerStep()
        {
            var tower = MakeShaftTower("standard", 20);
            tower.State.Step = 999;
            for (var count = 0; count < 6; count++)
            {
                ElevatorQueues.JoinQueue(ShaftOf(tower), 1, "up", NextPerson(), 10, 1000);
            }
            var loads = new List<int>();
            for (var count = 0; count < 7; count++)
            {
                Run(tower, 1);
                loads.Add(CarOf(tower).Riders.Count);
            }
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, loads);
            Assert.Equal("dwelling", CarOf(tower).Phase);
        }

        [Fact(DisplayName = "lets riders off one per step")]
        public void LetsRidersOffOnePerStep()
        {
            var tower = MakeShaftTower("standard", 20);
            var car = CarOf(tower);
            car.Level = 10;
            car.Phase = "idle";
            car.Direction = "up";
            LoadRiders(car, 10, 10, 10, 10);
            var loads = new List<int>();
            for (var count = 0; count < 4; count++)
            {
                Run(tower, 1);
                loads.Add(CarOf(tower).Riders.Count);
            }
            Assert.Equal(new[] { 3, 2, 1, 0 }, loads);
        }

        [Fact(DisplayName = "returns a free car to its home level and idles there")]
        public void ReturnsHome()
        {
            var tower = MakeShaftTower("standard", 20, new double[] { 5 });
            CarOf(tower).Level = 12;

            Run(tower, 20);

            Assert.Equal(5, CarOf(tower).Level);
            Assert.Equal("idle", CarOf(tower).Phase);
            Assert.Equal("idle", CarOf(tower).Direction);
        }

        [Fact(DisplayName = "forgets a call whose queue emptied before the car arrived")]
        public void ForgetsVanishedCall()
        {
            var tower = MakeShaftTower("standard", 20, new double[] { 1 });
            CallAt(tower, 1000, 15, "up", 20);
            Assert.Single(CarOf(tower).Assigned);

            ShaftOf(tower).Queues = new JsRecord<StopQueues>();
            Run(tower, 1);

            AssertCalls(CarOf(tower));
        }

        [Fact(DisplayName = "stops for a rider before the call it was sent to when the rider is nearer")]
        public void StopsForNearerRider()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1 });
            var car = CarOf(tower);
            car.Level = 3;
            car.Direction = "up";
            car.Phase = "moving";
            LoadRiders(car, 8);
            CallAt(tower, 2000, 20, "up", 25);

            var finished = Rides(RunTo(tower, 2100));

            Assert.Equal(new[] { 8.0, 25.0 }, finished.Select(ride => ride.Level));
        }

        // elevator scenarios

        [Fact(DisplayName = "serves one hour of random calls with every person delivered and nobody starved")]
        public void ServesRandomCalls()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1, 15 });
            double seed = 12345;
            double Random(double limit)
            {
                seed = (seed * 1664525 + 1013904223) % 4294967296;
                return Math.Floor((seed / 4294967296) * limit);
            }
            var issued = 0;
            var finished = new List<RideFinishedEvent>();
            for (var count = 0; count < 360; count++)
            {
                if (Random(6) == 0)
                {
                    var from = 1 + Random(30);
                    var to = 1 + Random(30);
                    if (from != to)
                    {
                        issued += 1;
                        ElevatorQueues.JoinQueue(ShaftOf(tower), from, to > from ? "up" : "down", NextPerson(), to, tower.State.Step + 1);
                    }
                }
                finished.AddRange(Rides(Run(tower, 1)));
            }
            finished.AddRange(Rides(Run(tower, 600)));

            Assert.Equal(issued, finished.Count);
            Assert.True(finished.Max(ride => ride.WaitSteps) < 250);
        }

        [Fact(DisplayName = "gives the same car positions for the same tower")]
        public void SameCarPositions()
        {
            List<double> Trace()
            {
                var tower = MakeShaftTower("standard", 30, new double[] { 1, 15 });
                foreach (var (from, to) in new[] { (1.0, 10.0), (25.0, 3.0), (10.0, 25.0) })
                {
                    ElevatorQueues.JoinQueue(ShaftOf(tower), from, to > from ? "up" : "down", NextPerson(), to, 0);
                }
                var positions = new List<double>();
                for (var count = 0; count < 120; count++)
                {
                    Run(tower, 1);
                    positions.AddRange(ShaftOf(tower).Cars.Select(car => car.Level));
                }
                return positions;
            }
            Assert.Equal(Trace(), Trace());
        }

        private const double Morning = 2880;

        private static void SetBand(ShaftTower tower, string? mode = null, double? dwellSeconds = null, double? responseDistance = null)
        {
            var schedule = ShaftOf(tower).Schedule;
            var band = schedule.Weekday[1];
            schedule.Weekday[1] = new ShaftBand
            {
                Mode = mode ?? band.Mode,
                DwellSeconds = dwellSeconds ?? band.DwellSeconds,
                ResponseDistance = responseDistance ?? band.ResponseDistance,
            };
        }

        /// <summary>Elevators 13.4: car 0 loaded and moving up at level 4, car 1 idle at the lobby.</summary>
        private static ShaftTower MorningRush(string mode)
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1, 1 });
            SetBand(tower, mode);
            var loaded = CarOf(tower, 0);
            loaded.Level = 4;
            loaded.Direction = "up";
            loaded.Phase = "moving";
            LoadRiders(loaded, 6, 9, 15, 20);
            tower.State.Step = Morning - 1;
            return tower;
        }

        // time bands and modes

        [Fact(DisplayName = "lets a loaded car take an up call above the lobby in normal mode")]
        public void NormalModeLoadedCarTakesCall()
        {
            var tower = MorningRush("normal");
            CallAt(tower, Morning, 7, "up", 20);
            AssertCalls(CarOf(tower, 0), (7, "up"));
        }

        [Fact(DisplayName = "keeps the call from a loaded car in expressUp until a free car is allowed to answer")]
        public void ExpressUpHoldsCall()
        {
            var tower = MorningRush("expressUp");
            CallAt(tower, Morning, 7, "up", 20);
            AssertCalls(CarOf(tower, 0));
            AssertCalls(CarOf(tower, 1));

            RunTo(tower, Morning + 30);
            AssertCalls(CarOf(tower, 1), (7, "up"));
        }

        [Fact(DisplayName = "still lets a loaded car answer an up call at the lobby stop in expressUp")]
        public void ExpressUpLobbyStopCall()
        {
            var tower = MorningRush("expressUp");
            var loaded = CarOf(tower, 0);
            loaded.Level = 1;
            CallAt(tower, Morning, 1, "up", 20);
            AssertCalls(CarOf(tower, 1), (1, "up"));
        }

        [Fact(DisplayName = "sends a free car to the lobby stop instead of its home in an expressUp band")]
        public void ExpressUpFreeCarToLobby()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 10 });
            SetBand(tower, "expressUp");
            tower.State.Step = Morning - 1;
            Run(tower, 12);
            Assert.Equal(1, CarOf(tower).Level);
        }

        [Fact(DisplayName = "skips down calls above the lobby for loaded cars in expressDown")]
        public void ExpressDownSkips()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1, 1 });
            SetBand(tower, "expressDown");
            var loaded = CarOf(tower, 0);
            loaded.Level = 20;
            loaded.Direction = "down";
            loaded.Phase = "moving";
            LoadRiders(loaded, 1);
            tower.State.Step = Morning - 1;
            CallAt(tower, Morning, 12, "down", 1);
            AssertCalls(loaded);
        }

        [Fact(DisplayName = "uses the dwell of the band in force")]
        public void UsesBandDwell()
        {
            var tower = MakeShaftTower("standard", 30);
            SetBand(tower, dwellSeconds: 0);
            CallAt(tower, Morning, 1, "up", 2);
            Run(tower, 1);
            Assert.Equal("closing", CarOf(tower).Phase);
        }

        [Fact(DisplayName = "applies the response distance of the band to free cars")]
        public void AppliesResponseDistance()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1, 25 });
            SetBand(tower, responseDistance: 3);
            var busy = CarOf(tower, 1);
            busy.Direction = "down";
            busy.Phase = "moving";
            LoadRiders(busy, 20);
            tower.State.Step = Morning - 1;
            ElevatorQueues.JoinQueue(ShaftOf(tower), 5, "up", NextPerson(), 9, Morning);
            Run(tower, 1);
            AssertCalls(CarOf(tower, 0));

            SetBand(tower, responseDistance: 4);
            Run(tower, 1);
            AssertCalls(CarOf(tower, 0), (5, "up"));
        }

        [Fact(DisplayName = "reads the weekend schedule on Saturday")]
        public void WeekendSchedule()
        {
            var tower = MakeShaftTower("standard", 30);
            ShaftOf(tower).Schedule.Weekend[0] = new ShaftBand { Mode = "normal", DwellSeconds = 0, ResponseDistance = 5 };
            var saturday = 5 * 8640 + 100;
            CallAt(tower, saturday, 1, "up", 2);
            Run(tower, 1);
            Assert.Equal("closing", CarOf(tower).Phase);
        }

        // stop changes and bands in motion

        [Fact(DisplayName = "lets a rider off at the nearest enabled stop when theirs is disabled (elevators 13.5)")]
        public void NearestEnabledStop()
        {
            var tower = MakeShaftTower("standard", 30);
            var shaft = ShaftOf(tower);
            shaft.Stops = new List<double> { 8, 11, 12, 13 };
            var car = CarOf(tower);
            car.HomeLevel = 8;
            car.Level = 8;
            car.Direction = "up";
            car.Phase = "moving";
            LoadRiders(car, 12);
            var rider = car.Riders[0];

            var disable = new ConfigureShaftCommand
            {
                ShaftId = tower.ShaftId,
                Stops = new List<double> { 8, 11, 13 },
                CarHomes = new List<double> { 8 },
                Schedule = shaft.Schedule,
            };
            var first = Step.Run(tower.State, new[] { new QueuedCommand { Id = "c1", Command = disable } }, 1);
            tower.State = first.State;
            var events = new List<EngineEvent>(first.Events);
            events.AddRange(Run(tower, 10));

            var finished = Rides(events);
            var ride = Assert.Single(finished);
            Assert.Equal(rider, ride.Person);
            Assert.Equal(13, ride.Level);
            Assert.Empty(CarOf(tower).Riders);
        }

        [Fact(DisplayName = "keeps the dwell of the band a stop opened in (elevators 13.6)")]
        public void KeepsDwellOfOpeningBand()
        {
            var tower = MakeShaftTower("standard", 30);
            var schedule = ShaftOf(tower).Schedule;
            schedule.Weekday[4] = new ShaftBand { Mode = "normal", DwellSeconds = 60, ResponseDistance = 5 };
            schedule.Weekday[5] = new ShaftBand { Mode = "normal", DwellSeconds = 0, ResponseDistance = 5 };

            CallAt(tower, 6_118, 1, "up", 2);
            Run(tower, 1);
            Assert.Equal(6_119, tower.State.Step);
            Assert.Equal("dwelling", CarOf(tower).Phase);
            Assert.Equal(6, CarOf(tower).PhaseStepsLeft);

            Run(tower, 2);
            Assert.Equal(6_121, tower.State.Step);
            Assert.Equal(4, CarOf(tower).PhaseStepsLeft);
        }

        [Fact(DisplayName = "opens with the dwell of the new band from 17:00 on Monday (elevators 13.6)")]
        public void OpensWithNewBandDwell()
        {
            var tower = MakeShaftTower("standard", 30);
            var schedule = ShaftOf(tower).Schedule;
            schedule.Weekday[4] = new ShaftBand { Mode = "normal", DwellSeconds = 60, ResponseDistance = 5 };
            schedule.Weekday[5] = new ShaftBand { Mode = "normal", DwellSeconds = 0, ResponseDistance = 5 };

            CallAt(tower, 6_119, 1, "up", 2);
            Run(tower, 1);
            Assert.Equal(6_120, tower.State.Step);
            Assert.Equal("closing", CarOf(tower).Phase);
        }

        // band boundaries

        private const double Day = 8640;
        private static readonly double[] BandStarts = { 0, 2520, 3600, 4320, 5040, 6120 };

        /// <summary>Even bands close at once and odd ones dwell 60 s, so the phase after opening shows the band.</summary>
        private static string OpeningPhase(double openingStep)
        {
            var tower = MakeShaftTower("standard", 30);
            var schedule = ShaftOf(tower).Schedule;
            ShaftBand Band(double dwellSeconds) => new ShaftBand { Mode = "normal", DwellSeconds = dwellSeconds, ResponseDistance = 5 };
            schedule.Weekday = BandStarts.Select((_, index) => Band(index % 2 == 0 ? 0 : 60)).ToList();
            schedule.Weekend = BandStarts.Select((_, index) => Band(index % 2 == 0 ? 0 : 60)).ToList();
            CallAt(tower, openingStep - 1, 1, "up", 2);
            Run(tower, 1);
            return CarOf(tower).Phase;
        }

        [Theory(DisplayName = "switches to band %i on its first step")]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void SwitchesBand(int band)
        {
            var start = BandStarts[band];
            var expectDwellBefore = (band - 1) % 2 == 0 ? "closing" : "dwelling";
            var expectDwellAfter = band % 2 == 0 ? "closing" : "dwelling";
            Assert.Equal(expectDwellBefore, OpeningPhase(start - 1));
            Assert.Equal(expectDwellAfter, OpeningPhase(start));
        }

        [Fact(DisplayName = "switches from the weekday to the weekend schedule at Saturday 00:00")]
        public void WeekdayToWeekend()
        {
            Assert.Equal("dwelling", OpeningPhase(5 * Day - 1));
            Assert.Equal("closing", OpeningPhase(5 * Day));
        }

        [Fact(DisplayName = "switches from the weekend to the weekday schedule at Monday 00:00")]
        public void WeekendToWeekday()
        {
            Assert.Equal("dwelling", OpeningPhase(7 * Day - 1));
            Assert.Equal("closing", OpeningPhase(7 * Day));
        }

        // band changes with cars running

        [Fact(DisplayName = "keeps riders, direction and assigned calls when a new band starts")]
        public void KeepsStateAcrossBands()
        {
            var tower = MakeShaftTower("standard", 30, new double[] { 1, 1 });
            var car = CarOf(tower, 0);
            car.Level = 4;
            car.Direction = "up";
            car.Phase = "moving";
            LoadRiders(car, 20);
            var rider = car.Riders[0];
            CallAt(tower, 2515, 8, "up", 12);
            AssertCalls(CarOf(tower, 0), (8, "up"));

            SetBand(tower, "expressUp");
            RunTo(tower, 2521);

            Assert.Contains(rider, CarOf(tower, 0).Riders);
            Assert.Equal("up", CarOf(tower, 0).Direction);
        }

        // express up call timing (elevators 13.4)

        [Fact(DisplayName = "makes the call wait 37 steps for the free car and lets the loaded car pass")]
        public void ExpressUpCallTiming()
        {
            var tower = MorningRush("expressUp");
            var waiting = CallAt(tower, Morning, 7, "up", 20);
            var loaded = CarOf(tower, 0);

            var finished = Rides(RunTo(tower, Morning + 80));

            Assert.Contains(finished, ride => ride.Level == 6);
            var waitingRide = finished.First(ride => ride.Person == waiting);
            Assert.Equal(1, waitingRide.CarIndex);
            Assert.Equal(37, waitingRide.WaitSteps);
            AssertCalls(loaded);
        }
    }
}
