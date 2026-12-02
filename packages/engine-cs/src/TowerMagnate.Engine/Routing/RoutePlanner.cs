using System;
using System.Buffers;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    public sealed class RoutePoint
    {
        public RoutePoint() { }

        public RoutePoint(double level, double x)
        {
            Level = level;
            X = x;
        }

        public double Level { get; set; }
        public double X { get; set; }
    }

    /// <summary>What a trip has already used; the counters live until the trip ends (routing 5.2, R-14).</summary>
    public sealed class TripBudget
    {
        public TripBudget() { }

        public TripBudget(double stairFloors, double escalatorFloors, double rides)
        {
            StairFloors = stairFloors;
            EscalatorFloors = escalatorFloors;
            Rides = rides;
        }

        public double StairFloors { get; set; }
        public double EscalatorFloors { get; set; }
        public double Rides { get; set; }
    }

    public class RouteRequest
    {
        public RoutePoint From { get; set; } = new RoutePoint();
        public RoutePoint To { get; set; } = new RoutePoint();
        /// <summary>One of `UserClasses`.</summary>
        public string UserClass { get; set; } = UserClasses.Other;
        public TripBudget? Budget { get; set; }
        /// <summary>Energy level 1 to 10 of the person; stairs cost more below 6 and less above. Default 6.</summary>
        public double? Energy { get; set; }
    }

    /// <summary>"required" or "optional".</summary>
    public static class TripKinds
    {
        public const string Required = "required";
        public const string Optional = "optional";
    }

    public sealed class TripRequest : RouteRequest
    {
        public string TripKind { get; set; } = TripKinds.Required;
        /// <summary>Where a subway trip goes instead when the subway has no route (routing section 9).</summary>
        public RoutePoint? StreetEntrance { get; set; }

        internal TripRequest With(RoutePoint from, RoutePoint to) => new TripRequest
        {
            From = from,
            To = to,
            UserClass = UserClass,
            Budget = Budget,
            Energy = Energy,
            TripKind = TripKind,
            StreetEntrance = StreetEntrance,
        };
    }

    /// <summary>The ride a person waits for beside a full queue, as the first option of their route.</summary>
    public sealed class WaitedRide
    {
        public double Via { get; set; }
        public double ToLevel { get; set; }
        public double Column { get; set; }
    }

    /// <summary>What a person beside a full queue can compare (routing 8.3).</summary>
    public sealed class RecheckPlan
    {
        public RecheckPlan(double stayCost, RoutePlan? alternative)
        {
            StayCost = stayCost;
            Alternative = alternative;
        }

        /// <summary>Cost of the ride they wait for, with the full-queue surcharge.</summary>
        public double StayCost { get; }
        /// <summary>The best route that does not start with the waited shaft or any shaft in `avoidShafts`.</summary>
        public RoutePlan? Alternative { get; }
    }

    public sealed class RouteStep
    {
        public RouteStep(string kind, string via, int from, int to, double floors)
        {
            Kind = kind;
            Via = via;
            From = from;
            To = to;
            Floors = floors;
        }

        public string Kind { get; }
        public string Via { get; }
        public int From { get; }
        public int To { get; }
        public double Floors { get; }
    }

    public sealed class FirstLeg
    {
        public FirstLeg(string kind, double walkColumns, List<RouteStep> steps)
        {
            Kind = kind;
            WalkColumns = walkColumns;
            Steps = steps;
        }

        /// <summary>"stairs", "escalator" or "ride".</summary>
        public string Kind { get; }
        /// <summary>Columns walked on the current run to reach the first flight or shaft.</summary>
        public double WalkColumns { get; }
        /// <summary>One step per flight of a stair or escalator leg, a single step for a ride.</summary>
        public List<RouteStep> Steps { get; }
    }

    public sealed class RoutePlan
    {
        public RoutePlan(double cost, double transportLegs, double columnsWalked, FirstLeg? firstLeg)
        {
            Cost = cost;
            TransportLegs = transportLegs;
            ColumnsWalked = columnsWalked;
            FirstLeg = firstLeg;
        }

        public double Cost { get; }
        public double TransportLegs { get; }
        public double ColumnsWalked { get; }
        /// <summary>Null when the person is already on the destination's run.</summary>
        public FirstLeg? FirstLeg { get; }
    }

    /// <summary>{ action: "retry", afterSteps } or { action: "cancel" }.</summary>
    public sealed class NoRouteOutcome
    {
        public NoRouteOutcome(string action, double? afterSteps)
        {
            Action = action;
            AfterSteps = afterSteps;
        }

        public string Action { get; }
        /// <summary>Only for "retry".</summary>
        public double? AfterSteps { get; }
    }

    /// <summary>{ kind: "route", plan, switchedToStreet } or { kind: "no-route", outcome }.</summary>
    public sealed class TripPlan
    {
        private TripPlan(string kind, RoutePlan? plan, bool switchedToStreet, NoRouteOutcome? outcome)
        {
            Kind = kind;
            Plan = plan;
            SwitchedToStreet = switchedToStreet;
            Outcome = outcome;
        }

        public string Kind { get; }
        public RoutePlan? Plan { get; }
        public bool SwitchedToStreet { get; }
        public NoRouteOutcome? Outcome { get; }

        public static TripPlan Route(RoutePlan plan, bool switchedToStreet) => new TripPlan("route", plan, switchedToStreet, null);

        public static TripPlan NoRoute(NoRouteOutcome outcome) => new TripPlan("no-route", null, false, outcome);
    }

    /// <summary>Port of the module functions of routing/route-planner.ts; the planner is `TripPlanner`.</summary>
    public static class RoutePlanner
    {
        public static TripBudget NoBudgetUsed => new TripBudget(0, 0, 0);

        /// <summary>What happens to a trip that has no route at the planning step (routing section 9).</summary>
        public static NoRouteOutcome NoRouteOutcome(string tripKind) =>
            tripKind == TripKinds.Required
                ? new NoRouteOutcome("retry", PeopleSchedules.RouteRetrySteps)
                : new NoRouteOutcome("cancel", null);

        /// <summary>The budget after a finished flight or ride (routing R-14).</summary>
        public static TripBudget SpendBudget(TripBudget budget, RouteStep step)
        {
            if (step.Kind == "stairs") return new TripBudget(budget.StairFloors + step.Floors, budget.EscalatorFloors, budget.Rides);
            if (step.Kind == "escalator") return new TripBudget(budget.StairFloors, budget.EscalatorFloors + step.Floors, budget.Rides);
            return new TripBudget(budget.StairFloors, budget.EscalatorFloors, budget.Rides + 1);
        }

        /// <summary>Cost of one stair floor for a person of this energy level.</summary>
        public static double StairFloorCost(double energy) =>
            JsMath.Max(
                Balance.RouteStairFloorMinCost,
                Balance.RouteStairFloorCost + (Balance.NeutralEnergy - energy) * Balance.RouteStairEnergyStep);
    }

    /// <summary>
    /// Route choice of routing sections 5 to 9. The best route from every state to a destination is
    /// computed once and kept until the graph is rebuilt. A plan then only ranks the links of the
    /// start run, so planning at trip start or re-plan stays cheap.
    /// </summary>
    public sealed class TripPlanner
    {
        /// <summary>What makes the cost of the same links differ between people: class and energy level.</summary>
        private sealed class Who
        {
            public string UserClass = UserClasses.Other;
            public double Energy;
            /// <summary>Cost of one stair floor for this person: by energy, and much higher for maids.</summary>
            public double StairCost;
            /// <summary>Cost of a ride on a service shaft: workers pay a fraction of a passenger ride.</summary>
            public double ServiceRideCost;
            /// <summary>One number per class and energy level, for cache keys.</summary>
            public double Profile;
        }

        private struct Counters
        {
            public double Stairs;
            public double Escalator;
            public double Rides;
        }

        /// <summary>
        /// Best remaining value from every state, for one destination run and user class. Destinations
        /// on the same run that lie beyond all of its nodes on the same side differ only by the columns
        /// walked at the end, so they share the table of the nearest such point and add the difference.
        /// </summary>
        private sealed class DestinationTable
        {
            public DestinationTable(RoutePoint point, int run, Who who)
            {
                Point = point;
                Run = run;
                Who = who;
            }

            public RoutePoint Point { get; }
            public int Run { get; }
            public Who Who { get; }
            public Dictionary<double, double> Values { get; } = new Dictionary<double, double>();
        }

        private sealed class FirstOption
        {
            public FirstOption(double value, double viaNumber, GraphNode entry, Link link)
            {
                Value = value;
                ViaNumber = viaNumber;
                Entry = entry;
                Link = link;
            }

            public double Value { get; }
            /// <summary>Number of the link's transport id, for the tie break.</summary>
            public double ViaNumber { get; }
            public GraphNode Entry { get; }
            public Link Link { get; }
        }

        /// <summary>A link reachable by walking to `entry` on its run; the same for every state, so built once.</summary>
        private sealed class RunOption
        {
            public int Entry;
            public double X;
            public Link Link = null!;
            public int KindAfter;
            /// <summary>Table key of the target node and previous leg, before the counters are added.</summary>
            public double TargetKey;
            /// <summary>What the code gains when the leg is taken.</summary>
            public double CodeDelta;
            /// <summary>Floors of stairs and escalator and rides the leg adds to the counters.</summary>
            public double StairFloors;
            public double EscalatorFloors;
            public double Rides;
            /// <summary>Whether a ride before this one adds the transfer cost.</summary>
            public bool Transferable;
            /// <summary>Leg cost for a first ride and, for stairs, for a flight that joins the leg in progress.</summary>
            public double Cost;
            public double MergedCost;
        }

        /// <summary>The nodes and options of a run in column order, so one sweep ranks every node's options.</summary>
        private sealed class RunByX
        {
            public int[] Nodes = Array.Empty<int>();
            public double[] NodeX = Array.Empty<double>();
            public RunOption[] Options = Array.Empty<RunOption>();
            /// <summary>The options as parallel arrays, in the same order, for the hot loop.</summary>
            public double[] Columns = Array.Empty<double>();
            public double[] TargetKeys = Array.Empty<double>();
            public double[] CodeDeltas = Array.Empty<double>();
            public double[] StairFloors = Array.Empty<double>();
            public double[] EscalatorFloors = Array.Empty<double>();
            public double[] Rides = Array.Empty<double>();
            public bool[] Transferable = Array.Empty<bool>();
            public int[] KindsAfter = Array.Empty<int>();
            public double[] FirstCosts = Array.Empty<double>();
            public double[] MergedCosts = Array.Empty<double>();
        }

        private const double Classes = 3;
        private static readonly double Profiles = Classes * Balance.MaxEnergyLevel;

        /*
         * A route value is one number so that comparing values is comparing cost, then transport legs,
         * then columns walked, then the level where the leg in progress ends (routing 7.2, rules 1, 2, 5).
         * Values add up along a route as long as each field stays inside its width.
         */
        private const double EndRange = 128;
        private const double ColumnRange = 8192;
        private const double LegRange = 16;
        private const double EndOffset = 10;

        private const double CostUnitInPrefix = LegRange * ColumnRange;
        /// <summary>What one column of walking adds to a value: one column and its cost.</summary>
        private const double ColumnUnit = EndRange * (1 + Balance.RouteWalkColumnCost * CostUnitInPrefix);

        private const int AfterStairs = 1;
        private const int AfterEscalator = 2;
        private const int AfterRide = 3;

        /*
         * Counters packed in one integer: stair floors in bits 5-6, escalator floors in bits 2-4 and rides
         * in bits 0-1. The trip limits (3, 7, 3) keep each field inside its bits.
         */
        private const double StairFloorUnit = 32;
        private const double EscalatorFloorUnit = 4;

        private const double StatesPerNode = (Balance.MaxStairFloorsPerTrip + 1) * 8 * 4 * 4;

        private const int MaxCachedDestinations = 4096;
        private const int MaxCachedFirstOptions = 65536;

        private static readonly double[] NoShafts = Array.Empty<double>();

        private readonly TransportGraph _graph;
        private double _revision = -1;
        private readonly Dictionary<(double Profile, double Run, double Shared), DestinationTable> _tables =
            new Dictionary<(double Profile, double Run, double Shared), DestinationTable>();
        private readonly Dictionary<FirstOptionsKey, List<FirstOption>> _firstOptions =
            new Dictionary<FirstOptionsKey, List<FirstOption>>();
        private readonly Dictionary<double, List<RunOption>> _runOptions = new Dictionary<double, List<RunOption>>();
        private readonly Dictionary<double, RunByX> _runsByX = new Dictionary<double, RunByX>();
        private readonly Dictionary<int, (double First, double Last)> _runEnds = new Dictionary<int, (double First, double Last)>();
        private readonly Dictionary<double, double?> _groups = new Dictionary<double, double?>();
        private readonly Comparison<FirstOption> _compareOptions;

        public TripPlanner(TransportGraph graph)
        {
            _graph = graph;
            _compareOptions = CompareOptions;
        }

        private static double ClassIndex(string userClass)
        {
            if (userClass == UserClasses.Maid) return 1;
            return userClass == UserClasses.Worker ? 2 : 0;
        }

        private static Who WhoOf(string userClass, double? energy)
        {
            var level = JsMath.Min(
                Balance.MaxEnergyLevel,
                JsMath.Max(Balance.MinEnergyLevel, JsMath.Round(energy ?? Balance.NeutralEnergy)));
            return new Who
            {
                UserClass = userClass,
                Energy = level,
                StairCost = RoutePlanner.StairFloorCost(level) * (userClass == UserClasses.Maid ? Balance.RouteMaidStairFactor : 1),
                ServiceRideCost = userClass == UserClasses.Other
                    ? Balance.RouteRideCost
                    : Balance.RouteRideCost * Balance.RouteWorkerServiceRideFactor,
                Profile = ClassIndex(userClass) + Classes * (level - Balance.MinEnergyLevel),
            };
        }

        private static double Pack(double cost, double legs, double columns, double end)
        {
            var walking = columns * Balance.RouteWalkColumnCost;
            return (((cost + walking) * LegRange + legs) * ColumnRange + columns) * EndRange + end;
        }

        private static double WithoutEnd(double value) => Math.Floor(value / EndRange) * EndRange;

        /// <summary>The cost, legs and columns part of a value.</summary>
        private static double PrefixOf(double value) => Math.Floor(value / EndRange);

        private static double CostOf(double value) => Math.Floor(value / (EndRange * ColumnRange * LegRange));

        private static double LegsOf(double value) => Math.Floor(value / (EndRange * ColumnRange)) % LegRange;

        private static double ColumnsOf(double value) => Math.Floor(value / EndRange) % ColumnRange;

        private static int PreviousLegOf(Link link)
        {
            if (link.IsStairs) return AfterStairs;
            if (link.IsEscalator) return AfterEscalator;
            return AfterRide;
        }

        private static bool IsWalkedLeg(int previous) => previous == AfterStairs || previous == AfterEscalator;

        /// <summary>Tie break 3 (routing 7.2): escalator, then ride, then stairs.</summary>
        private static double FirstLegRank(Link link)
        {
            if (link.IsEscalator) return 0;
            return link.IsStairs ? 2 : 1;
        }

        private static double IdNumber(string id) => Units.UnitNumber(id);

        private static Counters CountersOf(RouteRequest request)
        {
            var budget = request.Budget;
            return budget == null
                ? new Counters()
                : new Counters { Stairs = budget.StairFloors, Escalator = budget.EscalatorFloors, Rides = budget.Rides };
        }

        private static double CounterCode(Counters counters) =>
            counters.Stairs * StairFloorUnit + counters.Escalator * EscalatorFloorUnit + counters.Rides;

        private static int Bits(double code) => JsMath.ToInt32(code);

        private static double RidesIn(double code) => Bits(code) & 3;

        private static bool WithinCodeBudget(Link link, double code)
        {
            if (link.IsStairs) return (Bits(code) >> 5) + link.Floors <= Balance.MaxStairFloorsPerTrip;
            if (link.IsEscalator) return ((Bits(code) >> 2) & 7) + link.Floors <= Balance.MaxEscalatorFloorsPerTrip;
            return (Bits(code) & 3) + 1 <= Balance.MaxRidesPerTrip;
        }

        private static double CodeAfter(Link link, double code)
        {
            if (link.IsStairs) return code + link.Floors * StairFloorUnit;
            if (link.IsEscalator) return code + link.Floors * EscalatorFloorUnit;
            return code + 1;
        }

        private static double CounterKey(double code, int previous) => code * 4 + previous;

        private static double LegCost(Link link, double rides, bool merges, Who who)
        {
            if (link.IsEscalator) return Balance.RouteFloorCost * link.Floors + Balance.RouteEscalatorLegCost;
            if (link.IsStairs) return who.StairCost * link.Floors + (merges ? 0 : Balance.RouteStairLegCost);
            var ride = link.IsService ? who.ServiceRideCost : Balance.RouteRideCost;
            var stops = Balance.RouteStopPassedCost * link.StopsPassed;
            return ride + stops + (rides >= 1 ? Balance.RouteTransferCost : 0);
        }

        private static bool WithinBudget(Link link, Counters counters)
        {
            if (link.IsStairs) return counters.Stairs + link.Floors <= Balance.MaxStairFloorsPerTrip;
            if (link.IsEscalator) return counters.Escalator + link.Floors <= Balance.MaxEscalatorFloorsPerTrip;
            return counters.Rides + 1 <= Balance.MaxRidesPerTrip;
        }

        private static bool Includes(IReadOnlyList<double> values, double value)
        {
            for (var index = 0; index < values.Count; index++)
            {
                // Array.prototype.includes: SameValueZero, so NaN finds NaN.
                var candidate = values[index];
                if (candidate == value || (double.IsNaN(candidate) && double.IsNaN(value))) return true;
            }
            return false;
        }

        private static int Sign(double difference) => difference < 0 ? -1 : difference > 0 ? 1 : 0;

        /// <summary>
        /// The cheapest valid route, or null when there is none (routing 7.1, 7.2). A route may not
        /// start at a shaft of `avoidShafts` (the shafts a person left in this trip, routing 8.4).
        /// </summary>
        public RoutePlan? Plan(TowerState state, RouteRequest request, IReadOnlyList<double>? avoidShafts = null)
        {
            var avoid = avoidShafts ?? NoShafts;
            DropStaleCaches();
            var startRun = _graph.RunAtCell(request.From.Level, request.From.X);
            var goalRun = _graph.RunAtCell(request.To.Level, request.To.X);
            if (startRun == null || goalRun == null) return null;

            if (startRun.Id == goalRun.Id)
            {
                var walk = Math.Abs(request.From.X - request.To.X);
                return new RoutePlan(0, 0, walk, null);
            }

            var counters = CountersOf(request);
            var who = WhoOf(request.UserClass, request.Energy);
            var (table, extraColumns) = TableFor(request.To, goalRun.Id, who);
            var options = OptionsFor(table, extraColumns, request, startRun.Id, counters);
            var chosen = PickWithQueues(state, options, avoid);
            if (chosen == null) return null;
            return Describe(table, request, chosen, counters, state);
        }

        /// <summary>
        /// Routing 8.3 for a person beside a full queue: what waiting for `waited` costs and the best
        /// route that starts at none of `avoidShafts`. Null when the waited ride is not among the
        /// options of the start run, or the person is already on the destination's run.
        /// </summary>
        public RecheckPlan? PlanRecheck(TowerState state, RouteRequest request, WaitedRide waited, IReadOnlyList<double> avoidShafts)
        {
            DropStaleCaches();
            var startRun = _graph.RunAtCell(request.From.Level, request.From.X);
            var goalRun = _graph.RunAtCell(request.To.Level, request.To.X);
            if (startRun == null || goalRun == null || startRun.Id == goalRun.Id) return null;

            var counters = CountersOf(request);
            var who = WhoOf(request.UserClass, request.Energy);
            var (table, extraColumns) = TableFor(request.To, goalRun.Id, who);
            var options = OptionsFor(table, extraColumns, request, startRun.Id, counters);
            FirstOption? waitedOption = null;
            foreach (var option in options)
            {
                if (IsWaitedRide(option, waited))
                {
                    waitedOption = option;
                    break;
                }
            }
            if (waitedOption == null) return null;
            var stayCost = CostOf(waitedOption.Value) + QueueSurcharge(state, waitedOption);
            var avoid = new List<double>(avoidShafts.Count + 1) { waited.Via };
            avoid.AddRange(avoidShafts);
            var chosen = PickWithQueues(state, options, avoid);
            var alternative = chosen == null ? null : Describe(table, request, chosen, counters, state);
            return new RecheckPlan(stayCost, alternative);
        }

        private bool IsWaitedRide(FirstOption option, WaitedRide waited)
        {
            var link = option.Link;
            return link.IsRide &&
                option.ViaNumber == waited.Via &&
                option.Entry.X == waited.Column &&
                _graph.Node(link.To).Level == waited.ToLevel;
        }

        /// <summary>Route cost for choosing a venue: a new trip, so every counter is zero (routing 7.3).</summary>
        public double? RouteCost(TowerState state, RoutePoint from, RoutePoint to, string userClass) =>
            Plan(state, new RouteRequest { From = from, To = to, UserClass = userClass })?.Cost;

        /// <summary>Plans a trip, switching a subway trip to the street when the subway has no route.</summary>
        public TripPlan PlanTrip(TowerState state, TripRequest trip)
        {
            var plan = Plan(state, trip);
            if (plan != null) return TripPlan.Route(plan, false);

            var street = trip.StreetEntrance;
            if (street != null)
            {
                var switched = ReplaceSubwayEnd(trip, street);
                if (switched != null)
                {
                    var streetPlan = Plan(state, switched);
                    if (streetPlan != null) return TripPlan.Route(streetPlan, true);
                    return TripPlan.NoRoute(RoutePlanner.NoRouteOutcome(trip.TripKind));
                }
            }
            return TripPlan.NoRoute(RoutePlanner.NoRouteOutcome(trip.TripKind));
        }

        private TripRequest? ReplaceSubwayEnd(TripRequest trip, RoutePoint street)
        {
            if (IsSubwayEntrance(trip.From)) return trip.With(street, trip.To);
            if (IsSubwayEntrance(trip.To)) return trip.With(trip.From, street);
            return null;
        }

        private bool IsSubwayEntrance(RoutePoint point)
        {
            var node = _graph.NodeAtCell(point.Level, point.X);
            return node != null && node.Roles.Contains("subway-entrance");
        }

        private void DropStaleCaches()
        {
            if (_revision == _graph.Revision) return;
            _revision = _graph.Revision;
            _tables.Clear();
            _firstOptions.Clear();
            _runOptions.Clear();
            _runsByX.Clear();
            _runEnds.Clear();
            _groups.Clear();
        }

        /// <summary>
        /// A number that is the same for two destinations exactly when they share a destination table.
        /// Plans to such destinations from the same start and budget choose the same first leg and
        /// differ only in columns walked. Null when the point is on no walkable run.
        /// </summary>
        public double? DestinationGroup(RoutePoint to, string userClass, double? energy = null)
        {
            DropStaleCaches();
            var profile = WhoOf(userClass, energy).Profile;
            var key = ((to.Level - Levels.LowestLevel) * (Levels.LastColumn + 1) + to.X) * Profiles + profile;
            if (!_groups.TryGetValue(key, out var group))
            {
                var run = _graph.RunAtCell(to.Level, to.X);
                var shared = run != null && run.Nodes.Count > 0 ? SharedColumn(run.Id, to.X) : 0;
                group = run != null ? (run.Id * ColumnRange + shared) * Profiles + profile : (double?)null;
                _groups[key] = group;
            }
            return group;
        }

        /// <summary>The column whose table a destination at `x` on `run` uses.</summary>
        private double SharedColumn(int run, double x)
        {
            if (!_runEnds.TryGetValue(run, out var ends))
            {
                // Math.min and Math.max of no columns are Infinity and -Infinity.
                var first = double.PositiveInfinity;
                var last = double.NegativeInfinity;
                foreach (var id in _graph.Run(run).Nodes)
                {
                    var nodeX = _graph.Node(id).X;
                    first = JsMath.Min(first, nodeX);
                    last = JsMath.Max(last, nodeX);
                }
                ends = (first, last);
                _runEnds[run] = ends;
            }
            return x >= ends.Last ? ends.Last : x <= ends.First ? ends.First : x;
        }

        private List<RunOption> RunOptionsOf(int run, Who who)
        {
            var key = run * Profiles + who.Profile;
            if (!_runOptions.TryGetValue(key, out var options))
            {
                options = new List<RunOption>();
                foreach (var entryId in _graph.Run(run).Nodes)
                {
                    var x = _graph.Node(entryId).X;
                    var links = _graph.Neighbours(entryId, who.UserClass);
                    for (var index = 0; index < links.Count; index++)
                    {
                        var link = links[index];
                        options.Add(new RunOption
                        {
                            Entry = entryId,
                            X = x,
                            Link = link,
                            KindAfter = PreviousLegOf(link),
                            TargetKey = link.To * StatesPerNode + PreviousLegOf(link),
                            CodeDelta = CodeAfter(link, 0),
                            StairFloors = link.IsStairs ? link.Floors : 0,
                            EscalatorFloors = link.IsEscalator ? link.Floors : 0,
                            Rides = link.IsStairs || link.IsEscalator ? 0 : 1,
                            Transferable = !link.IsStairs && !link.IsEscalator,
                            Cost = LegCost(link, 0, false, who),
                            MergedCost = LegCost(link, 0, true, who),
                        });
                    }
                }
                _runOptions[key] = options;
            }
            return options;
        }

        private (DestinationTable Table, double ExtraColumns) TableFor(RoutePoint point, int run, Who who)
        {
            var shared = SharedColumn(run, point.X);
            var key = (who.Profile, (double)run, shared);
            if (!_tables.TryGetValue(key, out var table))
            {
                if (_tables.Count >= MaxCachedDestinations) _tables.Clear();
                table = new DestinationTable(new RoutePoint(point.Level, shared), run, who);
                _tables[key] = table;
            }
            return (table, Math.Abs(point.X - shared));
        }

        private readonly struct FirstOptionsKey : IEquatable<FirstOptionsKey>
        {
            private readonly double _profile;
            private readonly double _toLevel;
            private readonly double _toX;
            private readonly double _fromLevel;
            private readonly double _fromX;
            private readonly double _stairs;
            private readonly double _escalator;
            private readonly double _rides;

            public FirstOptionsKey(double profile, RouteRequest request, Counters counters)
            {
                _profile = profile;
                _toLevel = request.To.Level;
                _toX = request.To.X;
                _fromLevel = request.From.Level;
                _fromX = request.From.X;
                _stairs = counters.Stairs;
                _escalator = counters.Escalator;
                _rides = counters.Rides;
            }

            public bool Equals(FirstOptionsKey other) =>
                _profile.Equals(other._profile) && _toLevel.Equals(other._toLevel) && _toX.Equals(other._toX) &&
                _fromLevel.Equals(other._fromLevel) && _fromX.Equals(other._fromX) && _stairs.Equals(other._stairs) &&
                _escalator.Equals(other._escalator) && _rides.Equals(other._rides);

            public override bool Equals(object? obj) => obj is FirstOptionsKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = _profile.GetHashCode();
                    hash = hash * 397 ^ _toLevel.GetHashCode();
                    hash = hash * 397 ^ _toX.GetHashCode();
                    hash = hash * 397 ^ _fromLevel.GetHashCode();
                    hash = hash * 397 ^ _fromX.GetHashCode();
                    hash = hash * 397 ^ _stairs.GetHashCode();
                    hash = hash * 397 ^ _escalator.GetHashCode();
                    return hash * 397 ^ _rides.GetHashCode();
                }
            }
        }

        /// <summary>Every way to start the trip from the start run, best first by base value and tie breaks.</summary>
        private List<FirstOption> OptionsFor(DestinationTable table, double extraColumns, RouteRequest request, int startRun, Counters counters)
        {
            var from = request.From;
            var key = new FirstOptionsKey(table.Who.Profile, request, counters);
            if (_firstOptions.TryGetValue(key, out var cached)) return cached;

            var startCode = CounterCode(counters);
            var options = new List<FirstOption>();
            foreach (var nodeId in _graph.Run(startRun).Nodes)
            {
                var entry = _graph.Node(nodeId);
                var walk = Math.Abs(entry.X - from.X);
                var links = _graph.Neighbours(nodeId, table.Who.UserClass);
                for (var index = 0; index < links.Count; index++)
                {
                    var link = links[index];
                    if (!WithinBudget(link, counters)) continue;
                    var previous = PreviousLegOf(link);
                    var shared = ValueAt(table, link.To, CodeAfter(link, startCode), previous);
                    if (shared == double.PositiveInfinity) continue;
                    var rest = shared + extraColumns * ColumnUnit;
                    var own = Pack(LegCost(link, counters.Rides, false, table.Who), 1, walk, 0);
                    var value = IsWalkedLeg(previous)
                        ? own + rest
                        : own + WithoutEnd(rest) + EndOf(link.To);
                    options.Add(new FirstOption(value, IdNumber(link.Via), entry, link));
                }
            }
            JsArray.StableSort(options, _compareOptions);
            if (_firstOptions.Count >= MaxCachedFirstOptions) _firstOptions.Clear();
            _firstOptions[key] = options;
            return options;
        }

        private double EndOf(int node) => TransportGraph.FloorIndex(_graph.Node(node).Level) + EndOffset;

        /// <summary>Routing 7.2 rules 1 to 5 on first legs: value, then kind, then transport id, then end level.</summary>
        private int CompareOptions(FirstOption a, FirstOption b) =>
            CompareAdjusted(a, PrefixOf(a.Value), b, PrefixOf(b.Value));

        private static int CompareAdjusted(FirstOption a, double aPrefix, FirstOption b, double bPrefix)
        {
            if (aPrefix != bPrefix) return Sign(aPrefix - bPrefix);
            var rank = FirstLegRank(a.Link) - FirstLegRank(b.Link);
            if (rank != 0) return Sign(rank);
            var id = a.ViaNumber - b.ViaNumber;
            // JS `id !== 0` is true for NaN, and a NaN comparator result counts as equal.
            if (id != 0) return Sign(id);
            return Sign((a.Value % EndRange) - (b.Value % EndRange));
        }

        /// <summary>The best option once full queues on the start run add their surcharge (routing R-12).</summary>
        private FirstOption? PickWithQueues(TowerState state, List<FirstOption> options, IReadOnlyList<double> avoidShafts)
        {
            FirstOption? best = null;
            var bestPrefix = double.PositiveInfinity;
            foreach (var option in options)
            {
                if (avoidShafts.Count > 0 && StartsAtShaft(option, avoidShafts)) continue;
                var basePrefix = PrefixOf(option.Value);
                if (best != null && basePrefix > bestPrefix) break;
                var adjusted = basePrefix + QueueSurcharge(state, option) * CostUnitInPrefix;
                if (best == null || CompareAdjusted(option, adjusted, best, bestPrefix) < 0)
                {
                    best = option;
                    bestPrefix = adjusted;
                }
            }
            return best;
        }

        private static bool StartsAtShaft(FirstOption option, IReadOnlyList<double> shafts) =>
            option.Link.IsRide && Includes(shafts, option.ViaNumber);

        private double QueueSurcharge(TowerState state, FirstOption option)
        {
            var link = option.Link;
            if (link.IsStairs || link.IsEscalator) return 0;
            if (!state.Shafts.TryGetValue(link.Via, out var shaft) || shaft == null) return 0;
            var target = _graph.Node(link.To);
            var direction = TransportGraph.FloorIndex(target.Level) > TransportGraph.FloorIndex(option.Entry.Level) ? "up" : "down";
            return ElevatorQueues.QueueRouteCost(shaft, option.Entry.Level, direction);
        }

        private RoutePlan Describe(DestinationTable table, RouteRequest request, FirstOption chosen, Counters counters, TowerState state)
        {
            var link = chosen.Link;
            var surcharge = QueueSurcharge(state, chosen);
            var walk = Math.Abs(chosen.Entry.X - request.From.X);
            var steps = new List<RouteStep> { StepOf(chosen.Entry.Id, link) };
            if (!link.IsEscalator && !link.IsStairs) return PlanOf(chosen, surcharge, walk, steps, "ride");
            ExtendChain(table, steps, CodeAfter(link, CounterCode(counters)), link.Kind, link.To);
            return PlanOf(chosen, surcharge, walk, steps, link.Kind);
        }

        private static RoutePlan PlanOf(FirstOption chosen, double surcharge, double walk, List<RouteStep> steps, string kind) =>
            new RoutePlan(
                CostOf(chosen.Value) + surcharge,
                LegsOf(chosen.Value),
                ColumnsOf(chosen.Value),
                new FirstLeg(kind, walk, steps));

        private static RouteStep StepOf(int from, Link link) => new RouteStep(link.Kind, link.Via, from, link.To, link.Floors);

        /// <summary>Follows the best continuation while it is another flight of the same kind.</summary>
        private void ExtendChain(DestinationTable table, List<RouteStep> steps, double code, string kind, int at)
        {
            var previous = kind == "stairs" ? AfterStairs : kind == "escalator" ? AfterEscalator : AfterRide;
            var current = at;
            var used = code;
            for (;;)
            {
                var next = BestContinuation(table, current, used, previous);
                if (next == null || next.Value.Link.Kind != kind) return;
                steps.Add(StepOf(next.Value.Entry, next.Value.Link));
                used = CodeAfter(next.Value.Link, used);
                current = next.Value.Link.To;
            }
        }

        /// <summary>
        /// The first move from `at`, in the order of the TS `eachOption`, whose value is the best value
        /// there. The finish move has no link, so it is never the answer. Every option is still looked
        /// up, as the TS visit does, so the table fills the same way.
        /// </summary>
        private (int Entry, Link Link)? BestContinuation(DestinationTable table, int at, double code, int previous)
        {
            var target = ValueAt(table, at, code, previous);
            if (target == double.PositiveInfinity) return null;
            (int Entry, Link Link)? found = null;
            var here = _graph.Node(at);
            var walked = IsWalkedLeg(previous);
            var chainEnd = walked ? EndOf(at) : 0;
            var rides = RidesIn(code);
            var options = RunOptionsOf(here.Run, table.Who);
            for (var index = 0; index < options.Count; index++)
            {
                var option = options[index];
                var link = option.Link;
                if (!WithinCodeBudget(link, code)) continue;
                var merges = option.KindAfter == previous && walked;
                var rest = ValueAt(table, link.To, CodeAfter(link, code), option.KindAfter);
                if (rest == double.PositiveInfinity) continue;
                var own = Pack(LegCost(link, rides, merges, table.Who), merges ? 0 : 1, Math.Abs(option.X - here.X), 0);
                var value = merges ? own + rest : own + WithoutEnd(rest) + chainEnd;
                if (found == null && value == target) found = (option.Entry, link);
            }
            return found;
        }

        private double ValueAt(DestinationTable table, int at, double code, int previous)
        {
            var key = at * StatesPerNode + CounterKey(code, previous);
            if (table.Values.TryGetValue(key, out var known)) return known;
            var here = _graph.Node(at);
            if (here.Run == table.Run)
            {
                // Finishing costs nothing and every other move costs something, so it always wins.
                var chainEnd = IsWalkedLeg(previous) ? EndOf(at) : 0;
                var best = Pack(0, 0, Math.Abs(here.X - table.Point.X), chainEnd);
                table.Values[key] = best;
                return best;
            }
            FillRunValues(table, here.Run, code, previous);
            return table.Values[key];
        }

        private RunByX RunByXOf(int run, Who who)
        {
            var key = run * Profiles + who.Profile;
            if (!_runsByX.TryGetValue(key, out var sorted))
            {
                var nodes = new List<int>(_graph.Run(run).Nodes);
                JsArray.StableSort(nodes, (a, b) =>
                {
                    var byX = _graph.Node(a).X - _graph.Node(b).X;
                    return byX != 0 && !double.IsNaN(byX) ? Sign(byX) : a - b;
                });
                var options = new List<RunOption>(RunOptionsOf(run, who));
                JsArray.StableSort(options, (a, b) => Sign(a.X - b.X));
                var count = options.Count;
                sorted = new RunByX
                {
                    Nodes = nodes.ToArray(),
                    NodeX = new double[nodes.Count],
                    Options = options.ToArray(),
                    Columns = new double[count],
                    TargetKeys = new double[count],
                    CodeDeltas = new double[count],
                    StairFloors = new double[count],
                    EscalatorFloors = new double[count],
                    Rides = new double[count],
                    Transferable = new bool[count],
                    KindsAfter = new int[count],
                    FirstCosts = new double[count],
                    MergedCosts = new double[count],
                };
                for (var index = 0; index < nodes.Count; index++) sorted.NodeX[index] = _graph.Node(nodes[index]).X;
                for (var index = 0; index < count; index++)
                {
                    var option = options[index];
                    sorted.Columns[index] = option.X;
                    sorted.TargetKeys[index] = option.TargetKey;
                    // The TS arrays are typed: the code delta and floors are Uint8Array entries.
                    sorted.CodeDeltas[index] = (byte)JsMath.ToUint32(option.CodeDelta);
                    sorted.StairFloors[index] = (byte)JsMath.ToUint32(option.StairFloors);
                    sorted.EscalatorFloors[index] = (byte)JsMath.ToUint32(option.EscalatorFloors);
                    sorted.Rides[index] = (byte)JsMath.ToUint32(option.Rides);
                    sorted.Transferable[index] = option.Transferable;
                    sorted.KindsAfter[index] = option.KindAfter;
                    sorted.FirstCosts[index] = option.Cost;
                    sorted.MergedCosts[index] = option.MergedCost;
                }
                _runsByX[key] = sorted;
            }
            return sorted;
        }

        /// <summary>
        /// The best value of every node on a run for one counter code and previous leg, all in one pass.
        /// Walking to a link costs the distance in columns, so each node's best option comes from a sweep
        /// over the options on either side of it instead of a loop over all of them.
        /// </summary>
        private void FillRunValues(DestinationTable table, int run, double code, int previous)
        {
            var runX = RunByXOf(run, table.Who);
            var nodes = runX.Nodes;
            var nodeX = runX.NodeX;
            var options = runX.Options;
            var walked = IsWalkedLeg(previous);
            var rides = RidesIn(code);
            var stairs = Bits(code) >> 5;
            var escalators = (Bits(code) >> 2) & 7;
            var values = table.Values;
            // Looking up the rest of a move can fill other runs, so every call owns its buffers. They
            // are rented, and only the entries written in this call are read.
            var optionCount = options.Length;
            var xs = ArrayPool<double>.Shared.Rent(optionCount);
            var bases = ArrayPool<double>.Shared.Rent(optionCount);
            var joins = ArrayPool<bool>.Shared.Rent(optionCount);
            try
            {
                var valid = 0;
                for (var index = 0; index < optionCount; index++)
                {
                    if (stairs + runX.StairFloors[index] > Balance.MaxStairFloorsPerTrip) continue;
                    if (escalators + runX.EscalatorFloors[index] > Balance.MaxEscalatorFloorsPerTrip) continue;
                    if (rides + runX.Rides[index] > Balance.MaxRidesPerTrip) continue;
                    var nextCode = code + runX.CodeDeltas[index];
                    var kindAfter = runX.KindsAfter[index];
                    if (!values.TryGetValue(runX.TargetKeys[index] + nextCode * 4, out var rest))
                    {
                        rest = ValueAt(table, options[index].Link.To, nextCode, kindAfter);
                    }
                    if (rest == double.PositiveInfinity) continue;
                    var merges = kindAfter == previous && walked;
                    var transfer = runX.Transferable[index] && rides >= 1;
                    var cost = (merges ? runX.MergedCosts[index] : runX.FirstCosts[index]) +
                        (transfer ? Balance.RouteTransferCost : 0);
                    var own = Pack(cost, merges ? 0 : 1, 0, 0);
                    xs[valid] = runX.Columns[index];
                    bases[valid] = merges ? own + rest : own + WithoutEnd(rest);
                    joins[valid] = merges;
                    valid++;
                }

                var count = nodes.Length;
                var best = ArrayPool<double>.Shared.Rent(count);
                try
                {
                    var leftJoin = double.PositiveInfinity;
                    var leftNew = double.PositiveInfinity;
                    var next = 0;
                    for (var index = 0; index < count; index++)
                    {
                        var x = nodeX[index];
                        for (; next < valid && xs[next] <= x; next++)
                        {
                            var shifted = bases[next] - xs[next] * ColumnUnit;
                            if (joins[next]) leftJoin = JsMath.Min(leftJoin, shifted);
                            else leftNew = JsMath.Min(leftNew, shifted);
                        }
                        var end = ChainEndIf(walked, nodes[index]);
                        best[index] = JsMath.Min(leftJoin, leftNew + end) + x * ColumnUnit;
                    }
                    var rightJoin = double.PositiveInfinity;
                    var rightNew = double.PositiveInfinity;
                    next = valid - 1;
                    for (var index = count - 1; index >= 0; index--)
                    {
                        var x = nodeX[index];
                        for (; next >= 0 && xs[next] >= x; next--)
                        {
                            var shifted = bases[next] + xs[next] * ColumnUnit;
                            if (joins[next]) rightJoin = JsMath.Min(rightJoin, shifted);
                            else rightNew = JsMath.Min(rightNew, shifted);
                        }
                        var end = ChainEndIf(walked, nodes[index]);
                        var fromRight = JsMath.Min(rightJoin, rightNew + end) - x * ColumnUnit;
                        var value = JsMath.Min(best[index], fromRight);
                        values[nodes[index] * StatesPerNode + CounterKey(code, previous)] = value;
                    }
                }
                finally
                {
                    ArrayPool<double>.Shared.Return(best);
                }
            }
            finally
            {
                ArrayPool<double>.Shared.Return(xs);
                ArrayPool<double>.Shared.Return(bases);
                ArrayPool<bool>.Shared.Return(joins);
            }
        }

        private double ChainEndIf(bool walked, int node) => walked ? EndOf(node) : 0;
    }
}
