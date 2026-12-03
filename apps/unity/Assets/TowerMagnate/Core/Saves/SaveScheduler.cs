using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// When to save: the port of apps/web/src/worker/saveScheduler.ts with a polled clock in place
    /// of timers. Tick is called often (the simulation thread calls it between steps) and answers
    /// true when a save should start now, at the soonest of three due times: autosave, change
    /// debounce and retry. One save is in flight at a time; its owner reports how it ended through
    /// Finished. A save that comes due meanwhile waits and runs right after it with the newest
    /// state. Stale and Unauthenticated stop the scheduler for good. Not thread-safe: one thread
    /// calls every method.
    /// </summary>
    public sealed class SaveScheduler
    {
        public const double AutosaveIntervalMs = 30000;
        public const double ChangeSaveDelayMs = 5000;
        public const double SaveFailingAfterMs = 120000;
        /// <summary>The delay after each failed save in a row; the last one repeats.</summary>
        public static readonly double[] RetryDelaysMs = { 5000, 15000, 30000, 60000 };

        readonly IMillisClock clock;
        double? autosaveDue;
        double? changeDue;
        double? retryDue;
        double? failingDue;
        /// <summary>SaveNow asked for a save at the next Tick.</summary>
        bool nowDue;
        int retryIndex;
        double lastSuccess;
        bool failing;
        bool inFlight;
        bool pending;
        bool started;
        bool dead;

        public SaveScheduler(IMillisClock clock)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>No save has succeeded for SaveFailingAfterMs.</summary>
        public bool Failing => failing;

        /// <summary>Stopped for good, by Stop, Stale or Unauthenticated.</summary>
        public bool Dead => dead;

        internal bool InFlight => inFlight;

        /// <summary>The clock the due times are read from. The coordinator times its reconnects with it.</summary>
        internal IMillisClock Clock => clock;

        /// <summary>True when any save or failing check is still due. False once stopped.</summary>
        internal bool HasDueTimes => nowDue || pending || autosaveDue != null || changeDue != null || retryDue != null || failingDue != null;

        /// <summary>Raised once, from Finished, when the play token was taken over. The scheduler has stopped.</summary>
        public event Action? Stale;

        /// <summary>Raised once, from Finished, when the server no longer accepts the session. The scheduler has stopped.</summary>
        public event Action? Unauthenticated;

        public void Start()
        {
            if (dead || started) return;
            started = true;
            var now = clock.NowMs;
            lastSuccess = now;
            autosaveDue = now + AutosaveIntervalMs;
        }

        public void Changed()
        {
            if (dead || !started) return;
            changeDue = clock.NowMs + ChangeSaveDelayMs;
        }

        /// <summary>A save at the next Tick, or right after the save in flight.</summary>
        public void SaveNow()
        {
            if (dead || !started) return;
            if (inFlight) pending = true;
            else nowDue = true;
        }

        /// <summary>Stops for good. A save in flight may still report; Finished then does nothing.</summary>
        public void Stop()
        {
            dead = true;
            autosaveDue = changeDue = retryDue = failingDue = null;
            nowDue = false;
            pending = false;
        }

        /// <summary>True when a save should start now; the caller then owns it until Finished.</summary>
        public bool Tick()
        {
            if (dead || !started || inFlight) return false;
            var now = clock.NowMs;
            if (failingDue != null && now >= failingDue)
            {
                failingDue = null;
                failing = true;
            }
            if (!(nowDue || Reached(autosaveDue, now) || Reached(changeDue, now) || Reached(retryDue, now))) return false;
            inFlight = true;
            nowDue = false;
            autosaveDue = changeDue = retryDue = failingDue = null;
            return true;
        }

        /// <summary>How the save that Tick started ended.</summary>
        public void Finished(UploadOutcome outcome)
        {
            if (!inFlight) return;
            inFlight = false;
            if (dead) return;

            var now = clock.NowMs;
            switch (outcome)
            {
                case UploadOutcome.Stale:
                    Stop();
                    Notify(Stale);
                    return;
                case UploadOutcome.Unauthenticated:
                    Stop();
                    Notify(Unauthenticated);
                    return;
                case UploadOutcome.Saved:
                    retryIndex = 0;
                    lastSuccess = now;
                    autosaveDue = now + AutosaveIntervalMs;
                    failing = false;
                    break;
                case UploadOutcome.Rejected:
                    // The server refused this save (400, 413): the same bytes would be refused again,
                    // so it waits for the next autosave instead of the retry delays.
                    autosaveDue = now + AutosaveIntervalMs;
                    CheckFailing(now);
                    break;
                default:
                    var delay = RetryDelaysMs[Math.Min(retryIndex, RetryDelaysMs.Length - 1)];
                    retryIndex++;
                    retryDue = now + delay;
                    CheckFailing(now);
                    break;
            }
            if (pending)
            {
                pending = false;
                nowDue = true;
            }
        }

        void CheckFailing(double now)
        {
            if (failing) return;
            if (now - lastSuccess >= SaveFailingAfterMs) failing = true;
            else failingDue = lastSuccess + SaveFailingAfterMs;
        }

        static bool Reached(double? due, double now) => due != null && now >= due;

        // A throwing handler must not stop the scheduler.
        static void Notify(Action? handler)
        {
            if (handler == null) return;
            foreach (var single in handler.GetInvocationList())
            {
                try
                {
                    ((Action)single)();
                }
                catch
                {
                    // ignored
                }
            }
        }
    }
}
