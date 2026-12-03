using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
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
    /// at most its limit. Every public member except ServerSavedAt belongs to the simulation thread.
    /// </summary>
    public sealed class SaveCoordinator
    {
        /// <summary>The longest the quit save waits for a cancelled upload before it to end.</summary>
        internal static readonly TimeSpan CancelWait = TimeSpan.FromMilliseconds(500);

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
        CancellationTokenSource? currentCancel;
        UploadOutcome? lastOutcome;
        double? lastRealMoney;
        string? playToken;
        long saveSequence;
        /// <summary>The thread that first ran Tick, Changed or SaveNowAndWait; 0 before that.</summary>
        int ownerThread;

        // The local copy's order, under localGate. A save writes the local copy only when it is newer
        // than the last one written, and marks it uploaded only while its own write is the one on disk.
        readonly object localGate = new object();
        long localSequence;
        long metaOwner = -1;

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

        /// <summary>
        /// The play token each upload sends, read when a save starts. Simulation thread only, like the
        /// rest of the coordinator: the main thread sets it through a host request. Debug builds
        /// throw when another thread sets it once the coordinator has run.
        /// </summary>
        public string? PlayToken
        {
            get => playToken;
            set
            {
                CheckThread();
                playToken = value;
            }
        }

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
                if (scheduler.Failing || lastOutcome == UploadOutcome.Rejected) return SaveStatus.Failing;
                return lastOutcome == UploadOutcome.Saved ? SaveStatus.Saved : SaveStatus.Idle;
            }
        }

        /// <summary>Between two steps: takes in finished uploads and starts a save when one is due.</summary>
        public void Tick(TowerState state, double? realMoney)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            Own();
            scheduler.Start();
            lastRealMoney = realMoney;
            Drain();
            if (scheduler.Tick()) Begin(state, realMoney);
        }

        /// <summary>A command was accepted: save in 5 s.</summary>
        public void Changed()
        {
            Own();
            scheduler.Start();
            scheduler.Changed();
        }

        /// <summary>
        /// The quit save. First writes the newest state to the local copy, here on the simulation
        /// thread, so it is kept whatever the network does. Then cancels a save in flight, waits for
        /// it at most CancelWait, and uploads the newest state in the time that is left. When the
        /// limit passes, the upload is cancelled. Never two uploads at once.
        /// </summary>
        public void SaveNowAndWait(TowerState state, TimeSpan limit)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var watch = Stopwatch.StartNew();
            Own();
            scheduler.Start();
            Drain();
            if (scheduler.Dead) return;

            byte[] bytes;
            double step;
            try
            {
                var clone = SavePipeline.CloneForSave(state, lastRealMoney);
                step = clone.Step;
                bytes = SavePipeline.SerializeAsync(clone, onWorker: false).GetAwaiter().GetResult();
            }
            catch (Exception error)
            {
                log.Error("The quit save could not serialize the tower: " + error);
                return;
            }
            var sequence = ++saveSequence;
            var meta = new LocalSaveMeta { Step = step, SavedLocalAt = WallClock(), BasedOnServerSavedAt = ServerSavedAt, Uploaded = false };
            var localWritten = WriteLocal(sequence, bytes, meta);

            if (scheduler.InFlight)
            {
                currentCancel?.Cancel();
                var left = limit - watch.Elapsed;
                if (!Wait(current, left < CancelWait ? left : CancelWait))
                {
                    log.Warning("The quit save skipped its upload: the save before it did not stop; the local copy holds the state");
                    return;
                }
                Drain();
                if (scheduler.Dead) return;
            }
            scheduler.SaveNow();
            if (!scheduler.Tick()) return;
            using (var cancel = new CancellationTokenSource())
            {
                var remaining = limit - watch.Elapsed;
                cancel.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
                var token = PlayToken;
                var upload = current = Task.Run(() => UploadAsync(Task.FromResult(bytes), sequence, meta, localWritten, token, cancel.Token));
                if (!Wait(upload, limit - watch.Elapsed))
                {
                    cancel.Cancel();
                    log.Warning("The quit save did not finish within " + limit.TotalSeconds + " s; the local copy holds the state");
                    return;
                }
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

        void Begin(TowerState state, double? realMoney)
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
                log.Warning("The save clone took " + LastCloneMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms, over the " + SavePipeline.CloneBudgetMs + " ms budget");
            }
            var sequence = ++saveSequence;
            var step = clone.Step;
            var token = PlayToken;
            var bytes = SavePipeline.SerializeAsync(clone, serializeOnWorker);
            // One upload in flight: the one before this has ended, so its source can go.
            currentCancel?.Dispose();
            var cancel = currentCancel = new CancellationTokenSource();
            current = Task.Run(() =>
            {
                var meta = new LocalSaveMeta { Step = step, SavedLocalAt = WallClock(), BasedOnServerSavedAt = ServerSavedAt, Uploaded = false };
                return UploadAsync(bytes, sequence, meta, null, token, cancel.Token);
            });
        }

        /// <summary>Writes the local copy unless a newer save already wrote one. Any thread.</summary>
        bool WriteLocal(long sequence, byte[] bytes, LocalSaveMeta meta)
        {
            lock (localGate)
            {
                if (sequence <= localSequence) return false;
                localSequence = sequence;
                metaOwner = -1;
                try
                {
                    local.Write(bytes, meta);
                    metaOwner = sequence;
                    return true;
                }
                catch (Exception error)
                {
                    log.Error("Could not write the local save copy: " + error.Message);
                    return false;
                }
            }
        }

        /// <summary>Marks the local copy uploaded while it is still this save's. Any thread.</summary>
        void MarkUploaded(long sequence, LocalSaveMeta meta)
        {
            lock (localGate)
            {
                if (metaOwner != sequence) return;
                try
                {
                    local.UpdateMeta(meta);
                }
                catch (Exception error)
                {
                    log.Error("Could not update the local save meta: " + error.Message);
                }
            }
        }

        /// <summary>
        /// Save worker: the local copy first, unless the caller already wrote it (localWritten is then
        /// its result), then the upload. Always queues one outcome.
        /// </summary>
        async Task UploadAsync(Task<byte[]> serialize, long sequence, LocalSaveMeta meta, bool? localWritten, string? token, CancellationToken ct)
        {
            var outcome = UploadOutcome.Failed;
            try
            {
                var bytes = await serialize.ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                var written = localWritten ?? WriteLocal(sequence, bytes, meta);
                if (token == null) return;

                outcome = await api.PutSaveAsync(bytes, token, ct).ConfigureAwait(false);
                if (outcome != UploadOutcome.Saved) return;

                // The PUT answers 204 without savedAt, so this reads the latest save of any device.
                var latest = await api.LatestSavedAtAsync(ct).ConfigureAwait(false);
                var savedAt = meta.BasedOnServerSavedAt;
                if (latest.IsOk)
                {
                    savedAt = latest.Value;
                    ServerSavedAt = savedAt;
                }
                else
                {
                    log.Warning("Saved, but could not read the server's savedAt (" + latest.Status + ")");
                }
                if (!written) return;
                var uploaded = meta.Copy();
                uploaded.Uploaded = true;
                uploaded.BasedOnServerSavedAt = savedAt;
                uploaded.Bytes = bytes.Length;
                MarkUploaded(sequence, uploaded);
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

        /// <summary>Records the simulation thread on first use.</summary>
        void Own()
        {
            if (ownerThread == 0) ownerThread = Environment.CurrentManagedThreadId;
        }

        [Conditional("DEBUG")]
        void CheckThread()
        {
            if (ownerThread != 0 && ownerThread != Environment.CurrentManagedThreadId)
            {
                throw new InvalidOperationException("SaveCoordinator.PlayToken belongs to the simulation thread");
            }
        }
    }
}
