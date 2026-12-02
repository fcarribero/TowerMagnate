using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    // The TS test builds `original` and `restored` once for both tests. The second test steps them, and the
    // C# step changes the state in place, so each test builds its own pair.
    public class PeopleSnapshotTests
    {
        private const int FollowingSteps = 1_000;

        private static readonly Engine PeopleEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[] { People.CreatePeopleSystem((context, slot) => { }) }));

        private static (TowerState Original, TowerState Restored) Pair()
        {
            var original = PersonSnapshot.TowerWithPeople(PersonSnapshot.SnapshotPeople);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(original));
            return (original, restored);
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "restores an identical pool")]
        public void RestoresIdenticalPool()
        {
            var (original, restored) = Pair();
            Assert.Equal(PersonSnapshot.SnapshotPeople, People.PeopleCount(restored.People));
            TestJson.AssertEqual(original.People, restored.People);
            Assert.Equal(Hash.HashState(original), Hash.HashState(restored));
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "runs the next 1,000 steps to the same state hash")]
        public void RunsNextStepsToSameHash()
        {
            var (original, restored) = Pair();
            var fromOriginal = PeopleEngine.Step(original, Array.Empty<QueuedCommand>(), FollowingSteps).State;
            var fromRestored = PeopleEngine.Step(restored, Array.Empty<QueuedCommand>(), FollowingSteps).State;
            Assert.Equal(Hash.HashState(fromOriginal), Hash.HashState(fromRestored));
        }
    }
}
