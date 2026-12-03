using System.Threading;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>A tick source the test moves by hand. Safe to read from the simulation thread.</summary>
    public sealed class FakeTicks : ITickSource
    {
        long now;

        /// <summary>Seconds added on every read of Now, for a clock that always has steps due. 0 by default.</summary>
        public double SecondsPerRead { get; set; }

        public long Now
        {
            get
            {
                var step = (long)(SecondsPerRead * TicksPerSecond);
                return step == 0 ? Interlocked.Read(ref now) : Interlocked.Add(ref now, step);
            }
        }

        public long TicksPerSecond => 10_000_000;

        public void Advance(double seconds)
        {
            Interlocked.Add(ref now, (long)(seconds * TicksPerSecond));
        }
    }
}
