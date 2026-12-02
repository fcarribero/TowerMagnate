using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A place a trip goes to or through: a level and a column.</summary>
    public readonly struct TrekPlace : IEquatable<TrekPlace>
    {
        public TrekPlace(double level, double column)
        {
            Level = level;
            Column = column;
        }

        public double Level { get; }
        public double Column { get; }

        public bool Equals(TrekPlace other) => Level == other.Level && Column == other.Column;
        public override bool Equals(object? obj) => obj is TrekPlace other && Equals(other);
        public override int GetHashCode() => (Level, Column).GetHashCode();
        public override string ToString() => "{ level: " + JsNumber.ToJsString(Level) + ", column: " + JsNumber.ToJsString(Column) + " }";
    }

    /// <summary>Port of trek.ts: people walking, climbing and riding, one leg at a time (routing 5 and 8).</summary>
    public static class Trek
    {
        private const double StepsPerMinute = 6;
        // Copied once: an imported constant is looked up on every use, and walking is the hottest path.
        private const double WalkCellStressAmount = Balance.AmbientWalkCellStress;
        private const double NoisePerCell = Balance.PersonNoiseCell;
        private const double DirtPerCell = Balance.PersonDirtCell;
        private const double NoisePerStand = Balance.PersonNoiseStandMinute;
        private const double WatchedStress = Balance.SecurityWatchedStress;

        /// <summary>What a person on a trip is doing, stored in the pool as the index into this list.</summary>
        public static readonly string[] TrekPhases =
        {
            "idle",
            "walkingToDestination",
            "walkingToStairs",
            "walkingToEscalator",
            "walkingToShaft",
            "onStairs",
            "onEscalator",
            "queued",
            "waitingBesideQueue",
            "riding",
            "noRoute",
            // A person who comes in from the street, or leaves to it, walks along the ground outside the
            // lobby. Appended last so saved phase numbers keep their meaning.
            "approaching",
            "departing",
        };

        public const double Idle = 0;
        private const double WalkingToDestination = 1;
        private const double WalkingToStairs = 2;
        private const double WalkingToEscalator = 3;
        private const double WalkingToShaft = 4;
        private const double OnStairs = 5;
        private const double OnEscalator = 6;
        private const double Queued = 7;
        private const double WaitingBesideQueue = 8;
        private const double Riding = 9;
        private const double NoRoute = 10;
        private const double Approaching = 11;
        private const double Departing = 12;

        private static readonly double MaidKind = Array.IndexOf(Shared.People.PersonKinds, "maid");
        private static readonly double BuilderKind = Array.IndexOf(Shared.People.PersonKinds, "builder");

        /// <summary>The kinds that work in the tower and may ride service shafts (service units 2.6).</summary>
        private static readonly double[] WorkerKinds =
        {
            Array.IndexOf(Shared.People.PersonKinds, "builder"),
            Array.IndexOf(Shared.People.PersonKinds, "cleaner"),
            Array.IndexOf(Shared.People.PersonKinds, "police"),
            Array.IndexOf(Shared.People.PersonKinds, "staff"),
            Array.IndexOf(Shared.People.PersonKinds, "courier"),
            Array.IndexOf(Shared.People.PersonKinds, "doctor"),
        };

        private static bool IsWorkerKind(double kind)
        {
            for (var index = 0; index < WorkerKinds.Length; index++)
            {
                if (WorkerKinds[index] == kind) return true;
            }
            return false;
        }

        /// <summary>Whether the person works in the tower: a maid, builder, cleaner, guard, venue staff or courier.</summary>
        public static bool IsWorker(PersonPool pool, int slot)
        {
            var kind = pool.Kind[slot];
            return kind == MaidKind || IsWorkerKind(kind);
        }

        /// <summary>Maids and the other workers may ride service shafts; everyone else never does.</summary>
        private static string UserClassOf(PersonPool pool, int slot)
        {
            var kind = pool.Kind[slot];
            if (kind == MaidKind) return UserClasses.Maid;
            return IsWorkerKind(kind) ? UserClasses.Worker : UserClasses.Other;
        }

        private static double TrekAt(PersonPool pool, int slot) =>
            slot >= 0 && slot < pool.Trek.Count ? pool.Trek[slot] : Idle;

        public static string TrekPhaseAt(PersonPool pool, int slot)
        {
            var phase = TrekAt(pool, slot);
            if (phase >= 0 && phase < TrekPhases.Length && phase == Math.Floor(phase)) return TrekPhases[(int)phase];
            return "idle";
        }

        public static bool IsOnTrek(PersonPool pool, int slot) => TrekAt(pool, slot) != Idle;

        private const double StairRange = Balance.MaxStairFloorsPerTrip + 1;
        private const double EscalatorRange = Balance.MaxEscalatorFloorsPerTrip + 1;
        private const double BudgetRange = (Balance.MaxRidesPerTrip + 1) * EscalatorRange * StairRange;

        private static double PackBudget(TripBudget budget) =>
            (budget.Rides * EscalatorRange + budget.EscalatorFloors) * StairRange + budget.StairFloors;

        /// <summary>
        /// The budget number also carries where the person walks to after the destination: 0 for nowhere,
        /// 1 for the left edge of the map and 2 for the right edge, as multiples of BudgetRange.
        /// </summary>
        private static double StreetFlagOf(double stored) => Math.Floor(stored / BudgetRange);

        private static double StreetFlagFor(double? column)
        {
            if (column == null) return 0;
            return column.Value == 0 ? 1 : 2;
        }

        private static double RepackBudget(TripBudget budget, double previous) =>
            PackBudget(budget) + StreetFlagOf(previous) * BudgetRange;

        private static TripBudget UnpackBudget(double stored)
        {
            var packed = stored % BudgetRange;
            var rest = Math.Floor(packed / StairRange);
            return new TripBudget(packed % StairRange, rest % EscalatorRange, Math.Floor(rest / EscalatorRange));
        }

        /// <summary>Planners are kept per graph: a rebuilt graph is a new object and starts with an empty cache.</summary>
        private static readonly ConditionalWeakTable<TransportGraph, TripPlanner> Planners =
            new ConditionalWeakTable<TransportGraph, TripPlanner>();

        private static TripPlanner PlannerFor(TransportGraph graph) =>
            Planners.GetValue(graph, key => new TripPlanner(key));

        private static TransportGraph GraphOf(StepContext context)
        {
            if (context.Graph == null) context.Graph = new TransportGraph(context.State);
            return context.Graph;
        }

        private static string DirectionBetween(double from, double to) =>
            TransportGraph.FloorIndex(to) > TransportGraph.FloorIndex(from) ? "up" : "down";

        private static readonly double[] NoShafts = new double[0];

        private static RoutePlan? PlanWith(StepContext context, int slot, TripBudget budget, IReadOnlyList<double> leftShafts)
        {
            var pool = context.State.People;
            return PlannerFor(GraphOf(context)).Plan(
                context.State,
                new RouteRequest
                {
                    From = new RoutePoint(pool.Level[slot], pool.Column[slot]),
                    To = new RoutePoint(pool.TrekLevel[slot], pool.TrekColumn[slot]),
                    UserClass = UserClassOf(pool, slot),
                    Budget = budget,
                    Energy = Energy.EnergyLevelOf(pool, slot),
                },
                leftShafts);
        }

        /// <summary>
        /// Plans from the person's cell. Shafts left after a full queue and the trip budget are only
        /// preferences: when they leave no route, a person in the middle of a trip plans again without the
        /// left shafts, and then with a fresh budget, so nobody stays stranded by what they already did.
        /// </summary>
        private static RoutePlan? PlanFrom(StepContext context, int slot)
        {
            var pool = context.State.People;
            var budget = UnpackBudget(pool.TrekBudget[slot]);
            var left = LeftShaftsOf(pool, slot);
            var plan = PlanWith(context, slot, budget, left);
            if (plan != null) return plan;
            if (left.Length > 0)
            {
                var relaxed = PlanWith(context, slot, budget, NoShafts);
                if (relaxed != null)
                {
                    pool.LeftShafts[slot] = 0;
                    return relaxed;
                }
            }
            var spent = budget.StairFloors + budget.EscalatorFloors + budget.Rides > 0;
            if (!spent) return null;
            var fresh = PlanWith(context, slot, new TripBudget(0, 0, 0), NoShafts);
            if (fresh == null) return null;
            pool.TrekBudget[slot] = RepackBudget(new TripBudget(0, 0, 0), pool.TrekBudget[slot]);
            pool.LeftShafts[slot] = 0;
            return fresh;
        }

        /// <summary>The queue a ride starts from and where it goes.</summary>
        private sealed class Ride
        {
            public double Via;
            public double FromLevel;
            public double FromColumn;
            public double Level;
        }

        /// <summary>What a recheck found, and the ride the alternative route starts with when it is a ride.</summary>
        private sealed class RecheckResult
        {
            public RecheckResult(RecheckPlan? found, Ride? ride)
            {
                Found = found;
                Ride = ride;
            }

            public RecheckPlan? Found { get; }
            public Ride? Ride { get; }
        }

        /// <summary>
        /// Plans made by people looking again at a full queue during one trek pass, by destination group
        /// and then by start and budget (TS `plans`, a map of maps). Kept as one map with the insertion
        /// order on the side, so forgetting walks a list and never enumerates a dictionary.
        /// </summary>
        private sealed class RecheckPlans
        {
            private readonly Dictionary<(double Group, double Start), RecheckResult> _known =
                new Dictionary<(double Group, double Start), RecheckResult>();
            private readonly List<(double Group, double Start, RecheckResult Result)> _order =
                new List<(double Group, double Start, RecheckResult Result)>();

            public bool TryGet(double group, double start, out RecheckResult result) =>
                _known.TryGetValue((group, start), out result!);

            public void Set(double group, double start, RecheckResult result)
            {
                _known[(group, start)] = result;
                _order.Add((group, start, result));
            }

            public void Clear()
            {
                _known.Clear();
                _order.Clear();
            }

            public void ForgetRidingFrom(double via, double level, string direction)
            {
                for (var index = 0; index < _order.Count; index++)
                {
                    var entry = _order[index];
                    var key = (entry.Group, entry.Start);
                    if (!_known.TryGetValue(key, out var current) || !ReferenceEquals(current, entry.Result)) continue;
                    if (RidesFromQueue(current.Ride, via, level, direction)) _known.Remove(key);
                }
            }
        }

        /// <summary>
        /// One trek pass: plans made by people looking again at a full queue, the lane registry of the
        /// walkers and who has already moved. A plan depends on the queues only through which ones are
        /// full. A queue that fills up only makes the rides from it costlier, so only the plans that ride
        /// from it are forgotten; a queue that stops being full forgets them all.
        /// </summary>
        private sealed class TrekPass
        {
            public TrekPass(StepContext context, TripPlanner planner, int people, IAmbient ambient)
            {
                Context = context;
                Planner = planner;
                Ambient = ambient;
                // The lane tables hold up to one entry per walker; their storage is kept from the last pass.
                _buffers = _spareBuffers ?? new PassBuffers();
                _spareBuffers = null;
                if (_buffers.Done.Length < people) _buffers.Done = new byte[people];
                _done = _buffers.Done;
                _people = people;
            }

            /// <summary>Lane and lobby tables, emptied after each pass and reused by the next one.</summary>
            private sealed class PassBuffers
            {
                public readonly Dictionary<double, double?> LobbyHeights = new Dictionary<double, double?>();
                public readonly Dictionary<double, int> Lane = new Dictionary<double, int>();
                public double[] LaneOfKey = new double[0];
                /// <summary>Slots moved in the pass; at least as long as the pool when the pass began, all zero between passes.</summary>
                public byte[] Done = new byte[0];
                public bool[] HasLane = new bool[0];
            }

            /// <summary>Per thread: hosts and tests may step different towers on different threads.</summary>
            [ThreadStatic]
            private static PassBuffers? _spareBuffers;
            private readonly PassBuffers _buffers;

            public StepContext Context { get; }
            public TripPlanner Planner { get; }
            /// <summary>Lobby height by `PlaceKey`; the grid does not change during a trek pass.</summary>
            public Dictionary<double, double?> LobbyHeights => _buffers.LobbyHeights;
            public RecheckPlans Plans { get; } = new RecheckPlans();
            /// <summary>The walker in each lane cell (see `LaneKey`).</summary>
            public Dictionary<double, int> Lane => _buffers.Lane;

            /// <summary>The lane cell a walker is registered in, by slot.</summary>
            public bool TryGetLaneOf(int slot, out double key)
            {
                if (slot < _buffers.HasLane.Length && _buffers.HasLane[slot])
                {
                    key = _buffers.LaneOfKey[slot];
                    return true;
                }
                key = 0;
                return false;
            }

            public void SetLaneOf(int slot, double key)
            {
                if (slot >= _buffers.HasLane.Length)
                {
                    var size = Math.Max(slot + 1, _buffers.HasLane.Length * 2);
                    Array.Resize(ref _buffers.HasLane, size);
                    Array.Resize(ref _buffers.LaneOfKey, size);
                }
                _buffers.HasLane[slot] = true;
                _buffers.LaneOfKey[slot] = key;
            }

            public void RemoveLaneOf(int slot)
            {
                if (slot < _buffers.HasLane.Length) _buffers.HasLane[slot] = false;
            }

            /// <summary>Empties the tables and keeps them for the next pass.</summary>
            public void Release()
            {
                _buffers.LobbyHeights.Clear();
                _buffers.Lane.Clear();
                Array.Clear(_buffers.HasLane, 0, _buffers.HasLane.Length);
                Array.Clear(_buffers.Done, 0, _buffers.Done.Length);
                _spareBuffers = _buffers;
            }
            /// <summary>Slots already moved in this pass, so that a walker is never moved twice in one step.
            /// The array is kept from earlier passes and may be longer than this tower's roster, so a slot
            /// past the roster throws here as a roster-sized array would.</summary>
            private readonly byte[] _done;
            private readonly int _people;

            public bool IsDone(int slot) => _done[CheckSlot(slot)] != 0;

            public void MarkDone(int slot) => _done[CheckSlot(slot)] = 1;

            private int CheckSlot(int slot)
            {
                if ((uint)slot >= (uint)_people) throw new IndexOutOfRangeException("Slot " + slot + " is past the " + _people + " people of this pass.");
                return slot;
            }
            /// <summary>Noise, bags and calm along the floors, as they stand at this step.</summary>
            public IAmbient Ambient { get; }
            public Dictionary<double, StressCheckpoint> Checkpoints = null!;
            public double Now;

            public void Advance(int slot) => Trek.Advance(this, slot);
        }

        private static readonly ConditionalWeakTable<StepContext, TrekPass> TrekPasses =
            new ConditionalWeakTable<StepContext, TrekPass>();

        private static TrekPass? PassOf(StepContext context) =>
            TrekPasses.TryGetValue(context, out var pass) ? pass : null;

        private static readonly double ColumnSpan = Levels.LastColumn + 1;

        /// <summary>One small integer per cell of the site.</summary>
        private static double PlaceKey(double level, double column) => (level - Levels.LowestLevel) * ColumnSpan + column;

        private static double RecheckStart(PersonPool pool, int slot)
        {
            var place = PlaceKey(pool.Level[slot], pool.Column[slot]);
            return place * BudgetRange + (pool.TrekBudget[slot] % BudgetRange);
        }

        private static double? DestinationGroupOf(TrekPass pass, PersonPool pool, int slot)
        {
            var to = new RoutePoint(pool.TrekLevel[slot], pool.TrekColumn[slot]);
            return pass.Planner.DestinationGroup(to, UserClassOf(pool, slot), Energy.EnergyLevelOf(pool, slot));
        }

        private static Ride? RideOf(StepContext context, RoutePlan? plan)
        {
            var leg = plan?.FirstLeg;
            var first = leg != null && leg.Steps.Count > 0 ? leg.Steps[0] : null;
            if (leg?.Kind != "ride" || first == null) return null;
            var graph = GraphOf(context);
            var from = graph.Node(first.From);
            return new Ride
            {
                Via = EntityNumber(first.Via),
                FromLevel = from.Level,
                FromColumn = from.X,
                Level = graph.Node(first.To).Level,
            };
        }

        private static RecheckResult RecheckFrom(StepContext context, int slot, IReadOnlyList<double> leftShafts)
        {
            var pool = context.State.People;
            var userClass = UserClassOf(pool, slot);
            var found = PlannerFor(GraphOf(context)).PlanRecheck(
                context.State,
                new RouteRequest
                {
                    From = new RoutePoint(pool.Level[slot], pool.Column[slot]),
                    To = new RoutePoint(pool.TrekLevel[slot], pool.TrekColumn[slot]),
                    UserClass = userClass,
                    Budget = UnpackBudget(pool.TrekBudget[slot]),
                    Energy = Energy.EnergyLevelOf(pool, slot),
                },
                new WaitedRide { Via = pool.LegVia[slot], ToLevel = pool.LegLevel[slot], Column = pool.Column[slot] },
                leftShafts);
            return new RecheckResult(found, RideOf(context, found?.Alternative));
        }

        /// <summary>
        /// People who left no shaft and wait for the same ride from the same place with the same budget
        /// find the same thing, so they share one search. The others search for themselves.
        /// </summary>
        private static RecheckResult RecheckFor(StepContext context, int slot, TrekPass pass)
        {
            var pool = context.State.People;
            var leftShafts = LeftShaftsOf(pool, slot);
            var group = DestinationGroupOf(pass, pool, slot);
            if (group == null || leftShafts.Length > 0) return RecheckFrom(context, slot, leftShafts);
            var start = RecheckStart(pool, slot);
            if (!pass.Plans.TryGet(group.Value, start, out var known))
            {
                known = RecheckFrom(context, slot, leftShafts);
                pass.Plans.Set(group.Value, start, known);
            }
            return known;
        }

        private const double ShaftNumberRange = 1 << 20;

        private static double[] LeftShaftsOf(PersonPool pool, int slot)
        {
            var packed = pool.LeftShafts[slot];
            var first = packed % ShaftNumberRange;
            var second = Math.Floor(packed / ShaftNumberRange);
            var firstKept = first > 0;
            var secondKept = second > 0;
            if (firstKept && secondKept) return new[] { first, second };
            if (firstKept) return new[] { first };
            if (secondKept) return new[] { second };
            return NoShafts;
        }

        private static void AddLeftShaft(PersonPool pool, int slot, double via)
        {
            var left = LeftShaftsOf(pool, slot);
            var first = left.Length > 0 ? left[0] : 0;
            pool.LeftShafts[slot] = first == 0 ? via : first + via * ShaftNumberRange;
        }

        private static bool ShaftStillRuns(TowerState state, double shaftNumber) =>
            state.Shafts.TryGetValue(ShaftKey(shaftNumber), out var shaft) && shaft.Cars.Count > 0;

        /// <summary>Routing 8.4: a re-plan keeps the switch count and the left shafts that still run, and drops the rest.</summary>
        private static void DropGoneLeftShafts(TowerState state, int slot)
        {
            var pool = state.People;
            var left = LeftShaftsOf(pool, slot);
            pool.LeftShafts[slot] = 0;
            for (var index = 0; index < left.Length; index++)
            {
                if (ShaftStillRuns(state, left[index])) AddLeftShaft(pool, slot, left[index]);
            }
        }

        /// <summary>Height of the lobby a person stands in, or null outside a lobby.</summary>
        private static double? LobbyHeightHere(StepContext context, double level, double column)
        {
            var pass = PassOf(context);
            if (pass == null) return TripLedger.LobbyHeightAt(context.State.Grid, level, column);
            var key = PlaceKey(level, column);
            if (!pass.LobbyHeights.TryGetValue(key, out var height))
            {
                height = TripLedger.LobbyHeightAt(context.State.Grid, level, column);
                pass.LobbyHeights[key] = height;
            }
            return height;
        }

        private static void ForgetRecheckPlans(StepContext context) => PassOf(context)?.Plans.Clear();

        private static bool RidesFromQueue(Ride? ride, double via, double level, string direction) =>
            ride != null &&
            ride.Via == via &&
            ride.FromLevel == level &&
            DirectionBetween(level, ride.Level) == direction;

        private static void ForgetPlansRidingFrom(StepContext context, Shaft shaft, double level, string direction)
        {
            var pass = PassOf(context);
            if (pass == null) return;
            pass.Plans.ForgetRidingFrom(EntityNumber(shaft.Id), level, direction);
        }

        private static void SetLeg(PersonPool pool, int slot, double phase, double via, double level, double column)
        {
            pool.Trek[slot] = phase;
            pool.LegVia[slot] = via;
            pool.LegLevel[slot] = level;
            pool.LegColumn[slot] = column;
        }

        /// <summary>
        /// A flight climbs from the left foot of the unit to the right end on the level above. People walk
        /// to the foot before they climb and stand at the top when they get off; going down they walk to
        /// the right end, where the flight starts, and get off at the foot. Routing still prices a flight
        /// at its point at x + 4 (routing section 3).
        /// </summary>
        private static double? FlightFoot(StepContext context, string kind, string via, bool descending = false)
        {
            if (kind != "stairs" && kind != "escalator") return null;
            if (!context.State.Transports.TryGetValue(via, out var transport)) return null;
            return descending ? FlightTop(transport) : transport.X;
        }

        private static double FlightTop(Transport transport) =>
            transport.X + Balance.UnitCatalog[transport.Type].Width - 1;

        /// <summary>`Number(id.slice(1))` for the entity ids of the engine, which are a letter and digits.</summary>
        private static double EntityNumber(string id)
        {
            double value = 0;
            if (id.Length < 2) return Units.UnitNumber(id);
            for (var index = 1; index < id.Length; index++)
            {
                var digit = id[index] - '0';
                if (digit < 0 || digit > 9) return Units.UnitNumber(id);
                value = value * 10 + digit;
            }
            return value;
        }

        /// <summary>Ids built once per number: a trek pass looks up the same few shafts thousands of times.
        /// One table per thread, since towers may step on several threads at once.</summary>
        [ThreadStatic] private static Dictionary<double, string>? _shaftKeys;
        [ThreadStatic] private static Dictionary<double, string>? _transportKeys;

        private static string ShaftKey(double via)
        {
            var keys = _shaftKeys ??= new Dictionary<double, string>();
            if (!keys.TryGetValue(via, out var key))
            {
                key = "s" + JsNumber.ToJsString(via);
                keys[via] = key;
            }
            return key;
        }

        private static string TransportKey(double via)
        {
            var keys = _transportKeys ??= new Dictionary<double, string>();
            if (!keys.TryGetValue(via, out var key))
            {
                key = "t" + JsNumber.ToJsString(via);
                keys[via] = key;
            }
            return key;
        }

        private static Shaft? ShaftOf(TowerState state, double via) =>
            state.Shafts.TryGetValue(ShaftKey(via), out var shaft) ? shaft : null;

        private sealed class LegStart
        {
            public double Phase;
            public double Via;
            public double Level;
            public double Column;
        }

        /// <summary>Plans are shared by everyone who rechecks the same way, so each leg is read once.</summary>
        private static readonly ConditionalWeakTable<FirstLeg, LegStart> LegStarts = new ConditionalWeakTable<FirstLeg, LegStart>();

        private static LegStart LegStartOf(StepContext context, FirstLeg leg)
        {
            if (LegStarts.TryGetValue(leg, out var start)) return start;
            var graph = GraphOf(context);
            if (leg.Steps.Count == 0) throw new InvalidOperationException("A transport leg has at least one step");
            var first = leg.Steps[0];
            var phase = leg.Kind == "stairs"
                ? WalkingToStairs
                : leg.Kind == "escalator"
                    ? WalkingToEscalator
                    : WalkingToShaft;
            start = new LegStart
            {
                Phase = phase,
                Via = EntityNumber(first.Via),
                Level = graph.Node(first.To).Level,
                Column = FlightFoot(
                    context,
                    leg.Kind,
                    first.Via,
                    TransportGraph.FloorIndex(graph.Node(first.To).Level) < TransportGraph.FloorIndex(graph.Node(first.From).Level))
                    ?? graph.Node(first.From).X,
            };
            LegStarts.AddOrUpdate(leg, start);
            return start;
        }

        private static void StartLeg(StepContext context, int slot, FirstLeg leg)
        {
            var start = LegStartOf(context, leg);
            SetLeg(context.State.People, slot, start.Phase, start.Via, start.Level, start.Column);
        }

        /// <summary>
        /// Plans the next leg from where the person stands and starts it (routing 5.1). The person ends
        /// idle when there is no route. A leg that starts where the person already is begins at once.
        /// `hasGiven` false is the TS `given === undefined`: the person plans for themselves.
        /// </summary>
        private static bool PlanNextLeg(StepContext context, int slot, bool hasGiven = false, RoutePlan? given = null)
        {
            var pool = context.State.People;
            if (!hasGiven && !Children.IsChild(pool, slot))
            {
                var door = StreetDoorOf(context.State, pool, slot);
                if (door != null) return Approach(context, slot, door.Value);
            }
            var plan = !hasGiven ? PlanFrom(context, slot) : given;
            if (plan == null)
            {
                pool.Trek[slot] = Idle;
                return false;
            }
            if (plan.FirstLeg != null)
            {
                StartLeg(context, slot, plan.FirstLeg);
            }
            else
            {
                SetLeg(pool, slot, WalkingToDestination, 0, pool.TrekLevel[slot], pool.TrekColumn[slot]);
            }
            if (pool.Column[slot] == pool.LegColumn[slot]) ReachLegStart(context, slot);
            return true;
        }

        /// <summary>
        /// The lobby end a person on the ground level has to walk to first, when they stand outside the
        /// lobby: just come in from the street, or left standing where the lobby was demolished. Null when
        /// they are inside the lobby run or on another level; -1 when the tower has no lobby.
        /// </summary>
        private static double? StreetDoorOf(TowerState state, PersonPool pool, int slot)
        {
            if (pool.Level[slot] != Street.StreetLevel) return null;
            var column = pool.Column[slot];
            var ends = Street.MainLobbyEnds(state);
            if (ends == null) return -1;
            if (column < ends.Value.Left) return ends.Value.Left;
            if (column > ends.Value.Right) return ends.Value.Right;
            return null;
        }

        /// <summary>
        /// Walks the person along the ground to the lobby end `door`, where the planned trip starts. With
        /// no lobby, or no route from its door, nothing changes and false is returned.
        /// </summary>
        private static bool Approach(StepContext context, int slot, double door)
        {
            var pool = context.State.People;
            if (door < 0)
            {
                pool.Trek[slot] = Idle;
                return false;
            }
            var column = pool.Column[slot];
            pool.Column[slot] = door;
            var plan = PlanFrom(context, slot);
            pool.Column[slot] = column;
            if (plan == null)
            {
                pool.Trek[slot] = Idle;
                return false;
            }
            SetLeg(pool, slot, Approaching, 0, Street.StreetLevel, door);
            return true;
        }

        /// <summary>The person stands at the destination and still has the street to walk out to.</summary>
        private static void StartDeparture(StepContext context, int slot, double flag)
        {
            var pool = context.State.People;
            var edge = flag == 1 ? 0 : Levels.LastColumn;
            SetLeg(pool, slot, Departing, 0, Street.StreetLevel, edge);
            if (pool.Column[slot] == edge) Arrive(context, slot);
        }

        /// <summary>
        /// A person who stood in the lobby when it was demolished is outside from then on: they are put at
        /// the nearest edge of the map and walk in again from there, to the same place as before. Someone
        /// walking out just finishes their walk. Works on the state alone, for the demolish command.
        /// </summary>
        public static void SendToStreet(TowerState state, int slot)
        {
            var pool = state.People;
            var phase = pool.Trek[slot];
            if (phase == Departing)
            {
                pool.Column[slot] = pool.LegColumn[slot];
                return;
            }
            pool.Column[slot] = Street.NearestStreetColumn(pool.Column[slot]);
            if (phase == Idle || phase == Queued || phase == Riding) return;
            pool.Trek[slot] = NoRoute;
            pool.LegStep[slot] = state.Step + 1;
        }

        private static string EntityOf(PersonPool pool, int slot) => People.PersonEntityId(pool.Id[slot]);

        /// <summary>
        /// Plans again in the middle of a trip. With no route the person stays where they are and searches
        /// again after ROUTE_RETRY_STEPS, and the failed search is reported for stress (routing R-23).
        /// </summary>
        private static void Replan(StepContext context, int slot, bool hasPlan = false, RoutePlan? plan = null)
        {
            if (Children.IsChild(context.State.People, slot))
            {
                // A child never plans: it is let go here and the child system copies the guardian again.
                ReleaseChild(context, slot);
                return;
            }
            if (PlanNextLeg(context, slot, hasPlan, plan)) return;
            var pool = context.State.People;
            pool.Trek[slot] = NoRoute;
            pool.LegStep[slot] = context.State.Step + PeopleSchedules.RouteRetrySteps;
            TripLedger.AddFailedSearch(pool, slot);
            context.Events.Add(new RouteSearchFailedEvent { Step = context.State.Step, Person = EntityOf(pool, slot) });
        }

        /// <summary>
        /// Sends a person on a trip to `to` with an empty budget. Returns false, and changes nothing,
        /// when no route exists. When the person gets there, their due step is set to that step.
        /// </summary>
        public static bool StartTrek(StepContext context, int slot, TrekPlace to, double? streetColumn = null)
        {
            var pool = context.State.People;
            Energy.LeaveHome(pool, slot);
            pool.TrekLevel[slot] = to.Level;
            pool.TrekColumn[slot] = to.Column;
            pool.TrekBudget[slot] = PackBudget(new TripBudget(0, 0, 0)) + StreetFlagFor(streetColumn) * BudgetRange;
            var started = PlanNextLeg(context, slot);
            if (!started)
            {
                ClearTrek(pool, slot);
            }
            else
            {
                TripLedger.AddStay(context.State, slot);
                if (IsOnTrek(pool, slot)) TripLedger.RefreshPersonStress(context.State, slot, true);
            }
            return started;
        }

        /// <summary>
        /// Estimated steps of a trip, for choosing between venues and for giving up on a trip that would
        /// end after leave time; null when no route exists. The trek itself decides the real time.
        /// </summary>
        public static double? PlannedTripSteps(StepContext context, TrekPlace from, TrekPlace to, string userClass = UserClasses.Other)
        {
            var plan = PlannerFor(GraphOf(context)).Plan(
                context.State,
                new RouteRequest
                {
                    From = new RoutePoint(from.Level, from.Column),
                    To = new RoutePoint(to.Level, to.Column),
                    UserClass = userClass,
                });
            if (plan == null) return null;
            double stairs = plan.FirstLeg?.Steps.Count ?? 0;
            return plan.ColumnsWalked + stairs * Balance.StairFlightSteps + plan.TransportLegs;
        }

        /// <summary>
        /// Ends the trip wherever the person stands and records what it has. The night reset adds one
        /// more failed attempt to it.
        /// </summary>
        public static void CancelTrek(StepContext context, int slot, bool nightReset = false)
        {
            var pool = context.State.People;
            if (Children.IsChild(pool, slot))
            {
                ReleaseChild(context, slot);
                return;
            }
            TripLedger.SettlePartUnderWay(context.State, slot, PartUnderWay(pool.Trek[slot]));
            if (pool.Trek[slot] == Queued) LeaveQueueOf(context, slot);
            if (pool.Trek[slot] == Riding) LeaveCarOf(context, slot);
            ClearTrek(pool, slot);
            TripLedger.RecordTrip(context.State, slot, nightReset);
            ReportTripFinished(context, slot, false);
        }

        private static string? PartUnderWay(double phase)
        {
            if (phase == Queued || phase == WaitingBesideQueue) return "queued";
            if (phase == Riding) return "riding";
            return null;
        }

        private static void ReportTripFinished(StepContext context, int slot, bool arrived)
        {
            context.Events.Add(new TripFinishedEvent
            {
                Step = context.State.Step,
                Person = EntityOf(context.State.People, slot),
                Arrived = arrived,
            });
        }

        /// <summary>The queue for a hall call as it is stored, or null (TS `shaft.queues[String(level)]?.[direction]`).</summary>
        private static List<QueueEntry>? StoredQueue(Shaft shaft, double level, string direction)
        {
            if (!shaft.Queues.TryGetValue(JsNumber.ToJsString(level), out var stop)) return null;
            return direction == "up" ? stop.Up : stop.Down;
        }

        private static int IndexOfPerson(List<QueueEntry> queue, string person)
        {
            for (var index = 0; index < queue.Count; index++)
            {
                if (queue[index].Person == person) return index;
            }
            return -1;
        }

        private static void LeaveQueueOf(StepContext context, int slot)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[slot]);
            if (shaft == null) return;
            var direction = DirectionBetween(pool.Level[slot], pool.LegLevel[slot]);
            var queue = StoredQueue(shaft, pool.Level[slot], direction);
            if (queue == null) return;
            var person = People.PersonEntityId(pool.Id[slot]);
            var at = IndexOfPerson(queue, person);
            if (at < 0) return;
            if (!Children.IsChild(pool, slot)) DropChildrenFromQueue(context, slot, queue);
            var wasFull = ElevatorQueues.IsQueueFull(shaft, pool.Level[slot], direction);
            SpliceOne(queue, at);
            if (wasFull) ForgetRecheckPlans(context);
            RealignQueue(context, shaft, pool.Level[slot], direction);
        }

        /// <summary>`array.splice(at, 1)`: an index past the end removes nothing.</summary>
        private static void SpliceOne<T>(List<T> list, int at)
        {
            if (at >= 0 && at < list.Count) list.RemoveAt(at);
        }

        private static void LeaveCarOf(StepContext context, int slot)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[slot]);
            if (shaft == null) return;
            var person = People.PersonEntityId(pool.Id[slot]);
            foreach (var car in shaft.Cars)
            {
                var at = car.Riders.IndexOf(person);
                if (at < 0) continue;
                car.Riders.RemoveAt(at);
                SpliceOne(car.Trips, at);
                return;
            }
        }

        private static void ClearTrek(PersonPool pool, int slot)
        {
            pool.Trek[slot] = Idle;
            pool.TrekLevel[slot] = 0;
            pool.TrekColumn[slot] = 0;
            pool.TrekBudget[slot] = 0;
            pool.LegVia[slot] = 0;
            pool.LegLevel[slot] = 0;
            pool.LegColumn[slot] = 0;
            pool.LegStep[slot] = 0;
            pool.TripSwitches[slot] = 0;
            pool.QueueRechecks[slot] = 0;
            pool.LeftShafts[slot] = 0;
        }

        private static void Arrive(StepContext context, int slot)
        {
            var pool = context.State.People;
            ClearTrek(pool, slot);
            TripLedger.RecordTrip(context.State, slot);
            pool.DueStep[slot] = context.State.Step;
            ReportTripFinished(context, slot, true);
        }

        private static bool FlightExists(StepContext context, int slot) =>
            context.State.Transports.ContainsKey(TransportKey(context.State.People.LegVia[slot]));

        private static void StartFlight(StepContext context, int slot, double phase, double steps)
        {
            var pool = context.State.People;
            pool.Trek[slot] = phase;
            pool.LegStep[slot] = context.State.Step + steps;
        }

        private static void JoinQueueAt(StepContext context, int slot, Shaft shaft, string direction)
        {
            var pool = context.State.People;
            var level = pool.Level[slot];
            var person = People.PersonEntityId(pool.Id[slot]);
            ElevatorQueues.JoinQueue(shaft, level, direction, person, pool.LegLevel[slot], context.State.Step);
            var place = ElevatorQueues.QueueLength(shaft, level, direction) - 1;
            pool.Column[slot] = LineCell(context, level, pool.LegColumn[slot], direction, place);
            QueueChildrenBehind(context, slot, shaft, level, direction);
            if (ElevatorQueues.IsQueueFull(shaft, level, direction)) ForgetPlansRidingFrom(context, shaft, level, direction);
        }

        /// <summary>
        /// The cell of the person at `place` in the line for a hall call. The line starts at the shaft
        /// column and runs away from it along the floor: to the right for the up queue and to the left for
        /// the down queue. It stops at the end of the walkable run, where people then share a cell.
        /// </summary>
        private static double LineCell(StepContext context, double level, double baseColumn, string direction, double place)
        {
            var run = GraphOf(context).RunAtCell(level, baseColumn);
            var offset = JsMath.Min(place, Balance.ElevatorQueueCapacity);
            if (direction == "up") return JsMath.Min(baseColumn + offset, run?.X1 ?? Levels.LastColumn);
            return JsMath.Max(baseColumn - offset, run?.X0 ?? 0);
        }

        /// <summary>Moves everyone queued for a hall call to the cell their place in the line gives them.</summary>
        public static void RealignQueue(StepContext context, Shaft shaft, double level, string direction)
        {
            var pool = context.State.People;
            var queue = StoredQueue(shaft, level, direction);
            if (queue == null) return;
            for (var place = 0; place < queue.Count; place++)
            {
                var slot = SlotOfEntity(context, queue[place].Person);
                if (slot < 0 || pool.Trek[slot] != Queued) continue;
                pool.Column[slot] = LineCell(context, level, pool.LegColumn[slot], direction, place);
            }
        }

        private static void EnterQueueOrWait(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            var shaft = ShaftOf(state, pool.LegVia[slot]);
            if (shaft == null)
            {
                DropGoneLeftShafts(state, slot);
                Replan(context, slot);
                return;
            }
            var level = pool.Level[slot];
            var destination = pool.LegLevel[slot];
            var direction = DirectionBetween(level, destination);
            if (QueueIsFullFor(context, slot, shaft, level, direction))
            {
                pool.Trek[slot] = WaitingBesideQueue;
                pool.QueueRechecks[slot] = 0;
                pool.LegStep[slot] = ElevatorQueues.NextQueueCheckStep(state.Step);
                TripLedger.StartWait(state, slot, direction, LobbyHeightHere(context, level, shaft.X));
                TripLedger.AddFullQueueEvent(pool, slot);
                return;
            }
            JoinQueueAt(context, slot, shaft, direction);
            TripLedger.StartWait(state, slot, direction, LobbyHeightHere(context, level, shaft.X));
            pool.Trek[slot] = Queued;
        }

        private static bool JoinFromBesideQueue(StepContext context, int slot)
        {
            var state = context.State;
            var pool = state.People;
            var shaft = ShaftOf(state, pool.LegVia[slot]);
            var level = pool.Level[slot];
            var direction = DirectionBetween(level, pool.LegLevel[slot]);
            if (shaft == null || QueueIsFullFor(context, slot, shaft, level, direction)) return false;
            JoinQueueAt(context, slot, shaft, direction);
            pool.Trek[slot] = Queued;
            return true;
        }

        private static bool QueueOfRideHasRoom(StepContext context, Ride ride)
        {
            var shaft = ShaftOf(context.State, ride.Via);
            if (shaft == null) return false;
            var level = ride.FromLevel;
            return !ElevatorQueues.IsQueueFull(shaft, level, DirectionBetween(level, ride.Level));
        }

        /// <summary>The route to switch to, or null when a condition of routing 8.3 step 3 fails.</summary>
        private static RoutePlan? SwitchTarget(StepContext context, int slot, TrekPass pass)
        {
            var result = RecheckFor(context, slot, pass);
            var found = result.Found;
            var alternative = found?.Alternative;
            if (found == null || alternative == null) return null;
            if (alternative.Cost > found.StayCost - Balance.FullQueueSwitchMargin) return null;
            if (result.Ride != null && !QueueOfRideHasRoom(context, result.Ride)) return null;
            return alternative;
        }

        private static bool MayLookForAnotherRide(PersonPool pool, int slot) =>
            pool.QueueRechecks[slot] >= Balance.FullQueueStayRechecks &&
            pool.TripSwitches[slot] < Balance.FullQueueMaxSwitchesPerTrip;

        private static void SwitchRide(StepContext context, int slot, RoutePlan target)
        {
            var pool = context.State.People;
            AddLeftShaft(pool, slot, pool.LegVia[slot]);
            pool.TripSwitches[slot] = pool.TripSwitches[slot] + 1;
            TripLedger.SettlePartUnderWay(context.State, slot, "queued");
            Replan(context, slot, true, target);
        }

        /// <summary>
        /// A person beside a full queue looks again once a game minute (routing 8.3). They join when
        /// there is room. After three rechecks at the same shaft they may switch to a clearly cheaper ride
        /// at a shaft they did not leave, at most twice in a trip; otherwise they keep waiting.
        /// </summary>
        private static void RecheckFullQueue(StepContext context, int slot, TrekPass pass)
        {
            var state = context.State;
            var pool = state.People;
            if (ShaftOf(state, pool.LegVia[slot]) == null)
            {
                DropGoneLeftShafts(state, slot);
                Replan(context, slot);
                return;
            }
            if (JoinFromBesideQueue(context, slot)) return;
            pool.QueueRechecks[slot] = JsMath.Min(pool.QueueRechecks[slot] + 1, Balance.FullQueueStayRechecks);
            var target = MayLookForAnotherRide(pool, slot) ? SwitchTarget(context, slot, pass) : null;
            if (target != null) SwitchRide(context, slot, target);
            else pool.LegStep[slot] = ElevatorQueues.NextQueueCheckStep(state.Step);
        }

        /// <summary>The person is standing where their current leg begins.</summary>
        private static void ReachLegStart(StepContext context, int slot)
        {
            var phase = context.State.People.Trek[slot];
            if (phase == WalkingToDestination)
            {
                var flag = StreetFlagOf(context.State.People.TrekBudget[slot]);
                if (flag > 0) StartDeparture(context, slot, flag);
                else Arrive(context, slot);
            }
            else if (phase == Departing)
            {
                Arrive(context, slot);
            }
            else if (phase == Approaching)
            {
                Replan(context, slot);
            }
            else if (phase == WalkingToStairs || phase == WalkingToEscalator)
            {
                var onStairs = phase == WalkingToStairs;
                if (!FlightExists(context, slot))
                {
                    DropGoneLeftShafts(context.State, slot);
                    Replan(context, slot);
                }
                else if (onStairs)
                {
                    StartFlight(context, slot, OnStairs, Balance.StairFlightSteps);
                }
                else
                {
                    StartFlight(context, slot, OnEscalator, Balance.EscalatorFlightSteps);
                }
            }
            else
            {
                EnterQueueOrWait(context, slot);
            }
        }

        private static int SlotOfEntity(StepContext context, string person)
        {
            var id = People.ParsePersonId(person);
            return id == null ? -1 : People.SlotOfPerson(context.State.People, id.Value);
        }

        /// <summary>A queued person has stepped into a car: they ride until the car lets them out.</summary>
        public static void BoardRider(StepContext context, string person)
        {
            var slot = SlotOfEntity(context, person);
            var pool = context.State.People;
            if (slot >= 0 && pool.Trek[slot] == Queued)
            {
                pool.Trek[slot] = Riding;
                pool.Column[slot] = pool.LegColumn[slot];
                TripLedger.BoardCar(context.State, slot);
            }
        }

        private static readonly RouteStep OneRide = new RouteStep("standard", "", 0, 0, 1);
        private static readonly RouteStep OneStairFlight = new RouteStep("stairs", "", 0, 0, 1);
        private static readonly RouteStep OneEscalatorFlight = new RouteStep("escalator", "", 0, 0, 1);

        /// <summary>A rider is let out at `level`: the ride counts toward the budget and the route goes on from there.</summary>
        public static void AlightRider(StepContext context, string person, double level)
        {
            var slot = SlotOfEntity(context, person);
            var pool = context.State.People;
            if (slot < 0 || pool.Trek[slot] != Riding) return;
            var budget = UnpackBudget(pool.TrekBudget[slot]);
            pool.TrekBudget[slot] = RepackBudget(RoutePlanner.SpendBudget(budget, OneRide), pool.TrekBudget[slot]);
            TripLedger.FinishRide(context.State, slot, ShaftOf(context.State, pool.LegVia[slot]), level);
            pool.Level[slot] = level;
            Replan(context, slot);
        }

        private static void FinishFlight(StepContext context, int slot)
        {
            var pool = context.State.People;
            var stairs = pool.Trek[slot] == OnStairs;
            var budget = UnpackBudget(pool.TrekBudget[slot]);
            var flight = stairs ? OneStairFlight : OneEscalatorFlight;
            pool.TrekBudget[slot] = RepackBudget(RoutePlanner.SpendBudget(budget, flight), pool.TrekBudget[slot]);
            TripLedger.AddFlight(pool, slot, stairs ? "stairs" : "escalator");
            if (context.State.Transports.TryGetValue(TransportKey(pool.LegVia[slot]), out var transport))
            {
                var climbing = TransportGraph.FloorIndex(pool.LegLevel[slot]) > TransportGraph.FloorIndex(pool.Level[slot]);
                pool.Column[slot] = climbing ? FlightTop(transport) : transport.X;
            }
            pool.Level[slot] = pool.LegLevel[slot];
            Replan(context, slot);
        }

        /// <summary>
        /// The cell a walking person occupies: one lane per direction on each level, so two people walking
        /// in opposite directions pass through each other and two walking the same way never share a cell.
        /// Null for a person who is not walking.
        /// </summary>
        private static double? LaneKey(StepContext context, int slot)
        {
            var pool = context.State.People;
            var phase = pool.Trek[slot];
            if (phase == Idle || !IsWalkingPhase(phase) || pool.Kind[slot] == Children.ChildKind) return null;
            // Police never take a lane: they neither block anyone nor are blocked, and others pass through.
            if (pool.Kind[slot] == PolicePhase.PoliceKind) return null;
            var column = pool.Column[slot];
            var target = TargetColumn(context, slot);
            if (column == target) return null;
            return PlaceKey(pool.Level[slot], column) * 2 + (target < column ? 1 : 0);
        }

        /// <summary>
        /// The column a walking person is heading for. Someone walking to a shaft stops at the end of the
        /// line for it, so the target moves as the line grows and shrinks.
        /// </summary>
        private static double TargetColumn(StepContext context, int slot)
        {
            var pool = context.State.People;
            var baseColumn = pool.LegColumn[slot];
            if (pool.Trek[slot] != WalkingToShaft) return baseColumn;
            var shaft = ShaftOf(context.State, pool.LegVia[slot]);
            if (shaft == null) return baseColumn;
            var level = pool.Level[slot];
            var direction = DirectionBetween(level, pool.LegLevel[slot]);
            var length = ElevatorQueues.QueueLength(shaft, level, direction);
            // A full line takes nobody: people wait beside the shaft until it has room.
            if (length >= Balance.ElevatorQueueCapacity) return baseColumn;
            return LineCell(context, level, baseColumn, direction, length);
        }

        /// <summary>Keeps the lane registry in line with where the person now is and what they are doing.</summary>
        private static void SyncLane(TrekPass pass, int slot)
        {
            var next = LaneKey(pass.Context, slot);
            double? old = pass.TryGetLaneOf(slot, out var registered) ? registered : (double?)null;
            if (next == old) return;
            if (old != null)
            {
                if (pass.Lane.TryGetValue(old.Value, out var holder) && holder == slot) pass.Lane.Remove(old.Value);
                pass.RemoveLaneOf(slot);
            }
            if (next != null)
            {
                if (!pass.Lane.ContainsKey(next.Value)) pass.Lane[next.Value] = slot;
                pass.SetLaneOf(slot, next.Value);
            }
        }

        /// <summary>
        /// Moves one column toward the leg's column; true when the person is there. A person whose next
        /// cell is held by someone walking the same way waits. A person right behind someone who has not
        /// moved yet this step lets that person move first.
        /// </summary>
        private static bool Walk(StepContext context, int slot, TrekPass pass)
        {
            var pool = context.State.People;
            var column = pool.Column[slot];
            var target = TargetColumn(context, slot);
            var direction = JsMath.Sign(target - column);
            if (direction == 0) return true;
            if (pool.Kind[slot] == PolicePhase.PoliceKind)
            {
                // Half speed: one column every POLICE_STEPS_PER_COLUMN steps, on a fixed phase of the clock.
                if (context.State.Step % Balance.PoliceStepsPerColumn != 0) return false;
                pool.Facing[slot] = direction < 0 ? 1 : 0;
                pool.Column[slot] = column + direction;
                return pool.Column[slot] == target;
            }
            var level = pool.Level[slot];
            var nextKey = PlaceKey(level, column + direction) * 2 + (direction < 0 ? 1 : 0);
            var hasAhead = pass.Lane.TryGetValue(nextKey, out var ahead);
            if (hasAhead && ahead != slot && ahead > slot && !pass.IsDone(ahead))
            {
                pass.Advance(ahead);
                hasAhead = pass.Lane.TryGetValue(nextKey, out ahead);
            }
            pool.Facing[slot] = direction < 0 ? 1 : 0;
            if (hasAhead && ahead != slot)
            {
                Energy.DrainEnergy(pool, slot, Balance.EnergyWaitDrain);
                return false;
            }
            Energy.DrainEnergy(pool, slot, Balance.EnergyWalkDrain);
            pool.Column[slot] = column + direction;
            var onStreet = pool.Trek[slot] == Approaching || pool.Trek[slot] == Departing;
            if (!onStreet)
            {
                var state = context.State;
                // Everyone makes noise as they walk; only builders leave dirt.
                var dirt = pool.Kind[slot] == BuilderKind ? DirtPerCell : 0;
                Heat.AddPersonTrail(state, level, column + direction, NoisePerCell, dirt);
                if (!pass.Ambient.InsideUnit(level, column + direction) && TripLedger.MindsNoiseAndWalks(pool, slot))
                {
                    TripLedger.AddAmbient(pool, slot, WalkCellStress(column + direction));
                }
            }
            SyncLane(pass, slot);
            return pool.Column[slot] == target;
        }

        /// <summary>
        /// The stress of stepping into a column outside a unit: AMBIENT_WALK_CELL_STRESS on every
        /// AMBIENT_WALK_COLUMNS_PER_STRESS-th column, so any walk of that many columns adds it once.
        /// </summary>
        public static double WalkCellStress(double column) =>
            column % Balance.AmbientWalkColumnsPerStress == 0 ? WalkCellStressAmount : 0;

        /// <summary>True while the person is walking along a level, whatever for.</summary>
        private static bool IsWalkingPhase(double phase) =>
            phase <= WalkingToShaft || phase == Approaching || phase == Departing;

        private static bool UsesShaft(double phase) =>
            phase == WalkingToShaft || phase == Queued || phase == WaitingBesideQueue;

        private static bool UsesFlight(double phase) =>
            phase == WalkingToStairs ||
            phase == WalkingToEscalator ||
            phase == OnStairs ||
            phase == OnEscalator;

        private static bool ShaftStillServes(StepContext context, int slot)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[slot]);
            return shaft != null &&
                shaft.Disabled != true &&
                shaft.Cars.Count > 0 &&
                shaft.Stops.Contains(pool.Level[slot]) &&
                shaft.Stops.Contains(pool.LegLevel[slot]);
        }

        private static bool IsLegBroken(StepContext context, int slot, double phase)
        {
            if (UsesFlight(phase)) return !FlightExists(context, slot);
            return UsesShaft(phase) && !ShaftStillServes(context, slot);
        }

        /// <summary>Sends everyone whose leg no longer exists to plan again from where they stand (routing 8.4).</summary>
        private static void ReplanBrokenLegs(StepContext context)
        {
            var pool = context.State.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var phase = pool.Trek[slot];
                if (!IsLegBroken(context, slot, phase)) continue;
                if (phase == Queued) LeaveQueueOf(context, slot);
                if (phase == Queued || phase == WaitingBesideQueue)
                {
                    TripLedger.SettlePartUnderWay(context.State, slot, "queued");
                }
                if (phase == OnStairs || phase == OnEscalator)
                {
                    pool.Level[slot] = pool.LegLevel[slot];
                }
                DropGoneLeftShafts(context.State, slot);
                Replan(context, slot);
            }
        }

        /// <summary>
        /// The stress so far grows every step in a queue or a car. Anyone else, including a person beside
        /// a full queue who looks again once a game minute, is refreshed only when their trip moved on.
        /// </summary>
        private static bool StressMayHaveMoved(PersonPool pool, int slot, double phaseBefore, double sumBefore, double legStepBefore)
        {
            var phase = pool.Trek[slot];
            return phase == Queued ||
                phase == Riding ||
                phase != phaseBefore ||
                pool.TripSum[slot] != sumBefore ||
                pool.LegStep[slot] != legStepBefore;
        }

        /// <summary>Graphs are rebuilt when the tower changes, so each new graph gets one sweep for broken legs.</summary>
        private static readonly ConditionalWeakTable<TransportGraph, object> SweptGraphs = new ConditionalWeakTable<TransportGraph, object>();

        private static readonly object Swept = new object();

        /// <summary>The stored stress of a person at a shaft or in a car and what it was computed from.</summary>
        private struct StressCheckpoint
        {
            public double Phase;
            public double Stress;
            public double TripSum;
            public double PartStep;
            public double PartCut;
            public List<double>? Ledger;
            /// <summary>First step at which the stress can change if none of the above does.</summary>
            public double HoldsUntil;
        }

        /// <summary>
        /// Checkpoints by person id, kept for one engine step call. TS keys them by the person pool, which
        /// is a new copy in every step call; the C# pool lives on, so they are kept by the step context,
        /// which is new in every call.
        /// </summary>
        private static readonly ConditionalWeakTable<StepContext, Dictionary<double, StressCheckpoint>> StressCheckpoints =
            new ConditionalWeakTable<StepContext, Dictionary<double, StressCheckpoint>>();

        /// <summary>The table of a step call that ended, emptied, for the next call on this thread to fill.</summary>
        [ThreadStatic]
        private static Dictionary<double, StressCheckpoint>? _spareCheckpoints;

        private static Dictionary<double, StressCheckpoint> CheckpointsOf(StepContext context) =>
            StressCheckpoints.GetValue(context, key =>
            {
                var spare = _spareCheckpoints ?? new Dictionary<double, StressCheckpoint>();
                _spareCheckpoints = null;
                return spare;
            });

        /// <summary>
        /// The engine's step call that made `context` has ended: nothing reads its checkpoints again, so
        /// the table is emptied and kept for the next call.
        /// </summary>
        internal static void EndOfCall(StepContext context)
        {
            if (!StressCheckpoints.TryGetValue(context, out var checkpoints)) return;
            StressCheckpoints.Remove(context);
            checkpoints.Clear();
            _spareCheckpoints = checkpoints;
        }

        private static List<double>? LedgerOf(StepContext context, int slot) =>
            context.State.TripLedger.TryGetValue(JsNumber.ToJsString(context.State.People.Id[slot]), out var flat) ? flat : null;

        private static bool StressStillHolds(StepContext context, int slot, StressCheckpoint checkpoint)
        {
            var pool = context.State.People;
            return context.State.Step < checkpoint.HoldsUntil &&
                pool.Trek[slot] == checkpoint.Phase &&
                pool.Stress[slot] == checkpoint.Stress &&
                pool.TripSum[slot] == checkpoint.TripSum &&
                pool.TripPartStep[slot] == checkpoint.PartStep &&
                pool.TripPartCut[slot] == checkpoint.PartCut &&
                ReferenceEquals(LedgerOf(context, slot), checkpoint.Ledger);
        }

        /// <summary>
        /// Refreshes the stress of a person on a trip. The stress of a person waiting at a shaft or riding
        /// grows by a known amount each step, so it is only recomputed on the step it can change.
        /// </summary>
        private static void RefreshTravellerStress(StepContext context, int slot, Dictionary<double, StressCheckpoint> checkpoints)
        {
            var pool = context.State.People;
            var phase = pool.Trek[slot];
            var part = PartUnderWay(phase);
            var steady = phase == Queued || phase == Riding;
            if (!steady)
            {
                TripLedger.RefreshPersonStress(context.State, slot, true, part);
                return;
            }
            var personId = pool.Id[slot];
            if (checkpoints.TryGetValue(personId, out var checkpoint) && StressStillHolds(context, slot, checkpoint)) return;
            var holdsUntil = TripLedger.RefreshPersonStress(context.State, slot, true, part);
            checkpoints[personId] = new StressCheckpoint
            {
                Phase = phase,
                Stress = pool.Stress[slot],
                TripSum = pool.TripSum[slot],
                PartStep = pool.TripPartStep[slot],
                PartCut = pool.TripPartCut[slot],
                Ledger = LedgerOf(context, slot),
                HoldsUntil = holdsUntil,
            };
        }

        /// <summary>03:00, when energy is reset for the new day.</summary>
        private const double NightResetStep = 3 * 3600 / Clock.SecondsPerStep;

        /// <summary>Energy lost in a step standing in a line or on a flight of stairs; walking is drained in `Walk`.</summary>
        private static void DrainWhileWaiting(PersonPool pool, int slot, double phase)
        {
            if (phase == Queued || phase == WaitingBesideQueue)
            {
                Energy.DrainEnergy(pool, slot, Balance.EnergyWaitDrain);
            }
            else if (phase == OnStairs)
            {
                Energy.DrainEnergy(pool, slot, Balance.EnergyStairsDrain);
            }
        }

        /// <summary>Phases in which nothing happens until the leg step: flights, a full queue, no route.</summary>
        private static bool WaitsForLegStep(double phase) => !IsWalkingPhase(phase) && phase != Queued && phase != Riding;

        /// <summary>
        /// Once a game minute each traveller feels the noise and dirt of their cell, and one who stands
        /// still adds a little noise to it. Each person has their own step in the minute, so a sixth of
        /// them are visited per step. People inside a car are counted by the car, and the walk in from the
        /// street is not counted.
        /// </summary>
        private static void FeelEnvironment(StepContext context, int slot, double phase)
        {
            if (phase == Riding || phase == Approaching || phase == Departing) return;
            var state = context.State;
            var pool = state.People;
            var id = pool.Id[slot];
            if ((id + state.Step) % StepsPerMinute != 0) return;
            var level = pool.Level[slot];
            var column = pool.Column[slot];
            var minute = Math.Floor(state.Step / StepsPerMinute);
            var parts = Lobbies.CellStressParts(state, level, column, TripLedger.FeltAt(state, slot, level, column));
            var perMinute = parts.Noise + parts.Dirt;
            // An officer with cameras watching the cell makes people there feel less of it.
            var watched = Police.WatchedCells(state);
            if (watched != null && watched.TryGetValue(level, out var row) && column >= 0 && column < row.Length && column == Math.Floor(column) && row[(int)column] == 1)
            {
                perMinute *= WatchedStress;
            }
            TripLedger.AddSurroundings(pool, slot, Heat.StepsFelt(perMinute, 1, id, minute), parts);
            if (!IsWalkingPhase(phase) && UnitUse.MakesStandNoise(pool, slot))
            {
                Heat.AddPersonNoise(state, level, column, NoisePerStand);
            }
        }

        private static void StepPerson(StepContext context, int slot, TrekPass pass)
        {
            var pool = context.State.People;
            var phase = pool.Trek[slot];
            if (phase == Idle || phase == Queued || phase == Riding) return;
            if (IsWalkingPhase(phase))
            {
                if (Walk(context, slot, pass)) ReachLegStart(context, slot);
            }
            else if (pool.LegStep[slot] == context.State.Step)
            {
                if (phase == WaitingBesideQueue) RecheckFullQueue(context, slot, pass);
                else if (phase == NoRoute) Replan(context, slot);
                else FinishFlight(context, slot);
            }
        }

        private static void Advance(TrekPass pass, int slot)
        {
            var context = pass.Context;
            var pool = context.State.People;
            var now = pass.Now;
            pass.MarkDone(slot);
            if (pool.Kind[slot] == Children.ChildKind) return;
            var phase = pool.Trek[slot];
            if (phase == Idle)
            {
                Energy.RestEnergy(pool, slot);
                if ((pool.Id[slot] + now) % StepsPerMinute == 0 && UnitUse.MakesStandNoise(pool, slot))
                {
                    Heat.AddPersonNoise(context.State, pool.Level[slot], pool.Column[slot], NoisePerStand);
                }
                return;
            }
            DrainWhileWaiting(pool, slot, phase);
            var legStep = pool.LegStep[slot];
            var sum = pool.TripSum[slot];
            FeelEnvironment(context, slot, phase);
            if (legStep != now && WaitsForLegStep(phase))
            {
                if (pool.TripSum[slot] != sum) RefreshTravellerStress(context, slot, pass.Checkpoints);
                return;
            }
            StepPerson(context, slot, pass);
            SyncLane(pass, slot);
            if (IsOnTrek(pool, slot) && StressMayHaveMoved(pool, slot, phase, sum, legStep))
            {
                RefreshTravellerStress(context, slot, pass.Checkpoints);
            }
        }

        /// <summary>
        /// Moves everyone on a trip by one step, in increasing person id: one column of walking, the end
        /// of a stair or escalator flight, or a fresh look at a full queue (routing 8.1 to 8.3).
        /// </summary>
        public static SimulationSystem CreateTrekSystem()
        {
            return context =>
            {
                var pool = context.State.People;
                var graph = GraphOf(context);
                if (!SweptGraphs.TryGetValue(graph, out _))
                {
                    SweptGraphs.Add(graph, Swept);
                    ReplanBrokenLegs(context);
                }
                var checkpoints = CheckpointsOf(context);
                var now = context.State.Step;
                if (now % Clock.StepsPerDay == NightResetStep) Energy.ResetEnergy(pool);
                var pass = new TrekPass(context, PlannerFor(graph), pool.Id.Count, AmbientStress.AmbientOf(context.State))
                {
                    Checkpoints = checkpoints,
                    Now = now,
                };
                TrekPasses.AddOrUpdate(context, pass);
                for (var slot = 0; slot < pool.Id.Count; slot++) SyncLane(pass, slot);
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    if (!pass.IsDone(slot)) Advance(pass, slot);
                }
                TrekPasses.Remove(context);
                pass.Release();
            };
        }

        private static readonly List<int> NoChildren = new List<int>();

        /// <summary>Slots of the children that follow this guardian, or an empty list.</summary>
        private static List<int> ChildrenOf(StepContext context, int guardian)
        {
            var index = Children.HouseholdIndexOf(context.State.People, context.State.Step);
            return index.ChildrenOfGuardian.TryGetValue(guardian, out var children) ? children : NoChildren;
        }

        /// <summary>A guardian with children needs a place in the line for each of them as well as for themselves.</summary>
        private static bool QueueIsFullFor(StepContext context, int slot, Shaft shaft, double level, string direction)
        {
            if (Children.IsChild(context.State.People, slot)) return ElevatorQueues.IsQueueFull(shaft, level, direction);
            var needed = 1 + ChildrenOf(context, slot).Count;
            return ElevatorQueues.QueueLength(shaft, level, direction) + needed > Balance.ElevatorQueueCapacity;
        }

        /// <summary>Copies the guardian's leg onto the child, so the child is bound for the same shaft and floor.</summary>
        private static void CopyLeg(PersonPool pool, int child, int guardian, double phase)
        {
            pool.Trek[child] = phase;
            pool.Level[child] = pool.Level[guardian];
            pool.TrekLevel[child] = pool.TrekLevel[guardian];
            pool.TrekColumn[child] = pool.TrekColumn[guardian];
            pool.LegVia[child] = pool.LegVia[guardian];
            pool.LegLevel[child] = pool.LegLevel[guardian];
            pool.LegColumn[child] = pool.LegColumn[guardian];
            pool.LegStep[child] = pool.LegStep[guardian];
            pool.Facing[child] = pool.Facing[guardian];
            pool.Trip[child] = pool.Trip[guardian];
            pool.DueStep[child] = People.NothingDue;
        }

        /// <summary>
        /// Puts each child of the guardian in the line right behind them, in the same hall call, bound for
        /// the same floor. A child still riding out of an earlier car is added by the child system later.
        /// </summary>
        private static void QueueChildrenBehind(StepContext context, int guardian, Shaft shaft, double level, string direction)
        {
            var pool = context.State.People;
            var children = ChildrenOf(context, guardian);
            for (var index = 0; index < children.Count; index++)
            {
                var child = children[index];
                if (pool.Trek[child] == Riding || pool.Trek[child] == Queued) continue;
                var person = People.PersonEntityId(pool.Id[child]);
                var destination = pool.LegLevel[guardian];
                if (!ElevatorQueues.JoinQueue(shaft, level, direction, person, destination, context.State.Step)) continue;
                CopyLeg(pool, child, guardian, Queued);
                var place = ElevatorQueues.QueueLength(shaft, level, direction) - 1;
                pool.Column[child] = LineCell(context, level, pool.LegColumn[guardian], direction, place);
            }
        }

        /// <summary>The guardian leaves a line: the children behind them leave it too.</summary>
        private static void DropChildrenFromQueue(StepContext context, int guardian, List<QueueEntry> queue)
        {
            var pool = context.State.People;
            var children = ChildrenOf(context, guardian);
            for (var index = 0; index < children.Count; index++)
            {
                var child = children[index];
                if (pool.Trek[child] != Queued) continue;
                var person = People.PersonEntityId(pool.Id[child]);
                var at = IndexOfPerson(queue, person);
                if (at >= 0) queue.RemoveAt(at);
                ClearTrek(pool, child);
            }
        }

        /// <summary>A child leaves the line or the car it is in and goes back to following the guardian.</summary>
        private static void ReleaseChild(StepContext context, int slot)
        {
            var pool = context.State.People;
            if (pool.Trek[slot] == Queued) LeaveQueueOf(context, slot);
            if (pool.Trek[slot] == Riding) LeaveCarOf(context, slot);
            ClearTrek(pool, slot);
        }

        /// <summary>
        /// How many children a person at the front of a line would bring into the car with them. The car
        /// lets the guardian in only when it has room for all of them, so the household rides together.
        /// </summary>
        public static double RidersBroughtBy(StepContext context, string person)
        {
            var slot = SlotOfEntity(context, person);
            var pool = context.State.People;
            if (slot < 0 || Children.IsChild(pool, slot)) return 0;
            double queued = 0;
            var children = ChildrenOf(context, slot);
            for (var index = 0; index < children.Count; index++)
            {
                if (pool.Trek[children[index]] == Queued) queued += 1;
            }
            return queued;
        }

        private static bool IsInCar(StepContext context, int slot)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[slot]);
            if (shaft == null) return false;
            var person = People.PersonEntityId(pool.Id[slot]);
            foreach (var car in shaft.Cars)
            {
                if (car.Riders.Contains(person)) return true;
            }
            return false;
        }

        /// <summary>Puts a child who is not in the guardian's line right behind the guardian in it.</summary>
        private static void QueueChildAfter(StepContext context, int guardian, int child)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[guardian]);
            if (shaft == null) return;
            var level = pool.Level[guardian];
            var direction = DirectionBetween(level, pool.LegLevel[guardian]);
            var queue = StoredQueue(shaft, level, direction);
            var self = People.PersonEntityId(pool.Id[guardian]);
            var at = queue != null ? IndexOfPerson(queue, self) : -1;
            if (queue == null || at < 0) return;
            var front = queue[at];
            queue.Insert(at + 1, new QueueEntry
            {
                Person = People.PersonEntityId(pool.Id[child]),
                Destination = pool.LegLevel[guardian],
                JoinedStep = front.JoinedStep,
            });
            CopyLeg(pool, child, guardian, Queued);
            RealignQueue(context, shaft, level, direction);
        }

        /// <summary>Puts a child into the car the guardian rides in, when there is room.</summary>
        private static void SeatChildWithGuardian(StepContext context, int guardian, int child)
        {
            var pool = context.State.People;
            var shaft = ShaftOf(context.State, pool.LegVia[guardian]);
            if (shaft == null) return;
            var self = People.PersonEntityId(pool.Id[guardian]);
            ElevatorCar? car = null;
            foreach (var candidate in shaft.Cars)
            {
                if (candidate.Riders.Contains(self))
                {
                    car = candidate;
                    break;
                }
            }
            if (car == null || car.Riders.Count >= Balance.CarCapacity(shaft.Type)) return;
            var at = car.Riders.IndexOf(self);
            var trip = at >= 0 && at < car.Trips.Count ? car.Trips[at] : null;
            if (trip == null) return;
            car.Riders.Add(People.PersonEntityId(pool.Id[child]));
            car.Trips.Add(new RiderTrip { Destination = trip.Destination, BoardedStep = context.State.Step, WaitSteps = 0 });
            CopyLeg(pool, child, guardian, Riding);
            pool.Column[child] = pool.LegColumn[guardian];
        }

        private static void FollowGuardian(StepContext context, int guardian, int child)
        {
            var pool = context.State.People;
            var guardianPhase = pool.Trek[guardian];
            var childPhase = pool.Trek[child];
            pool.Trip[child] = pool.Trip[guardian];
            var sameLeg = pool.LegVia[child] == pool.LegVia[guardian] && pool.Level[child] == pool.Level[guardian];
            if (childPhase == Queued)
            {
                if ((guardianPhase == Queued || guardianPhase == Riding) && sameLeg) return;
                LeaveQueueOf(context, child);
                ClearTrek(pool, child);
            }
            else if (childPhase == Riding)
            {
                if (IsInCar(context, child)) return;
                ClearTrek(pool, child);
            }
            if (guardianPhase == Queued)
            {
                QueueChildAfter(context, guardian, child);
            }
            else if (guardianPhase == Riding)
            {
                SeatChildWithGuardian(context, guardian, child);
            }
            else
            {
                CopyLeg(pool, child, guardian, guardianPhase);
                pool.Column[child] = pool.Column[guardian];
            }
        }

        /// <summary>
        /// Children have no will of their own. After the elevators move, each child copies the guardian
        /// (the adult of the home with the lowest id): the same place, the same trip, the same sleep or
        /// outing. In a hall line a child stands right behind the guardian and boards the same car on the
        /// next step; a child whose home has no adult left leaves the tower with it.
        /// </summary>
        public static SimulationSystem CreateChildSystem()
        {
            return context =>
            {
                var pool = context.State.People;
                if (!pool.Kind.Contains(Children.ChildKind)) return;
                var index = Children.HouseholdIndexOf(pool, context.State.Step);
                if (index.Orphans.Count > 0)
                {
                    var gone = new List<double>(index.Orphans.Count);
                    foreach (var slot in index.Orphans) gone.Add(pool.Id[slot]);
                    foreach (var id in gone) People.RemovePerson(context.State, id);
                    return;
                }
                foreach (var guardian in index.GuardianOrder)
                {
                    var children = index.ChildrenOfGuardian[guardian];
                    foreach (var child in children) FollowGuardian(context, guardian, child);
                }
            };
        }

        /// <summary>Most transport legs a drawn path follows, so a route that loops can never hang the caller.</summary>
        private const int MaxPathLegs = 24;

        private sealed class PathGraph
        {
            public PathGraph(TransportGraph graph, GraphInputs inputs)
            {
                Graph = graph;
                Inputs = inputs;
            }

            public TransportGraph Graph { get; }
            public GraphInputs Inputs { get; }
        }

        /// <summary>The graph the last path was planned on, kept while the tower's transports stay the same.</summary>
        private static PathGraph? _pathGraph;

        private static TransportGraph PathGraphOf(TowerState state)
        {
            if (_pathGraph == null || !TransportGraph.GraphInputsMatch(state, _pathGraph.Inputs))
            {
                _pathGraph = new PathGraph(new TransportGraph(state), TransportGraph.GraphInputsOf(state));
            }
            return _pathGraph.Graph;
        }

        /// <summary>Where a flight leaves a person who took it toward `toLevel` from `fromLevel`.</summary>
        private static double? FlightExit(TowerState state, string via, double fromLevel, double toLevel)
        {
            if (!state.Transports.TryGetValue(via, out var transport)) return null;
            return TransportGraph.FloorIndex(toLevel) > TransportGraph.FloorIndex(fromLevel) ? FlightTop(transport) : transport.X;
        }

        /// <summary>
        /// The cells a person's trip goes through, from where they stand to where it ends: the foot of each
        /// flight or shaft and the cell it lets them off at, as the route is planned now. Empty while the
        /// person is idle or has no route. The path is only for drawing; the trip itself plans leg by leg.
        /// </summary>
        public static List<TrekPlace> PlannedPath(TowerState state, int slot)
        {
            var pool = state.People;
            if (slot < 0 || slot >= pool.Trek.Count) return new List<TrekPlace>();
            var phase = pool.Trek[slot];
            if (phase == Idle || phase == NoRoute) return new List<TrekPlace>();
            var level = pool.Level[slot];
            var column = pool.Column[slot];
            var legLevel = pool.LegLevel[slot];
            var legColumn = pool.LegColumn[slot];
            var via = pool.LegVia[slot];
            var path = new List<TrekPlace> { new TrekPlace(level, column) };
            void Add(TrekPlace place)
            {
                var last = path[path.Count - 1];
                if (last.Level != place.Level || last.Column != place.Column) path.Add(place);
            }
            var destination = new TrekPlace(pool.TrekLevel[slot], pool.TrekColumn[slot]);

            if (phase == WalkingToDestination)
            {
                Add(destination);
                return path;
            }
            if (phase == Departing)
            {
                Add(new TrekPlace(level, legColumn));
                return path;
            }
            if (phase == Approaching)
            {
                Add(new TrekPlace(level, legColumn));
            }
            else if (phase == WalkingToStairs || phase == WalkingToEscalator || phase == OnStairs || phase == OnEscalator)
            {
                if (phase == WalkingToStairs || phase == WalkingToEscalator) Add(new TrekPlace(level, legColumn));
                Add(new TrekPlace(legLevel, FlightExit(state, TransportKey(via), level, legLevel) ?? legColumn));
            }
            else if (phase == WalkingToShaft || phase == Queued || phase == WaitingBesideQueue)
            {
                Add(new TrekPlace(level, legColumn));
                Add(new TrekPlace(legLevel, legColumn));
            }
            else if (phase == Riding)
            {
                Add(new TrekPlace(legLevel, column));
            }
            else
            {
                Add(destination);
                return path;
            }

            var graph = PathGraphOf(state);
            var planner = PlannerFor(graph);
            var budget = UnpackBudget(pool.TrekBudget[slot]);
            var userClass = UserClassOf(pool, slot);
            var energy = Energy.EnergyLevelOf(pool, slot);
            for (var legs = 0; legs < MaxPathLegs; legs++)
            {
                var at = path[path.Count - 1];
                var plan = planner.Plan(state, new RouteRequest
                {
                    From = new RoutePoint(at.Level, at.Column),
                    To = new RoutePoint(destination.Level, destination.Column),
                    UserClass = userClass,
                    Budget = budget,
                    Energy = energy,
                });
                if (plan == null) return path;
                var leg = plan.FirstLeg;
                if (leg == null) break;
                foreach (var step in leg.Steps)
                {
                    var from = graph.Node(step.From);
                    var to = graph.Node(step.To);
                    if (leg.Kind == "ride")
                    {
                        Add(new TrekPlace(from.Level, from.X));
                        Add(new TrekPlace(to.Level, from.X));
                    }
                    else
                    {
                        Add(new TrekPlace(from.Level, FlightExit(state, step.Via, to.Level, from.Level) ?? from.X));
                        Add(new TrekPlace(to.Level, FlightExit(state, step.Via, from.Level, to.Level) ?? to.X));
                    }
                    budget = RoutePlanner.SpendBudget(budget, step);
                }
            }
            Add(destination);
            return path;
        }
    }
}
