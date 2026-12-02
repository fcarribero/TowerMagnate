using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/event-showcase-tower.ts.</summary>
    internal static class EventShowcaseTower
    {
        private const double CathedralLevel = 101;
        private const double CathedralX = 170;
        private const double RoomLevel = 2;
        private const double RoomX = 41;

        /// <summary>
        /// A 100-floor tower with a cathedral on top and one dirty hotel room, for looking at the wedding
        /// and infestation scenes. Rating 5 so the cathedral is unlocked.
        /// </summary>
        public static TowerState Build()
        {
            var built = TowerBuilder.BuildTower(new TowerPlan
            {
                Lobby = (40, 339, null),
                Floors = new List<PlannedFloors>
                {
                    new PlannedFloors { From = 2, To = 100, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 101, To = 104, X0 = 140, X1 = 200 },
                },
                Units = new List<PlannedUnit>
                {
                    new PlannedUnit { Type = "single-room", Level = RoomLevel, X = RoomX },
                    new PlannedUnit { Type = "cathedral", Level = CathedralLevel, X = CathedralX },
                },
                Shafts = new List<PlannedShaft>
                {
                    new PlannedShaft { Type = "express", X = 60, Bottom = 1, Top = 90 },
                    new PlannedShaft { Type = "standard", X = 150, Bottom = 90, Top = 101 },
                },
            });
            var state = built.State;
            if (state.Units.TryGetValue(built.UnitIds[0], out var room) && room.Hotel != null) room.Hotel.State = "dirty";
            state.Stars = 5;
            return state;
        }
    }
}
