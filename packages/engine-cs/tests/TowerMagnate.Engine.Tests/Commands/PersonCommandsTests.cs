using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/follow-person.test.ts.</summary>
    public class FollowPersonTests
    {
        private static TowerState TowerWithPeople(int count)
        {
            var state = State.CreateTower(3);
            for (var index = 0; index < count; index++)
            {
                var id = People.AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = 0, Level = 1, Column = 0 });
                People.RenamePerson(state.People, id, "Persona " + JsNumber.ToJsString(id));
            }
            return state;
        }

        private static QueuedCommand Follow(string personId, string? id = null) =>
            new QueuedCommand { Id = "follow-" + (id ?? personId), Command = new FollowPersonCommand { PersonId = personId } };

        private static string? OkOrError(CommandResult result) => result.Ok ? "ok" : result.Error;

        [Fact(DisplayName = "follows 20 people and rejects the 21st with FOLLOW_LIMIT")]
        public void FollowLimit()
        {
            var commands = Enumerable.Range(0, 21).Select(index => Follow("p" + (index + 1))).ToArray();
            var result = Step.Run(TowerWithPeople(21), commands, 0);
            Assert.True(result.Results.Take(20).All(outcome => outcome.Ok));
            Assert.False(result.Results[20].Ok);
            Assert.Equal("FOLLOW_LIMIT", result.Results[20].Error);
            Assert.Equal(20, result.State.People.Followed.Count);
        }

        [Fact(DisplayName = "frees a place when someone is unfollowed")]
        public void FreesAPlace()
        {
            var commands = Enumerable.Range(0, 20).Select(index => Follow("p" + (index + 1))).ToList();
            commands.Add(new QueuedCommand { Id = "drop", Command = new UnfollowPersonCommand { PersonId = "p4" } });
            commands.Add(Follow("p21"));
            var result = Step.Run(TowerWithPeople(21), commands.ToArray(), 0);
            Assert.True(result.Results.All(outcome => outcome.Ok));
            Assert.DoesNotContain(4d, result.State.People.Followed);
            Assert.Contains(21d, result.State.People.Followed);
        }

        [Fact(DisplayName = "rejects a person with no name")]
        public void RejectsUnnamedPerson()
        {
            var state = TowerWithPeople(1);
            People.AddPerson(state, new NewPerson { Kind = "resident", HomeUnit = 0, Level = 1, Column = 0 });
            var result = Step.Run(state, new[] { Follow("p2") }, 0);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("INVALID_COMMAND", result.Results[0].Error);
        }

        [Fact(DisplayName = "rejects unknown people and malformed ids")]
        public void RejectsUnknownAndMalformed()
        {
            var result = Step.Run(
                TowerWithPeople(1),
                new[]
                {
                    Follow("p9"),
                    new QueuedCommand { Id = "bad", Command = new FollowPersonCommand { PersonId = "u1" } },
                    new QueuedCommand { Id = "gone", Command = new UnfollowPersonCommand { PersonId = "p9" } },
                },
                0);
            Assert.Equal(
                new List<string?> { "UNKNOWN_ENTITY", "INVALID_COMMAND", "UNKNOWN_ENTITY" },
                result.Results.Select(OkOrError).ToList());
        }
    }

    /// <summary>Port of commands/rename-person.test.ts.</summary>
    public class RenamePersonTests
    {
        private static TowerState TowerWithPerson()
        {
            var state = State.CreateTower(3);
            People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 2, Column = 5 });
            return state;
        }

        private static QueuedCommand Rename(string personId, string name) =>
            new QueuedCommand { Id = "rename-" + personId, Command = new RenamePersonCommand { PersonId = personId, Name = name } };

        [Fact(DisplayName = "stores a trimmed name for free")]
        public void StoresTrimmedName()
        {
            var result = Step.Run(TowerWithPerson(), new[] { Rename("p1", "  Ana   Pérez ") }, 0);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(0, result.Results[0].Cost);
            Assert.Equal("Ana Pérez", People.NameOfPerson(result.State.People, 1));
        }

        [Fact(DisplayName = "cuts the name to 24 characters")]
        public void CutsName()
        {
            var result = Step.Run(TowerWithPerson(), new[] { Rename("p1", new string('x', 40)) }, 0);
            Assert.Equal(new string('x', 24), People.NameOfPerson(result.State.People, 1));
        }

        [Fact(DisplayName = "clears the name with an empty text and unfollows the person")]
        public void ClearsName()
        {
            var named = Step.Run(
                TowerWithPerson(),
                new[] { Rename("p1", "Ana"), new QueuedCommand { Id = "f", Command = new FollowPersonCommand { PersonId = "p1" } } },
                0);
            Assert.Equal(new List<double> { 1 }, named.State.People.Followed);
            var cleared = Step.Run(named.State, new[] { Rename("p1", "   ") }, 0);
            Assert.Null(People.NameOfPerson(cleared.State.People, 1));
            Assert.Empty(cleared.State.People.Followed);
        }

        [Fact(DisplayName = "rejects unknown people and malformed ids")]
        public void RejectsUnknownAndMalformed()
        {
            var result = Step.Run(TowerWithPerson(), new[] { Rename("p9", "Ana"), Rename("u1", "Ana") }, 0);
            Assert.Equal(
                new List<string?> { "UNKNOWN_ENTITY", "INVALID_COMMAND" },
                result.Results.Select(outcome => outcome.Ok ? "ok" : outcome.Error).ToList());
        }
    }

    /// <summary>Port of commands/rename-unit.test.ts. The "numeric name" row cannot be written: the typed command has a string name.</summary>
    public class RenameUnitTests
    {
        private static TowerState TowerWithOffice()
        {
            var tower = State.CreateTower(1);
            tower.Units.Set("u1", Units.NewUnit("u1", "office", 10, 2));
            return tower;
        }

        private static QueuedCommand Rename(string id, string unitId, string name) =>
            new QueuedCommand { Id = id, Command = new RenameUnitCommand { UnitId = unitId, Name = name } };

        [Fact(DisplayName = "stores the trimmed name and reports it in an event with the command id")]
        public void StoresTrimmedName()
        {
            var result = Step.Run(TowerWithOffice(), new[] { Rename("c1", "u1", "  Sosa SA ") }, 0);
            Assert.Equal("Sosa SA", result.State.Units["u1"].Name);
            var only = Assert.Single(result.Results);
            Assert.Equal("c1", only.Id);
            Assert.True(only.Ok);
            Assert.Equal(0, only.Step);
            Assert.Equal(0, only.Cost);
            Assert.Equal(0, only.Refund);
            var renamed = Assert.IsType<UnitRenamedEvent>(Assert.Single(result.Events));
            Assert.Equal(("unitRenamed", 0d, "c1", "u1", "Sosa SA"), (renamed.Type, renamed.Step, renamed.CommandId, renamed.UnitId, renamed.Name));
        }

        [Fact(DisplayName = "limits the name to 24 characters")]
        public void LimitsName()
        {
            var result = Step.Run(TowerWithOffice(), new[] { Rename("c1", "u1", new string('x', 40)) }, 0);
            Assert.Equal(new string('x', 24), result.State.Units["u1"].Name);
        }

        [Fact(DisplayName = "clears the name back to the default with a blank name")]
        public void ClearsName()
        {
            var named = Step.Run(TowerWithOffice(), new[] { Rename("c1", "u1", "Sosa SA") }, 0).State;
            var result = Step.Run(named, new[] { Rename("c2", "u1", "   ") }, 0);
            Assert.Null(result.State.Units["u1"].Name);
            var renamed = Assert.IsType<UnitRenamedEvent>(result.Events[0]);
            Assert.Equal("c2", renamed.CommandId);
            Assert.Null(renamed.Name);
        }

        [Fact(DisplayName = "rejects an unknown unit without touching the state")]
        public void RejectsUnknownUnit()
        {
            var tower = TowerWithOffice();
            var before = Hash.HashState(tower);
            var result = Step.Run(tower, new[] { Rename("c1", "u99", "Sosa SA") }, 0);
            var only = Assert.Single(result.Results);
            Assert.Equal(("c1", false, 0d, "UNKNOWN_ENTITY"), (only.Id, only.Ok, only.Step, only.Error));
            Assert.Null(only.Cost);
            Assert.Null(only.Refund);
            Assert.Equal(before, Hash.HashState(result.State));
            Assert.Empty(result.Events);
        }

        [Fact(DisplayName = "does not treat inherited object keys as units")]
        public void IgnoresInheritedKeys()
        {
            var result = Step.Run(TowerWithOffice(), new[] { Rename("c1", "constructor", "x") }, 0);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("UNKNOWN_ENTITY", result.Results[0].Error);
        }

        [Theory(DisplayName = "rejects %s as INVALID_COMMAND")]
        [InlineData("a missing name", "u1", null)]
        [InlineData("a null unit id", null, "Sosa SA")]
        public void RejectsMalformed(string label, string? unitId, string? name)
        {
            Assert.NotNull(label);
            var tower = TowerWithOffice();
            var before = Hash.HashState(tower);
            var malformed = new QueuedCommand { Id = "c1", Command = new RenameUnitCommand { UnitId = unitId!, Name = name! } };
            var result = Step.Run(tower, new[] { malformed }, 0);
            var only = Assert.Single(result.Results);
            Assert.Equal(("c1", false, 0d, "INVALID_COMMAND"), (only.Id, only.Ok, only.Step, only.Error));
            Assert.Equal(before, Hash.HashState(result.State));
        }
    }
}
