using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class PeopleViewsTests
    {
        static readonly string[] ModeNames = { "walk", "wait", "stairs", "ride", "inside" };
        static readonly string[] StressNames = { "normal", "stressed", "veryStressed" };

        [TestCase("vertical-slice")]
        [TestCase("event-showcase")]
        [TestCase("every-unit")]
        public void MatchesTheTypeScriptPeopleFor(string name)
        {
            var fixture = MorningStates.Fixture(name);
            var state = MorningStates.Of(name);
            Assert.AreEqual((double)fixture["step"]!, state.Step, "the C# engine reached another step");
            Assert.AreEqual((string)fixture["hash"]!, EngineApi.HashState(state), "the C# engine reached another state");

            var drawn = new List<DrawnPerson>();
            PeopleViews.Collect(state, new PeopleViewBuffers(), drawn);

            var expected = (JArray)fixture["people"]!;
            if (name == "every-unit")
            {
                // The one case that compares carrying and uniform; it must not become vacuous if the fixture is edited.
                Assert.Greater(drawn.Count(p => p.Carrying), 0, "nobody carrying");
                Assert.Greater(drawn.Count(p => p.Uniform), 0, "nobody in uniform");
            }
            Assert.AreEqual(expected.Select(p => (string)p["id"]!).ToArray(), drawn.Select(p => "p" + p.Id).ToArray());
            for (var index = 0; index < expected.Count; index++)
            {
                var want = expected[index];
                var got = drawn[index];
                var label = (string)want["id"]!;
                Assert.AreEqual((int)want["x"]!, got.X, label + " x");
                Assert.AreEqual((int)want["level"]!, got.Level, label + " level");
                Assert.AreEqual((string)want["mode"]!, ModeNames[got.Mode], label + " mode");
                Assert.AreEqual((string)want["facing"]!, got.FacingLeft ? "left" : "right", label + " facing");
                Assert.AreEqual((string)want["stress"]!, StressNames[got.Stress], label + " stress");
                Assert.AreEqual((bool)want["carrying"]!, got.Carrying, label + " carrying");
                var outfit = want["outfit"]!.Type == JTokenType.Null ? null : (string)want["outfit"]!;
                Assert.AreEqual(outfit, got.Uniform ? "uniform" : null, label + " outfit");
                var flight = want["flight"]!;
                Assert.AreEqual(flight.Type != JTokenType.Null, got.Flight.HasValue, label + " flight");
                if (got.Flight.HasValue)
                {
                    Assert.AreEqual((int)flight["done"]!, got.Flight.Value.Done, label + " flight done");
                    Assert.AreEqual((int)flight["steps"]!, got.Flight.Value.Steps, label + " flight steps");
                    Assert.AreEqual((bool)flight["up"]!, got.Flight.Value.Up, label + " flight up");
                }
            }
        }

        [Test]
        public void CellMapGivesTheSameViewsAsTheGrid()
        {
            var state = MorningStates.Of("vertical-slice");
            var plain = new List<DrawnPerson>();
            PeopleViews.Collect(state, new PeopleViewBuffers(), plain);
            var mapped = new List<DrawnPerson>();
            var buffers = new PeopleViewBuffers();
            buffers.UseCellMap(new object());
            PeopleViews.Collect(state, buffers, mapped);
            // A second collect reads the stress levels and shafts it kept.
            PeopleViews.Collect(state, buffers, mapped);

            Assert.Greater(plain.Count(p => p.Mode == PeopleViews.ModeInside), 0);
            Assert.AreEqual(plain.Count, mapped.Count);
            for (var index = 0; index < plain.Count; index++)
            {
                var a = plain[index];
                var b = mapped[index];
                Assert.AreEqual((a.Id, a.X, a.Level, a.Mode, a.Stress, a.RiderSlot), (b.Id, b.X, b.Level, b.Mode, b.Stress, b.RiderSlot), "p" + a.Id);
            }
        }

        [Test]
        public void ModeOfPhaseCoversEveryPhase()
        {
            var expected = new Dictionary<string, string>
            {
                ["onStairs"] = "stairs",
                ["onEscalator"] = "stairs",
                ["queued"] = "wait",
                ["waitingBesideQueue"] = "wait",
                ["riding"] = "ride",
            };
            foreach (var phase in Trek.TrekPhases)
            {
                foreach (var atHome in new[] { false, true })
                {
                    var want = phase == "idle" ? (atHome ? "inside" : "walk") : expected.TryGetValue(phase, out var mode) ? mode : "walk";
                    Assert.AreEqual(want, PeopleViews.ModeOfPhase(phase, atHome), phase + " at home " + atHome);
                    Assert.AreEqual(want, ModeNames[PeopleViews.ModeCodeOfPhase(phase, atHome)], phase + " code, at home " + atHome);
                }
            }
            Assert.AreEqual("walk", PeopleViews.ModeOfPhase("somethingNew", false));
        }

        [Test]
        public void StressLevelThresholds()
        {
            Assert.AreEqual(0, PeopleViews.StressLevel(0));
            Assert.AreEqual(0, PeopleViews.StressLevel(-5));
            Assert.AreEqual(2, PeopleViews.StressLevel(100000));
            var levels = new HashSet<byte>();
            for (var steps = 0; steps <= 400; steps++)
            {
                var score = StressScore.Score(steps);
                var want = score >= Balance.StressScoreRedFrom ? 2 : score >= Balance.StressScorePinkFrom ? 1 : 0;
                var got = PeopleViews.StressLevel(steps);
                Assert.AreEqual(want, got, "steps " + steps);
                levels.Add(got);
            }
            Assert.AreEqual(3, levels.Count, "the range crosses both thresholds");
            // The score is 10 (1 - e^(-s / 180)): 4 at s = 91.9 and 7 at s = 216.7.
            Assert.AreEqual(0, PeopleViews.StressLevel(91));
            Assert.AreEqual(1, PeopleViews.StressLevel(92));
            Assert.AreEqual(1, PeopleViews.StressLevel(216));
            Assert.AreEqual(2, PeopleViews.StressLevel(217));
        }
    }
}
