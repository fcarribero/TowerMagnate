using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The cases of apps/web/src/render/constructionReveal.test.ts.</summary>
    public sealed class ConstructionRevealTests
    {
        [Test]
        public void ConstantsMatchTheWeb()
        {
            Assert.AreEqual(700, ConstructionReveal.BuildMs);
            Assert.AreEqual(24, ConstructionReveal.BuildStaggerMs);
            Assert.AreEqual(500, ConstructionReveal.MaxStaggerMs);
            Assert.AreEqual(3, ConstructionReveal.RevealStep);
            Assert.AreEqual(0xffd400u, ConstructionReveal.BuildEdgeColor);
            Assert.AreEqual(3, ConstructionReveal.BuildEdgeHeight);
        }

        [Test]
        public void BuildProgressGoesFromZeroToOneFastAtFirst()
        {
            Assert.AreEqual(0, ConstructionReveal.BuildProgress(0));
            Assert.Greater(ConstructionReveal.BuildProgress(ConstructionReveal.BuildMs / 2.0), 0.5);
            Assert.AreEqual(1, ConstructionReveal.BuildProgress(ConstructionReveal.BuildMs));
            Assert.AreEqual(1, ConstructionReveal.BuildProgress(ConstructionReveal.BuildMs * 3));
            Assert.AreEqual(0, ConstructionReveal.BuildProgress(-50));
        }

        [Test]
        public void RevealedHeightGrowsInStepsOfThree()
        {
            Assert.AreEqual(0, ConstructionReveal.RevealedHeight(48, 0));
            Assert.AreEqual(24, ConstructionReveal.RevealedHeight(48, 0.51));
            Assert.AreEqual(45, ConstructionReveal.RevealedHeight(48, 0.99));
            Assert.AreEqual(48, ConstructionReveal.RevealedHeight(48, 1));
        }

        [Test]
        public void StaggerForNeverPassesHalfASecond()
        {
            Assert.AreEqual(0, ConstructionReveal.StaggerFor(1));
            Assert.AreEqual(24, ConstructionReveal.StaggerFor(5));
            Assert.LessOrEqual(ConstructionReveal.StaggerFor(100) * 99, 500);
        }

        [Test]
        public void RunDurationIsTheBuildTimePlusTheWave()
        {
            Assert.AreEqual(ConstructionReveal.BuildMs, ConstructionReveal.RunDurationMs(1));
            Assert.LessOrEqual(ConstructionReveal.RunDurationMs(100), ConstructionReveal.BuildMs + 500);
            Assert.AreEqual(ConstructionReveal.BuildMs + 4 * 24, ConstructionReveal.RunDurationMs(5));
        }

        [Test]
        public void RevealClockKeepsMillisecondsAtALargeClockValue()
        {
            // About 11.6 days of animation time: a float of unwrapped ms would step by 64 ms here.
            const double start = 1_000_000_000.25;
            var startMs = ConstructionReveal.WrapClock(start);
            Assert.Less(startMs, (float)ConstructionReveal.ClockPeriodMs);
            foreach (var elapsed in new[] { 0.0, 1.0, 16.5, 350.0, 699.0, 1199.5 })
            {
                var nowMs = ConstructionReveal.WrapClock(start + elapsed);
                Assert.AreEqual(elapsed, ConstructionReveal.ElapsedMs(nowMs, startMs), 0.5, "elapsed " + elapsed);
            }
            // A start just before the wrap and a now just after it.
            var before = ConstructionReveal.ClockPeriodMs * 300 - 100;
            Assert.AreEqual(400.0, ConstructionReveal.ElapsedMs(ConstructionReveal.WrapClock(before + 400), ConstructionReveal.WrapClock(before)), 0.5);
        }

        [Test]
        public void ColumnRunsSplitConsecutiveColumns()
        {
            var runs = new List<(int From, int To)>();
            ConstructionReveal.ColumnRuns(new[] { 2, 3, 4, 9, 11, 12 }, runs);
            CollectionAssert.AreEqual(new[] { (2, 4), (9, 9), (11, 12) }, runs);
        }
    }
}
