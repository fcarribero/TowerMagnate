using System;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>SkyColors against packages/engine-cs/fixtures/client/sky.json (skyRows.ts).</summary>
    public sealed class SkyColorsTests
    {
        static readonly SkyTime[] Times = { SkyTime.Day, SkyTime.Dusk, SkyTime.Night };

        static JObject Fixture() => JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "sky.json")));

        static string NameOf(SkyTime time) => time == SkyTime.Day ? "day" : time == SkyTime.Dusk ? "dusk" : "night";

        static SkyTime TimeOf(string name)
        {
            switch (name)
            {
                case "day": return SkyTime.Day;
                case "dusk": return SkyTime.Dusk;
                case "night": return SkyTime.Night;
                default: throw new FormatException("sky time " + name);
            }
        }

        static Rgb Hex(string text)
        {
            var value = Convert.ToInt32(text.Substring(1), 16);
            return new Rgb((value >> 16) & 255, (value >> 8) & 255, value & 255);
        }

        static Rgb Packed(int value) => new Rgb((value >> 16) & 255, (value >> 8) & 255, value & 255);

        static void AreEqual(Rgb expected, Rgb actual, string label)
        {
            Assert.AreEqual(expected.R, actual.R, 0, label + " r");
            Assert.AreEqual(expected.G, actual.G, 0, label + " g");
            Assert.AreEqual(expected.B, actual.B, 0, label + " b");
        }

        [Test]
        public void MatchesTypeScriptColors()
        {
            var fixture = Fixture();
            var steps = (int)fixture["altitudeSteps"]!;
            Assert.AreEqual(64, steps);
            foreach (var time in Times)
            {
                var rows = (JArray)fixture["colors"]![NameOf(time)]!;
                Assert.AreEqual(steps + 1, rows.Count);
                for (var i = 0; i <= steps; i++)
                {
                    var row = (JArray)rows[i];
                    var expected = new Rgb((double)row[0], (double)row[1], (double)row[2]);
                    AreEqual(expected, SkyColors.ColorAt(i / (double)steps, time), NameOf(time) + " at " + i + "/64");
                }
                AreEqual(Hex((string)fixture["background"]![NameOf(time)]!), SkyColors.Background(time), NameOf(time) + " background");
                AreEqual(Packed((int)fixture["cloudTint"]![NameOf(time)]!), SkyColors.CloudTint(time), NameOf(time) + " cloud tint");
                Assert.AreEqual((double)fixture["starFloor"]![NameOf(time)]!, SkyColors.StarFloor(time), 0, NameOf(time) + " star floor");
            }
            // Outside 0 to 1 the altitude is clamped.
            AreEqual(SkyColors.ColorAt(0, SkyTime.Day), SkyColors.ColorAt(-0.5, SkyTime.Day), "below the ground");
            AreEqual(SkyColors.ColorAt(1, SkyTime.Night), SkyColors.ColorAt(2, SkyTime.Night), "above the top");
        }

        [Test]
        public void BlendMixesTheTwoLooksOfAPhase()
        {
            var phase = new SkyPhase(SkyTime.Day, SkyTime.Dusk, 0.25);
            var day = SkyColors.ColorAt(0.3, SkyTime.Day);
            var dusk = SkyColors.ColorAt(0.3, SkyTime.Dusk);
            var blend = SkyColors.Blend(phase, 0.3);
            Assert.AreEqual(day.R + (dusk.R - day.R) * 0.25, blend.R, 1e-9);
            Assert.AreEqual(day.G + (dusk.G - day.G) * 0.25, blend.G, 1e-9);
            Assert.AreEqual(day.B + (dusk.B - day.B) * 0.25, blend.B, 1e-9);
        }

        [Test]
        public void StarsMatchTypeScript()
        {
            var expected = (JArray)Fixture()["stars"]!;
            var stars = SkyColors.MakeStars();
            Assert.AreEqual(700, expected.Count);
            Assert.AreEqual(expected.Count, stars.Length);
            for (var i = 0; i < stars.Length; i++)
            {
                var star = expected[i];
                var label = "star " + i;
                Assert.AreEqual((double)star["x"]!, stars[i].X, 0, label + " x");
                Assert.AreEqual((double)star["y"]!, stars[i].Y, 0, label + " y");
                Assert.AreEqual((double)star["altitude"]!, stars[i].Altitude, 0, label + " altitude");
                Assert.AreEqual((int)star["size"]!, stars[i].Size, label + " size");
            }
        }

        [Test]
        public void CloudsMatchTypeScript()
        {
            var expected = (JArray)Fixture()["clouds"]!;
            var clouds = SkyColors.MakeClouds();
            Assert.AreEqual(46, expected.Count);
            Assert.AreEqual(expected.Count, clouds.Length);
            for (var i = 0; i < clouds.Length; i++)
            {
                var cloud = expected[i];
                var label = "cloud " + i;
                Assert.AreEqual((double)cloud["x"]!, clouds[i].X, 0, label + " x");
                Assert.AreEqual((double)cloud["y"]!, clouds[i].Y, 0, label + " y");
                // Math.pow of V8 and Math.Pow of Mono may differ in the last bit.
                Assert.AreEqual((double)cloud["altitude"]!, clouds[i].Altitude, 1e-12, label + " altitude");
                Assert.AreEqual((double)cloud["scale"]!, clouds[i].Scale, 0, label + " scale");
                Assert.AreEqual((double)cloud["alpha"]!, clouds[i].Alpha, 1e-12, label + " alpha");
                Assert.AreEqual((bool)cloud["flip"]!, clouds[i].Flip, label + " flip");
            }
        }

        [Test]
        public void PhaseWeightMatchesTypeScript()
        {
            var phases = (JArray)Fixture()["phases"]!;
            Assert.AreEqual(288, phases.Count);
            foreach (var sample in phases)
            {
                var step = (double)sample["step"]!;
                var expectedPhase = sample["phase"]!;
                var phase = new SkyPhase(TimeOf((string)expectedPhase["from"]!), TimeOf((string)expectedPhase["to"]!), (double)expectedPhase["mix"]!);
                var computed = TimeOfDay.PhaseAt(step);
                Assert.AreEqual(phase.From, computed.From, "step " + step + " from");
                Assert.AreEqual(phase.To, computed.To, "step " + step + " to");
                Assert.AreEqual(phase.Mix, computed.Mix, 0, "step " + step + " mix");
                var weights = (JArray)sample["weights"]!;
                for (var t = 0; t < Times.Length; t++)
                {
                    Assert.AreEqual((double)weights[t], TimeOfDay.PhaseWeight(phase, Times[t]), 0, "step " + step + " " + NameOf(Times[t]));
                }
            }
        }

        [Test]
        public void AltitudeAtWorldYMatchesTypeScript()
        {
            var fixture = Fixture();
            // The web's sky runs from y = skyTop (the top of level 104) down skyHeight pixels to the floor of level 1.
            Assert.AreEqual(0, (double)fixture["skyTop"]!, 0);
            // 1/12 is not exact in a float, so the division is a hair off a whole pixel.
            Assert.AreEqual((WorldMap.FloorY(WorldMap.HighestLevel) + WorldMap.FloorHeight) / WorldMap.ArtPixel, (double)fixture["skyHeight"]!, 1e-3);
            foreach (var sample in (JArray)fixture["altitudes"]!)
            {
                var webY = (double)sample["y"]!;
                // Web pixels grow down from the top of the sky; world y grows up from the floor of level 1.
                var worldY = (float)(SkyColors.SkyTopY - webY * WorldMap.ArtPixel);
                Assert.AreEqual((double)sample["altitude"]!, SkyColors.AltitudeAtWorldY(worldY), 1e-6, "web y " + webY);
            }
        }
    }
}
