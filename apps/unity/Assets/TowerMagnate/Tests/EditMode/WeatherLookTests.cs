using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class WeatherLookTests
    {
        static void AreEqual(Rgb expected, Rgb actual, double tolerance, string label)
        {
            Assert.AreEqual(expected.R, actual.R, tolerance, label + " r");
            Assert.AreEqual(expected.G, actual.G, tolerance, label + " g");
            Assert.AreEqual(expected.B, actual.B, tolerance, label + " b");
        }

        [Test]
        public void RainFadesOverSixGameSeconds()
        {
            var look = new WeatherLook();
            Assert.AreEqual(0f, look.Rain, "dry at the start, as createSky");
            look.SetCondition(WeatherLook.Rainy);
            look.Update(3);
            Assert.AreEqual(0.5f, look.Rain, 1e-6f, "half way after 3 s");
            look.Update(3);
            Assert.AreEqual(1f, look.Rain, 1e-6f, "full after 6 s");
            look.Update(10);
            Assert.AreEqual(1f, look.Rain, 0f, "stays full");
            look.SetCondition(WeatherLook.Cloudy);
            look.Update(1.5);
            Assert.AreEqual(0.75f, look.Rain, 1e-6f, "fades out at the same rate");
            look.Update(4.5);
            Assert.AreEqual(0f, look.Rain, 0f, "dry after 6 s");
        }

        [Test]
        public void CloudCoverFadesOverFourteenGameSeconds()
        {
            var look = new WeatherLook();
            Assert.AreEqual(1f, look.CloudDensity, "the usual clouds at the start, as createSky");
            look.SetCondition(WeatherLook.Sunny);
            look.Update(7);
            Assert.AreEqual(0.5f, look.CloudDensity, 1e-6f, "half way after 7 s");
            look.Update(7);
            Assert.AreEqual(0f, look.CloudDensity, 1e-6f, "clear after 14 s");
            look.SetCondition(WeatherLook.Rainy);
            look.Update(3.5);
            Assert.AreEqual(0.25f, look.CloudDensity, 1e-6f, "rain brings the clouds back at the cover rate");
            look.Update(20);
            Assert.AreEqual(1f, look.CloudDensity, 0f);
            Assert.AreEqual(1f, look.Rain, 0f);
        }

        [Test]
        public void OvercastUsesTheWebTintAndAlpha()
        {
            AreEqual(new Rgb(0x8d, 0x96, 0xa8), WeatherLook.OvercastTint, 0, "OVERCAST_TINT");
            AreEqual(new Rgb(0x4a, 0x52, 0x68), WeatherLook.OvercastColor, 0, "OVERCAST_COLOR");
            AreEqual(new Rgb(0x6b, 0x73, 0x88), WeatherLook.StormTint, 0, "STORM_TINT");
            Assert.AreEqual(0.5, WeatherLook.OvercastAlpha, "OVERCAST_ALPHA");
            Assert.AreEqual(6.0, WeatherLook.RainFadeSeconds);
            Assert.AreEqual(14.0, WeatherLook.CoverFadeSeconds);
            Assert.AreEqual(900.0, WeatherLook.RainSpeed);
            Assert.AreEqual(0.18, WeatherLook.RainSlant);

            var look = new WeatherLook();
            look.SetCondition(WeatherLook.Rainy);
            look.Update(60);
            Assert.AreEqual(0.5f, look.Overcast, 1e-6f, "full rain: the overcast at OVERCAST_ALPHA");
            // tintClouds: the phase's cloud tint mixed toward OVERCAST_TINT by 0.7, then the storm bank's tint over it.
            var white = new Rgb(255, 255, 255);
            AreEqual(WeatherLook.StormTint, look.CloudTint(white), 1e-9, "rain clouds take the storm tint");
            Assert.AreEqual(0.05f, look.CelestialCover, 1e-6f, "applyCelestials: 1 - 0.95 in full rain");

            look.SetCondition(WeatherLook.Cloudy);
            look.Update(60);
            // As on the web, cloudy brings the full cloud cover and nothing else.
            Assert.AreEqual(0f, look.Overcast, 0f, "cloudy: no overcast");
            Assert.AreEqual(1f, look.CloudDensity, 0f, "cloudy: full cloud cover");
            AreEqual(white, look.CloudTint(white), 0, "cloudy clouds keep the phase tint");
            Assert.AreEqual(1f, look.CelestialCover, 0f, "cloudy: stars and moon at full alpha");

            look.SetCondition(WeatherLook.Sunny);
            look.Update(60);
            Assert.AreEqual(0f, look.Overcast, 0f, "sunny: no overcast");
            AreEqual(white, look.CloudTint(white), 0, "sunny clouds keep the phase tint");
            Assert.AreEqual(1f, look.CelestialCover, 0f);

            // The light grays toward OVERCAST_TINT by the overcast alpha; the back-wall floor follows the tinted key.
            var noon = LightKeys.At(TimeOfDay.PhaseAt(12 * 360));
            var gray = LightKeys.WithOvercast(noon, 0.5);
            AreEqual(white.Lerp(WeatherLook.OvercastTint, 0.5), gray.Color, 1e-9, "key color");
            Assert.AreEqual(noon.Intensity, gray.Intensity, "intensity");
            AreEqual(new Rgb(noon.Ambient.R * (0.5 + 0.5 * 0x8d / 255.0), noon.Ambient.G * (0.5 + 0.5 * 0x96 / 255.0), noon.Ambient.B * (0.5 + 0.5 * 0xa8 / 255.0)),
                gray.Ambient, 1e-9, "ambient");
            AreEqual(LightKeys.BackWallTint(gray.Color), gray.BackWall, 1e-9, "back wall");
            var plain = LightKeys.WithOvercast(noon, 0);
            AreEqual(noon.Color, plain.Color, 0, "no overcast keeps the key");
            AreEqual(noon.BackWall, plain.BackWall, 0, "no overcast keeps the floor");
        }

        [Test]
        public void ForcedLookSnapsToItsCondition()
        {
            var look = new WeatherLook();
            look.Snap(WeatherLook.Rainy);
            Assert.AreEqual(1f, look.Rain);
            Assert.AreEqual(1f, look.CloudDensity);
            Assert.AreEqual(0.5f, look.Overcast, 1e-6f);
            look.Snap(WeatherLook.Sunny);
            Assert.AreEqual(0f, look.Rain);
            Assert.AreEqual(0f, look.CloudDensity);
            Assert.AreEqual(0f, look.Overcast);
        }

        [Test]
        public void RainSheetAlphaFollowsTheNight()
        {
            var look = new WeatherLook();
            look.Snap(WeatherLook.Rainy);
            Assert.AreEqual(0.6f, look.RainAlpha(0), 1e-6f, "day: 0.35 + 0.25");
            Assert.AreEqual(0.35f, look.RainAlpha(1), 1e-6f, "night: 0.35");
        }

        [Test]
        public void RainOffsetWrapsInsideTheTile()
        {
            // 900 art pixels a second down, 162 to the left; a day of animation time stays inside one tile.
            var (x, y) = WeatherLook.RainOffsetPixels(1000, 256);
            Assert.AreEqual(256 - 162, x, 1e-9);
            Assert.AreEqual(900 - 3 * 256, y, 1e-9);
            var (farX, farY) = WeatherLook.RainOffsetPixels(86_400_000.0 * 30, 256);
            Assert.That(farX, Is.InRange(0.0, 256.0));
            Assert.That(farY, Is.InRange(0.0, 256.0));
        }

        [Test]
        public void RainPaceGrowsSlowerThanTheGameSpeed()
        {
            Assert.AreEqual(0.0, WeatherLook.RainPace(0), "paused");
            Assert.AreEqual(1.0, WeatherLook.RainPace(1), 1e-9);
            Assert.AreEqual(2.0, WeatherLook.RainPace(5), 1e-9);
            Assert.AreEqual(1 + System.Math.Log(20) / System.Math.Log(5), WeatherLook.RainPace(20), 1e-9);
            Assert.Greater(WeatherLook.RainPace(50), WeatherLook.RainPace(20));
            // At x50 and 30 frames a second the tile still moves less than half its size a frame.
            Assert.Less(WeatherLook.RainSpeed * WeatherLook.RainPace(50) / 30, 256 / 2);
        }

        [Test]
        public void FramesEaseOnTheSameTowerAndSnapOnANewOne()
        {
            var look = new WeatherLook();
            look.Follow(WeatherLook.Sunny, 1, true, 0);
            Assert.AreEqual(0f, look.Rain, 0f, "the first frame of a tower snaps to its weather");
            Assert.AreEqual(0f, look.CloudDensity, 0f);

            // Same epoch, running: the rain eases in over 6 game seconds from the animation clock.
            look.Follow(WeatherLook.Rainy, 1, true, 3000);
            Assert.AreEqual(0.5f, look.Rain, 1e-6f, "half way after 3 of 6 seconds");
            look.Follow(WeatherLook.Rainy, 1, true, 3000);
            Assert.AreEqual(0.5f, look.Rain, 1e-6f, "a paused clock does not move the look");

            // A new tower snaps to its weather.
            look.Follow(WeatherLook.Sunny, 2, true, 4000);
            Assert.AreEqual(0f, look.Rain, 0f, "a new epoch snaps");
            Assert.AreEqual(0f, look.CloudDensity, 0f);

            // A host that is not running (loading, a failed tower) snaps too.
            look.Follow(WeatherLook.Rainy, 2, false, 4500);
            Assert.AreEqual(1f, look.Rain, 0f, "not running snaps");
        }

        [Test]
        public void AForcedLookHoldsUntilAuto()
        {
            var look = new WeatherLook();
            look.Follow(WeatherLook.Sunny, 1, true, 0);
            look.Force(WeatherLook.Rainy);
            Assert.AreEqual(1f, look.Rain, 0f, "forcing snaps");
            look.Follow(WeatherLook.Sunny, 2, true, 60000);
            Assert.AreEqual(1f, look.Rain, 0f, "a forced look holds across frames and new towers");

            look.Force(null);
            Assert.IsNull(look.Forced);
            look.Follow(WeatherLook.Sunny, 2, true, 63000);
            Assert.AreEqual(0.5f, look.Rain, 1e-6f, "auto eases back toward the frame's weather");
        }
    }
}
