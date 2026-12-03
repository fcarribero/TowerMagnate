using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class HeatOverlayTests
    {
        static readonly string[] StateNames = { "every-unit", "ten-floor-office", "bomb-search" };

        public static string[] States => StateNames;

        static JObject? fixture;

        static JObject Fixture => fixture ??= JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "heat-view.json")));

        [TestCaseSource(nameof(States))]
        public void MatchesTheHeatViewOfTheHostForThe(string name)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            var grid = new byte[HeatOverlay.GridLength];
            var lit = 0;
            foreach (var (kind, code) in new[] { ("noise", HeatOverlay.Noise), ("dirt", HeatOverlay.Dirt) })
            {
                // Bytes left from the other map must be overwritten.
                for (var i = 0; i < grid.Length; i++) grid[i] = 77;
                HeatOverlay.Build(state, code, grid);
                var view = (JObject)Fixture[name]![kind]!;
                Assert.AreEqual(kind == "noise" ? 20 : 5, (int)view["max"]!, kind + " max");
                var levels = ((JObject)view["levels"]!).Properties().ToDictionary(p => int.Parse(p.Name), p => ((JArray)p.Value).Select(v => (int)v).ToArray());
                for (var index = 0; index < LayoutSnapshot.LevelCount; index++)
                {
                    var level = WorldMap.LevelOfIndex(index);
                    levels.TryGetValue(level, out var row);
                    for (var column = 0; column < WorldMap.Columns; column++)
                    {
                        var want = row != null && column < row.Length ? row[column] : 0;
                        var got = grid[index * WorldMap.Columns + column];
                        Assert.AreEqual(want, got, name + " " + kind + " level " + level + " column " + column);
                        if (want > 1) lit++;
                    }
                }
            }
            Assert.Greater(lit, 0, name + " has some heat");
        }

        [Test]
        public void OffClearsTheGrid()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-every-unit.json")));
            var grid = new byte[HeatOverlay.GridLength];
            for (var i = 0; i < grid.Length; i++) grid[i] = 9;
            HeatOverlay.Build(state, HeatOverlay.Off, grid);
            Assert.IsTrue(grid.All(b => b == 0));
        }

        [Test]
        public void BandsAndColorsFollowTheWebRamp()
        {
            Assert.AreEqual(0, HeatOverlay.BandOf(0));
            Assert.AreEqual(1, HeatOverlay.BandOf(1));
            Assert.AreEqual(16, HeatOverlay.BandOf(255));
            Assert.AreEqual(0x7ec850u, HeatOverlay.HeatColor(1), "green for no heat");
            Assert.AreEqual(0xb0353au, HeatOverlay.HeatColor(16), "red for full");
        }
    }
}
