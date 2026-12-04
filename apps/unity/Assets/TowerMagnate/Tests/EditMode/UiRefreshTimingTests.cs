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
            var counts = Milestones.MilestoneCounts(state);
            foreach (var entry in back.Goals.Milestones) Assert.AreEqual((int)counts[entry.Group], entry.Count, entry.Group);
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
