namespace TowerMagnate.Client.Core
{
    /// <summary>Real time in milliseconds, for the save scheduler. Tests use a fake one.</summary>
    public interface IMillisClock
    {
        double NowMs { get; }
    }

    /// <summary>Milliseconds read from the host's tick source, so the host has one time source.</summary>
    public sealed class TickMillisClock : IMillisClock
    {
        readonly ITickSource ticks;

        public TickMillisClock(ITickSource ticks)
        {
            this.ticks = ticks ?? throw new System.ArgumentNullException(nameof(ticks));
        }

        public double NowMs => ticks.Now * 1000.0 / ticks.TicksPerSecond;
    }
}
