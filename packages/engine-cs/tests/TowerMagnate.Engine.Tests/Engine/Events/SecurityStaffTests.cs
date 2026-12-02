using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using BombSearchModule = TowerMagnate.Engine.BombSearch;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/security-staff.test.ts.</summary>
    public class SecurityStaffTests
    {
        private const double OfficeLevel = 2;
        private const double Top = 12;

        /// <summary>64 columns on levels 1 to 12, an office on every level above the security office.</summary>
        private static (TowerState State, string OfficeId) TowerWithSecurity(bool elevator = true, double securityLevel = OfficeLevel)
        {
            var plan = TowerBuilder.PlainTowerPlan(Top, 0, 63);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = securityLevel, X = 0 });
            for (var level = 3; level <= Top; level++)
            {
                if (level != securityLevel) plan.Units.Add(new PlannedUnit { Type = "office", Level = level, X = 20 });
            }
            if (elevator) plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = Top });
            var built = TowerBuilder.BuildTower(plan);
            var officeId = built.UnitIds[0];
            People.AddPeopleForUnit(built.State, officeId);
            SeatSixOnDuty(built.State);
            return (built.State, officeId);
        }

        /// <summary>Puts six officers of the first shift on duty in the office, so the tests keep their numbers.</summary>
        private static void SeatSixOnDuty(TowerState state) => Police.SeatShiftOnDuty(state, 6);

        private static List<int> OnDutySlots(TowerState state)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                if (PolicePhase.PolicePhaseAt(state.People, slot) != "off") slots.Add(slot);
            }
            return slots;
        }

        private static StepContext ContextOf(TowerState state) => new StepContext(state);

        private static BombThreat BombOf(TowerState state) =>
            Decisions.OpenBombThreat(ContextOf(state), 200_000, new BombCell { X = 0, Level = 2 })!;

        private static TowerState Run(TowerState state, double steps) => Step.Run(state, new QueuedCommand[0], (int)steps).State;

        private static List<double> PersonIds(TowerState state) =>
            People.ListPeople(state.People).Select(person => Units.UnitNumber(person.Id)).ToList();

        [Fact(DisplayName = "lists levels with a unit other than a lobby plus the bomb level")]
        public void ListsLevels()
        {
            var (state, _) = TowerWithSecurity();
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 1);
            Assert.Equal(
                new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" },
                bomb.Search!.Levels.Keys.ToArray());
        }

        [Fact(DisplayName = "sends each guard, in id order, to the nearest free level with the higher level on a tie")]
        public void NearestFreeLevel()
        {
            var (state, _) = TowerWithSecurity();
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 1);
            var taken = bomb.Search!.Guards.Entries.Select(entry => (double.Parse(entry.Key), entry.Value.Level)).ToList();
            var ids = PersonIds(state);
            Assert.Equal(
                new List<(double, double)> { (ids[0], 2), (ids[1], 3), (ids[2], 1), (ids[3], 4), (ids[4], 5), (ids[5], 6) },
                taken);
        }

        [Fact(DisplayName = "takes 96 steps for 64 columns and 240 steps for 160 columns")]
        public void SearchStepsBySize()
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(3, 0, 63)).State;
            Grid.SetStructure(state.Grid, 3, 0, 159, "floor");
            Assert.Equal(96, BombSearchModule.SearchSteps(state.Grid, 2));
            Assert.Equal(240, BombSearchModule.SearchSteps(state.Grid, 3));
        }

        [Fact(DisplayName = "starts at once on its own level and ends 96 steps later")]
        public void StartsOnOwnLevel()
        {
            var (state, _) = TowerWithSecurity();
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 12);
            var first = bomb.Search!.Guards.Values.First();
            Assert.Equal(2, first.Level);
            Assert.Equal(state.Step + 96, first.EndStep);
        }

        [Fact(DisplayName = "starts a level search when the guard arrives and ends it by the level size")]
        public void SearchOnArrival()
        {
            var (state, _) = TowerWithSecurity();
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 12);
            Assert.Equal(5, bomb.Search!.Guards.Values.Count(guard => guard.EndStep == null));
            var later = Run(state, 1500);
            Assert.Empty(later.ActiveEvents);
        }

        [Fact(DisplayName = "finds the bomb, ends the threat and sends every guard back to the office")]
        public void FindsAndSendsBack()
        {
            var (state, officeId) = TowerWithSecurity();
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 4);
            var current = state;
            var news = new List<string>();
            for (var count = 0; count < 1500 && current.ActiveEvents.Count > 0; count++)
            {
                var result = Step.Run(current, new QueuedCommand[0], 1);
                current = result.State;
                news.AddRange(result.Events.OfType<NewsEvent>().Select(item => item.Key));
            }
            Assert.Empty(current.ActiveEvents);
            Assert.Contains("news.bombFound", news);
            var office = current.Units[officeId];
            foreach (var slot in OnDutySlots(current))
            {
                var pool = current.People;
                var heading = pool.TrekLevel[slot] == office.Level;
                Assert.True(pool.Level[slot] == office.Level || heading);
            }
        }

        [Fact(DisplayName = "releases levels a guard cannot reach, marks them for it and sends it home")]
        public void UnreachableLevels()
        {
            var (state, _) = TowerWithSecurity(elevator: false);
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 12);
            var search = bomb.Search!;
            var ids = PersonIds(state);
            var guard = Assert.Single(search.Guards.Entries);
            Assert.Equal(JsNumber.ToJsString(ids[0]), guard.Key);
            Assert.Equal(2, guard.Value.Level);
            Assert.Equal(96, guard.Value.EndStep);
            Assert.Equal(new List<double> { 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, search.Unreachable[JsNumber.ToJsString(ids[1])]);
            Assert.Equal("unsearched", search.Levels["3"]);
            Assert.Equal("taken", search.Levels["2"]);
        }

        [Fact(DisplayName = "gives guards a route through a service elevator")]
        public void ServiceElevatorRoute()
        {
            var plan = TowerBuilder.PlainTowerPlan(Top, 0, 63);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 0 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 5, X = 20 });
            plan.Shafts.Add(new PlannedShaft { Type = "service", X = 40, Bottom = 1, Top = Top });
            var state = TowerBuilder.BuildTower(plan).State;
            People.AddPeopleForUnit(state, "u1");
            SeatSixOnDuty(state);
            var bomb = BombOf(state);
            BombSearchModule.StartBombSearch(ContextOf(state), bomb, 5);
            var ids = PersonIds(state);
            var unreachable = bomb.Search!.Unreachable.TryGetValue(JsNumber.ToJsString(ids[1]), out var levels) ? levels : new List<double>();
            Assert.Empty(unreachable);
        }

        private static (TowerState State, Shared.Fire Fire) BurningTower(double guardsOnLevel)
        {
            var (state, _) = TowerWithSecurity();
            var fire = Decisions.OpenFire(ContextOf(state), guardsOnLevel)!;
            return (state, fire);
        }

        private static void Ignite(Shared.Fire fire, double level, double step, double column)
        {
            fire.Levels.Set(JsNumber.ToJsString(level), new BurningLevel
            {
                IgnitionStep = step,
                IgnitionColumn = column,
                Left = new FireFront { X = column, Progress = 0, Out = false },
                Right = new FireFront { X = column, Progress = 0, Out = false },
            });
        }

        private static void PlaceGuardsAt(TowerState state, double level, double column)
        {
            var pool = state.People;
            foreach (var slot in OnDutySlots(state))
            {
                pool.Level[slot] = level;
                pool.Column[slot] = column;
                // They are at the fire as if an event had sent them, so the shift routine leaves them alone.
                pool.Trip[slot] = PolicePhase.EncodePoliceRoutine(new PoliceRoutine("summoned", false));
            }
        }

        private static Shared.Fire FireIn(TowerState state) => (Shared.Fire)state.ActiveEvents[0];

        private static BurningLevel LevelOf(Shared.Fire fire, double level) => fire.Levels[JsNumber.ToJsString(level)];

        [Fact(DisplayName = "sends every guard to the burning level with the fewest guards, the higher level on a tie")]
        public void FewestGuards()
        {
            var (state, fire) = BurningTower(5);
            Ignite(fire, 4, state.Step, 30);
            Ignite(fire, 7, state.Step, 31);
            FireGuards.PickFireTargets(ContextOf(state), fire);
            Assert.Equal(new double[] { 7, 4, 7, 4, 7, 4 }, fire.Guards.Values.Select(guard => guard.Level).ToArray());
        }

        [Fact(DisplayName = "puts a front out 4 minutes after 3 guards arrive on it")]
        public void FrontOutAfterFourMinutes()
        {
            var (state, fire) = BurningTower(5);
            Ignite(fire, 5, 0, 30);
            PlaceGuardsAt(state, 5, 30);
            FireGuards.PickFireTargets(ContextOf(state), fire);
            var afterArrival = Run(state, 1);
            Assert.Equal(
                new[] { "left", "right", "left", "right", "left", "right" },
                FireIn(afterArrival).Guards.Values.Select(guard => guard.Side).ToArray());
            var beforeLastTick = Run(afterArrival, 17);
            var burning = LevelOf(FireIn(beforeLastTick), 5);
            Assert.Equal((9.0, false, 27.0), (burning.Left.Progress, burning.Left.Out, burning.Left.X));
            Assert.Equal((9.0, false, 33.0), (burning.Right.Progress, burning.Right.Out, burning.Right.X));
            var outAt = Run(beforeLastTick, 6);
            Assert.Empty(outAt.ActiveEvents);
            Assert.Equal("ruins", Grid.OccupantAt(outAt.Grid, 5, 27)?.Kind);
            Assert.Equal("ruins", Grid.OccupantAt(outAt.Grid, 5, 33)?.Kind);
            Assert.Null(Grid.OccupantAt(outAt.Grid, 5, 34));
        }

        [Fact(DisplayName = "sends guards to another burning level when theirs goes out")]
        public void MovesToAnotherLevel()
        {
            var (state, fire) = BurningTower(5);
            Ignite(fire, 5, 0, 30);
            Ignite(fire, 7, 0, 30);
            FireCells.BurnCell(state, 5, 30, FireCells.NoDamage());
            FireCells.BurnCell(state, 7, 30, FireCells.NoDamage());
            PlaceGuardsAt(state, 5, 29);
            foreach (var slot in OnDutySlots(state))
            {
                fire.Guards.Set(JsNumber.ToJsString(state.People.Id[slot]), new FireGuard { Level = 5, Side = null, ArrivedStep = null });
            }
            var result = Run(state, 24);
            Assert.Equal(new double[] { 7, 7, 7, 7, 7, 7 }, FireIn(result).Guards.Values.Select(guard => guard.Level).ToArray());
        }

        [Fact(DisplayName = "counts guards from the first tick after their arrival step")]
        public void CountsFromFirstTick()
        {
            var (state, fire) = BurningTower(5);
            Ignite(fire, 5, 0, 30);
            state.Step = 5;
            PlaceGuardsAt(state, 5, 30);
            FireGuards.PickFireTargets(ContextOf(state), fire);
            var atFirstTick = Run(state, 1);
            var front = LevelOf(FireIn(atFirstTick), 5).Left;
            Assert.Equal(0, front.Progress);
            Assert.Equal(29, front.X);
            var atSecondTick = Run(atFirstTick, 6);
            Assert.Equal(3, LevelOf(FireIn(atSecondTick), 5).Left.Progress);
        }

        [Fact(DisplayName = "sends the guards back to the office when the fire ends")]
        public void BackWhenFireEnds()
        {
            var (state, fire) = BurningTower(5);
            Ignite(fire, 5, 0, 30);
            PlaceGuardsAt(state, 5, 30);
            Decisions.EndDisaster(ContextOf(state), fire.Id);
            var home = Step.Run(state, new QueuedCommand[0], 1);
            var pool = home.State.People;
            // Every officer on duty is walking back to the office or already there.
            foreach (var slot in OnDutySlots(home.State))
            {
                Assert.True(pool.Level[slot] == 2 || pool.TrekLevel[slot] == 2);
            }
            Assert.Equal(6, OnDutySlots(home.State).Count);
        }
    }
}
