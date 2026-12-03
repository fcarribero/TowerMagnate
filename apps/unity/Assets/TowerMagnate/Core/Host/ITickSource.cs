using System.Diagnostics;

namespace TowerMagnate.Client.Core
{
    public interface ITickSource
    {
        long Now { get; }
        long TicksPerSecond { get; }
    }

    public sealed class StopwatchTicks : ITickSource
    {
        public long Now => Stopwatch.GetTimestamp();
        public long TicksPerSecond => Stopwatch.Frequency;
    }
}
