using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of police.test.ts.</summary>
    public class PoliceTests
    {
        private const double Spots = Balance.SecuritySpots;
        private const double Shifts = Balance.SecurityShifts;

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        /// <summary>
        /// Levels 1 to 4, 200 columns. Stairs lead from the lobby to level 3; level 4 has an office that
        /// only the elevator reaches. The security office is on level 2.
        /// </summary>
        private static (TowerState State, string Office) PoliceTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 199);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 3, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", Level = 3, X = 70 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 3, X = 150 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 4, X = 100 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 20, Level = 2 });
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 120, Bottom = 1, Top = 4 });
            var built = TowerBuilder.BuildTower(plan);
            var office = built.UnitIds[0];
            People.AddPeopleForUnit(built.State, office);
            return (built.State, office);
        }

        private static List<int> PoliceSlots(TowerState state)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                if (PolicePhase.IsPolice(state.People, slot)) slots.Add(slot);
            }
            return slots;
        }

        private static int OnDutyCount(TowerState state) =>
            PoliceSlots(state).Count(slot => PolicePhase.IsPhaseOnDuty(PolicePhase.PolicePhaseAt(state.People, slot)));

        private static TowerState StepOnce(TowerState state) => Step.Run(state, new QueuedCommand[0], 1).State;

        private static TowerState AdvanceTo(TowerState state, double target) =>
            Step.Run(state, new QueuedCommand[0], (int)(target - state.Step)).State;

        private static bool AtAnEdge(double column) => column <= 2 || column >= Levels.LastColumn - 2;

        [Fact(DisplayName = "holds 3 shifts of 7 officers in the office, off duty at the start")]
        public void Roster()
        {
            var (state, office) = PoliceTower();
            var roster = Police.PoliceRosterOf(state.People, Units.UnitNumber(office));
            Assert.Equal((int)(Shifts * Spots), roster.Count);
            Assert.Equal(21, PoliceSlots(state).Count);
            Assert.Equal(0, OnDutyCount(state));
            foreach (var slot in PoliceSlots(state)) Assert.Null(Outfit.OutfitOf(state.People, slot));
        }

        [Fact(DisplayName = "tells the shift from the time of day: 00:00, 08:00 and 16:00")]
        public void ShiftOfTheDay()
        {
            Assert.Equal(
                new double[] { 0, 0, 1, 1, 2, 2 },
                new double[] { 0, 7, 8, 15, 16, 23 }.Select(hour => Police.CurrentShiftOf(At(0, hour))).ToArray());
            Assert.Equal(0, Police.CurrentShiftOf(At(1, 0)));
        }

        [Fact(DisplayName = "walk in from a map edge in civilian clothes and change in the office before working")]
        public void Arrival()
        {
            var (state, office) = PoliceTower();
            var unit = state.Units[office];
            var current = state;
            var changing = new Dictionary<double, int>();
            var arrivingSeen = new HashSet<double>();
            for (var count = 0; count < 2000; count++)
            {
                current = StepOnce(current);
                foreach (var slot in PoliceSlots(current))
                {
                    var pool = current.People;
                    var id = pool.Id[slot];
                    var phase = PolicePhase.PolicePhaseAt(pool, slot);
                    if (phase == "arriving")
                    {
                        arrivingSeen.Add(id);
                        Assert.Null(Outfit.OutfitOf(pool, slot));
                        if (count < 3)
                        {
                            // Nobody appears inside the tower: the first step is on the ground, at an edge.
                            Assert.Equal(1, pool.Level[slot]);
                            Assert.True(AtAnEdge(pool.Column[slot]));
                        }
                    }
                    if (phase == "changingIn")
                    {
                        changing[id] = (changing.TryGetValue(id, out var steps) ? steps : 0) + 1;
                        Assert.Null(Outfit.OutfitOf(pool, slot));
                        Assert.Equal(unit.Level, pool.Level[slot]);
                    }
                    if (phase == "working") Assert.Equal("uniform", Outfit.OutfitOf(pool, slot));
                }
            }
            // The first shift is the only one in its window at 00:00.
            Assert.Equal((int)Spots, arrivingSeen.Count);
            Assert.Equal((int)Spots, changing.Count);
            Assert.All(changing.Values, steps => Assert.Equal(2, steps));
            Assert.Equal((int)Spots, OnDutyCount(current));
        }

        [Fact(DisplayName = "change back in the office, walk out through the lobby and stand off duty at a map edge")]
        public void GoingHome()
        {
            var (state, office) = PoliceTower();
            var roster = Police.PoliceRosterOf(state.People, Units.UnitNumber(office));
            var firstShift = roster.Take((int)Spots).ToList();
            var current = AdvanceTo(state, At(0, 3));
            var sequence = new Dictionary<double, List<string>>();
            var steps = new Dictionary<double, Dictionary<string, int>>();
            foreach (var slot in firstShift) sequence[current.People.Id[slot]] = new List<string>();
            while (current.Step < At(0, 12))
            {
                current = StepOnce(current);
                var pool = current.People;
                foreach (var slot in firstShift)
                {
                    var id = pool.Id[slot];
                    var phase = PolicePhase.PolicePhaseAt(pool, slot);
                    var list = sequence[id];
                    if (list.Count == 0 || list[list.Count - 1] != phase) list.Add(phase);
                    if (phase == "changingOut")
                    {
                        Assert.Equal("uniform", Outfit.OutfitOf(pool, slot));
                        Assert.Equal(2, pool.Level[slot]);
                    }
                    if (phase == "leaving") Assert.Null(Outfit.OutfitOf(pool, slot));
                    if (!steps.TryGetValue(id, out var counts))
                    {
                        counts = new Dictionary<string, int>();
                        steps[id] = counts;
                    }
                    counts[phase] = (counts.TryGetValue(phase, out var seen) ? seen : 0) + 1;
                    if (phase == "off" && list.Count > 1)
                    {
                        Assert.Equal(1, pool.Level[slot]);
                        Assert.True(AtAnEdge(pool.Column[slot]));
                    }
                }
            }
            foreach (var id in sequence.Keys)
            {
                var list = sequence[id];
                Assert.Equal(new[] { "changingOut", "leaving", "off" }, list.Skip(list.Count - 3).ToArray());
                Assert.Equal(2, steps[id]["changingOut"]);
                // Walking out takes real time: the officer does not vanish in a step.
                Assert.True(steps[id]["leaving"] > 20);
            }
        }

        private sealed class DayLog
        {
            public List<int> Counts { get; } = new List<int>();
            public HashSet<double> OnDuty { get; } = new HashSet<double>();
            public List<string> Violations { get; } = new List<string>();
            public HashSet<double> Levels { get; } = new HashSet<double>();
            public List<string> Stops { get; } = new List<string>();
            public double MaxColumnsPerStep { get; set; }
            public int WalkedSteps { get; set; }
            public double WalkedColumns { get; set; }
            public Dictionary<string, int> PatrolAt12 { get; } = new Dictionary<string, int>();
        }

        /// <summary>One full day of per-step observations, from 03:00 on day 0 to 03:00 on day 1.</summary>
        private static DayLog ObserveDay()
        {
            var (state, office) = PoliceTower();
            var roster = Police.PoliceRosterOf(state.People, Units.UnitNumber(office)).ToList();
            var current = AdvanceTo(state, At(0, 3));
            var log = new DayLog();
            var phases = new Dictionary<double, string>();
            var lastColumn = new Dictionary<double, double>();
            while (current.Step < At(1, 3))
            {
                current = StepOnce(current);
                var pool = current.People;
                log.Counts.Add(OnDutyCount(current));
                foreach (var slot in roster)
                {
                    var id = pool.Id[slot];
                    var phase = PolicePhase.PolicePhaseAt(pool, slot);
                    var before = phases.TryGetValue(id, out var was) ? was : "off";
                    if (PolicePhase.IsPhaseOnDuty(phase)) log.OnDuty.Add(id);
                    if (phase == "patrolling" || phase == "lingering" || phase == "returning") log.Levels.Add(pool.Level[slot]);
                    var trek = Trek.TrekPhaseAt(pool, slot);
                    if (phase == "patrolling" && trek == "walkingToDestination")
                    {
                        var column = pool.Column[slot];
                        if (lastColumn.TryGetValue(id, out var previous))
                        {
                            log.WalkedSteps += 1;
                            log.WalkedColumns += Math.Abs(column - previous);
                            log.MaxColumnsPerStep = Math.Max(log.MaxColumnsPerStep, Math.Abs(column - previous));
                        }
                        lastColumn[id] = column;
                    }
                    else
                    {
                        lastColumn.Remove(id);
                    }
                    if (phase == "patrolling" && before != "patrolling" && Trek.IsOnTrek(pool, slot))
                    {
                        // A patrol walks to open floor beside a unit, never into the unit.
                        var stopsInUnit = current.Units.Values.Any(unit =>
                            unit.Type != "security" &&
                            unit.Level == pool.TrekLevel[slot] &&
                            pool.TrekColumn[slot] >= unit.X &&
                            pool.TrekColumn[slot] < unit.X + Balance.UnitCatalog[unit.Type].Width);
                        if (stopsInUnit) log.Violations.Add($"step {current.Step}: patrol sent into a unit");
                    }
                    if (phase == "lingering" && before != "lingering")
                    {
                        var place = current.Units.Values.FirstOrDefault(unit =>
                            unit.Level == pool.Level[slot] && pool.Column[slot] >= unit.X && pool.Column[slot] < unit.X + 40);
                        if (place != null) log.Stops.Add(place.Type);
                    }
                    if (phase == "changingOut" && before != "changingOut")
                    {
                        // Whoever goes home leaves only after the replacement is in the office and changed.
                        var index = roster.IndexOf(slot);
                        var reliefIndex = (int)(((Math.Floor(index / Spots) + 1) % Shifts) * Spots + (index % Spots));
                        var relief = roster[reliefIndex];
                        if (!PolicePhase.IsPhaseOnDuty(PolicePhase.PolicePhaseAt(pool, relief)))
                        {
                            log.Violations.Add($"step {current.Step}: {id} left before its relief");
                        }
                    }
                    phases[id] = phase;
                }
                if (current.Step == At(0, 12))
                {
                    foreach (var slot in roster)
                    {
                        var phase = PolicePhase.PolicePhaseAt(pool, slot);
                        if (phase == "off" || phase == "arriving" || phase == "changingIn") continue;
                        log.PatrolAt12[phase] = (log.PatrolAt12.TryGetValue(phase, out var count) ? count : 0) + 1;
                    }
                }
            }
            return log;
        }

        private static readonly Lazy<DayLog> Day = new Lazy<DayLog>(ObserveDay);

        [Fact(DisplayName = "keeps at least 7 officers on duty at every step across the 08:00, 16:00 and 24:00 changes")]
        public void SevenOnDuty()
        {
            Assert.True(Day.Value.Counts.Min() >= Spots);
            // The relief is in the office before the outgoing officer goes home, so the two overlap.
            Assert.True(Day.Value.Counts.Max() > Spots);
            Assert.True(Day.Value.Counts.Max() <= 2 * Spots);
        }

        [Fact(DisplayName = "puts all 21 officers on duty during the day, each shift once")]
        public void AllOnDuty() => Assert.Equal((int)(Shifts * Spots), Day.Value.OnDuty.Count);

        [Fact(DisplayName = "lets an officer go home only after the relief of the same spot is in the office and changed")]
        public void NoViolations() => Assert.Empty(Day.Value.Violations);

        [Fact(DisplayName = "keeps 3 officers inside the office and 4 on patrol in the middle of a shift")]
        public void InsideAndOnPatrol()
        {
            var at12 = Day.Value.PatrolAt12;
            var inside = at12.TryGetValue("working", out var working) ? working : 0;
            var outside = (at12.TryGetValue("patrolling", out var patrolling) ? patrolling : 0)
                + (at12.TryGetValue("lingering", out var lingering) ? lingering : 0);
            // The shift on now, plus the next shift's officers already waiting in the office.
            Assert.Equal((int)(Spots - Balance.SecurityOfficeSpots), outside);
            Assert.True(inside >= Balance.SecurityOfficeSpots);
        }

        [Fact(DisplayName = "rides the elevator to patrol levels the stairs do not reach")]
        public void RidesTheElevator() => Assert.Equal(new double[] { 2, 3, 4 }, Day.Value.Levels.OrderBy(level => level).ToArray());

        [Fact(DisplayName = "visits shops and food more often than offices")]
        public void VisitsShops()
        {
            var commercial = Day.Value.Stops.Count(type => type == "fast-food" || type == "retail-shop");
            var others = Day.Value.Stops.Count(type => type == "office");
            Assert.True(Day.Value.Stops.Count > 20);
            Assert.True(commercial > others);
        }

        [Fact(DisplayName = "walks at half speed: never more than one column per step and about one per 2 steps")]
        public void HalfSpeed()
        {
            Assert.True(Day.Value.WalkedSteps > 200);
            Assert.Equal(1, Day.Value.MaxColumnsPerStep);
            Vitest.ToBeCloseTo(0.5, Day.Value.WalkedColumns / Day.Value.WalkedSteps, 1);
        }

        private static (TowerState State, int PoliceSlot, int WorkerSlot) Walkers()
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(2, 0, 199)).State;
            var policeId = People.AddPerson(state, new NewPerson { Kind = "police", HomeUnit = 0, Level = 1, Column = 50 });
            var workerId = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 50 });
            var context = new StepContext(state);
            var pool = state.People;
            var policeSlot = People.SlotOfPerson(pool, policeId);
            var workerSlot = People.SlotOfPerson(pool, workerId);
            foreach (var slot in new[] { policeSlot, workerSlot })
            {
                Assert.True(Trek.StartTrek(context, slot, new TrekPlace(1, 150)));
            }
            return (state, policeSlot, workerSlot);
        }

        private static Engine TrekEngine() =>
            Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), new[] { Trek.CreateTrekSystem() }));

        [Fact(DisplayName = "never take a lane, so a worker walking the same way is not held up and passes through")]
        public void NeverTakeALane()
        {
            var (state, policeSlot, workerSlot) = Walkers();
            var run = TrekEngine().Step(state, new QueuedCommand[0], 20);
            Assert.Equal(70, run.State.People.Column[workerSlot]);
            Assert.Equal(60, run.State.People.Column[policeSlot]);
        }

        [Fact(DisplayName = "walk one column every 2 steps, on the same steps of the clock")]
        public void OneColumnEveryTwoSteps()
        {
            var (state, policeSlot, _) = Walkers();
            var engine = TrekEngine();
            var current = state;
            var moved = new List<double>();
            for (var count = 0; count < 10; count++)
            {
                var before = current.People.Column[policeSlot];
                current = engine.Step(current, new QueuedCommand[0], 1).State;
                moved.Add(current.People.Column[policeSlot] - before);
            }
            Assert.Equal(5, moved.Count(delta => delta == 1));
            Assert.True(moved.Select((delta, index) => delta == (index % 2 == 0 ? moved[0] : moved[1])).All(same => same));
        }

        [Fact(DisplayName = "on patrol may take an elevator to a level the stairs do not reach")]
        public void PatrolTakesElevator()
        {
            var (state, office) = PoliceTower();
            Police.SeatShiftOnDuty(state);
            var pool = state.People;
            var slot = Police.PoliceRosterOf(pool, Units.UnitNumber(office))[0];
            var context = new StepContext(state);
            pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("patrolling", false));
            Assert.True(Trek.StartTrek(context, slot, new TrekPlace(4, 104)));
        }

        [Fact(DisplayName = "walking back to the office may use an elevator, so an officer far from it is not stuck")]
        public void ReturnTakesElevator()
        {
            var (state, office) = PoliceTower();
            Police.SeatShiftOnDuty(state);
            var pool = state.People;
            var slot = Police.PoliceRosterOf(pool, Units.UnitNumber(office))[0];
            var context = new StepContext(state);
            pool.Level[slot] = 4;
            pool.Column[slot] = 104;
            pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("returning", false));
            Assert.True(Trek.StartTrek(context, slot, new TrekPlace(2, 101)));
        }

        [Fact(DisplayName = "never patrols condos: with only condos to visit the patrol spots stay in the office")]
        public void NeverPatrolsCondos()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 199);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 3, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 2, X = 150 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 20, Level = 2 });
            var built = TowerBuilder.BuildTower(plan);
            People.AddPeopleForUnit(built.State, built.UnitIds[0]);
            var current = AdvanceTo(built.State, At(0, 10));
            for (var minute = 0; minute < 120; minute += 5)
            {
                current = AdvanceTo(current, current.Step + 5 * Calendar.StepsPerMinute);
                foreach (var slot in PoliceSlots(current))
                {
                    var phase = PolicePhase.PolicePhaseAt(current.People, slot);
                    Assert.False(phase == "patrolling" || phase == "lingering");
                }
            }
        }
    }
}
