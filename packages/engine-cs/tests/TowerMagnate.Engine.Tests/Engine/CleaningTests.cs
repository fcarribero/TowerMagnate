using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of cleaning.test.ts.</summary>
    public class CleaningTests
    {
        private const string Room = "u1";

        /// <summary>A 3-level tower with a cleaning room on level 3 and a fast food on level 2, at 05:59.</summary>
        private static TowerState Tower(JsRecord<double>? upgrades = null)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 3, Cars = 2 });
            plan.Units.Add(new PlannedUnit { Type = "cleaning-room", Level = 3, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 2, X = 80 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            state.Step = 6 * Calendar.StepsPerHour - 6;
            if (upgrades != null) state.Units[Room].Upgrades = upgrades;
            return state;
        }

        private static JsRecord<double> Upgrades(params (string Id, double Level)[] levels)
        {
            var record = new JsRecord<double>();
            foreach (var (id, level) in levels) record.Set(id, level);
            return record;
        }

        /// <summary>Puts `amount` of dirt on the cells of level 2 given as column: amount.</summary>
        private static void Dirty(TowerState state, params (int Column, double Amount)[] cells)
        {
            var row = Enumerable.Repeat(0.0, (int)Levels.LastColumn + 1).ToList();
            foreach (var (column, amount) in cells) row[column] = amount;
            var dirt = new JsRecord<List<double>>();
            dirt.Set("2", row);
            state.Heat = new HeatMaps { Dirt = dirt };
        }

        private static double DirtAt(TowerState state, int column) =>
            state.Heat != null && state.Heat.Dirt.TryGetValue("2", out var row) && column < row.Count ? row[column] : 0;

        private static TowerState Advance(TowerState state, double steps) =>
            Step.Run(state, Array.Empty<QueuedCommand>(), (int)steps).State;

        private sealed class Seen
        {
            public string? Phase { get; set; }
            public double? Target { get; set; }
            public double? Shift { get; set; }
            public bool Uniform { get; set; }
        }

        private static List<Seen> Cleaners(TowerState state)
        {
            var pool = state.People;
            var seen = new List<Seen>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!Cleaning.IsCleaner(pool, slot)) continue;
                var task = Cleaning.DecodeCleanerTask(pool.Trip[slot]);
                seen.Add(new Seen
                {
                    Phase = task?.Phase,
                    Target = task?.Target,
                    Shift = task?.Shift,
                    Uniform = Outfit.OutfitOf(pool, slot) == "uniform",
                });
            }
            return seen;
        }

        [Fact(DisplayName = "brings its crew at 06:00 in everyday clothes, and they change in the room")]
        public void BringsCrew()
        {
            var state = Advance(Tower(), 12);
            var arrived = Cleaners(state);
            Assert.Equal(PeopleSchedules.CleanerCrewSize, arrived.Count);
            Assert.All(arrived, person => Assert.True(person.Phase == "arriving" && !person.Uniform));
            var changed = false;
            for (var minute = 0; minute < 60 && !changed; minute++)
            {
                state = Advance(state, 6);
                changed = Cleaners(state).Any(person => person.Phase == "changingIn");
            }
            Assert.True(changed);
            state = Advance(state, Calendar.StepsPerHour);
            Assert.All(Cleaners(state), person => Assert.True(person.Uniform));
        }

        [Fact(DisplayName = "leaves no dirt where the crew walks")]
        public void NoDirtFromCrew()
        {
            var state = Advance(Tower(), Calendar.StepsPerHour);
            Assert.NotEmpty(Cleaners(state));
            foreach (var row in state.Heat?.Dirt.Values.ToList() ?? new List<List<double>>())
            {
                Assert.All(row, dirt => Assert.Equal(0, dirt));
            }
        }

        [Fact(DisplayName = "cleans the dirtiest spot until it is clean")]
        public void CleansDirtiestSpot()
        {
            var state = Tower();
            Dirty(state, (30, 20));
            var later = Advance(state, 2 * Calendar.StepsPerHour);
            Assert.True(DirtAt(later, 30) < 0.5);
        }

        [Fact(DisplayName = "goes first to a dirty spot near the room over a dirtier one far from it")]
        public void NearSpotFirst()
        {
            var state = Tower();
            Dirty(state, (5, 3), (95, 2.5));
            double? first = null;
            for (var minute = 0; minute < 120 && first == null; minute++)
            {
                state = Advance(state, 6);
                first = Cleaners(state).FirstOrDefault(person => person.Phase == "toSpot" || person.Phase == "cleaning")?.Target;
            }
            Assert.Equal(Cleaning.SpotCode(2, 95), first);
        }

        [Fact(DisplayName = "scores a spot by its dirt and how far it is from the room")]
        public void SpotScore()
        {
            Assert.Equal(1, Cleaning.SpotScore(1, 0, 0));
            // Fully dirty 15 levels away loses to very dirty nearby.
            Assert.True(Cleaning.SpotScore(1, 15, 0) < Cleaning.SpotScore(0.8, 1, 0));
            Assert.True(Cleaning.SpotScore(1, 0, 100) < Cleaning.SpotScore(1, 0, 10));
            // Same distance: the dirtier spot still wins.
            Assert.True(Cleaning.SpotScore(2, 5, 20) > Cleaning.SpotScore(1, 5, 20));
        }

        [Fact(DisplayName = "reaches the cells beside the spot with materials")]
        public void MaterialsReach()
        {
            TowerState Run(JsRecord<double> upgrades)
            {
                var state = Tower(upgrades);
                Dirty(state, (30, 20), (31, 0.4), (33, 0.4));
                return Advance(state, 2 * Calendar.StepsPerHour);
            }
            var plain = Run(Upgrades());
            Assert.True(DirtAt(plain, 31) > 0.35);
            var reached = Run(Upgrades(("materials", 1)));
            Assert.True(DirtAt(reached, 31) < 0.05);
            Assert.True(DirtAt(reached, 33) > 0.35);
        }

        [Fact(DisplayName = "takes the bags of a garbage pile out to the street, more at a time with tools")]
        public void TakesBagsOut()
        {
            (TowerState State, double Most) Run(JsRecord<double> upgrades)
            {
                var state = Tower(upgrades);
                var venue = state.Units["u2"].Venue ?? throw new InvalidOperationException("the fast food has no venue day");
                venue.Garbage = 3;
                double most = 0;
                for (var minute = 0; minute < 120; minute++)
                {
                    state = Advance(state, 6);
                    foreach (var person in Cleaners(state))
                    {
                        if (person.Phase == "carrying") most = Math.Max(most, person.Target ?? 0);
                    }
                }
                return (state, most);
            }
            var plain = Run(Upgrades());
            Assert.Equal(0, plain.State.Units["u2"].Venue?.Garbage);
            Assert.Equal(1, plain.Most);
            Assert.Equal(3, Run(Upgrades(("tools", 2))).Most);
        }

        [Fact(DisplayName = "carries the bags to a recycling center when the tower has one")]
        public void CarriesToRecycling()
        {
            var plan = new TowerPlan { Lobby = (0, 120, null) };
            plan.Floors.Add(new PlannedFloors { From = 2, To = 3, X0 = 0, X1 = 120 });
            plan.Floors.Add(new PlannedFloors { From = -2, To = -1, X0 = 0, X1 = 120 });
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = -2, Top = 3, Cars = 2 });
            plan.Units.Add(new PlannedUnit { Type = "cleaning-room", Level = 3, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 2, X = 80 });
            plan.Units.Add(new PlannedUnit { Type = "recycling-center", Level = -2, X = 10 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            state.Step = 6 * Calendar.StepsPerHour - 6;
            var recycling = state.Units.Values.First(unit => unit.Type == "recycling-center");
            state.Units["u2"].Venue!.Garbage = 2;
            var levels = new HashSet<double>();
            for (var minute = 0; minute < 180; minute++)
            {
                state = Advance(state, 6);
                var pool = state.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    if (!Cleaning.IsCleaner(pool, slot)) continue;
                    if (Cleaning.DecodeCleanerTask(pool.Trip[slot])?.Phase == "carrying") levels.Add(pool.Level[slot]);
                }
            }
            Assert.Equal(0, state.Units["u2"].Venue?.Garbage);
            Assert.Contains(recycling.Level, levels);
        }

        [Fact(DisplayName = "adds cleaners with staff and takes dirt off faster with collection speed")]
        public void StaffAndSpeed()
        {
            var state = Advance(Tower(Upgrades(("staff", 2))), 12);
            Assert.Equal(PeopleSchedules.CleanerCrewSize + 4, Cleaners(state).Count);
            Assert.Equal(1, Cleaning.CleanerRate(null));
            Vitest.ToBeCloseTo(1.5, Cleaning.CleanerRate(Tower(Upgrades(("collectionSpeed", 2))).Units[Room]));
        }

        [Fact(DisplayName = "changes in the room before it leaves at the end of its 8-hour shift")]
        public void ChangesBeforeLeaving()
        {
            var state = Tower();
            var phases = new HashSet<string?>();
            for (var minute = 0; minute < 8 * 60 + 30; minute++)
            {
                state = Advance(state, 6);
                foreach (var person in Cleaners(state))
                {
                    if (person.Shift == 0) phases.Add(person.Phase);
                }
            }
            // A cleaner waiting at the room door changes there without walking back.
            Assert.Contains("changingOut", phases);
            state = Advance(state, 2 * Calendar.StepsPerHour);
            Assert.DoesNotContain(Cleaners(state), person => person.Shift == 0);
        }

        [Fact(DisplayName = "keeps a crew in the tower day and night, in shifts of 06:00, 14:00 and 22:00")]
        public void ShiftsDayAndNight()
        {
            var state = Tower();
            // 05:59 + 4 hours: the morning crew works.
            state = Advance(state, 4 * Calendar.StepsPerHour);
            Assert.Equal(new double?[] { 0, 0, 0 }, Cleaners(state).Select(person => person.Shift));
            // 16:00: the afternoon crew has taken over and the morning crew has left.
            state = Advance(state, 6 * Calendar.StepsPerHour);
            Assert.Equal(new double?[] { 1, 1, 1 }, Cleaners(state).Select(person => person.Shift));
            Assert.All(Cleaners(state), person => Assert.True(person.Uniform));
            // 03:00: the night crew.
            state = Advance(state, 11 * Calendar.StepsPerHour);
            Assert.Equal(new double?[] { 2, 2, 2 }, Cleaners(state).Select(person => person.Shift));
            Assert.All(Cleaners(state), person => Assert.True(person.Uniform));
        }

        [Fact(DisplayName = "reads a cleaner saved before shifts as one of the shift under way")]
        public void ReadsOldCleaner()
        {
            var task = Cleaning.DecodeCleanerTask(Cleaning.EncodeCleanerTask(new CleanerTask("cleaning", 812, 2)));
            Assert.Equal(("cleaning", 812.0, (double?)2), (task!.Phase, task.Target, task.Shift));
            // Old saves packed only the phase and the target.
            var old = Cleaning.DecodeCleanerTask(812 * 11 + 6 + 1);
            Assert.Equal(("cleaning", 812.0, (double?)null), (old!.Phase, old.Target, old.Shift));
        }

        [Fact(DisplayName = "lets the crew walk out when its room is demolished")]
        public void WalksOutWhenDemolished()
        {
            var state = Advance(Tower(), Calendar.StepsPerHour);
            Assert.NotEmpty(Cleaners(state));
            var command = new QueuedCommand { Id = "d1", Command = new DemolishCommand { Target = new DemolishUnit { Id = Room } } };
            var result = Step.Run(state, new[] { command }, 0);
            Assert.True(result.Results[0].Ok);
            state = result.State;
            Assert.NotEmpty(Cleaners(state));
            state = Advance(state, 2 * Calendar.StepsPerHour);
            Assert.Empty(Cleaners(state));
        }

        [Fact(DisplayName = "has no cleaners in a tower with no cleaning room")]
        public void NoCleaningRoom()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 3, Cars = 2 });
            var plain = TowerBuilder.BuildTower(plan).State;
            plain.Step = 6 * Calendar.StepsPerHour - 6;
            Assert.Empty(Cleaners(Advance(plain, Calendar.StepsPerHour)));
        }
    }
}
