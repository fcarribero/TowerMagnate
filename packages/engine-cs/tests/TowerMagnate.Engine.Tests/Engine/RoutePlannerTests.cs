using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of routing/route-planner.test.ts.</summary>
    public class RoutePlannerTests
    {
        private sealed class Flight
        {
            public Flight(string type, double x, double level)
            {
                Type = type;
                X = x;
                Level = level;
            }

            public string Type { get; }
            public double X { get; }
            public double Level { get; }
        }

        private sealed class Built
        {
            public Built(TowerState state, List<string> shaftIds, TransportGraph graph)
            {
                State = state;
                ShaftIds = shaftIds;
                Graph = graph;
                Planner = new TripPlanner(graph);
            }

            public TowerState State { get; }
            public List<string> ShaftIds { get; }
            public TransportGraph Graph { get; }
            public TripPlanner Planner { get; }
        }

        private static Built Setup(
            TowerPlan plan,
            IEnumerable<Flight>? flights = null,
            Func<List<string>, Dictionary<string, List<double>>>? stops = null)
        {
            var built = TowerBuilder.BuildTower(plan);
            foreach (var flight in flights ?? Enumerable.Empty<Flight>())
            {
                RoutingTowers.AddFlight(built.State, flight.Type, flight.X, flight.Level);
            }
            var graph = new TransportGraph(built.State, stops != null ? stops(built.ShaftIds) : new Dictionary<string, List<double>>());
            return new Built(built.State, built.ShaftIds, graph);
        }

        private static RoutePlan? Plan(Built built, (double Level, double X) from, (double Level, double X) to, string userClass = "other", TripBudget? budget = null) =>
            built.Planner.Plan(built.State, new RouteRequest
            {
                From = new RoutePoint(from.Level, from.X),
                To = new RoutePoint(to.Level, to.X),
                UserClass = userClass,
                Budget = budget,
            });

        private static void FillQueue(TowerState state, string shaftId, double level, string direction, double count = Balance.ElevatorQueueCapacity)
        {
            var shaft = state.Shafts[shaftId];
            var key = JsNumber.ToJsString(level);
            if (!shaft.Queues.TryGetValue(key, out var queue))
            {
                queue = new StopQueues();
                shaft.Queues.Set(key, queue);
            }
            for (var index = 0; index < count; index++)
            {
                var entry = new QueueEntry { Person = "p" + index, Destination = level, JoinedStep = 0 };
                (direction == "up" ? queue.Up : queue.Down).Add(entry);
            }
        }

        private static PlannedShaft Shaft(string type, double x, double bottom, double top) =>
            new PlannedShaft { Type = type, X = x, Bottom = bottom, Top = top };

        private static TowerPlan Tower(double floors, double x0, double x1, params PlannedShaft[] shafts) => new TowerPlan
        {
            Lobby = (x0, x1, null),
            Floors = new List<PlannedFloors> { new PlannedFloors { From = 2, To = floors, X0 = x0, X1 = x1 } },
            Shafts = shafts.ToList(),
        };

        private static List<Flight> FlightsUp(string type, double from, double to, double x = 200)
        {
            var flights = new List<Flight>();
            for (var level = from; level < to; level++) flights.Add(new Flight(type, x, level));
            return flights;
        }

        private static readonly List<Flight> NoExtraFlights = new List<Flight>();

        private static Dictionary<string, List<double>> StopsOf(string shaftId, params double[] levels) =>
            new Dictionary<string, List<double>> { [shaftId] = levels.ToList() };

        private static string Json(object? value) => JsonConvert.SerializeObject(value);

        [Fact(DisplayName = "prefers an elevator with fewer stops before the destination over a nearer one")]
        public void FewerStops()
        {
            var built = Setup(
                Tower(10, 100, 179, Shaft("standard", 110, 1, 10), Shaft("standard", 150, 1, 10)),
                stops: ids => StopsOf(ids[1], 1, 10));
            var route = Plan(built, (1, 100), (10, 100));
            Assert.Equal(built.ShaftIds[1], route?.FirstLeg?.Steps[0].Via);
        }

        [Fact(DisplayName = "takes the nearer elevator when both stop the same number of times")]
        public void NearerElevator()
        {
            var built = Setup(Tower(10, 100, 179, Shaft("standard", 110, 1, 10), Shaft("standard", 150, 1, 10)));
            var route = Plan(built, (1, 100), (10, 100));
            Assert.Equal(built.ShaftIds[0], route?.FirstLeg?.Steps[0].Via);
        }

        private static readonly List<Flight> TowerAFlights = new List<Flight>
        {
            new Flight("escalator", 160, 1),
            new Flight("stairs", 130, 1),
            new Flight("stairs", 120, 2),
            new Flight("stairs", 120, 3),
        };

        private static Built TowerA() =>
            Setup(Tower(6, 100, 179, Shaft("standard", 140, 1, 6)), TowerAFlights);

        [Fact(DisplayName = "A1: climbs three floors of stairs instead of walking to the elevator")]
        public void A1()
        {
            var route = Plan(TowerA(), (1, 100), (4, 104));
            Assert.NotNull(route);
            Assert.Equal(428, route!.Cost);
            Assert.Equal(1, route.TransportLegs);
            Assert.Equal(64, route.ColumnsWalked);
            Assert.Equal("stairs", route.FirstLeg?.Kind);
            Assert.Equal(34, route.FirstLeg?.WalkColumns);
            Assert.Equal(3, route.FirstLeg?.Steps.Count);
        }

        [Fact(DisplayName = "A2: takes the stairs down two floors, with or without a queue at the elevator")]
        public void A2()
        {
            var built = TowerA();
            var route = Plan(built, (4, 104), (2, 112));
            Assert.Equal(264, route?.Cost);
            Assert.Equal("stairs", route?.FirstLeg?.Kind);
            Assert.Equal(20, route?.FirstLeg?.WalkColumns);
            FillQueue(built.State, built.ShaftIds[0], 4, "down");
            Assert.Equal("stairs", Plan(built, (4, 104), (2, 112))?.FirstLeg?.Kind);
        }

        [Fact(DisplayName = "A3: has no route to level 6 once the elevator is gone")]
        public void A3()
        {
            var built = Setup(Tower(6, 100, 179), TowerAFlights);
            Assert.Null(Plan(built, (1, 100), (6, 154)));
        }

        private static Built TowerB() => Setup(
            Tower(44, 50, 249, Shaft("express", 60, 1, 30), Shaft("standard", 120, 1, 15), Shaft("standard", 200, 15, 44)),
            new[] { new Flight("stairs", 220, 15), new Flight("stairs", 220, 16) },
            ids => StopsOf(ids[0], 1, 15, 30));

        [Fact(DisplayName = "B1: rides the express to the sky lobby, which passes no stops, and transfers")]
        public void B1()
        {
            var route = Plan(TowerB(), (1, 249), (22, 214));
            Assert.Equal(4354, route?.Cost);
            Assert.Equal(2, route?.TransportLegs);
            Assert.Equal("ride", route?.FirstLeg?.Kind);
            Assert.Equal(186, route?.FirstLeg?.WalkColumns);
            Assert.Equal("express", route?.FirstLeg?.Steps[0].Kind);
        }

        [Fact(DisplayName = "B2: takes the local elevator when the express queue is full")]
        public void B2()
        {
            var built = TowerB();
            FillQueue(built.State, built.ShaftIds[0], 1, "up");
            var route = Plan(built, (1, 249), (22, 214));
            Assert.Equal(4508, route?.Cost);
            Assert.Equal("ride", route?.FirstLeg?.Kind);
            Assert.Equal(127, route?.FirstLeg?.WalkColumns);
            Assert.Equal("standard", route?.FirstLeg?.Steps[0].Kind);
        }

        [Fact(DisplayName = "B3: climbs one flight when the transfer queue is full, ending on the lower level")]
        public void B3()
        {
            var built = TowerB();
            FillQueue(built.State, built.ShaftIds[2], 15, "up");
            var route = Plan(built, (15, 63), (22, 214), "other", new TripBudget(0, 0, 1));
            Assert.Equal(3640, route?.Cost);
            Assert.Equal(2, route?.TransportLegs);
            Assert.Equal(195, route?.ColumnsWalked);
            Assert.Equal("stairs", route?.FirstLeg?.Kind);
            Assert.Equal(161, route?.FirstLeg?.WalkColumns);
            Assert.Single(route!.FirstLeg!.Steps);
            Assert.Equal(16, built.Graph.Node(route.FirstLeg.Steps[0].To).Level);
        }

        private static readonly double[] ExpressStops = { -7, 1, 15, 30, 45, 60, 75, 90 };

        private static Built TowerC() => Setup(
            new TowerPlan
            {
                Lobby = (40, 339, null),
                Floors = new List<PlannedFloors>
                {
                    new PlannedFloors { From = -9, To = -1, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 2, To = 100, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 101, To = 101, X0 = 140, X1 = 200 },
                },
                Shafts = new List<PlannedShaft>
                {
                    Shaft("express", 60, -9, 90),
                    Shaft("standard", 150, 45, 74),
                    Shaft("standard", 150, 90, 101),
                    Shaft("service", 260, 46, 75),
                },
            },
            new[] { new Flight("stairs", 170, 45), new Flight("stairs", 170, 46) },
            ids => StopsOf(ids[0], ExpressStops));

        [Fact(DisplayName = "C1: prefers two flights of stairs to a transfer")]
        public void C1()
        {
            var route = Plan(TowerC(), (-7, 110), (47, 184));
            Assert.Equal(1126, route?.Cost);
            Assert.Equal(2, route?.TransportLegs);
            Assert.Equal(168, route?.ColumnsWalked);
            Assert.Equal("ride", route?.FirstLeg?.Kind);
            Assert.Equal(47, route?.FirstLeg?.WalkColumns);
        }

        [Fact(DisplayName = "C2: reaches the cathedral only while the level 101 stop is enabled")]
        public void C2()
        {
            var built = TowerC();
            Assert.Equal(4218, Plan(built, (1, 40), (101, 174))?.Cost);
            built.Graph.Rebuild(built.State, new Dictionary<string, List<double>>
            {
                [built.ShaftIds[0]] = ExpressStops.ToList(),
                [built.ShaftIds[2]] = new List<double> { 90, 100 },
            });
            Assert.Null(Plan(built, (1, 40), (101, 174)));
        }

        [Fact(DisplayName = "C3: keeps maids on the service elevator, which costs them a quarter of a ride")]
        public void C3()
        {
            var built = TowerC();
            Assert.Equal(509, Plan(built, (50, 207), (58, 230), "maid")?.Cost);
            // Down to 45 the standard car beats the service car and five stair floors.
            Assert.Equal("ride", Plan(built, (50, 207), (45, 200), "maid")?.FirstLeg?.Kind);
            Assert.Equal(826, Plan(built, (50, 207), (45, 200), "maid")?.Cost);
            Assert.Null(Plan(built, (50, 207), (40, 200), "maid"));
        }

        [Fact(DisplayName = "C4: charges maids far more than anybody else for a stair floor")]
        public void C4()
        {
            var built = Setup(Tower(6, 0, 300), FlightsUp("stairs", 1, 3));
            var maid = Plan(built, (1, 100), (3, 100), "maid");
            var other = Plan(built, (1, 100), (3, 100), "other");
            Assert.NotNull(maid);
            Assert.NotNull(other);
            Assert.True((maid?.Cost ?? 0) > (other?.Cost ?? 0));
        }

        [Fact(DisplayName = "walks 3 stair floors, and 4 as the most")]
        public void StairLimit()
        {
            var three = Setup(Tower(6, 0, 300), FlightsUp("stairs", 1, 4));
            var five = Setup(Tower(6, 0, 300), FlightsUp("stairs", 1, 6));
            Assert.Equal(716, Plan(three, (1, 100), (4, 100))?.Cost);
            Assert.Null(Plan(five, (1, 100), (6, 100)));
            var four = Setup(Tower(6, 0, 300), FlightsUp("stairs", 1, 5));
            Assert.NotNull(Plan(four, (1, 100), (5, 100)));
        }

        [Fact(DisplayName = "walks 7 escalator floors and refuses 8")]
        public void EscalatorLimit()
        {
            var seven = Setup(Tower(10, 0, 300), FlightsUp("escalator", 1, 8));
            var eight = Setup(Tower(10, 0, 300), FlightsUp("escalator", 1, 9));
            Assert.Equal(472, Plan(seven, (1, 100), (8, 100))?.Cost);
            Assert.Null(Plan(eight, (1, 100), (9, 100)));
        }

        [Fact(DisplayName = "counts stair and escalator floors separately")]
        public void SeparateCounters()
        {
            var flights = FlightsUp("escalator", 1, 8).Concat(FlightsUp("stairs", 8, 11)).ToList();
            var built = Setup(Tower(12, 0, 300), flights);
            Assert.Equal(772, Plan(built, (1, 100), (11, 100))?.Cost);
        }

        [Fact(DisplayName = "takes 3 rides and refuses a 4th")]
        public void RideLimit()
        {
            var built = Setup(Tower(17, 0, 300,
                Shaft("standard", 10, 1, 5),
                Shaft("standard", 30, 5, 9),
                Shaft("standard", 50, 9, 13),
                Shaft("standard", 70, 13, 17)));
            Assert.Equal(3, Plan(built, (1, 100), (13, 100))?.TransportLegs);
            Assert.Null(Plan(built, (1, 100), (17, 100)));
        }

        [Fact(DisplayName = "counts the rides already taken in the trip")]
        public void RidesTaken()
        {
            var built = Setup(Tower(9, 0, 300, Shaft("standard", 10, 1, 9)));
            var used = new TripBudget(0, 0, 3);
            Assert.Null(Plan(built, (1, 100), (9, 100), "other", used));
        }

        [Fact(DisplayName = "counts the stair floors already walked in the trip")]
        public void StairsWalked()
        {
            var built = Setup(Tower(6, 0, 300), FlightsUp("stairs", 1, 3));
            var used = new TripBudget(3, 0, 0);
            Assert.Null(Plan(built, (1, 100), (3, 100), "other", used));
            Assert.NotNull(Plan(built, (1, 100), (2, 100), "other", used));
        }

        [Fact(DisplayName = "gives workers and maids a passenger elevator when there is no service elevator")]
        public void PassengerElevatorForWorkers()
        {
            var built = Setup(Tower(6, 0, 300, Shaft("standard", 10, 1, 6)));
            var other = Plan(built, (1, 100), (6, 100), "other");
            Assert.Equal("standard", other?.FirstLeg?.Steps[0].Kind);
            Assert.Equal(other?.Cost, Plan(built, (1, 100), (6, 100), "maid")?.Cost);
            Assert.Equal(other?.Cost, Plan(built, (1, 100), (6, 100), "worker")?.Cost);
        }

        [Fact(DisplayName = "never gives other people the service elevator")]
        public void NoServiceForOthers()
        {
            var built = Setup(Tower(6, 0, 300, Shaft("service", 10, 1, 6)));
            Assert.Null(Plan(built, (1, 100), (6, 100), "other"));
            Assert.NotNull(Plan(built, (1, 100), (6, 100), "maid"));
            Assert.NotNull(Plan(built, (1, 100), (6, 100), "worker"));
        }

        [Fact(DisplayName = "sends workers to the service elevator even when a passenger car is closer")]
        public void WorkersToService()
        {
            var built = Setup(Tower(6, 0, 300, Shaft("standard", 100, 1, 6), Shaft("service", 150, 1, 6)));
            var worker = Plan(built, (1, 100), (6, 100), "worker");
            Assert.Equal("service", worker?.FirstLeg?.Steps[0].Kind);
            Assert.Equal(6, built.Graph.Node(worker?.FirstLeg?.Steps[0].To ?? -1).Level);
            Assert.Equal("standard", Plan(built, (1, 100), (6, 100), "other")?.FirstLeg?.Steps[0].Kind);
        }

        [Fact(DisplayName = "lets a worker take a passenger car when the service elevator is much worse")]
        public void WorkerTakesPassengerCar()
        {
            // The service shafts need a transfer; one passenger car goes all the way.
            var built = Setup(Tower(10, 0, 300,
                Shaft("standard", 100, 1, 10),
                Shaft("service", 200, 1, 5),
                Shaft("service", 220, 5, 10)));
            var worker = Plan(built, (1, 100), (10, 100), "worker");
            Assert.Equal("standard", worker?.FirstLeg?.Steps[0].Kind);
        }

        [Fact(DisplayName = "respects express stops")]
        public void RespectsExpressStops()
        {
            var built = Setup(Tower(40, 0, 300, Shaft("express", 10, 1, 30)), stops: ids => StopsOf(ids[0], 1, 15, 30));
            Assert.NotNull(Plan(built, (1, 100), (15, 100)));
            Assert.Null(Plan(built, (1, 100), (20, 100)));
        }

        [Fact(DisplayName = "walks when the destination is on the same run")]
        public void WalksSameRun()
        {
            var built = Setup(Tower(3, 0, 300), NoExtraFlights);
            Assert.Equal(Json(new RoutePlan(0, 0, 80, null)), Json(Plan(built, (2, 10), (2, 90))));
        }

        [Fact(DisplayName = "breaks a full tie by the lower transport id")]
        public void TieByTransportId()
        {
            var flights = new List<Flight> { new Flight("stairs", 96, 1), new Flight("stairs", 108, 1) };
            var built = Setup(Tower(3, 0, 300), flights);
            var route = Plan(built, (1, 104), (2, 104));
            Assert.Equal(built.State.Transports.Keys.First(), route?.FirstLeg?.Steps[0].Via);
        }

        [Fact(DisplayName = "gives the same answer from a warm cache as from a fresh planner")]
        public void WarmCache()
        {
            var built = Setup(Tower(9, 0, 300, Shaft("standard", 10, 1, 9)));
            var first = Plan(built, (1, 100), (9, 120));
            Assert.Equal(Json(first), Json(Plan(built, (1, 100), (9, 120))));
            var fresh = new TripPlanner(built.Graph).Plan(built.State, new RouteRequest
            {
                From = new RoutePoint(1, 100),
                To = new RoutePoint(9, 120),
                UserClass = "other",
            });
            Assert.Equal(Json(first), Json(fresh));
        }

        [Fact(DisplayName = "plans each destination beyond the shafts as a planner that has only seen it")]
        public void DestinationsBeyondShafts()
        {
            var built = Setup(Tower(9, 0, 300, Shaft("standard", 10, 1, 9)), new[] { new Flight("stairs", 50, 1) });
            var columns = new double[] { 40, 70, 120, 200 };
            foreach (var column in columns) Plan(built, (1, 100), (9, column));
            foreach (var column in columns)
            {
                var fresh = new TripPlanner(built.Graph).Plan(built.State, new RouteRequest
                {
                    From = new RoutePoint(1, 100),
                    To = new RoutePoint(9, column),
                    UserClass = "other",
                });
                Assert.Equal(Json(fresh), Json(Plan(built, (1, 100), (9, column))));
            }
        }

        [Fact(DisplayName = "drops cached routes when the graph is rebuilt")]
        public void DropsCachesOnRebuild()
        {
            var built = Setup(Tower(9, 0, 300, Shaft("standard", 10, 1, 9)));
            Assert.NotNull(Plan(built, (1, 100), (9, 120)));
            built.State.Shafts.Remove(built.ShaftIds[0]);
            built.Graph.Rebuild(built.State);
            Assert.Null(Plan(built, (1, 100), (9, 120)));
        }

        [Fact(DisplayName = "retries a required trip after 720 steps and cancels an optional one")]
        public void NoRouteOutcomes()
        {
            var retry = RoutePlanner.NoRouteOutcome("required");
            Assert.Equal("retry", retry.Action);
            Assert.Equal(720, retry.AfterSteps);
            var cancel = RoutePlanner.NoRouteOutcome("optional");
            Assert.Equal("cancel", cancel.Action);
            Assert.Null(cancel.AfterSteps);
        }

        [Fact(DisplayName = "reports the outcome of a trip with no route")]
        public void NoRouteTrip()
        {
            var built = Setup(Tower(3, 0, 300));
            var result = built.Planner.PlanTrip(built.State, new TripRequest
            {
                From = new RoutePoint(1, 20),
                To = new RoutePoint(3, 10),
                UserClass = "other",
                TripKind = "optional",
            });
            Assert.Equal("no-route", result.Kind);
            Assert.Null(result.Plan);
            Assert.Equal("cancel", result.Outcome?.Action);
            Assert.Null(result.Outcome?.AfterSteps);
        }

        private static readonly List<Flight> TowerEStairs = new List<Flight>
        {
            new Flight("stairs", 150, 1),
            new Flight("stairs", 150, 2),
            new Flight("stairs", 150, 3),
        };

        private static Built TowerE() => Setup(Tower(6, 100, 179, Shaft("standard", 110, 1, 6)), TowerEStairs);

        [Fact(DisplayName = "sends a tired person to the elevator and an energetic one up the stairs")]
        public void EnergyChoosesLeg()
        {
            var built = TowerE();
            // The car goes straight from 1 to 4, so stops on the way do not weigh in.
            built.Graph.Rebuild(built.State, StopsOf(built.ShaftIds[0], 1, 4));
            var tired = built.Planner.Plan(built.State, new RouteRequest
            {
                From = new RoutePoint(1, 140),
                To = new RoutePoint(4, 140),
                UserClass = "other",
                Energy = 1,
            });
            var fresh = built.Planner.Plan(built.State, new RouteRequest
            {
                From = new RoutePoint(1, 140),
                To = new RoutePoint(4, 140),
                UserClass = "other",
                Energy = 10,
            });
            Assert.Equal("ride", tired?.FirstLeg?.Kind);
            Assert.Equal("stairs", fresh?.FirstLeg?.Kind);
        }

        [Fact(DisplayName = "costs the same ride for one floor or many, plus each enabled stop passed")]
        public void RideCostAndStops()
        {
            var built = Setup(Tower(30, 100, 179, Shaft("standard", 110, 1, 30)));
            var shortRide = Plan(built, (1, 110), (2, 110));
            var longRide = Plan(built, (1, 110), (29, 110));
            Assert.Equal(27 * Balance.RouteStopPassedCost, (longRide?.Cost ?? 0) - (shortRide?.Cost ?? 0));
            built.Graph.Rebuild(built.State, StopsOf(built.ShaftIds[0], 1, 2, 29));
            Assert.Equal((shortRide?.Cost ?? 0) + Balance.RouteStopPassedCost, Plan(built, (1, 110), (29, 110))?.Cost);
        }

        [Fact(DisplayName = "adds the people waiting to the cost of a ride")]
        public void QueueAddsCost()
        {
            var built = Setup(Tower(6, 100, 179, Shaft("standard", 110, 1, 6)));
            var empty = Plan(built, (1, 110), (2, 110));
            FillQueue(built.State, built.ShaftIds[0], 1, "up", 5);
            var busy = Plan(built, (1, 110), (2, 110));
            Assert.Equal(5 * 40, (busy?.Cost ?? 0) - (empty?.Cost ?? 0));
        }
    }
}
