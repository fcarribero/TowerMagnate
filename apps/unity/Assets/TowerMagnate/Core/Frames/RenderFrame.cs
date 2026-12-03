namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One frame of data handed from the simulation thread to the main thread. Fields are written
    /// only by the simulation thread while the frame is the buffer's Back.
    /// </summary>
    public sealed class RenderFrame
    {
        public long Sequence;
        /// <summary>Bumped by every SimHost.Replace, so clocks and merges know the tower changed.</summary>
        public int TowerEpoch;

        public double Step;
        public double FromStep;
        public double HourOfDay;
        /// <summary>0 sunny, 1 cloudy, 2 rain.</summary>
        public byte Weather;
        public bool StarsPending;

        public double Money;
        public int Population;
        public int Speed;
        public HostPhase Phase;
        public SaveStatus Save;

        public double LagSteps;
        public float StepMsLast;
        public float StepMsMedian;
        public float StepMsMax;
        public float PublishMs;
    }
}
