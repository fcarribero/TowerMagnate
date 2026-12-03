using System;
using System.Collections.Generic;
using System.Threading;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Keeps the chunk set of the host current. A new layout version, and a unit or site that came or
    /// went, rebuild their chunks at once. New unit state alone only marks its chunks pending, and the
    /// pending chunks are rebuilt at most once every StateFlushSeconds of real time, read from the
    /// tick source (a Stopwatch in the host). The unit art then lags the simulation by at most that
    /// long, while the refreshes of a fast tower (every game minute, 20 a second at speed 5) cost a
    /// few rebuilds a second instead of one each. Simulation thread only.
    /// </summary>
    public sealed class ChunkRefresher
    {
        /// <summary>The shortest real time between two rebuilds for unit state.</summary>
        public const double StateFlushSeconds = 0.25;

        readonly ITickSource ticks;
        readonly bool[] pending = new bool[ChunkSet.ChunkCount];
        readonly bool[] now = new bool[ChunkSet.ChunkCount];
        readonly int[] list = new int[ChunkSet.ChunkCount];
        LayoutSnapshot? seen;
        long lastFlush;

        public ChunkRefresher(ITickSource ticks)
        {
            this.ticks = ticks ?? throw new ArgumentNullException(nameof(ticks));
        }

        /// <summary>
        /// The chunks, null before the first Refresh. Kept across towers, so chunk versions only go
        /// up and the renderer never mistakes a new tower's chunk for one it holds.
        /// </summary>
        public ChunkSet? Chunks { get; private set; }

        /// <summary>
        /// The clock a site's new stage rises on (SiteReveal), read when the chunk is built; null
        /// draws every stage at once. Set from the main thread, read here.
        /// </summary>
        public AnimationClock? Animation
        {
            get => Volatile.Read(ref animation);
            set => Volatile.Write(ref animation, value);
        }

        AnimationClock? animation;

        /// <summary>Forgets the layout, so the next Refresh rebuilds every chunk. Used when the tower is replaced.</summary>
        public void Forget()
        {
            seen = null;
            Array.Clear(pending, 0, pending.Length);
            ChunkBuilder.ForgetSites();
        }

        /// <summary>
        /// Brings the chunks to current: the layout from the unit state tracker, with the ids whose
        /// state changed since the last call. Call it on every host iteration, also when nothing
        /// changed, so pending chunks go out on time. Returns whether Chunks changed.
        /// </summary>
        public bool Refresh(LayoutSnapshot current, IReadOnlyList<string> changedIds, AtlasCatalog catalog)
        {
            Array.Clear(now, 0, now.Length);
            var time = ticks.Now;
            var full = seen == null || Chunks == null;
            if (full)
            {
                for (var chunk = 0; chunk < now.Length; chunk++) now[chunk] = true;
            }
            else if (!ReferenceEquals(current, seen))
            {
                if (current.Version != seen!.Version) ChunkBuilder.DirtyChunks(seen, current, now);
                else ChunkBuilder.StateDirtyChunks(seen, current, changedIds, pending, now);
            }
            seen = current;
            var clock = Animation;
            var nowMs = clock == null ? double.NaN : clock.NowMs;
            // A site whose stage has finished rising is drawn again without its reveal.
            ChunkBuilder.DueReveals(nowMs, now);

            var due = full || time - lastFlush >= StateFlushSeconds * ticks.TicksPerSecond;
            var flushing = false;
            var count = 0;
            for (var chunk = 0; chunk < now.Length; chunk++)
            {
                if (due && pending[chunk]) flushing = true;
                if (now[chunk] || (due && pending[chunk])) list[count++] = chunk;
            }
            if (count == 0) return false;

            Chunks = ChunkBuilder.Build(current, Chunks, new ReadOnlySpan<int>(list, 0, count), catalog, nowMs);
            // A rebuilt chunk is drawn from the current state, so nothing of it is pending any more.
            for (var i = 0; i < count; i++) pending[list[i]] = false;
            if (full || flushing) lastFlush = time;
            return true;
        }
    }
}
