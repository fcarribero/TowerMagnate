using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class InsideMotionTests
    {
        [Test]
        public void MatchesTheTypeScriptLooks()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "inside-motion.json")));
            var times = fixture["times"]!.ToObject<double[]>()!;
            var looks = (JArray)fixture["looks"]!;
            Assert.AreEqual(5000, looks.Count);
            var compared = 0;
            foreach (var entry in looks)
            {
                var id = (uint)entry["id"]!;
                var from = (int)entry["from"]!;
                var width = (int)entry["width"]!;
                var personWidth = (double)entry["personWidth"]!;
                var xs = entry["x"]!.ToObject<double[]>()!;
                var flags = entry["flags"]!.ToObject<int[]>()!;
                for (var index = 0; index < times.Length; index++)
                {
                    var look = InsideMotion.Look(id, from, width, times[index], personWidth);
                    var label = "p" + id + " in " + from + "+" + width + " width " + personWidth + " at " + times[index] + " ms";
                    Assert.AreEqual(xs[index], look.X, 1e-6, label + " x");
                    Assert.AreEqual((flags[index] & 1) != 0, look.FacingLeft, label + " facing");
                    Assert.AreEqual((flags[index] & 2) != 0, look.Walking, label + " walking");
                    compared++;
                }
            }
            Assert.AreEqual(200_000, compared);
        }
    }
}
