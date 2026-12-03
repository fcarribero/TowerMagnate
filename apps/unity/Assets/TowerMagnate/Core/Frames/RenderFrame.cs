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
        /// <summary>Bumped each time unit or site state changes. Versions can skip between two taken frames; that is normal, because ChangedUnitIds collects every change since the previous published frame.</summary>
        public int UnitStateVersion;
        /// <summary>The first ChangedUnitCount entries are the ids of the units and sites whose state changed since the previous published frame. The ids are complete, because publishes and takes alternate: the host publishes only when the last frame was taken. Layout.Units and Layout.Sites are always complete too. Grown by doubling on the simulation thread only.</summary>
        public string[] ChangedUnitIds = new string[16];
        public int ChangedUnitCount;
        /// <summary>
        /// The drawn structure in chunks, built on the simulation thread when the layout or the unit
        /// state changes; null without a tower or without an atlas catalog. Never changed after it is
        /// made, like Layout. Chunks that did not change keep their object and Version.
        /// </summary>
        public ChunkSet? Chunks;

        public double LagSteps;
        public float StepMsLast;
        public float StepMsMedian;
        public float StepMsMax;
        public float PublishMs;
    }
}
