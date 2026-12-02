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
/// det-math and js-numbers fixtures, then the ten-floor-office and vertical-slice traces day by day.
/// Entry point: -executeMethod TraceCheck.Run (exit code 0 only when every check passes).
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
            failures += CheckTrace("ten-floor-office");
            failures += CheckTrace("vertical-slice");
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

    // The scenario's bomb roll (same as VerticalSlice.ForcedBombRoll in the test project).
    private static readonly BombRoll ForcedBombRoll = context =>
    {
        var day = Math.Floor(context.State.Step / Clock.StepsPerDay);
        if (day != 13 || !Bomb.CanOpenBombThreat(context.State)) return;
        Bomb.OpenRandomBombThreat(context);
    };

    private static TowerMagnate.Engine.Engine EngineFor(string variant)
    {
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

    private static int CheckTrace(string caseName)
    {
        var root = (JObject)Parse(File.ReadAllText(Path.Combine(FixtureDir, "traces", caseName + ".json")));
        var serializer = JsonSerializer.Create(Serialization.Settings);
        var variant = (string)root["engine"];
        var commands = ((JArray)root["commands"]).Select(e => new Pending { Step = (double)e["step"], Id = (string)e["id"], Command = e["command"].ToObject<Command>(serializer) }).ToList();
        var preActions = ((JArray)root["preActions"]).Select(e => new KeyValuePair<double, double>((double)e["step"], (double)e["action"]["day"])).ToList();
        var engine = EngineFor(variant);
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
                if (want != got) return Fail(caseName, day, "event " + i + ": " + want, "event " + i + ": " + got);
            }
            if (state.Step != (double)dayEntry["step"]) return Fail(caseName, day, "step " + (string)dayEntry["step"], "step " + JsNumber.ToJsString(state.Step));
            var hash = EngineApi.HashState(state);
            if (hash != (string)dayEntry["hash"]) return Fail(caseName, day, "hash " + (string)dayEntry["hash"], "hash " + hash);
            daysChecked++;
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
