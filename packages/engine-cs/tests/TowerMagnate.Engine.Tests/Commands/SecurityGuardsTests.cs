using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/security-guards.test.ts.</summary>
    public class SecurityGuardsTests
    {
        private static TowerState RichTower()
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(3, 0, 80)).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            return state;
        }

        private static TowerState BuildSecurity(TowerState tower, double x, string id)
        {
            var command = new QueuedCommand { Id = id, Command = new BuildUnitCommand { UnitType = "security", X = x, Level = 2 } };
            var run = Step.Run(tower.Clone(), new[] { command }, 0);
            Assert.True(run.Results[0].Ok);
            return CommandTestKit.FinishSites(run.State);
        }

        private static TowerState ThreeOffices()
        {
            var tower = RichTower();
            var xs = new double[] { 0, 20, 40 };
            for (var index = 0; index < xs.Length; index++) tower = BuildSecurity(tower, xs[index], "c" + index);
            return tower;
        }

        [Fact(DisplayName = "creates 21 police per security office (3 shifts of 7), 63 for 3 offices")]
        public void CreatesPolice()
        {
            var tower = ThreeOffices();
            TestJson.AssertEqual(new Dictionary<string, double> { ["police"] = 63 }, People.CountPeopleByKind(tower.People));
        }

        [Fact(DisplayName = "keeps police off duty in their office with no trip scheduled until a shift starts")]
        public void PoliceOffDuty()
        {
            foreach (var guard in People.ListPeople(ThreeOffices().People))
            {
                Assert.Equal(0, guard.Trip);
                Assert.Equal(People.NothingDue, guard.DueStep);
                Assert.Equal(0, guard.Stress);
            }
        }

        [Fact(DisplayName = "does not count guards in the population")]
        public void GuardsNotInPopulation()
        {
            Assert.Equal(0, Population.PopulationOf(ThreeOffices()).Total);
        }

        [Fact(DisplayName = "removes the guards of a demolished office and leaves the rest")]
        public void RemovesGuardsOfDemolishedOffice()
        {
            var tower = ThreeOffices();
            var demolished = tower.Units.Keys.First();
            var before = Population.PopulationOf(tower).Total;
            People.RemovePeopleOfUnit(tower, demolished);
            TestJson.AssertEqual(new Dictionary<string, double> { ["police"] = 42 }, People.CountPeopleByKind(tower.People));
            Assert.Equal(before, Population.PopulationOf(tower).Total);
        }

        [Fact(DisplayName = "gives guards increasing ids in creation order")]
        public void IncreasingIds()
        {
            var ids = People.ListPeople(ThreeOffices().People).Select(guard => double.Parse(guard.Id.Substring(1), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.Equal(ids.OrderBy(id => id).ToList(), ids);
            Assert.Equal(63, ids.Distinct().Count());
        }

        [Fact(DisplayName = "keeps guard ids after a snapshot copy")]
        public void KeepsIdsAfterSnapshot()
        {
            var tower = ThreeOffices();
            var restored = State.CloneState(Serialization.DeserializeState(Serialization.SerializeState(tower)));
            TestJson.AssertEqual(People.ListPeople(tower.People), People.ListPeople(restored.People));
            Assert.Equal(tower.People.NextId, restored.People.NextId);
        }
    }
}
