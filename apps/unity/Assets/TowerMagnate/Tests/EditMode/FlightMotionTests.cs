using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class FlightMotionTests
    {
        [Test]
        public void MatchesTheTypeScriptPoses()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "flight-motion.json")));
            var poses = (JArray)fixture["poses"]!;
            Assert.Greater(poses.Count, 0);
            foreach (var entry in poses)
            {
                var span = entry["span"]!;
                var flight = new FlightSpan((int)span["x"]!, (int)span["width"]!, (int)span["lowerIndex"]!, (string)span["kind"]! == "escalator");
                var up = (bool)entry["up"]!;
                var progress = (double)entry["progress"]!;
                var pose = FlightMotion.Pose(flight, up, progress);
                var label = span["kind"] + " at " + span["x"] + (up ? " up " : " down ") + progress;
                Assert.AreEqual((double)entry["x"]!, pose.X, 1e-12, label + " x");
                Assert.AreEqual((double)entry["position"]!, pose.Position, 1e-12, label + " position");
                Assert.AreEqual((string)entry["facing"]! == "left", pose.FacingLeft, label + " facing");
            }
        }

        [Test]
        public void FindSpanLooksBelowWhenGoingDownAndAllowsAColumnEitherSide()
        {
            var stairs = new FlightSpan(40, 4, 12, false);
            var spans = new Dictionary<int, FlightSpan[]> { [12] = new[] { stairs } };
            Assert.AreEqual(stairs, FlightMotion.FindSpan(spans, 12, true, 39));
            Assert.AreEqual(stairs, FlightMotion.FindSpan(spans, 12, true, 44));
            Assert.IsNull(FlightMotion.FindSpan(spans, 12, true, 45));
            Assert.IsNull(FlightMotion.FindSpan(spans, 12, true, 38));
            Assert.AreEqual(stairs, FlightMotion.FindSpan(spans, 13, false, 42));
            Assert.IsNull(FlightMotion.FindSpan(spans, 13, true, 42));
        }
    }
}
