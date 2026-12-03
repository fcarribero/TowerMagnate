using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class FakeTicks : ITickSource
    {
        public long Now { get; private set; }
        public long TicksPerSecond => 10_000_000;

        public void Advance(double seconds)
        {
            Now += (long)(seconds * TicksPerSecond);
        }
    }
}
