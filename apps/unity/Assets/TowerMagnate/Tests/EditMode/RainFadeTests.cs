using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class RainFadeTests
    {
        [Test]
        public void StartsSilent()
        {
            var fade = new RainFade();
            Assert.IsFalse(fade.Advance(1));
            Assert.AreEqual(0f, fade.Level);
        }

        [Test]
        public void FadesInWhileItRains()
        {
            var fade = new RainFade { Raining = true };
            Assert.IsTrue(fade.Advance(RainFade.FadeInSeconds / 2));
            Assert.AreEqual(0.5f, fade.Level, 1e-6f);
            fade.Advance(RainFade.FadeInSeconds);
            Assert.AreEqual(1f, fade.Level);
        }

        [Test]
        public void FadesOutWhenTheRainStops()
        {
            var fade = new RainFade { Raining = true };
            fade.Advance(RainFade.FadeInSeconds);
            fade.Raining = false;
            Assert.IsTrue(fade.Advance(RainFade.FadeOutSeconds / 2));
            Assert.AreEqual(0.5f, fade.Level, 1e-6f);
            Assert.IsFalse(fade.Advance(RainFade.FadeOutSeconds));
            Assert.AreEqual(0f, fade.Level);
        }

        [Test]
        public void RainsOnlyInARunningRainyFrame()
        {
            Assert.IsTrue(RainFade.IsRaining(new RenderFrame { Phase = HostPhase.Running, Weather = WeatherLook.Rainy }));
            Assert.IsFalse(RainFade.IsRaining(new RenderFrame { Phase = HostPhase.Running, Weather = WeatherLook.Cloudy }));
            Assert.IsFalse(RainFade.IsRaining(new RenderFrame { Phase = HostPhase.Empty, Weather = WeatherLook.Rainy }));
        }
    }
}
