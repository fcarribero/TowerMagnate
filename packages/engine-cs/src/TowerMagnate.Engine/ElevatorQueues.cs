using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of elevator-queues.ts. A hall direction is "up" or "down".</summary>
    public static class ElevatorQueues
    {
        private static List<QueueEntry> Side(StopQueues stop, string direction) => direction == "up" ? stop.Up : stop.Down;

        /// <summary>The queue at a stop, or a new empty list that is not stored (the TS `?? []`).</summary>
        private static List<QueueEntry> QueueAt(Shaft shaft, double level, string direction) =>
            shaft.Queues.TryGetValue(JsNumber.ToJsString(level), out var stop) ? Side(stop, direction) : new List<QueueEntry>();

        private static List<QueueEntry> WritableQueue(Shaft shaft, double level, string direction)
        {
            var key = JsNumber.ToJsString(level);
            if (!shaft.Queues.TryGetValue(key, out var stop))
            {
                stop = new StopQueues();
                shaft.Queues.Set(key, stop);
            }
            return Side(stop, direction);
        }

        private static void DropEmptyStops(Shaft shaft)
        {
            // Nothing to drop: the record would be rebuilt with the same entries in the same order.
            if (!AnyEmptyStop(shaft.Queues)) return;
            var kept = new JsRecord<StopQueues>();
            foreach (var entry in shaft.Queues.Entries)
            {
                if (entry.Value.Up.Count + entry.Value.Down.Count > 0) kept.Set(entry.Key, entry.Value);
            }
            shaft.Queues = kept;
        }

        private static bool AnyEmptyStop(JsRecord<StopQueues> queues)
        {
            foreach (var stop in queues.Values)
            {
                if (stop.Up.Count + stop.Down.Count == 0) return true;
            }
            return false;
        }

        public static double QueueLength(Shaft shaft, double level, string direction) =>
            shaft.Queues.TryGetValue(JsNumber.ToJsString(level), out var stop) ? Side(stop, direction).Count : 0;

        public static bool IsQueueFull(Shaft shaft, double level, string direction) =>
            QueueLength(shaft, level, direction) >= Balance.ElevatorQueueCapacity;

        /// <summary>Added to the cost of a ride while its queue is full (routing section 8.3).</summary>
        public static double FullQueueSurcharge(Shaft shaft, double level, string direction) =>
            IsQueueFull(shaft, level, direction) ? Balance.FullQueueRouteCost : 0;

        /// <summary>
        /// What waiting for a ride adds to its route cost: every person in line adds a fixed amount, and
        /// a full queue adds the full-queue surcharge on top.
        /// </summary>
        public static double QueueRouteCost(Shaft shaft, double level, string direction) =>
            QueueLength(shaft, level, direction) * Balance.RouteQueuePersonCost +
            FullQueueSurcharge(shaft, level, direction);

        /// <summary>The step at which a person who found the queue full looks at it again.</summary>
        public static double NextQueueCheckStep(double step) => step + Balance.FullQueueRecheckSteps;

        /// <summary>Puts a person at the back of a queue. Returns false, and changes nothing, when it is full.</summary>
        public static bool JoinQueue(Shaft shaft, double level, string direction, string person, double destination, double step)
        {
            if (IsQueueFull(shaft, level, direction))
            {
                return false;
            }
            WritableQueue(shaft, level, direction).Add(new QueueEntry { Person = person, Destination = destination, JoinedStep = step });
            return true;
        }

        /// <summary>A hall call is a non-empty queue; its age counts from when the person at the front joined.</summary>
        public static double? HallCallAge(Shaft shaft, double level, string direction, double step)
        {
            var queue = QueueAt(shaft, level, direction);
            return queue.Count > 0 ? step - queue[0].JoinedStep : (double?)null;
        }

        /// <summary>Takes people out of every queue of every shaft; those behind move up.</summary>
        public static void LeaveQueues(TowerState state, IEnumerable<string> people)
        {
            var leaving = new HashSet<string>(people, StringComparer.Ordinal);
            if (leaving.Count == 0)
            {
                return;
            }
            foreach (var shaft in state.Shafts.Values)
            {
                foreach (var stop in shaft.Queues.Values)
                {
                    // A line nobody leaves would be copied as it is.
                    if (AnyLeaving(stop.Up, leaving)) stop.Up = stop.Up.FindAll(entry => !leaving.Contains(entry.Person));
                    if (AnyLeaving(stop.Down, leaving)) stop.Down = stop.Down.FindAll(entry => !leaving.Contains(entry.Person));
                }
                DropEmptyStops(shaft);
                foreach (var car in shaft.Cars)
                {
                    // A car nobody leaves, with no trip past its riders, would be rebuilt as it is.
                    if (car.Trips.Count <= car.Riders.Count && !AnyLeaving(car.Riders, leaving)) continue;
                    var staying = new List<bool>();
                    foreach (var rider in car.Riders) staying.Add(!leaving.Contains(rider));
                    var riders = new List<string>();
                    for (var index = 0; index < car.Riders.Count; index++)
                    {
                        if (staying[index]) riders.Add(car.Riders[index]);
                    }
                    var trips = new List<RiderTrip>();
                    for (var index = 0; index < car.Trips.Count; index++)
                    {
                        // `staying[index]` is undefined past the riders, so that trip is dropped.
                        if (index < staying.Count && staying[index]) trips.Add(car.Trips[index]);
                    }
                    car.Riders = riders;
                    car.Trips = trips;
                }
            }
        }

        private static bool AnyLeaving(List<QueueEntry> line, HashSet<string> leaving)
        {
            foreach (var entry in line)
            {
                if (leaving.Contains(entry.Person)) return true;
            }
            return false;
        }

        private static bool AnyLeaving(List<string> riders, HashSet<string> leaving)
        {
            foreach (var rider in riders)
            {
                if (leaving.Contains(rider)) return true;
            }
            return false;
        }

        /// <summary>
        /// Boards people from the front of a queue into a car, in queue order, until the queue is empty
        /// or the car is full, at most `limit` people (elevators 4.1 and 4.3). Returns who boarded.
        /// </summary>
        public static List<string> BoardFromQueue(
            Shaft shaft,
            int carIndex,
            double level,
            string direction,
            double step,
            double limit = double.PositiveInfinity)
        {
            var boardedPeople = new List<string>();
            if (carIndex < 0 || carIndex >= shaft.Cars.Count)
            {
                return boardedPeople;
            }
            var car = shaft.Cars[carIndex];
            var room = JsMath.Min(limit, JsMath.Max(0, Balance.CarCapacity(shaft.Type) - car.Riders.Count));
            var queue = QueueAt(shaft, level, direction);
            var boarding = queue.GetRange(0, SliceEnd(room, queue.Count));
            if (boarding.Count > 0)
            {
                WritableQueue(shaft, level, direction).RemoveRange(0, boarding.Count);
                foreach (var entry in boarding) car.Riders.Add(entry.Person);
                foreach (var entry in boarding)
                {
                    car.Trips.Add(new RiderTrip
                    {
                        Destination = entry.Destination,
                        BoardedStep = step,
                        WaitSteps = step - entry.JoinedStep,
                    });
                }
                DropEmptyStops(shaft);
            }
            foreach (var entry in boarding) boardedPeople.Add(entry.Person);
            return boardedPeople;
        }

        /// <summary>The end index of `slice(0, end)` on a list of `length` items.</summary>
        private static int SliceEnd(double end, int length)
        {
            if (double.IsNaN(end)) return 0;
            var truncated = Math.Truncate(end);
            if (truncated < 0) return (int)Math.Max(length + truncated, 0);
            return (int)Math.Min(truncated, length);
        }
    }
}
