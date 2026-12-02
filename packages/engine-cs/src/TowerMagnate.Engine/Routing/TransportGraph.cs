using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Who a route is for: "maid", "worker" (the other workers of the tower: builders, cleaners, guards,
    /// venue staff and couriers) or "other" (everyone else).
    /// </summary>
    public static class UserClasses
    {
        public const string Maid = "maid";
        public const string Worker = "worker";
        public const string Other = "other";
    }

    public sealed class GraphNode
    {
        internal GraphNode(int id, double level, double x, int run, string role)
        {
            Id = id;
            Level = level;
            X = x;
            Run = run;
            Roles = new List<string> { role };
        }

        public int Id { get; }
        public double Level { get; }
        public double X { get; }
        /// <summary>The walkable run the node stands in; nodes in the same run are joined by walking.</summary>
        public int Run { get; }
        /// <summary>"street-entrance", "subway-entrance", "flight-end" or "shaft-stop".</summary>
        public List<string> Roles { get; }
    }

    public sealed class Link
    {
        internal Link(int to, string kind, string via, double floors, double stopsPassed, bool workersOnly)
        {
            To = to;
            Kind = kind;
            Via = via;
            Floors = floors;
            StopsPassed = stopsPassed;
            WorkersOnly = workersOnly;
            IsStairs = kind == "stairs";
            IsEscalator = kind == "escalator";
            IsService = kind == "service";
        }

        public int To { get; }
        /// <summary>"stairs", "escalator", "standard", "express" or "service".</summary>
        public string Kind { get; }
        /// <summary>The transport or shaft that provides the link.</summary>
        public string Via { get; }
        public double Floors { get; }
        /// <summary>Enabled stops of the shaft strictly between the two ends; 0 for stairs and escalators.</summary>
        public double StopsPassed { get; }
        /// <summary>Service shaft links: only workers, maids included, may take them.</summary>
        public bool WorkersOnly { get; }

        internal bool IsStairs { get; }
        internal bool IsEscalator { get; }
        internal bool IsService { get; }
        /// <summary>A shaft ride: neither stairs nor an escalator.</summary>
        internal bool IsRide => !IsStairs && !IsEscalator;
    }

    public sealed class WalkableRun : ColumnSpan
    {
        internal WalkableRun(int id, double level, double x0, double x1)
        {
            Id = id;
            Level = level;
            X0 = x0;
            X1 = x1;
        }

        public int Id { get; }
        public double Level { get; }
        public List<int> Nodes { get; } = new List<int>();
    }

    /// <summary>One value of the graph inputs: a string or a number, as in the TS list.</summary>
    internal readonly struct GraphInput
    {
        private GraphInput(string? text, double number)
        {
            Text = text;
            Number = number;
        }

        public string? Text { get; }
        public double Number { get; }

        public static GraphInput Of(string text) => new GraphInput(text, 0);

        public static GraphInput Of(double number) => new GraphInput(null, number);

        /// <summary>JS `===`: a string equals the same string, a number the same number, never each other.</summary>
        public bool StrictEquals(GraphInput other)
        {
            if (Text != null || other.Text != null) return Text != null && other.Text != null && string.Equals(Text, other.Text, StringComparison.Ordinal);
            return Number == other.Number;
        }
    }

    /// <summary>Everything the graph is built from, as a flat list of strings and numbers.</summary>
    public sealed class GraphInputs
    {
        internal GraphInputs(List<GraphInput> values)
        {
            Values = values;
        }

        internal List<GraphInput> Values { get; }

        public int Count => Values.Count;
    }

    /// <summary>
    /// Port of routing/transport-graph.ts. The nodes and links route search runs on (routing sections
    /// 2 to 4 and 10). It is built from the tower and rebuilt on build, demolish and stop changes;
    /// lookups never allocate. The module functions are static members of this class.
    /// Shaft stops (TS `ShaftStops`) are a lookup from shaft id to the enabled stops; a shaft without
    /// an entry stops everywhere its type allows.
    /// </summary>
    public sealed partial class TransportGraph
    {
        /// <summary>Routing section 3: a stair or escalator flight has its point on both levels at x + 4.</summary>
        private const double FlightPointOffset = 4;

        private sealed class NodeLinks
        {
            public readonly List<Link> ForMaids = new List<Link>();
            public readonly List<Link> ForWorkers = new List<Link>();
            public readonly List<Link> ForOthers = new List<Link>();
        }

        private List<GraphNode> _nodes = new List<GraphNode>();
        private List<NodeLinks> _links = new List<NodeLinks>();
        private List<WalkableRun> _runs = new List<WalkableRun>();
        private Dictionary<(double Level, double X), int> _nodeByCell = NewCellMap();
        private Dictionary<double, List<WalkableRun>> _runsByLevel = new Dictionary<double, List<WalkableRun>>();

        /// <summary>Grows on every rebuild so caches built on the graph know when to drop.</summary>
        public double Revision { get; private set; }

        public TransportGraph(TowerState state) : this(state, ShaftStopsOf(state)) { }

        public TransportGraph(TowerState state, IReadOnlyDictionary<string, List<double>> stops)
        {
            Rebuild(state, stops);
        }

        public void Rebuild(TowerState state) => Rebuild(state, ShaftStopsOf(state));

        public void Rebuild(TowerState state, IReadOnlyDictionary<string, List<double>> stops)
        {
            Revision += 1;
            _nodes = new List<GraphNode>();
            _links = new List<NodeLinks>();
            _runs = new List<WalkableRun>();
            _nodeByCell = NewCellMap();
            _runsByLevel = new Dictionary<double, List<WalkableRun>>();
            AddRuns(state);
            AddEntrances(state);
            AddFlights(state);
            AddShafts(state, stops);
        }

        public int NodeCount => _nodes.Count;

        public GraphNode Node(int id) => _nodes[id];

        public GraphNode? NodeAtCell(double level, double x) =>
            _nodeByCell.TryGetValue((level, x), out var id) ? _nodes[id] : null;

        /// <summary>The links a person of this class can take from the node.</summary>
        public IReadOnlyList<Link> Neighbours(int id, string userClass)
        {
            var links = _links[id];
            if (userClass == UserClasses.Maid) return links.ForMaids;
            if (userClass == UserClasses.Worker) return links.ForWorkers;
            return links.ForOthers;
        }

        public WalkableRun Run(int id) => _runs[id];

        public WalkableRun? RunAtCell(double level, double x)
        {
            if (!_runsByLevel.TryGetValue(level, out var onLevel)) return null;
            for (var index = 0; index < onLevel.Count; index++)
            {
                var run = onLevel[index];
                if (run.X0 <= x && x <= run.X1) return run;
            }
            return null;
        }

        private void AddRuns(TowerState state)
        {
            foreach (var key in state.Grid.Levels.Keys)
            {
                var level = double.Parse(key, System.Globalization.CultureInfo.InvariantCulture);
                var onLevel = new List<WalkableRun>();
                foreach (var span in WalkableRuns.RunsOn(state, level))
                {
                    var run = new WalkableRun(_runs.Count, level, span.X0, span.X1);
                    _runs.Add(run);
                    onLevel.Add(run);
                }
                _runsByLevel[level] = onLevel;
            }
        }

        /// <summary>The node at the cell, created on first use. Null when no walkable run covers the cell.</summary>
        private int? Point(double level, double x, string role)
        {
            if (_nodeByCell.TryGetValue((level, x), out var existing))
            {
                _nodes[existing].Roles.Add(role);
                return existing;
            }
            var run = RunAtCell(level, x);
            if (run == null) return null;
            var id = _nodes.Count;
            _nodes.Add(new GraphNode(id, level, x, run.Id, role));
            _links.Add(new NodeLinks());
            _nodeByCell[(level, x)] = id;
            run.Nodes.Add(id);
            return id;
        }

        private void AddEntrances(TowerState state)
        {
            var mainLevel = Balance.TowerLayout.MainLobbyFloor;
            double? left = null;
            double? right = null;
            if (state.Grid.Levels.TryGetValue(JsNumber.ToJsString(mainLevel), out var row) && row != null)
            {
                foreach (var span in row.Structure)
                {
                    if (span.Kind != "lobby") continue;
                    left = left == null ? span.X0 : JsMath.Min(left.Value, span.X0);
                    right = right == null ? span.X1 : JsMath.Max(right.Value, span.X1);
                }
            }
            if (left != null && right != null)
            {
                Point(mainLevel, left.Value, "street-entrance");
                if (right.Value != left.Value) Point(mainLevel, right.Value, "street-entrance");
            }
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type != "subway-station") continue;
                var width = Balance.UnitCatalog[unit.Type].Width;
                Point(WalkableRuns.WalkableLevelOfUnit(unit), unit.X + Math.Floor(width / 2), "subway-entrance");
            }
        }

        private void AddFlights(TowerState state)
        {
            foreach (var transport in state.Transports.Values)
            {
                var above = Levels.LevelAbove(transport.Level);
                if (above == null) continue;
                var x = transport.X + FlightPointOffset;
                var lower = Point(transport.Level, x, "flight-end");
                var upper = Point(above.Value, x, "flight-end");
                if (lower == null || upper == null) continue;
                Connect(lower.Value, upper.Value, transport.Type, transport.Id, 1, 0, false);
            }
        }

        private void AddShafts(TowerState state, IReadOnlyDictionary<string, List<double>> stops)
        {
            var reachedLevels = new List<double>();
            var reachedNodes = new List<int>();
            var reachedStops = new List<double>();
            foreach (var shaft in state.Shafts.Values)
            {
                var column = ShaftColumn(shaft);
                reachedLevels.Clear();
                reachedNodes.Clear();
                reachedStops.Clear();
                var chosen = stops.TryGetValue(shaft.Id, out var listed) ? listed : null;
                var enabled = EnabledStops(shaft, chosen);
                for (var stop = 0; stop < enabled.Count; stop++)
                {
                    var level = enabled[stop];
                    var node = Point(level, column, "shaft-stop");
                    if (node == null) continue;
                    reachedLevels.Add(level);
                    reachedNodes.Add(node.Value);
                    reachedStops.Add(stop);
                }
                for (var index = 0; index < reachedNodes.Count; index++)
                {
                    for (var other = index + 1; other < reachedNodes.Count; other++)
                    {
                        Connect(
                            reachedNodes[index],
                            reachedNodes[other],
                            shaft.Type,
                            shaft.Id,
                            Math.Abs(FloorIndex(reachedLevels[index]) - FloorIndex(reachedLevels[other])),
                            reachedStops[other] - reachedStops[index] - 1,
                            shaft.Type == "service");
                    }
                }
            }
        }

        private void Connect(int a, int b, string kind, string via, double floors, double stopsPassed, bool workersOnly)
        {
            AddLink(a, new Link(b, kind, via, floors, stopsPassed, workersOnly));
            AddLink(b, new Link(a, kind, via, floors, stopsPassed, workersOnly));
        }

        /// <summary>
        /// Routing R-06 and R-07: workers take every link, maids every link but escalators, and
        /// everyone else every link but service shafts.
        /// </summary>
        private void AddLink(int from, Link link)
        {
            var links = _links[from];
            links.ForWorkers.Add(link);
            if (link.Kind != "escalator") links.ForMaids.Add(link);
            if (link.Kind != "service") links.ForOthers.Add(link);
        }

        /// <summary>The stops a shaft serves: none while the player has it switched off.</summary>
        public static List<double> ServedStops(Shaft shaft) => shaft.Disabled == true ? new List<double>() : shaft.Stops;

        /// <summary>The enabled stops each shaft has in the tower state.</summary>
        public static Dictionary<string, List<double>> ShaftStopsOf(TowerState state)
        {
            var stops = new Dictionary<string, List<double>>(StringComparer.Ordinal);
            foreach (var shaft in state.Shafts.Values) stops[shaft.Id] = ServedStops(shaft);
            return stops;
        }

        /// <summary>Position counted in floors, with no level 0.</summary>
        public static double FloorIndex(double level) => Levels.IsBasement(level) ? level : level - 1;

        private static double ShaftColumn(Shaft shaft)
        {
            var width = Balance.UnitCatalog[Shared.Units.ShaftUnitTypes[shaft.Type]].Width;
            return shaft.X + Math.Floor(width / 2);
        }

        /// <summary>Routing section 4: the chosen stops, or every level the shaft type allows by default.</summary>
        private static List<double> EnabledStops(Shaft shaft, List<double>? chosen)
        {
            var levels = chosen ?? Shafts.ShaftLevels(shaft);
            var enabled = new List<double>();
            foreach (var level in levels)
            {
                var allowed = Shafts.IsInsideShaft(shaft, level) && (shaft.Type != "express" || Shafts.IsExpressStop(level));
                // A Set keeps the first of equal levels; -0 and 0 never reach here, IsInsideShaft refuses level 0.
                if (allowed && !enabled.Contains(level)) enabled.Add(level);
            }
            JsArray.StableSort(enabled, (a, b) => CompareNumbers(FloorIndex(a) - FloorIndex(b)));
            return enabled;
        }

        private static int CompareNumbers(double difference) => difference < 0 ? -1 : difference > 0 ? 1 : 0;

        private static Dictionary<(double Level, double X), int> NewCellMap() =>
            new Dictionary<(double Level, double X), int>(CellComparer.Instance);

        /// <summary>
        /// Cells compare as the TS key `${level}:${x}` does: equal numbers are equal, -0 equals 0 and NaN
        /// equals NaN.
        /// </summary>
        private sealed class CellComparer : IEqualityComparer<(double Level, double X)>
        {
            public static readonly CellComparer Instance = new CellComparer();

            public bool Equals((double Level, double X) a, (double Level, double X) b) =>
                Same(a.Level, b.Level) && Same(a.X, b.X);

            public int GetHashCode((double Level, double X) cell) =>
                unchecked(Normal(cell.Level).GetHashCode() * 397 ^ Normal(cell.X).GetHashCode());

            private static bool Same(double a, double b) => a == b || (double.IsNaN(a) && double.IsNaN(b));

            private static double Normal(double value) => value == 0 ? 0 : double.IsNaN(value) ? double.NaN : value;
        }

        /// <summary>
        /// Walks everything the graph is built from: the rows of every level, the flights and the shafts
        /// with their stops. The rows hold every unit, subway stations included, and a unit never changes
        /// type, so the units themselves need no walk. Stops early when `visit` returns false.
        /// </summary>
        private static bool VisitGraphInputs<TVisitor>(TowerState state, ref TVisitor visit) where TVisitor : struct, IInputVisitor
        {
            foreach (var entry in state.Grid.Levels.Entries)
            {
                var row = entry.Value;
                if (row == null) continue;
                if (!visit.Visit(GraphInput.Of(entry.Key))) return false;
                foreach (var span in row.Structure)
                {
                    if (!visit.Visit(GraphInput.Of(span.Kind)) || !visit.Visit(GraphInput.Of(span.X0)) || !visit.Visit(GraphInput.Of(span.X1))) return false;
                }
                foreach (var span in row.Occupants)
                {
                    var occupant = span.Occupant;
                    if (!visit.Visit(GraphInput.Of(occupant.Kind)) || !visit.Visit(GraphInput.Of(OccupantId(occupant))) ||
                        !visit.Visit(GraphInput.Of(span.X0)) || !visit.Visit(GraphInput.Of(span.X1)))
                    {
                        return false;
                    }
                }
            }
            foreach (var flight in state.Transports.Values)
            {
                if (!visit.Visit(GraphInput.Of("F")) || !visit.Visit(GraphInput.Of(flight.Id)) || !visit.Visit(GraphInput.Of(flight.Type))) return false;
                if (!visit.Visit(GraphInput.Of(flight.Level)) || !visit.Visit(GraphInput.Of(flight.X))) return false;
            }
            foreach (var shaft in state.Shafts.Values)
            {
                if (!visit.Visit(GraphInput.Of("E")) || !visit.Visit(GraphInput.Of(shaft.Id)) || !visit.Visit(GraphInput.Of(shaft.Type)) ||
                    !visit.Visit(GraphInput.Of(shaft.X)))
                {
                    return false;
                }
                var served = ServedStops(shaft);
                if (!visit.Visit(GraphInput.Of(shaft.Bottom)) || !visit.Visit(GraphInput.Of(shaft.Top)) || !visit.Visit(GraphInput.Of(served.Count))) return false;
                foreach (var stop in served)
                {
                    if (!visit.Visit(GraphInput.Of(stop))) return false;
                }
            }
            return true;
        }

        private static string OccupantId(OccupantRef occupant)
        {
            switch (occupant)
            {
                case UnitOccupant unit: return unit.Id;
                case TransportOccupant transport: return transport.Id;
                case ShaftOccupant shaft: return shaft.Id;
                default: return "";
            }
        }

        private interface IInputVisitor
        {
            bool Visit(GraphInput value);
        }

        private struct Collector : IInputVisitor
        {
            public List<GraphInput> Values;

            public bool Visit(GraphInput value)
            {
                Values.Add(value);
                return true;
            }
        }

        private struct Matcher : IInputVisitor
        {
            public List<GraphInput> Expected;
            public int Index;

            public bool Visit(GraphInput value)
            {
                var index = Index++;
                return index < Expected.Count && Expected[index].StrictEquals(value);
            }
        }

        /// <summary>The inputs of the graph of `state`. Two states with equal inputs give the same graph.</summary>
        public static GraphInputs GraphInputsOf(TowerState state)
        {
            var collector = new Collector { Values = new List<GraphInput>() };
            VisitGraphInputs(state, ref collector);
            return new GraphInputs(collector.Values);
        }

        /// <summary>True when `state` still has the graph inputs `inputs`, without building a new list.</summary>
        public static bool GraphInputsMatch(TowerState state, GraphInputs inputs)
        {
            var matcher = new Matcher { Expected = inputs.Values, Index = 0 };
            var same = VisitGraphInputs(state, ref matcher);
            return same && matcher.Index == inputs.Values.Count;
        }
    }
}
