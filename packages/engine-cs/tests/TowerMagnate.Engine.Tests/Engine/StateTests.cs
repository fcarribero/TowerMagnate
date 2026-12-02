using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class StateTests
    {
        [Fact(DisplayName = "starts at step 0 with the current schema version")]
        public void StartsAtStepZero()
        {
            var tower = State.CreateTower(1);
            Assert.Equal(0, tower.Step);
            Assert.Equal(State.SchemaVersion, tower.SchemaVersion);
            Assert.Equal(1, tower.NextId);
        }

        [Fact(DisplayName = "starts with $2,000,000 and an empty ledger")]
        public void StartsWithStartingMoney()
        {
            var tower = State.CreateTower(1);
            Assert.Equal(2_000_000, tower.Money);
            TestJson.AssertEqual(new CategoryTotals { Income = 0, Expense = 0 }, tower.Ledger.CurrentWeek["rent"]);
        }

        [Fact(DisplayName = "starts with an empty grid and no lobby heights")]
        public void StartsWithAnEmptyGrid()
        {
            Assert.Equal(
                "{\"levels\":{},\"mainLobbyHeight\":null,\"skyLobbyHeights\":{}}",
                TestJson.Canonical(State.CreateTower(1).Grid));
        }

        [Fact(DisplayName = "derives the rng from the seed")]
        public void DerivesTheRngFromTheSeed()
        {
            TestJson.AssertEqual(State.CreateTower(1), State.CreateTower(1));
            Assert.NotEqual(TestJson.Canonical(State.CreateTower(1).Rng), TestJson.Canonical(State.CreateTower(2).Rng));
        }

        [Fact(DisplayName = "is plain JSON-safe data")]
        public void IsJsonSafe()
        {
            var tower = State.CreateTower(99);
            TestJson.AssertEqual(tower, Serialization.DeserializeState(Serialization.SerializeState(tower)));
        }

        [Fact(DisplayName = "rejects a fractional seed")]
        public void RejectsAFractionalSeed() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => State.CreateTower(1.5));

        [Fact(DisplayName = "starts with nobody in the tower")]
        public void StartsWithNobody()
        {
            Assert.Empty(State.CreateTower(1).People.Id);
            Assert.Equal(1, State.CreateTower(1).People.NextId);
        }

        [Fact(DisplayName = "copies the tower, people included, without sharing anything")]
        public void CloneSharesNothing()
        {
            var tower = State.CreateTower(4);
            People.AddPerson(tower, new NewPerson { Kind = "maid", HomeUnit = 3, Level = 5, Column = 20 });
            tower.People.Followed.Add(1);
            var copy = State.CloneState(tower);
            TestJson.AssertEqual(tower, copy);

            copy.People.Stress[0] = 9;
            copy.People.Followed.Clear();
            copy.Grid.MainLobbyHeight = 2;
            Assert.Equal(0, tower.People.Stress[0]);
            Assert.Equal(new[] { 1.0 }, tower.People.Followed);
            Assert.Null(tower.Grid.MainLobbyHeight);
        }

        [Fact(DisplayName = "stays plain JSON-safe data with people in it")]
        public void CloneWithPeopleIsJsonSafe()
        {
            var tower = State.CreateTower(4);
            People.AddPerson(tower, new NewPerson { Kind = "guard", HomeUnit = 1, Level = -2, Column = 3 });
            TestJson.AssertEqual(tower, Serialization.DeserializeState(Serialization.SerializeState(State.CloneState(tower))));
        }

        // Supplementary: the same check as the clone test above, on the parts that need no person.
        [Fact(DisplayName = "copies the tower without sharing the grid or the followed list")]
        public void CloneSharesNoGrid()
        {
            var tower = State.CreateTower(4);
            tower.People.Followed.Add(1);
            var copy = State.CloneState(tower);
            TestJson.AssertEqual(tower, copy);

            copy.People.Followed.Clear();
            copy.Grid.MainLobbyHeight = 2;
            Assert.Equal(new[] { 1.0 }, tower.People.Followed);
            Assert.Null(tower.Grid.MainLobbyHeight);
        }

        // C# only: the step swaps a command's draft into the state it was given through CopyFrom.
        [Fact(DisplayName = "CopyFrom takes every field of the other state")]
        public void CopyFromTakesEveryField()
        {
            var target = State.CreateTower(1);
            var source = State.CreateTower(2);
            source.SchemaVersion = 7;
            source.Step = 99;
            source.NextId = 42;
            source.Money = -5;
            source.Stars = 3;
            source.Heat = new HeatMaps();
            source.Lobbies = new JsRecord<LobbyUpgrades>();
            source.StarsPending = true;
            source.VipApproved = true;
            source.VipVisit = new VipVisit { Id = "v1" };
            source.VipDryDays = 4;
            source.LastMedicalFailureStep = 11;
            source.LastParkingFailureStep = 12;
            source.Wedding = new WeddingAttempt { Day = 3 };
            source.LastWeddingDay = 2;
            source.Progress = Shared.Progress.CreateProgress();

            target.CopyFrom(source);

            TestJson.AssertEqual(source, target);
            foreach (var property in typeof(TowerState).GetProperties())
            {
                var expected = property.GetValue(source);
                var actual = property.GetValue(target);
                if (expected != null && !property.PropertyType.IsValueType && !(expected is string))
                    Assert.True(ReferenceEquals(expected, actual), property.Name + " was not taken over");
                else
                    Assert.Equal(expected, actual);
            }
        }
    }
}
