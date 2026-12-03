using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LayoutBuilderTests
    {
        static readonly string[] StateNames =
        {
            "hundred-floor", "vertical-slice", "ten-floor-office", "every-unit", "event-showcase", "vip-wedding", "bomb-search",
        };

        static readonly string[] Categories =
        {
            "structure", "transport", "offices-and-housing", "hotel", "commerce-and-entertainment", "services",
        };

        public static IEnumerable<string> States => StateNames;

        static TowerState LoadState(string name) =>
            EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));

        static JObject LoadFixture(string name) =>
            JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "layout-" + name + ".json")));

        static UnitVariant VariantOf(string name)
        {
            Assert.IsTrue(Enum.TryParse<UnitVariant>(name, true, out var variant), "unknown variant " + name);
            return variant;
        }

        [TestCaseSource(nameof(States))]
        public void MatchesTheTypeScriptSnapshotFor(string name)
        {
            var expected = LoadFixture(name);
            var layout = LayoutBuilder.Build(LoadState(name), 7, null);

            Assert.AreEqual(7, layout.Version);
            Assert.AreEqual(LayoutSnapshot.LevelCount, layout.Rows.Length);
            var builtLevels = ((JObject)expected["levels"]!).Properties().ToDictionary(p => int.Parse(p.Name), p => (string)p.Value!);
            for (var index = 0; index < layout.Rows.Length; index++)
            {
                var level = WorldMap.LevelOfIndex(index);
                if (builtLevels.TryGetValue(level, out var cells)) Assert.AreEqual(cells, layout.Rows[index]?.Cells, "row of level " + level);
                else Assert.IsNull(layout.Rows[index], "row of level " + level);
            }

            Assert.AreEqual((int?)expected["mainLobbyHeight"] ?? 0, layout.MainLobbyHeight);
            var sky = ((JObject)expected["skyLobbyHeights"]!).Properties().ToDictionary(p => int.Parse(p.Name), p => (int)p.Value!);
            for (var index = 0; index < layout.SkyLobbyHeights.Length; index++)
            {
                sky.TryGetValue(WorldMap.LevelOfIndex(index), out var height);
                Assert.AreEqual(height, layout.SkyLobbyHeights[index], "sky lobby height at index " + index);
            }

            var units = (JArray)expected["units"]!;
            Assert.AreEqual(units.Count, layout.Units.Length, "unit count");
            for (var i = 0; i < units.Count; i++)
            {
                var want = units[i];
                var got = layout.Units[i];
                var context = "unit " + (string)want["id"]!;
                Assert.AreEqual((string)want["id"]!, got.Id, context);
                Assert.AreEqual((string)want["type"]!, got.Type, context);
                Assert.AreEqual((int)want["x"]!, got.X, context + " x");
                Assert.AreEqual((int)want["level"]!, got.Level, context + " level");
                Assert.AreEqual((int)want["width"]!, got.Width, context + " width");
                Assert.AreEqual((int)want["height"]!, got.Height, context + " height");
                Assert.AreEqual(VariantOf((string)want["variant"]!), got.Variant, context + " variant");
                Assert.AreEqual((bool)want["occupied"]!, got.Occupied, context + " occupied");
                Assert.AreEqual((bool)want["inside"]!, got.Inside, context + " inside");
                var look = want["look"]!.Type == JTokenType.Null ? 0 : unchecked((int)(uint)want["look"]!);
                Assert.AreEqual(look, got.InteriorSeed, context + " seed");
                Assert.AreEqual(Array.IndexOf(Categories, (string)want["category"]!), got.Category, context + " category");
                Assert.AreEqual(got.Variant == UnitVariant.Sleeping, got.Sleeping, context);
                Assert.AreEqual(got.Variant == UnitVariant.Disconnected, got.Disconnected, context);
            }

            var sites = (JArray)expected["sites"]!;
            Assert.AreEqual(sites.Count, layout.Sites.Length, "site count");
            for (var i = 0; i < sites.Count; i++)
            {
                var want = sites[i];
                var got = layout.Sites[i];
                var context = "site " + (string)want["id"]!;
                Assert.AreEqual((string)want["id"]!, got.Id, context);
                Assert.AreEqual((string)want["type"]!, got.Type, context);
                Assert.AreEqual((int)want["x"]!, got.X, context + " x");
                Assert.AreEqual((int)want["level"]!, got.Level, context + " level");
                Assert.AreEqual((int)want["width"]!, got.Width, context + " width");
                Assert.AreEqual((int)want["height"]!, got.Height, context + " height");
                Assert.AreEqual(VariantOf((string)want["variant"]!), got.Variant, context + " variant");
                Assert.AreEqual((int)want["percent"]!, got.Percent, context + " percent");
            }

            var transports = (JArray)expected["transports"]!;
            Assert.AreEqual(transports.Count, layout.Transports.Length, "transport count");
            for (var i = 0; i < transports.Count; i++)
            {
                var want = transports[i];
                var got = layout.Transports[i];
                Assert.AreEqual((string)want["id"]!, got.Id);
                Assert.AreEqual((string)want["type"]! == "stairs" ? 0 : 1, got.Type, "transport " + got.Id);
                Assert.AreEqual((int)want["x"]!, got.X, "transport " + got.Id);
                Assert.AreEqual((int)want["level"]!, got.Level, "transport " + got.Id);
            }

            var shafts = (JArray)expected["shafts"]!;
            Assert.AreEqual(shafts.Count, layout.Shafts.Length, "shaft count");
            var shaftTypes = new[] { "standard", "service", "express" };
            for (var i = 0; i < shafts.Count; i++)
            {
                var want = shafts[i];
                var got = layout.Shafts[i];
                Assert.AreEqual((string)want["id"]!, got.Id);
                Assert.AreEqual(Array.IndexOf(shaftTypes, (string)want["type"]!), got.Type, "shaft " + got.Id);
                Assert.AreEqual((int)want["x"]!, got.X, "shaft " + got.Id);
                Assert.AreEqual((int)want["bottom"]!, got.Bottom, "shaft " + got.Id);
                Assert.AreEqual((int)want["top"]!, got.Top, "shaft " + got.Id);
                CollectionAssert.AreEqual(((JArray)want["stops"]!).Select(s => (int)s).ToArray(), got.Stops, "stops of shaft " + got.Id);
            }
        }

        [Test]
        public void LayoutVersionBumpsOnBuildAndNotOnStep()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = new SimHost(new SimHostOptions { Ticks = ticks, Log = log, InitialSpeed = 1 });
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var first = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.LayoutVersion > 0);
            var results = new ConcurrentQueue<CommandResult>();

            ticks.Advance(10);
            var stepped = reader.WaitFor(frame => frame.Step == 60);
            Assert.AreEqual(first.LayoutVersion, stepped.LayoutVersion, "stepping alone does not bump the version");

            host.Submit(new BuildLobbyCommand { Level = 1, X0 = 10, X1 = 40, Height = 1 }, results.Enqueue);
            HostReader.Until(() => !results.IsEmpty, "the lobby result");
            results.TryDequeue(out var lobby);
            Assert.IsTrue(lobby.Ok, lobby.Error);
            var built = reader.WaitFor(frame => frame.LayoutVersion > first.LayoutVersion);

            host.Submit(new BuildFloorCommand { Level = 5, X0 = 10, X1 = 40 }, results.Enqueue);
            HostReader.Until(() => !results.IsEmpty, "the rejected result");
            results.TryDequeue(out var rejected);
            Assert.IsFalse(rejected.Ok, "a floor with nothing under it is rejected");
            var after = reader.WaitFor(frame => frame.Sequence > built.Sequence);
            Assert.AreEqual(built.LayoutVersion, after.LayoutVersion, "a rejected command does not bump the version");
            CollectionAssert.IsEmpty(log.Errors);
        }

        static (TowerState State, LayoutSnapshot Layout) Baseline(string name)
        {
            var state = LoadState(name);
            return (state, LayoutBuilder.Build(state, 1, null));
        }

        [Test]
        public void UnitStateRefreshesAtMostOncePerGameMinute()
        {
            var (state, layout) = Baseline("vertical-slice");
            var tracker = new UnitStateTracker();
            var changed = new List<string>();
            tracker.Refresh(state, layout, changed);
            Assert.AreEqual(1, tracker.RefreshCount);
            tracker.Refresh(state, layout, changed);
            Assert.AreEqual(1, tracker.RefreshCount, "same step");

            var start = state.Step;
            for (var offset = 1; offset <= 60; offset++)
            {
                state.Step = start + offset;
                tracker.Refresh(state, layout, changed);
            }
            Assert.AreEqual(11, tracker.RefreshCount, "one at the start and one every 6 steps");

            var next = LayoutBuilder.Build(state, 2, null);
            tracker.Refresh(state, next, changed);
            Assert.AreEqual(12, tracker.RefreshCount, "a new layout version refreshes at once");
        }

        [Test]
        public void ChangedUnitsListsOnlyUnitsWhoseStateChanged()
        {
            var (state, layout) = Baseline("every-unit");
            var tracker = new UnitStateTracker();
            var changed = new List<string>();
            var first = tracker.Refresh(state, layout, changed);
            CollectionAssert.IsEmpty(changed, "a new layout is read whole, not as a list of changes");

            var vacant = layout.Units.First(unit => unit.Variant == UnitVariant.Empty);
            var site = layout.Sites[0];
            state.Step += 6;
            state.Units[vacant.Id].Lease = new Lease { Rent = 100 };
            state.Sites[site.Id].Points += 1e9;
            var second = tracker.Refresh(state, layout, changed);

            Assert.AreEqual(first + 1, second);
            CollectionAssert.AreEquivalent(new[] { vacant.Id, site.Id }, changed);
            var unit = tracker.Layout!.Units.Single(u => u.Id == vacant.Id);
            Assert.IsTrue(unit.Occupied);
            Assert.AreEqual(UnitVariant.Occupied, unit.Variant);
            Assert.AreEqual(100, tracker.Layout.Sites.Single(s => s.Id == site.Id).Percent);
            Assert.AreEqual(layout.Version, tracker.Layout.Version);

            changed.Clear();
            state.Step += 6;
            var third = tracker.Refresh(state, layout, changed);
            Assert.AreEqual(second, third, "nothing changed, so the version stays");
            CollectionAssert.IsEmpty(changed);
        }
    }
}
