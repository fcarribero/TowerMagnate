using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class PlannedUnit
    {
        public string Type { get; set; } = "";
        public double Level { get; set; }
        public double X { get; set; }
    }

    internal sealed class PlannedFloors
    {
        public double From { get; set; }
        public double To { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    /// <summary>A stair or escalator flight from `Level` to the level above, laid on free floor.</summary>
    internal sealed class PlannedFlight
    {
        public string Type { get; set; } = "";
        public double X { get; set; }
        public double Level { get; set; }
    }

    internal sealed class PlannedShaft
    {
        /// <summary>"standard", "service" or "express".</summary>
        public string Type { get; set; } = "";
        public double X { get; set; }
        public double Bottom { get; set; }
        public double Top { get; set; }
        /// <summary>Cars parked at the bottom level; one when left out.</summary>
        public double? Cars { get; set; }
    }

    /// <summary>A tower laid straight into the grid, without going through commands or their rules.</summary>
    internal sealed class TowerPlan
    {
        public double? Seed { get; set; }
        public (double X0, double X1, double? Height)? Lobby { get; set; }
        public List<PlannedFloors> Floors { get; set; } = new List<PlannedFloors>();
        public List<PlannedUnit> Units { get; set; } = new List<PlannedUnit>();
        public List<PlannedShaft> Shafts { get; set; } = new List<PlannedShaft>();
        public List<PlannedFlight> Flights { get; set; } = new List<PlannedFlight>();
    }

    internal sealed class BuiltTower
    {
        public BuiltTower(TowerState state, List<string> unitIds, List<string> shaftIds, List<string> flightIds)
        {
            State = state;
            UnitIds = unitIds;
            ShaftIds = shaftIds;
            FlightIds = flightIds;
        }

        public TowerState State { get; }
        public List<string> UnitIds { get; }
        public List<string> ShaftIds { get; }
        public List<string> FlightIds { get; }
    }

    /// <summary>
    /// Port of testing/tower-builder.ts (`buildTower`, `plainTowerPlan`): places a lobby, floors, units,
    /// shafts and stair flights.
    /// </summary>
    internal static class TowerBuilder
    {
        private const double MainLobbyLevel = 1;

        public static BuiltTower BuildTower(TowerPlan plan)
        {
            var state = State.CreateTower(plan.Seed ?? 1);
            if (plan.Lobby != null) PlaceLobby(state, plan.Lobby.Value);
            foreach (var floors in plan.Floors) PlaceFloors(state, floors);
            var unitIds = new List<string>();
            foreach (var unit in plan.Units) unitIds.Add(PlaceUnit(state, unit));
            var shaftIds = new List<string>();
            foreach (var shaft in plan.Shafts) shaftIds.Add(PlaceShaft(state, shaft));
            var flightIds = new List<string>();
            foreach (var flight in plan.Flights) flightIds.Add(PlaceFlight(state, flight));
            return new BuiltTower(state, unitIds, shaftIds, flightIds);
        }

        /// <summary>A main lobby on level 1 and floors on levels 2..floorCount, all over the same columns.</summary>
        public static TowerPlan PlainTowerPlan(double floorCount, double x0, double x1)
        {
            var plan = new TowerPlan { Lobby = (x0, x1, null) };
            if (floorCount > 1) plan.Floors.Add(new PlannedFloors { From = 2, To = floorCount, X0 = x0, X1 = x1 });
            return plan;
        }

        private static void PlaceLobby(TowerState state, (double X0, double X1, double? Height) lobby)
        {
            Grid.SetStructure(state.Grid, MainLobbyLevel, lobby.X0, lobby.X1, "lobby");
            state.Grid.MainLobbyHeight = lobby.Height ?? 1;
        }

        private static void PlaceFloors(TowerState state, PlannedFloors floors)
        {
            foreach (var level in LevelsBetween(floors.From, floors.To))
            {
                Grid.SetStructure(state.Grid, level, floors.X0, floors.X1, "floor");
            }
        }

        private static string PlaceUnit(TowerState state, PlannedUnit unit)
        {
            var definition = Balance.UnitCatalog[unit.Type];
            if (!(definition.Height is FixedHeight fixedHeight))
            {
                throw new InvalidOperationException("Unit type " + unit.Type + " is not a fixed-height unit; plan it as a shaft");
            }
            var top = LevelOffset(unit.Level, fixedHeight.Floors - 1);
            var id = TakeId(state, "u");
            Occupy(state, LevelsBetween(unit.Level, top), unit.X, unit.X + definition.Width - 1, new UnitOccupant { Id = id }, unit.Type);
            var placed = Units.NewUnit(id, unit.Type, unit.X, unit.Level);
            placed.Listed = true;
            placed.PlacedAtStep = state.Step;
            state.Units.Set(id, placed);
            return id;
        }

        internal static string PlaceShaft(TowerState state, PlannedShaft shaft)
        {
            var definition = Balance.UnitCatalog[Shared.Units.ShaftUnitTypes[shaft.Type]];
            var id = TakeId(state, "s");
            Occupy(state, LevelsBetween(shaft.Bottom, shaft.Top), shaft.X, shaft.X + definition.Width - 1, new ShaftOccupant { Id = id }, shaft.Type);
            var cars = new List<ElevatorCar>();
            for (var index = 0; index < (shaft.Cars ?? 1); index++) cars.Add(Shafts.IdleCar(shaft.Bottom, 0, 0));
            state.Shafts.Set(id, new Shaft
            {
                Id = id,
                Type = shaft.Type,
                X = shaft.X,
                Bottom = shaft.Bottom,
                Top = shaft.Top,
                Cars = cars,
                Stops = Shafts.DefaultStops(shaft.Type, new ShaftRange(shaft.X, shaft.Bottom, shaft.Top), state.Grid),
                Schedule = Shafts.DefaultSchedule(),
                Queues = new JsRecord<StopQueues>(),
                Paid = 0,
                PlacedAtStep = state.Step,
            });
            return id;
        }

        private static string PlaceFlight(TowerState state, PlannedFlight flight)
        {
            var id = TakeId(state, "t");
            var x1 = flight.X + Balance.UnitCatalog[flight.Type].Width - 1;
            var landing = LevelOffset(flight.Level, 1);
            Occupy(state, new List<double> { flight.Level }, flight.X, x1, new TransportOccupant { Id = id, Part = "footprint" }, flight.Type);
            Occupy(state, new List<double> { landing }, flight.X, x1, new TransportOccupant { Id = id, Part = "landing" }, flight.Type);
            state.Transports.Set(id, new Transport { Id = id, Type = flight.Type, X = flight.X, Level = flight.Level, Paid = 0, PlacedAtStep = state.Step });
            return id;
        }

        private static void Occupy(TowerState state, List<double> levels, double x0, double x1, OccupantRef occupant, string what)
        {
            foreach (var level in levels)
            {
                if (Grid.CellsWithoutStructure(state.Grid, level, x0, x1) > 0)
                {
                    throw new InvalidOperationException("Planned " + what + " at " + x0 + ".." + x1 + " on level " + level + " has no floor");
                }
                Grid.AddOccupant(state.Grid, level, x0, x1, occupant);
            }
        }

        private static string TakeId(TowerState state, string prefix)
        {
            var id = prefix + JsNumber.ToJsString(state.NextId);
            state.NextId += 1;
            return id;
        }

        private static List<double> LevelsBetween(double from, double to)
        {
            if (from > to) throw new ArgumentOutOfRangeException(nameof(from), "Level range " + from + ".." + to + " is upside down");
            var levels = new List<double>();
            double? level = from;
            while (level != null && level.Value <= to)
            {
                levels.Add(level.Value);
                level = Levels.LevelAbove(level.Value);
            }
            return levels;
        }

        private static double LevelOffset(double level, double floorsUp)
        {
            var current = level;
            for (var count = 0; count < floorsUp; count++)
            {
                var next = Levels.LevelAbove(current);
                if (next == null) throw new ArgumentOutOfRangeException(nameof(floorsUp), "No level " + floorsUp + " floors above " + level);
                current = next.Value;
            }
            return current;
        }
    }

    /// <summary>Port of testing/person-snapshot.ts: the tower the snapshot tests use.</summary>
    internal static class PersonSnapshot
    {
        public const int SnapshotPeople = 20_000;
        private const double OfficeWorkers = 6;

        /// <summary>Offices of 6 workers each, then one double room of 2 guests: exactly `people` people.</summary>
        public static TowerState TowerWithPeople(int people)
        {
            var state = State.CreateTower(20270218);
            var offices = Math.Floor(people / OfficeWorkers);
            for (var index = 1; index <= offices; index++)
            {
                var id = "u" + index;
                state.Units.Set(id, Units.NewUnit(id, "office", 0, 2));
                People.AddPeopleForUnit(state, id);
            }
            var roomId = "u" + (offices + 1);
            state.Units.Set(roomId, Units.NewUnit(roomId, "double-room", 0, 3));
            People.AddPeopleForUnit(state, roomId);
            return state;
        }
    }
}
