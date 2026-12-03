using System;
using System.Threading.Tasks;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Saving a clone on a worker thread while the live state steps on another.</summary>
    [Trait("Category", "Slow")]
    public class SerializerThreadTests
    {
        [Fact(DisplayName = "gzip of a clone while another thread steps the live state matches sequential gzip")]
        public async Task GzipOfACloneWhileSteppingMatchesSequentialGzip()
        {
            var state = Serialization.DeserializeState(StateFixtures.Text("state-hundred-floor"));
            EngineApi.RunDays(state, 1);
            var none = Array.Empty<QueuedCommand>();

            for (var round = 0; round < 20; round++)
            {
                var clone = state.Clone();
                var save = Task.Run(() => EngineApi.ToGzip(clone));
                EngineApi.Step(state, none, 360);
                var bytes = await save;

                Assert.Equal(EngineApi.ToGzip(clone), bytes);
                Assert.Equal(EngineApi.HashState(clone), EngineApi.HashState(EngineApi.FromGzip(bytes)));
            }
        }
    }
}
