using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The interior specs, layouts and placements against interior.json, and the its of interior.test.ts.</summary>
    public sealed class InteriorTests
    {
        static readonly Lazy<JObject> Fixture = new Lazy<JObject>(() => JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "interior.json"))));

        static JObject Specs => (JObject)Fixture.Value["specs"]!;

        /// <summary>Every key of interior.json: a unit type, and "type/underground" for a spec with windows.</summary>
        public static IEnumerable<string> Keys() =>
            JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "interior.json")))["specs"]!.Cast<JProperty>().Select(p => p.Name).ToArray();

        public static IEnumerable<InteriorSpec> AllSpecs() => InteriorSpecs.ByType.Values;

        /// <summary>The spec of a fixture key: the type's spec, or its underground copy.</summary>
        static InteriorSpec SpecFor(string key)
        {
            var slash = key.IndexOf('/');
            var spec = InteriorSpecs.ByType[slash < 0 ? key : key.Substring(0, slash)];
            return slash < 0 ? spec : Interior.Underground(spec);
        }

        static readonly uint[] Seeds = Enumerable.Range(0, 300).Select(i => unchecked((uint)i * 2654435761u)).ToArray();

        static string[] Strings(JToken? token) => token == null || token.Type == JTokenType.Null ? Array.Empty<string>() : token.Select(t => (string)t!).ToArray();

        static string[]? StringsOrNull(JToken? token) => token == null || token.Type == JTokenType.Null ? null : token.Select(t => (string)t!).ToArray();

        [TestCaseSource(nameof(Keys))]
        public void SpecMatchesTheTypeScriptFor(string key)
        {
            var want = Specs[key]!["spec"]!;
            var spec = SpecFor(key);
            Assert.AreEqual((string)want["unitType"]!, spec.UnitType);
            Assert.AreEqual((string)want["group"]!, spec.Group);
            Assert.AreEqual((string)want["baseSprite"]!, spec.BaseSprite);
            var room = want["room"]!;
            Assert.AreEqual(
                new[] { (int)room["width"]!, (int)room["height"]!, (int)room["backFloorRow"]!, (int)room["frontFloorRow"]!, (int)room["eyeLine"]!, (int)room["wallTop"]! },
                new[] { spec.Room.Width, spec.Room.Height, spec.Room.BackFloorRow, spec.Room.FrontFloorRow, spec.Room.EyeLine, spec.Room.WallTop },
                "room");
            Assert.AreEqual(
                want["windows"]!.Select(w => $"{w["left"]},{w["top"]},{w["width"]},{w["height"]}").ToArray(),
                spec.Windows.Select(w => $"{w.Left},{w.Top},{w.Width},{w.Height}").ToArray(),
                "windows");
            Assert.AreEqual(
                want["zones"]!.Select(z => $"{z["id"]},{z["left"]},{z["right"]}").ToArray(),
                spec.Zones.Select(z => $"{z.Id},{z.Left},{z.Right}").ToArray(),
                "zones");
            var catalog = (JArray)want["catalog"]!;
            Assert.AreEqual(catalog.Count, spec.Catalog.Length, "catalog size");
            for (var i = 0; i < catalog.Count; i++)
            {
                var k = catalog[i];
                var got = spec.Catalog[i];
                var context = key + " " + (string)k["kind"]!;
                Assert.AreEqual((string)k["kind"]!, got.Kind, context);
                Assert.AreEqual((int)k["layer"]!, got.Layer, context + " layer");
                Assert.AreEqual((string)k["mount"]! == "wall" ? InteriorMount.Wall : InteriorMount.Floor, got.Mount, context + " mount");
                Assert.AreEqual((string)k["role"]! == "decor", got.Decor, context + " role");
                Assert.AreEqual((int)k["width"]!, got.Width, context + " width");
                Assert.AreEqual((int)k["height"]!, got.Height, context + " height");
                Assert.AreEqual((double)k["weight"]!, got.Weight, context + " weight");
                Assert.AreEqual((int)k["max"]!, got.Max, context + " max");
                Assert.AreEqual(Strings(k["looks"]), got.Looks, context + " looks");
                Assert.AreEqual((bool?)k["flip"] ?? false, got.Flip, context + " flip");
                Assert.AreEqual(StringsOrNull(k["zones"]), got.Zones, context + " zones");
                Assert.AreEqual(StringsOrNull(k["hiddenIn"]), got.HiddenIn, context + " hiddenIn");
            }
            var templates = (JArray)want["templates"]!;
            Assert.AreEqual(templates.Count, spec.Templates.Length, "templates");
            for (var i = 0; i < templates.Count; i++)
            {
                var t = templates[i];
                var got = spec.Templates[i];
                Assert.AreEqual((string)t["id"]!, got.Id);
                Assert.AreEqual((string)t["name"]!, got.Name);
                Assert.AreEqual(
                    t["fixed"]!.Select(f => $"{f["kind"]},{f["x"]},{(bool?)f["flip"] ?? false}").ToArray(),
                    got.Fixed.Select(f => $"{f.Kind},{f.X},{f.Flip}").ToArray(),
                    got.Id + " fixed");
                Assert.AreEqual(
                    t["rolls"]!.Select(r => string.Join("|", Strings(r["kinds"])) + $";{r["count"]![0]};{r["count"]![1]};{(string?)r["zone"]};{(double?)r["matching"]}").ToArray(),
                    got.Rolls.Select(r => string.Join("|", r.Kinds) + $";{r.Min};{r.Max};{r.Zone};{r.Matching}").ToArray(),
                    got.Id + " rolls");
            }
            var states = Strings(want["states"]);
            Assert.AreEqual(states, spec.States.Select(s => s.State).ToArray(), "states");
            foreach (var state in spec.States)
            {
                var context = key + " " + state.State;
                Assert.AreEqual((string?)want["propLook"]![state.State], state.PropLook, context + " propLook");
                Assert.AreEqual((string?)want["curtains"]![state.State], state.Curtains, context + " curtains");
                Assert.AreEqual((double)want["shade"]![state.State]!["day"]!, state.ShadeDay, context + " shade day");
                Assert.AreEqual((double)want["shade"]![state.State]!["night"]!, state.ShadeNight, context + " shade night");
                Assert.AreEqual(Strings(want["overlays"]?[state.State]), state.Overlays, context + " overlays");
            }
            Assert.AreEqual((uint?)want["fixedSeed"], spec.FixedSeed, "fixedSeed");
        }

        [Test]
        public void RetailSeedsPickTheTypeScriptLines()
        {
            var lines = Strings(Fixture.Value["retailLines"]);
            for (var line = 0; line < 4; line++)
            {
                Assert.AreEqual(lines[line], Interior.SpecOf("retail-shop", unchecked((int)((uint)line << 30)))!.UnitType);
            }
            Assert.AreEqual(lines.Length, InteriorSpecs.RetailLines.Length);
            Assert.IsNull(Interior.SpecOf("cinema", 5), "a type drawn from fixed sprites has no spec");
            Assert.AreSame(InteriorSpecs.ByType["office"], Interior.SpecOf("office", 0));
        }

        [TestCaseSource(nameof(Keys))]
        public void MatchesTheTypeScriptLayoutFor(string key)
        {
            var spec = SpecFor(key);
            foreach (var entry in (JObject)Specs[key]!["layouts"]!)
            {
                var seed = int.Parse(entry.Key);
                var want = entry.Value!;
                var got = Interior.LayoutFor(spec, seed);
                var context = key + " seed " + seed;
                Assert.AreEqual((uint)want["seed"]!, got.Seed, context);
                Assert.AreEqual((string)want["template"]!, got.Template, context);
                Assert.AreEqual(
                    want["props"]!.Select(p => $"{p["kind"]} {p["layer"]} {p["mount"]} {p["x"]},{p["y"]} {p["width"]}x{p["height"]} {(bool)p["flip"]!} {(bool)p["fixed"]!}").ToArray(),
                    got.Props.Select(p => $"{p.Kind} {p.Layer} {(p.Mount == InteriorMount.Wall ? "wall" : "floor")} {p.X},{p.Y} {p.Width}x{p.Height} {p.Flip} {p.Fixed}").ToArray(),
                    context);
            }
        }

        /// <summary>
        /// What buildInterior draws in each state, as placements. A TypeScript sprite that shows a
        /// person is drawn by the client in its idle look instead.
        /// </summary>
        [TestCaseSource(nameof(Keys))]
        public void PlacementsMatchTheTypeScriptFor(string key)
        {
            var catalog = TestCatalog.Instance;
            var spec = SpecFor(key);
            foreach (var bySeed in (JObject)Specs[key]!["placements"]!)
            {
                var layout = Interior.LayoutFor(spec, int.Parse(bySeed.Key));
                foreach (var byState in (JObject)bySeed.Value!)
                {
                    var context = key + " seed " + bySeed.Key + " " + byState.Key;
                    var got = Interior.PlaceInState(spec, layout, byState.Key, catalog);
                    var want = (JArray)byState.Value!;
                    Assert.AreEqual(want.Count, got.Count, context + " count");
                    for (var i = 0; i < want.Count; i++)
                    {
                        var id = (string)want[i]["id"]!;
                        if (PersonArt.ShowsAPerson(id)) id = id.Substring(0, id.LastIndexOf('/')) + "/idle";
                        var placement = got[i];
                        id = WithVariant(id, layout, placement, spec.Room.Height);
                        Assert.AreEqual(id, catalog.IdOf(placement.Sprite), context + " sprite " + i);
                        var size = catalog.PixelsOf(placement.Sprite);
                        var flip = (bool)want[i]["flip"]!;
                        var left = (float)want[i]["x"]! - (flip ? size.W : 0);
                        Assert.AreEqual(flip, placement.FlipX, context + " flip " + id);
                        Assert.AreEqual(left, placement.X, context + " x " + id);
                        Assert.AreEqual(spec.Room.Height - (float)want[i]["y"]! - size.H, placement.Y, context + " y " + id);
                        Assert.AreEqual(size.W, placement.Width, context + " width " + id);
                        Assert.AreEqual(size.H, placement.Height, context + " height " + id);
                    }
                }
            }
        }

        /// <summary>
        /// interior.json predates the prop variants: it names the first drawing of each prop. The
        /// client draws the variant VariantOf picks for the layout prop at the placement's position.
        /// </summary>
        static string WithVariant(string id, InteriorLayout layout, PropPlacement placement, int roomHeight)
        {
            if (placement.DepthClass == PropDepth.Curtain || placement.DepthClass == PropDepth.Overlay) return id;
            var parts = id.Split('/');
            var prop = layout.Props.First(p => p.Kind == parts[1] && p.X == placement.X && roomHeight - p.Y - p.Height == placement.Y);
            var variant = Interior.VariantOf(prop);
            return variant > 1 ? parts[0] + "/" + parts[1] + "-v" + variant + "/" + parts[2] : id;
        }

        // The its of interior.test.ts, for every spec.

        [TestCaseSource(nameof(AllSpecs))]
        public void MatchesTheSizeOfEveryDrawnPropInEveryLook(InteriorSpec spec)
        {
            var catalog = TestCatalog.Instance;
            foreach (var entry in spec.Catalog)
            {
                foreach (var look in new[] { "idle" }.Concat(entry.Looks))
                {
                    var id = spec.Group + "/" + entry.Kind + "/" + look;
                    var sprite = catalog.Find(id);
                    Assert.IsFalse(sprite.IsNone, id);
                    var size = catalog.PixelsOf(sprite);
                    Assert.AreEqual(new[] { entry.Width, entry.Height }, new[] { size.W, size.H }, id);
                }
            }
        }

        [TestCaseSource(nameof(AllSpecs))]
        public void HasCurtainsForEveryWindowAndEveryOverlayItDraws(InteriorSpec spec)
        {
            var catalog = TestCatalog.Instance;
            foreach (var window in spec.Windows)
            {
                foreach (var curtains in new[] { "open", "closed" })
                {
                    Assert.IsFalse(catalog.Find(Interior.CurtainSpriteId(spec, curtains, window)).IsNone, Interior.CurtainSpriteId(spec, curtains, window));
                }
            }
            foreach (var overlay in spec.States.SelectMany(state => state.Overlays))
            {
                Assert.IsFalse(catalog.Find(overlay).IsNone, overlay);
            }
        }

        static string PropsKey(InteriorLayout layout) =>
            string.Join(";", layout.Props.Select(p => $"{p.Kind} {p.X} {p.Y} {p.Flip} {p.Fixed}"));

        [TestCaseSource(nameof(AllSpecs))]
        public void GivesTheSameLayoutForTheSameSeedAndDifferentOnesForDifferentSeeds(InteriorSpec spec)
        {
            foreach (var template in spec.Templates)
            {
                Assert.AreEqual(PropsKey(InteriorLayouts.Generate(spec, 1234, template)), PropsKey(InteriorLayouts.Generate(spec, 1234, template)), template.Id);
            }
            var layouts = new HashSet<string>(Seeds.Select(seed => PropsKey(InteriorLayouts.Generate(spec, seed))));
            // A single hotel room has little floor, so far fewer layouts fit in it.
            Assert.Greater(layouts.Count, Seeds.Length * (spec.Room.Width >= 96 ? 0.9 : 0.2));
        }

        static bool Overlap(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh) =>
            ax < bx + bw && bx < ax + aw && ay < by + bh && by < ay + ah;

        [TestCaseSource(nameof(AllSpecs))]
        public void KeepsPropsInsideTheirZonesApartWithinALayerAndOffTheWindows(InteriorSpec spec)
        {
            foreach (var template in spec.Templates)
            {
                foreach (var seed in Seeds)
                {
                    var props = InteriorLayouts.Generate(spec, seed, template).Props;
                    foreach (var prop in props)
                    {
                        var context = seed + " " + prop.Kind + " at " + prop.X;
                        var entry = spec.KindOf(prop.Kind);
                        var zone = spec.Zones.Where(area => prop.X >= area.Left && prop.X + prop.Width - 1 <= area.Right).Select(area => area.Id).FirstOrDefault();
                        Assert.IsNotNull(zone, context);
                        if (entry.Zones != null) CollectionAssert.Contains(entry.Zones, zone, context);
                        Assert.GreaterOrEqual(prop.Y, prop.Mount == InteriorMount.Wall ? spec.Room.WallTop : 1, context);
                        if (prop.Layer == 0)
                        {
                            foreach (var glass in spec.Windows)
                            {
                                Assert.IsFalse(Overlap(prop.X, prop.Y, prop.Width, prop.Height, glass.Left, glass.Top, glass.Width, glass.Height), context + " on a window");
                            }
                        }
                        foreach (var other in props)
                        {
                            if (other.Equals(prop) || other.Layer != prop.Layer) continue;
                            Assert.IsFalse(Overlap(prop.X, prop.Y, prop.Width, prop.Height, other.X, other.Y, other.Width, other.Height), context + " on " + other.Kind);
                        }
                    }
                    foreach (var group in props.GroupBy(p => p.Kind))
                    {
                        Assert.LessOrEqual(group.Count(), spec.KindOf(group.Key).Max, seed + " " + group.Key);
                    }
                }
            }
        }

        [TestCaseSource(nameof(AllSpecs))]
        public void KeepsTheFixedPropsOfEachTemplateWhereItPutsThem(InteriorSpec spec)
        {
            foreach (var template in spec.Templates)
            {
                var props = InteriorLayouts.Generate(spec, 99, template).Props;
                var got = props.Where(p => p.Fixed).Select(p => p.Kind + "@" + p.X).OrderBy(s => s, StringComparer.Ordinal).ToArray();
                var want = template.Fixed.Select(f => f.Kind + "@" + f.X).OrderBy(s => s, StringComparer.Ordinal).ToArray();
                Assert.AreEqual(want, got, template.Id);
            }
        }

        [TestCaseSource(nameof(AllSpecs))]
        public void HasALookCurtainsAndShadeForEveryState(InteriorSpec spec)
        {
            Assert.IsNotEmpty(spec.States);
            Assert.AreEqual(spec.States.Length, spec.States.Select(s => s.State).Distinct().Count(), "each state once");
            foreach (var state in spec.States)
            {
                Assert.IsTrue(state.PropLook == null || state.PropLook == "idle" || spec.Catalog.Any(k => k.Looks.Contains(state.PropLook)), state.State + " look");
                Assert.IsTrue(state.Curtains == null || state.Curtains == "open" || state.Curtains == "closed", state.State + " curtains");
                Assert.That(state.ShadeDay, Is.InRange(0.0, 1.0));
                Assert.That(state.ShadeNight, Is.InRange(0.0, 1.0));
            }
        }

        [Test]
        public void AtlasesDrawExactlyThePropsTheSpecsOfEachGroupList()
        {
            var catalog = TestCatalog.Instance;
            foreach (var group in InteriorSpecs.ByType.Values.GroupBy(spec => spec.Group))
            {
                var kinds = new SortedSet<string>(group.SelectMany(spec => spec.Catalog.Select(k => k.Kind)), StringComparer.Ordinal);
                var drawn = new SortedSet<string>(StringComparer.Ordinal);
                for (var atlas = 0; atlas < catalog.AtlasCount; atlas++)
                {
                    if (catalog.AtlasName(atlas) != group.Key) continue;
                    for (var frame = 0; frame < catalog.FrameCount(atlas); frame++)
                    {
                        var kind = catalog.IdOf(new SpriteRef((ushort)atlas, (ushort)frame)).Split('/')[1];
                        if (kind != "curtains" && kind != "overlay") drawn.Add(kind);
                    }
                }
                // Every kind is drawn three times: kind, kind-v2 and kind-v3.
                var variants = new SortedSet<string>(kinds.SelectMany(kind => new[] { kind, kind + "-v2", kind + "-v3" }), StringComparer.Ordinal);
                Assert.AreEqual(variants.ToArray(), drawn.ToArray(), group.Key);
            }
        }

        [Test]
        public void CondoAlwaysHasAKitchenInTheLivingRoomAndABedInTheBedroom()
        {
            foreach (var seed in Seeds)
            {
                var props = InteriorLayouts.Generate(InteriorSpecs.Condo, seed).Props;
                Assert.Less(props.First(p => p.Kind == "kitchen").X, 126, seed.ToString());
                Assert.Greater(props.First(p => p.Kind == "bed").X, 129, seed.ToString());
            }
        }

        [Test]
        public void CondoKeepsTheClassicTemplateAsTheOldCondo()
        {
            var classic = InteriorLayouts.Template(InteriorSpecs.Condo, "classic");
            Assert.AreEqual(7, InteriorLayouts.Generate(InteriorSpecs.Condo, 5, classic).Props.Length);
        }

        [Test]
        public void UndergroundSpecHasNoWindowsAndTheUndergroundBaseSprite()
        {
            var office = InteriorSpecs.Office;
            var buried = Interior.Underground(office);
            Assert.IsEmpty(buried.Windows);
            Assert.AreEqual("units/office/empty-underground_day", buried.BaseSprite);
            Assert.AreSame(buried, Interior.Underground(office), "made once");
            Assert.AreSame(InteriorSpecs.FastFood, Interior.Underground(InteriorSpecs.FastFood), "no windows, same spec");
        }

        /// <summary>
        /// The sprites with people come from a scan of the atlas catalog by name: every frame of a prop,
        /// lobby or rooftop atlas whose subject or state names a person or a person's state. No spec
        /// may draw one, in any state, for any seed; a unit box never shows a unit state sprite that does.
        /// </summary>
        [Test]
        public void NoPropSpriteShowsAPerson()
        {
            var catalog = TestCatalog.Instance;
            var propAtlases = new HashSet<string>(InteriorSpecs.ByType.Values.Select(spec => spec.Group)) { "lobby", "rooftop" };
            var withPeople = new HashSet<string>(StringComparer.Ordinal);
            for (var atlas = 0; atlas < catalog.AtlasCount; atlas++)
            {
                if (!propAtlases.Contains(catalog.AtlasName(atlas))) continue;
                for (var frame = 0; frame < catalog.FrameCount(atlas); frame++)
                {
                    var id = catalog.IdOf(new SpriteRef((ushort)atlas, (ushort)frame));
                    if (PersonArt.ShowsAPerson(id)) withPeople.Add(id);
                }
            }
            TestContext.WriteLine("Prop sprites with people: " + string.Join(", ", withPeople.OrderBy(id => id, StringComparer.Ordinal)));
            CollectionAssert.IsSupersetOf(withPeople, new[] { "condo/bed/sleep", "hotel/bed-single/sleep", "hotel/bed-double/sleep" }, "the scan finds the sleepers");

            foreach (var found in InteriorSpecs.ByType.Values)
            {
                foreach (var spec in new[] { found, Interior.Underground(found) })
                {
                    for (var seed = 1; seed <= 20; seed++)
                    {
                        var layout = Interior.LayoutFor(spec, seed);
                        foreach (var state in spec.States)
                        {
                            foreach (var placement in Interior.PlaceInState(spec, layout, state.State, catalog))
                            {
                                var id = catalog.IdOf(placement.Sprite);
                                Assert.IsFalse(withPeople.Contains(id), spec.UnitType + " " + state.State + " draws " + id);
                            }
                        }
                    }
                }
            }
            foreach (var kind in LobbyPlan.Kinds.Concat(LobbyPlan.PictureKinds))
            {
                Assert.IsFalse(withPeople.Contains("lobby/" + kind.Kind + "/day"), kind.Kind);
            }
            foreach (var kind in RooftopPlan.Kinds)
            {
                Assert.IsFalse(withPeople.Contains("rooftop/" + kind.Kind + "/day"), kind.Kind);
            }

            // Unit boxes: every placed unit type in every variant, taken or not, someone inside or not,
            // above and below ground, with and without a seed (a seeded type falls back from its bare room).
            foreach (var type in TowerMagnate.Engine.Shared.Balance.UnitCatalog.Keys.Where(UnitPlan.IsPlacedUnit))
            {
                foreach (UnitVariant variant in Enum.GetValues(typeof(UnitVariant)))
                {
                    foreach (var taken in new[] { false, true })
                    {
                        foreach (var level in new[] { 2, -2 })
                        {
                            foreach (var seeded in new[] { false, true })
                            {
                                var unit = new UnitVisual
                                {
                                    Id = "u1", Type = type, X = 10, Level = level, Width = 4, Height = 1, Variant = variant, Occupied = taken, Inside = taken,
                                    HasInteriorSeed = seeded, InteriorSeed = seeded ? 12345 : 0,
                                };
                                var sprites = UnitPlan.SpritesOf(unit, catalog);
                                if (sprites.Day.IsNone) continue;
                                foreach (var sprite in new[] { sprites.Day, sprites.Night })
                                {
                                    var id = catalog.IdOf(sprite);
                                    Assert.IsFalse(PersonArt.UnitSpriteShowsAPerson(id), type + " " + variant + " taken " + taken + " level " + level + " seeded " + seeded + " shows " + id);
                                }
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void UnitStatesWithPeopleAreDrawnFromTheirEmptyLook()
        {
            var catalog = TestCatalog.Instance;
            foreach (var (type, want) in new[] { ("housekeeping", "units/housekeeping/closed_day"), ("security", "units/security/closed_day"), ("medical-center", "units/medical-center/closed_day") })
            {
                // Without a seed these types are drawn from their fixed sprites, and "occupied" shows the staff.
                var unit = new UnitVisual { Id = "u1", Type = type, X = 10, Level = 2, Width = 16, Height = 1, Variant = UnitVariant.Occupied, Occupied = true, Inside = true };
                Assert.AreEqual("units/" + type, UnitPlan.PickSprite(unit).Subject);
                Assert.AreEqual("occupied", UnitPlan.PickSprite(unit).State, "the plan keeps the TypeScript state");
                Assert.AreEqual(want, catalog.IdOf(UnitPlan.SpritesOf(unit, catalog).Day), type);
            }
            Assert.AreEqual("closed-underground", PersonArt.PeopleFreeState("occupied-underground"));
            Assert.AreEqual("open", PersonArt.PeopleFreeState("busy"));
            Assert.AreEqual("empty", PersonArt.PeopleFreeState("show"));
            Assert.AreEqual("empty", PersonArt.PeopleFreeState("party"));
            Assert.AreEqual("closed", PersonArt.PeopleFreeState("sleeping"));
            Assert.AreEqual("vacant", PersonArt.PeopleFreeState("vacant"));
        }

        [Test]
        public void UnitStatesMatchPeopleByWholeWord()
        {
            Assert.IsTrue(PersonArt.UnitStateShowsAPerson("occupied"));
            Assert.IsTrue(PersonArt.UnitStateShowsAPerson("occupied-underground"));
            Assert.IsTrue(PersonArt.UnitStateShowsAPerson("party-underground"));
            Assert.IsTrue(PersonArt.UnitStateShowsAPerson("show"));
            Assert.IsFalse(PersonArt.UnitStateShowsAPerson("showroom"));
            Assert.IsFalse(PersonArt.UnitStateShowsAPerson("busybody"));
            Assert.IsFalse(PersonArt.UnitStateShowsAPerson("wedding"));
            Assert.IsFalse(PersonArt.UnitStateShowsAPerson("empty-underground"));
            Assert.AreEqual("showroom", PersonArt.PeopleFreeState("showroom"));
            Assert.IsTrue(PersonArt.UnitSpriteShowsAPerson("units/security/occupied-underground_night"));
            Assert.IsTrue(PersonArt.UnitSpriteShowsAPerson("units/cinema/show_day"));
            Assert.IsFalse(PersonArt.UnitSpriteShowsAPerson("units/shop/showroom_day"));
            Assert.IsFalse(PersonArt.UnitSpriteShowsAPerson("units/cathedral/wedding_day"));
        }

        static AtlasCatalog CatalogOf(params string[] ids)
        {
            var json = "{\"frames\":{" + string.Join(",", ids.Select(id => "\"" + id + "\":{\"frame\":{\"x\":0,\"y\":0,\"w\":29,\"h\":12}}")) + "}}";
            return AtlasCatalog.Parse(new[] { ("condo", json, 29, 12) });
        }

        /// <summary>A condo sofa at the first x whose variant is the one asked for.</summary>
        static InteriorProp SofaWithVariant(int variant)
        {
            for (var x = 0; ; x++)
            {
                var prop = new InteriorProp("sofa", 1, InteriorMount.Floor, x, 0, 29, 12, false, false);
                if (Interior.VariantOf(prop) == variant) return prop;
            }
        }

        static List<PropPlacement> PlaceSofa(InteriorProp sofa, AtlasCatalog catalog)
        {
            var spec = InteriorSpecs.ByType["condo"];
            return Interior.PlaceInState(spec, new InteriorLayout(1u, "test", new[] { sofa }), "closed", catalog);
        }

        [Test]
        public void PropVariantPicksTheVariantSprite()
        {
            var catalog = CatalogOf("condo/sofa/idle", "condo/sofa-v2/idle", "condo/sofa-v3/idle");
            var placed = PlaceSofa(SofaWithVariant(2), catalog);
            Assert.AreEqual(1, placed.Count);
            Assert.AreEqual("condo/sofa-v2/idle", catalog.IdOf(placed[0].Sprite));
            Assert.AreEqual("condo/sofa-v3/idle", catalog.IdOf(PlaceSofa(SofaWithVariant(3), catalog)[0].Sprite));
            Assert.AreEqual("condo/sofa/idle", catalog.IdOf(PlaceSofa(SofaWithVariant(1), catalog)[0].Sprite));
        }

        [Test]
        public void PropVariantFallsBackToTheBaseSprite()
        {
            var catalog = CatalogOf("condo/sofa/idle", "condo/sofa-v2/idle");
            var placed = PlaceSofa(SofaWithVariant(3), catalog);
            Assert.AreEqual(1, placed.Count, "a missing variant draws the base sprite, not nothing");
            Assert.AreEqual("condo/sofa/idle", catalog.IdOf(placed[0].Sprite));
        }

        [Test]
        public void VariantIsStableForAProp()
        {
            var counts = new int[4];
            for (var x = 0; x < 300; x++)
            {
                var prop = new InteriorProp("sofa", 1, InteriorMount.Floor, x, 3, 29, 12, false, false);
                var variant = Interior.VariantOf(prop);
                Assert.AreEqual(variant, Interior.VariantOf(new InteriorProp("sofa", 1, InteriorMount.Floor, x, 3, 29, 12, false, false)));
                Assert.That(variant, Is.InRange(1, 3));
                counts[variant]++;
            }
            for (var variant = 1; variant <= 3; variant++) Assert.Greater(counts[variant], 0, "variant " + variant + " is used");
        }

        static string StateJson(string name) => File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json"));

        [Test]
        public void LookStepGivesSeededTypesTheLookTheEngineGives()
        {
            var plain = TowerSource.FromJson(StateJson("every-unit")).LoadWithLooks();
            Assert.AreEqual(6, plain.Units.Values.Count(u => u.Look != null), "without a step the tower keeps the few looks it was written with");

            var source = TowerSource.FromJson(StateJson("every-unit"));
            source.LookStep = 0;
            var built = source.LoadWithLooks();
            var seeded = 0;
            foreach (var unit in built.Units.Values)
            {
                if (Array.IndexOf(TowerMagnate.Engine.Units.SeededLookTypes, unit.Type) < 0)
                {
                    Assert.AreEqual(plain.Units[unit.Id].Look, unit.Look, unit.Id + " " + unit.Type);
                    continue;
                }
                // The units were placed at step 0, so these are the looks they would have had when built.
                Assert.AreEqual(0, unit.PlacedAtStep, unit.Id);
                Assert.AreEqual(TowerMagnate.Engine.Units.LookSeed(unit.Id, unit.X, unit.Level, 0), unit.Look, unit.Id + " " + unit.Type);
                seeded++;
            }
            Assert.AreEqual(2 * TowerMagnate.Engine.Units.SeededLookTypes.Length, seeded);
        }

        [TestCase(0, "retail-shop-electronics", "retail-shop")]
        [TestCase(11, "retail-shop-books", "retail-shop-grocery")]
        public void LookStepPicksTheRetailLines(double step, string first, string second)
        {
            var source = TowerSource.FromJson(StateJson("every-unit"));
            source.LookStep = step;
            var units = source.LoadWithLooks().Units;
            Assert.AreEqual(first, Interior.SpecOf("retail-shop", unchecked((int)(uint)units["u19"].Look!.Value))!.UnitType);
            Assert.AreEqual(second, Interior.SpecOf("retail-shop", unchecked((int)(uint)units["u20"].Look!.Value))!.UnitType);
        }
    }
}
