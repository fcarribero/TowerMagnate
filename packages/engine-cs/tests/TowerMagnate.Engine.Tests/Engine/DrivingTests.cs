using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of driving.test.ts.</summary>
    public class DrivingTests
    {
        /// <summary>An office on level 2, a ramp and two spaces on S1 and an elevator from S1 to 2, at 3 stars.</summary>
        private static (TowerState State, string Space) DrivingTower()
        {
            var plan = new TowerPlan
            {
                Seed = 11,
                Lobby = (0, 79, null),
                Floors =
                {
                    new PlannedFloors { From = 2, To = 2, X0 = 0, X1 = 79 },
                    new PlannedFloors { From = -1, To = -1, X0 = 0, X1 = 79 },
                },
                Units =
                {
                    new PlannedUnit { Type = "office", Level = 2, X = 0 },
                    new PlannedUnit { Type = "parking-ramp", Level = -1, X = 0 },
                    new PlannedUnit { Type = "parking-space", Level = -1, X = 16 },
                },
                Shafts = { new PlannedShaft { Type = "standard", X = 40, Bottom = -1, Top = 2 } },
            };
            var built = TowerBuilder.BuildTower(plan);
            built.State.Stars = 3;
            People.AddPeopleForUnit(built.State, built.UnitIds[0]);
            return (built.State, built.UnitIds[2]);
        }

        /// <summary>Gives the first `drivers` workers a vehicle and everyone else none.</summary>
        private static List<double> SetDrivers(TowerState state, int drivers)
        {
            var pool = state.People;
            var ids = new List<double>();
            double seed = 0;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var wanted = slot < drivers;
                do
                {
                    seed += 1;
                    pool.NameSeed[slot] = seed;
                } while (Parking.HasVehicle(pool, slot) != wanted);
                if (wanted) ids.Add(pool.Id[slot]);
            }
            return ids;
        }

        private sealed class Sightings
        {
            /// <summary>Where each person was first seen on their way in, by person id.</summary>
            public Dictionary<double, (double Level, double Column)> FirstIn = new Dictionary<double, (double Level, double Column)>();
            /// <summary>Where each person was last seen on their way out, by person id.</summary>
            public Dictionary<double, (double Level, double Column)> LastOut = new Dictionary<double, (double Level, double Column)>();
        }

        private static SimulationSystem Watcher(Sightings seen) => context =>
        {
            var pool = context.State.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var phase = OfficeRoutine.RoutineAt(pool, slot)?.Phase;
                var id = pool.Id[slot];
                var place = (pool.Level[slot], pool.Column[slot]);
                if (phase == "walkingIn" && !seen.FirstIn.ContainsKey(id)) seen.FirstIn[id] = place;
                if (phase == "leaving") seen.LastOut[id] = place;
            }
        };

        private static TowerState Run(TowerState state, double steps, Sightings seen)
        {
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                Step.TowerSystems.Append(Watcher(seen)).ToArray()));
            return engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps).State;
        }

        private static readonly double NoonOfDayOne = Clock.StepsPerDay + 12 * 60 * Calendar.StepsPerMinute;
        private static readonly double NightOfDayOne = 2 * Clock.StepsPerDay - 60 * Calendar.StepsPerMinute;

        [Fact(DisplayName = "gets out next to the car, parks while at work and leaves with it")]
        public void ParksWhileAtWork()
        {
            var (state, space) = DrivingTower();
            var driver = SetDrivers(state, 1)[0];
            var car = Parking.SpacePlace(state.Units[space]);
            var seen = new Sightings();

            var noon = Run(state, NoonOfDayOne, seen);
            // The watcher runs after the first step of the walk, so the driver may be a column on.
            var cameIn = seen.FirstIn[driver];
            Assert.Equal(car.Level, cameIn.Level);
            Assert.True(Math.Abs(cameIn.Column - car.Column) <= 1);
            Assert.Equal(
                new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>(JsNumber.ToJsString(driver), Units.UnitNumber(space)) },
                noon.Parking.Spaces.Entries.ToList());
            foreach (var entry in seen.FirstIn)
            {
                if (entry.Key != driver) Assert.Equal(1, entry.Value.Level);
            }

            var night = Run(noon, NightOfDayOne - noon.Step, seen);
            // The same on the way out: the last step of the walk ends the trip.
            var wentOut = seen.LastOut[driver];
            Assert.Equal(car.Level, wentOut.Level);
            Assert.True(Math.Abs(wentOut.Column - car.Column) <= 1);
            Assert.Equal(0, night.Parking.Spaces.Count);
        }

        [Fact(DisplayName = "comes in by the street with extra stress when the only space is taken")]
        public void ComesInByStreetWhenSpaceTaken()
        {
            var (state, _) = DrivingTower();
            var drivers = SetDrivers(state, 2);
            var seen = new Sightings();

            var noon = Run(state, NoonOfDayOne, seen);
            var parked = noon.Parking.Spaces.Keys.Select(key => double.Parse(key, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.Single(parked);
            var walker = parked[0] == drivers[0] ? drivers[1] : drivers[0];
            var slot = noon.People.Id.IndexOf(walker);
            Assert.Equal(1, seen.FirstIn[walker].Level);
            Assert.True(noon.People.CauseParking[slot] > 0);
            Assert.NotNull(noon.LastParkingFailureStep);
        }
    }
}
