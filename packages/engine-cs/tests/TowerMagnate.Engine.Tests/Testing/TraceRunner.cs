using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>A command of a trace, with the step at which it was queued.</summary>
    internal sealed class TraceCommand
    {
        public TraceCommand(double step, string id, Command command)
        {
            Step = step;
            Id = id;
            Command = command;
        }

        public double Step { get; }
        public string Id { get; }
        public Command Command { get; }
    }

    /// <summary>A change made to the state between step calls: only `openVipVisit` exists.</summary>
    internal sealed class TracePreAction
    {
        public TracePreAction(double step, string kind, double day)
        {
            Step = step;
            Kind = kind;
            Day = day;
        }

        public double Step { get; }
        public string Kind { get; }
        public double Day { get; }
    }

    /// <summary>An event the "forced-events" engine starts at a set step: fire, bomb, wedding, infestation or sellCondo.</summary>
    internal sealed class TraceForcedEvent
    {
        public TraceForcedEvent(double step, string kind, string? unitId, double x, double level)
        {
            Step = step;
            Kind = kind;
            UnitId = unitId;
            X = x;
            Level = level;
        }

        public double Step { get; }
        public string Kind { get; }
        public string? UnitId { get; }
        public double X { get; }
        public double Level { get; }
    }

    internal sealed class TraceDay
    {
        public TraceDay(int day, double step, int commandCount, string hash, JArray events)
        {
            Day = day;
            Step = step;
            CommandCount = commandCount;
            Hash = hash;
            Events = events;
        }

        public int Day { get; }
        public double Step { get; }
        public int CommandCount { get; }
        public string Hash { get; }
        public JArray Events { get; }
    }

    /// <summary>
    /// A trace the TypeScript engine wrote. Project 5 removed that engine; a trace whose game rules
    /// changed since is written again from the C# engine (TraceRecorderTests).
    /// </summary>
    internal sealed class TraceFile
    {
        public string Case { get; private set; } = "";
        public string Engine { get; private set; } = "";
        public int DayCount { get; private set; }
        public string InitialStateText { get; private set; } = "";
        public List<TraceCommand> Commands { get; } = new List<TraceCommand>();
        public List<TracePreAction> PreActions { get; } = new List<TracePreAction>();
        public List<TimedEconomyAction> Actions { get; } = new List<TimedEconomyAction>();
        public List<TraceForcedEvent> ForcedEvents { get; } = new List<TraceForcedEvent>();
        public List<TraceDay> Days { get; } = new List<TraceDay>();

        public static string Directory => Path.Combine(AppContext.BaseDirectory, "fixtures", "traces");

        public static TraceFile Load(string caseName) => Parse(File.ReadAllText(Path.Combine(Directory, caseName + ".json")));

        public static TraceFile Parse(string text)
        {
            JObject root;
            using (var reader = new JsonTextReader(new StringReader(text))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
            })
            {
                root = (JObject)JToken.ReadFrom(reader);
            }
            var serializer = JsonSerializer.Create(Serialization.Settings);
            var trace = new TraceFile
            {
                Case = (string)root["case"]!,
                Engine = (string)root["engine"]!,
                DayCount = (int)root["dayCount"]!,
                InitialStateText = root["initialState"]!.ToString(Formatting.None),
            };
            foreach (var entry in (JArray)root["commands"]!)
            {
                trace.Commands.Add(new TraceCommand((double)entry["step"]!, (string)entry["id"]!, entry["command"]!.ToObject<Command>(serializer)!));
            }
            foreach (var entry in (JArray)root["preActions"]!)
            {
                var action = entry["action"]!;
                var kind = (string)action["kind"]!;
                if (kind != "openVipVisit") throw new InvalidOperationException("Unknown pre-action " + kind);
                trace.PreActions.Add(new TracePreAction((double)entry["step"]!, kind, (double)action["day"]!));
            }
            if (root["actions"] is JArray actions)
            {
                foreach (var entry in actions)
                {
                    var action = entry["action"]!;
                    trace.Actions.Add(new TimedEconomyAction(
                        (double)entry["step"]!,
                        new EconomyAction((string)action["kind"]!, (string)action["unitId"]!, (double?)action["count"] ?? 0)));
                }
            }
            if (root["forcedEvents"] is JArray forced)
            {
                foreach (var entry in forced)
                {
                    var forcedEvent = entry["event"]!;
                    trace.ForcedEvents.Add(new TraceForcedEvent(
                        (double)entry["step"]!,
                        (string)forcedEvent["kind"]!,
                        (string?)forcedEvent["unitId"],
                        (double?)forcedEvent["x"] ?? 0,
                        (double?)forcedEvent["level"] ?? 0));
                }
            }
            foreach (var entry in (JArray)root["days"]!)
            {
                trace.Days.Add(new TraceDay(
                    (int)entry["day"]!,
                    (double)entry["step"]!,
                    (int)entry["commandCount"]!,
                    (string)entry["hash"]!,
                    (JArray)entry["events"]!));
            }
            return trace;
        }
    }

    internal sealed class TraceResult
    {
        public int? FirstBadDay { get; set; }
        /// <summary>What the trace has on the first bad day: the hash, or the first event that differs.</summary>
        public string? Expected { get; set; }
        /// <summary>What the C# engine gave instead.</summary>
        public string? Actual { get; set; }
        public int DaysChecked { get; set; }
    }

    /// <summary>Replays a trace on the C# engine, the way the deleted TypeScript trace generator did.</summary>
    internal static class TraceRunner
    {

        /// <summary>Runs one forced event, as the deleted TypeScript trace generator did.</summary>
        private static void RunForcedEvent(StepContext context, TraceForcedEvent forced)
        {
            var state = context.State;
            switch (forced.Kind)
            {
                case "fire":
                    TowerMagnate.Engine.Fire.OpenRandomFire(context);
                    return;
                case "bomb":
                    {
                        if (Decisions.HasActiveDisaster(state)) return;
                        var threat = Decisions.OpenBombThreat(context, Balance.BombRansom(state.Stars), new BombCell { X = forced.X, Level = forced.Level });
                        if (threat != null) context.Events.AddRange(News.EmitNews(state, "news.bombThreat", new NewsTarget { EventId = threat.Id }));
                        return;
                    }
                case "wedding":
                    Wedding.StartWeddingNow(state);
                    return;
                case "infestation":
                    Infestation.InfestDirtyRoomNow(context, state.Units[forced.UnitId!]);
                    return;
                case "sellCondo":
                    Condos.SellCondo(context, forced.UnitId!);
                    return;
                default:
                    throw new InvalidOperationException("Unknown forced event " + forced.Kind);
            }
        }

        /// <summary>The tower engine with a last system that runs the forced events of the step just reached.</summary>
        private static Engine CreateForcedEventsEngine(IReadOnlyList<TraceForcedEvent> forced)
        {
            SimulationSystem forcedSystem = context =>
            {
                foreach (var entry in forced)
                {
                    if (entry.Step == context.State.Step) RunForcedEvent(context, entry);
                }
            };
            var systems = new List<SimulationSystem>(Step.TowerSystems) { forcedSystem };
            return Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, systems));
        }

        public static StepFunction StepFunctionOf(string engine, IReadOnlyList<TimedEconomyAction> actions) =>
            StepFunctionOf(engine, actions, Array.Empty<TraceForcedEvent>());

        public static StepFunction StepFunctionOf(string engine, IReadOnlyList<TimedEconomyAction> actions, IReadOnlyList<TraceForcedEvent> forced)
        {
            switch (engine)
            {
                case "full":
                    return (state, commands, steps) => Step.Run(state, commands, steps);
                case "no-events":
                    {
                        var engineNoEvents = Step.CreateEngine(new EngineRules(
                            Commands.TowerCommandHandlers,
                            Step.TowerSystems.Where(system => !ReferenceEquals(system, TowerMagnate.Engine.Events.EventsPhase)).ToArray()));
                        return (state, commands, steps) => engineNoEvents.Step(state, commands, steps);
                    }
                case "vertical-slice":
                    {
                        var slice = VerticalSlice.CreateVerticalSliceEngine();
                        return (state, commands, steps) => slice.Step(state, commands, steps);
                    }
                case "economy":
                    {
                        var economy = EconomyScenario.CreateEconomyEngine(actions);
                        return (state, commands, steps) => economy.Step(state, commands, steps);
                    }
                case "forced-events":
                    {
                        var forcedEngine = CreateForcedEventsEngine(forced);
                        return (state, commands, steps) => forcedEngine.Step(state, commands, steps);
                    }
                default:
                    throw new InvalidOperationException("Unknown engine variant " + engine);
            }
        }

        /// <summary>Plays the trace and returns the first day whose hash or events differ.</summary>
        public static TraceResult Run(TraceFile trace) => Run(trace, null);

        /// <summary>As Run; `onDay` sees the state at the end of every day, for dumps.</summary>
        public static TraceResult Run(TraceFile trace, Action<int, TowerState>? onDay)
        {
            var engineStep = StepFunctionOf(trace.Engine, trace.Actions, trace.ForcedEvents);
            var state = Serialization.DeserializeState(trace.InitialStateText);
            var preIndex = 0;
            var consumed = 0;
            var result = new TraceResult();
            foreach (var day in trace.Days)
            {
                var pending = new Queue<TraceCommand>(trace.Commands.Skip(consumed).Take(day.CommandCount - consumed));
                consumed = day.CommandCount;
                var target = (day.Day + 1) * Clock.StepsPerDay;
                var events = new List<EngineEvent>();
                var guard = 0;
                while (pending.Count > 0 || state.Step < target)
                {
                    while (preIndex < trace.PreActions.Count && trace.PreActions[preIndex].Step == state.Step)
                    {
                        Vip.OpenVipVisit(state, trace.PreActions[preIndex].Day);
                        preIndex++;
                    }
                    var due = new List<QueuedCommand>();
                    while (pending.Count > 0 && pending.Peek().Step == state.Step)
                    {
                        var entry = pending.Dequeue();
                        due.Add(new QueuedCommand { Id = entry.Id, Command = entry.Command });
                    }
                    var next = pending.Count > 0 ? Math.Min(pending.Peek().Step, target) : target;
                    var before = state.Step;
                    var outcome = engineStep(state, due, (int)(next - state.Step));
                    state = outcome.State;
                    events.AddRange(outcome.Events);
                    if (state.Step == before && due.Count == 0 && ++guard > 3)
                    {
                        result.FirstBadDay = day.Day;
                        result.Expected = "step " + JsNumber.ToJsString(target);
                        result.Actual = "replay stalled at step " + JsNumber.ToJsString(state.Step);
                        return result;
                    }
                }
                onDay?.Invoke(day.Day, state);
                var mismatch = CompareDay(day, state, events);
                if (mismatch != null)
                {
                    result.FirstBadDay = day.Day;
                    result.Expected = mismatch.Value.Expected;
                    result.Actual = mismatch.Value.Actual;
                    return result;
                }
                result.DaysChecked += 1;
            }
            return result;
        }

        internal static (string Expected, string Actual)? CompareDay(TraceDay day, TowerState state, List<EngineEvent> events)
        {
            var actualEvents = EventsAsJson(events);
            var count = Math.Max(actualEvents.Count, day.Events.Count);
            for (var index = 0; index < count; index++)
            {
                var want = index < day.Events.Count ? CanonicalJson.Write(day.Events[index]) : "(no event)";
                var got = index < actualEvents.Count ? CanonicalJson.Write(actualEvents[index]) : "(no event)";
                if (want != got)
                {
                    return ("event " + index + " of " + day.Events.Count + ": " + want, "event " + index + " of " + actualEvents.Count + ": " + got);
                }
            }
            if (state.Step != day.Step) return ("step " + JsNumber.ToJsString(day.Step), "step " + JsNumber.ToJsString(state.Step));
            var hash = Hash.HashState(state);
            if (hash != day.Hash) return ("hash " + day.Hash, "hash " + hash);
            return null;
        }

        /// <summary>The events as JSON.stringify would write them, read back as a tree.</summary>
        public static JArray EventsAsJson(List<EngineEvent> events)
        {
            var text = JsonConvert.SerializeObject(events, Serialization.Settings);
            using var reader = new JsonTextReader(new StringReader(text))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
            };
            return (JArray)JToken.ReadFrom(reader);
        }

        /// <summary>The state as canonical JSON, as `--dump` writes it from TS.</summary>
        public static string CanonicalStateJson(TowerState state)
        {
            var text = Serialization.SerializeState(state);
            using var reader = new JsonTextReader(new StringReader(text))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
            };
            return CanonicalJson.Write(JToken.ReadFrom(reader));
        }

        public static string DescribeMismatch(string caseName, TraceResult result) =>
            string.Format(
                CultureInfo.InvariantCulture,
                "{0}: day {1} differs from the trace.\n  expected {2}\n  actual   {3}\nSet TRACE_DUMP to \"{0}:{1}\" to dump the C# state of that day, or TRACE_RECORD to \"{0}\" to write the trace again after a rule change.",
                caseName,
                result.FirstBadDay,
                result.Expected,
                result.Actual);
    }
}
