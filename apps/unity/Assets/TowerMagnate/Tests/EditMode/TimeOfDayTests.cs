using System;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class TimeOfDayTests
    {
        static SkyTime SkyTimeOf(string name)
        {
            switch (name)
            {
                case "day": return SkyTime.Day;
                case "dusk": return SkyTime.Dusk;
                case "night": return SkyTime.Night;
                default: throw new FormatException("sky time " + name);
            }
        }

        [Test]
        public void MatchesTypeScript()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "time-of-day.json")));
            var samples = (JArray)fixture["samples"]!;
            Assert.AreEqual(288, samples.Count);
            foreach (var sample in samples)
            {
                var step = (double)sample["step"]!;
                var label = "step " + step;
                Assert.AreEqual((string)sample["timeOfDay"]! == "night", TimeOfDay.IsNight(step), label + " night");
                Assert.AreEqual(SkyTimeOf((string)sample["skyTime"]!), TimeOfDay.TimeAt(step), label + " sky time");
                var phase = TimeOfDay.PhaseAt(step);
                var expected = sample["phase"]!;
                Assert.AreEqual(SkyTimeOf((string)expected["from"]!), phase.From, label + " from");
                Assert.AreEqual(SkyTimeOf((string)expected["to"]!), phase.To, label + " to");
                Assert.AreEqual((double)expected["mix"]!, phase.Mix, 0, label + " mix");

                // The same in a later day.
                var later = TimeOfDay.PhaseAt(step + 3 * 8640);
                Assert.AreEqual(phase.From, later.From, label + " a later day");
                Assert.AreEqual(phase.Mix, later.Mix, 0, label + " a later day");
            }
        }

        [Test]
        public void PhaseWeightSplitsTheMixBetweenTheTwoLooks()
        {
            var phase = TimeOfDay.PhaseAt(20 * 360);
            Assert.AreEqual(SkyTime.Dusk, phase.From);
            Assert.AreEqual(SkyTime.Night, phase.To);
            Assert.AreEqual(0.5, phase.Mix, 0);
            Assert.AreEqual(0.5, TimeOfDay.PhaseWeight(phase, SkyTime.Night), 0);
            Assert.AreEqual(0.5, TimeOfDay.PhaseWeight(phase, SkyTime.Dusk), 0);
            Assert.AreEqual(0, TimeOfDay.PhaseWeight(phase, SkyTime.Day), 0);
            Assert.AreEqual(1, TimeOfDay.PhaseWeight(TimeOfDay.PhaseAt(2 * 360), SkyTime.Night), 0);
            Assert.AreEqual(0, TimeOfDay.PhaseWeight(TimeOfDay.PhaseAt(12 * 360), SkyTime.Night), 0);
        }
    }
}
