using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime;
using TowerMagnate.Engine.Shared;
using TowerMagnate.Engine.Tests;

namespace TowerMagnate.Engine.Bench
{
    /// <summary>
    /// The C# engine benchmarks. `full` (the default) is the performance target: the 15,000-person tower of
    /// testing/full-tower.ts stepped one step per call for one game day after one day of warm-up.
    /// `people`, `routes` and `transport` port scripts/bench-person-pool.ts, bench-route-planner.ts and
    /// bench-transport.ts. `all` runs every bench. `--runs N` repeats the full-tower run N times.
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// Steps per real second at speed 5. packages/host/src/runner/real-time.ts: a game day
        /// (STEPS_PER_DAY = 8640, engine/src/clock.ts) lasts REAL_MS_PER_GAME_DAY = 24 * 60 * 1000 ms, so
        /// speed 1 is 6 steps a second; tower-runner.ts catchUp multiplies the elapsed time by the speed.
        /// apps/web/src/ui/speed/gameSpeed.ts: GAME_SPEEDS = [1, 2, 5, 10, 20], key 5 picks 20.
        /// 6 * 20 = 120 steps a second.
        /// </summary>
        public const double Speed5StepsPerSecond = 8640.0 / (24 * 60) * 20;

        /// <summary>Half of one core: the share of a core a step may use at speed 5.</summary>
        private const double CoreShareBudget = 0.5;

        private static int Main(string[] args)
        {
            var runs = 1;
            var benches = new List<string>();
            for (var index = 0; index < args.Length; index++)
            {
                if (args[index] == "--write-full-tower")
                {
                    if (index + 1 >= args.Length)
                    {
                        Console.Error.WriteLine("--write-full-tower needs a file path.");
                        return 2;
                    }
                    FullTowerBench.WriteFullTower(args[index + 1]);
                    return 0;
                }
                if (args[index] == "--runs" && index + 1 < args.Length) runs = int.Parse(args[++index]);
                else benches.Add(args[index]);
            }
            if (benches.Count == 0) benches.Add("full");
            if (benches.Contains("all")) benches = new List<string> { "people", "routes", "transport", "full" };

            Console.WriteLine($"Machine: {Environment.ProcessorCount} logical processors, {CpuName()}, .NET {Environment.Version}, server GC {GCSettings.IsServerGC}");
            var passed = true;
            foreach (var bench in benches)
            {
                Console.WriteLine();
                switch (bench)
                {
                    case "full": passed &= FullTowerBench.Run(runs); break;
                    case "people": passed &= PeopleBench.Run(); break;
                    case "routes": passed &= RouteBench.Run(); break;
                    case "transport": passed &= TransportBench.Run(); break;
                    default:
                        Console.Error.WriteLine($"Unknown bench {bench}; use full, people, routes, transport or all.");
                        return 2;
                }
            }
            return passed ? 0 : 1;
        }

