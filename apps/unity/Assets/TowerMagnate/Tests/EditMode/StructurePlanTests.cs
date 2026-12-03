using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class StructurePlanTests
    {
        static readonly string[] PlanNames = { "hundred-floor", "every-unit", "vertical-slice" };

        public static IEnumerable<string> Plans => PlanNames;

        static readonly JObject Fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "structure-plan.json")));

        static IEnumerable<int> AllLevels()
        {
            for (var level = WorldMap.LowestLevel; level <= WorldMap.HighestLevel; level++)
            {
                if (level != 0) yield return level;
            }
        }

        /// <summary>A lookup by dense index over a fixture object keyed by level number.</summary>
        static Func<int, string?> ByIndex(JToken rows) => index =>
        {
            var level = WorldMap.LevelOfIndex(index);
            return (string?)rows[level.ToString()];
        };

        [TestCaseSource(nameof(Plans))]
        public void MatchesTheTypeScriptPlanFor(string name)
        {
            var plan = Fixture["plans"]![name]!;
            var lobby = plan["mainLobbyHeight"]!;
            var source = new StructureSource
            {
                Row = ByIndex(plan["rows"]!),
                Covered = ByIndex(plan["covered"]!),
                MainLobbyHeight = lobby.Type == JTokenType.Null ? (int?)null : (int)lobby,
            };
            foreach (var level in AllLevels())
            {
                var want = (JArray)plan["pieces"]![level.ToString()]!;
                var got = StructurePlan.PlanRow(level, source);
                Assert.AreEqual(want.Count, got.Count, name + " level " + level + " piece count");
                for (var i = 0; i < want.Count; i++)
                {
                    var context = name + " level " + level + " piece " + i;
                    Assert.AreEqual((string)want[i]["subject"]!, got[i].Subject, context);
                    Assert.AreEqual((int)want[i]["x"]!, got[i].X, context + " x");
                    Assert.AreEqual((int)want[i]["y"]!, got[i].Y, context + " y");
                    Assert.AreEqual((int?)want[i]["width"], got[i].Width, context + " width");
                    Assert.AreEqual((bool?)want[i]["anchorBottom"] ?? false, got[i].AnchorBottom, context + " anchorBottom");
                }
            }
        }

        [Test]
        public void LevelsAffectedByMatchesTypeScript()
        {
            foreach (var level in AllLevels())
            {
                var want = ((JArray)Fixture["affected"]![level.ToString()]!).Select(t => (int)t).ToArray();
                CollectionAssert.AreEqual(want, StructurePlan.LevelsAffectedBy(level), "level " + level);
            }
        }

        [Test]
        public void LayoutConstantsMatchTheEngine()
        {
            var layout = Balance.TowerLayout;
            Assert.AreEqual(layout.MainLobbyFloor, StructurePlan.MainLobbyLevel);
            Assert.AreEqual(-layout.SubwayTunnelBasement, StructurePlan.SubwayLevel);
            CollectionAssert.AreEqual(layout.SkyLobbyFloors.Select(level => (int)level).ToArray(), StructurePlan.SkyLobbyLevels);
            Assert.AreEqual(layout.SiteWidthCells, Metrics.TowerWidthTiles);
        }

        [Test]
        public void SoilSubjectRunsFromOneToNine()
        {
            Assert.AreEqual("soil-1", StructurePlan.SoilSubject(-1));
            Assert.AreEqual("soil-9", StructurePlan.SoilSubject(-9));
            Assert.AreEqual("soil-9", StructurePlan.SoilSubject(-10));
        }

        [Test]
        public void RowLookupUsesTheDenseIndex()
        {
            var rows = ByIndex(Fixture["plans"]!["hundred-floor"]!["rows"]!);
            var asked = new List<int>();
            var source = new StructureSource
            {
                Row = index =>
                {
                    asked.Add(index);
                    return rows(index);
                },
                MainLobbyHeight = 1,
            };

            StructurePlan.PlanRow(-1, source);
            CollectionAssert.Contains(asked, 9, "level -1 reads its own row at index 9");
            CollectionAssert.IsSubsetOf(asked, new[] { 9, 10 });

            asked.Clear();
            StructurePlan.PlanRow(1, source);
            CollectionAssert.Contains(asked, 10, "level 1 reads its own row at index 10");
            CollectionAssert.Contains(asked, 11, "level 1 reads the row above it at index 11, which is level 2");
            CollectionAssert.IsSubsetOf(asked, new[] { 10, 11 });

            asked.Clear();
            StructurePlan.PlanRow(104, source);
            CollectionAssert.Contains(asked, 113, "level 104 reads its own row at index 113");
            CollectionAssert.IsSubsetOf(asked, new[] { 113 }, "nothing is read above the top level");
        }
    }
}
