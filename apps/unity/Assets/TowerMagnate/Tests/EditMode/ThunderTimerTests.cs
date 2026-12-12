using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ThunderTimerTests
    {
        /// <summary>Runs the timer in steps of 0.5 s and gives the time and clip of each clap.</summary>
        static List<(double time, int clip)> Run(ThunderTimer timer, double seconds, bool raining, int clips, double start = 0)
        {
            var claps = new List<(double, int)>();
            for (var t = 0.0; t < seconds; t += 0.5)
            {
                var clip = timer.Advance(0.5, raining, clips);
                if (clip >= 0) claps.Add((start + t, clip));
            }
            return claps;
        }

        [Test]
        public void NoThunderWithoutRain()
        {
            Assert.IsEmpty(Run(new ThunderTimer(new System.Random(1)), 600, false, 10));
        }

        [Test]
        public void NoThunderWithoutClips()
        {
            Assert.IsEmpty(Run(new ThunderTimer(new System.Random(1)), 600, true, 0));
        }

        [Test]
        public void ClapsComeAtTheSetGapsWhileItRains()
        {
            var claps = Run(new ThunderTimer(new System.Random(7)), 1200, true, 10);
            Assert.Greater(claps.Count, 10);
            Assert.GreaterOrEqual(claps[0].time, ThunderTimer.FirstMin - 0.5);
            Assert.LessOrEqual(claps[0].time, ThunderTimer.FirstMax + 0.5);
            for (var i = 1; i < claps.Count; i++)
            {
                var gap = claps[i].time - claps[i - 1].time;
                Assert.GreaterOrEqual(gap, ThunderTimer.GapMin - 0.5);
                Assert.LessOrEqual(gap, ThunderTimer.GapMax + 0.5);
            }
        }

        [Test]
        public void TheSameClipNeverPlaysTwiceInARow()
        {
            var claps = Run(new ThunderTimer(new System.Random(3)), 5000, true, 10);
            var seen = new HashSet<int>();
            for (var i = 0; i < claps.Count; i++)
            {
                Assert.That(claps[i].clip, Is.InRange(0, 9));
                if (i > 0) Assert.AreNotEqual(claps[i - 1].clip, claps[i].clip);
                seen.Add(claps[i].clip);
            }
            Assert.AreEqual(10, seen.Count);
        }

        [Test]
        public void StoppingTheRainResetsTheCount()
        {
            var timer = new ThunderTimer(new System.Random(5));
            Run(timer, ThunderTimer.FirstMin - 1, true, 10);
            timer.Advance(0.5, false, 10);
            Assert.IsEmpty(Run(timer, ThunderTimer.FirstMin - 1, true, 10));
        }
    }
}
