using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EngineClock = TowerMagnate.Engine.Clock;
using TowerEngine = TowerMagnate.Engine.Engine;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Runs one tower on its own thread ("TowerMagnate.Sim"). That thread owns the TowerState and
    /// is the only caller of the engine. The main thread talks to it through two queues: commands,
    /// speed changes, queries, dev requests and replacements go in, in order; results, answers and
    /// events come back and run on the main thread in DrainResults. Frames go out through a triple
    /// buffer. Neither thread waits for the other, except Shutdown on quit.
    /// </summary>
    /// <remarks>
    /// Every Submit and SubmitJson callback runs exactly once, and every Ask and Dev either answers
    /// or calls its onFailed: a request the host cannot run is rejected with a HostErrors code
    /// (no tower, host failed, host stopped) instead of being dropped. After Shutdown, requests are
    /// answered at once with HOST_STOPPED through DrainResults. After Dispose, every request method
    /// throws ObjectDisposedException; TryTakeFrame, DrainResults, Shutdown and Dispose stay safe.
    /// </remarks>
    public sealed class SimHost : IDisposable
    {
        /// <summary>The quit-save limit of the constraints, used by Dispose when Shutdown was not called.</summary>
        public static readonly TimeSpan QuitSaveLimit = TimeSpan.FromSeconds(5);

        enum InboundKind
        {
            Command,
            CommandJson,
            CommandAt,
            Speed,
            Query,
            Dev,
            Replace,
            Freeze,
            SaveNow,
            StopSaving,
            RetireSaves,
            PauseSaves,
            ResumeSaves,
            SendSavesOffline,
            CancelReconnect,
            Watch,
            Unwatch,
        }

        readonly struct Inbound
        {
            public readonly InboundKind Kind;
            public readonly string Id;
            public readonly Command? Command;
            public readonly string? Json;
            public readonly Action<CommandResult>? OnResult;
            public readonly double Value;
            public readonly Action<TowerState>? Query;
            public readonly DevRequest? Dev;
            public readonly TowerSource? Source;
            public readonly Action<string>? OnFailed;
            /// <summary>Replace only: true to give the tower Saves in place of the current coordinator.</summary>
            public readonly bool SwapSaves;
            public readonly SaveCoordinator? Saves;
            public readonly Action<SaveStatus>? OnSaved;
            public readonly Action? OnIdle;

            public Inbound(InboundKind kind, string id = "", Command? command = null, string? json = null,
                Action<CommandResult>? onResult = null, double value = 0, Action<TowerState>? query = null,
                DevRequest? dev = null, TowerSource? source = null, Action<string>? onFailed = null,
                bool swapSaves = false, SaveCoordinator? saves = null, Action<SaveStatus>? onSaved = null,
                Action? onIdle = null)
            {
                OnIdle = onIdle;
                Kind = kind;
                Id = id;
                Command = command;
                Json = json;
                OnResult = onResult;
                Value = value;
                Query = query;
                Dev = dev;
                Source = source;
                OnFailed = onFailed;
                SwapSaves = swapSaves;
                Saves = saves;
                OnSaved = onSaved;
            }
        }

        /// <summary>One item for DrainResults: a command result, an engine event or a callback.</summary>
        readonly struct Outbound
        {
            public readonly Action<CommandResult>? OnResult;
            public readonly CommandResult? Result;
            public readonly EngineEvent? Event;
            public readonly Action? Callback;
            /// <summary>For an event: the TowerEpoch of the tower that raised it.</summary>
            public readonly int Epoch;

            public Outbound(Action<CommandResult>? onResult, CommandResult? result, EngineEvent? engineEvent, Action? callback, int epoch = 0)
            {
                OnResult = onResult;
                Result = result;
                Event = engineEvent;
                Callback = callback;
                Epoch = epoch;
            }
        }

        /// <summary>A command waiting for the next engine call, or one already rejected before it (bad JSON).</summary>
        readonly struct PendingCommand
        {
            public readonly QueuedCommand Queued;
            public readonly Action<CommandResult>? OnResult;
            public readonly CommandResult? Rejected;

            public PendingCommand(QueuedCommand queued, Action<CommandResult>? onResult, CommandResult? rejected)
            {
                Queued = queued;
                OnResult = onResult;
                Rejected = rejected;
            }
        }

        readonly SimHostOptions options;
        readonly ILog log;
        readonly GameClock clock;
        readonly TripleBuffer<RenderFrame> buffer;
        readonly ConcurrentQueue<Inbound> inbound = new ConcurrentQueue<Inbound>();
        readonly ConcurrentQueue<Outbound> outbound = new ConcurrentQueue<Outbound>();
        readonly ManualResetEventSlim wake = new ManualResetEventSlim(false);
        readonly object lifecycle = new object();
        int nextCommandId;
        Thread? thread;
        TowerSource? startSource;
        volatile bool stopping;
        /// <summary>1 while the simulation thread waits for a take to publish. Interlocked on both sides.</summary>
        int publishWanted;
        int requestedSpeed;
        int replaceCount;
        /// <summary>Replaces with a new coordinator that are queued and not yet handled. Under lifecycle.</summary>
        int pendingSwaps;
        volatile bool frozen;
        bool shutDown;
        bool disposed;
        TimeSpan quitSaveLimit;
        /// <summary>Written by the simulation thread only.</summary>
        volatile HostPhase phase = HostPhase.Empty;
        /// <summary>PauseSaves callbacks not answered yet. Simulation thread only.</summary>
        readonly List<Action> idleWaiters = new List<Action>();

        // Simulation thread only.
        readonly StepStats stats = new StepStats();
        // SimHostOptions.MeasureAllocations: the heap growth of the last Engine.Step (-1 when a collection ran
        // in it) and the running totals published in RenderFrame.
        long stepHeapGrowth;
        long allocSteps;
        long engineAllocBytes;
        long simAllocBytes;
        long refreshHeapGrowth;
        long publishHeapGrowth;
        long refreshAllocBytes;
        long publishAllocBytes;
        readonly DevContext dev;
        readonly List<PendingCommand> pending = new List<PendingCommand>();
        int pendingAnswered;
        readonly List<QueuedCommand> engineCommands = new List<QueuedCommand>();
        readonly List<KeyValuePair<double, QueuedCommand>> scheduled = new List<KeyValuePair<double, QueuedCommand>>();
        readonly List<AppliedCommand> commandLog = new List<AppliedCommand>();
        TowerEngine? engine;
        TowerState? state;
        TransportGraph? graph;
        bool localOnly;
        bool held;
        bool dirty = true;
        double target;
        int towerEpoch;
        long sequence;
        double lastPublishedStep;
        int population;
        double populationStep = double.NaN;
        /// <summary>Steps between two counts of the published population (one game minute is 6 steps).</summary>
        const int PopulationSteps = 6;
        readonly UnitStateTracker unitState = new UnitStateTracker();
        readonly List<string> refreshedIds = new List<string>();
        LayoutSnapshot? layout;
        int layoutVersion;
        int unitStateVersion;
        bool layoutDirty = true;
        /// <summary>The chunks of the drawn tower, kept across towers; made in the constructor.</summary>
        readonly ChunkRefresher chunkRefresher;
        /// <summary>The heat map of the dev overlay, worked out once per game minute while it is on; null until it first is.</summary>
        byte[]? heatGrid;
        int heatVersion;
        byte heatKind;
        double heatStep = double.NaN;
        /// <summary>
        /// The server session's saves, or null. Used only while the tower is not local-only. Set
        /// before the thread starts, then only by the simulation thread (Replace with saves).
        /// </summary>
        SaveCoordinator? saves;
        SaveStatus publishedSave;
        /// <summary>The looks of the drawn people; null without an atlas catalog, and then frames carry no people.</summary>
        readonly LookTable? looks;
        /// <summary>The frame last handed to the main thread, which the next people fill merges against. Read only.</summary>
        RenderFrame? lastPublishedFrame;
        readonly PeopleRefill peopleRefill;
        /// <summary>The fires and the wedding of the state, read at each people fill. Simulation thread only.</summary>
        readonly EventViews eventViews = new EventViews();
        /// <summary>Fills the UI state blocks of each published frame. Simulation thread only.</summary>
        readonly UiStateRefresher uiRefresher = new UiStateRefresher();
        /// <summary>
        /// Set by a command result, an engine event that may change a UI block or a new tower; the next
        /// publish refreshes the UI blocks at once and clears it.
        /// </summary>
        bool uiChanged = true;

        public SimHost(SimHostOptions options)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            log = options.Log ?? throw new ArgumentException("SimHostOptions.Log is required", nameof(options));
            if (options.Ticks == null) throw new ArgumentException("SimHostOptions.Ticks is required", nameof(options));
            clock = new GameClock(options.Ticks, options.InitialSpeed);
            chunkRefresher = new ChunkRefresher(options.Ticks);
            if (options.Catalog != null) looks = new LookTable(options.Catalog);
            peopleRefill = new PeopleRefill(options.Ticks.TicksPerSecond);
            saves = options.Saves;
            requestedSpeed = options.InitialSpeed;
            buffer = new TripleBuffer<RenderFrame>(new RenderFrame(), new RenderFrame(), new RenderFrame());
            dev = new DevContext(log, callback => outbound.Enqueue(new Outbound(null, null, null, callback)));
        }

        /// <summary>
        /// The clock, for the main thread's render clock (Task 22). The main thread reads only
        /// Anchor, NominalStep and StepsPerSecond; SetSpeed, Hold and TargetStep belong to the
        /// simulation thread. Change the speed with SimHost.SetSpeed.
        /// </summary>
        public GameClock Clock => clock;

        public ITickSource Ticks => options.Ticks;

        /// <summary>
        /// The speed last set, once the simulation thread took it. It stays the same while a tower
        /// loads or after a load failed, though the clock itself stands still then.
        /// </summary>
        public int Speed => Volatile.Read(ref requestedSpeed);

        /// <summary>
        /// Raised by DrainResults on the main thread for every engine event, in order, with the TowerEpoch
        /// of the tower that raised it. Events of a tower raised just before a Replace can come after the
        /// new tower's first frame was taken.
        /// </summary>
        public event Action<EngineEvent, int>? EventRaised;

        /// <summary>
        /// Raised by DrainResults on the main thread for every command sent through Submit or SubmitJson,
        /// right before its own onResult callback. A SubmitJson command that does not parse is not raised.
        /// </summary>
        public event Action<Command, CommandResult>? CommandResolved;

        /// <summary>Test hook: runs on the simulation thread after every one-step engine call. Set before Start.</summary>
        internal Action<TowerState>? AfterStep;

        /// <summary>
        /// The host's phase now: the one phase signal the main thread may read outside frames. The
        /// simulation thread sets it before and after every load, so it shows Loading even when the
        /// Loading frame could not be published because the last frame was still untaken.
        /// </summary>
        public HostPhase Phase => phase;

        /// <summary>Test hook: runs on the simulation thread just before a source is loaded. Set before Start.</summary>
        internal Action<TowerSource>? BeforeLoad;

        /// <summary>Test hook: makes the engine in place of SimHostOptions.Engine and EngineApi.CreateEngine. Set before Start.</summary>
        internal Func<TowerEngine>? EngineFactory;

        internal bool IsThreadAlive => thread != null && thread.IsAlive;

        /// <summary>Starts the simulation thread, which loads the source and then runs at InitialSpeed.</summary>
        public void Start(TowerSource source) => Start(source, options.Saves);

        /// <summary>Start, with these saves in place of SimHostOptions.Saves. The caller hands the coordinator over.</summary>
        public void Start(TowerSource source, SaveCoordinator? saves)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            lock (lifecycle)
            {
                if (disposed) throw new ObjectDisposedException(nameof(SimHost));
                if (thread != null) throw new InvalidOperationException("The host was already started");
                if (shutDown) throw new InvalidOperationException("The host was shut down");
                startSource = source;
                this.saves = saves;
                thread = new Thread(Run) { IsBackground = true, Name = "TowerMagnate.Sim", Priority = ThreadPriority.Normal };
                thread.Start();
            }
        }

        /// <summary>
        /// Loads another tower on the simulation thread. The clock stops while it loads and then runs
        /// at the speed last set. Commands queued before it go to the old tower. The tower keeps the
        /// current saves; a coordinator that waits for the server's tower (ServerWon) takes it up.
        /// Clears Frozen. Returns the TowerEpoch the new tower's frames carry.
        /// </summary>
        public int Replace(TowerSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return SendReplace(new Inbound(InboundKind.Replace, source: source));
        }

        /// <summary>
        /// Replace, and the new tower is saved by saves (null: by nothing). The coordinator it had
        /// is retired: it saves nothing more. The caller hands the new coordinator over.
        /// </summary>
        public int Replace(TowerSource source, SaveCoordinator? saves)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            lock (lifecycle)
            {
                // Counted until the simulation thread handles it: FreezeFor and ReplaceFor of the
                // coordinator it retires do nothing meanwhile.
                pendingSwaps++;
                return SendReplace(new Inbound(InboundKind.Replace, source: source, swapSaves: true, saves: saves));
            }
        }

        /// <summary>Counts and queues a Replace under one lock, so the epochs follow the queue's order.</summary>
        int SendReplace(Inbound item)
        {
            lock (lifecycle)
            {
                var epoch = ++replaceCount;
                Send(item);
                return epoch;
            }
        }

        /// <summary>
        /// True once Freeze ran on the simulation thread: SetSpeed is ignored until a Replace. Set
        /// when another computer took the tower over.
        /// </summary>
        public bool Frozen => frozen;

        /// <summary>Sets the speed to 0 and freezes it there, in order with the other requests.</summary>
        public void Freeze() => Send(new Inbound(InboundKind.Freeze));

        /// <summary>
        /// Saves the server tower now. onFinished runs in DrainResults with the status once that save
        /// ended, or at once with the current status (LocalOnly for a local-only tower) when there is
        /// nothing to save to.
        /// </summary>
        public void SaveNow(Action<SaveStatus>? onFinished = null) => Send(new Inbound(InboundKind.SaveNow, onSaved: onFinished));

        /// <summary>
        /// Ends the server session (logout): nothing more is uploaded and the tower plays on. The
        /// quit save still writes the local copy, not uploaded, for the user who was logged in.
        /// </summary>
        public void StopSaving() => Send(new Inbound(InboundKind.StopSaving));

        /// <summary>
        /// Before a new start: the current coordinator starts no new save or reconnect, and onIdle
        /// runs in DrainResults once no reconnect, upload or conflict write of it is running (at once when
        /// there is none, or when the host has stopped). ResumeSaves undoes it when the start fails.
        /// </summary>
        public void PauseSaves(Action onIdle)
        {
            if (onIdle == null) throw new ArgumentNullException(nameof(onIdle));
            Send(new Inbound(InboundKind.PauseSaves, onIdle: onIdle));
        }

        /// <summary>Undoes PauseSaves for the current coordinator.</summary>
        public void ResumeSaves() => Send(new Inbound(InboundKind.ResumeSaves));

        /// <summary>Cancels the current coordinator's running reconnect, when a start stops waiting for it.</summary>
        public void CancelReconnect() => Send(new Inbound(InboundKind.CancelReconnect));

        /// <summary>
        /// Simulation thread only, from a handler of owner's Stale: freezes the tower at once when
        /// owner is the installed coordinator and no Replace that swaps it out is queued. Otherwise
        /// it does nothing, so a session that a newer start replaced cannot freeze the new tower.
        /// Debug builds throw on another thread.
        /// </summary>
        public void FreezeFor(SaveCoordinator owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            CheckSimulationThread();
            if (!Installed(owner))
            {
                log.Info("Ignored the freeze of a save session that was replaced");
                return;
            }
            FreezeNow();
        }

        /// <summary>
        /// Simulation thread only, from a handler of owner's ServerWon: queues Replace(source), which
        /// keeps the coordinator, when owner is the installed coordinator and no Replace that swaps
        /// it out is queued. Otherwise it does nothing. Debug builds throw on another thread.
        /// </summary>
        public void ReplaceFor(SaveCoordinator owner, TowerSource source)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (source == null) throw new ArgumentNullException(nameof(source));
            CheckSimulationThread();
            lock (lifecycle)
            {
                if (!Installed(owner))
                {
                    log.Info("Ignored the server's tower of a save session that was replaced");
                    return;
                }
                // Under the lock: a swap queued from now on runs after this Replace.
                SendReplace(new Inbound(InboundKind.Replace, source: source));
            }
        }

        /// <summary>
        /// After a start that gave no tower but got a new play token for the same user: the
        /// installed coordinator goes offline from its current local meta (its play token is stale
        /// now) and reconnects for a token of its own, then resumes. Undoes PauseSaves like ResumeSaves.
        /// </summary>
        public void SendSavesOffline() => Send(new Inbound(InboundKind.SendSavesOffline));

        /// <summary>
        /// Main thread, after a new tower's reset: the current coordinator is retired, so it saves
        /// nothing more, not even the local copy on quit, then waits at most wait until no upload
        /// or local write of it runs. True when it was idle in time. Before Start there is no
        /// coordinator to retire: it returns true at once and queues nothing, so the next tower's
        /// coordinator is not retired.
        /// </summary>
        public async Task<bool> RetireSavesAsync(TimeSpan wait, CancellationToken ct)
        {
            lock (lifecycle)
            {
                if (thread == null) return true;
            }
            Send(new Inbound(InboundKind.RetireSaves));
            // Requests run in order: the idle callback comes after the retire, once nothing of it runs.
            var idle = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PauseSaves(() => idle.TrySetResult(true));
            if (await Task.WhenAny(idle.Task, Task.Delay(wait, ct)).ConfigureAwait(false) == idle.Task) return true;
            ct.ThrowIfCancellationRequested();
            log.Warning("The retired session was still writing after " + wait.TotalSeconds + " s");
            return false;
        }

        /// <summary>
        /// Main thread, before a new start: PauseSaves, then waits at most wait for the coordinator
        /// to have no reconnect, upload or conflict write running. When it still has one, cancels
        /// its reconnect and waits at most cancelWait more. True when it was idle in time; the
        /// start goes on either way. Throws OperationCanceledException when ct is cancelled.
        /// </summary>
        public async Task<bool> PauseSavesAsync(TimeSpan wait, TimeSpan cancelWait, CancellationToken ct)
        {
            var idle = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            PauseSaves(() => idle.TrySetResult(true));
            if (await Task.WhenAny(idle.Task, Task.Delay(wait, ct)).ConfigureAwait(false) == idle.Task) return true;
            ct.ThrowIfCancellationRequested();
            log.Warning("The running session's network work did not end within " + wait.TotalSeconds + " s; its reconnect is cancelled");
            CancelReconnect();
            if (await Task.WhenAny(idle.Task, Task.Delay(cancelWait, ct)).ConfigureAwait(false) == idle.Task) return true;
            ct.ThrowIfCancellationRequested();
            log.Warning("The running session was still busy " + cancelWait.TotalSeconds + " s after its reconnect was cancelled; the start goes on");
            return false;
        }

        /// <summary>Simulation thread: owner is the coordinator now and no queued Replace swaps it out.</summary>
        bool Installed(SaveCoordinator owner)
        {
            lock (lifecycle) return ReferenceEquals(saves, owner) && pendingSwaps == 0;
        }

        [Conditional("DEBUG")]
        void CheckSimulationThread()
        {
            var running = thread;
            if (running != null && running.ManagedThreadId != Environment.CurrentManagedThreadId)
            {
                throw new InvalidOperationException("SimHost.FreezeFor and ReplaceFor belong to the simulation thread");
            }
        }

        public void SetSpeed(int speed)
        {
            if (speed < 0 || speed >= GameClock.Multipliers.Length) throw new ArgumentOutOfRangeException(nameof(speed));
            Send(new Inbound(InboundKind.Speed, value: speed));
        }

        /// <summary>Queues a command. Returns its id: c1, c2, ... onResult runs exactly once, in DrainResults.</summary>
        public string Submit(Command command, Action<CommandResult> onResult)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var id = NextCommandId();
            Send(new Inbound(InboundKind.Command, id, command, onResult: result =>
            {
                CommandResolved?.Invoke(command, result);
                onResult?.Invoke(result);
            }));
            return id;
        }

        /// <summary>Queues a command given as JSON. It is parsed on the simulation thread; bad JSON is rejected with INVALID_COMMAND.</summary>
        public string SubmitJson(string json, Action<CommandResult> onResult)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var id = NextCommandId();
            Send(new Inbound(InboundKind.CommandJson, id, json: json, onResult: result =>
            {
                if (CommandResolved != null && ParseCommand(json) is Command command) CommandResolved(command, result);
                onResult?.Invoke(result);
            }));
            return id;
        }

        /// <summary>
        /// Runs the query on the simulation thread. Either onAnswer or onFailed runs, once, in
        /// DrainResults. onFailed gets a HostErrors code or the error of a query that threw.
        /// </summary>
        public void Ask<T>(SimQuery<T> query, Action<T> onAnswer, Action<string>? onFailed = null)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            if (onAnswer == null) throw new ArgumentNullException(nameof(onAnswer));
            Send(new Inbound(InboundKind.Query, query: current =>
            {
                var answer = query.RunInHost(this, current);
                outbound.Enqueue(new Outbound(null, null, null, () => onAnswer(answer)));
            }, onFailed: onFailed));
        }

        /// <summary>Applies the request on the simulation thread. onFailed runs in DrainResults if it could not.</summary>
        public void Dev(DevRequest request, Action<string>? onFailed = null)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            Send(new Inbound(InboundKind.Dev, dev: request, onFailed: onFailed));
        }

        /// <summary>
        /// Adds a target to the watch list: its inspection slot in the frames is filled from the next
        /// publish, then about once a real second and at once after any command result. A watch past
        /// the slots of its kind (InspectionBlock) is refused with an error in the log. A Replace drops
        /// every watch. Called when a window opens, not per frame.
        /// </summary>
        public void Watch(InspectTarget target)
        {
            if (!target.IsSet) throw new ArgumentException("No target", nameof(target));
            Send(new Inbound(InboundKind.Watch, target.Id, value: (int)target.Kind));
        }

        /// <summary>Removes a target from the watch list; its slot empties at the next publish.</summary>
        public void Unwatch(InspectTarget target)
        {
            if (!target.IsSet) throw new ArgumentException("No target", nameof(target));
            Send(new Inbound(InboundKind.Unwatch, target.Id, value: (int)target.Kind));
        }

        /// <summary>
        /// Shows an overlay: view state of this client, not a game command. The simulation thread
        /// builds one new layout version with the overlay (the chunks draw its checker), and Ruido
        /// and Suciedad turn on the heat map. The same kind again changes nothing. Kept across towers.
        /// </summary>
        public void SetOverlay(OverlayKind kind)
        {
            if (kind < OverlayKind.Normal || kind > OverlayKind.Stress) throw new ArgumentOutOfRangeException(nameof(kind));
            Dev(DevRequest.Overlay(kind));
        }

        /// <summary>Turns infinite money on or off (DevRequest.InfiniteMoney); the UI state's status block shows the flag.</summary>
        public void SetInfiniteMoney(bool on) => Dev(DevRequest.InfiniteMoney(on));

        /// <summary>Test hook: queues a command that the simulation thread applies when the tower reaches this step.</summary>
        internal void SubmitAt(double step, QueuedCommand queued)
        {
            if (queued == null) throw new ArgumentNullException(nameof(queued));
            Send(new Inbound(InboundKind.CommandAt, queued.Id, queued.Command, value: step));
        }

        /// <summary>Main thread: takes the newest frame, if one was published since the last take.</summary>
        public bool TryTakeFrame(out RenderFrame frame)
        {
            var took = buffer.TryTake(out frame);
            // The exchange is a full fence after the take, paired with the one in Iterate.
            if (took && Interlocked.CompareExchange(ref publishWanted, 0, 1) == 1) wake.Set();
            return took;
        }

        /// <summary>Main thread, once a frame: runs result and answer callbacks and raises EventRaised, in the order the simulation thread produced them.</summary>
        public void DrainResults()
        {
            while (outbound.TryDequeue(out var item))
            {
                if (item.OnResult != null) item.OnResult(item.Result!);
                else if (item.Event != null) EventRaised?.Invoke(item.Event, item.Epoch);
                else item.Callback?.Invoke();
            }
        }

        /// <summary>
        /// Stops the simulation thread and waits up to saveTimeout for it to end; the quit save of a
        /// server tower (SaveCoordinator.SaveNowAndWait with saveTimeout as its limit) runs on it in
        /// that time. Only the first call does anything. Requests still queued are answered with
        /// HOST_STOPPED.
        /// </summary>
        public void Shutdown(TimeSpan saveTimeout)
        {
            Thread? running;
            lock (lifecycle)
            {
                if (shutDown) return;
                shutDown = true;
                quitSaveLimit = saveTimeout;
                running = thread;
                stopping = true;
            }
            if (running == null)
            {
                FailInbound(HostErrors.HostStopped, 0);
                return;
            }
            wake.Set();
            running.Join(saveTimeout);
        }

        /// <summary>Shuts down with the 5 s quit-save limit if Shutdown was not called, then waits up to 2 s more for the thread.</summary>
        public void Dispose()
        {
            Shutdown(QuitSaveLimit);
            lock (lifecycle) disposed = true;
            var running = thread;
            if (running == null) return;
            if (!running.Join(TimeSpan.FromSeconds(2)))
            {
                log.Error("The simulation thread did not stop within 2 s");
                return;
            }
            wake.Dispose();
        }

        string NextCommandId() => "c" + Interlocked.Increment(ref nextCommandId);

        /// <summary>
        /// Queues a request. Under the lifecycle lock, so a request queued before Shutdown is always
        /// seen by the thread's last drain, and one after it is answered at once.
        /// </summary>
        void Send(Inbound item)
        {
            lock (lifecycle)
            {
                if (disposed) throw new ObjectDisposedException(nameof(SimHost));
                if (!shutDown)
                {
                    inbound.Enqueue(item);
                    wake.Set();
                    return;
                }
            }
            Refuse(item, HostErrors.HostStopped, 0);
        }

        /// <summary>Answers a request the host will not run: a rejected result at `step`, or onFailed. Any thread.</summary>
        void Refuse(Inbound item, string code, double step)
        {
            switch (item.Kind)
            {
                case InboundKind.Command:
                case InboundKind.CommandJson:
                    if (item.OnResult != null)
                        outbound.Enqueue(new Outbound(item.OnResult, CommandResult.Rejected(item.Id, step, code), null, null));
                    return;
                case InboundKind.Query:
                case InboundKind.Dev:
                    Failed(item.OnFailed, code);
                    return;
                case InboundKind.SaveNow:
                    Answer(item.OnSaved, SaveStatus.Stopped);
                    return;
                case InboundKind.PauseSaves:
                    Callback(item.OnIdle);
                    return;
            }
        }

        void Callback(Action? callback)
        {
            if (callback != null) outbound.Enqueue(new Outbound(null, null, null, callback));
        }

        void Answer(Action<SaveStatus>? onSaved, SaveStatus status)
        {
            if (onSaved != null) outbound.Enqueue(new Outbound(null, null, null, () => onSaved(status)));
        }

        void Failed(Action<string>? onFailed, string message)
        {
            if (onFailed != null) outbound.Enqueue(new Outbound(null, null, null, () => onFailed(message)));
        }

        void FailInbound(string code, double step)
        {
            while (inbound.TryDequeue(out var item)) Refuse(item, code, step);
        }

        /// <summary>Simulation thread: a copy of the command log, for CommandLogQuery.</summary>
        internal AppliedCommand[] CommandLogCopy() => commandLog.ToArray();

        // ---- Simulation thread ----

        void Run()
        {
            try
            {
                try
                {
                    engine = EngineFactory != null
                        ? EngineFactory()
                        : options.Engine ?? EngineApi.CreateEngine(new EngineRules(EngineApi.TowerCommandHandlers, EngineApi.TowerSystems));
                }
                catch (Exception error)
                {
                    // A broken install. The host stays up in the Failed phase (Load fails without an engine),
                    // so the main thread gets a Failed frame instead of waiting for a tower forever.
                    Fail("The engine could not start: " + error);
                }
                Load(startSource!, false);
                while (!stopping)
                {
                    if (options.MeasureAllocations) IterateMeasured();
                    else Iterate();
                }
                QuitSave(quitSaveLimit);
            }
            catch (Exception error)
            {
                log.Error("The simulation thread stopped: " + error);
            }
            finally
            {
                foreach (var waiter in idleWaiters) Callback(waiter);
                idleWaiters.Clear();
                RejectPending(HostErrors.HostStopped);
                FailInbound(HostErrors.HostStopped, state?.Step ?? 0);
            }
        }

        /// <summary>The quit save: one last save of a server tower, waiting at most the limit.</summary>
        void QuitSave(TimeSpan limit)
        {
            if (saves == null || state == null || localOnly) return;
            saves.SaveNowAndWait(state, limit);
        }

        /// <summary>Lets the coordinator take in finished uploads and start a due save, between steps.</summary>
        void TickSaves()
        {
            if (saves == null || state == null || localOnly) return;
            saves.Tick(state, dev.RealMoney);
            if (saves.Status != publishedSave) dirty = true;
        }

        /// <summary>Answers the PauseSaves callers once the coordinator has no reconnect, upload or conflict write running.</summary>
        void AnswerIdle()
        {
            if (idleWaiters.Count == 0 || (saves != null && saves.NetworkBusy)) return;
            foreach (var waiter in idleWaiters) Callback(waiter);
            idleWaiters.Clear();
        }

        SaveStatus CurrentSaveStatus() => localOnly ? SaveStatus.LocalOnly : saves?.Status ?? SaveStatus.Idle;

        /// <summary>Iterate with the heap growth of the iteration and of its step added to the published totals.</summary>
        void IterateMeasured()
        {
            var collections = GC.CollectionCount(0);
            var before = GC.GetTotalMemory(false);
            stepHeapGrowth = long.MinValue;
            refreshHeapGrowth = 0;
            publishHeapGrowth = 0;
            Iterate();
            var growth = GC.GetTotalMemory(false) - before;
            if (stepHeapGrowth == long.MinValue || stepHeapGrowth < 0 || GC.CollectionCount(0) != collections) return;
            allocSteps++;
            engineAllocBytes += stepHeapGrowth;
            simAllocBytes += growth;
            refreshAllocBytes += refreshHeapGrowth;
            publishAllocBytes += publishHeapGrowth;
        }

        void Iterate()
        {
            var stepped = false;
            try
            {
                DrainInbound();
                if (state != null)
                {
                    ApplyPendingCommands();
                    var starsPending = state.StarsPending == true;
                    if (starsPending != held)
                    {
                        held = starsPending;
                        clock.Hold(held, state.Step);
                        dirty = true;
                    }
                    target = clock.TargetStep(state.Step);
                    if (!held && (state.Step < target || dev.StepBudget > 0))
                    {
                        StepOnce();
                        stepped = true;
                    }
                    var refreshHeap = options.MeasureAllocations ? GC.GetTotalMemory(false) : 0;
                    RefreshLayout();
                    if (options.MeasureAllocations) refreshHeapGrowth = GC.GetTotalMemory(false) - refreshHeap;
                    // A watched target due its once-a-second build needs a publish even while paused.
                    if (!dirty && uiRefresher.HasWatches && uiRefresher.InspectionsDue(RealTimeMs())) dirty = true;
                    // A minute refresh spread over publishes finishes even while the clock is paused.
                    if (!dirty && uiRefresher.BlocksPending) dirty = true;
                    TickSaves();
                }
                AnswerIdle();
                if (dirty && buffer.CanPublish)
                {
                    var publishHeap = options.MeasureAllocations ? GC.GetTotalMemory(false) : 0;
                    Publish();
                    if (options.MeasureAllocations) publishHeapGrowth = GC.GetTotalMemory(false) - publishHeap;
                    Interlocked.Exchange(ref publishWanted, 0);
                    return;
                }
            }
            catch (Exception error)
            {
                Fail("The tower stopped at step " + (state?.Step ?? 0) + ": " + error);
                return;
            }

            if (!stepped && inbound.IsEmpty)
            {
                // TryTakeFrame wakes the thread when a frame waits to be published. The exchange is a
                // full fence, so the CanPublish read after it sees a take that came before it.
                Interlocked.Exchange(ref publishWanted, dirty ? 1 : 0);
                if (dirty && buffer.CanPublish) return;
                wake.Wait(WaitMs());
                wake.Reset();
            }
        }

        void DrainInbound()
        {
            while (inbound.TryPeek(out var item))
            {
                // Commands queued before a Replace go to the tower they were meant for.
                if (item.Kind == InboundKind.Replace && pending.Count > 0) return;
                inbound.TryDequeue(out item);
                Handle(item);
            }
        }

        void Handle(Inbound item)
        {
            switch (item.Kind)
            {
                case InboundKind.Speed:
                    if (frozen)
                    {
                        log.Info("Ignored speed " + item.Value + ": the tower is frozen");
                        return;
                    }
                    Volatile.Write(ref requestedSpeed, (int)item.Value);
                    if (state != null) clock.SetSpeed((int)item.Value, state.Step);
                    dirty = true;
                    return;
                case InboundKind.Replace:
                    if (item.SwapSaves)
                    {
                        lock (lifecycle) pendingSwaps--;
                        if (saves != null && !ReferenceEquals(saves, item.Saves)) saves.Retire();
                        saves = item.Saves;
                    }
                    frozen = false;
                    Load(item.Source!, true);
                    if (!item.SwapSaves && state != null && !localOnly) saves?.TowerReplaced();
                    return;
                case InboundKind.Freeze:
                    FreezeNow();
                    return;
                case InboundKind.StopSaving:
                    saves?.EndSession();
                    dirty = true;
                    return;
                case InboundKind.RetireSaves:
                    saves?.Retire();
                    dirty = true;
                    return;
                case InboundKind.PauseSaves:
                    saves?.Pause();
                    idleWaiters.Add(item.OnIdle!);
                    return;
                case InboundKind.ResumeSaves:
                    saves?.Resume();
                    dirty = true;
                    return;
                case InboundKind.SendSavesOffline:
                    if (saves != null && state != null && !localOnly)
                    {
                        var meta = saves.CurrentLocalMeta;
                        if (meta != null) saves.GoOffline(meta);
                    }
                    saves?.Resume();
                    dirty = true;
                    return;
                case InboundKind.CancelReconnect:
                    saves?.CancelReconnect();
                    return;
                case InboundKind.SaveNow:
                    if (saves == null || state == null || localOnly)
                    {
                        Answer(item.OnSaved, CurrentSaveStatus());
                        return;
                    }
                    var onSaved = item.OnSaved;
                    saves.SaveNow(onSaved == null ? (Action<SaveStatus>?)null : status => Answer(onSaved, status));
                    dirty = true;
                    return;
                case InboundKind.CommandAt:
                    Schedule(item.Value, new QueuedCommand { Id = item.Id, Command = item.Command! });
                    return;
                case InboundKind.Watch:
                    var watched = new InspectTarget((InspectKind)(int)item.Value, item.Id);
                    if (!uiRefresher.Watch(watched))
                        log.Error("Refused to watch " + watched + ": every " + watched.Kind + " slot is in use");
                    dirty = true;
                    return;
                case InboundKind.Unwatch:
                    uiRefresher.Unwatch(new InspectTarget((InspectKind)(int)item.Value, item.Id));
                    dirty = true;
                    return;
            }

            if (state == null)
            {
                var code = phase == HostPhase.Failed ? HostErrors.HostFailed : HostErrors.NoTower;
                log.Warning("No tower is loaded; refused a " + item.Kind + " request" + (item.Id.Length > 0 ? " (" + item.Id + ")" : "") + " with " + code);
                Refuse(item, code, 0);
                return;
            }

            switch (item.Kind)
            {
                case InboundKind.Command:
                    pending.Add(new PendingCommand(new QueuedCommand { Id = item.Id, Command = item.Command! }, item.OnResult, null));
                    return;
                case InboundKind.CommandJson:
                    var parsed = ParseCommand(item.Json!);
                    pending.Add(parsed != null
                        ? new PendingCommand(new QueuedCommand { Id = item.Id, Command = parsed }, item.OnResult, null)
                        : new PendingCommand(new QueuedCommand { Id = item.Id }, item.OnResult, CommandResult.Rejected(item.Id, state.Step, ErrorCodes.InvalidCommand)));
                    return;
                case InboundKind.Query:
                    try
                    {
                        item.Query!(state);
                    }
                    catch (Exception error)
                    {
                        log.Error("A query failed: " + error);
                        Failed(item.OnFailed, error.GetType().Name + ": " + error.Message);
                    }
                    return;
                case InboundKind.Dev:
                    try
                    {
                        item.Dev!.Apply(dev);
                    }
                    catch (Exception error)
                    {
                        log.Error("A dev request failed: " + error);
                        Failed(item.OnFailed, error.GetType().Name + ": " + error.Message);
                    }
                    if (dev.Events.Count > 0)
                    {
                        // The request changed the tower outside a step: the graph is built again and the layout redrawn.
                        PushEvents(dev.Events);
                        dev.Events.Clear();
                        graph = null;
                        layoutDirty = true;
                    }
                    dirty = true;
                    return;
            }
        }

        void FreezeNow()
        {
            frozen = true;
            Volatile.Write(ref requestedSpeed, 0);
            if (state != null) clock.SetSpeed(0, state.Step);
            dirty = true;
        }

        Command? ParseCommand(string json)
        {
            try
            {
                return JsonConvert.DeserializeObject<Command>(json, Serialization.Settings);
            }
            catch (JsonException error)
            {
                log.Info("Rejected a command that is not valid JSON: " + error.Message);
                return null;
            }
        }

        void Schedule(double step, QueuedCommand queued)
        {
            var index = scheduled.Count;
            while (index > 0 && scheduled[index - 1].Key > step) index--;
            scheduled.Insert(index, new KeyValuePair<double, QueuedCommand>(step, queued));
        }

        /// <summary>Applies the queued commands, and the scheduled ones due now, in one engine call of 0 steps.</summary>
        void ApplyPendingCommands()
        {
            var current = state!;
            while (scheduled.Count > 0 && scheduled[0].Key <= current.Step)
            {
                var due = scheduled[0];
                scheduled.RemoveAt(0);
                if (due.Key < current.Step)
                {
                    log.Error("Scheduled command " + due.Value.Id + " was due at step " + due.Key + " but the tower is at " + current.Step);
                    continue;
                }
                pending.Add(new PendingCommand(due.Value, null, null));
            }
            if (pending.Count == 0) return;

            var step = current.Step;
            engineCommands.Clear();
            foreach (var entry in pending)
            {
                if (entry.Rejected == null) engineCommands.Add(entry.Queued);
            }
            StepResult? result = null;
            if (engineCommands.Count > 0)
            {
                result = engine!.Step(current, engineCommands, 0, graph);
                graph = result.Graph;
                dev.TopUpMoney();
            }

            var next = 0;
            var accepted = false;
            for (var index = 0; index < pending.Count; index++)
            {
                var entry = pending[index];
                var commandResult = entry.Rejected;
                if (commandResult == null)
                {
                    commandResult = result!.Results[next++];
                    commandLog.Add(new AppliedCommand(entry.Queued.Id, step, JsonConvert.SerializeObject(entry.Queued.Command, Serialization.Settings)));
                }
                // The same rule as tower-runner.ts: an accepted build, resize, demolish or stop command changes the layout.
                if (commandResult.Ok && entry.Rejected == null && LayoutChanges.IsLayoutCommand(entry.Queued.Command.Type)) layoutDirty = true;
                if (commandResult.Ok && entry.Rejected == null) accepted = true;
                if (entry.OnResult != null) outbound.Enqueue(new Outbound(entry.OnResult, commandResult, null, null));
                pendingAnswered = index + 1;
                uiChanged = true;
            }
            pending.Clear();
            pendingAnswered = 0;
            // Any command result may change a watched target (a rename, a price, a demolish).
            uiRefresher.InspectNow();
            if (accepted && saves != null && !localOnly) saves.Changed();
            if (result != null) PushEvents(result.Events);
            populationStep = double.NaN;
            dirty = true;
        }

        /// <summary>Rejects the pending commands that have no result yet, so each callback still runs once.</summary>
        void RejectPending(string code)
        {
            for (var index = pendingAnswered; index < pending.Count; index++)
            {
                var entry = pending[index];
                if (entry.OnResult != null)
                    outbound.Enqueue(new Outbound(entry.OnResult, CommandResult.Rejected(entry.Queued.Id, state?.Step ?? 0, code), null, null));
            }
            pending.Clear();
            pendingAnswered = 0;
        }

        void StepOnce()
        {
            var current = state!;
            var measure = options.MeasureAllocations;
            var collections = measure ? GC.CollectionCount(0) : 0;
            var heapBefore = measure ? GC.GetTotalMemory(false) : 0;
            var started = Stopwatch.GetTimestamp();
            var result = engine!.Step(current, Array.Empty<QueuedCommand>(), 1, graph);
            stats.Add((float)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency));
            if (measure) stepHeapGrowth = GC.CollectionCount(0) == collections ? GC.GetTotalMemory(false) - heapBefore : -1;
            graph = result.Graph;
            dev.TopUpMoney();
            PushEvents(result.Events);
            dirty = true;
            AfterStep?.Invoke(current);
            if (dev.StepBudget > 0 && --dev.StepBudget == 0)
            {
                // The budget ran ahead of the clock: the clock goes on from here.
                clock.SetSpeed(clock.Speed, current.Step);
            }
        }

        void PushEvents(List<EngineEvent> events)
        {
            foreach (var engineEvent in events)
            {
                if (LayoutChanges.IsLayoutEvent(engineEvent)) layoutDirty = true;
                if (ChangesUiState(engineEvent)) uiChanged = true;
                outbound.Enqueue(new Outbound(null, null, engineEvent, null, towerEpoch));
            }
        }

        /// <summary>
        /// The events after which the UI blocks refresh at once instead of at the next game minute:
        /// stars, decisions, disasters, treasure, news (contracts, requests, visits and awards) and the
        /// wedding. Rides, trips and money moves are left to the minute's refresh.
        /// </summary>
        static bool ChangesUiState(EngineEvent engineEvent)
        {
            switch (engineEvent.Type)
            {
                case "starsChanged":
                case "decisionOpened":
                case "decisionClosed":
                case "disaster":
                case "treasureFound":
                case "news":
                case "weddingCompleted":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Rebuilds the layout when its version is due (a layout command or event since the last
        /// build, or a new tower) and brings the unit state up to date, at most once per game minute.
        /// Runs after the step, outside Publish, so the publish stays short.
        /// </summary>
        void RefreshLayout()
        {
            var current = state!;
            if (dev.LayoutWanted) layoutDirty = true;
            if (layoutDirty || layout == null) BuildLayout(current);
            refreshedIds.Clear();
            var version = unitState.Refresh(current, layout!, refreshedIds);
            if (unitState.SiteStageCrossed)
            {
                // A site reached a new build stage: its chunk is drawn again with the layout, as a
                // build is, while percents inside a stage stay unit state.
                BuildLayout(current);
                refreshedIds.Clear();
                version = unitState.Refresh(current, layout!, refreshedIds);
            }
            if (version != unitStateVersion)
            {
                unitStateVersion = version;
                dirty = true;
            }
            if (options.Catalog != null) RefreshChunks(options.Catalog);
            RefreshHeat(current);
        }

        void BuildLayout(TowerState current)
        {
            layout = LayoutBuilder.Build(current, ++layoutVersion, options.Catalog, dev.Overlay);
            layoutDirty = false;
            dev.LayoutWanted = false;
        }

        /// <summary>
        /// Works the heat map of the dev overlay out again when its kind changed, and once per game
        /// minute while it is on (at once when the step went back: another tower).
        /// </summary>
        void RefreshHeat(TowerState current)
        {
            var kind = dev.HeatKind;
            if (kind == HeatOverlay.Off)
            {
                if (heatKind == HeatOverlay.Off) return;
                heatKind = kind;
                heatStep = double.NaN;
                heatVersion++;
                dirty = true;
                return;
            }
            var elapsed = current.Step - heatStep;
            if (kind == heatKind && elapsed >= 0 && elapsed < UnitStateTracker.RefreshSteps) return;
            heatGrid ??= new byte[HeatOverlay.GridLength];
            HeatOverlay.Build(current, kind, heatGrid);
            heatKind = kind;
            heatStep = current.Step;
            heatVersion++;
            dirty = true;
        }

        /// <summary>
        /// The clock a construction site's new stage rises on (ChunkRefresher.Animation): the main
        /// thread's animation clock, read on the simulation thread when a chunk is built.
        /// </summary>
        public AnimationClock? Animation
        {
            get => chunkRefresher.Animation;
            set => chunkRefresher.Animation = value;
        }

        /// <summary>
        /// Rebuilds the chunks the last change touched (ChunkRefresher): on a new layout at once the
        /// chunks whose structure or covered cells differ (every chunk for a new tower); on new unit
        /// state the chunks of the changed units, at most every ChunkRefresher.StateFlushSeconds of
        /// real time. Runs on every iteration, so held-back chunks go out while the clock is paused.
        /// Chunks that did not change are shared with the previous set.
        /// </summary>
        void RefreshChunks(AtlasCatalog catalog)
        {
            var current = unitState.Layout;
            if (current == null) return;
            if (chunkRefresher.Refresh(current, refreshedIds, catalog)) dirty = true;
        }

        /// <summary>Loads a tower. The clock stands still while it loads and runs at the speed last set once the tower is ready.</summary>
        void Load(TowerSource source, bool replacing)
        {
            clock.SetSpeed(0, state?.Step ?? 0);
            RejectPending(HostErrors.NoTower);
            state = null;
            graph = null;
            ClearLayout();
            commandLog.Clear();
            dev.TowerUnloaded();
            // No window of the old tower keeps its target on the new one.
            uiRefresher.DropWatches();
            if (replacing)
            {
                towerEpoch++;
                scheduled.Clear();
            }
            localOnly = source.LocalOnly;
            phase = HostPhase.Loading;
            dirty = true;
            // The Loading frame goes out when the last frame was taken; Phase shows Loading either way.
            if (buffer.CanPublish) Publish();

            if (engine == null)
            {
                Fail("Could not load " + source.Label + ": the engine did not start");
                return;
            }
            TowerState loaded;
            try
            {
                BeforeLoad?.Invoke(source);
                loaded = source.LoadWithLooks();
            }
            catch (Exception error)
            {
                Fail("Could not load " + source.Label + ": " + error);
                return;
            }
            state = loaded;
            dev.TowerLoaded(loaded, source.LocalOnly);
            held = loaded.StarsPending == true;
            clock.Hold(held, loaded.Step);
            lastPublishedStep = loaded.Step;
            populationStep = double.NaN;
            target = loaded.Step;
            phase = HostPhase.Running;
            dirty = true;
            uiChanged = true;
            clock.SetSpeed(Volatile.Read(ref requestedSpeed), loaded.Step);
            log.Info("Loaded " + source.Label + " at step " + loaded.Step);
        }

        /// <summary>Drops the layout and the unit state, so the next tower starts with a new layout version.</summary>
        void ClearLayout()
        {
            layout = null;
            layoutDirty = true;
            unitState.Reset();
            chunkRefresher.Forget();
            heatStep = double.NaN;
        }

        void Fail(string message)
        {
            log.Error(message);
            RejectPending(HostErrors.HostFailed);
            state = null;
            graph = null;
            ClearLayout();
            dev.TowerUnloaded();
            clock.SetSpeed(0, 0);
            phase = HostPhase.Failed;
            dirty = true;
        }

        void Publish()
        {
            var started = Stopwatch.GetTimestamp();
            var frame = buffer.Back;
            frame.Sequence = ++sequence;
            frame.TowerEpoch = towerEpoch;
            frame.Phase = phase;
            frame.Speed = Volatile.Read(ref requestedSpeed);
            frame.Save = publishedSave = CurrentSaveStatus();
            var current = state;
            if (current != null)
            {
                var step = current.Step;
                frame.FromStep = lastPublishedStep;
                frame.Step = step;
                frame.HourOfDay = step % EngineClock.StepsPerDay / (EngineClock.StepsPerDay / 24);
                frame.Weather = UiStateRefresher.WeatherCode(Weather.ConditionAt(step));
                frame.StarsPending = held;
                frame.Money = current.Money;
                // The population is a count for display, worked out again every PopulationSteps steps (and at once
                // after a command, a new tower or a step that went back) instead of on every publish. The UI's
                // status and goals blocks take this count, so the UI refresh does not count again.
                var sincePopulation = step - populationStep;
                if (double.IsNaN(sincePopulation) || sincePopulation < 0 || sincePopulation >= PopulationSteps)
                {
                    population = (int)Population.PopulationOf(current).Total;
                    populationStep = step;
                }
                frame.Population = population;
                // The UI blocks before the people fill, so it marks the newest followed people and requesters.
                var uiStarted = Stopwatch.GetTimestamp();
                uiRefresher.Refresh(current, population, RealTimeMs(), uiChanged, dev.InfiniteMoney, frame.Ui);
                frame.UiRefreshMs = (float)((Stopwatch.GetTimestamp() - uiStarted) * 1000.0 / Stopwatch.Frequency);
                frame.UiMinuteRefreshMs = (float)uiRefresher.LastMinuteRefreshMs;
                uiChanged = false;
                frame.LagSteps = Math.Max(0, target - step);
                lastPublishedStep = step;
                var published = unitState.Layout;
                frame.Layout = published;
                frame.LayoutVersion = published?.Version ?? 0;
                frame.UnitStateVersion = unitStateVersion;
                frame.Chunks = published == null ? null : chunkRefresher.Chunks;
                CopyHeat(frame);
                if (published != null && looks != null)
                {
                    // After a Replace nobody lerps from a person or a car of the old tower. The cars are
                    // filled and copied with the people, so cars and riders lerp over the same steps.
                    var last = lastPublishedFrame != null && lastPublishedFrame.TowerEpoch == frame.TowerEpoch ? lastPublishedFrame : null;
                    // The event effects are filled and copied with the people, which carry the wedding tint.
                    if (peopleRefill.Due(options.Ticks.Now, last != null, last != null && !ReferenceEquals(last.Layout, published)))
                    {
                        eventViews.Read(current);
                        PeopleFrameBuilder.Fill(current, frame, last, looks, published, eventViews, frame.Ui.Followed, frame.Ui.Requesters);
                        EffectFrameBuilder.Fill(frame, eventViews, published, options.Catalog!);
                    }
                    else
                    {
                        PeopleFrameBuilder.Reuse(frame, last!, frame.Ui.Followed, frame.Ui.Requesters);
                        EffectFrameBuilder.Reuse(frame, last!);
                    }
                }
                else
                {
                    NoPeople(frame);
                }
            }
            else
            {
                frame.FromStep = 0;
                frame.Step = 0;
                frame.HourOfDay = 0;
                frame.Weather = 0;
                frame.StarsPending = false;
                frame.Money = 0;
                frame.Population = 0;
                frame.LagSteps = 0;
                frame.Layout = null;
                frame.LayoutVersion = 0;
                frame.UnitStateVersion = 0;
                frame.Chunks = null;
                frame.HeatKind = HeatOverlay.Off;
                NoPeople(frame);
            }
            frame.StepMsLast = stats.Last;
            frame.StepMsMedian = stats.Median;
            frame.StepMsMax = stats.Max;
            frame.PublishMs = (float)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            frame.AllocSteps = allocSteps;
            frame.EngineAllocBytes = engineAllocBytes;
            frame.SimAllocBytes = simAllocBytes;
            frame.RefreshAllocBytes = refreshAllocBytes;
            frame.PublishAllocBytes = publishAllocBytes;
            buffer.Publish();
            // The main thread may read this frame from now on; the simulation thread only reads it.
            lastPublishedFrame = frame;
            dirty = false;
        }

        /// <summary>The tick source's time in milliseconds (SimHostOptions.Ticks, never a raw Stopwatch).</summary>
        double RealTimeMs() => options.Ticks.Now * 1000.0 / options.Ticks.TicksPerSecond;

        static void NoPeople(RenderFrame frame)
        {
            frame.PeopleCount = 0;
            frame.CarCount = 0;
            frame.PeopleFromStep = frame.FromStep;
            frame.PeopleStep = frame.Step;
            EffectFrameBuilder.None(frame);
        }

        /// <summary>Puts the heat map in the frame: its kind, and its bytes when the frame holds an older version.</summary>
        void CopyHeat(RenderFrame frame)
        {
            frame.HeatKind = heatKind;
            if (heatKind == HeatOverlay.Off || heatGrid == null || frame.HeatVersion == heatVersion) return;
            // Each of the three frames gets its own array, once.
            if (frame.Heat.Length != heatGrid.Length) frame.Heat = new byte[heatGrid.Length];
            Buffer.BlockCopy(heatGrid, 0, frame.Heat, 0, heatGrid.Length);
            frame.HeatVersion = heatVersion;
        }

        /// <summary>Milliseconds until the clock has the next step due, between 1 and MaxIdleWaitMs. Reads no ticks.</summary>
        int WaitMs()
        {
            var anchor = clock.Anchor;
            if (state == null || held || anchor.Multiplier == 0) return Math.Max(1, options.MaxIdleWaitMs);
            var ticksPerSecond = (double)options.Ticks.TicksPerSecond;
            var stepsPerSecond = GameClock.StepsPerRealSecond * anchor.Multiplier;
            var dueTicks = anchor.Ticks + (state.Step + 1 - anchor.Step) / stepsPerSecond * ticksPerSecond;
            var milliseconds = Math.Ceiling((dueTicks - clock.LastPoll) * 1000 / ticksPerSecond);
            return (int)Math.Max(1, Math.Min(options.MaxIdleWaitMs, milliseconds));
        }
    }
}