        private static string CpuName()
        {
            var name = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
            if (!OperatingSystem.IsWindows()) return name ?? "unknown CPU";
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (key?.GetValue("ProcessorNameString") is string registryName) name = registryName.Trim();
            }
            catch (Exception)
            {
                // Not Windows: keep the environment value.
            }
            return name ?? "unknown CPU";
        }

        internal static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        internal static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(value => value).ToArray();
            return sorted.Length == 0 ? double.NaN : sorted[sorted.Length / 2];
        }

        internal static double Percentile(double[] sorted, double share) => sorted[(int)Math.Floor(sorted.Length * share)];

        internal static double Spread(IReadOnlyList<double> values) => (values.Max() - values.Min()) / values.Min();

        /// <summary>Bytes each system allocated over the timed steps, in NamedTowerSystems order.</summary>
        internal static long[] SystemBytes = new long[Step.NamedTowerSystems.Count];

        internal static Engine TimedEngine(double[][] perSystem, Func<int> timedIndex)
        {
            SystemBytes = new long[Step.NamedTowerSystems.Count];
            var systems = new List<SimulationSystem>();
            for (var systemIndex = 0; systemIndex < Step.NamedTowerSystems.Count; systemIndex++)
            {
                var own = perSystem[systemIndex];
                var system = Step.NamedTowerSystems[systemIndex].System;
                var at = systemIndex;
                systems.Add(context =>
                {
                    var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
                    var started = Stopwatch.GetTimestamp();
                    system(context);
                    var elapsed = Stopwatch.GetTimestamp() - started;
                    var index = timedIndex();
                    if (index < 0) return;
                    own[index] = Ms(elapsed);
                    SystemBytes[at] += GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
                });
            }
            return Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
        }

        internal static bool FullTowerPasses(double medianMs) => medianMs * Speed5StepsPerSecond <= CoreShareBudget * 1000;

        internal static int PeopleOnTheMove(TowerState state)
        {
            var moving = 0;
            var count = (int)People.PeopleCount(state.People);
            for (var slot = 0; slot < count; slot++)
            {
                if (Trek.IsOnTrek(state.People, slot)) moving++;
            }
            return moving;
        }

        private static readonly QueuedCommand[] NoCommands = Array.Empty<QueuedCommand>();
        private static int _accepted;

        /// <summary>
        /// The commands a player sends before the next step: an `acceptStars` when a new rating holds the
        /// clock (testing/accept-stars.ts). Without it the bench towers stop at their first promotion,
        /// a few steps in, and the timed day measures a frozen tower.
        /// </summary>
        internal static IReadOnlyList<QueuedCommand> PlayerCommands(TowerState state)
        {
            if (state.StarsPending != true) return NoCommands;
            _accepted += 1;
            return new[] { new QueuedCommand { Id = "accept-stars-" + _accepted, Command = new AcceptStarsCommand() } };
        }

        /// <summary>Runs `steps` steps in one call, accepting every new rating at once (stepAcceptingStars).</summary>
        internal static void StepAcceptingStars(Engine engine, TowerState state, int steps)
        {
            var target = state.Step + steps;
            engine.Step(state, NoCommands, steps);
            while (state.StarsPending == true) engine.Step(state, PlayerCommands(state), (int)(target - state.Step));
        }
    }

    /// <summary>Port of testing/full-tower.ts: 2,500 leased offices of 6 workers on 100 floors.</summary>
    internal static class FullTowerBench
    {
        private const double Floors = 100;
        private const double TowerX1 = 374;
        private const double ZoneFloors = 25;
        private const int ShaftsPerZone = 6;
        private static readonly double[] CarsPerShaftByZone = { 4, 4, 4, 4 };
        private const double ShaftSpacing = 4;
        private const double ZoneSpacing = 30;
        private const double StairsX = 124;
        private const double FirstOfficeX = 130;
        private const double OfficeWidth = 9;
        private const int Offices = 2_500;
        public const int FullTowerPeople = 15_000;

        private static readonly int StepsPerDay = (int)Clock.StepsPerDay;

        public static TowerState FullTower()
        {
            var shafts = new List<PlannedShaft>();
            var zones = (int)(Floors / ZoneFloors);
            for (var zone = 0; zone < zones; zone++)
            {
                var bottom = zone * ZoneFloors + 1;
                for (var index = 0; index < ShaftsPerZone; index++)
                {
                    var x = ShaftSpacing + zone * ZoneSpacing + index * ShaftSpacing;
                    shafts.Add(new PlannedShaft { Type = "standard", X = x, Bottom = bottom, Top = bottom + ZoneFloors - 1, Cars = CarsPerShaftByZone[zone] });
                }
            }
            var units = new List<PlannedUnit>();
            for (double level = 2; units.Count < Offices; level++)
            {
                for (var x = FirstOfficeX; x + OfficeWidth - 1 <= TowerX1; x += OfficeWidth)
                {
                    if (units.Count < Offices) units.Add(new PlannedUnit { Type = "office", Level = level, X = x });
                }
            }
            var plan = TowerBuilder.PlainTowerPlan(Floors, 0, TowerX1);
            plan.Units = units;
            plan.Shafts = shafts;
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            for (var zone = 1; zone < zones; zone++) RoutingTowers.AddFlight(state, "stairs", StairsX, zone * ZoneFloors);
            var context = new StepContext(state);
            foreach (var id in built.UnitIds)
            {
                Leases.MoveInTenant(context, id);
                People.AddPeopleForUnit(state, id);
            }
            return state;
        }

        /// <summary>
        /// Writes the gzip save of the tower the bench times: the full tower after its warm-up day, so the
        /// first commuter plans are already drawn. Used by the Unity timing check.
        /// </summary>
        public static void WriteFullTower(string path)
        {
            var engine = EngineApi.CreateEngine(new EngineRules(EngineApi.TowerCommandHandlers, EngineApi.TowerSystems));
            var state = FullTower();
            while (state.Step < StepsPerDay) engine.Step(state, Program.PlayerCommands(state), 1);
            var bytes = EngineApi.ToGzip(state);
            var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);
            System.IO.File.WriteAllBytes(path, bytes);
            Console.WriteLine($"Wrote {path} ({bytes.Length} bytes, step {state.Step}, {People.PeopleCount(state.People)} people)");
        }

        private sealed class DayResult
        {
            public double MedianMs;
            public double AverageMs;
            public double P95Ms;
            public double P99Ms;
            public double MaxMs;
            public double BytesPerStep;
            public int Gen0;
            public int Gen1;
            public int Gen2;
            public int Promotions;
            public double CommandMs;
            public double CloneMs;
            public int PeakMoving;
            public double[][] PerSystem = Array.Empty<double[]>();
        }

        private static DayResult TimeOneDay()
        {
            var perSystem = Step.NamedTowerSystems.Select(_ => new double[StepsPerDay]).ToArray();
            var timing = -1;
            var engine = Program.TimedEngine(perSystem, () => timing);
            var state = FullTower();
            if (People.PeopleCount(state.People) != FullTowerPeople)
            {
                throw new InvalidOperationException($"Expected {FullTowerPeople} people, built {People.PeopleCount(state.People)}");
            }
            // Day 0 is the warm-up: the first commuter plans are drawn at the 00:00 after the start.
            while (state.Step < StepsPerDay) engine.Step(state, Program.PlayerCommands(state), 1);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var times = new double[StepsPerDay];
            var gen0 = GC.CollectionCount(0);
            var gen1 = GC.CollectionCount(1);
            var gen2 = GC.CollectionCount(2);
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var dayStart = state.Step;
            var promotions = 0;
            var peakMoving = 0;
            while (state.Step < dayStart + StepsPerDay)
            {
                // A call held by a new rating and the accepting call after it count as one step.
                var index = (int)(state.Step - dayStart);
                timing = index;
                var commands = Program.PlayerCommands(state);
                if (commands.Count > 0) promotions += 1;
                var started = Stopwatch.GetTimestamp();
                engine.Step(state, commands, 1);
                times[index] += Program.Ms(Stopwatch.GetTimestamp() - started);
                if (state.Step % 60 == 0) peakMoving = Math.Max(peakMoving, Program.PeopleOnTheMove(state));
            }
            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            // A command runs on a copy of the whole state (step.ts). Not part of the target: printed for information.
            var commandTimes = new List<double>();
            for (var command = 0; command < 3; command++)
            {
                var accept = new[] { new QueuedCommand { Id = "bench-command-" + command, Command = new AcceptStarsCommand() } };
                var started = Stopwatch.GetTimestamp();
                engine.Step(state, accept, 0);
                commandTimes.Add(Program.Ms(Stopwatch.GetTimestamp() - started));
            }
            var cloneTimes = new List<double>();
            for (var copy = 0; copy < 9; copy++)
            {
                var started = Stopwatch.GetTimestamp();
                state.Clone();
                cloneTimes.Add(Program.Ms(Stopwatch.GetTimestamp() - started));
            }
            var sorted = times.OrderBy(time => time).ToArray();
            return new DayResult
            {
                MedianMs = Program.Percentile(sorted, 0.5),
                AverageMs = sorted.Average(),
                P95Ms = Program.Percentile(sorted, 0.95),
                P99Ms = Program.Percentile(sorted, 0.99),
                MaxMs = sorted[sorted.Length - 1],
                BytesPerStep = (double)allocated / StepsPerDay,
                Gen0 = GC.CollectionCount(0) - gen0,
                Gen1 = GC.CollectionCount(1) - gen1,
                Gen2 = GC.CollectionCount(2) - gen2,
                Promotions = promotions,
                CommandMs = Program.Median(commandTimes),
                CloneMs = Program.Median(cloneTimes),
                PeakMoving = peakMoving,
                PerSystem = perSystem,
            };
        }

        public static bool Run(int runs)
        {
            Console.WriteLine($"Full tower: {FullTowerPeople} people, one-step calls over day 1 ({StepsPerDay} steps) after day 0 as warm-up, {runs} run(s)");
            Console.WriteLine($"Speed5StepsPerSecond: {Program.Speed5StepsPerSecond}");
            var results = new List<DayResult>();
            for (var run = 0; run < runs; run++)
            {
                var result = TimeOneDay();
                results.Add(result);
                Console.WriteLine(
                    $"  run {run + 1}: median {result.MedianMs:F3} ms, average {result.AverageMs:F3}, p95 {result.P95Ms:F3}, p99 {result.P99Ms:F3}, max {result.MaxMs:F3}, " +
                    $"{result.BytesPerStep:F0} bytes allocated per step, GCs gen0/1/2 {result.Gen0}/{result.Gen1}/{result.Gen2}, " +
                    $"{result.Promotions} new ratings accepted, peak people on the move {result.PeakMoving}");
            }
            var median = Program.Median(results.Select(result => result.MedianMs));
            var p99 = Program.Median(results.Select(result => result.P99Ms));
            var average = Program.Median(results.Select(result => result.AverageMs));
            var bytes = Program.Median(results.Select(result => result.BytesPerStep));
            var share = median * Program.Speed5StepsPerSecond / 1000;
            var averageShare = average * Program.Speed5StepsPerSecond / 1000;
            Console.WriteLine($"Median step: {median:F3} ms, p99 {p99:F3} ms, average {average:F3} ms");
            Console.WriteLine($"Share of one core at speed 5: {share:P1} by the median, {averageShare:P1} by the average (budget 50%)");
            Console.WriteLine($"Allocated per step: {bytes:F0} bytes");
            Console.WriteLine($"One command (acceptStars, no steps), with the state copy every command makes: {Program.Median(results.Select(result => result.CommandMs)):F1} ms (information)");
            Console.WriteLine($"The state copy alone, median of 9: {Program.Median(results.Select(result => result.CloneMs)):F1} ms (information)");
            Console.WriteLine("Per system, median over runs of average / p99 / max ms per step, and bytes allocated per step in the last run:");
            for (var index = 0; index < Step.NamedTowerSystems.Count; index++)
            {
                var of = new Func<Func<double[], double>, double>(pick => Program.Median(results.Select(result => pick(result.PerSystem[index]))));
                var avg = of(values => values.Average());
                var p99System = of(values => Program.Percentile(values.OrderBy(v => v).ToArray(), 0.99));
                var max = of(values => values.Max());
                var systemBytes = Program.SystemBytes[index] / (double)StepsPerDay;
                Console.WriteLine($"  {avg,8:F4} {p99System,8:F4} {max,8:F4} {systemBytes,10:F0}  {Step.NamedTowerSystems[index].Name}");
            }
            var passed = Program.FullTowerPasses(median);
            Console.WriteLine($"median_ms * Speed5StepsPerSecond = {median * Program.Speed5StepsPerSecond:F1} (pass at <= 500): {(passed ? "PASS" : "FAIL")}");
            return passed;
        }
    }

    /// <summary>Port of scripts/bench-person-pool.ts: one step over 20,000 idle people.</summary>
    internal static class PeopleBench
    {
        private const int PeopleTotal = 20_000;
        private const int StepsPerSample = 2_000;
        private const int SamplesPerRun = 7;
        private const int Runs = 3;
        private const double StepBudgetMs = 0.3;
        private const double HeapBudgetMb = 40;
        private const double RunTolerance = 0.15;
        private const int MaxAttempts = 5;

        private static TowerState TowerWithPeople()
        {
            var state = State.CreateTower(20261124);
            var offices = PeopleTotal / 6;
            for (var index = 1; index <= offices; index++)
            {
                var id = "u" + index;
                state.Units.Set(id, Units.NewUnit(id, "office", 0, 2));
                People.AddPeopleForUnit(state, id);
            }
            var roomId = "u" + (offices + 1);
            state.Units.Set(roomId, Units.NewUnit(roomId, "double-room", 0, 3));
            People.AddPeopleForUnit(state, roomId);
            return state;
        }

        public static bool Run()
        {
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { People.CreatePeopleSystem((context, slot) => { }) }));
            var heapBefore = GC.GetTotalMemory(true);
            var tower = TowerWithPeople();
            var poolHeapMb = (GC.GetTotalMemory(true) - heapBefore) / (1024.0 * 1024.0);
            if (People.PeopleCount(tower.People) != PeopleTotal) throw new InvalidOperationException("Wrong people count");
            var empty = Array.Empty<QueuedCommand>();

            double TimeOneRun()
            {
                var samples = new List<double>();
                for (var sample = 0; sample < SamplesPerRun; sample++)
                {
                    var started = Stopwatch.GetTimestamp();
                    engine.Step(tower, empty, StepsPerSample);
                    samples.Add(Program.Ms(Stopwatch.GetTimestamp() - started) / StepsPerSample);
                }
                return Program.Median(samples);
            }

            TimeOneRun();
            // A step over idle people takes microseconds, so timer noise can split the runs: try again a few times.
            var stepTimes = Enumerable.Range(0, Runs).Select(_ => TimeOneRun()).ToList();
            for (var attempt = 1; attempt < MaxAttempts && Program.Spread(stepTimes) > RunTolerance; attempt++)
            {
                stepTimes = Enumerable.Range(0, Runs).Select(_ => TimeOneRun()).ToList();
            }
            var stepMs = Program.Median(stepTimes);
            const int singleCalls = 200;
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var singleStarted = Stopwatch.GetTimestamp();
            for (var call = 0; call < singleCalls; call++) engine.Step(tower, empty, 1);
            var singleCallMs = Program.Ms(Stopwatch.GetTimestamp() - singleStarted) / singleCalls;
            var singleBytes = (GC.GetAllocatedBytesForCurrentThread() - allocatedBefore) / (double)singleCalls;
            var runsAgree = Program.Spread(stepTimes) <= RunTolerance;
            Console.WriteLine($"People pool: {PeopleTotal} idle people, {SamplesPerRun}x{StepsPerSample} steps per run");
            Console.WriteLine($"runs (ms per step): {string.Join(", ", stepTimes.Select(time => time.ToString("F4")))}");
            Console.WriteLine($"median step: {stepMs:F4} ms (budget {StepBudgetMs} ms)");
            Console.WriteLine($"one Step() call of 1 step: {singleCallMs:F3} ms, {singleBytes:F0} bytes allocated (info)");
            Console.WriteLine($"runs agree within 15%: {(runsAgree ? "yes" : "no, result void, rerun")}");
            Console.WriteLine($"pool heap: {poolHeapMb:F2} MB (budget {HeapBudgetMb} MB)");
            var passed = runsAgree && stepMs <= StepBudgetMs && poolHeapMb <= HeapBudgetMb;
            Console.WriteLine(passed ? "PASS" : "FAIL");
            return passed;
        }
    }

    /// <summary>Port of scripts/bench-route-planner.ts: 3000 trips on the 100-floor tower with warm tables.</summary>
    internal static class RouteBench
    {
        private const int Trips = 3000;
        private const double BudgetMicroseconds = 20;
        private const double TowerWidth = 375;
        private const double TopLevel = 100;
        private const int Destinations = 200;
        private const double RunAgreement = 0.15;
        private const int MaxAttempts = 10;

        public static bool Run()
        {
            var state = RoutingTowers.HundredFloorTower();
            var graph = new TransportGraph(state);
            graph.Rebuild(state);
            double value = 7;
            double Random()
            {
                value = (value * 1664525 + 1013904223) % 4294967296;
                return value / 4294967296;
            }
            RoutePoint Point() => new RoutePoint(1 + Math.Floor(Random() * TopLevel), Math.Floor(Random() * TowerWidth));
            var destinations = Enumerable.Range(0, Destinations).Select(_ => Point()).ToList();
            var trips = new List<RouteRequest>();
            for (var trip = 0; trip < Trips; trip++)
            {
                var from = Point();
                var to = destinations[(int)Math.Floor(Random() * Destinations)];
                trips.Add(new RouteRequest { From = from, To = to, UserClass = UserClasses.Other });
            }
            var planner = new TripPlanner(graph);
            void PlanAll()
            {
                foreach (var trip in trips) planner.Plan(state, trip);
            }

            var coldStarted = Stopwatch.GetTimestamp();
            PlanAll();
            var coldMicroseconds = Program.Ms(Stopwatch.GetTimestamp() - coldStarted) * 1000 / Trips;
            Console.WriteLine($"Routes: cold table fills {coldMicroseconds:F1} us per trip (informational)");
            double? medianMs = null;
            for (var attempt = 0; attempt < MaxAttempts && medianMs == null; attempt++)
            {
                var durations = new List<double>();
                for (var run = 0; run < 3; run++)
                {
                    var started = Stopwatch.GetTimestamp();
                    PlanAll();
                    durations.Add(Program.Ms(Stopwatch.GetTimestamp() - started));
                }
                durations.Sort();
                if (durations[2] - durations[0] <= durations[0] * RunAgreement) medianMs = durations[1];
            }
            if (medianMs == null)
            {
                Console.Error.WriteLine("Runs never agreed within 15%, result void.");
                return false;
            }
            var microseconds = medianMs.Value * 1000 / Trips;
            Console.WriteLine($"Route planning (cached): median {microseconds:F1} us per trip (budget {BudgetMicroseconds} us)");
            var passed = microseconds < BudgetMicroseconds;
            Console.WriteLine(passed ? "PASS" : "FAIL");
            return passed;
        }
    }

    /// <summary>Port of scripts/bench-transport.ts and testing/transport-scenario.ts: one weekday of the 60-floor tower.</summary>
    internal static class TransportBench
    {
        private const double Floors = 60;
        private const int Offices = 500;
        private const double OfficeWidth = 9;
        private const int OfficesPerFloor = 9;
        private const int ShaftColumnsPerHalf = 6;
        private const double TowerX1 = 200;
        private const double SplitLevel = 30;
        private const int Runs = 3;
        private const int SampleEvery = 60;
        private const double MaxSpread = 0.15;
        private const double MaxAverageMs = 1.0;
        private const double MaxP99Ms = 5;
        private static readonly int StepsPerDay = (int)Clock.StepsPerDay;
        private static readonly double ThreeAm = Clock.StepsPerDay + 3 * Calendar.StepsPerHour;

        public static TowerState SixtyFloorTower()
        {
            var shafts = new List<PlannedShaft>();
            for (var index = 0; index < ShaftColumnsPerHalf; index++)
            {
                double x = 4 + index * 4;
                shafts.Add(new PlannedShaft { Type = "standard", X = x, Bottom = 1, Top = SplitLevel });
                shafts.Add(new PlannedShaft { Type = "standard", X = x + 30, Bottom = SplitLevel + 1, Top = Floors });
            }
            var units = new List<PlannedUnit>();
            for (double level = 2; units.Count < Offices; level++)
            {
                for (var slot = 0; slot < OfficesPerFloor && units.Count < Offices; slot++)
                {
                    units.Add(new PlannedUnit { Type = "office", Level = level, X = 60 + slot * OfficeWidth });
                }
            }
            var plan = TowerBuilder.PlainTowerPlan(Floors, 0, TowerX1);
            plan.Units = units;
            plan.Shafts = shafts;
            var built = TowerBuilder.BuildTower(plan);
            RoutingTowers.AddFlight(built.State, "stairs", 40, SplitLevel);
            foreach (var id in built.UnitIds) People.AddPeopleForUnit(built.State, id);
            return built.State;
        }

        private sealed class WeekdayRun
        {
            public double AverageMs;
            public double P99Ms;
            public double[] SystemAverageMs = Array.Empty<double>();
            public int MovingAt3am;
            public int MostMoving;
            public double People;
        }

        private static WeekdayRun RunWeekday()
        {
            var state = SixtyFloorTower();
            var people = People.PeopleCount(state.People);
            var total = new double[StepsPerDay];
            var perSystem = Step.NamedTowerSystems.Select(_ => new double[StepsPerDay]).ToArray();
            var systems = new List<SimulationSystem>();
            for (var systemIndex = 0; systemIndex < Step.NamedTowerSystems.Count; systemIndex++)
            {
                var own = perSystem[systemIndex];
                var system = Step.NamedTowerSystems[systemIndex].System;
                systems.Add(context =>
                {
                    var started = Stopwatch.GetTimestamp();
                    system(context);
                    var index = (int)(context.State.Step - 1 - Clock.StepsPerDay);
                    if (index < 0) return;
                    var elapsed = Program.Ms(Stopwatch.GetTimestamp() - started);
                    total[index] += elapsed;
                    own[index] = elapsed;
                });
            }
            var engine = Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
            var movingAt3am = -1;
            var mostMoving = 0;
            Program.StepAcceptingStars(engine, state, StepsPerDay);
            for (var chunk = 0; chunk < StepsPerDay / SampleEvery; chunk++)
            {
                Program.StepAcceptingStars(engine, state, SampleEvery);
                var moving = Program.PeopleOnTheMove(state);
                if (state.Step == ThreeAm) movingAt3am = moving;
                mostMoving = Math.Max(mostMoving, moving);
            }
            var sorted = total.OrderBy(time => time).ToArray();
            return new WeekdayRun
            {
                AverageMs = total.Average(),
                P99Ms = Program.Percentile(sorted, 0.99),
                SystemAverageMs = perSystem.Select(values => values.Average()).ToArray(),
                MovingAt3am = movingAt3am,
                MostMoving = mostMoving,
                People = people,
            };
        }

        private static List<string> Problems(List<WeekdayRun> runs)
        {
            var averages = runs.Select(run => run.AverageMs).ToList();
            var p99s = runs.Select(run => run.P99Ms).ToList();
            var problems = new List<string>();
            if ((averages.Max() - averages.Min()) / Program.Median(averages) > MaxSpread) problems.Add("Average step time differs by over 15% between runs, result void.");
            if (Program.Median(averages) > MaxAverageMs) problems.Add("Average step time is over budget.");
            if (Program.Median(p99s) > MaxP99Ms) problems.Add("p99 step time is over budget.");
            if (runs.Any(run => run.MovingAt3am != 0)) problems.Add("People are still on the move at 03:00.");
            return problems;
        }

        public static bool Run()
        {
            List<WeekdayRun> TimeRuns() => Enumerable.Range(0, Runs).Select(_ => RunWeekday()).ToList();
            var runs = TimeRuns();
            var problems = Problems(runs);
            if (problems.Count > 0)
            {
                runs = TimeRuns();
                problems = Problems(runs);
            }
            string List(IEnumerable<double> values) => string.Join(", ", values.Select(value => value.ToString("F3")));
            var averages = runs.Select(run => run.AverageMs).ToList();
            var p99s = runs.Select(run => run.P99Ms).ToList();
            Console.WriteLine($"Transport weekday: people {runs[0].People}, steps per run {StepsPerDay}");
            Console.WriteLine($"Average step ms per run: {List(averages)} (median {Program.Median(averages):F3}, budget {MaxAverageMs})");
            Console.WriteLine($"p99 step ms per run: {List(p99s)} (median {Program.Median(p99s):F3}, budget {MaxP99Ms})");
            Console.WriteLine("Median average ms per step, by system:");
            for (var index = 0; index < Step.NamedTowerSystems.Count; index++)
            {
                var median = Program.Median(runs.Select(run => run.SystemAverageMs[index]));
                Console.WriteLine($"  {median,8:F3} ms  {Step.NamedTowerSystems[index].Name}");
            }
            Console.WriteLine($"Most people on the move at a 10-minute mark: {runs.Max(run => run.MostMoving)}");
            Console.WriteLine($"People on the move at 03:00: {string.Join(", ", runs.Select(run => run.MovingAt3am))}");
            foreach (var problem in problems) Console.Error.WriteLine(problem);
            Console.WriteLine(problems.Count == 0 ? "PASS" : "FAIL");
            return problems.Count == 0;
        }
    }
}
