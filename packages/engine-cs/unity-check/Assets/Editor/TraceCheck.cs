using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Runs the C# engine on Unity's Mono runtime and compares it with the TypeScript reference:
/// det-math and js-numbers fixtures (number text both ways), then the ten-floor-office,
/// vertical-slice and command-tour traces day by day, with a gzip save and load in the middle of
/// the first two. Entry point: -executeMethod TraceCheck.Run (exit code 0 only when every check
/// passes).
/// </summary>
public static class TraceCheck
{
    private static string FixtureDir => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Fixtures");

    public static void Run()
    {
        var failures = 0;
        try
        {
            Debug.Log("runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + " / Unity " + Application.unityVersion);
            failures += CheckDetMath();
            failures += CheckJsNumbers();
            failures += CheckNumberParsing();
            failures += CheckTrace("ten-floor-office", 3);
            failures += CheckTrace("vertical-slice", 7);
            failures += CheckTrace("command-tour", null);
        }
        catch (Exception error)
        {
            Debug.LogError("TraceCheck crashed: " + error);
            failures++;
        }
        Debug.Log(failures == 0 ? "TraceCheck: all checks passed" : "TraceCheck: " + failures + " check(s) failed");
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private static double Bits(string hex) =>
        BitConverter.Int64BitsToDouble(unchecked((long)ulong.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)));

    private static int CheckDetMath()
    {
        var root = JObject.Parse(File.ReadAllText(Path.Combine(FixtureDir, "det-math.json")));
        var bad = 0;
        var total = 0;
        var functions = new Dictionary<string, Func<double, double>>
        {
            { "cos", DetMath.Cos }, { "log", DetMath.Log }, { "exp", DetMath.Exp },
        };
        foreach (var pair in functions)
        {
            foreach (var entry in (JArray)root[pair.Key])
            {
                total++;
                var x = Bits((string)entry["x"]);
                var expected = (string)entry["y"];
                var got = pair.Value(x);
                var actual = BitConverter.DoubleToInt64Bits(got).ToString("x16");
                var same = double.IsNaN(Bits(expected)) ? double.IsNaN(got) : actual == expected;
                if (!same && bad++ < 10) Debug.LogError("detmath mismatch " + pair.Key + " x=" + (string)entry["x"] + " expected " + expected + " actual " + actual);
            }
        }
        if (bad == 0) Debug.Log("detmath ok (" + total + " values)");
        return bad == 0 ? 0 : 1;
    }

    private static int CheckJsNumbers()
    {
        var entries = JArray.Parse(File.ReadAllText(Path.Combine(FixtureDir, "js-numbers.json")));
        var bad = 0;
        foreach (var entry in entries)
        {
            var x = Bits((string)entry["bits"]);
            var actual = JsNumber.ToJsString(x);
            var expected = (string)entry["text"];
            if (actual != expected && bad++ < 10) Debug.LogError("jsnumbers mismatch bits=" + (string)entry["bits"] + " expected " + expected + " actual " + actual);
            var rounded = JsMath.Round(x);
            var want = Bits((string)entry["round"]);
            var same = double.IsNaN(want) ? double.IsNaN(rounded) : BitConverter.DoubleToInt64Bits(rounded) == BitConverter.DoubleToInt64Bits(want);
            if (!same && bad++ < 10) Debug.LogError("jsnumbers round mismatch bits=" + (string)entry["bits"]);
        }
        if (bad == 0) Debug.Log("jsnumbers ok (" + entries.Count + " values)");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>
    /// Reads every js-numbers text the way a save is loaded (ExactJson, then the engine's serializer)
    /// and checks it gives the bits it was written from. JSON has no NaN or infinity, and
    /// JSON.stringify writes -0 as 0, so those are skipped or come back as +0. Then writes and reads
    /// back 20,000 random doubles.
    /// </summary>
    private static int CheckNumberParsing()
    {
        var entries = JArray.Parse(File.ReadAllText(Path.Combine(FixtureDir, "js-numbers.json")));
        var serializer = JsonSerializer.Create(Serialization.Settings);
        var bad = 0;
        var total = 0;
        foreach (var entry in entries)
        {
            var x = Bits((string)entry["bits"]);
            if (double.IsNaN(x) || double.IsInfinity(x)) continue;
            total++;
            var text = (string)entry["text"];
            var expected = x == 0 ? 0.0 : x;
            double parsed;
            try
            {
                parsed = ExactJson.Parse("[" + text + "]").ToObject<double[]>(serializer)[0];
            }
            catch (Exception error)
            {
                if (bad++ < 10) Debug.LogError("parse mismatch text=" + text + " threw " + error.GetType().Name + ": " + error.Message);
                continue;
            }
            if (BitConverter.DoubleToInt64Bits(parsed) != BitConverter.DoubleToInt64Bits(expected) && bad++ < 10)
            {
                Debug.LogError("parse mismatch text=" + text + " expected bits " + (string)entry["bits"] + " actual " + BitConverter.DoubleToInt64Bits(parsed).ToString("x16"));
            }
        }
        var random = new System.Random(7);
        var bytes = new byte[8];
        for (var index = 0; index < 20000; index++)
        {
            random.NextBytes(bytes);
            var x = BitConverter.ToDouble(bytes, 0);
            if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) continue;
            total++;
            var text = JsNumber.ToJsString(x);
            var parsed = ExactJson.ParseDouble(text);
            if (BitConverter.DoubleToInt64Bits(parsed) != BitConverter.DoubleToInt64Bits(x) && bad++ < 10)
            {
                Debug.LogError("parse mismatch text=" + text + " expected bits " + BitConverter.DoubleToInt64Bits(x).ToString("x16") + " actual " + BitConverter.DoubleToInt64Bits(parsed).ToString("x16"));
            }
        }
        if (bad == 0) Debug.Log("parsing ok (" + total + " values)");
        return bad == 0 ? 0 : 1;
    }

    // The scenario's bomb roll (same as VerticalSlice.ForcedBombRoll in the test project).
    private static readonly BombRoll ForcedBombRoll = context =>
    {
        var day = Math.Floor(context.State.Step / Clock.StepsPerDay);
        if (day != 13 || !Bomb.CanOpenBombThreat(context.State)) return;
        Bomb.OpenRandomBombThreat(context);
    };

    private struct ForcedEvent
    {
        public double Step;
        public string Kind;
        public string UnitId;
        public double X;
        public double Level;
    }

    /// <summary>Runs one forced event, as `runForcedEvent` in scripts/engine-cs/traces.ts.</summary>
    private static void RunForcedEvent(StepContext context, ForcedEvent forced)
    {
        var state = context.State;
        switch (forced.Kind)
        {
            case "fire":
                TowerMagnate.Engine.Fire.OpenRandomFire(context);
                return;
            case "bomb":
                if (Decisions.HasActiveDisaster(state)) return;
                var threat = Decisions.OpenBombThreat(context, Balance.BombRansom(state.Stars), new BombCell { X = forced.X, Level = forced.Level });
                if (threat != null) context.Events.AddRange(News.EmitNews(state, "news.bombThreat", new NewsTarget { EventId = threat.Id }));
                return;
            case "wedding":
                Wedding.StartWeddingNow(state);
                return;
            case "infestation":
                Infestation.InfestDirtyRoomNow(context, state.Units[forced.UnitId]);
                return;
            case "sellCondo":
                Condos.SellCondo(context, forced.UnitId);
                return;
            default:
                throw new InvalidOperationException("Unknown forced event " + forced.Kind);
        }
    }

    private static List<ForcedEvent> ForcedEventsOf(JObject root)
    {
        var forced = new List<ForcedEvent>();
        if (!(root["forcedEvents"] is JArray entries)) return forced;
        foreach (var entry in entries)
        {
            var forcedEvent = entry["event"];
            forced.Add(new ForcedEvent
            {
                Step = (double)entry["step"],
                Kind = (string)forcedEvent["kind"],
                UnitId = (string)forcedEvent["unitId"],
                X = (double?)forcedEvent["x"] ?? 0,
                Level = (double?)forcedEvent["level"] ?? 0,
            });
        }
        return forced;
    }

    private static TowerMagnate.Engine.Engine EngineFor(string variant, List<ForcedEvent> forced)
    {
        if (variant == "forced-events")
        {
            SimulationSystem forcedSystem = context =>
            {
                foreach (var entry in forced)
                {
                    if (entry.Step == context.State.Step) RunForcedEvent(context, entry);
                }
            };
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Concat(new[] { forcedSystem }).ToList()));
        }
        if (variant == "no-events")
        {
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Where(system => !ReferenceEquals(system, Events.EventsPhase)).ToArray()));
        }
        if (variant == "vertical-slice")
        {
            var sliceEvents = Events.CreateEventsPhase(ForcedBombRoll);
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Select(system => ReferenceEquals(system, Events.EventsPhase) ? sliceEvents : system).ToList()));
        }
        throw new InvalidOperationException("Unsupported engine variant " + variant);
    }

    private static JToken Parse(string text)
    {
        using (var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Double })
        {
            return JToken.ReadFrom(reader);
        }
    }

    private struct Pending
    {
        public double Step;
        public string Id;
        public Command Command;
    }

    /// <summary>
    /// Replays the trace and compares every day. With `saveAfterDay`, the state goes through a gzip
    /// save and load at the end of that day, must keep its hash, and the replay goes on from the
    /// loaded state.
    /// </summary>
    private static int CheckTrace(string caseName, int? saveAfterDay)
    {
        var root = (JObject)Parse(File.ReadAllText(Path.Combine(FixtureDir, "traces", caseName + ".json")));
        var serializer = JsonSerializer.Create(Serialization.Settings);
        var variant = (string)root["engine"];
        var commands = ((JArray)root["commands"]).Select(e => new Pending { Step = (double)e["step"], Id = (string)e["id"], Command = e["command"].ToObject<Command>(serializer) }).ToList();
        var preActions = ((JArray)root["preActions"]).Select(e => new KeyValuePair<double, double>((double)e["step"], (double)e["action"]["day"])).ToList();
        var engine = EngineFor(variant, ForcedEventsOf(root));
        var state = Serialization.DeserializeState(root["initialState"].ToString(Formatting.None));
        var preIndex = 0;
        var consumed = 0;
        var daysChecked = 0;
        foreach (var dayEntry in (JArray)root["days"])
        {
            var day = (int)dayEntry["day"];
            var commandCount = (int)dayEntry["commandCount"];
            var pending = new Queue<Pending>(commands.Skip(consumed).Take(commandCount - consumed));
            consumed = commandCount;
            var target = (day + 1) * Clock.StepsPerDay;
            var events = new List<EngineEvent>();
            var guard = 0;
            while (pending.Count > 0 || state.Step < target)
            {
                while (preIndex < preActions.Count && preActions[preIndex].Key == state.Step)
                {
                    Vip.OpenVipVisit(state, preActions[preIndex].Value);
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
                var outcome = engine.Step(state, due, (int)(next - state.Step));
                state = outcome.State;
                events.AddRange(outcome.Events);
                if (state.Step == before && due.Count == 0 && ++guard > 3)
                {
                    return Fail(caseName, day, "step " + JsNumber.ToJsString(target), "replay stalled at step " + JsNumber.ToJsString(state.Step));
                }
            }
            var expectedEvents = ((JArray)dayEntry["events"]).Select(e => CanonicalJson.Write(e)).ToList();
            var actualEvents = ((JArray)Parse(JsonConvert.SerializeObject(events, Serialization.Settings))).Select(e => CanonicalJson.Write(e)).ToList();
            var count = Math.Max(expectedEvents.Count, actualEvents.Count);
            for (var i = 0; i < count; i++)
            {
                var want = i < expectedEvents.Count ? expectedEvents[i] : "(no event)";
                var got = i < actualEvents.Count ? actualEvents[i] : "(no event)";
                if (want != got)
                {
                    return Fail(caseName, day, "event " + i + " of " + expectedEvents.Count + ": " + want, "event " + i + " of " + actualEvents.Count + ": " + got);
                }
            }
            if (state.Step != (double)dayEntry["step"]) return Fail(caseName, day, "step " + (string)dayEntry["step"], "step " + JsNumber.ToJsString(state.Step));
            var hash = EngineApi.HashState(state);
            if (hash != (string)dayEntry["hash"]) return Fail(caseName, day, "hash " + (string)dayEntry["hash"], "hash " + hash);
            daysChecked++;
            if (day == saveAfterDay)
            {
                state = EngineApi.FromGzip(EngineApi.ToGzip(state));
                var loaded = EngineApi.HashState(state);
                if (loaded != hash) return Fail(caseName, day, "hash " + hash + " after a save and load", "hash " + loaded);
                Debug.Log("save and load ok: " + caseName + " after day " + day);
            }
        }
        Debug.Log("trace ok: " + caseName + " (" + daysChecked + " days, engine " + variant + ")");
        return 0;
    }

    private static int Fail(string caseName, int day, string expected, string actual)
    {
        Debug.LogError("trace MISMATCH case=" + caseName + " day=" + day + "\n  expected " + expected + "\n  actual   " + actual);
        return 1;
    }
}
