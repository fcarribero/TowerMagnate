using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LobbyPlanTests
    {
        static string Plain(JToken props) => string.Join(";", props.Select(p => $"{p["kind"]}@{p["column"]}x{p["widthTiles"]}"));

        /// <summary>planLobbyProps and planLobbyPictures over the lobby runs of lobby-plan.json, with the options structurePlan passes.</summary>
        [Test]
        public void MatchesTypeScript()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "lobby-plan.json")));
            var cases = (JArray)fixture["cases"]!;
            Assert.Greater(cases.Count, 30);
            foreach (var entry in cases)
            {
                var level = (int)entry["level"]!;
                var from = (int)entry["from"]!;
                var to = (int)entry["to"]!;
                var margin = (int?)entry["endMargin"] ?? LobbyPlan.DefaultEndMarginTiles;
                var kinds = (bool)entry["sky"]! ? LobbyPlan.SkyKinds : null;
                var context = $"{entry["tower"]} level {level} {from}-{to}";
                var props = LobbyPlan.Props(level, from, to, margin, kinds);
                Assert.AreEqual(Plain(entry["props"]!), string.Join(";", props.Select(p => $"{p.Kind}@{p.Column}x{p.WidthTiles}")), context + " props");
                var pictures = LobbyPlan.Pictures(level, from, to, margin);
                Assert.AreEqual(Plain(entry["pictures"]!), string.Join(";", pictures.Select(p => $"{p.Kind}@{p.Column}x{p.WidthTiles}")), context + " pictures");
            }
            Assert.AreEqual(3, LobbyPlan.MainLobbyEndMarginTiles);
        }
    }
}
