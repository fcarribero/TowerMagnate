using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of elevators.ts: cars, hall calls and dispatch (elevators spec).</summary>
    public static class Elevators
    {
        /// <summary>Elevators 10: shafts in id order, each car in index order, then the shaft's dispatch pass.</summary>
        public static SimulationSystem CreateElevatorSystem()
        {
            return context =>
            {
                // Each id's number is read once, not on every comparison; the order is the same.
                var shaftIds = new List<(string Id, double Number)>();
                foreach (var id in context.State.Shafts.Keys) shaftIds.Add((id, Units.UnitNumber(id)));
                JsArray.StableSort(shaftIds, ByShaftNumber);
                foreach (var (shaftId, _) in shaftIds)
                {
                    var shaft = context.State.Shafts[shaftId];
                    DropVanishedCalls(shaft);
                    for (var carIndex = 0; carIndex < shaft.Cars.Count; carIndex++) StepCar(context, shaft, carIndex);
                    Dispatch(shaft, context.State.Step);
                }
            };
        }

        /// <summary>Elevators 7.1: the band whose time range holds the step, on the weekday or weekend schedule.</summary>
        private static ShaftBand BandAt(Shaft shaft, double step)
        {
            var day = Math.Floor(step / Clock.StepsPerDay);
            var bands = Calendar.IsWeekendDay(Calendar.WeekdayOfDay(day)) ? shaft.Schedule.Weekend : shaft.Schedule.Weekday;
            var stepOfDay = step % Clock.StepsPerDay;
            var started = 0;
            foreach (var start in Balance.ElevatorBandStarts)
            {
                if (start <= stepOfDay) started++;
            }
            return bands[started - 1];
        }

        /// <summary>Elevators 5: the lowest stop at level 1 or higher, else the highest stop.</summary>
        private static double LobbyStop(Shaft shaft)
        {
            var lowestUpper = double.PositiveInfinity;
            var anyUpper = false;
            foreach (var level in shaft.Stops)
            {
                if (level >= 1)
                {
                    anyUpper = true;
                    lowestUpper = JsMath.Min(lowestUpper, level);
                }
            }
            if (anyUpper) return lowestUpper;
            if (shaft.Stops.Count == 0) return shaft.Bottom;
            var highest = double.NegativeInfinity;
            foreach (var level in shaft.Stops) highest = JsMath.Max(highest, level);
            return highest;
        }

        /// <summary>Elevators 8: a free car heads home, or to the lobby stop while the band is expressUp.</summary>
        private static double HomeTarget(Shaft shaft, ElevatorCar car, double step) =>
            BandAt(shaft, step).Mode == "expressUp" ? LobbyStop(shaft) : car.HomeLevel;

        private static int ByShaftNumber((string Id, double Number) a, (string Id, double Number) b)
        {
            var difference = a.Number - b.Number;
            return difference < 0 ? -1 : difference > 0 ? 1 : 0;
        }

        private static double Dense(double level) => Levels.LevelToIndex(level);

        /// <summary>+1 for up, -1 for down.</summary>
        private static double SignOf(string direction) => direction == "up" ? 1 : -1;

        private static string Opposite(string direction) => direction == "up" ? "down" : "up";

        /// <summary>How many floors `level` lies ahead of the car in `direction`; negative when behind.</summary>
        private static double FloorsAhead(ElevatorCar car, double level, string direction) =>
            (Dense(level) - Dense(car.Level)) * SignOf(direction);

        private static bool IsFree(ElevatorCar car) => car.Riders.Count == 0 && car.Assigned.Count == 0;

        private static bool IsFull(Shaft shaft, ElevatorCar car) => car.Riders.Count >= Balance.CarCapacity(shaft.Type);

        private static bool HasCall(ElevatorCar car, double level, string direction)
        {
            foreach (var call in car.Assigned)
            {
                if (call.Level == level && call.Direction == direction) return true;
            }
            return false;
        }

        /// <summary>A call whose queue emptied because everyone left is gone (elevators 6.3).</summary>
        private static void DropVanishedCalls(Shaft shaft)
        {
            foreach (var car in shaft.Cars)
            {
                // In place: no one keeps the old list, and the calls that stay keep their order.
                car.Assigned.RemoveAll(call => ElevatorQueues.QueueLength(shaft, call.Level, call.Direction) <= 0);
            }
        }

        private static bool HasWorkAhead(ElevatorCar car, string direction)
        {
            // Levels the car has promised to reach: its riders' destinations and its assigned calls.
            foreach (var trip in car.Trips)
            {
                if (FloorsAhead(car, trip.Destination, direction) > 0) return true;
            }
            foreach (var call in car.Assigned)
            {
                if (FloorsAhead(car, call.Level, direction) > 0) return true;
            }
            return false;
        }

        private static bool HasWorkBehind(ElevatorCar car, string direction) => HasWorkAhead(car, Opposite(direction));

        private static bool HasWorkHere(ElevatorCar car)
        {
            foreach (var trip in car.Trips)
            {
                if (trip.Destination == car.Level) return true;
            }
            foreach (var call in car.Assigned)
            {
                if (call.Level == car.Level) return true;
            }
            return false;
        }

        /// <summary>Elevators 4.4: the nearest rider destination or call in the car's direction, else the farthest call.</summary>
        private static double? NextStop(ElevatorCar car, string direction)
        {
            // TS reduce keeps the first of equal values: a later level replaces it only when strictly nearer.
            double? nearest = null;
            foreach (var trip in car.Trips)
            {
                var level = trip.Destination;
                if (FloorsAhead(car, level, direction) <= 0) continue;
                if (nearest == null || FloorsAhead(car, level, direction) < FloorsAhead(car, nearest.Value, direction)) nearest = level;
            }
            foreach (var call in car.Assigned)
            {
                if (call.Direction != direction) continue;
                var level = call.Level;
                if (FloorsAhead(car, level, direction) <= 0) continue;
                if (nearest == null || FloorsAhead(car, level, direction) < FloorsAhead(car, nearest.Value, direction)) nearest = level;
            }
            if (nearest != null) return nearest;
            double? farthest = null;
            foreach (var call in car.Assigned)
            {
                var level = call.Level;
                if (FloorsAhead(car, level, direction) <= 0) continue;
                if (farthest == null || FloorsAhead(car, level, direction) > FloorsAhead(car, farthest.Value, direction)) farthest = level;
            }
            return farthest;
        }

        private static string TravelDirection(ElevatorCar car) => car.Direction == "idle" ? "up" : car.Direction;

        private static void StepCar(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            switch (car.Phase)
            {
                case "opening":
                    OpenDoors(context, shaft, carIndex);
                    break;
                case "dwelling":
                    Dwell(context, shaft, carIndex);
                    break;
                case "closing":
                    CloseDoors(shaft, car);
                    break;
                case "moving":
                    Move(context, shaft, carIndex);
                    break;
                case "idle":
                    Decide(context, shaft, carIndex);
                    break;
            }
        }

        /// <summary>An idle car with work leaves or opens its doors at once; a free car away from home goes home.</summary>
        private static void Decide(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            if (HasWorkHere(car))
            {
                OpenDoors(context, shaft, carIndex);
                return;
            }
            if (!IsFree(car) || car.Level != HomeTarget(shaft, car, context.State.Step))
            {
                Move(context, shaft, carIndex);
            }
        }

        private static void Move(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            if (HasWorkHere(car))
            {
                OpenDoors(context, shaft, carIndex);
                return;
            }
            var target = ChooseTarget(shaft, car, context.State.Step);
            if (target == null)
            {
                car.Phase = "idle";
                car.Direction = "idle";
                return;
            }
            var floors = Dense(target.Value) - Dense(car.Level);
            car.Direction = floors > 0 ? "up" : "down";
            var travelled = JsMath.Min(CarFloorsPerStep(shaft.Type), Math.Abs(floors));
            car.Level = Levels.IndexToLevel(Dense(car.Level) + JsMath.Sign(floors) * travelled);
            car.Phase = car.Level == target.Value ? "opening" : "moving";
            if (car.Level == target.Value && IsFree(car))
            {
                car.Phase = "idle";
                car.Direction = "idle";
            }
        }

        private static double CarFloorsPerStep(string type)
        {
            var speeds = Balance.CarFloorsPerStep;
            if (type == "express") return speeds.Express;
            if (type == "service") return speeds.Service;
            return speeds.Standard;
        }

        /// <summary>The next stop, reversing first when the work is all behind; a free car aims for home.</summary>
        private static double? ChooseTarget(Shaft shaft, ElevatorCar car, double step)
        {
            if (IsFree(car))
            {
                var home = HomeTarget(shaft, car, step);
                return car.Level == home ? (double?)null : home;
            }
            var direction = TravelDirection(car);
            var ahead = NextStop(car, direction);
            if (ahead != null) return ahead;
            return NextStop(car, Opposite(direction));
        }

        /// <summary>
        /// Elevators 4.1: the doors open and the first rider gets off and the first person in line boards.
        /// The car picks its direction first. The exchange goes on at one person per step while the doors
        /// stay open (4.3).
        /// </summary>
        private static void OpenDoors(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            LetOneRiderOut(context, shaft, carIndex);
            car.Direction = DirectionAtStop(shaft, car);
            var direction = TravelDirection(car);
            BoardPeople(context, shaft, carIndex, direction);
            car.Assigned = car.Assigned.FindAll(call => call.Level != car.Level);
            var dwellSteps = BandAt(shaft, context.State.Step).DwellSeconds / Clock.SecondsPerStep;
            car.Phase = dwellSteps > 0 || ExchangePending(shaft, car, direction) ? "dwelling" : "closing";
            car.PhaseStepsLeft = dwellSteps;
        }

        /// <summary>Somebody still has to get off here, or is in line for the car and there is room.</summary>
        private static bool ExchangePending(Shaft shaft, ElevatorCar car, string direction)
        {
            foreach (var trip in car.Trips)
            {
                if (trip.Destination == car.Level) return true;
            }
            return !IsFull(shaft, car) && ElevatorQueues.QueueLength(shaft, car.Level, direction) > 0;
        }

        private static QueueEntry? FrontOf(Shaft shaft, double level, string direction)
        {
            if (!shaft.Queues.TryGetValue(JsNumber.ToJsString(level), out var stop)) return null;
            var queue = direction == "up" ? stop.Up : stop.Down;
            return queue.Count > 0 ? queue[0] : null;
        }

        /// <summary>At most one person boards per step: the front of the line, who has walked to the door.</summary>
        private static bool BoardPeople(StepContext context, Shaft shaft, int carIndex, string direction)
        {
            var car = shaft.Cars[carIndex];
            var front = FrontOf(shaft, car.Level, direction);
            // A guardian steps in only when the car has room for the children right behind them too.
            var roomNeeded = front != null ? 1 + Trek.RidersBroughtBy(context, front.Person) : 1;
            if (Balance.CarCapacity(shaft.Type) - car.Riders.Count < roomNeeded) return false;
            var boarded = ElevatorQueues.BoardFromQueue(shaft, carIndex, car.Level, direction, context.State.Step, 1);
            foreach (var person in boarded)
            {
                Trek.BoardRider(context, person);
                var pool = context.State.People;
                var slot = People.SlotOfPerson(pool, People.ParsePersonId(person) ?? -1);
                Heat.AddCarRider(
                    context.State,
                    shaft.Id,
                    carIndex,
                    shaft.Type != "service" && slot >= 0 && Trek.IsWorker(pool, slot));
            }
            if (boarded.Count > 0) Trek.RealignQueue(context, shaft, car.Level, direction);
            return boarded.Count > 0;
        }

        /// <summary>The noise and dirt of the car count as stress for the minutes the rider spent in it.</summary>
        private static void FeelCar(StepContext context, Shaft shaft, int carIndex, string person, double rideSteps)
        {
            var state = context.State;
            var slot = People.SlotOfPerson(state.People, People.ParsePersonId(person) ?? -1);
            if (slot < 0) return;
            var levels = Heat.CarLevels(state, shaft.Id, carIndex);
            var minutes = rideSteps / 6;
            var parts = (
                Noise: TripLedger.MindsNoiseAndWalks(state.People, slot) ? Heat.StressPerMinute(levels.Noise, 0) : 0,
                Dirt: Heat.StressPerMinute(0, levels.Dirt));
            var felt = Heat.StepsFelt(parts.Noise + parts.Dirt, minutes, state.People.Id[slot], state.Step);
            TripLedger.AddSurroundings(state.People, slot, felt, parts);
        }

        /// <summary>At most one rider per step gets off at the car's level, the one who boarded first.</summary>
        private static bool LetOneRiderOut(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            var index = car.Trips.FindIndex(candidate => candidate.Destination == car.Level);
            if (index < 0 || index >= car.Riders.Count) return false;
            var trip = car.Trips[index];
            var person = car.Riders[index];
            context.Events.Add(new RideFinishedEvent
            {
                Step = context.State.Step,
                Person = person,
                ShaftId = shaft.Id,
                CarIndex = carIndex,
                Level = car.Level,
                WaitSteps = trip.WaitSteps,
                RideSteps = context.State.Step - trip.BoardedStep,
            });
            car.Riders.RemoveAt(index);
            car.Trips.RemoveAt(index);
            FeelCar(context, shaft, carIndex, person, context.State.Step - trip.BoardedStep);
            Trek.AlightRider(context, person, car.Level);
            return true;
        }

        /// <summary>Elevators 4.2: keep going with work ahead, else turn for work behind, else wait to be free.</summary>
        private static string DirectionAtStop(Shaft shaft, ElevatorCar car)
        {
            var direction = TravelDirection(car);
            if (HasWorkAhead(car, direction) || ElevatorQueues.QueueLength(shaft, car.Level, direction) > 0)
            {
                return direction;
            }
            if (ElevatorQueues.QueueLength(shaft, car.Level, Opposite(direction)) > 0 || HasWorkBehind(car, direction))
            {
                return Opposite(direction);
            }
            return direction;
        }

        /// <summary>The doors stay open while people get off or board; the dwell time counts the quiet steps.</summary>
        private static void Dwell(StepContext context, Shaft shaft, int carIndex)
        {
            var car = shaft.Cars[carIndex];
            var alighted = LetOneRiderOut(context, shaft, carIndex);
            var boarded = BoardPeople(context, shaft, carIndex, TravelDirection(car));
            if (alighted || boarded) return;
            car.PhaseStepsLeft -= 1;
            if (car.PhaseStepsLeft <= 0) car.Phase = "closing";
        }

        /// <summary>A car that leaves full gives up the calls it would have answered in its direction (6.3).</summary>
        private static void CloseDoors(Shaft shaft, ElevatorCar car)
        {
            if (IsFull(shaft, car))
            {
                var direction = TravelDirection(car);
                car.Assigned = car.Assigned.FindAll(call => call.Direction != direction);
            }
            car.Phase = "idle";
            if (IsFree(car)) car.Direction = "idle";
        }

        private sealed class WaitingCall
        {
            public WaitingCall(double level, string direction, double age)
            {
                Level = level;
                Direction = direction;
                Age = age;
            }

            public double Level { get; }
            public string Direction { get; }
            public double Age { get; }
        }

        private static readonly string[] BothDirections = { "up", "down" };

        private static List<WaitingCall> UnassignedCalls(Shaft shaft, double step)
        {
            var calls = new List<WaitingCall>();
            foreach (var key in shaft.Queues.Keys)
            {
                var level = double.Parse(key, System.Globalization.CultureInfo.InvariantCulture);
                foreach (var direction in BothDirections)
                {
                    var age = ElevatorQueues.HallCallAge(shaft, level, direction, step);
                    var taken = false;
                    foreach (var car in shaft.Cars)
                    {
                        if (HasCall(car, level, direction))
                        {
                            taken = true;
                            break;
                        }
                    }
                    if (age != null && !taken) calls.Add(new WaitingCall(level, direction, age.Value));
                }
            }
            JsArray.StableSort(calls, (a, b) =>
            {
                var order = b.Age - a.Age;
                if (order == 0 || double.IsNaN(order)) order = Dense(a.Level) - Dense(b.Level);
                if (order == 0 || double.IsNaN(order)) order = (a.Direction == "down" ? 1 : 0) - (b.Direction == "down" ? 1 : 0);
                return order < 0 ? -1 : order > 0 ? 1 : 0;
            });
            return calls;
        }

        /// <summary>Elevators 6.2: oldest call first, to the nearest eligible car.</summary>
        private static void Dispatch(Shaft shaft, double step)
        {
            var band = BandAt(shaft, step);
            foreach (var call in UnassignedCalls(shaft, step))
            {
                var choice = PickCar(shaft, call, band);
                if (choice < 0) continue;
                var car = shaft.Cars[choice];
                var wasFree = IsFree(car);
                car.Assigned.Add(new HallCall { Level = call.Level, Direction = call.Direction });
                if (wasFree) car.Direction = HeadingFor(car, call);
            }
        }

        private static string HeadingFor(ElevatorCar car, WaitingCall call)
        {
            var floors = Dense(call.Level) - Dense(car.Level);
            if (floors == 0) return call.Direction;
            return floors > 0 ? "up" : "down";
        }

        /// <summary>The index of the car to send, or -1 when none may answer.</summary>
        private static int PickCar(Shaft shaft, WaitingCall call, ShaftBand band)
        {
            var everyCarFree = true;
            foreach (var car in shaft.Cars)
            {
                if (!IsFree(car))
                {
                    everyCarFree = false;
                    break;
                }
            }
            var best = -1;
            double bestDistance = 0;
            var bestComing = false;
            for (var index = 0; index < shaft.Cars.Count; index++)
            {
                var car = shaft.Cars[index];
                var distance = Math.Abs(Dense(call.Level) - Dense(car.Level));
                var coming = IsComingCar(shaft, car, call.Level, call.Direction, band.Mode);
                var reachable =
                    IsFree(car) &&
                    (distance <= band.ResponseDistance || call.Age >= Balance.CallPatienceSteps || everyCarFree);
                if (!coming && !reachable) continue;
                if (best < 0 || distance < bestDistance || (distance == bestDistance && coming && !bestComing))
                {
                    best = index;
                    bestDistance = distance;
                    bestComing = coming;
                }
            }
            return best;
        }

        /// <summary>Elevators 7.3: in an express band a loaded car does not make extra stops above the lobby stop.</summary>
        private static bool SkipsCall(Shaft shaft, ElevatorCar car, double level, string direction, string mode)
        {
            string? expressDirection = mode == "expressUp" ? "up" : mode == "expressDown" ? "down" : null;
            return expressDirection == direction &&
                car.Direction == direction &&
                car.Riders.Count > 0 &&
                Dense(level) > Dense(LobbyStop(shaft));
        }

        private static bool IsComingCar(Shaft shaft, ElevatorCar car, double level, string direction, string mode) =>
            !IsFree(car) &&
            !SkipsCall(shaft, car, level, direction, mode) &&
            car.Direction == direction &&
            FloorsAhead(car, level, direction) > 0 &&
            !IsFull(shaft, car);
    }
}
