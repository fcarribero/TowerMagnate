using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Writes traces again from the C# engine after a game rule changed on purpose. Set TRACE_RECORD
    /// to a comma-separated list of cases (for example "long-run,command-tour") and run this test: it
    /// replays each case's commands and writes its commands and days (step, command count, hash,
    /// events) back into packages/engine-cs/fixtures/traces. As the deleted TypeScript generator did,
    /// the replay accepts every new rating at once (AcceptStars), so the recorded acceptStars commands
    /// are dropped and written again at the steps the ratings now come. progression-bot is played by
    /// the bot itself. Everything else in the file stays as it is. Without TRACE_RECORD the test does
    /// nothing.
    /// </summary>
    [Trait("Category", "Slow")]
    public class TraceRecorderTests
    {
        private const string BotCase = "progression-bot";

        private static string SourceDirectory =>
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures", "traces"));

        [Fact(DisplayName = "writes the traces named in TRACE_RECORD again from the C# engine")]
        public void RecordRequestedTraces()
        {
            var request = Environment.GetEnvironmentVariable("TRACE_RECORD");
            if (string.IsNullOrEmpty(request)) return;
            foreach (var name in request.Split(',').Select(part => part.Trim()).Where(part => part.Length > 0))
            {
                var path = Path.Combine(SourceDirectory, name + ".json");
                var text = File.ReadAllText(path);
                var trace = TraceFile.Parse(text);
                var (commands, days) = name == BotCase ? RecordBot(trace) : RecordReplay(trace);
                text = ReplaceTopLevel(text, "commands", commands);
                text = ReplaceTopLevel(text, "days", days);
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
        }

        /// <summary>The JSON text with the value of one of its top-level keys replaced by `value`.</summary>
        private static string ReplaceTopLevel(string text, string key, string value)
        {
            var (start, end) = TopLevelValue(text, key);
            return text.Substring(0, start) + value + text.Substring(end);
        }

        /// <summary>Where the value of a top-level key starts and ends (exclusive) in a JSON object's text.</summary>
        private static (int Start, int End) TopLevelValue(string text, string key)
        {
            var depth = 0;
            var valueStart = -1;
            for (var index = 0; index < text.Length; index++)
            {
                var c = text[index];
                if (c == '"')
                {
                    var close = index + 1;
                    while (text[close] != '"') close += text[close] == '\\' ? 2 : 1;
                    if (depth == 1 && valueStart < 0 && close + 1 < text.Length && text[close + 1] == ':'
                        && string.CompareOrdinal(text, index + 1, key, 0, Math.Max(key.Length, close - index - 1)) == 0)
                    {
                        valueStart = close + 2;
                    }
                    index = close;
                    continue;
                }
                if (c == '{' || c == '[') depth++;
                else if (c == '}' || c == ']') depth--;
                if (valueStart >= 0 && index >= valueStart && ((depth == 1 && c == ',') || depth == 0)) return (valueStart, index);
            }
            throw new InvalidOperationException("no top-level key " + key);
        }

        /// <summary>Plays the trace's commands as TraceRunner.Run does, accepting every new rating at once, and writes its commands and days.</summary>
        private static (string Commands, string Days) RecordReplay(TraceFile trace)
        {
            var engineStep = TraceRunner.StepFunctionOf(trace.Engine, trace.Actions, trace.ForcedEvents);
            var state = Serialization.DeserializeState(trace.InitialStateText);
            var commands = new List<string>();
            var days = new List<string>();
            var preIndex = 0;
            var consumed = 0;
            StepFunction recording = (current, queued, steps) =>
            {
                foreach (var entry in queued) commands.Add(CommandEntry(current.Step, entry));
                return engineStep(current, queued, steps);
            };
            foreach (var day in trace.Days)
            {
                var pending = new Queue<TraceCommand>(trace.Commands.Skip(consumed).Take(day.CommandCount - consumed).Where(entry => !(entry.Command is AcceptStarsCommand)));
                consumed = day.CommandCount;
                var target = (day.Day + 1) * Clock.StepsPerDay;
                var events = new List<EngineEvent>();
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
                    var outcome = AcceptStars.StepAcceptingStars(recording, state, due, (int)(next - state.Step));
                    state = outcome.State;
                    events.AddRange(outcome.Events);
                    Assert.False(state.Step == before && due.Count == 0 && next > state.Step, trace.Case + ": the replay stalled at step " + state.Step);
                }
                days.Add(Day(day.Day, state, commands.Count, events));
            }
            return ("[" + string.Join(",", commands) + "]", "[" + string.Join(",", days) + "]");
        }

        private static string CommandEntry(double step, QueuedCommand entry) =>
            "{\"step\":" + JsNumber.ToJsString(step) + ",\"id\":" + JsonConvert.ToString(entry.Id)
            + ",\"command\":" + JsonConvert.SerializeObject(entry.Command, Serialization.Settings) + "}";

        /// <summary>Plays the bot as ProgressionBotTests does and writes its commands and days.</summary>
        private static (string Commands, string Days) RecordBot(TraceFile trace)
        {
            var bot = new ProgressionBot(1);
            Assert.Equal(Hash.HashState(Serialization.DeserializeState(trace.InitialStateText)), Hash.HashState(bot.Tower));
            var commands = new List<string>();
            var days = new List<string>();
            var ticksPerDay = (int)(Clock.StepsPerDay / ProgressionBot.TickSteps);
            foreach (var day in trace.Days)
            {
                var events = new List<EngineEvent>();
                for (var tick = 0; tick < ticksPerDay; tick++)
                {
                    var queued = bot.Decide().Select(command => new QueuedCommand { Id = "b" + (++bot.CommandCount), Command = command }).ToList();
                    foreach (var entry in queued) commands.Add(CommandEntry(bot.State.Step, entry));
                    var outcome = Step.Run(bot.State, queued, (int)ProgressionBot.TickSteps);
                    bot.State = outcome.State;
                    events.AddRange(outcome.Events);
                    bot.CountFailures(outcome.Results, queued);
                }
                days.Add(Day(day.Day, bot.State, commands.Count, events));
            }
            return ("[" + string.Join(",", commands) + "]", "[" + string.Join(",", days) + "]");
        }

        private static string Day(int day, TowerState state, int commandCount, List<EngineEvent> events) =>
            "{\"day\":" + day + ",\"step\":" + JsNumber.ToJsString(state.Step) + ",\"commandCount\":" + commandCount
            + ",\"hash\":" + JsonConvert.ToString(Hash.HashState(state)) + ",\"events\":" + TraceRunner.EventsAsJson(events).ToString(Formatting.None) + "}";
    }
}
