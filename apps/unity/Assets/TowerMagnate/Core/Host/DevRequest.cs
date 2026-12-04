using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Core
{
    /// <summary>A developer action, applied on the simulation thread in order with commands and queries.</summary>
    public abstract class DevRequest
    {
        private protected DevRequest() { }

        internal abstract void Apply(DevContext context);

        /// <summary>
        /// Runs this many steps now, whatever the speed. The steps add to the host's step budget.
        /// Every step the host takes counts one off the budget, including steps the clock asked for,
        /// so at a running speed the tower is this many steps on from now as soon as possible, not
        /// this many steps past the clock. When the budget runs out the clock is reanchored at the
        /// current step, so it goes on from there without catching up. While stars are pending the
        /// budget waits.
        /// </summary>
        public static DevRequest RunSteps(int steps)
        {
            if (steps < 0) throw new ArgumentOutOfRangeException(nameof(steps));
            return new RunStepsRequest(steps);
        }

        /// <summary>Runs to the next time the clock shows this hour (0 to 24, decimals allowed). Dev towers only.</summary>
        public static DevRequest RunToHour(double hour)
        {
            if (!(hour >= 0 && hour < 24)) throw new ArgumentOutOfRangeException(nameof(hour));
            return new RunToHourRequest(hour);
        }

        public static DevRequest InfiniteMoney(bool on) => new InfiniteMoneyRequest(on);

        /// <summary>
        /// Draws the heat map of kind over the tower (HeatOverlay.Noise or Dirt), or none with
        /// HeatOverlay.Off. The simulation thread copies the map once per game minute while it is on.
        /// </summary>
        public static DevRequest HeatOverlay(byte kind)
        {
            if (kind > Core.HeatOverlay.Dirt) throw new ArgumentOutOfRangeException(nameof(kind));
            return new HeatOverlayRequest(kind);
        }

        /// <summary>
        /// The console's checker: on is the Hotel overlay, off is Normal, written to the same overlay
        /// kind SimHost.SetOverlay writes (a new layout version when it changes).
        /// </summary>
        public static DevRequest UnitChecker(bool on) => new OverlayRequest(on ? OverlayKind.Hotel : OverlayKind.Normal);

        /// <summary>Sets the host's overlay kind (SimHost.SetOverlay).</summary>
        internal static DevRequest Overlay(OverlayKind kind) => new OverlayRequest(kind);

        /// <summary>
        /// The gzip save of the tower, made on the simulation thread through SavePipeline (with the
        /// real money while infinite money is on). onBytes runs in DrainResults.
        /// </summary>
        public static DevRequest SaveToBytes(Action<byte[]> onBytes) =>
            new SaveToBytesRequest(onBytes ?? throw new ArgumentNullException(nameof(onBytes)));

        /// <summary>
        /// Times a save without keeping it: SavePipeline.CloneForSave on the simulation thread, then
        /// SavePipeline.SerializeAsync of the clone with the coordinator's SerializeOnWorker, so the
        /// gzip runs on the save worker as a real save's does. Nothing is uploaded or written.
        /// done runs in DrainResults. onFailed of Dev runs instead if the clone threw. If the gzip threw,
        /// the error is logged and done still runs, with GzipMs NaN (PerfReport writes it as null).
        /// </summary>
        public static DevRequest ProbeSave(Action<SaveTimings> done) =>
            new ProbeSaveRequest(done ?? throw new ArgumentNullException(nameof(done)));

        /// <summary>
        /// Opens a bomb threat or a fire now, as the daily roll would: an active bomb or fire ends
        /// first (Decisions.EndDisaster), then the engine draws the unit and opens the decision, with
        /// its events and news. opened gets false when no unit can take it. Dev towers only.
        /// </summary>
        public static DevRequest OpenEvent(string kind, Action<bool> opened)
        {
            if (kind != "bomb" && kind != "fire") throw new ArgumentException("kind is bomb or fire", nameof(kind));
            return new OpenEventRequest(kind, opened ?? throw new ArgumentNullException(nameof(opened)));
        }

        sealed class OpenEventRequest : DevRequest
        {
            readonly string kind;
            readonly Action<bool> opened;

            public OpenEventRequest(string kind, Action<bool> opened)
            {
                this.kind = kind;
                this.opened = opened;
            }

            internal override void Apply(DevContext context)
            {
                if (!context.IsDevTower)
                {
                    context.Log.Warning("OpenEvent is for dev towers only; ignored");
                    context.Answer(() => opened(false));
                    return;
                }
                var state = context.State;
                var step = new StepContext(state, context.Events);
                foreach (var active in state.ActiveEvents.ToArray())
                {
                    if (active.Kind == "bomb" || active.Kind == "fire") Decisions.EndDisaster(step, active.Id);
                }
                var done = kind == "bomb" ? Bomb.OpenRandomBombThreat(step) != null : Fire.OpenRandomFire(step) != null;
                context.TopUpMoney();
                context.Answer(() => opened(done));
            }
        }

        sealed class RunStepsRequest : DevRequest
        {
            readonly int steps;

            public RunStepsRequest(int steps)
            {
                this.steps = steps;
            }

            internal override void Apply(DevContext context) => context.StepBudget += steps;
        }

        sealed class RunToHourRequest : DevRequest
        {
            readonly double hour;

            public RunToHourRequest(double hour)
            {
                this.hour = hour;
            }

            internal override void Apply(DevContext context)
            {
                if (!context.IsDevTower)
                {
                    context.Log.Warning("RunToHour is for dev towers only; ignored");
                    return;
                }
                var step = context.State.Step;
                var stepsPerHour = Clock.StepsPerDay / 24;
                var target = Math.Floor(step / Clock.StepsPerDay) * Clock.StepsPerDay + Math.Round(hour * stepsPerHour);
                if (target <= step) target += Clock.StepsPerDay;
                context.StepBudget = (int)(target - step);
            }
        }

        sealed class SaveToBytesRequest : DevRequest
        {
            readonly Action<byte[]> onBytes;

            public SaveToBytesRequest(Action<byte[]> onBytes)
            {
                this.onBytes = onBytes;
            }

            internal override void Apply(DevContext context)
            {
                var clone = SavePipeline.CloneForSave(context.State, context.RealMoney);
                var bytes = SavePipeline.SerializeAsync(clone, onWorker: false).GetAwaiter().GetResult();
                context.Answer(() => onBytes(bytes));
            }
        }

        sealed class ProbeSaveRequest : DevRequest
        {
            readonly Action<SaveTimings> done;

            public ProbeSaveRequest(Action<SaveTimings> done)
            {
                this.done = done;
            }

            internal override void Apply(DevContext context)
            {
                var started = Stopwatch.GetTimestamp();
                var clone = SavePipeline.CloneForSave(context.State, context.RealMoney);
                var cloned = Stopwatch.GetTimestamp();
                var cloneMs = MillisBetween(started, cloned);
                // A failed gzip on the worker cannot reach Dev's onFailed, so it is logged and answers NaN.
                SavePipeline.SerializeAsync(clone, SavePipeline.SerializeOnWorker).ContinueWith(task =>
                {
                    var gzipMs = MillisBetween(cloned, Stopwatch.GetTimestamp());
                    if (task.IsFaulted)
                    {
                        context.Log.Error("ProbeSave: the gzip failed: " + task.Exception);
                        gzipMs = double.NaN;
                    }
                    var timings = new SaveTimings(cloneMs, gzipMs);
                    context.Answer(() => done(timings));
                }, TaskContinuationOptions.ExecuteSynchronously);
            }

            static double MillisBetween(long from, long to) => (to - from) * 1000.0 / Stopwatch.Frequency;
        }

        sealed class HeatOverlayRequest : DevRequest
        {
            readonly byte kind;

            public HeatOverlayRequest(byte kind)
            {
                this.kind = kind;
            }

            internal override void Apply(DevContext context) => context.HeatKind = kind;
        }

        sealed class OverlayRequest : DevRequest
        {
            readonly OverlayKind kind;

            public OverlayRequest(OverlayKind kind)
            {
                this.kind = kind;
            }

            internal override void Apply(DevContext context) => context.Overlay = kind;
        }

        sealed class InfiniteMoneyRequest : DevRequest
        {
            readonly bool on;

            public InfiniteMoneyRequest(bool on)
            {
                this.on = on;
            }

            internal override void Apply(DevContext context) => context.SetInfiniteMoney(on);
        }
    }
}
