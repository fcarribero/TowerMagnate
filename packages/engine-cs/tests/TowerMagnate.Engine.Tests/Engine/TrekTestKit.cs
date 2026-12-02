using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Helpers shared by the trek and elevator tests, plus a port of testing/trek-crowd.ts. The TS step
    /// returns a new state and leaves its input alone; the C# step changes its input in place, so
    /// `StepCopy` steps a deep copy where a TS test steps the same state more than once.
    /// </summary>
    internal static class TrekTestKit
    {
        public static StepContext ContextOf(TowerState state) => new StepContext(state) { Graph = new TransportGraph(state) };

        /// <summary>`engine.step(state, [], steps).state` with the TS rule that the input stays as it was.</summary>
        public static TowerState StepCopy(Engine engine, TowerState state, int steps) =>
            engine.Step(state.Clone(), Array.Empty<QueuedCommand>(), steps).State;

        public static StepResult StepCopyResult(Engine engine, TowerState state, int steps) =>
            engine.Step(state.Clone(), Array.Empty<QueuedCommand>(), steps);

        public static double AddWalker(TowerState state, double level, double column, string kind = "officeWorker") =>
            People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 0, Level = level, Column = column });

        public static string PhaseOf(TowerState state, double personId) =>
            Trek.TrekPhaseAt(state.People, People.SlotOfPerson(state.People, personId));

        /// <summary>`structuredClone` of a car.</summary>
        public static ElevatorCar CopyCar(ElevatorCar car) => new ElevatorCar
        {
            HomeLevel = car.HomeLevel,
            Level = car.Level,
            Riders = new List<string>(car.Riders),
            Trips = car.Trips.Select(trip => new RiderTrip { Destination = trip.Destination, BoardedStep = trip.BoardedStep, WaitSteps = trip.WaitSteps }).ToList(),
            Phase = car.Phase,
            Direction = car.Direction,
            PhaseStepsLeft = car.PhaseStepsLeft,
            Assigned = car.Assigned.Select(call => new HallCall { Level = call.Level, Direction = call.Direction }).ToList(),
            Paid = car.Paid,
            PlacedAtStep = car.PlacedAtStep,
        };

        public const int TrekCrowdPeople = 3000;
        private const double LobbyWidth = 100;

        /// <summary>A two-floor tower with `people` office workers walking along the lobby.</summary>
        public static TowerState TrekCrowd(int people = TrekCrowdPeople)
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(2, 0, LobbyWidth - 1)).State;
            var context = ContextOf(state);
            for (var index = 0; index < people; index++)
            {
                var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = index % LobbyWidth });
                var to = new TrekPlace(1, (index * 37 + 50) % LobbyWidth);
                Trek.StartTrek(context, People.SlotOfPerson(state.People, id), to);
            }
            return state;
        }
    }
}
