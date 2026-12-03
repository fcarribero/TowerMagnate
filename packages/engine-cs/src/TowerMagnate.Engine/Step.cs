using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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
        /// <summary>Rebuilt after build, resize, demolish and stop commands, never inside the step loop.</summary>
        public TransportGraph Graph { get; }

        public StepResult(TowerState state, List<CommandResult> results, List<EngineEvent> events, TransportGraph graph)
        {
            State = state;
            Results = results;
            Events = events;
            Graph = graph;
        }
    }

    /// <summary>The tower that handlers and systems change, plus the events so far.</summary>
    public sealed class StepContext
    {
        public TowerState State { get; set; }
        public List<EngineEvent> Events { get; }
        /// <summary>The graph of the tower for this step; systems that need one build it when it is missing.</summary>
        public TransportGraph? Graph { get; set; }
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
    /// <remarks>
    /// The transport graph is kept and rebuilt when TS keeps and rebuilds it. TS keeps the graph of
    /// each state a step returned, with the graph inputs of that state, and reuses it on the next step
    /// of that state if the inputs still match. Here the state returned is the state given, so the
    /// same object comes back on every call and its identity alone says nothing about whether it
    /// changed. What decides is the explicit check TS also makes: a graph is reused only when the
    /// state's graph inputs (rows, flights, shafts and their served stops) are the inputs recorded
    /// when the graph was kept, and no layout command succeeded in this call. The inputs recorded
    /// after a call are those of the state at the end of the call, so a later in-place change to the
    /// state (by a caller, or by a disaster that turned cells to ruins) is caught on the next call.
    /// The record is per state object, so a copy of a state, which TS never returned, gets a new graph.
    /// </remarks>
    public sealed class Engine
    {
        private sealed class KeptGraph
        {
            public KeptGraph(TransportGraph graph, GraphInputs inputs)
            {
                Graph = graph;
                Inputs = inputs;
            }

            public TransportGraph Graph { get; }
            public GraphInputs Inputs { get; }
        }

        private readonly EngineRules _rules;

        /// <summary>
        /// The graph kept for each state this engine stepped, with the graph inputs the state had when
        /// the step returned. Only looked up, never enumerated.
        /// </summary>
        private readonly ConditionalWeakTable<TowerState, KeptGraph> _graphsByState = new ConditionalWeakTable<TowerState, KeptGraph>();

        internal Engine(EngineRules rules)
        {
            _rules = rules;
        }

        /// <summary>The graph kept for `state` if its inputs did not change, and those inputs.</summary>
        private KeptGraph? GraphKeptFor(TowerState state)
        {
            if (!_graphsByState.TryGetValue(state, out var kept)) return null;
            return TransportGraph.GraphInputsMatch(state, kept.Inputs) ? kept : null;
        }

        /// <summary>
        /// The graph inputs of the state at the end of the call. TS reuses the inputs it started with
        /// when no command succeeded and the grid object is the same; the C# grid is changed in place,
        /// so the inputs it started with are checked against the state instead, which gives the same
        /// list whenever TS would reuse it.
        /// </summary>
        private static GraphInputs GraphInputsAfter(TowerState after, GraphInputs? inputsBefore)
        {
            return inputsBefore != null && TransportGraph.GraphInputsMatch(after, inputsBefore)
                ? inputsBefore
                : TransportGraph.GraphInputsOf(after);
        }

        /// <summary>
        /// Applies the queued commands in order, then runs `steps` simulation steps. `graph` is the graph
        /// of `state` from an earlier result; without it the engine uses the graph it kept for the state.
        /// </summary>
        public StepResult Step(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps, TransportGraph? graph = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            AssertNonNegative(steps, "Step count", nameof(steps));
            // TS checks the kept graph against the state before the commands run.
            var kept = graph != null ? null : GraphKeptFor(state);
            // A caller that passes the graph still gets the inputs recorded for the state reused when
            // they match at the end, instead of a new list of every row's values on each call.
            var recorded = kept ?? (graph != null && _graphsByState.TryGetValue(state, out var entry) ? entry : null);
            var known = graph ?? kept?.Graph;
            var context = new StepContext(state);
            // TS starts every step call on fresh copies of the state and its people, so the police memos start empty.
            Police.ForgetCaches(state);
            try
            {
                var results = new List<CommandResult>(commands.Count);
                var changesGraph = false;
                for (var index = 0; index < commands.Count; index++)
                {
                    var result = ApplyCommand(context, commands[index]);
                    results.Add(result);
                    if (result.Ok && LayoutChanges.IsLayoutCommand(commands[index].Command?.Type ?? "")) changesGraph = true;
                }
                var currentGraph = known != null && !changesGraph
                    ? known
                    : new TransportGraph(context.State, TransportGraph.ShaftStopsOf(context.State));
                context.Graph = currentGraph;
                for (var count = 0; count < steps; count++)
                {
                    // A new rating holds the clock until the player accepts it.
                    if (context.State.StarsPending == true) break;
                    AdvanceOneStep(context);
                }
                var inputsBefore = recorded != null && !AnyAccepted(results) ? recorded.Inputs : null;
                var inputs = GraphInputsAfter(context.State, inputsBefore);
                if (recorded == null || !ReferenceEquals(recorded.Graph, currentGraph) || !ReferenceEquals(recorded.Inputs, inputs))
                {
                    _graphsByState.AddOrUpdate(context.State, new KeptGraph(currentGraph, inputs));
                }
                Notices.RecordNotices(context.State, context.Events);
                return new StepResult(context.State, results, context.Events, currentGraph);
            }
            finally
            {
                Trek.EndOfCall(context);
            }
        }

        private static bool AnyAccepted(List<CommandResult> results)
        {
            foreach (var result in results)
            {
                if (result.Ok) return true;
            }
            return false;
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
            Shafts.EnableNewlyBackedStops(before, draft.State);
            outcome.Events.AddRange(Treasure.RollBasementTreasure(draft.State, before.Grid));
            outcome.Events.AddRange(News.BalanceNegativeNews(draft.State, before.Money));
            before.CopyFrom(draft.State);
            Police.ForgetCaches(before);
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

        /// <summary>At 03:00 everyone still on a trip ends it, with one more failed attempt.</summary>
        private static readonly ScheduledHook NightReset = TripLedger.CreateNightReset(
            (context, slot) => Trek.CancelTrek(context, slot, nightReset: true),
            (pool, slot) => Trek.IsOnTrek(pool, slot));

        /// <summary>Trips of the daily routines are planned by the routing planner and walked by the trek system.</summary>
        private static readonly RoutineRoutes PlannedRoutes = (_, from, to, context) => Trek.PlannedTripSteps(context, from, to);

        private static readonly RoutineSystems OfficeRoutineSystems = OfficeRoutine.CreateOfficeRoutine(PlannedRoutes, treks: true);

        private static readonly RoutineSystems ResidentRoutineSystems = ResidentRoutine.CreateResidentRoutine(PlannedRoutes, treks: true);

        private static readonly VenueStaffSystems VenueStaffSystems = VenueStaff.CreateVenueStaff();

        private static readonly CustomerSystems CustomerSystems = Customers.CreateCustomers();

        private static readonly ProspectDemand ProspectDemand = Prospects.CreateProspectDemand();

        private static readonly HotelGuestSystems HotelGuestSystems = HotelGuests.CreateHotelGuests();

        private static readonly CourierDemand CourierDemand = Couriers.CreateCouriers();

        private static ScheduledHook[] Hooks(params IReadOnlyList<ScheduledHook>[] groups) => groups.SelectMany(group => group).ToArray();

        /// <summary>The hooks of the first scheduler, in the order step.ts lists them.</summary>
        public static readonly IReadOnlyList<ScheduledHook> TowerHooks = Hooks(
            new[] { VenueStaff.VenueSwitchHook, Infestation.InfestationHook },
            new[] { Money.LedgerWeekRollHook, Money.LedgerDayRollHook, NightReset },
            new[] { Upkeep.WeeklyUpkeepHook, Loans.LoanInterestHook },
            Venues.VenuePayoutHooks,
            new[] { Films.FilmNewsHook, OfficeRoutineSystems.PlanHook, VenueStaffSystems.PlanHook, ResidentRoutineSystems.PlanHook },
            new[] { HotelGuestSystems.PlanHook, HotelGuestSystems.NightHook },
            ProspectDemand.RollHooks,
            CourierDemand.Hooks,
            new[] { Vip.VipBookingHook },
            new[] { HotelGuestSystems.BookingHook, HotelGuestSystems.GiveUpHook },
            new[] { CustomerSystems.PlanHook, CustomerSystems.NightHook },
            new[] { Wedding.WeddingAttemptHook, Housekeeping.MaidArrivalHook, Police.PoliceRosterHook },
            new[]
            {
                TripLedger.FadeStressCausesHook,
                Construction.ConstructionEndHook,
                MorningReport.MorningReportHook,
                Reputation.ReputationHook,
                Contracts.ContractsHook,
                Awards.AwardsHook,
                DataCenters.DataCenterHook,
                Rooftop.RooftopHook,
                Requests.RequestsHook,
                Stories.StoryDailyHook,
                Stories.StoryArrivalHook,
            });

        /// <summary>The engine's systems in run order, each with the name the step benches print.</summary>
        public static readonly IReadOnlyList<NamedSystem> NamedTowerSystems = new[]
        {
            new NamedSystem("scheduler (plans, rolls, payouts)", Scheduler.CreateScheduler(TowerHooks)),
            new NamedSystem("leases", Leases.CreateLeaseSystem(UnitEvaluation.StoredGrade)),
            new NamedSystem("hotels", Hotel.CreateHotelSystem()),
            new NamedSystem("condos", Condos.CreateCondoSystem(UnitEvaluation.StoredGrade)),
            new NamedSystem("daily grades", UnitEvaluation.CreateDailyGradeSystem()),
            new NamedSystem("trek", Trek.CreateTrekSystem()),
            new NamedSystem("prospects", ProspectDemand.System),
            new NamedSystem("couriers", CourierDemand.System),
            new NamedSystem("office routine", OfficeRoutineSystems.System),
            new NamedSystem("venue staff", VenueStaffSystems.System),
            new NamedSystem("resident routine", ResidentRoutineSystems.System),
            new NamedSystem("hotel guests", HotelGuestSystems.System),
            new NamedSystem("housekeeping", Housekeeping.CreateMaidSystem()),
            new NamedSystem("police", Police.CreatePoliceSystem()),
            new NamedSystem("construction", Construction.CreateConstructionSystem()),
            new NamedSystem("cleaning", Cleaning.CreateCleaningSystem()),
            new NamedSystem("doctors", Doctors.CreateDoctorSystem()),
            new NamedSystem("customers", CustomerSystems.System),
            new NamedSystem("weddings", Wedding.WeddingSystem),
            new NamedSystem("elevators", Elevators.CreateElevatorSystem()),
            new NamedSystem("heat", Heat.HeatSystem),
            new NamedSystem("children", Trek.CreateChildSystem()),
            new NamedSystem("scheduler (star check)", Scheduler.CreateScheduler(new[] { Stars.StarCheckHook })),
            new NamedSystem("star promotion", Stars.StarPromotionSystem),
            new NamedSystem("milestones", Milestones.MilestoneSystem),
            new NamedSystem("contracts", Contracts.ContractSystem),
            new NamedSystem("requests", Requests.RequestSystem),
            new NamedSystem("events", Events.EventsPhase),
        };

        public static readonly IReadOnlyList<SimulationSystem> TowerSystems =
            NamedTowerSystems.Select(named => named.System).ToArray();

        /// <summary>The engine with the tower's command handlers and systems (TS `step` and `runDays`).</summary>
        public static readonly Engine TowerEngine =
            CreateEngine(new EngineRules(Commands.TowerCommandHandlers, TowerSystems));

        /// <summary>Applies the queued commands in order, then runs `steps` steps of the tower engine.</summary>
        public static StepResult Run(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps, TransportGraph? graph = null) =>
            TowerEngine.Step(state, commands, steps, graph);

        public static StepResult RunDays(TowerState state, int days) => TowerEngine.RunDays(state, days);
    }
}
