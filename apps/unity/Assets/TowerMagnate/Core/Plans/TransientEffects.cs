using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    public enum TransientKind : byte
    {
        Blast,
        Helicopter,
        Santa,
    }

    /// <summary>
    /// Port of TransientEffects of eventPlan.ts with the running list of eventLayer.ts: turns engine
    /// events into the one-off effects they start and keeps them, in a preallocated pool of Capacity
    /// entries, until they end. A blast needs ruined cells, and a helicopter or Santa starts once per
    /// notice, so repeats of the same Santa step are dropped. When every entry runs, a new effect
    /// overwrites the oldest one. Main thread; nothing allocates once the caller's lists have grown.
    /// </summary>
    public sealed class TransientEffects
    {
        public const int Capacity = 64;

        struct Entry
        {
            public bool Live;
            public TransientKind Kind;
            /// <summary>On the caller's clock: AnimationClock.NowMs, unwrapped, so no float precision is lost.</summary>
            public double StartMs;
            /// <summary>The engine event's own list, kept by reference. Never written by anyone once the event is raised.</summary>
            public IReadOnlyList<CellRange>? Cells;
            public WaterTarget? Water;
            /// <summary>Starts so far when this one started; the lowest live one is the oldest.</summary>
            public long Order;
        }

        readonly Entry[] entries = new Entry[Capacity];
        long started;
        double? lastSantaStep;

        /// <summary>Effects running now (started and not yet ended at the last Place).</summary>
        public int Count
        {
            get
            {
                var count = 0;
                for (var index = 0; index < Capacity; index++)
                {
                    if (entries[index].Live) count++;
                }
                return count;
            }
        }

        /// <summary>The TowerEpoch of the tower the effects belong to; -1 before the first.</summary>
        public int Epoch { get; private set; } = -1;

        /// <summary>
        /// Ends every effect when a newer tower than <see cref="Epoch"/> starts, and returns true then.
        /// Epochs only grow, so an older or equal one changes nothing.
        /// </summary>
        public bool StartTower(int towerEpoch)
        {
            if (towerEpoch <= Epoch) return false;
            Epoch = towerEpoch;
            Clear();
            lastSantaStep = null;
            return true;
        }

        /// <summary>
        /// Receive for an event of the tower with this TowerEpoch. An event of an older tower starts
        /// nothing: the old tower can raise events just before a Replace that are drained after the new
        /// tower's first frame. An event of a newer tower starts it first (StartTower), and its helicopter
        /// gets no water, since `water` came from the older tower.
        /// </summary>
        public TransientKind? Receive(EngineEvent engineEvent, int towerEpoch, double nowMs, WaterTarget? water)
        {
            if (towerEpoch < Epoch) return null;
            if (StartTower(towerEpoch)) water = null;
            return Receive(engineEvent, nowMs, water);
        }

        /// <summary>
        /// Starts the effect an engine event asks for, if any, at nowMs, and returns its kind. A helicopter
        /// drops its water on `water`, the fire's target as last known; null flies it without water.
        /// </summary>
        public TransientKind? Receive(EngineEvent engineEvent, double nowMs, WaterTarget? water)
        {
            switch (engineEvent)
            {
                case DisasterEvent disaster when disaster.Kind == "bomb" && disaster.Cells.Count > 0:
                    Start(TransientKind.Blast, nowMs, disaster.Cells, null);
                    return TransientKind.Blast;
                case NewsEvent news when news.Key == "news.fireHelicopter":
                    Start(TransientKind.Helicopter, nowMs, null, water);
                    return TransientKind.Helicopter;
                case NewsEvent news when news.Key == "news.santa" && news.Step != lastSantaStep:
                    lastSantaStep = news.Step;
                    Start(TransientKind.Santa, nowMs, null, null);
                    return TransientKind.Santa;
                default:
                    return null;
            }
        }

        /// <summary>Starts an effect at startMs: in a free entry, or over the oldest one when every entry runs.</summary>
        public void Start(TransientKind kind, double startMs, IReadOnlyList<CellRange>? cells, WaterTarget? water)
        {
            var slot = -1;
            for (var index = 0; index < Capacity; index++)
            {
                if (!entries[index].Live)
                {
                    slot = index;
                    break;
                }
                if (slot < 0 || entries[index].Order < entries[slot].Order) slot = index;
            }
            entries[slot] = new Entry { Live = true, Kind = kind, StartMs = startMs, Cells = cells, Water = water, Order = started++ };
        }

        /// <summary>Ends every effect, as a new tower does.</summary>
        public void Clear()
        {
            for (var index = 0; index < Capacity; index++) entries[index].Live = false;
        }

        /// <summary>
        /// Adds the sprites of every running effect at nowMs to `into` and ends the effects that are over.
        /// The helicopter flies one floor over the fire it waters, or above the tower top without one, as
        /// eventLayer.ts places it. An effect whose start is still ahead draws nothing and keeps running.
        /// </summary>
        public void Place(double nowMs, int towerTopLevel, List<SpritePlacement> into)
        {
            for (var index = 0; index < Capacity; index++)
            {
                ref var entry = ref entries[index];
                if (!entry.Live) continue;
                var elapsed = nowMs - entry.StartMs;
                switch (entry.Kind)
                {
                    case TransientKind.Blast:
                        if (elapsed >= EventPlan.BlastMs) entry.Live = false;
                        else EventPlan.PlanBlast(entry.Cells!, elapsed, into);
                        break;
                    case TransientKind.Helicopter:
                        if (elapsed >= EventPlan.HelicopterCrossingMs)
                        {
                            entry.Live = false;
                            break;
                        }
                        EventPlan.PlanHelicopter(elapsed, entry.Water, towerTopLevel, into);
                        break;
                    default:
                        if (elapsed >= EventPlan.SantaCrossingMs) entry.Live = false;
                        else EventPlan.PlanSanta(elapsed, towerTopLevel, into);
                        break;
                }
            }
        }
    }
}
