using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
    /// at most its limit. Offline (GoOffline), saves write the local copy only, and Tick calls
    /// Reconnect at the retry delays until the server answers. Every public member except
    /// ServerSavedAt belongs to the simulation thread; the caller may set PlayToken, ServerSavedAt,
    /// Reconnect and the events and call GoOffline before it hands the coordinator to the host.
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
        /// <summary>The thread that first ran Tick, Changed, SaveNow or SaveNowAndWait; 0 before that.</summary>
        int ownerThread;
        /// <summary>SaveNow callbacks for the next save to start, and for the save in flight.</summary>
        List<Action<SaveStatus>> nowWaiters = new List<Action<SaveStatus>>();
        List<Action<SaveStatus>>? flightWaiters;

        // Offline, simulation thread only.
        bool offline;
        LocalSaveMeta? offlineMeta;
        double reconnectDue;
        int reconnectIndex;
        Task<ReconnectOutcome>? reconnecting;
        CancellationTokenSource? reconnectCancel;
        /// <summary>After ServerWins: no save at all until the host has loaded the server's tower.</summary>
        bool held;
        string? heldToken;
        DateTimeOffset? heldSavedAt;
        /// <summary>After ServerWins: the live tower being written to the conflict file, then the ServerWon to raise.</summary>
        Task? conflictWriting;
        TowerSource? wonSource;
        string? wonPath;
        /// <summary>Set by Pause: no new save or reconnect starts; finished ones are still taken in.</summary>
        bool paused;
        /// <summary>Stale or Unauthenticated that came while paused: raised by Resume, dropped by Retire.</summary>
        bool heldStale;
        bool heldUnauthenticated;
        /// <summary>Set by EndSession (logout): nothing uploads and no reconnect result is used; the quit save still writes the local copy.</summary>
        bool ended;

        /// <summary>Set by Retire: this session saves nothing more, not even locally. The worker reads it.</summary>
        volatile bool retired;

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
            scheduler.Stale += () => RaiseOrHold(stale: true);
            scheduler.Unauthenticated += () => RaiseOrHold(stale: false);
        }

        /// <summary>
        /// Called on the save worker while offline, at the retry delays, with the meta of the local
        /// copy the session started from. TowerBootstrap sets it to StartFlow.ReconnectAsync.
        /// </summary>
        public Func<LocalSaveMeta, CancellationToken, Task<ReconnectOutcome>>? Reconnect;

        /// <summary>
        /// Raised on the simulation thread when a reconnect found a newer server save: the source of
        /// that save and the path the local copy was kept at. The handler replaces the tower with
        /// SimHost.Replace(source); once it is loaded the coordinator saves it with the new play token.
        /// </summary>
        public event Action<TowerSource, string>? ServerWon;

        /// <summary>Raised on the simulation thread when the play token was taken over. Saving has stopped.</summary>
        public event Action? Stale;

        /// <summary>Raised on the simulation thread when the server no longer accepts the session. Saving has stopped.</summary>
        public event Action? Unauthenticated;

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

        /// <summary>
        /// True while a reconnect, an upload or a conflict file write runs. Those may rename or write
        /// files in this session's folder, so a new start waits for them before it reads that folder.
        /// An upload counts until it marked the local copy uploaded or ended without it.
        /// </summary>
        internal bool NetworkBusy =>
            (reconnecting != null && !reconnecting.IsCompleted)
            || (current != null && !current.IsCompleted)
            || (conflictWriting != null && !conflictWriting.IsCompleted);

        /// <summary>
        /// Simulation thread: the meta GoOffline takes when this session has to get a new play token
        /// (SimHost.SendSavesOffline). Offline, the meta it plays from; online, one based on the latest
        /// server save this session knows of. Null once the session ended, was retired or waits for
        /// the server's tower.
        /// </summary>
        internal LocalSaveMeta? CurrentLocalMeta
        {
            get
            {
                Own();
                if (retired || ended || held) return null;
                if (offline) return offlineMeta?.Copy();
                return new LocalSaveMeta { Step = -1, SavedLocalAt = WallClock(), BasedOnServerSavedAt = ServerSavedAt, Uploaded = false };
            }
        }

        /// <summary>Simulation thread: no new save or reconnect starts until Resume. Finished ones are still taken in.</summary>
        internal void Pause()
        {
            Own();
            paused = true;
        }

        /// <summary>
        /// Simulation thread: undoes Pause. A Stale or Unauthenticated that came while paused is
        /// raised now, since this session goes on.
        /// </summary>
        internal void Resume()
        {
            Own();
            paused = false;
            if (retired) return;
            var stale = heldStale;
            var unauthenticated = heldUnauthenticated;
            heldStale = false;
            heldUnauthenticated = false;
            if (stale) RaiseStale();
            if (unauthenticated) RaiseUnauthenticated();
        }

        /// <summary>Simulation thread: cancels a running reconnect (a new start stopped waiting for it).</summary>
        internal void CancelReconnect()
        {
            Own();
            reconnectCancel?.Cancel();
        }

        /// <summary>
        /// Simulation thread, on logout: nothing more is uploaded, a save or reconnect in flight is
        /// cancelled and its result is not used. Unlike Retire, the quit save still writes the
        /// local copy (not uploaded) for the user who was logged in.
        /// </summary>
        internal void EndSession()
        {
            Own();
            ended = true;
            scheduler.Stop();
            currentCancel?.Cancel();
            reconnectCancel?.Cancel();
            NotifyWaiters();
        }

        public SaveStatus Status
        {
            get
            {
                if (scheduler.Dead) return lastOutcome == UploadOutcome.Unauthenticated ? SaveStatus.LoggedOut : SaveStatus.Stopped;
                if (offline || held) return SaveStatus.Offline;
                if (scheduler.InFlight) return SaveStatus.Saving;
                if (scheduler.Failing || lastOutcome == UploadOutcome.Rejected) return SaveStatus.Failing;
                return lastOutcome == UploadOutcome.Saved ? SaveStatus.Saved : SaveStatus.Idle;
            }
        }

        /// <summary>
        /// The server could not be reached at start: the session plays the local copy described by
        /// meta. Saves write the local copy only, based on meta's server savedAt, and Tick calls
        /// Reconnect at the retry delays from now.
        /// </summary>
        public void GoOffline(LocalSaveMeta meta)
        {
            if (meta == null) throw new ArgumentNullException(nameof(meta));
            CheckThread();
            offline = true;
            offlineMeta = meta.Copy();
            playToken = null;
            ServerSavedAt = meta.BasedOnServerSavedAt;
            reconnectIndex = 0;
            reconnectDue = scheduler.Clock.NowMs + SaveScheduler.RetryDelaysMs[0];
        }

        /// <summary>Between two steps: takes in finished uploads, handles a reconnect and starts a save when one is due.</summary>
        public void Tick(TowerState state, double? realMoney)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            Own();
            if (retired) return;
            if (held)
            {
                FinishServerWon();
                return;
            }
            scheduler.Start();
            lastRealMoney = realMoney;
            Drain();
            if (offline) TickOffline(state);
            if (retired || held || paused || reconnecting != null) return;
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
        /// A save at the next Tick, or right after the one in flight. onFinished runs on the simulation
        /// thread with the status once that save has ended, or at once when this session saves nothing.
        /// </summary>
        public void SaveNow(Action<SaveStatus>? onFinished = null)
        {
            Own();
            if (retired || held || scheduler.Dead)
            {
                Notify(onFinished);
                return;
            }
            scheduler.Start();
            scheduler.SaveNow();
            if (onFinished != null) nowWaiters.Add(onFinished);
        }

        /// <summary>
        /// Simulation thread, when SimHost replaced the tower and kept this coordinator. After a
        /// ServerWins it takes the server's play token and savedAt, so the server's tower is what it
        /// saves from now on. Otherwise it does nothing.
        /// </summary>
        internal void TowerReplaced()
        {
            Own();
            if (!held) return;
            held = false;
            playToken = heldToken;
            ServerSavedAt = heldSavedAt;
            heldToken = null;
            log.Info("Saving the server's tower with the new play token");
        }

        /// <summary>
        /// Simulation thread, when SimHost gives the tower another coordinator (or none): this
        /// session saves nothing more, locally or to the server, and an upload in flight is cancelled.
        /// </summary>
        internal void Retire()
        {
            retired = true;
            heldStale = false;
            heldUnauthenticated = false;
            scheduler.Stop();
            currentCancel?.Cancel();
            reconnectCancel?.Cancel();
            NotifyWaiters();
        }

        /// <summary>
        /// The quit save. First writes the newest state to the local copy, here on the simulation
        /// thread, so it is kept whatever the network does; this happens even when saving to the
        /// server has stopped (Stale, Unauthenticated) or the session is offline, which then end
        /// there. Then cancels a save in flight, waits for it at most CancelWait, and uploads the
        /// newest state in the time that is left. When the limit passes, the upload is cancelled.
        /// Never two uploads at once.
        /// </summary>
        public void SaveNowAndWait(TowerState state, TimeSpan limit)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var watch = Stopwatch.StartNew();
            Own();
            if (retired || held) return;
            scheduler.Start();
            Drain();
            // A reconnect may rename the local copy: it is cancelled, and the local write below waits
            // for it (at most CancelWait) so that a late rename cannot move the quit copy away.
            if (reconnecting != null)
            {
                reconnectCancel?.Cancel();
                var left = limit - watch.Elapsed;
                if (!Wait(reconnecting, left < CancelWait ? left : CancelWait))
                {
                    log.Warning("The quit save did not wait longer for the reconnect; it writes the local copy now");
                }
            }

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

            if (scheduler.Dead || offline || PlayToken == null)
            {
                log.Info("The quit save kept the tower in the local copy only (" + Status + ")");
                return;
            }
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
            var cancel = new CancellationTokenSource();
            var remaining = limit - watch.Elapsed;
            cancel.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
            // Read here: once the wait below gives up, the upload may outlive this method.
            var ct = cancel.Token;
            var token = PlayToken;
            var upload = current = Task.Run(() => UploadAsync(Task.FromResult(bytes), sequence, meta, localWritten, token, ct));
            if (!Wait(upload, limit - watch.Elapsed))
            {
                // Not disposed: the upload still holds the token and ends on its own.
                cancel.Cancel();
                log.Warning("The quit save did not finish within " + limit.TotalSeconds + " s; the local copy holds the state");
                return;
            }
            cancel.Dispose();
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
                NotifyFlight();
            }
            if (scheduler.Dead) NotifyWaiters();
        }

        /// <summary>Offline: takes in a finished reconnect, or starts one when its delay has passed and no save is in flight.</summary>
        void TickOffline(TowerState state)
        {
            var now = scheduler.Clock.NowMs;
            if (reconnecting != null)
            {
                if (!reconnecting.IsCompleted) return;
                var task = reconnecting;
                reconnecting = null;
                reconnectCancel?.Dispose();
                reconnectCancel = null;
                ReconnectOutcome? outcome = null;
                if (task.Status == TaskStatus.RanToCompletion) outcome = task.Result;
                else log.Warning("The reconnect failed: " + (task.Exception?.GetBaseException().Message ?? "cancelled"));
                if (ended) return;
                Reconnected(outcome, now, state);
                return;
            }
            var reconnect = Reconnect;
            if (paused || reconnect == null || scheduler.InFlight || scheduler.Dead || now < reconnectDue) return;
            var meta = offlineMeta!.Copy();
            var cancel = reconnectCancel = new CancellationTokenSource();
            var ct = cancel.Token;
            reconnecting = Task.Run(() => reconnect(meta, ct));
        }

        void Reconnected(ReconnectOutcome? outcome, double now, TowerState state)
        {
            switch (outcome)
            {
                case ReconnectOutcome.UploadLocal upload:
                    offline = false;
                    offlineMeta = null;
                    playToken = upload.PlayToken;
                    log.Info("Back online: uploading the tower");
                    scheduler.SaveNow();
                    return;
                case ReconnectOutcome.ServerWins wins:
                    offline = false;
                    offlineMeta = null;
                    held = true;
                    heldToken = wins.PlayToken;
                    heldSavedAt = wins.ServerSavedAt;
                    wonSource = wins.FromServer;
                    wonPath = wins.ConflictPath;
                    WriteConflict(state, wins.ConflictPath);
                    FinishServerWon();
                    return;
                case ReconnectOutcome.Failed failed when failed.Status == ApiStatus.NotLoggedIn:
                    log.Warning("The server no longer accepts the session; saving stopped");
                    lastOutcome = UploadOutcome.Unauthenticated;
                    scheduler.Stop();
                    NotifyWaiters();
                    RaiseOrHold(stale: false);
                    return;
                default:
                    reconnectIndex = Math.Min(reconnectIndex + 1, SaveScheduler.RetryDelaysMs.Length - 1);
                    reconnectDue = now + SaveScheduler.RetryDelaysMs[reconnectIndex];
                    return;
            }
        }

        /// <summary>
        /// After ServerWins: the live tower is cloned here, then serialized and written to the
        /// conflict path on the worker, over the renamed local copy if there was one.
        /// </summary>
        void WriteConflict(TowerState state, string path)
        {
            TowerState clone;
            try
            {
                clone = SavePipeline.CloneForSave(state, lastRealMoney);
            }
            catch (Exception error)
            {
                log.Error("Could not clone the tower for the conflict file; only the renamed local copy (if any) is kept: " + error);
                return;
            }
            var store = local;
            var bytes = SavePipeline.SerializeAsync(clone, serializeOnWorker);
            conflictWriting = Task.Run(async () =>
            {
                try
                {
                    store.WriteConflict(path, await bytes.ConfigureAwait(false));
                }
                catch (Exception error)
                {
                    log.Error("Could not write the live tower to the conflict file " + path + ": " + error.Message);
                }
            });
        }

        /// <summary>
        /// Raises ServerWon once the conflict file is written, unless paused. After a logout
        /// (EndSession) it drops the server's tower instead: the tower on screen stays, the conflict
        /// file is kept, and the quit save writes the local copy as for any ended session.
        /// </summary>
        void FinishServerWon()
        {
            if (wonSource == null) return;
            if (conflictWriting != null && !conflictWriting.IsCompleted) return;
            if (ended)
            {
                log.Warning("The session ended (logout) before the server's newer save was loaded; the tower stays and was kept as " + wonPath);
                conflictWriting = null;
                wonSource = null;
                wonPath = null;
                held = false;
                heldToken = null;
                heldSavedAt = null;
                return;
            }
            if (paused) return;
            conflictWriting = null;
            var source = wonSource;
            var path = wonPath!;
            wonSource = null;
            wonPath = null;
            log.Warning("Back online: the server had a newer save, which replaces the tower; this tower was kept as " + path);
            RaiseServerWon(source, path);
        }

        void Begin(TowerState state, double? realMoney)
        {
            if (nowWaiters.Count > 0)
            {
                flightWaiters = nowWaiters;
                nowWaiters = new List<Action<SaveStatus>>();
            }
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
                NotifyFlight();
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
            var ct = cancel.Token;
            current = Task.Run(() =>
            {
                var meta = new LocalSaveMeta { Step = step, SavedLocalAt = WallClock(), BasedOnServerSavedAt = ServerSavedAt, Uploaded = false };
                return UploadAsync(bytes, sequence, meta, null, token, ct);
            });
        }

        /// <summary>Writes the local copy unless a newer save already wrote one or the session was retired. Any thread.</summary>
        bool WriteLocal(long sequence, byte[] bytes, LocalSaveMeta meta)
        {
            lock (localGate)
            {
                if (retired || sequence <= localSequence) return false;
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
        /// its result), then the upload. Without a play token the local copy is the whole save, and
        /// it counts as Saved when it was written. Always queues one outcome.
        /// </summary>
        async Task UploadAsync(Task<byte[]> serialize, long sequence, LocalSaveMeta meta, bool? localWritten, string? token, CancellationToken ct)
        {
            var outcome = UploadOutcome.Failed;
            try
            {
                var bytes = await serialize.ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                var written = localWritten ?? WriteLocal(sequence, bytes, meta);
                if (token == null)
                {
                    outcome = written ? UploadOutcome.Saved : UploadOutcome.Failed;
                    return;
                }

                var (uploaded, savedAtFromPut) = await api.PutSaveWithTimeAsync(bytes, token, ct).ConfigureAwait(false);
                outcome = uploaded;
                if (outcome != UploadOutcome.Saved) return;

                var savedAt = meta.BasedOnServerSavedAt;
                if (savedAtFromPut != null)
                {
                    savedAt = savedAtFromPut;
                    ServerSavedAt = savedAt;
                }
                else
                {
                    // An older server answers 204 without savedAt: this reads the latest save of any device.
                    var latest = await api.LatestSavedAtAsync(ct).ConfigureAwait(false);
                    if (latest.IsOk)
                    {
                        savedAt = latest.Value;
                        ServerSavedAt = savedAt;
                    }
                    else
                    {
                        log.Warning("Saved, but could not read the server's savedAt (" + latest.Status + ")");
                    }
                }
                if (!written) return;
                var marked = meta.Copy();
                marked.Uploaded = true;
                marked.BasedOnServerSavedAt = savedAt;
                marked.Bytes = bytes.Length;
                MarkUploaded(sequence, marked);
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

        /// <summary>Tells the SaveNow callers of the save that just ended how it went.</summary>
        void NotifyFlight()
        {
            var waiters = flightWaiters;
            flightWaiters = null;
            if (waiters == null) return;
            foreach (var waiter in waiters) Notify(waiter);
        }

        /// <summary>Answers every SaveNow caller still waiting: saving has stopped.</summary>
        void NotifyWaiters()
        {
            NotifyFlight();
            var waiters = nowWaiters;
            nowWaiters = new List<Action<SaveStatus>>();
            foreach (var waiter in waiters) Notify(waiter);
        }

        void Notify(Action<SaveStatus>? waiter)
        {
            if (waiter == null) return;
            try
            {
                waiter(Status);
            }
            catch (Exception error)
            {
                log.Error("A SaveNow callback failed: " + error);
            }
        }

        void RaiseServerWon(TowerSource source, string path)
        {
            try
            {
                ServerWon?.Invoke(source, path);
            }
            catch (Exception error)
            {
                log.Error("A ServerWon handler failed: " + error);
            }
        }

        /// <summary>
        /// Raises Stale or Unauthenticated, unless this session was retired, or holds it while paused:
        /// the outcome may belong to a session a running start is about to replace.
        /// </summary>
        void RaiseOrHold(bool stale)
        {
            if (retired) return;
            if (paused)
            {
                if (stale) heldStale = true;
                else heldUnauthenticated = true;
                return;
            }
            if (stale) RaiseStale();
            else RaiseUnauthenticated();
        }

        void RaiseStale()
        {
            try
            {
                Stale?.Invoke();
            }
            catch (Exception error)
            {
                log.Error("A Stale handler failed: " + error);
            }
        }

        void RaiseUnauthenticated()
        {
            try
            {
                Unauthenticated?.Invoke();
            }
            catch (Exception error)
            {
                log.Error("An Unauthenticated handler failed: " + error);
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
