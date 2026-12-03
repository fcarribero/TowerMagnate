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

        /// <summary>
        /// The tower's structure and units; null while no tower is loaded. A new object when the
        /// layout or the unit state changed, so it is safe to keep: nothing writes to it afterwards.
        /// </summary>
        public LayoutSnapshot? Layout;
        /// <summary>Layout.Version, 0 without a layout. Bumped when the structure changes.</summary>
        public int LayoutVersion;
        /// <summary>Bumped each time unit or site state changes. A gap since the last version the main thread saw means it missed a frame, so it reads every unit again.</summary>
        public int UnitStateVersion;
        /// <summary>The first ChangedUnitCount entries are the ids of the units and sites whose state changed since the previous published frame. Grown by doubling on the simulation thread only.</summary>
        public string[] ChangedUnitIds = new string[16];
        public int ChangedUnitCount;

        public double LagSteps;
        public float StepMsLast;
        public float StepMsMedian;
        public float StepMsMax;
        public float PublishMs;
    }
}
