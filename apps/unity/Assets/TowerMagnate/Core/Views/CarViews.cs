using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of shaftView and carViews in packages/host/src/views/snapshot.ts: the shafts and the cars
    /// of a tower as the client draws them. Simulation thread: it reads the live state.
    /// </summary>
    public static class CarViews
    {
        /// <summary>shaftView: the shaft's id, type, column, bottom and top levels and its stops.</summary>
        public static ShaftVisual ShaftOf(Shaft shaft)
        {
            var stops = new int[shaft.Stops.Count];
            for (var i = 0; i < stops.Length; i++) stops[i] = (int)shaft.Stops[i];
            return new ShaftVisual
            {
                Id = shaft.Id,
                Type = ElevatorPlan.TypeOf(shaft.Type),
                X = (int)shaft.X,
                Bottom = (int)shaft.Bottom,
                Top = (int)shaft.Top,
                Stops = stops,
            };
        }

        /// <summary>carViews over every shaft in order, into `into` after clearing it. Makes nothing on the heap once `into` has room.</summary>
        public static void Collect(List<Shaft> shafts, List<CarView> into)
        {
            into.Clear();
            foreach (var shaft in shafts)
            {
                var number = (int)PeopleViews.EntityNumber(shaft.Id, 's');
                var type = ElevatorPlan.TypeOf(shaft.Type);
                var cars = shaft.Cars;
                for (var index = 0; index < cars.Count; index++)
                {
                    var car = cars[index];
                    into.Add(new CarView
                    {
                        ShaftId = shaft.Id,
                        ShaftNumber = number < 0 ? 0 : number,
                        Type = type,
                        X = (int)shaft.X,
                        Index = index,
                        Position = WorldMap.LevelIndex((int)car.Level),
                        Load = car.Riders.Count,
                        DoorsOpen = DoorsOpenIn(car.Phase),
                    });
                }
            }
        }

        /// <summary>carViews of a whole tower, in the order of its shaft record.</summary>
        public static List<CarView> Collect(TowerState state)
        {
            var shafts = new List<Shaft>(state.Shafts.Values);
            var cars = new List<CarView>();
            Collect(shafts, cars);
            return cars;
        }

        /// <summary>
        /// A car's phase is what it does in its next step: after the doors open (openDoors in
        /// elevators.ts) it dwells or closes, so the doors are open in both; "opening" has not
        /// opened them yet.
        /// </summary>
        public static bool DoorsOpenIn(string phase) => phase == "dwelling" || phase == "closing";
    }
}
