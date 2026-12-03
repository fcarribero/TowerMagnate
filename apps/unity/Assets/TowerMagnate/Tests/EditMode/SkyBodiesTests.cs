using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SkyBodiesTests
    {
        [Test]
        public void AtNoonOnlyTheSunShowsAtTheMiddleOfItsArc()
        {
            var bodies = SkyBodies.At(13, 0);
            Assert.AreEqual(0.5, bodies.SunT, 1e-9);
            Assert.AreEqual(1, bodies.SunAlpha, 1e-9);
            Assert.AreEqual(0, bodies.MoonAlpha, 1e-9);
        }

        [Test]
        public void AtMidnightOnlyTheMoonShows()
        {
            var bodies = SkyBodies.At(1, 1);
            Assert.AreEqual(0.5, bodies.MoonT, 1e-9);
            Assert.AreEqual(1, bodies.MoonAlpha, 1e-9);
            Assert.AreEqual(0, bodies.SunAlpha, 1e-9);
        }

        [Test]
        public void SunAndMoonCrossfadeOverThePhaseMix()
        {
            // At 20:00 the sky is halfway from dusk to night: the sun sets as the moon rises, both at half.
            var bodies = SkyBodies.At(20, 0.5);
            Assert.AreEqual(0.5, bodies.SunAlpha, 1e-9, "sun");
            Assert.AreEqual(0.5, bodies.MoonAlpha, 1e-9, "moon");
            Assert.AreEqual(1, bodies.SunT, 1e-9, "the sun at its set");
            Assert.AreEqual(0, bodies.MoonT, 1e-9, "the moon at its rise");
            // Just past the end of the sun's time it still fades, at its set, instead of vanishing.
            var later = SkyBodies.At(20.2, 0.75);
            Assert.AreEqual(0.25, later.SunAlpha, 1e-9, "sun past its time");
            Assert.AreEqual(1, later.SunT, 1e-9);
        }

        [Test]
        public void TheAlphaFollowsTheNightWeightSmoothly()
        {
            var previous = SkyBodies.At(19.5, 0.0);
            for (var i = 1; i <= 32; i++)
            {
                var night = i / 32.0;
                var bodies = SkyBodies.At(19.5 + i / 32.0, night);
                Assert.LessOrEqual(System.Math.Abs(bodies.SunAlpha - previous.SunAlpha), 1 / 32.0 + 1e-9, "sun step " + i);
                Assert.LessOrEqual(System.Math.Abs(bodies.MoonAlpha - previous.MoonAlpha), 1 / 32.0 + 1e-9, "moon step " + i);
                previous = bodies;
            }
        }
    }
}
