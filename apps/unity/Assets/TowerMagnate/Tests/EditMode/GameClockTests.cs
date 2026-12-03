using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class GameClockTests
    {
        [Test]
        public void StartsAtSpeedOne()
        {
            var clock = new GameClock(new FakeTicks());
            Assert.AreEqual(1, clock.Speed);
            Assert.AreEqual(6.0, clock.StepsPerSecond);
        }

        [Test]
        public void SpeedOneGivesSixStepsASecond()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            ticks.Advance(10);
            Assert.AreEqual(60.0, clock.TargetStep(0));
        }

        [Test]
        public void EachSpeedUsesItsMultiplier()
        {
            var expected = new[] { 6.0, 12.0, 30.0, 60.0, 120.0 };
            for (var speed = 1; speed <= 5; speed++)
            {
                var ticks = new FakeTicks();
                var clock = new GameClock(ticks, speed);
                ticks.Advance(1);
                Assert.AreEqual(expected[speed - 1], clock.TargetStep(0), "speed " + speed);
            }
        }

        [Test]
        public void PauseStopsTarget()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            ticks.Advance(2);
            clock.SetSpeed(0, 12);
            ticks.Advance(30);
            Assert.AreEqual(12.0, clock.TargetStep(12));
            Assert.AreEqual(0.0, clock.StepsPerSecond);
        }

        [Test]
        public void SpeedChangeReanchorsWithoutJump()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            ticks.Advance(5);
            clock.SetSpeed(5, 30);
            ticks.Advance(1);
            Assert.AreEqual(150.0, clock.TargetStep(30));
        }

        [Test]
        public void SetSpeedRejectsOutOfRange()
        {
            var clock = new GameClock(new FakeTicks());
            Assert.Throws<System.ArgumentOutOfRangeException>(() => clock.SetSpeed(6, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => clock.SetSpeed(-1, 0));
        }

        [Test]
        public void GapOverTwoMinutesCountsAsPause()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            clock.TargetStep(0);
            ticks.Advance(121);
            Assert.AreEqual(0.0, clock.TargetStep(0));
        }

        [Test]
        public void GapUnderTwoMinutesCatchesUp()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            ticks.Advance(119);
            Assert.AreEqual(714.0, clock.TargetStep(0));
        }

        [Test]
        public void FallingBehindCapsDebtAtTwoMinutes()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks, 5);
            double max = 0;
            var reached = false;
            for (var i = 0; i < 300; i++)
            {
                ticks.Advance(1);
                var target = clock.TargetStep(0);
                max = System.Math.Max(max, target);
                if (reached) Assert.AreEqual(14400.0, target, "poll " + i);
                if (target >= 14400.0) reached = true;
            }
            Assert.IsTrue(reached);
            Assert.AreEqual(14400.0, max);
        }

        [Test]
        public void AfterTheCapACaughtUpPollGivesTheNextSecond()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks, 5);
            ticks.Advance(100);
            clock.TargetStep(0);
            ticks.Advance(21);
            Assert.AreEqual(14400.0, clock.TargetStep(0));
            ticks.Advance(1);
            Assert.AreEqual(14520.0, clock.TargetStep(14400));
        }

        [Test]
        public void SetSpeedWhileHeldKeepsMultiplierZero()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            clock.Hold(true, 100);
            clock.SetSpeed(3, 100);
            Assert.AreEqual(0, clock.Anchor.Multiplier);
            clock.Hold(false, 100);
            Assert.AreEqual(5, clock.Anchor.Multiplier);
        }

        [Test]
        public void StarsPendingHoldsAndReanchorsOnRelease()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            clock.Hold(true, 100);
            ticks.Advance(50);
            Assert.AreEqual(100.0, clock.TargetStep(100));
            clock.Hold(false, 100);
            ticks.Advance(1);
            Assert.AreEqual(106.0, clock.TargetStep(100));
        }

        [Test]
        public void NominalStepIsUnflooredAndMatchesTarget()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            ticks.Advance(0.5);
            var nominal = clock.NominalStep(ticks.Now);
            Assert.AreEqual(3.0, nominal);
            Assert.AreEqual(System.Math.Floor(nominal), clock.TargetStep(0));
            ticks.Advance(0.1);
            Assert.AreEqual(3.6, clock.NominalStep(ticks.Now), 1e-9);
        }

        [Test]
        public void NominalStepStandsStillWhileHeld()
        {
            var ticks = new FakeTicks();
            var clock = new GameClock(ticks);
            clock.Hold(true, 100);
            ticks.Advance(0.5);
            Assert.AreEqual(100.0, clock.NominalStep(ticks.Now));
            Assert.AreEqual(0.0, clock.StepsPerSecond);
        }
    }
}
