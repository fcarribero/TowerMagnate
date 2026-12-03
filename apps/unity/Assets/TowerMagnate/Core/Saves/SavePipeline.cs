using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The one save path: SaveCoordinator, DevRequest.SaveToBytes and the save probe all go through
    /// it. The clone is taken on the simulation thread; the live state is never changed.
    /// </summary>
    public static class SavePipeline
    {
        /// <summary>The clone budget of the constraints, in milliseconds.</summary>
        public const double CloneBudgetMs = 10;

        /// <summary>
        /// Whether the coordinator serializes on the save worker. packages/engine-cs/README.md,
        /// "Threads", allows ToGzip of a clone off the simulation thread (Task 2).
        /// </summary>
        public const bool SerializeOnWorker = true;

        static long lastCloneTicks;

        /// <summary>How long the last CloneForSave took, in milliseconds.</summary>
        public static double LastCloneMs => Interlocked.Read(ref lastCloneTicks) * 1000.0 / Stopwatch.Frequency;

        /// <summary>
        /// Simulation thread. A copy of the state to save. With infinite money on, realMoney is the
        /// money the tower really has, and it replaces the shown money in the copy only.
        /// </summary>
        public static TowerState CloneForSave(TowerState state, double? realMoney)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var started = Stopwatch.GetTimestamp();
            var clone = state.Clone();
            if (realMoney != null) clone.Money = realMoney.Value;
            Interlocked.Exchange(ref lastCloneTicks, Stopwatch.GetTimestamp() - started);
            return clone;
        }

        /// <summary>
        /// The gzip save of a clone. onWorker runs ToGzip in Task.Run (packages/engine-cs/README.md,
        /// "Threads", allows it for a clone); otherwise it runs here, on the calling simulation thread,
        /// and the task is already complete.
        /// </summary>
        public static Task<byte[]> SerializeAsync(TowerState clone, bool onWorker)
        {
            if (clone == null) throw new ArgumentNullException(nameof(clone));
            if (onWorker) return Task.Run(() => EngineApi.ToGzip(clone));
            try
            {
                return Task.FromResult(EngineApi.ToGzip(clone));
            }
            catch (Exception error)
            {
                return Task.FromException<byte[]>(error);
            }
        }
    }
}
