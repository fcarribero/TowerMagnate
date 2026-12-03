using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LightKeysTests
    {
        const double StepsPerHour = 360;

        static void AreEqual(Rgb expected, Rgb actual, double tolerance, string label)
        {
            Assert.AreEqual(expected.R, actual.R, tolerance, label + " r");
            Assert.AreEqual(expected.G, actual.G, tolerance, label + " g");
            Assert.AreEqual(expected.B, actual.B, tolerance, label + " b");
        }

        static Rgb Scaled(Rgb color, double k) => new Rgb(color.R * k, color.G * k, color.B * k);

        [Test]
        public void NoonIsWhiteAtFullIntensity()
        {
            var light = LightKeys.At(TimeOfDay.PhaseAt(12 * StepsPerHour));
            AreEqual(new Rgb(255, 255, 255), light.Color, 0, "color");
            Assert.AreEqual(1f, light.Intensity, 0f, "intensity");
            // The ambient is the day sky's horizon color times 0.35.
            AreEqual(Scaled(new Rgb(196, 224, 245), 0.35), light.Ambient, 1e-9, "ambient");
        }

        [Test]
        public void NightIsLowBlue()
        {
            var light = LightKeys.At(TimeOfDay.PhaseAt(2 * StepsPerHour));
            AreEqual(new Rgb(0x5a, 0x6f, 0xa8), light.Color, 0, "color");
            Assert.AreEqual(0.35f, light.Intensity, 1e-6f, "intensity");
            Assert.Greater(light.Color.B, light.Color.R, "blue over red");
            AreEqual(Scaled(new Rgb(58, 72, 116), 0.35), light.Ambient, 1e-9, "ambient");
        }

        [Test]
        public void DuskIsWarm()
        {
            // At 19:00 the sky is full dusk (the dusk key).
            var light = LightKeys.At(TimeOfDay.PhaseAt(19 * StepsPerHour));
            AreEqual(new Rgb(0xff, 0xb0, 0x70), light.Color, 0, "color");
            Assert.AreEqual(0.8f, light.Intensity, 1e-6f, "intensity");
            AreEqual(Scaled(new Rgb(250, 196, 130), 0.35), light.Ambient, 1e-9, "ambient");
        }

        [Test]
        public void BetweenKeysTheLightMixes()
        {
            var phase = new SkyPhase(SkyTime.Dusk, SkyTime.Night, 0.5);
            var light = LightKeys.At(phase);
            AreEqual(new Rgb((0xff + 0x5a) / 2.0, (0xb0 + 0x6f) / 2.0, (0x70 + 0xa8) / 2.0), light.Color, 1e-9, "color");
            Assert.AreEqual((0.8f + 0.35f) / 2f, light.Intensity, 1e-6f, "intensity");
            AreEqual(Scaled(SkyColors.Blend(phase, 0), 0.35), light.Ambient, 1e-9, "ambient");
        }
    }
}
