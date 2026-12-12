using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// Replays engine traces through the threaded host, one step per engine call, and compares the
    /// daily hashes with the TypeScript reference. Uses the trace engine variants that sync.ps1
    /// copies from unity-check into Generated/.
    /// </summary>
    public sealed class HostDeterminismTests
    {
        const double StepsPerDay = 8640;

        [Test]
        [Category("Slow")]
        [Timeout(1200000)]
        public void TenFloorOfficeTraceMatchesThroughTheThreadedHost() => Replay("ten-floor-office");

        [Test]
        [Category("Slow")]
        [Timeout(1200000)]
        public void VerticalSliceTraceMatchesThroughTheThreadedHost() => Replay("vertical-slice");

        /// <summary>Reads JSON as TraceChecks does, so numbers keep their bits.</summary>
        static JToken Parse(string text)
        {
            using var reader = new JsonTextReader(new StringReader(text))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
            };
            return JToken.ReadFrom(reader);
        }

        static void Replay(string caseName)
        {
            var root = (JObject)Parse(File.ReadAllText(Path.Combine(FixturePaths.Root, "traces", caseName + ".json")));
            var serializer = JsonSerializer.Create(Serialization.Settings);
            var days = (JArray)root["days"]!;
            var expected = days.Select(day => (string)day["hash"]!).ToList();
            var lastStep = (double)days.Last!["step"]!;
            Assert.AreEqual(days.Count * StepsPerDay, lastStep);

            var engine = TraceEngines.For((string)root["engine"]!, TraceEngines.ForcedEventsOf(root));
            var hashes = new List<string>();
            var done = new ManualResetEventSlim(false);
            var log = new TestLog();
            var ticks = new FakeTicks { SecondsPerRead = 100 };
            using var host = new SimHost(new SimHostOptions { Engine = engine, Ticks = ticks, Log = log, InitialSpeed = 3 });
            host.AfterStep = state =>
            {
                if (state.Step % StepsPerDay != 0) return;
                lock (hashes) hashes.Add(EngineApi.HashState(state));
                if (state.Step >= lastStep) done.Set();
            };
            foreach (var entry in (JArray)root["commands"]!)
            {
                var queued = new QueuedCommand { Id = (string)entry["id"]!, Command = entry["command"]!.ToObject<Command>(serializer)! };
                host.SubmitAt((double)entry["step"]!, queued);
            }
            host.Start(TowerSource.FromJson(root["initialState"]!.ToString(Formatting.None)));

            var clock = Stopwatch.StartNew();
            // A host that stops stepping (its clock held on pending stars, say) fails at once with where it stood.
            double lastSeen = -1;
            var starsPending = false;
            var nextProgress = TimeSpan.FromMinutes(1);
            var lastMove = Stopwatch.StartNew();
            while (!done.Wait(10))
            {
                if (host.TryTakeFrame(out var frame))
                {
                    starsPending = frame.StarsPending;
                    if (frame.Step != lastSeen)
                    {
                        lastSeen = frame.Step;
                        lastMove.Restart();
                    }
                }
                if (clock.Elapsed > nextProgress)
                {
                    nextProgress += TimeSpan.FromMinutes(1);
                    UnityEngine.Debug.Log("HostDeterminismTests " + caseName + ": step " + lastSeen + " of " + lastStep + " after " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
                }
                if (lastMove.Elapsed > TimeSpan.FromSeconds(60))
                    Assert.Fail(caseName + ": the host stopped at step " + lastSeen + " (stars pending " + starsPending + ") for 60 s");
                host.DrainResults();
                if (clock.Elapsed > TimeSpan.FromMinutes(19)) Assert.Fail("the host did not reach step " + lastStep + " in 19 minutes; last step " + lastSeen);
                if (log.Errors.Length > 0) Assert.Fail(string.Join("\n", log.Errors));
            }
            host.Shutdown(TimeSpan.FromSeconds(5));

            string[] got;
            lock (hashes) got = hashes.Take(expected.Count).ToArray();
            Assert.AreEqual(expected.Count, got.Length, caseName + ": daily hashes recorded");
            for (var day = 0; day < expected.Count; day++)
            {
                Assert.AreEqual(expected[day], got[day], caseName + " day " + day);
            }
            CollectionAssert.IsEmpty(log.Errors);
        }
    }
}
