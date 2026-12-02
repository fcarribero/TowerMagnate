using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What one call of `Engine.Step` gives back.</summary>
    public sealed class StepResult
    {
        /// <summary>The state passed in, changed in place.</summary>
        public TowerState State { get; }
        public List<CommandResult> Results { get; }
        public List<EngineEvent> Events { get; }

        public StepResult(TowerState state, List<CommandResult> results, List<EngineEvent> events)
        {
            State = state;
            Results = results;
            Events = events;
        }
    }

    /// <summary>
    /// The tower that handlers and systems change, plus the events so far. TS also carries the
    /// transport graph here; it comes with routing (Task 9).
    /// </summary>
    public sealed class StepContext
    {
        public TowerState State { get; set; }
        public List<EngineEvent> Events { get; }
        /// <summary>What the weekly upkeep took in the current step; it has its own notice.</summary>
        public double? UpkeepCharged { get; set; }

        public StepContext(TowerState state) : this(state, new List<EngineEvent>()) { }

        public StepContext(TowerState state, List<EngineEvent> events)
        {
            State = state;
            Events = events;
        }
    }

    /// <summary>What a command handler may change: only its draft of the tower.</summary>
    public sealed class CommandContext
    {
        public TowerState State { get; set; }

        public CommandContext(TowerState state)
        {
            State = state;
        }
    }

    /// <summary>
    /// A handler's answer: accepted with a cost, a refund and events, or rejected with an error code.
    /// The events are of the types that implement `ICommandEvent`; the pipeline stamps the step and
    /// the command id.
    /// </summary>
    public sealed class CommandOutcome
    {
        public bool Ok { get; }
        public double Cost { get; }
        public double Refund { get; }
        public List<EngineEvent> Events { get; }
        public string? Error { get; }

        private CommandOutcome(bool ok, double cost, double refund, List<EngineEvent> events, string? error)
        {
            Ok = ok;
            Cost = cost;
            Refund = refund;
            Events = events;
            Error = error;
        }

        public static CommandOutcome Accepted(double cost, double refund, List<EngineEvent> events) =>
            new CommandOutcome(true, cost, refund, events, null);

        public static CommandOutcome Rejected(string error) =>
            new CommandOutcome(false, 0, 0, new List<EngineEvent>(), error);
    }

    /// <summary>
    /// Applies one command to the draft, or rejects it. Commands reach the engine from the network, so
    /// a handler checks every field before trusting it. A handler is registered under its command
    /// type and may cast the command to that type.
    /// </summary>
    public delegate CommandOutcome CommandHandler(CommandContext context, Command command);

    /// <summary>Runs once per simulation step, after the step counter has advanced.</summary>
    public delegate void SimulationSystem(StepContext context);

    public sealed class EngineRules
    {
        /// <summary>Handlers by command type. Only looked up, never enumerated.</summary>
        public IReadOnlyDictionary<string, CommandHandler> CommandHandlers { get; }
        public IReadOnlyList<SimulationSystem> Systems { get; }

        public EngineRules(IReadOnlyDictionary<string, CommandHandler> commandHandlers, IReadOnlyList<SimulationSystem> systems)
        {
            CommandHandlers = commandHandlers;
            Systems = systems;
        }
    }

    /// <summary>A tower system with the name the step benches print.</summary>
    public sealed class NamedSystem
    {
        public string Name { get; }
        public SimulationSystem System { get; }

        public NamedSystem(string name, SimulationSystem system)
        {
            Name = name;
            System = system;
        }
    }

    /// <summary>
    /// The engine loop of step.ts. Unlike TS, it changes the state it is given and returns it (spec,
    /// "Calls made during review"). A command still runs on a deep copy, as in TS, so a rejected
    /// command leaves nothing behind; an accepted one is copied back into the state given.
    /// </summary>
    public sealed class Engine
    {
        private readonly EngineRules _rules;

        internal Engine(EngineRules rules)
        {
            _rules = rules;
        }

        /// <summary>Applies the queued commands in order, then runs `steps` simulation steps.</summary>
        public StepResult Step(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            AssertNonNegative(steps, "Step count", nameof(steps));
            var context = new StepContext(state);
            var results = new List<CommandResult>(commands.Count);
            foreach (var queued in commands) results.Add(ApplyCommand(context, queued));
            for (var count = 0; count < steps; count++)
            {
                // A new rating holds the clock until the player accepts it.
                if (context.State.StarsPending == true) break;
                AdvanceOneStep(context);
            }
            Notices.RecordNotices(context.State, context.Events);
            return new StepResult(context.State, results, context.Events);
        }

        public StepResult RunDays(TowerState state, int days)
        {
            AssertNonNegative(days, "Day count", nameof(days));
            return Step(state, Array.Empty<QueuedCommand>(), checked(days * (int)Clock.StepsPerDay));
        }

        private static void AssertNonNegative(int value, string what, string name)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(name, what + " must be a non-negative integer, got " + value);
        }

        private CommandHandler? HandlerFor(Command? command)
        {
            if (command?.Type == null) return null;
            return _rules.CommandHandlers.TryGetValue(command.Type, out var handler) ? handler : null;
        }

        private CommandResult ApplyCommand(StepContext context, QueuedCommand queued)
        {
            if (queued == null) throw new ArgumentException("A queued command is missing", "commands");
            var id = queued.Id;
            var before = context.State;
            var currentStep = before.Step;
            var handler = HandlerFor(queued.Command);
            if (handler == null) return CommandResult.Rejected(id, currentStep, ErrorCodes.InvalidCommand);

            // The handler works on a draft, so what a rejecting handler changed is thrown away and
            // the hooks below can compare the tower before and after the command.
            var draft = new CommandContext(before.Clone());
            var outcome = handler(draft, queued.Command);
            if (!outcome.Ok) return CommandResult.Rejected(id, currentStep, outcome.Error ?? ErrorCodes.InvalidCommand);
            // TODO(Task 11): Shafts.EnableNewlyBackedStops(before, draft.State).
            // TODO(Task 14): outcome.Events.AddRange(Treasure.RollBasementTreasure(draft.State, before.Grid)).
            outcome.Events.AddRange(News.BalanceNegativeNews(draft.State, before.Money));
            before.CopyFrom(draft.State);
            foreach (var engineEvent in outcome.Events)
            {
                if (!(engineEvent is ICommandEvent commandEvent))
                {
                    throw new InvalidOperationException("A " + queued.Command.Type + " handler reported a " + engineEvent.Type + " event, which carries no command id");
                }
                engineEvent.Step = currentStep;
                commandEvent.CommandId = id;
                context.Events.Add(engineEvent);
            }
            return CommandResult.Accepted(id, currentStep, outcome.Cost, outcome.Refund);
        }

        private void AdvanceOneStep(StepContext context)
        {
            var balanceBefore = context.State.Money;
            context.State.Step += 1;
            context.UpkeepCharged = 0;
            var systems = _rules.Systems;
            for (var index = 0; index < systems.Count; index++) systems[index](context);
            context.Events.AddRange(News.BalanceNegativeNews(context.State, balanceBefore, context.UpkeepCharged ?? 0));
        }
    }

    /// <summary>Port of step.ts: the engine factory and the tower's systems in run order.</summary>
    public static class Step
    {
        public static Engine CreateEngine(EngineRules rules) => new Engine(rules);

        /// <summary>
        /// The engine's systems in run order, each with the name the step benches print. Systems and
        /// scheduler hooks not ported yet are left out; the comments name them where they go, for Task 15.
        /// </summary>
        public static readonly IReadOnlyList<NamedSystem> NamedTowerSystems = new[]
        {
            new NamedSystem("scheduler (plans, rolls, payouts)", Scheduler.CreateScheduler(new[]
            {
                // venueSwitchHook, infestationHook,
                Money.LedgerWeekRollHook,
                Money.LedgerDayRollHook,
                // nightReset, weeklyUpkeepHook, loanInterestHook, ...venuePayoutHooks, filmNewsHook,
                // officeRoutine.planHook, venueStaff.planHook, residentRoutine.planHook,
                // hotelGuests.planHook, hotelGuests.nightHook, ...prospects.rollHooks, ...couriers.hooks,
                // vipBookingHook, hotelGuests.bookingHook, hotelGuests.giveUpHook, customers.planHook,
                // customers.nightHook, weddingAttemptHook, maidArrivalHook, policeRosterHook,
                TripLedger.FadeStressCausesHook,
                // constructionEndHook, morningReportHook,
                Reputation.ReputationHook,
                // contractsHook, awardsHook, dataCenterHook, rooftopHook, requestsHook, storyDailyHook,
                // storyArrivalHook,
            })),
            // leases, hotels, condos,
            new NamedSystem("daily grades", UnitEvaluation.CreateDailyGradeSystem()),
            // trek, prospects, couriers, office routine, venue staff, resident routine, hotel guests,
            // housekeeping, police, construction, cleaning, doctors, customers, weddings, elevators,
            new NamedSystem("heat", Heat.HeatSystem),
            // children, scheduler (star check), star promotion,
            new NamedSystem("milestones", Milestones.MilestoneSystem),
            // contracts, requests, events
        };

        public static readonly IReadOnlyList<SimulationSystem> TowerSystems =
            NamedTowerSystems.Select(named => named.System).ToArray();

        /// <summary>The engine with the tower's command handlers and systems (TS `step` and `runDays`).</summary>
        public static readonly Engine TowerEngine =
            CreateEngine(new EngineRules(Commands.TowerCommandHandlers, TowerSystems));

        /// <summary>Applies the queued commands in order, then runs `steps` steps of the tower engine.</summary>
        public static StepResult Run(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps) =>
            TowerEngine.Step(state, commands, steps);

        public static StepResult RunDays(TowerState state, int days) => TowerEngine.RunDays(state, days);
    }
}
