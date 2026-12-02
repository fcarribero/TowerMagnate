using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of testing/progression-bot.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class ProgressionBotTests
    {
        [Fact(DisplayName = "plays the same seed to the same tower and report")]
        public void SameSeedSameTowerAndReport()
        {
            var first = ProgressionBot.RunProgression(new ProgressionOptions(3, 3));
            var second = ProgressionBot.RunProgression(new ProgressionOptions(3, 3));
            Assert.Equal(Hash.HashState(first.State), Hash.HashState(second.State));
            Assert.Equal(
                ProgressionReport.FormatProgressionReport(new[] { first }, 3),
                ProgressionReport.FormatProgressionReport(new[] { second }, 3));
        }

        [Fact(DisplayName = "starts the tower with a lobby, a shaft and leased offices")]
        public void StartsWithLobbyShaftAndLeasedOffices()
        {
            var run = ProgressionBot.RunProgression(new ProgressionOptions(1, 2));
            var offices = run.State.Units.Values.Where(unit => unit.Type == "office").ToList();
            Assert.Single(run.State.Shafts.Keys);
            // The crew takes time, so some of the offices are still sites after two days.
            var sites = run.State.Sites.Values.Where(site => site.Type == "office").ToList();
            Assert.True(offices.Count + sites.Count > 5);
            Assert.Contains(offices, unit => unit.Lease != null);
            Assert.Empty(run.FailedCommands.Keys);
        }

        [Fact(DisplayName = "queues the commands and reaches the day hashes of the TypeScript progression-bot trace")]
        public void MatchesProgressionBotTrace()
        {
            var trace = TraceFile.Load("progression-bot");
            Assert.True(trace.Commands.Count > 100);
            var bot = new ProgressionBot(1);
            Assert.Equal(Hash.HashState(Serialization.DeserializeState(trace.InitialStateText)), Hash.HashState(bot.Tower));
            var queuedLog = new List<TraceCommand>();
            var ticksPerDay = (int)(Clock.StepsPerDay / ProgressionBot.TickSteps);
            foreach (var day in trace.Days)
            {
                var events = new List<EngineEvent>();
                for (var tick = 0; tick < ticksPerDay; tick++)
                {
                    var commands = bot.Decide();
                    var queued = commands.Select(command => new QueuedCommand { Id = "b" + (++bot.CommandCount), Command = command }).ToList();
                    foreach (var entry in queued)
                    {
                        var index = queuedLog.Count;
                        queuedLog.Add(new TraceCommand(bot.State.Step, entry.Id, entry.Command));
                        Assert.True(index < trace.Commands.Count, "day " + day.Day + ": the bot queued command " + index + " (" + entry.Id + ") but the trace has only " + trace.Commands.Count);
                        var want = trace.Commands[index];
                        Assert.True(
                            want.Step == bot.State.Step && want.Id == entry.Id && CommandJson(want.Command) == CommandJson(entry.Command),
                            "day " + day.Day + ": command " + index + " differs. trace: step " + want.Step + " " + want.Id + " " + CommandJson(want.Command) +
                            " / bot: step " + bot.State.Step + " " + entry.Id + " " + CommandJson(entry.Command));
                    }
                    var outcome = Step.Run(bot.State, queued, (int)ProgressionBot.TickSteps);
                    bot.State = outcome.State;
                    events.AddRange(outcome.Events);
                    bot.CountFailures(outcome.Results, queued);
                }
                Assert.Equal(day.CommandCount, queuedLog.Count);
                var mismatch = TraceRunner.CompareDay(day, bot.State, events);
                Assert.True(mismatch == null, TraceRunner.DescribeMismatch("progression-bot", new TraceResult { FirstBadDay = day.Day, Expected = mismatch?.Expected, Actual = mismatch?.Actual }));
            }
            Assert.Equal(trace.Commands.Count, queuedLog.Count);
        }

        private static string CommandJson(Command command) =>
            CanonicalJson.Write(Newtonsoft.Json.Linq.JToken.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(command, Serialization.Settings)));
    }

    public class ProgressionLayoutTests
    {
        [Fact(DisplayName = "never plans two units on the same cells")]
        public void NeverPlansTwoUnitsOnTheSameCells()
        {
            for (var level = 2; level <= 100; level++)
            {
                var taken = new HashSet<double>();
                foreach (var slot in ProgressionLayout.LevelSlots(level))
                {
                    var width = Balance.UnitCatalog[slot.Type].Width;
                    for (var x = slot.X; x < slot.X + width; x++)
                    {
                        Assert.False(taken.Contains(x));
                        taken.Add(x);
                    }
                }
            }
        }

        [Fact(DisplayName = "grows each zone next to the core first")]
        public void GrowsEachZoneNextToTheCoreFirst()
        {
            var first = ProgressionLayout.GrowthSlots(0)[0];
            Assert.Equal(214, first.X);
            Assert.Equal(2, first.Level);
        }
    }
}
