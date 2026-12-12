using NUnit.Framework;
using TowerMagnate.Client.Core;
using EngineClock = TowerMagnate.Engine.Clock;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class DawnWatchTests
    {
        const double Hour = EngineClock.StepsPerDay / 24;

        static RenderFrame Frame(double hours, int epoch = 1, HostPhase phase = HostPhase.Running) =>
            new RenderFrame { Step = hours * Hour, TowerEpoch = epoch, Phase = phase };

        [Test]
        public void FirstFrameNeverSounds()
        {
            Assert.IsFalse(new DawnWatch().Passed(Frame(6)));
        }

        [Test]
        public void SoundsWhenTheClockPassesSix()
        {
            var watch = new DawnWatch();
            Assert.IsFalse(watch.Passed(Frame(5.9)));
            Assert.IsTrue(watch.Passed(Frame(6.05)));
            Assert.IsFalse(watch.Passed(Frame(6.2)));
        }

        [Test]
        public void SoundsEveryDay()
        {
            var watch = new DawnWatch();
            watch.Passed(Frame(5.9));
            Assert.IsTrue(watch.Passed(Frame(6)));
            Assert.IsFalse(watch.Passed(Frame(29.9)));
            Assert.IsTrue(watch.Passed(Frame(30)));
        }

        [Test]
        public void AFrameThatSkipsSeveralMorningsSoundsOnce()
        {
            var watch = new DawnWatch();
            watch.Passed(Frame(5));
            Assert.IsTrue(watch.Passed(Frame(80)));
        }

        [Test]
        public void ANewTowerOrAStepBackDoesNotSound()
        {
            var watch = new DawnWatch();
            watch.Passed(Frame(5.9, epoch: 1));
            Assert.IsFalse(watch.Passed(Frame(6.5, epoch: 2)));
            watch.Passed(Frame(30, epoch: 2));
            Assert.IsFalse(watch.Passed(Frame(10, epoch: 2)));
        }

        [Test]
        public void ANotRunningFrameDoesNotSound()
        {
            var watch = new DawnWatch();
            watch.Passed(Frame(5.9));
            Assert.IsFalse(watch.Passed(Frame(6.1, phase: HostPhase.Stale)));
        }
    }
}
