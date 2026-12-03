using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Saves one server session: the scheduler says when, the simulation thread clones the state
    /// between steps, and the save worker serializes the clone (when serializeOnWorker), writes the
    /// local copy and uploads it. Outcomes come back through a queue that Tick drains, so the
    /// simulation thread never waits on the network; only SaveNowAndWait, on quit, blocks, and for
    /// at most its limit. Every public method except ServerSavedAt belongs to the simulation thread.
    /// </summary>
    public sealed class SaveCoordinator
    {
        readonly SaveScheduler scheduler;
        readonly TowerApi api;
        readonly LocalSaveStore local;
        readonly bool serializeOnWorker;
        readonly ILog log;
        readonly ConcurrentQueue<UploadOutcome> finished = new ConcurrentQueue<UploadOutcome>();
        readonly object serverGate = new object();
        DateTimeOffset? serverSavedAt;

        // Simulation thread only.
        Task? current;
        UploadOutcome? lastOutcome;
        double? lastRealMoney;

        /// <summary>Test hook: the wall clock for the local copy's SavedLocalAt.</summary>
        internal Func<DateTimeOffset> WallClock = () => DateTimeOffset.UtcNow;

        public SaveCoordinator(SaveScheduler scheduler, TowerApi api, LocalSaveStore local, bool serializeOnWorker, ILog log)
        {
            this.scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            this.api = api ?? throw new ArgumentNullException(nameof(api));
            this.local = local ?? throw new ArgumentNullException(nameof(local));
            this.serializeOnWorker = serializeOnWorker;
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>The play token each upload sends. Read when a save starts.</summary>
        public string? PlayToken { get; set; }

        /// <summary>True while there is no play token: saves write the local copy and skip the upload.</summary>
        public bool LocalOnly => PlayToken == null;

        /// <summary>
        /// The server's savedAt of the latest save this session knows of: the local copy records it as
        /// the save it is based on. The worker updates it after each upload; any thread may read it.
        /// </summary>
        public DateTimeOffset? ServerSavedAt
        {
            get { lock (serverGate) return serverSavedAt; }
            set { lock (serverGate) serverSavedAt = value; }
        }

        /// <summary>How long the last clone took on the simulation thread, in milliseconds.</summary>
        public double LastCloneMs { get; private set; }

        internal bool InFlight => scheduler.InFlight;

        public SaveStatus Status
        {
            get
            {
                if (scheduler.Dead) return lastOutcome == UploadOutcome.Unauthenticated ? SaveStatus.LoggedOut : SaveStatus.Stopped;
                if (scheduler.InFlight) return SaveStatus.Saving;
                if (scheduler.Failing) return SaveStatus.Failing;
                return lastOutcome == UploadOutcome.Saved ? SaveStatus.Saved : SaveStatus.Idle;
            }
        }

        /// <summary>Between two steps: takes in finished uploads and starts a save when one is due.</summary>
        public void Tick(TowerState state, double? realMoney)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            scheduler.Start();
            lastRealMoney = realMoney;
            Drain();
            if (scheduler.Tick()) Begin(state, realMoney, CancellationToken.None);
        }

        /// <summary>A command was accepted: save in 5 s.</summary>
        public void Changed()
        {
            scheduler.Start();
            scheduler.Changed();
        }

        /// <summary>
        /// The quit save: waits for a save in flight, then saves the state now and waits for that
        /// upload. Gives up when the limit has passed, cancelling the request; the local copy is
        /// written before the upload, so it holds the state either way.
        /// </summary>
        public void SaveNowAndWait(TowerState state, TimeSpan limit)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var watch = Stopwatch.StartNew();
            scheduler.Start();
            Drain();
            if (scheduler.Dead) return;
            if (scheduler.InFlight)
            {
                if (!Wait(current, limit - watch.Elapsed))
                {
                    log.Warning("The quit save gave up after " + limit.TotalSeconds + " s: the save before it had not finished");
                    return;
                }
                Drain();
                if (scheduler.Dead) return;
            }
            scheduler.SaveNow();
            if (!scheduler.Tick()) return;
            var cancel = new CancellationTokenSource();
            var remaining = limit - watch.Elapsed;
            cancel.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
            // The source is not disposed: the worker may still read its token after the give-up.
            Begin(state, lastRealMoney, cancel.Token);
            if (!Wait(current, limit - watch.Elapsed))
            {
                cancel.Cancel();
                log.Warning("The quit save did not finish within " + limit.TotalSeconds + " s; the local copy holds the state");
                return;
            }
            Drain();
            log.Info("The quit save ended: " + lastOutcome);
        }

        static bool Wait(Task? task, TimeSpan time)
        {
            if (task == null) return true;
            try
            {
                return task.Wait(time > TimeSpan.Zero ? time : TimeSpan.Zero);
            }
            catch (AggregateException)
            {
                return true;
            }
        }

        void Drain()
        {
            while (finished.TryDequeue(out var outcome))
            {
                lastOutcome = outcome;
                switch (outcome)
                {
                    case UploadOutcome.Rejected:
                        log.Error("The server rejected the save; it is kept in the local copy and tried again at the next autosave");
                        break;
                    case UploadOutcome.Stale:
                        log.Warning("The play token was taken over by another session; saving stopped");
                        break;
                    case UploadOutcome.Unauthenticated:
                        log.Warning("The server no longer accepts the session; saving stopped");
                        break;
                }
                scheduler.Finished(outcome);
            }
        }

        void Begin(TowerState state, double? realMoney, CancellationToken ct)
        {
            TowerState clone;
            try
            {
                clone = SavePipeline.CloneForSave(state, realMoney);
            }
            catch (Exception error)
            {
                log.Error("Could not clone the tower for a save: " + error);
                lastOutcome = UploadOutcome.Failed;
                scheduler.Finished(UploadOutcome.Failed);
                return;
            }
            LastCloneMs = SavePipeline.LastCloneMs;
            if (LastCloneMs > SavePipeline.CloneBudgetMs)
            {
                log.Warning("The save clone took " + LastCloneMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms, over the " + SavePipeline.CloneBudgetMs + " ms budget");
            }
            var step = clone.Step;
            var token = PlayToken;
            var bytes = SavePipeline.SerializeAsync(clone, serializeOnWorker);
            current = Task.Run(() => UploadAsync(bytes, step, token, ct));
        }

        /// <summary>Save worker: the local copy first, then the upload. Always queues one outcome.</summary>
        async Task UploadAsync(Task<byte[]> serialize, double step, string? token, CancellationToken ct)
        {
            var outcome = UploadOutcome.Failed;
            try
            {
                var bytes = await serialize.ConfigureAwait(false);
                var basedOn = ServerSavedAt;
                var meta = new LocalSaveMeta { Step = step, SavedLocalAt = WallClock(), BasedOnServerSavedAt = basedOn, Uploaded = false };
                var localWritten = false;
                try
                {
                    local.Write(bytes, meta);
                    localWritten = true;
                }
                catch (Exception error) when (!(error is OperationCanceledException))
                {
                    log.Error("Could not write the local save copy: " + error.Message);
                }
                if (token == null) return;

                outcome = await api.PutSaveAsync(bytes, token, ct).ConfigureAwait(false);
                if (outcome != UploadOutcome.Saved) return;

                // The PUT answers 204 without savedAt, so this reads the latest save of any device.
                var latest = await api.LatestSavedAtAsync(ct).ConfigureAwait(false);
                var savedAt = basedOn;
                if (latest.IsOk)
                {
                    savedAt = latest.Value;
                    ServerSavedAt = savedAt;
                }
                else
                {
                    log.Warning("Saved, but could not read the server's savedAt (" + latest.Status + ")");
                }
                if (!localWritten) return;
                meta.Uploaded = true;
                meta.BasedOnServerSavedAt = savedAt;
                meta.Bytes = bytes.Length;
                try
                {
                    local.UpdateMeta(meta);
                }
                catch (Exception error)
                {
                    log.Error("Could not update the local save meta: " + error.Message);
                }
            }
            catch (OperationCanceledException)
            {
                outcome = UploadOutcome.Failed;
            }
            catch (Exception error)
            {
                log.Error("The save failed: " + error);
                outcome = UploadOutcome.Failed;
            }
            finally
            {
                finished.Enqueue(outcome);
            }
        }
    }
}
