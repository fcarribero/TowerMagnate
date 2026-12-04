using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The time of the UI state refresh on the 15k-unit save, the work SimHost.Publish does for the UI
    /// blocks: a refresh of every minute block and a publish inside the same minute, with two engine
    /// reads the minute refresh makes. Medians of five rounds of 50 go to the test output. The bound is loose.
    /// </summary>
    public sealed class UiRefreshTimingTests
    {
        const int Rounds = 5;
        const int PerRound = 50;
        const double CeilingMs = 20;

        [Test]
        public void RefreshOfTheFifteenThousandUnitSave()
        {
            var state = EngineApi.FromGzip(File.ReadAllBytes(Path.GetFullPath("Assets/StreamingAssets/DevTowers/full-15k.tmsave")));
            var refresher = new UiStateRefresher();
            var back = new UiState();
            refresher.Refresh(state, 0, true, false, back);

            var minute = Median(() => refresher.Refresh(state, 0, true, false, back));
            var steady = Median(() => refresher.Refresh(state, 0, false, false, back));
            var population = Median(() => Population.PopulationOf(state));
            var stars = Median(() => Stars.NextStarRequirements(state));
            TestContext.Out.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "ui refresh: minute {0:0.000} ms, steady {1:0.000} ms; engine reads in it: population {2:0.000} ms, next-star checklist {3:0.000} ms",
                minute, steady, population, stars));
            Assert.Less(minute, CeilingMs);

            // A new minute spread over five publishes, one block each; the host passes its population count in.
            var count = Population.PopulationOf(state).Total;
            var spread = new double[5];
            // Each new minute a few seconds after the last, so the slow parts (next-star checklist, goals) refresh every time.
            double now = 0;
            for (var publish = 0; publish < 5; publish++)
            {
                var index = publish;
                spread[index] = Median(() =>
                {
                    state.Step += TowerMagnate.Engine.Calendar.StepsPerMinute;
                    now += 5000;
                    for (var skip = 0; skip < index; skip++) refresher.Refresh(state, count, now, false, false, back);
                    var watch = Stopwatch.StartNew();
                    refresher.Refresh(state, count, now, false, false, back);
                    watch.Stop();
                    for (var rest = index + 1; rest < 5; rest++) refresher.Refresh(state, count, now, false, false, back);
                    return watch.Elapsed.TotalMilliseconds;
                });
            }
            TestContext.Out.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "spread minute refresh, one block a publish (status, finance, followed, goals, requesters): {0:0.000} {1:0.000} {2:0.000} {3:0.000} {4:0.000} ms; whole minute {5:0.000} ms",
                spread[0], spread[1], spread[2], spread[3], spread[4], refresher.LastMinuteRefreshMs));
            var counts = Milestones.MilestoneCounts(state);
            foreach (var entry in back.Goals.Milestones) Assert.AreEqual((int)counts[entry.Group], entry.Count, entry.Group);
        }

        /// <summary>The median of Rounds rounds of PerRound runs, each run timing itself.</summary>
        static double Median(Func<double> timed)
        {
            var rounds = new double[Rounds];
            for (var round = 0; round < Rounds; round++)
            {
                double total = 0;
                for (var i = 0; i < PerRound; i++) total += timed();
                rounds[round] = total / PerRound;
            }
            Array.Sort(rounds);
            return rounds[Rounds / 2];
        }

        static double Median(Action action)
        {
            var rounds = new double[Rounds];
            for (var round = 0; round < Rounds; round++)
            {
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < PerRound; i++) action();
                rounds[round] = watch.Elapsed.TotalMilliseconds / PerRound;
            }
            Array.Sort(rounds);
            return rounds[Rounds / 2];
        }
    }
}
