using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class CarViewsTests
    {
        static readonly JObject Fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "car-views.json")));

        static TowerState StateOf(string name, out JToken fixture)
        {
            fixture = Fixture["states"]![name]!;
            var state = MorningStates.At(name, (double)fixture["step"]!);
            Assert.AreEqual((double)fixture["step"]!, state.Step, "the C# engine reached another step");
            Assert.AreEqual((string)fixture["hash"]!, EngineApi.HashState(state), "the C# engine reached another state");
            return state;
        }

        [TestCase("hundred-floor")]
        [TestCase("vertical-slice")]
        public void MatchesTypeScriptFor(string name)
        {
            var state = StateOf(name, out var fixture);

            var shafts = state.Shafts.Values.Select(CarViews.ShaftOf).ToArray();
            var expectedShafts = (JArray)fixture["shafts"]!;
            Assert.AreEqual(expectedShafts.Count, shafts.Length, "shaft count");
            for (var i = 0; i < shafts.Length; i++)
            {
                var want = expectedShafts[i];
                var got = shafts[i];
                var label = (string)want["id"]!;
                Assert.AreEqual(label, got.Id);
                Assert.AreEqual((string)want["type"]!, ElevatorPlan.TypeName(got.Type), label + " type");
                Assert.AreEqual((int)want["x"]!, got.X, label + " x");
                Assert.AreEqual((int)want["bottom"]!, got.Bottom, label + " bottom");
                Assert.AreEqual((int)want["top"]!, got.Top, label + " top");
                CollectionAssert.AreEqual(want["stops"]!.Select(stop => (int)stop).ToArray(), got.Stops, label + " stops");
            }

            var cars = CarViews.Collect(state);
            var expected = (JArray)fixture["cars"]!;
            Assert.Greater(expected.Count, 0, "the fixture has cars");
            Assert.AreEqual(expected.Count, cars.Count, "car count");
            for (var i = 0; i < cars.Count; i++)
            {
                var want = expected[i];
                var got = cars[i];
                var label = (string)want["shaftId"]! + "/" + (int)want["index"]!;
                Assert.AreEqual((string)want["shaftId"]!, got.ShaftId, label);
                Assert.AreEqual((int)want["index"]!, got.Index, label + " index");
                Assert.AreEqual((int)want["position"]!, got.Position, label + " position");
                Assert.AreEqual((int)want["load"]!, got.Load, label + " load");
                // The web view never opens the doors; the client reads them from the car's phase.
                Assert.AreEqual("closed", (string)want["doors"]!, label + " doors");
                var shaft = state.Shafts[got.ShaftId]!;
                Assert.AreEqual(CarViews.DoorsOpenIn(shaft.Cars[got.Index].Phase), got.DoorsOpen, label + " doors open");
                Assert.AreEqual((int)shaft.X, got.X, label + " x");
                Assert.AreEqual(ElevatorPlan.TypeOf(shaft.Type), got.Type, label + " type");
                Assert.AreEqual((uint)int.Parse(got.ShaftId.Substring(1)) * 16 + (uint)got.Index, got.Key, label + " key");
            }
            if (name == "vertical-slice") Assert.Greater(cars.Sum(car => car.Load), 0, "someone rides");
        }

        [Test]
        public void DoorsAreOpenWhileDwellingAndClosing()
        {
            Assert.IsTrue(CarViews.DoorsOpenIn("dwelling"));
            Assert.IsTrue(CarViews.DoorsOpenIn("closing"));
            Assert.IsFalse(CarViews.DoorsOpenIn("opening"));
            Assert.IsFalse(CarViews.DoorsOpenIn("moving"));
            Assert.IsFalse(CarViews.DoorsOpenIn("idle"));
        }
    }
}
