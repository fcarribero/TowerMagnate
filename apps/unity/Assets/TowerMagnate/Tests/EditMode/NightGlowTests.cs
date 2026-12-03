using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class NightGlowTests
    {
        static readonly Rgb Window = new Rgb(250, 230, 160);

        [Test]
        public void ABrightTexelOfANightSpriteEqualToItsDaySpriteIsLit()
        {
            // The lights-on night sprites are the day sprites unchanged.
            Assert.IsTrue(NightGlow.IsLit(Window, 255, Window, 255));
        }

        [Test]
        public void ANightTexelDarkerThanItsDayTexelIsNotLit()
        {
            var day = new Rgb(200, 200, 200);
            Assert.IsFalse(NightGlow.IsLit(day, 255, new Rgb(120, 120, 140), 255), "darker night");
            Assert.IsFalse(NightGlow.IsLit(day, 255, new Rgb(200, 198, 200), 255), "one channel 2/255 darker");
        }

        [Test]
        public void TheToleranceIsOneStep()
        {
            var day = new Rgb(200, 200, 200);
            Assert.IsTrue(NightGlow.IsLit(day, 255, new Rgb(199, 199, 199), 255));
        }

        [Test]
        public void ADimNightTexelIsNotLit()
        {
            // sRGB luminance at or under 0.6 does not glow, even when the night texel is the day texel.
            var dim = new Rgb(140, 140, 140);
            Assert.IsFalse(NightGlow.IsLit(dim, 255, dim, 255));
            var justOver = new Rgb(154, 154, 154);
            Assert.IsTrue(NightGlow.IsLit(justOver, 255, justOver, 255));
        }

        [Test]
        public void TransparentTexelsFollowTheirOwnRule()
        {
            Assert.IsFalse(NightGlow.IsLit(Window, 255, Window, 0), "transparent night");
            // A transparent day texel counts as black, so a bright night texel over it is lit.
            Assert.IsTrue(NightGlow.IsLit(Window, 0, Window, 255), "transparent day");
        }

        [Test]
        public void TheGainIsOneAndAHalf()
        {
            Assert.AreEqual(1.5, NightGlow.Gain);
            Assert.AreEqual(0.6, NightGlow.LuminanceThreshold);
        }
    }
}
