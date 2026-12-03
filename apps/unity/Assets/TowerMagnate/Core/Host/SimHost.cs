using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Newtonsoft.Json;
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
    public sealed class SimHost : IDisposable
    {
        enum InboundKind
        {
            Command,
            CommandJson,
            CommandAt,
            Speed,
            Query,
            Dev,
            Replace,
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

            public Inbound(InboundKind kind, string id = "", Command? command = null, string? json = null,
                Action<CommandResult>? onResult = null, double value = 0, Action<TowerState>? query = null,
                DevRequest? dev = null, TowerSource? source = null)
            {
                Kind = kind;
                Id = id;
                Command = command;
                Json = json;
                OnResult = onResult;
                Value = value;
                Query = query;
                Dev = dev;
                Source = source;
            }
        }

        /// <summary>One item for DrainResults: a command result, an engine event or a callback.</summary>
        readonly struct Outbound
        {
            public readonly Action<CommandResult>? OnResult;
            public readonly CommandResult? Result;
            public readonly EngineEvent? Event;
            public readonly Action? Callback;

            public Outbound(Action<CommandResult>? onResult, CommandResult? result, EngineEvent? engineEvent, Action? callback)
            {
                OnResult = onResult;
                Result = result;
                Event = engineEvent;
                Callback = callback;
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
        volatile bool publishWanted;
        bool shutDown;

        // Simulation thread only.
        readonly StepStats stats = new StepStats();
        readonly DevContext dev;
        readonly List<PendingCommand> pending = new List<PendingCommand>();
        readonly List<QueuedCommand> engineCommands = new List<QueuedCommand>();
        readonly List<KeyValuePair<double, QueuedCommand>> scheduled = new List<KeyValuePair<double, QueuedCommand>>();
        readonly List<AppliedCommand> commandLog = new List<AppliedCommand>();
        TowerEngine? engine;
        TowerState? state;
        TransportGraph? graph;
        HostPhase phase = HostPhase.Empty;
        bool localOnly;
        bool held;
        bool dirty = true;
        double target;
        int towerEpoch;
        long sequence;
        double lastPublishedStep;
        int population;
        double populationStep = double.NaN;

        public SimHost(SimHostOptions options)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            log = options.Log ?? throw new ArgumentException("SimHostOptions.Log is required", nameof(options));
            if (options.Ticks == null) throw new ArgumentException("SimHostOptions.Ticks is required", nameof(options));
            clock = new GameClock(options.Ticks, options.InitialSpeed);
            buffer = new TripleBuffer<RenderFrame>(new RenderFrame(), new RenderFrame(), new RenderFrame());
            dev = new DevContext(log, callback => outbound.Enqueue(new Outbound(null, null, null, callback)));
        }

        public GameClock Clock => clock;

        public ITickSource Ticks => options.Ticks;

        /// <summary>The speed the clock runs at now. A SetSpeed shows here once the simulation thread took it.</summary>
        public int Speed => clock.Speed;

        /// <summary>Raised by DrainResults on the main thread for every engine event, in order.</summary>
        public event Action<EngineEvent>? EventRaised;

        /// <summary>Test hook: runs on the simulation thread after every one-step engine call. Set before Start.</summary>
        internal Action<TowerState>? AfterStep;

        internal bool IsThreadAlive => thread != null && thread.IsAlive;

        /// <summary>Starts the simulation thread, which loads the source and then runs at InitialSpeed.</summary>
        public void Start(TowerSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            lock (lifecycle)
            {
                if (thread != null) throw new InvalidOperationException("The host was already started");
                if (shutDown) throw new InvalidOperationException("The host was shut down");
                startSource = source;
                thread = new Thread(Run) { IsBackground = true, Name = "TowerMagnate.Sim", Priority = ThreadPriority.Normal };
                thread.Start();
            }
        }

        /// <summary>Loads another tower on the simulation thread. The clock stops while it loads and then runs at the speed it had.</summary>
        public void Replace(TowerSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            Send(new Inbound(InboundKind.Replace, source: source));
        }

        public void SetSpeed(int speed)
        {
            if (speed < 0 || speed >= GameClock.Multipliers.Length) throw new ArgumentOutOfRangeException(nameof(speed));
            Send(new Inbound(InboundKind.Speed, value: speed));
        }

        /// <summary>Queues a command. Returns its id: c1, c2, ...</summary>
        public string Submit(Command command, Action<CommandResult> onResult)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var id = NextCommandId();
            Send(new Inbound(InboundKind.Command, id, command, onResult: onResult));
            return id;
        }

        /// <summary>Queues a command given as JSON. It is parsed on the simulation thread; bad JSON is rejected with INVALID_COMMAND.</summary>
        public string SubmitJson(string json, Action<CommandResult> onResult)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var id = NextCommandId();
            Send(new Inbound(InboundKind.CommandJson, id, json: json, onResult: onResult));
            return id;
        }

        public void Ask<T>(SimQuery<T> query, Action<T> onAnswer)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            if (onAnswer == null) throw new ArgumentNullException(nameof(onAnswer));
            Send(new Inbound(InboundKind.Query, query: current =>
            {
                var answer = query.RunInHost(this, current);
                outbound.Enqueue(new Outbound(null, null, null, () => onAnswer(answer)));
            }));
        }

        public void Dev(DevRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            Send(new Inbound(InboundKind.Dev, dev: request));
        }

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
            if (took && publishWanted) wake.Set();
            return took;
        }

        /// <summary>Main thread, once a frame: runs result and answer callbacks and raises EventRaised, in the order the simulation thread produced them.</summary>
        public void DrainResults()
        {
            while (outbound.TryDequeue(out var item))
            {
                if (item.OnResult != null) item.OnResult(item.Result!);
                else if (item.Event != null) EventRaised?.Invoke(item.Event);
                else item.Callback?.Invoke();
            }
        }

        /// <summary>
        /// Stops the simulation thread and waits up to saveTimeout for it to end (the quit save of
        /// Task 18 runs on it in that time). Only the first call does anything.
        /// </summary>
        public void Shutdown(TimeSpan saveTimeout)
        {
            Thread? running;
            lock (lifecycle)
            {
                if (shutDown) return;
                shutDown = true;
                running = thread;
            }
            stopping = true;
            wake.Set();
            running?.Join(saveTimeout);
        }

        public void Dispose()
        {
            Shutdown(TimeSpan.Zero);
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

        void Send(Inbound item)
        {
            inbound.Enqueue(item);
            wake.Set();
        }

        /// <summary>Simulation thread: a copy of the command log, for CommandLogQuery.</summary>
        internal AppliedCommand[] CommandLogCopy() => commandLog.ToArray();

        // ---- Simulation thread ----

        void Run()
        {
            try
            {
                engine = options.Engine ?? EngineApi.CreateEngine(new EngineRules(EngineApi.TowerCommandHandlers, EngineApi.TowerSystems));
                Load(startSource!, options.InitialSpeed, false);
                while (!stopping) Iterate();
            }
            catch (Exception error)
            {
                log.Error("The simulation thread stopped: " + error);
            }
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
                }
            }
            catch (Exception error)
            {
                Fail("The tower stopped at step " + (state?.Step ?? 0) + ": " + error);
            }

            if (dirty && buffer.CanPublish)
            {
                Publish();
                publishWanted = false;
            }
            else if (!stepped && inbound.IsEmpty)
            {
                // TryTakeFrame wakes the thread when a frame waits to be published. Checking CanPublish
                // after setting the flag closes the gap where the take came just before it.
                publishWanted = dirty;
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
                    clock.SetSpeed((int)item.Value, state?.Step ?? 0);
                    dirty = true;
                    return;
                case InboundKind.Replace:
                    Load(item.Source!, clock.Speed, true);
                    return;
                case InboundKind.CommandAt:
                    Schedule(item.Value, new QueuedCommand { Id = item.Id, Command = item.Command! });
                    return;
            }

            if (state == null)
            {
                log.Warning("No tower is loaded; dropped a " + item.Kind + " request" + (item.Id.Length > 0 ? " (" + item.Id + ")" : ""));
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
                    }
                    dirty = true;
                    return;
            }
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
            foreach (var entry in pending)
            {
                var commandResult = entry.Rejected;
                if (commandResult == null)
                {
                    commandResult = result!.Results[next++];
                    commandLog.Add(new AppliedCommand(entry.Queued.Id, step, JsonConvert.SerializeObject(entry.Queued.Command, Serialization.Settings)));
                }
                if (entry.OnResult != null) outbound.Enqueue(new Outbound(entry.OnResult, commandResult, null, null));
            }
            pending.Clear();
            if (result != null) PushEvents(result.Events);
            populationStep = double.NaN;
            dirty = true;
        }

        void StepOnce()
        {
            var current = state!;
            var started = Stopwatch.GetTimestamp();
            var result = engine!.Step(current, Array.Empty<QueuedCommand>(), 1, graph);
            stats.Add((float)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency));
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
            foreach (var engineEvent in events) outbound.Enqueue(new Outbound(null, null, engineEvent, null));
        }

        /// <summary>Loads a tower. The clock is stopped while it loads and set to `speed` once the tower is ready.</summary>
        void Load(TowerSource source, int speed, bool replacing)
        {
            clock.SetSpeed(0, state?.Step ?? 0);
            state = null;
            graph = null;
            pending.Clear();
            commandLog.Clear();
            dev.TowerUnloaded();
            if (replacing) towerEpoch++;
            localOnly = source.LocalOnly;
            phase = HostPhase.Loading;
            dirty = true;
            if (buffer.CanPublish) Publish();

            TowerState loaded;
            try
            {
                loaded = source.Load();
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
            clock.SetSpeed(speed, loaded.Step);
            log.Info("Loaded " + source.Label + " at step " + loaded.Step);
        }

        void Fail(string message)
        {
            log.Error(message);
            state = null;
            graph = null;
            pending.Clear();
            dev.TowerUnloaded();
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
            frame.Speed = clock.Speed;
            frame.Save = localOnly ? SaveStatus.LocalOnly : SaveStatus.Idle;
            var current = state;
            if (current != null)
            {
                var step = current.Step;
                frame.FromStep = lastPublishedStep;
                frame.Step = step;
                frame.HourOfDay = step % EngineClock.StepsPerDay / (EngineClock.StepsPerDay / 24);
                frame.Weather = WeatherCode(Weather.ConditionAt(step));
                frame.StarsPending = held;
                frame.Money = current.Money;
                if (populationStep != step)
                {
                    population = (int)Population.PopulationOf(current).Total;
                    populationStep = step;
                }
                frame.Population = population;
                frame.LagSteps = Math.Max(0, target - step);
                lastPublishedStep = step;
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
            }
            frame.StepMsLast = stats.Last;
            frame.StepMsMedian = stats.Median;
            frame.StepMsMax = stats.Max;
            frame.PublishMs = (float)((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            buffer.Publish();
            dirty = false;
        }

        static byte WeatherCode(string condition) => condition == "rain" ? (byte)2 : condition == "cloudy" ? (byte)1 : (byte)0;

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
