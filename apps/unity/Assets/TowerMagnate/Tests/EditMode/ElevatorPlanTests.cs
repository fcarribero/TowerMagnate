using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ElevatorPlanTests
    {
        static readonly JObject Fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "elevator-plan.json")));

        static readonly string[] StateNames = { "hundred-floor", "vertical-slice" };

        static ShaftVisual ShaftOf(JToken shaft) => new ShaftVisual
        {
            Id = (string)shaft["id"]!,
            Type = ElevatorPlan.TypeOf((string)shaft["type"]!),
            X = (int)shaft["x"]!,
            Bottom = (int)shaft["bottom"]!,
            Top = (int)shaft["top"]!,
            Stops = shaft["stops"]!.Select(stop => (int)stop).ToArray(),
        };

        /// <summary>A fixture object keyed by level number as rows by dense index.</summary>
        static StructureRow?[] RowsOf(JToken levels)
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            foreach (var entry in (JObject)levels) rows[WorldMap.LevelIndex(int.Parse(entry.Key))] = new StructureRow((string)entry.Value!);
            return rows;
        }

        static void AssertPieces(JToken want, System.Collections.Generic.List<ShaftPiece> got, string context)
        {
            var expected = (JArray)want;
            Assert.AreEqual(expected.Count, got.Count, context + " piece count");
            for (var i = 0; i < expected.Count; i++)
            {
                var label = context + " piece " + i;
                Assert.AreEqual((string)expected[i]["sprite"]!, got[i].Sprite, label);
                Assert.AreEqual((int)expected[i]["index"]!, got[i].Index, label + " index");
                Assert.AreEqual((int)expected[i]["x"]!, got[i].X, label + " x");
                Assert.AreEqual((int)expected[i]["y"]!, got[i].Y, label + " y");
            }
        }

        [TestCase("isBackedLevel")]
        [TestCase("backdropKey")]
        [TestCase("shaftWidthPixels")]
        [TestCase("planShaft")]
        [TestCase("carSize")]
        [TestCase("carOrigin")]
        [TestCase("carInRange")]
        [TestCase("doorOpeningOf")]
        [TestCase("doorLeafWidth")]
        [TestCase("stepOpenness")]
        [TestCase("riderSlotCount")]
        [TestCase("riderPlace")]
        public void MatchesTypeScript(string function)
        {
            var checks = 0;
            switch (function)
            {
                case "isBackedLevel":
                case "backdropKey":
                case "planShaft":
                case "carOrigin":
                    foreach (var name in StateNames) checks += CheckState(function, name);
                    break;
                case "carInRange":
                    foreach (var sample in Fixture["carInRange"]!)
                    {
                        var position = (double)sample["position"]!;
                        Assert.AreEqual((bool)sample["result"]!, ElevatorPlan.CarInRange(position, (int)sample["lowest"]!, (int)sample["highest"]!), "position " + position);
                        checks++;
                    }
                    break;
                case "stepOpenness":
                    foreach (var sample in Fixture["stepOpenness"]!)
                    {
                        var got = ElevatorPlan.StepOpenness((double)sample["openness"]!, (bool)sample["open"]!, (double)sample["amount"]!);
                        Assert.AreEqual((double)sample["result"]!, got, 1e-12, sample.ToString());
                        checks++;
                    }
                    break;
                default:
                    foreach (var entry in Fixture["types"]!) checks += CheckType(function, entry);
                    break;
            }
            Assert.Greater(checks, 0, "the fixture has cases for " + function);
        }

        static int CheckType(string function, JToken entry)
        {
            var type = ElevatorPlan.TypeOf((string)entry["type"]!);
            var label = (string)entry["type"]! + " " + function;
            switch (function)
            {
                case "shaftWidthPixels":
                    Assert.AreEqual((int)entry["shaftWidthPixels"]!, ElevatorPlan.ShaftWidthPixels(type), label);
                    return 1;
                case "carSize":
                    Assert.AreEqual(((int)entry["carSize"]!["width"]!, (int)entry["carSize"]!["height"]!), ElevatorPlan.CarSize(type), label);
                    return 1;
                case "doorOpeningOf":
                    var opening = entry["doorOpening"]!;
                    Assert.AreEqual(
                        ((int)opening["left"]!, (int)opening["top"]!, (int)opening["width"]!, (int)opening["height"]!),
                        ElevatorPlan.DoorOpeningOf(ElevatorPlan.CarSize(type)),
                        label);
                    return 1;
                case "riderSlotCount":
                    Assert.AreEqual((int)entry["riderSlotCount"]!, ElevatorPlan.RiderSlotCount(type), label);
                    return 1;
                case "doorLeafWidth":
                    var openness = Fixture["openness"]!.Select(value => (double)value).ToArray();
                    var widths = entry["doorLeafWidth"]!.Select(value => (int)value).ToArray();
                    for (var i = 0; i < openness.Length; i++) Assert.AreEqual(widths[i], ElevatorPlan.DoorLeafWidth(type, openness[i]), label + " at " + openness[i]);
                    return openness.Length;
                case "riderPlace":
                    var places = (JArray)entry["riderPlace"]!;
                    for (var n = 0; n < places.Count; n++) Assert.AreEqual(((int)places[n]["x"]!, (int)places[n]["y"]!), ElevatorPlan.RiderPlace(type, n), label + " rider " + n);
                    return places.Count;
                default:
                    throw new ArgumentException(function);
            }
        }

        static int CheckState(string function, string name)
        {
            var state = Fixture["states"]![name]!;
            var rows = RowsOf(state["levels"]!);
            var sparseRows = RowsOf(state["sparse"]!["levels"]!);
            var sparse = (JArray)state["sparse"]!["shafts"]!;
            var checks = 0;
            var index = 0;
            foreach (var entry in state["shafts"]!)
            {
                var shaft = ShaftOf(entry["shaft"]!);
                var label = name + " " + shaft.Id + " " + function;
                switch (function)
                {
                    case "isBackedLevel":
                        var backed = entry["backed"]!.Select(value => (bool)value).ToArray();
                        for (var i = 0; i < backed.Length; i++)
                        {
                            var level = WorldMap.LevelOfIndex(WorldMap.LevelIndex(shaft.Bottom) + i);
                            Assert.AreEqual(backed[i], ElevatorPlan.IsBackedLevel(shaft, level, rows), label + " level " + level);
                            checks++;
                        }
                        break;
                    case "backdropKey":
                        Assert.AreEqual((string)entry["backdropKey"]!, ElevatorPlan.BackdropKey(shaft, rows), label);
                        Assert.AreEqual((string)sparse[index]["backdropKey"]!, ElevatorPlan.BackdropKey(shaft, sparseRows), label + " sparse");
                        checks += 2;
                        break;
                    case "planShaft":
                        AssertPieces(entry["pieces"]!, ElevatorPlan.PlanShaft(shaft, rows), label);
                        AssertPieces(sparse[index]["pieces"]!, ElevatorPlan.PlanShaft(shaft, sparseRows), label + " sparse");
                        checks += 2;
                        break;
                    case "carOrigin":
                        foreach (var origin in entry["origins"]!)
                        {
                            var position = (double)origin["position"]!;
                            Assert.AreEqual(((int)origin["x"]!, (int)origin["y"]!), ElevatorPlan.CarOrigin(shaft, position), label + " at " + position);
                            checks++;
                        }
                        break;
                }
                index++;
            }
            return checks;
        }

        [Test]
        public void SparseRowsCoverBrickAndSeeThroughBodies()
        {
            // Guards the fixture: every body kind the plan can pick shows up somewhere.
            var sprites = StateNames.SelectMany(name => Fixture["states"]![name]!["sparse"]!["shafts"]!)
                .SelectMany(shaft => shaft["pieces"]!)
                .Select(piece => ((string)piece["sprite"]!).Split('/').Last())
                .Distinct()
                .ToArray();
            CollectionAssert.IsSubsetOf(new[] { "brick", "body", "body-open", "landing", "top", "bottom" }, sprites);
        }
    }
}
