using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class AnimationClockTests
    {
        [Test]
        public void RunsInMillisecondsOfRealTime()
        {
            var ticks = new FakeTicks();
            var clock = new AnimationClock(ticks);
            Assert.AreEqual(0, clock.NowMs, 1e-9);
            ticks.Advance(1.5);
            Assert.AreEqual(1500, clock.NowMs, 1e-6);
        }

        [Test]
        public void PauseHoldsAndResumeCarriesOnFromTheSameMoment()
        {
            var ticks = new FakeTicks();
            var clock = new AnimationClock(ticks);
            ticks.Advance(2);
            clock.SetPaused(true);
            Assert.AreEqual(2000, clock.NowMs, 1e-6);
            ticks.Advance(10);
            Assert.AreEqual(2000, clock.NowMs, 1e-6, "paused");
            clock.SetPaused(true);
            Assert.AreEqual(2000, clock.NowMs, 1e-6, "a second pause changes nothing");
            clock.SetPaused(false);
            Assert.AreEqual(2000, clock.NowMs, 1e-6, "resume does not jump");
            ticks.Advance(0.5);
            Assert.AreEqual(2500, clock.NowMs, 1e-6);
        }

        [Test]
        public void SpeedChangeKeepsContinuity()
        {
            var ticks = new FakeTicks();
            var clock = new AnimationClock(ticks);
            ticks.Advance(1);
            clock.SetSpeed(5);
            Assert.AreEqual(1000, clock.NowMs, 1e-6, "no jump at the change");
            ticks.Advance(1);
            Assert.AreEqual(6000, clock.NowMs, 1e-6);
            clock.SetSpeed(0);
            Assert.AreEqual(6000, clock.NowMs, 1e-6, "0 is not a speed and is ignored");
            ticks.Advance(1);
            Assert.AreEqual(11000, clock.NowMs, 1e-6);

            clock.SetPaused(true);
            clock.SetSpeed(20);
            ticks.Advance(1);
            Assert.AreEqual(11000, clock.NowMs, 1e-6, "a speed change while paused does not run the clock");
            clock.SetPaused(false);
            ticks.Advance(1);
            Assert.AreEqual(31000, clock.NowMs, 1e-6);
        }

        [Test]
        public void WrappedMsWrapsAt4194304()
        {
            var ticks = new FakeTicks();
            var clock = new AnimationClock(ticks);
            ticks.Advance(4194.304 + 0.25);
            Assert.AreEqual(4194554, clock.NowMs, 1e-3);
            Assert.AreEqual(250f, clock.WrappedMs, 1e-2f);
            Assert.AreEqual(4_194_304, AnimationClock.WrapMs);
        }
    }
}
