using System;
using System.Collections.Generic;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EnginePeople = TowerMagnate.Engine.People;
using SharedPeople = TowerMagnate.Engine.Shared.People;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of the people part of packages/host/src/views/snapshot.ts: `peopleViews` with no
    /// viewport, `standsStill`, `modeOfPhase`, `flightOf` and `stressLevel`. Simulation thread only.
    /// </summary>
    public static class PeopleViews
    {
        public const byte ModeWalk = 0;
        public const byte ModeWait = 1;
        public const byte ModeStairs = 2;
        public const byte ModeRide = 3;
        public const byte ModeInside = 4;

        static readonly string[] ModeNames = { "walk", "wait", "stairs", "ride", "inside" };

        /// <summary>An office worker sitting at the desk, at lunch or at the clinic is not walking, even with a plan.</summary>
        static readonly string[] RestingPhases = { "atOffice", "atLunch", "atMedical" };

        public static string ModeOfPhase(string phase, bool atHome) => ModeNames[ModeCodeOfPhase(phase, atHome)];

        /// <summary>ModeOfPhase as one of the Mode constants.</summary>
        public static byte ModeCodeOfPhase(string phase, bool atHome)
        {
            switch (phase)
            {
                case "idle": return atHome ? ModeInside : ModeWalk;
                case "onStairs":
                case "onEscalator": return ModeStairs;
                case "queued":
                case "waitingBesideQueue": return ModeWait;
                case "riding": return ModeRide;
                default: return ModeWalk;
            }
        }

        /// <summary>
        /// True when an idle person stands still at a place of their own: they have no pending trip,
        /// sit in a resting office phase, or stand inside a unit. Only then do they show as inside.
        /// </summary>
        public static bool StandsStill(TowerState state, int slot, int level, int column) => StandsStill(state, slot, level, column, null);

        static bool StandsStill(TowerState state, int slot, int level, int column, PeopleViewBuffers? buffers)
        {
            if (state.People.Trip[slot] == EnginePeople.NoTrip) return true;
            var occupant = buffers != null ? buffers.OccupantAt(state.Grid, level, column) : Grid.OccupantAt(state.Grid, level, column);
            if (occupant is UnitOccupant) return true;
            var phase = OfficeRoutine.RoutinePhaseAt(state.People, slot);
            return phase != null && Array.IndexOf(RestingPhases, phase) >= 0;
        }

        /// <summary>The stress level of a person, from the 0 to 10 score of their stress in steps: 0 normal, 1 stressed, 2 very stressed (the stress mark).</summary>
        public static byte StressLevel(double steps)
        {
            var score = StressScore.Score(steps);
            if (score >= Balance.StressScoreRedFrom) return 2;
            if (score >= Balance.StressScorePinkFrom) return 1;
            return 0;
        }

        /// <summary>The 0 to 10 score of a person's stress in steps as 0 to 255, rounded: the silhouette's red in the stress view.</summary>
        public static byte StressShade(double steps)
        {
            var score = StressScore.Score(steps);
            return (byte)Math.Max(0, Math.Min(255, Math.Round(score * 25.5)));
        }

        /// <summary>How far along its flight a person on stairs or an escalator is; null in any other phase.</summary>
        public static FlightInfo? FlightOf(TowerState state, int slot, string phase)
        {
            if (phase != "onStairs" && phase != "onEscalator") return null;
            var steps = phase == "onStairs" ? Balance.StairFlightSteps : Balance.EscalatorFlightSteps;
            var pool = state.People;
            var remaining = pool.LegStep[slot] - state.Step;
            var done = Math.Min(Math.Max(steps - remaining, 0), steps);
            return new FlightInfo((int)done, (int)steps, Climbs(pool.Level[slot], pool.LegLevel[slot]));
        }

        /// <summary>True when the flight from `from` ends on a higher level; a leg with no level counts as up.</summary>
        static bool Climbs(double from, double to) =>
            !Levels.IsLevel(from) || !Levels.IsLevel(to) || Levels.LevelToIndex(to) > Levels.LevelToIndex(from);

        /// <summary>
        /// The people `peopleViews` returns for a viewport over the whole tower, in pool order (by
        /// increasing id), into `into` after clearing it. Left out: people outside the tower, people
        /// asleep, and idle people standing in a unit where someone sleeps.
        /// </summary>
        public static void Collect(TowerState state, PeopleViewBuffers buffers, List<DrawnPerson> into)
        {
            into.Clear();
            var pool = state.People;
            var rides = buffers.Rides;
            var sleeping = buffers.SleepingUnits;
            FillRides(buffers.ShaftsOf(state), rides);
            var asleep = FillSleepingUnits(pool, buffers);
            var kinds = SharedPeople.PersonKinds;

            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (asleep[slot] || OutsideTower.IsOutsideTower(pool, slot)) continue;
                var phase = Trek.TrekPhaseAt(pool, slot);
                var level = (int)pool.Level[slot];
                var column = (int)pool.Column[slot];
                if (phase == "idle" && sleeping.Count > 0 && IsInSleepingUnit(state.Grid, level, column, sleeping, buffers)) continue;

                var riderSlot = -1;
                var carKey = 0u;
                byte shaftType = 0;
                if (phase == "riding" && rides.TryGetValue(pool.Id[slot], out var ride))
                {
                    level = ride.CarLevel;
                    column = ride.ShaftX;
                    riderSlot = ride.RiderSlot;
                    carKey = ride.CarKey;
                    shaftType = ride.ShaftType;
                }
                var kindIndex = pool.Kind[slot];
                into.Add(new DrawnPerson
                {
                    Slot = slot,
                    Id = pool.Id[slot],
                    Kind = kindIndex >= 0 && kindIndex < kinds.Length ? kinds[(int)kindIndex] : "",
                    X = column,
                    Level = level,
                    // Only an idle person's mode reads standsStill, so it is not worked out for the others.
                    Mode = ModeCodeOfPhase(phase, phase == "idle" && StandsStill(state, slot, level, column, buffers)),
                    FacingLeft = pool.Facing[slot] == 1,
                    Stress = buffers.StressLevelAt(slot, pool.Stress[slot]),
                    StressShade = buffers.StressShadeAt(slot),
                    Carrying = VenueStaff.IsCarryingBag(pool, slot),
                    Uniform = Outfit.OutfitOf(pool, slot) == "uniform",
                    Flight = FlightOf(state, slot, phase),
                    RiderSlot = riderSlot,
                    RiderCarKey = carKey,
                    RiderShaftType = shaftType,
                });
            }
        }

        /// <summary>Where every rider is: the shaft's column and type, the car's level and key, and the rider's index in the car.</summary>
        static void FillRides(List<Shaft> shafts, Dictionary<double, PeopleViewBuffers.RidePlace> rides)
        {
            rides.Clear();
            foreach (var shaft in shafts)
            {
                var number = EntityNumber(shaft.Id, 's');
                var shaftType = ElevatorPlan.TypeOf(shaft.Type);
                var cars = shaft.Cars;
                for (var carIndex = 0; carIndex < cars.Count; carIndex++)
                {
                    var car = cars[carIndex];
                    var carKey = new CarView { ShaftNumber = number < 0 ? 0 : (int)number, Index = carIndex }.Key;
                    for (var index = 0; index < car.Riders.Count; index++)
                    {
                        var id = EntityNumber(car.Riders[index], 'p');
                        if (id < 0) continue;
                        // A later car wins, as Map.set does in ridePlaces.
                        rides[id] = new PeopleViewBuffers.RidePlace
                        {
                            ShaftX = (int)shaft.X,
                            CarLevel = (int)car.Level,
                            RiderSlot = index,
                            CarKey = carKey,
                            ShaftType = shaftType,
                        };
                    }
                }
            }
        }

        /// <summary>
        /// Fills the units whose home has at least one person asleep in bed, even when another
        /// person there is awake, and returns who is asleep by slot.
        /// </summary>
        static bool[] FillSleepingUnits(PersonPool pool, PeopleViewBuffers buffers)
        {
            var sleeping = buffers.SleepingUnits;
            sleeping.Clear();
            var asleep = buffers.AsleepBySlot(pool.Id.Count);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                asleep[slot] = OutsideTower.IsAsleep(pool, slot);
                var home = pool.HomeUnit[slot];
                if (asleep[slot] && home != EnginePeople.NoHomeUnit) sleeping.Add(home);
            }
            return asleep;
        }

        static bool IsInSleepingUnit(GridState grid, int level, int column, HashSet<double> sleeping, PeopleViewBuffers buffers) =>
            buffers.OccupantAt(grid, level, column) is UnitOccupant unit && sleeping.Contains(EntityNumber(unit.Id, 'u'));

        /// <summary>The number of an entity id such as p12 or u7 with the given prefix, or -1 when it is not one. Makes no string.</summary>
        internal static double EntityNumber(string? id, char prefix)
        {
            if (id == null || id.Length < 2 || id[0] != prefix || id[1] < '1' || id[1] > '9') return -1;
            double number = 0;
            for (var index = 1; index < id.Length; index++)
            {
                var digit = id[index] - '0';
                if (digit < 0 || digit > 9) return -1;
                number = number * 10 + digit;
            }
            return number;
        }
    }
}
