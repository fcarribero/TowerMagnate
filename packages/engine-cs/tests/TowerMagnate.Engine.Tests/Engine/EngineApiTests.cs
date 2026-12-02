using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    // Supplementary: the entry points of Index.cs (index.ts has no test file of its own).
    public class EngineApiTests
    {
        [Fact(DisplayName = "plays a new tower through the entry points and loads its save to the same hash")]
        public void PlaysAndSaves()
        {
            var tower = EngineApi.NewTower(3);
            Assert.Equal(Hash.HashState(State.CreateTower(3)), EngineApi.HashState(tower));
            var played = EngineApi.Step(tower, Array.Empty<QueuedCommand>(), 10).State;
            Assert.Equal(10, played.Step);
            Assert.Equal(EngineApi.HashState(played), EngineApi.HashState(EngineApi.DeserializeState(EngineApi.SerializeState(played))));
            Assert.Equal(EngineApi.HashState(played), EngineApi.HashState(EngineApi.FromGzip(EngineApi.ToGzip(played))));
            Assert.Equal(Clock.StepsPerDay + 10, EngineApi.RunDays(played, 1).State.Step);
            Assert.Same(Step.TowerSystems, EngineApi.TowerSystems);
            Assert.Same(Commands.TowerCommandHandlers, EngineApi.TowerCommandHandlers);
        }
    }
}
