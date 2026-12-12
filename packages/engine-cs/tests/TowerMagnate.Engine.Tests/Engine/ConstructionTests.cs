using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of construction.test.ts. The step changes the state in place, so each helper steps a copy and
    /// the state passed in stays as it was, as in TS. The row of "refuses a bad priority payload" that sends
    /// the string 'yes' as the priority cannot be written: the typed command has a boolean.
    /// </summary>
    public class ConstructionTests
    {
        private static TowerState Tower(double floors = 3)
        {
            var plan = TowerBuilder.PlainTowerPlan(floors, 0, 80);
            plan.Shafts = new List<PlannedShaft> { new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = floors, Cars = 2 } };
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            return state;
        }

        private static double At(double day, double hour) => day * Clock.StepsPerDay + hour * Calendar.StepsPerHour;

        private static TowerState BuildOffice(TowerState state, double x, double level = 2)
        {
            var command = new QueuedCommand { Id = "c1", Command = new BuildUnitCommand { UnitType = "office", X = x, Level = level } };
            var next = Step.Run(state.Clone(), new[] { command }, 0);
            Assert.True(next.Results[0].Ok);
            return next.State;
        }

        private static TowerState Advance(TowerState state, double steps) =>
            Step.Run(state.Clone(), Array.Empty<QueuedCommand>(), (int)steps).State;

        private static List<PersonView> Builders(TowerState state) =>
            People.ListPeople(state.People).Where(person => person.Kind == "builder").ToList();

        /// <summary>Day 0 is a Monday.</summary>
        private static TowerState StartOfDay(TowerState state, double day, double hour)
        {
            var copy = state.Clone();
            copy.Step = At(day, hour);
            return copy;
        }

        private static ConstructionSite FirstSite(TowerState state) => state.Sites.Values.First();

        private static QueuedCommand Priority(string id, string unitId, bool priority) =>
            new QueuedCommand { Id = id, Command = new SetSitePriorityCommand { UnitId = unitId, Priority = priority } };

        [Fact(DisplayName = "puts a site on the grid and takes the money, but builds no unit yet")]
        public void PutsSiteOnGrid()
        {
            var before = StartOfDay(Tower(), 0, 7);
            var after = BuildOffice(before, 0);
            Assert.Equal(1, after.Sites.Count);
            Assert.Equal(0, after.Units.Count);
            Assert.True(after.Money < before.Money);
            Assert.Equal(0, FirstSite(after).Points);
        }

        [Fact(DisplayName = "sets the price once, at placement, to the appraisal of that moment")]
        public void SetsPriceOnce()
        {
            var before = StartOfDay(Tower(), 0, 7);
            var appraisal = Appraisal.ComputeAppraisal(before, "office");
            var after = BuildOffice(before, 0);
            Assert.Equal(appraisal, FirstSite(after).Price);
            var changed = after.Clone();
            changed.Stars = 1;
            var later = Advance(changed, 10);
            Assert.Equal(appraisal, FirstSite(later).Price);
        }

        [Fact(DisplayName = "keeps the site cells taken")]
        public void KeepsCellsTaken()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var command = new QueuedCommand { Id = "c2", Command = new BuildUnitCommand { UnitType = "office", X = 4, Level = 2 } };
            Assert.False(Step.Run(state.Clone(), new[] { command }, 0).Results[0].Ok);
        }

        [Fact(DisplayName = "leaves dirt where the crew walks")]
        public void LeavesDirt()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var later = Advance(state, Calendar.StepsPerHour + 10 * 6);
            var lobby = later.Heat != null && later.Heat.Dirt.TryGetValue("1", out var dirt) ? dirt : new List<double>();
            Assert.True(lobby.Sum() > 0);
        }

        [Fact(DisplayName = "sends a crew of five through the entrance when the work day starts")]
        public void SendsCrewAtWorkStart()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var early = Advance(state, Calendar.StepsPerHour - 6);
            Assert.Empty(Builders(early));
            var started = Advance(early, 12);
            Assert.Equal((int)PeopleSchedules.BuilderCrewSize, Builders(started).Count);
            Assert.True(Builders(started).All(person => person.Level == 1));
        }

        [Fact(DisplayName = "finishes the site, leaves a vacant unit and sends the crew home")]
        public void FinishesSite()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var id = state.Sites.Keys.First();
            state = Advance(state, 10 * Calendar.StepsPerHour);
            Assert.False(state.Sites.ContainsKey(id));
            var unit = state.Units[id];
            Assert.Equal(("office", 0d, 2d), (unit.Type, unit.X, unit.Level));
            Assert.Empty(Builders(state));
        }

        [Fact(DisplayName = "adds points only while builders stand at the site")]
        public void AddsPointsOnlyAtSite()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var id = state.Sites.Keys.First();
            state = Advance(state, Calendar.StepsPerHour + 30);
            var early = state.Sites.TryGetValue(id, out var earlySite) ? earlySite.Points : -1;
            Assert.Equal(0, early);
            state = Advance(state, Calendar.StepsPerHour / 2);
            var later = state.Sites.TryGetValue(id, out var laterSite) ? laterSite : null;
            Assert.True(later == null || later.Points > 0);
            if (later != null)
            {
                Assert.True(Construction.SiteProgress(later) < 1);
                Assert.True(later.Points < Construction.ConstructionPointsFor(later.Type));
            }
        }

        [Fact(DisplayName = "does not send a crew for a site placed in the last hour of work")]
        public void NoCrewInLastHour()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 16.25), 0);
            var evening = Advance(state, 3 * Calendar.StepsPerHour);
            Assert.Empty(Builders(evening));
            Assert.Equal(0, FirstSite(evening).Points);
            var nextMorning = Advance(evening, 15 * Calendar.StepsPerHour);
            Assert.True(Builders(nextMorning).Count + nextMorning.Units.Count > 0);
        }

        [Fact(DisplayName = "makes the crew leave when the work day ends and come back the next work day")]
        public void CrewLeavesAndComesBack()
        {
            var state = BuildOffice(StartOfDay(Tower(5), 0, 7), 0);
            // Enough sites on four floors that the crew cannot finish them all in one day.
            foreach (var level in new double[] { 2, 3, 4, 5 })
            {
                foreach (var x in new double[] { 10, 20, 30, 50, 60, 70 }) state = BuildOffice(state, x, level);
            }
            state = Advance(state, 9.5 * Calendar.StepsPerHour);
            Assert.True(Builders(state).Count > 0);
            // The crew also has to walk out to the map edge before it is gone.
            state = Advance(state, 2.5 * Calendar.StepsPerHour);
            Assert.Empty(Builders(state));
            Assert.True(state.Sites.Count > 0);
            state = Advance(state, 15 * Calendar.StepsPerHour);
            Assert.True(Builders(state).Count > 0);
        }

        [Fact(DisplayName = "works on Saturday")]
        public void WorksOnSaturday()
        {
            var saturday = BuildOffice(StartOfDay(Tower(), 5, 6), 0);
            var midday = Advance(saturday, 4 * Calendar.StepsPerHour);
            Assert.True(Builders(midday).Count > 0);
        }

        [Fact(DisplayName = "does not work on Sunday")]
        public void DoesNotWorkOnSunday()
        {
            var sunday = BuildOffice(StartOfDay(Tower(), 6, 6), 0);
            var evening = Advance(sunday, 12 * Calendar.StepsPerHour);
            Assert.Empty(Builders(evening));
            Assert.Equal(0, FirstSite(evening).Points);
        }

        [Fact(DisplayName = "works the sites in the order they were placed")]
        public void WorksSitesInOrder()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            state = BuildOffice(Advance(state, 12), 10);
            var keys = state.Sites.Keys.ToList();
            var first = keys[0];
            var second = keys[1];
            state = Advance(state, 3.5 * Calendar.StepsPerHour);
            if (state.Sites.TryGetValue(second, out var secondSite))
            {
                var firstExists = state.Sites.TryGetValue(first, out var firstSite);
                Assert.True(!firstExists || firstSite!.Points >= secondSite.Points);
            }
        }

        [Fact(DisplayName = "builds a priority site before an older one")]
        public void BuildsPrioritySiteFirst()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            state = BuildOffice(Advance(state, 12), 10);
            var keys = state.Sites.Keys.ToList();
            var first = keys[0];
            var second = keys[1];
            var marked = Step.Run(state.Clone(), new[] { Priority("p1", second, true) }, 0);
            Assert.True(marked.Results[0].Ok);
            state = Advance(marked.State, 1.5 * Calendar.StepsPerHour);
            var firstPoints = state.Sites.TryGetValue(first, out var firstSite) ? firstSite.Points : double.PositiveInfinity;
            var secondPoints = state.Sites.TryGetValue(second, out var secondSite) ? secondSite.Points : double.PositiveInfinity;
            Assert.True(secondPoints > 0);
            Assert.True(secondPoints > (double.IsPositiveInfinity(firstPoints) ? 0 : firstPoints));
        }

        [Fact(DisplayName = "drops the priority flag when the site is finished")]
        public void DropsPriorityWhenFinished()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            var id = state.Sites.Keys.First();
            state = Step.Run(state.Clone(), new[] { Priority("p1", id, true) }, 0).State;
            Assert.Equal(true, state.Sites[id].Priority);
            state = Advance(state, Construction.ConstructionPointsFor("office") * 6 + Calendar.StepsPerHour);
            Assert.False(state.Sites.ContainsKey(id));
            Assert.True(state.Units.ContainsKey(id));
            Assert.DoesNotContain("priority", TestJson.Canonical(state.Units[id]));
        }

        [Fact(DisplayName = "refuses a bad priority payload and an id that is not a site")]
        public void RefusesBadPriority()
        {
            var state = BuildOffice(StartOfDay(Tower(), 0, 7), 0);
            CommandResult Run(Command command) =>
                Step.Run(state.Clone(), new[] { new QueuedCommand { Id = "p1", Command = command } }, 0).Results[0];
            var unknown = Run(new SetSitePriorityCommand { UnitId = "u999", Priority = true });
            Assert.False(unknown.Ok);
            Assert.Equal("UNKNOWN_ENTITY", unknown.Error);
            var missingId = Run(new SetSitePriorityCommand { UnitId = null!, Priority = true });
            Assert.False(missingId.Ok);
            Assert.Equal("INVALID_COMMAND", missingId.Error);
        }
    }

    /// <summary>Port of the site demolition block of construction.test.ts.</summary>
    public class DemolishingSiteTests
    {
        [Fact(DisplayName = "pays a site with no work yet back and frees the cells")]
        public void PaysBackSiteWithNoWork()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 80);
            plan.Shafts = new List<PlannedShaft> { new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 3, Cars = 2 } };
            var start = TowerBuilder.BuildTower(plan).State;
            start.Money = 99_999_999;
            start.Stars = 6;
            start.Step = 7 * Calendar.StepsPerHour;
            var build = new QueuedCommand { Id = "c1", Command = new BuildUnitCommand { UnitType = "office", X = 0, Level = 2 } };
            var state = Step.Run(start, new[] { build }, 0).State;
            var id = state.Sites.Keys.First();
            var moneyBefore = state.Money;
            var command = new QueuedCommand { Id = "c3", Command = new DemolishCommand { Target = new DemolishUnit { Id = id } } };
            var run = Step.Run(state.Clone(), new[] { command }, 0);
            Assert.True(run.Results[0].Ok);
            Assert.False(run.State.Sites.ContainsKey(id));
            Assert.True(run.State.Money > moneyBefore);
        }
    }
}
