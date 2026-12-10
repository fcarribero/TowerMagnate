using System;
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
    /// <summary>Port of apps/web/src/render/eventPlan.test.ts, the event-plan fixtures, the effect records and the transient pool.</summary>
    public sealed class EventPlanTests
    {
        const int Tile = Metrics.TileWidth;

        static FireSpanView Span(int level, int x0, int x1, bool isOut = false) => new FireSpanView(level, x0, x1, isOut);

        static FireSpan EngineSpan(int level, int x0, int x1) => new FireSpan { Level = level, X0 = x0, X1 = x1, Out = false };

        static List<EffectDrawing> Fire(params FireSpanView[] spans)
        {
            var drawings = new List<EffectDrawing>();
            EventPlan.PlanFire(spans, drawings);
            return drawings;
        }

        static void ExpectKnownSprites(IEnumerable<string> ids)
        {
            foreach (var id in ids) Assert.IsFalse(TestCatalog.Instance.Find(id).IsNone, id + " is not in the atlas");
        }

        static UnitVisual Unit(string id, string type, int x, int level, UnitVariant variant)
        {
            var definition = Balance.UnitCatalog[type];
            var floors = definition.Height is FixedHeight fixedHeight ? (int)fixedHeight.Floors : 1;
            return new UnitVisual { Id = id, Type = type, X = x, Level = level, Width = (int)definition.Width, Height = floors, Variant = variant };
        }

        // fire

        [Test]
        public void ReadsSpansFromTheDecisionAndTheDisasterView()
        {
            var events = new List<EventView>
            {
                new EventView { Kind = "decision", Id = "e1", Decision = "fire", DeadlineStep = 9, Options = new List<string> { "burn" }, Spans = new List<FireSpan> { EngineSpan(5, 3, 4) } },
                new EventView { Kind = "disaster", Id = "e2", Disaster = "fire", Cells = new List<CellRange>(), Spans = new List<FireSpan> { EngineSpan(6, 1, 1) } },
                new EventView { Kind = "disaster", Id = "e3", Disaster = "bomb", Cells = new List<CellRange>() },
            };
            var spans = new List<FireSpanView>();
            EventPlan.FireSpansOf(events, spans);
            Assert.AreEqual(new[] { Span(5, 3, 4), Span(6, 1, 1) }, spans.ToArray());
        }

        [Test]
        public void DrawsAFlameOnEveryColumnOfASpanAndAFrontOnEachSide()
        {
            var drawings = Fire(Span(5, 10, 12));
            Assert.AreEqual(new[] { 10, 11, 12 }.Select(c => c * Tile), drawings.Where(d => d.Key.StartsWith("flame:")).Select(d => d.X));
            Assert.AreEqual(new[] { 9, 13 }.Select(c => c * Tile), drawings.Where(d => d.Key.StartsWith("front:")).Select(d => d.X));
        }

        [Test]
        public void DrawsOneMoreFlameForEveryColumnTheSpanGrows()
        {
            Assert.AreEqual(3, Fire(Span(5, 10, 12)).Count(d => d.Key.StartsWith("flame:")));
            Assert.AreEqual(4, Fire(Span(5, 10, 13)).Count(d => d.Key.StartsWith("flame:")));
        }

        [Test]
        public void DrawsNoFrontPastTheEdgesOfTheTower()
        {
            Assert.AreEqual(0, Fire(Span(5, 0, 374)).Count(d => d.Key.StartsWith("front:")));
        }

        [Test]
        public void DrawsSmokeInsteadOfFlamesOnceASpanIsOut()
        {
            Assert.AreEqual(new[] { "smoke:5:10", "smoke:5:11" }, Fire(Span(5, 10, 11, true)).Select(d => d.Key));
        }

        [Test]
        public void DrawsNothingWhenNoSpanIsLeft()
        {
            Assert.IsEmpty(Fire());
        }

        [Test]
        public void UsesSpritesThatAreInTheAtlas()
        {
            ExpectKnownSprites(Fire(Span(5, 1, 2), Span(6, 1, 2, true)).SelectMany(d => d.Frames));
        }

        [Test]
        public void CyclesFramesWithTimeAndOffsetsNeighbours()
        {
            var drawings = Fire(Span(5, 10, 11));
            var first = drawings[0];
            var second = drawings[1];
            Assert.AreNotEqual(EventPlan.FrameAt(first, 0), EventPlan.FrameAt(second, 0));
            Assert.AreNotEqual(EventPlan.FrameAt(first, 0), EventPlan.FrameAt(first, first.FrameMs));
        }

        // infestation

        [Test]
        public void PutsRoachesOnlyOnInfestedRooms()
        {
            var units = new[]
            {
                Unit("u1", "single-room", 4, 3, UnitVariant.Infested),
                Unit("u2", "single-room", 8, 3, UnitVariant.Dirty),
            };
            var drawings = new List<EffectDrawing>();
            EventPlan.PlanRoaches(units, drawings);
            Assert.AreEqual(3, drawings.Count);
            Assert.AreEqual(new[] { "u1" }, drawings.Select(d => d.Key.Split(':')[1]).Distinct());
            Assert.IsTrue(drawings.All(d => d.Level == 3));
            ExpectKnownSprites(drawings.SelectMany(d => d.Frames));
        }

        // wedding

        [Test]
        public void IsOnlyThereWhileTheEventViewIs()
        {
            Assert.IsNull(EventPlan.WeddingOf(new List<EventView>()));
            var wedding = EventPlan.WeddingOf(new List<EventView> { new EventView { Kind = "wedding", Cathedral = "u7", Guests = new List<string> { "p1", "p2" } } });
            Assert.IsNotNull(wedding);
            Assert.AreEqual("u7", wedding!.Value.Cathedral);
            CollectionAssert.AreEquivalent(new[] { "p1", "p2" }, wedding.Value.Guests);
        }

        [Test]
        public void HangsTheBellOverTheCathedral()
        {
            var drawings = new List<EffectDrawing>();
            EventPlan.PlanCathedral("u7", new[] { Unit("u7", "cathedral", 20, 2, UnitVariant.Occupied) }, drawings);
            var bell = drawings.Single();
            Assert.AreEqual("bell:u7", bell.Key);
            Assert.GreaterOrEqual(bell.X, 20 * Tile);
            ExpectKnownSprites(bell.Frames);
        }

        [Test]
        public void DrawsNothingWhenTheCathedralIsUnknown()
        {
            var drawings = new List<EffectDrawing>();
            EventPlan.PlanCathedral("u7", Array.Empty<UnitVisual>(), drawings);
            Assert.IsEmpty(drawings);
        }

        // transient effects

        static DisasterEvent Bomb(params CellRange[] cells) => new DisasterEvent { Step = 3, Kind = "bomb", Cells = cells.ToList() };

        static NewsEvent News(string key, double step) => new NewsEvent { Step = step, Key = key };

        static CellRange Cells(int level, int x0, int x1) => new CellRange { Level = level, X0 = x0, X1 = x1 };

        [Test]
        public void StartsABlastForTheBombDisasterWithRuinedCells()
        {
            var effects = new TransientEffects();
            var bomb = Bomb(Cells(-9, 0, 7), Cells(3, 20, 23));
            Assert.AreEqual(TransientKind.Blast, effects.Receive(bomb, 0, null));
            Assert.AreEqual(1, effects.Count);
            // The blast carries the event's cells: it draws what planBlast draws over them.
            var placed = new List<SpritePlacement>();
            effects.Place(0, 10, placed);
            var expected = new List<SpritePlacement>();
            EventPlan.PlanBlast(bomb.Cells, 0, expected);
            Assert.AreEqual(new[] { "blast:-9:0", "blast:-9:4", "blast:3:20" }, placed.Select(p => p.Key));
            Assert.AreEqual(expected.Select(p => (p.Key, p.X, p.Y, p.Sprite)), placed.Select(p => (p.Key, p.X, p.Y, p.Sprite)));
        }

        [Test]
        public void EventsOfAnOlderTowerStartNothing()
        {
            var effects = new TransientEffects();
            Assert.IsTrue(effects.StartTower(0));
            Assert.AreEqual(TransientKind.Blast, effects.Receive(Bomb(Cells(2, 0, 3)), 0, 0, null));
            Assert.AreEqual(1, effects.Count);

            // The new tower's first frame ends the old tower's effects.
            Assert.IsTrue(effects.StartTower(1));
            Assert.AreEqual(0, effects.Count);
            Assert.IsFalse(effects.StartTower(1), "the same tower again changes nothing");
            Assert.IsFalse(effects.StartTower(0), "an older tower changes nothing");

            // Events the old tower raised before the Replace, drained after that frame.
            Assert.IsNull(effects.Receive(Bomb(Cells(2, 0, 3)), 0, 10, null));
            Assert.IsNull(effects.Receive(News("news.fireHelicopter", 4), 0, 10, null));
            Assert.IsNull(effects.Receive(News("news.santa", 10), 0, 10, null));
            Assert.AreEqual(0, effects.Count);

            // The new tower's own events play.
            Assert.AreEqual(TransientKind.Santa, effects.Receive(News("news.santa", 10), 1, 10, null));
            // An event of a newer tower than the last frame ends the effects of the one before.
            Assert.AreEqual(TransientKind.Blast, effects.Receive(Bomb(Cells(2, 0, 3)), 2, 20, null));
            Assert.AreEqual(2, effects.Epoch);
            Assert.AreEqual(1, effects.Count);
            // A new tower forgets the Santa step seen on the one before.
            Assert.AreEqual(TransientKind.Santa, effects.Receive(News("news.santa", 10), 2, 20, null));
        }

        [Test]
        public void IgnoresADisasterWithNoCellsAndAFireDisaster()
        {
            var effects = new TransientEffects();
            Assert.IsNull(effects.Receive(Bomb(), 0, null));
            Assert.IsNull(effects.Receive(new DisasterEvent { Step = 3, Kind = "fire", Cells = new List<CellRange> { Cells(-9, 0, 7) } }, 0, null));
            Assert.AreEqual(0, effects.Count);
        }

        [Test]
        public void StartsTheHelicopterWhenItClosesAFire()
        {
            Assert.AreEqual(TransientKind.Helicopter, new TransientEffects().Receive(News("news.fireHelicopter", 4), 0, null));
            Assert.IsNull(new TransientEffects().Receive(News("news.fireOut", 4), 0, null));
        }

        [Test]
        public void StartsPapaNoelOncePerNoticeStep()
        {
            var effects = new TransientEffects();
            Assert.AreEqual(TransientKind.Santa, effects.Receive(News("news.santa", 10), 0, null));
            Assert.IsNull(effects.Receive(News("news.santa", 10), 0, null));
            Assert.AreEqual(TransientKind.Santa, effects.Receive(News("news.santa", 99), 0, null));
        }

        [Test]
        public void TransientEffectsPoolDoesNotAllocate()
        {
            var effects = new TransientEffects();
            var bomb = Bomb(Cells(-9, 0, 7));
            var placements = new List<SpritePlacement>(4096);
            void Run(double now)
            {
                for (var index = 0; index < 100; index++) effects.Receive(bomb, now + index, null);
                placements.Clear();
                effects.Place(now + 100, 10, placements);
            }

            Run(0);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Run(1000);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated, "bytes allocated by 100 blasts after warm-up");
            Assert.AreEqual(TransientEffects.Capacity, effects.Count, "the pool keeps its 64 entries");
            Assert.AreEqual(TransientEffects.Capacity * 2, placements.Count, "two sprites per blast of eight columns");
        }

        [Test]
        public void FullPoolOverwritesTheOldestEffect()
        {
            var effects = new TransientEffects();
            for (var index = 1; index <= TransientEffects.Capacity + 1; index++) effects.Receive(Bomb(Cells(index, 0, 3)), index, null);
            var placements = new List<SpritePlacement>();
            effects.Place(100, 10, placements);
            var levels = placements.Select(p => p.Level).ToList();
            Assert.AreEqual(TransientEffects.Capacity, levels.Count);
            CollectionAssert.DoesNotContain(levels, 1, "the first blast is gone");
            CollectionAssert.Contains(levels, TransientEffects.Capacity + 1, "the 65th blast is drawn");
        }

        // blast

        [Test]
        public void CoversEachRangeWithASpriteEveryFourColumns()
        {
            var placements = new List<SpritePlacement>();
            EventPlan.PlanBlast(new[] { Cells(-9, 0, 7) }, 0, placements);
            Assert.AreEqual(new[] { 0, 4 * Tile }, placements.Select(p => p.X));
            Assert.IsTrue(placements.All(p => p.Level == -9 && !p.Sky));
            ExpectKnownSprites(placements.Select(p => p.Sprite));
        }

        [Test]
        public void StepsThroughTheFramesAndEnds()
        {
            var cells = new[] { Cells(-9, 0, 7) };
            List<SpritePlacement> At(double elapsed)
            {
                var into = new List<SpritePlacement>();
                EventPlan.PlanBlast(cells, elapsed, into);
                return into;
            }

            Assert.AreNotEqual(At(0)[0].Sprite, At(EventPlan.BlastMs - 1)[0].Sprite);
            Assert.IsEmpty(At(EventPlan.BlastMs));
        }

        // helicopter

        static WaterTarget Target() => EventPlan.WaterTargetOf(new[] { Span(5, 100, 107), Span(8, 100, 103) })!.Value;

        static List<SpritePlacement> Helicopter(double elapsed, WaterTarget? target)
        {
            var into = new List<SpritePlacement>();
            EventPlan.PlanHelicopter(elapsed, target, 10, into);
            return into;
        }

        [Test]
        public void AimsAtTheMiddleOfTheHighestBurningLevel()
        {
            Assert.AreEqual(8, Target().Level);
            Assert.IsNull(EventPlan.WaterTargetOf(Array.Empty<FireSpanView>()));
        }

        [Test]
        public void CrossesRightToLeftAndLeaves()
        {
            Assert.AreEqual(Metrics.WorldWidth, Helicopter(0, Target())[0].X);
            Assert.Less(Helicopter(EventPlan.HelicopterCrossingMs / 2, Target())[0].X, Metrics.WorldWidth);
            Assert.IsEmpty(Helicopter(EventPlan.HelicopterCrossingMs, Target()));
        }

        [Test]
        public void DropsWaterOnlyWhileOverhead()
        {
            var target = Target();
            var dropAt = EventPlan.WaterDropStartMs(target);
            Assert.AreEqual(new[] { "helicopter" }, Helicopter(dropAt - 100, target).Select(p => p.Key));
            Assert.AreEqual(new[] { "helicopter", "water" }, Helicopter(dropAt + 100, target).Select(p => p.Key));
            Assert.AreEqual(new[] { "helicopter" }, Helicopter(dropAt + EventPlan.WaterDropMs + 100, target).Select(p => p.Key));
        }

        [Test]
        public void TheRunningHelicopterFliesOverTheFireItWaters()
        {
            var target = Target();
            var effects = new TransientEffects();
            effects.Start(TransientKind.Helicopter, 0, null, target);
            var dropAt = EventPlan.WaterDropStartMs(target);
            var placed = new List<SpritePlacement>();
            effects.Place(dropAt + 100, 30, placed);
            Assert.AreEqual(new[] { "helicopter", "water" }, placed.Select(p => p.Key));
            // One floor over the burning level 8, not over the tower top (level 30): the plain port of eventLayer.ts.
            Assert.AreEqual(Helicopter(dropAt + 100, target).Select(p => (p.Key, p.X, p.Y, p.Sprite)), placed.Select(p => (p.Key, p.X, p.Y, p.Sprite)));
            Assert.AreEqual(EventPlan.LevelTop(8) - 23, placed[0].Y);
        }

        [Test]
        public void TheHelicopterIsDrawnInTheTowerPlaneAndSantaOnTheSkyLayer()
        {
            var pixels = new PixelRect(0, 0, 38, 20);
            var center = new Vec2(100f, 200f);
            const float distance = 772f;
            var helicopter = Helicopter(1000, Target())[0];
            var quad = EffectRecord.Transient(helicopter, 7, pixels, center, distance);
            Assert.AreEqual(EffectRecord.HelicopterZ, quad.Origin.Z);
            Assert.AreEqual(38 / 12f, quad.Size.X, 1e-5, "art size, not scaled");
            Assert.AreEqual(20 / 12f, quad.Size.Y, 1e-5, "art size, not scaled");
            Assert.AreEqual(helicopter.X / 12f, quad.Origin.X, 1e-4);
            // Its bottom is 3 art pixels above the top of level 8.
            Assert.AreEqual(WorldMap.FloorY(8) + WorldMap.FloorHeight + 3 / 12f, quad.Origin.Y, 1e-4);

            var santa = Santa(1000, 10)[0];
            var sleigh = new PixelRect(0, 0, 84, 33);
            var sky = EffectRecord.Transient(santa, 9, sleigh, center, distance);
            var scale = CityLayout.PlaneScale(EffectRecord.SkyZ, distance);
            Assert.AreEqual(EffectRecord.SkyZ, sky.Origin.Z);
            Assert.AreEqual(84 / 12f * scale, sky.Size.X, 1e-3);
            // On the camera's ray through its place on the front: the same point on screen.
            Assert.AreEqual(santa.X / 12f, center.X + (sky.Origin.X - center.X) / scale, 1e-3);

            var water = EffectRecord.Transient(Helicopter(EventPlan.WaterDropStartMs(Target()) + 100, Target())[1], 3, new PixelRect(0, 0, 24, 24), center, distance);
            Assert.AreEqual(EffectRecord.Z, water.Origin.Z);
            Assert.AreEqual(WorldMap.FloorY(8), water.Origin.Y, 1e-4, "the water stands on the burning floor");
        }

        [Test]
        public void EffectQuadsAreUnlit()
        {
            var loop = EffectRecord.Looping(new Vec3(0, 0, EffectRecord.Z), new Vec2(1, 2), 8, 4, EventPlan.FlameFrameMs, 3);
            Assert.AreNotEqual(0u, loop.Flags & QuadInstance.Unlit);
            Assert.AreEqual(4, EffectRecord.FrameCount(loop), "the flag leaves the frame count alone");
            Assert.AreEqual(QuadInstance.Unlit, EffectRecord.Still(new Vec3(0, 0, 0), new Vec2(1, 1), 3).Flags);
            var santa = EffectRecord.Transient(Santa(0, 10)[0], 9, new PixelRect(0, 0, 84, 33), new Vec2(0, 0), 772f);
            Assert.AreNotEqual(0u, santa.Flags & QuadInstance.Unlit);
            // Bit 7 is free of every other quad flag and of the frame count.
            Assert.AreEqual(1u << 7, QuadInstance.Unlit);
            Assert.AreEqual(0u, QuadInstance.Unlit & (QuadInstance.FlipX | QuadInstance.Shaded | QuadInstance.Flat | QuadInstance.Checker | QuadInstance.Cropped | QuadInstance.Reveal | QuadInstance.NightSprite));
        }

        [Test]
        public void FliesWithoutWaterWhenNoFireWasKnown()
        {
            Assert.AreEqual(new[] { "helicopter" }, Helicopter(1000, null).Select(p => p.Key));
        }

        // Papa Noel

        static List<SpritePlacement> Santa(double elapsed, int top)
        {
            var into = new List<SpritePlacement>();
            EventPlan.PlanSanta(elapsed, top, into);
            return into;
        }

        [Test]
        public void CrossesFromTheRightEdgeToTheLeftEdgeIn20Seconds()
        {
            Assert.AreEqual(Metrics.WorldWidth, Santa(0, 10)[0].X);
            Assert.Less(Santa(EventPlan.SantaCrossingMs - 1, 10)[0].X, 0);
            Assert.IsEmpty(Santa(EventPlan.SantaCrossingMs, 10));
        }

        [Test]
        public void FliesInTheSkyAboveTheTower()
        {
            var low = Santa(1000, 5)[0];
            var high = Santa(1000, 20)[0];
            Assert.IsTrue(low.Sky);
            Assert.Less(high.Y, low.Y);
        }

        // fixtures

        static readonly string[] FixtureStates = { "event-showcase", "vip-wedding", "bomb-search" };

        static readonly Dictionary<string, TowerState> stepped = new Dictionary<string, TowerState>();

        static JObject Fixture(string name) =>
            (JObject)JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "event-plan.json")))[name]!;

        /// <summary>The state fixture stepped by the C# engine to the fixture's step, once per name. Tests must not change it.</summary>
        static TowerState StateOf(string name)
        {
            if (stepped.TryGetValue(name, out var cached)) return cached;
            var fixture = Fixture(name);
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            Assert.AreEqual((double)fixture["fromStep"]!, state.Step);
            var steps = (int)((double)fixture["step"]! - state.Step);
            if (steps > 0) EngineApi.Step(state, new List<QueuedCommand>(), steps);
            Assert.AreEqual((double)fixture["step"]!, state.Step, "the C# engine reached another step");
            Assert.AreEqual((string)fixture["hash"]!, EngineApi.HashState(state), "the C# engine reached another state");
            stepped[name] = state;
            return state;
        }

        static void AssertPlacements(JToken expected, List<SpritePlacement> got, string label)
        {
            var want = (JArray)expected;
            Assert.AreEqual(want.Count, got.Count, label + " count");
            for (var index = 0; index < want.Count; index++)
            {
                var w = want[index];
                var g = got[index];
                var where = label + " " + index;
                Assert.AreEqual((string)w["key"]!, g.Key, where + " key");
                if (w["level"]!.Type == JTokenType.Null) Assert.IsTrue(g.Sky, where + " sky");
                else Assert.AreEqual(((int)w["level"]!, false), (g.Level, g.Sky), where + " level");
                Assert.AreEqual(((int)w["x"]!, (int)w["y"]!), (g.X, g.Y), where + " place");
                Assert.AreEqual((string)w["sprite"]!, g.Sprite, where + " sprite");
            }
        }

        [TestCaseSource(nameof(FixtureStates))]
        public void MatchesTypeScriptFor(string name)
        {
            var fixture = Fixture(name);
            var state = StateOf(name);
            var views = View.BuildEventViews(state);
            var layout = LayoutBuilder.Build(state, 1, null);
            var times = fixture["times"]!.Select(t => (double)t).ToArray();

            var spans = new List<FireSpanView>();
            EventPlan.FireSpansOf(views, spans);
            var wantSpans = fixture["fire"]!.Select(s => Span((int)s["level"]!, (int)s["x0"]!, (int)s["x1"]!, (bool)s["out"]!)).ToArray();
            Assert.AreEqual(wantSpans, spans.ToArray(), "fire spans");

            var wedding = EventPlan.WeddingOf(views);
            if (fixture["wedding"]!.Type == JTokenType.Null)
            {
                Assert.IsNull(wedding, "wedding");
            }
            else
            {
                Assert.AreEqual((string)fixture["wedding"]!["cathedral"]!, wedding!.Value.Cathedral);
                CollectionAssert.AreEquivalent(fixture["wedding"]!["guests"]!.Select(g => (string)g!), wedding.Value.Guests);
            }

            var top = EventPlan.TowerTopLevel(layout);
            Assert.AreEqual((int)fixture["towerTop"]!, top, "tower top");

            var loops = new List<EffectDrawing>();
            EventPlan.PlanFire(spans, loops);
            EventPlan.PlanRoaches(layout.Units, loops);
            if (wedding != null) EventPlan.PlanCathedral(wedding.Value.Cathedral, layout.Units, loops);
            var wantLoops = (JArray)fixture["loops"]!;
            Assert.AreEqual(wantLoops.Count, loops.Count, "loops");
            for (var index = 0; index < loops.Count; index++)
            {
                var w = wantLoops[index];
                var g = loops[index];
                var where = "loop " + index;
                Assert.AreEqual((string)w["key"]!, g.Key, where);
                Assert.AreEqual(((int)w["level"]!, (int)w["x"]!, (int)w["y"]!), (g.Level, g.X, g.Y), where + " place");
                Assert.AreEqual(w["frames"]!.Select(f => (string)f!).ToArray(), g.Frames, where + " frames");
                Assert.AreEqual(((int)w["frameMs"]!, (int)w["phase"]!), (g.FrameMs, g.Phase), where + " timing");
                var record = EffectRecord.Looping(new Vec3(0, 0, EffectRecord.Z), new Vec2(1, 1), 0, g.Frames.Length, g.FrameMs, g.Phase);
                for (var t = 0; t < times.Length; t++)
                {
                    var frame = (string)w["at"]![t]!;
                    Assert.AreEqual(frame, EventPlan.FrameAt(g, times[t]), where + " frame at " + times[t]);
                    // The shader's frame of the record, on the wrapped clock, is the same.
                    Assert.AreEqual(Array.IndexOf(g.Frames, frame), EffectRecord.FrameAt(record, ConstructionReveal.WrapClock(times[t])), where + " record frame at " + times[t]);
                }
            }

            var water = EventPlan.WaterTargetOf(spans);
            if (fixture["water"]!.Type == JTokenType.Null)
            {
                Assert.IsNull(water, "water");
            }
            else
            {
                Assert.AreEqual(((int)fixture["water"]!["level"]!, (int)fixture["water"]!["x"]!), (water!.Value.Level, water.Value.X), "water");
                Assert.AreEqual((int)fixture["waterDropStartMs"]!, EventPlan.WaterDropStartMs(water.Value), "water drop start");
            }

            var effects = new TransientEffects();
            var step = state.Step;
            var bomb = new DisasterEvent { Step = step, Kind = "bomb", Cells = fixture["blastCells"]!.Select(c => Cells((int)c["level"]!, (int)c["x0"]!, (int)c["x1"]!)).ToList() };
            var received = new List<TransientKind?>[]
            {
                new List<TransientKind?> { effects.Receive(bomb, 0, null), effects.Receive(new DisasterEvent { Step = step, Kind = "bomb" }, 0, null), effects.Receive(new DisasterEvent { Step = step, Kind = "fire", Cells = bomb.Cells }, 0, null) },
                new List<TransientKind?> { effects.Receive(News("news.fireHelicopter", step), 0, null), effects.Receive(News("news.fireOut", step), 0, null) },
                new List<TransientKind?> { effects.Receive(News("news.santa", step), 0, null), effects.Receive(News("news.santa", step), 0, null) },
                new List<TransientKind?> { effects.Receive(News("news.santa", step + 1), 0, null) },
            };
            var wantReceived = fixture["received"]!.Select(list => list.Select(kind => (string)kind!).ToArray()).ToArray();
            Assert.AreEqual(wantReceived, received.Select(list => list.Where(k => k.HasValue).Select(k => k!.Value.ToString().ToLowerInvariant()).ToArray()).ToArray(), "received");

            for (var t = 0; t < times.Length; t++)
            {
                var into = new List<SpritePlacement>();
                EventPlan.PlanBlast(bomb.Cells, times[t], into);
                AssertPlacements(fixture["blast"]![t]!, into, "blast at " + times[t]);
                into.Clear();
                EventPlan.PlanHelicopter(times[t], water, top, into);
                AssertPlacements(fixture["helicopter"]![t]!, into, "helicopter at " + times[t]);
                into.Clear();
                EventPlan.PlanHelicopter(times[t], null, top, into);
                AssertPlacements(fixture["helicopterWithoutFire"]![t]!, into, "helicopter without fire at " + times[t]);
                into.Clear();
                EventPlan.PlanSanta(times[t], top, into);
                AssertPlacements(fixture["santa"]![t]!, into, "santa at " + times[t]);
            }
        }

        [TestCaseSource(nameof(FixtureStates))]
        public void EventViewsReadWhatBuildEventViewsGives(string name)
        {
            var state = StateOf(name);
            var views = View.BuildEventViews(state);
            var events = new EventViews();
            events.Read(state);

            var spans = new List<FireSpanView>();
            EventPlan.FireSpansOf(views, spans);
            Assert.AreEqual(spans.ToArray(), events.Spans.ToArray());
            var wedding = EventPlan.WeddingOf(views);
            Assert.AreEqual(wedding?.Cathedral, events.Cathedral);
            var guests = wedding?.Guests ?? new HashSet<string>();
            Assert.AreEqual(guests.Count, events.GuestCount);
            foreach (var guest in guests) Assert.IsTrue(events.IsGuest(int.Parse(guest.Substring(1))), guest);
        }

        [Test]
        public void EventViewsSortEachFiresLevelsWithBasementLevels()
        {
            // A fresh copy: the cached states must not change.
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-event-showcase.json")));
            var second = new TowerMagnate.Engine.Shared.Fire { Id = "e99", Level = -3, StartStep = state.Step, Decision = new Decision { Options = new List<string> { "burn" }, DefaultChoice = "burn" } };
            // JsRecord lists the index-like key "2" before "-3" and "-1": the read must sort them.
            second.Levels.Set("2", Burning(10, 12, false, false));
            second.Levels.Set("-3", Burning(4, 9, true, true));
            second.Levels.Set("-1", Burning(5, 5, true, false));
            state.ActiveEvents.Add(second);

            var views = View.BuildEventViews(state);
            var spans = new List<FireSpanView>();
            EventPlan.FireSpansOf(views, spans);
            var events = new EventViews();
            events.Read(state);
            Assert.AreEqual(spans.ToArray(), events.Spans.ToArray());
            Assert.AreEqual(new[] { 40, 41, 42, 43, 44, -3, -1, 2 }, events.Spans.Select(s => s.Level), "two fires, each from its lowest level");
            Assert.AreEqual(Span(-3, 4, 9, true), events.Spans[5]);
            Assert.AreEqual(Span(-1, 5, 5, false), events.Spans[6]);
        }

        static BurningLevel Burning(int left, int right, bool leftOut, bool rightOut) => new BurningLevel
        {
            Left = new FireFront { X = left, Out = leftOut },
            Right = new FireFront { X = right, Out = rightOut },
        };

        [Test]
        public void WeddingGuestsCarryTheGuestBit()
        {
            var state = StateOf("vip-wedding");
            var events = new EventViews();
            events.Read(state);
            Assert.Greater(events.GuestCount, 0, "the fixture has guests in the tower");
            var layout = LayoutBuilder.Build(state, 1, TestCatalog.Instance);
            var frame = new RenderFrame { Step = state.Step };
            PeopleFrameBuilder.Fill(state, frame, null, new LookTable(TestCatalog.Instance), layout, events);
            var tinted = 0;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var person = frame.People[index];
                var guest = (person.bits & PersonRecord.GuestBit) != 0;
                Assert.AreEqual(events.IsGuest((int)person.id), guest, "p" + person.id);
                if (guest) tinted++;
            }
            Assert.Greater(tinted, 0, "a drawn guest is tinted");
        }

        [Test]
        public void EffectRecordsPutTheLoopsOnTheirLevelsInFrontOfTheTower()
        {
            var state = StateOf("event-showcase");
            var events = new EventViews();
            events.Read(state);
            var layout = LayoutBuilder.Build(state, 1, TestCatalog.Instance);
            var frame = new RenderFrame();
            EffectFrameBuilder.Fill(frame, events, layout, TestCatalog.Instance);

            var drawings = new List<EffectDrawing>();
            EventPlan.PlanFire(events.Spans, drawings);
            Assert.AreEqual(drawings.Count, frame.EffectCount);
            Assert.AreEqual(frame.EffectCount, frame.EffectSplit, "fire is all in the effects atlas");
            Assert.AreEqual(104, frame.TowerTopLevel);
            Assert.AreEqual(44, frame.Water!.Value.Level);

            // The first flame, on the lowest burning level.
            var flame = drawings.FindIndex(d => d.Kind == EffectKind.Flame);
            var record = frame.Effects[flame];
            var drawing = drawings[flame];
            var flameSprite = TestCatalog.Instance.Find(EventPlan.FlameFrames[0]);
            Assert.AreEqual(flameSprite.Index, record.Sprite);
            Assert.AreEqual(4, EffectRecord.FrameCount(record));
            Assert.AreEqual(EffectRecord.Z, record.Origin.Z);
            Assert.AreEqual(drawing.X * WorldMap.ArtPixel, record.Origin.X, 1e-5);
            // A flame stands on the floor of its level, 24 art pixels tall.
            Assert.AreEqual(WorldMap.FloorY(drawing.Level), record.Origin.Y, 1e-5);
            Assert.AreEqual((1f, 2f), (record.Size.X, record.Size.Y), "twelve by twenty-four art pixels");

            var copy = new RenderFrame();
            EffectFrameBuilder.Reuse(copy, frame);
            Assert.AreEqual(frame.EffectCount, copy.EffectCount);
            Assert.AreEqual(frame.Effects.Take(frame.EffectCount).Select(r => (r.Origin.X, r.Origin.Y, r.Sprite, r.Flags, r.StartMs)),
                copy.Effects.Take(copy.EffectCount).Select(r => (r.Origin.X, r.Origin.Y, r.Sprite, r.Flags, r.StartMs)));
        }

        [Test]
        public void TheBellGoesAfterTheSplitInTheEventsAtlas()
        {
            var state = StateOf("vip-wedding");
            var events = new EventViews();
            events.Read(state);
            var frame = new RenderFrame();
            EffectFrameBuilder.Fill(frame, events, LayoutBuilder.Build(state, 1, TestCatalog.Instance), TestCatalog.Instance);
            Assert.AreEqual((1, 0), (frame.EffectCount, frame.EffectSplit));
            var bell = TestCatalog.Instance.Find(EventPlan.BellFrames[0]);
            Assert.AreEqual("events", TestCatalog.Instance.AtlasName(bell.Atlas));
            Assert.AreEqual(bell.Index, frame.Effects[0].Sprite);
        }
    }
}
