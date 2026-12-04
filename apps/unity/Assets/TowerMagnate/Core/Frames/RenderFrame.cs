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
        /// <summary>
        /// Bumped each time unit or site state changes; versions can skip between two taken frames. The
        /// scene draws unit state from Chunks, which the simulation thread builds, so only the tests read
        /// this, to wait for a unit-state refresh.
        /// </summary>
        public int UnitStateVersion;
        /// <summary>
        /// The drawn structure in chunks, built on the simulation thread when the layout or the unit
        /// state changes; null without a tower or without an atlas catalog. Never changed after it is
        /// made, like Layout. Chunks that did not change keep their object and Version.
        /// </summary>
        public ChunkSet? Chunks;

        /// <summary>
        /// The heat map over the tower while HeatKind is not HeatOverlay.Off: a byte per cell, at
        /// levelIndex * WorldMap.Columns + column (HeatOverlay.Build). Made once on the simulation
        /// thread and copied into only when HeatVersion changes; its content is that version's.
        /// </summary>
        public byte[] Heat = new byte[0];
        /// <summary>HeatOverlay.Off, Noise or Dirt.</summary>
        public byte HeatKind;
        /// <summary>Bumped each time the heat map was worked out again or its kind changed.</summary>
        public int HeatVersion;

        /// <summary>
        /// The drawn people in increasing id, the first PeopleCount entries (PeopleFrameBuilder).
        /// Grown by doubling on the simulation thread only. Empty without a tower or an atlas catalog.
        /// </summary>
        public PersonRecord[] People = new PersonRecord[0];
        public int PeopleCount;
        /// <summary>
        /// The steps the people records lerp between: from the fill before theirs to their own fill.
        /// A publish fills the people only at PeopleRefill's rate and otherwise copies the last fill,
        /// so these can lag FromStep and Step. Without people they equal FromStep and Step.
        /// </summary>
        public double PeopleFromStep;
        public double PeopleStep;
        /// <summary>A number per people fill; a copied fill keeps it, so the renderer uploads the records only when it changes.</summary>
        public long PeopleFill;
        /// <summary>
        /// The drawn elevator cars in increasing key, the first CarCount entries (CarFrameBuilder).
        /// Filled and copied with the people, so they lerp over the same span (PeopleFromStep to
        /// PeopleStep) and PeopleFill tells when they changed. Grown by doubling on the simulation
        /// thread only.
        /// </summary>
        public CarRecord[] Cars = new CarRecord[0];
        public int CarCount;
        /// <summary>
        /// The look table's entries, shared with the simulation thread, which only appends past
        /// LookCount; a reset swaps in a new array. Read the first LookCount entries. Null before
        /// the first people fill.
        /// </summary>
        public PersonLookGpu[]? Looks;
        public int LookCount;
        /// <summary>Bumps when the look table was reset: upload every entry again.</summary>
        public int LookGeneration;

        /// <summary>
        /// The looping event effects (fire, smoke, roaches, the wedding bell) as animated quads
        /// (EffectRecord), the first EffectCount entries: those of the effects atlas first, then from
        /// EffectSplit on those of the events atlas. Filled and copied with the people (EffectFrameBuilder),
        /// so PeopleFill tells when they changed. Grown by doubling on the simulation thread only.
        /// </summary>
        public QuadInstance[] Effects = new QuadInstance[0];
        public int EffectCount;
        public int EffectSplit;
        /// <summary>Where a helicopter called now would drop its water (WaterTargetOf the burning spans); null without a fire.</summary>
        public WaterTarget? Water;
        /// <summary>The highest built level, at least 1: the sky effects fly above it.</summary>
        public int TowerTopLevel = 1;

        public double LagSteps;
        public float StepMsLast;
        public float StepMsMedian;
        public float StepMsMax;
        /// <summary>Milliseconds the simulation thread took to fill this frame, people included.</summary>
        public float PublishMs;
        /// <summary>Of PublishMs: the UI state refresh (UiStateRefresher.Refresh) of this frame.</summary>
        public float UiRefreshMs;
        /// <summary>The last finished minute refresh of the UI blocks, summed over the publishes it was spread on; NaN before the first.</summary>
        public float UiMinuteRefreshMs = float.NaN;
        /// <summary>
        /// With SimHostOptions.MeasureAllocations, running totals since the host started over the loop
        /// iterations that stepped and saw no collection: their steps, the heap growth inside Engine.Step
        /// and the heap growth of the whole iterations (step, publish, layout refresh, saves). Zero otherwise.
        /// </summary>
        public long AllocSteps;
        public long EngineAllocBytes;
        public long SimAllocBytes;
        /// <summary>Of SimAllocBytes: the heap growth of the layout and unit state refresh, and of the publishes.</summary>
        public long RefreshAllocBytes;
        public long PublishAllocBytes;

        /// <summary>
        /// What the UI reads of the tower (UiStateRefresher). Each of the three frames owns one; its blocks
        /// are copied into only while the frame is the buffer's Back, and only when a block's version is behind.
        /// </summary>
        public UiState Ui = new UiState();
    }
}
