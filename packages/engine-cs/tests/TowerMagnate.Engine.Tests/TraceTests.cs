using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Replays every reference trace of the TypeScript engine (packages/engine-cs/fixtures/traces) and
    /// checks each day's state hash and events.  `progression-bot` is replayed from its recorded commands here; ProgressionBotTests runs the bot itself.
    /// </summary>
    /// <remarks>
    /// To find the field that differs, set TRACE_DUMP to "case:day" and run this test: it writes the C#
    /// state at the end of that day, as canonical JSON, in fixtures/traces/dumps/ (as case-dayN.cs.json).
    /// The TypeScript engine that wrote the traces is removed, so there is no TS dump to compare with.
    /// </remarks>
    [Trait("Category", "Slow")]
    public class TraceTests
    {
        public static IEnumerable<object[]> Cases()
        {
            foreach (var path in Directory.GetFiles(TraceFile.Directory, "*.json").OrderBy(path => path, StringComparer.Ordinal))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                yield return new object[] { name };
            }
        }

        [Fact(DisplayName = "has the ten trace cases")]
        public void HasEveryCase()
        {
            Assert.Equal(
                new[]
                {
                    "command-tour", "economy-two-weeks", "event-showcase", "hotel-housekeeping-two-weeks", "hundred-floor",
                    "long-run", "progression-bot", "ten-floor-office", "trip-replan", "vertical-slice",
                },
                Cases().Select(row => (string)row[0]));
        }

        [Theory(DisplayName = "matches the TypeScript trace day by day")]
        [MemberData(nameof(Cases))]
        public void MatchesTrace(string caseName)
        {
            var trace = TraceFile.Load(caseName);
            Assert.Equal(caseName, trace.Case);
            Assert.Equal(trace.DayCount, trace.Days.Count);
            var result = TraceRunner.Run(trace, DumpFor(caseName));
            Assert.True(result.FirstBadDay == null, TraceRunner.DescribeMismatch(caseName, result));
            Assert.Equal(trace.DayCount, result.DaysChecked);
        }

        [Fact(DisplayName = "names the first day whose hash or events differ from the trace")]
        public void ReportsFirstBadDay()
        {
            var trace = TraceFile.Load("event-showcase");
            var day = trace.Days[2];
            trace.Days[2] = new TraceDay(day.Day, day.Step, day.CommandCount, "00000000", day.Events);
            var result = TraceRunner.Run(trace);
            Assert.Equal(2, result.FirstBadDay);
            Assert.Equal("hash 00000000", result.Expected);

            trace = TraceFile.Load("event-showcase");
            day = trace.Days[1];
            var events = (Newtonsoft.Json.Linq.JArray)day.Events.DeepClone();
            events[0]!["step"] = 1;
            trace.Days[1] = new TraceDay(day.Day, day.Step, day.CommandCount, day.Hash, events);
            result = TraceRunner.Run(trace);
            Assert.Equal(1, result.FirstBadDay);
            Assert.StartsWith("event 0 of ", result.Expected);
            Assert.Contains("TRACE_DUMP to \"event-showcase:1\"", TraceRunner.DescribeMismatch("event-showcase", result));
        }

        private static Action<int, TowerMagnate.Engine.Shared.TowerState>? DumpFor(string caseName)
        {
            var request = Environment.GetEnvironmentVariable("TRACE_DUMP");
            if (string.IsNullOrEmpty(request)) return null;
            var parts = request.Split(':');
            if (parts.Length != 2 || parts[0] != caseName) return null;
            var day = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            return (current, state) =>
            {
                if (current != day) return;
                var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures", "traces", "dumps"));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, caseName + "-day" + day + ".cs.json"), TraceRunner.CanonicalStateJson(state));
            };
        }
    }
}
