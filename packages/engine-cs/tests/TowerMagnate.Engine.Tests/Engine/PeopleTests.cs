using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    // Dropped from people.test.ts: "leaves the input state untouched" (processing order). The C# step
    // mutates the state passed in (spec, "Calls made during review"), so there is no input state to leave
    // untouched.
    public class TowerPeopleTests
    {
        [Fact(DisplayName = "leaves the input state untouched", Skip = "n/a: C# step mutates in place (spec: Calls made during review)")]
        public void LeavesInputStateUntouched() { }

        private static (TowerState State, string UnitId) TowerWithUnit(string type, double seed = 7)
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Seed = seed;
            plan.Units.Add(new PlannedUnit { Type = type, Level = 2, X = 10 });
            var built = TowerBuilder.BuildTower(plan);
            if (built.UnitIds.Count == 0) throw new InvalidOperationException("No unit was placed");
            return (built.State, built.UnitIds[0]);
        }

        private static double Visitor(TowerState state) =>
            People.AddPerson(state, new NewPerson { Kind = "customer", HomeUnit = 0, Level = 1, Column = 0 });

        private static readonly QueuedCommand[] None = Array.Empty<QueuedCommand>();

        [Theory(DisplayName = "a %s holds %s x%i from the catalog")]
        [InlineData("office", "officeWorker", 6)]
        [InlineData("condo", "resident", 3)]
        [InlineData("single-room", "hotelGuest", 1)]
        [InlineData("double-room", "hotelGuest", 2)]
        [InlineData("suite", "hotelGuest", 2)]
        [InlineData("housekeeping", "maid", 6)]
        [InlineData("security", "police", 21)]
        public void HoldsFromCatalog(string type, string kind, int count)
        {
            var held = People.UnitPeople(type);
            Assert.NotNull(held);
            Assert.Equal(kind, held!.Value.Kind);
            Assert.Equal(count, held.Value.Count);
            var (state, unitId) = TowerWithUnit(type);
            var created = People.AddPeopleForUnit(state, unitId);
            Assert.Equal(count, created.Count);
            var counts = People.CountPeopleByKind(state.People);
            Assert.Equal(1, counts.Count);
            Assert.Equal(count, counts[kind]);
        }

        [Fact(DisplayName = "gives no resident people to venues, transport or structure")]
        public void NoResidentPeople()
        {
            foreach (var type in new[] { "fast-food", "cinema", "cathedral", "lobby", "stairs" })
            {
                Assert.Null(People.UnitPeople(type));
            }
        }

        [Fact(DisplayName = "places each person on the unit level, inside its columns, with nothing to do")]
        public void PlacesEachPerson()
        {
            var (state, unitId) = TowerWithUnit("office");
            People.AddPeopleForUnit(state, unitId);
            foreach (var person in People.ListPeople(state.People))
            {
                Assert.Equal(unitId, person.HomeUnit);
                Assert.Equal(2, person.Level);
                Assert.True(person.Column >= 10);
                Assert.True(person.Column < 10 + Balance.UnitCatalog["office"].Width);
                Assert.Equal(0, person.Trip);
                Assert.Equal(People.NothingDue, person.DueStep);
                Assert.Equal(0, person.Stress);
                Assert.Equal("normal", person.StressBand);
                Assert.False(person.Followed);
            }
        }

        [Fact(DisplayName = "refuses a unit that holds nobody and a unit that does not exist")]
        public void RefusesUnitsHoldingNobody()
        {
            var (state, unitId) = TowerWithUnit("fast-food");
            Assert.Contains("hold no people", Assert.Throws<InvalidOperationException>(() => People.AddPeopleForUnit(state, unitId)).Message);
            Assert.Contains("does not exist", Assert.Throws<InvalidOperationException>(() => People.AddPeopleForUnit(state, "u999")).Message);
        }

        [Fact(DisplayName = "gives ids in creation order, starting at p1")]
        public void IdsInCreationOrder()
        {
            var (state, unitId) = TowerWithUnit("condo");
            Assert.Equal(new[] { "p1", "p2", "p3" }, People.AddPeopleForUnit(state, unitId));
            Assert.Equal(4, state.People.NextId);
        }

        [Fact(DisplayName = "is deterministic from the seed")]
        public void DeterministicFromSeed()
        {
            var first = TowerWithUnit("office", 99);
            var second = TowerWithUnit("office", 99);
            People.AddPeopleForUnit(first.State, first.UnitId);
            People.AddPeopleForUnit(second.State, second.UnitId);
            Assert.Equal(People.ListPeople(first.State.People), People.ListPeople(second.State.People));
            Assert.Equal(Hash.HashState(first.State), Hash.HashState(second.State));
        }

        [Fact(DisplayName = "draws different columns and names under another seed")]
        public void DifferentSeedDifferentNames()
        {
            var first = TowerWithUnit("office", 1);
            var second = TowerWithUnit("office", 2);
            People.AddPeopleForUnit(first.State, first.UnitId);
            People.AddPeopleForUnit(second.State, second.UnitId);
            List<double> Seeds(TowerState state) => People.ListPeople(state.People).Select(person => person.NameSeed).ToList();
            Assert.NotEqual(Seeds(first.State), Seeds(second.State));
        }

        [Fact(DisplayName = "holds 20,000 people in a dense pool sorted by id")]
        public void HoldsTwentyThousand()
        {
            var state = State.CreateTower(5);
            for (var index = 0; index < 20_000; index++) Visitor(state);
            Assert.Equal(20_000, People.PeopleCount(state.People));
            for (var slot = 0; slot < state.People.Id.Count; slot++) Assert.Equal(slot + 1, state.People.Id[slot]);
        }

        [Fact(DisplayName = "removes the 6 workers of a demolished office and nobody else")]
        public void RemovesWorkersOfDemolishedOffice()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 60);
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 0 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 20 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            var demolished = built.UnitIds[0];
            var kept = built.UnitIds[1];
            People.AddPeopleForUnit(state, demolished);
            People.AddPeopleForUnit(state, kept);
            Visitor(state);

            var removed = People.RemovePeopleOfUnit(state, demolished);

            Assert.Equal(new[] { "p1", "p2", "p3", "p4", "p5", "p6" }, removed);
            Assert.Equal(7, People.PeopleCount(state.People));
            Assert.Equal(
                new[] { "p7", "p8", "p9", "p10", "p11", "p12", "p13" },
                People.ListPeople(state.People).Select(person => person.Id));
            Assert.Empty(People.ListPeople(state.People).Where(person => person.HomeUnit == demolished));
        }

        [Fact(DisplayName = "never reuses an id and leaves no empty slots")]
        public void NeverReusesAnId()
        {
            var (state, unitId) = TowerWithUnit("condo");
            People.AddPeopleForUnit(state, unitId);
            People.RemovePeopleOfUnit(state, unitId);
            foreach (var array in new[] { state.People.Id, state.People.Kind, state.People.Stress })
            {
                Assert.Empty(array);
            }
            Assert.Equal(new[] { "p4", "p5", "p6" }, People.AddPeopleForUnit(state, unitId));
        }

        [Fact(DisplayName = "drops a removed person from the followed list")]
        public void DropsRemovedFromFollowed()
        {
            var (state, unitId) = TowerWithUnit("condo");
            People.AddPeopleForUnit(state, unitId);
            People.RenamePerson(state.People, 2, "Ana");
            People.FollowPerson(state.People, 2);
            People.RemovePeopleOfUnit(state, unitId);
            Assert.Empty(state.People.Followed);
            Assert.Equal(0, state.People.Names.Count);
        }

        [Fact(DisplayName = "removes a single person and reports an unknown one")]
        public void RemovesSinglePerson()
        {
            var state = State.CreateTower(1);
            Visitor(state);
            Visitor(state);
            Assert.True(People.RemovePerson(state, 1));
            Assert.False(People.RemovePerson(state, 1));
            Assert.Equal("p2", People.FindPerson(state.People, 2)?.Id);
            Assert.Equal(0, People.SlotOfPerson(state.People, 2));
        }

        [Fact(DisplayName = "follows up to 20 people and rejects the 21st")]
        public void FollowsUpToTwenty()
        {
            var state = State.CreateTower(1);
            for (var index = 0; index < 21; index++) Visitor(state);
            for (var id = 1; id <= 21; id++) People.RenamePerson(state.People, id, "Persona " + id);
            for (var id = 1; id <= 20; id++) Assert.Null(People.FollowPerson(state.People, id));
            Assert.Equal("FOLLOW_LIMIT", People.FollowPerson(state.People, 21));
            Assert.Null(People.FollowPerson(state.People, 5));
            Assert.Equal(20, state.People.Followed.Count);
        }

        [Fact(DisplayName = "rejects an unknown person")]
        public void FollowRejectsUnknownPerson() =>
            Assert.Equal("UNKNOWN_ENTITY", People.FollowPerson(State.CreateTower(1).People, 3));

        [Fact(DisplayName = "rejects a person with no name")]
        public void FollowRejectsUnnamedPerson()
        {
            var state = State.CreateTower(1);
            Visitor(state);
            Assert.Equal("INVALID_COMMAND", People.FollowPerson(state.People, 1));
            Assert.Empty(state.People.Followed);
        }

        [Fact(DisplayName = "unfollows a person whose name is cleared")]
        public void UnfollowsWhenNameCleared()
        {
            var state = State.CreateTower(1);
            Visitor(state);
            People.RenamePerson(state.People, 1, "Ana");
            People.FollowPerson(state.People, 1);
            Assert.Null(People.RenamePerson(state.People, 1, null));
            Assert.Empty(state.People.Followed);
            Assert.Null(People.PersonAt(state.People, 0).Name);
        }

        [Fact(DisplayName = "stores a name on the person and reads it back")]
        public void StoresName()
        {
            var state = State.CreateTower(1);
            Visitor(state);
            Assert.Null(People.RenamePerson(state.People, 1, "Ana"));
            Assert.Equal("Ana", People.PersonAt(state.People, 0).Name);
            Assert.Equal("Ana", People.NameOfPerson(state.People, 1));
        }

        [Fact(DisplayName = "rejects an unknown person")]
        public void RenameRejectsUnknownPerson() =>
            Assert.Equal("UNKNOWN_ENTITY", People.RenamePerson(State.CreateTower(1).People, 3, "Ana"));

        [Fact(DisplayName = "handles due people in increasing id each step, skipping idle ones")]
        public void HandlesDuePeopleInIdOrder()
        {
            var state = State.CreateTower(1);
            for (var index = 0; index < 6; index++) Visitor(state);
            foreach (var id in new double[] { 5, 2, 4 }) People.SetDueStep(state.People, id, 1);
            People.SetDueStep(state.People, 6, 2);
            var seen = new List<string>();
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    People.CreatePeopleSystem((context, slot) =>
                        seen.Add(context.State.Step + ":" + People.PersonAt(context.State.People, slot).Id)),
                }));

            engine.Step(state, None, 3);

            Assert.Equal(new[] { "1:p2", "1:p4", "1:p5", "2:p6" }, seen);
        }

        [Fact(DisplayName = "keeps going in id order when a handler removes or adds people")]
        public void KeepsGoingWhenHandlerChangesPeople()
        {
            var state = State.CreateTower(1);
            for (var index = 0; index < 4; index++) Visitor(state);
            foreach (var id in new double[] { 1, 2, 3, 4 }) People.SetDueStep(state.People, id, 1);
            var seen = new List<string>();
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new SimulationSystem[]
                {
                    People.CreatePeopleSystem((context, slot) =>
                    {
                        var person = People.PersonAt(context.State.People, slot);
                        seen.Add(person.Id);
                        if (person.Id == "p1") People.RemovePerson(context.State, 2);
                        if (person.Id == "p3")
                        {
                            var added = Visitor(context.State);
                            People.SetDueStep(context.State.People, added, context.State.Step);
                        }
                    }),
                }));

            engine.Step(state, None, 1);

            Assert.Equal(new[] { "p1", "p3", "p4", "p5" }, seen);
        }

        [Fact(DisplayName = "counts only the people whose home is that unit")]
        public void CountsPeopleOfUnit()
        {
            var state = State.CreateTower(1);
            People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 3, Level = 2, Column = 4 });
            People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 3, Level = 2, Column = 5 });
            People.AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = 4, Level = 2, Column = 9 });

            Assert.Equal(2, People.CountPeopleOfUnit(state.People, "u3"));
            Assert.Equal(1, People.CountPeopleOfUnit(state.People, "u4"));
            Assert.Equal(0, People.CountPeopleOfUnit(state.People, "u5"));
            Assert.Equal(0, People.CountPeopleOfUnit(state.People, "nonsense"));
        }
    }
}
