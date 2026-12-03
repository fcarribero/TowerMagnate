using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class RooftopPlanTests
    {
        /// <summary>planRooftopProps over the roof spans of rooftop-plan.json.</summary>
        [Test]
        public void MatchesTypeScript()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "rooftop-plan.json")));
            var cases = (JArray)fixture["cases"]!;
            Assert.Greater(cases.Count, 20);
            foreach (var entry in cases)
            {
                var level = (int)entry["level"]!;
                var from = (int)entry["from"]!;
                var to = (int)entry["to"]!;
                var want = string.Join(";", entry["props"]!.Select(p => $"{p["kind"]}@{p["column"]}x{p["widthTiles"]}"));
                var got = string.Join(";", RooftopPlan.Props(level, from, to).Select(p => $"{p.Kind}@{p.Column}x{p.WidthTiles}"));
                Assert.AreEqual(want, got, $"{entry["tower"]} level {level} {from}-{to}");
            }
        }
    }
}
