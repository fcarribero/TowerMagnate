namespace TowerMagnate.Client.Core
{
    public sealed class SimHostOptions
    {
        /// <summary>The engine to step with. Null means the tower engine, created on the simulation thread.</summary>
        public global::TowerMagnate.Engine.Engine? Engine;
        public ITickSource Ticks = new StopwatchTicks();
        /// <summary>Required: the SimHost constructor throws when it is missing.</summary>
        public ILog Log = null!;
        /// <summary>The longest the simulation thread sleeps when it has nothing to do, in milliseconds.</summary>
        public int MaxIdleWaitMs = 100;
        /// <summary>The speed index (into GameClock.Multipliers) the clock starts at.</summary>
        public int InitialSpeed = 1;
        /// <summary>The art catalog the layout builder reads. Null is allowed: layouts do not need it yet.</summary>
        public AtlasCatalog? Catalog;
        /// <summary>The saves of a server session, or null when nothing is saved. Local-only towers never use it.</summary>
        public SaveCoordinator? Saves;
        /// <summary>
        /// Dev measurement: the heap growth (GC.GetTotalMemory) of each Engine.Step and of each loop
        /// iteration around it, skipping any that saw a collection, goes into RenderFrame.AllocSteps,
        /// EngineAllocBytes and SimAllocBytes. Off in a normal run.
        /// </summary>
        public bool MeasureAllocations;
    }
}
