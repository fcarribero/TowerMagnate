using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class UnitPlanTests
    {
        static readonly string[] StateNames =
        {
            "hundred-floor", "vertical-slice", "ten-floor-office", "every-unit", "event-showcase", "vip-wedding", "bomb-search",
        };

        public static IEnumerable<string> States => StateNames;

        static JObject? fixture;

        static JObject Fixture => fixture ??= JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "unit-plan.json")));

        static UnitVisual VisualOf(JToken unit)
        {
            Assert.IsTrue(Enum.TryParse<UnitVariant>((string)unit["variant"]!, true, out var variant), "variant of " + unit["id"]);
            var look = unit["look"]!;
            return new UnitVisual
            {
                Id = (string)unit["id"]!,
                Type = (string)unit["type"]!,
                X = (int)unit["x"]!,
                Level = (int)unit["level"]!,
                Width = 1,
                Height = 1,
                Variant = variant,
                Occupied = (bool)unit["occupied"]!,
                Inside = (bool)unit["inside"]!,
                InteriorSeed = look.Type == JTokenType.Null ? 0 : unchecked((int)(uint)(long)look),
                HasInteriorSeed = look.Type != JTokenType.Null,
                Leased = (bool)unit["leased"]!,
                // `listed` is left out for types that cannot be listed; planUnit reads that as listed.
                Listed = unit["listed"]!.Type == JTokenType.Null || (bool)unit["listed"]!,
                Crewless = !(bool)unit["staffed"]!,
                Garbage = (byte)Math.Min(255, (int)unit["garbage"]!),
            };
        }

        /// <summary>The venue state LayoutBuilder works out, from the fixture's serving, hours and step.</summary>
        static UnitVisual WithVenueState(UnitVisual visual, JToken unit)
        {
            var hours = unit["hours"]!;
            visual.Closed = UnitPlan.IsVenueClosed(visual.Type, (bool)unit["serving"]!,
                hours.Type == JTokenType.Null ? -1 : (int)hours["open"]!,
                hours.Type == JTokenType.Null ? -1 : (int)hours["close"]!,
                (double)unit["step"]!);
            return UnitPlan.WithMarks(visual);
        }

        static UnitVisual Unit(string type, int level, byte category = 0) => new UnitVisual
        {
            Id = "u1",
            Type = type,
            X = 10,
            Level = level,
            Width = 1,
            Height = 1,
            Category = category,
        };

        [TestCaseSource(nameof(States))]
        public void MatchesTheTypeScriptSpriteFor(string name)
        {
            var catalog = TestCatalog.Instance;
            foreach (var unit in (JArray)Fixture[name]!)
            {
                var visual = WithVenueState(VisualOf(unit), unit);
                var id = visual.Id + " (" + visual.Type + ") at step " + (double)unit["step"]!;
                Assert.IsTrue(UnitPlan.IsPlacedUnit(visual.Type), id + " is a placed unit");
                var picked = UnitPlan.PickSprite(visual);
                Assert.AreEqual((string)unit["subject"]!, picked.Subject, id + " subject");
                Assert.AreEqual((string)unit["state"]!, picked.State, id + " state");
                Assert.AreEqual((bool)unit["bareRoom"]!, picked.BareRoom, id + " bare room");
                var availability = unit["availability"]!.Type == JTokenType.Null ? null : (string)unit["availability"]!;
                Assert.AreEqual(availability == "rent", visual.ForRent, id + " for rent");
                Assert.AreEqual(availability == "sale", visual.ForSale, id + " for sale");
                Assert.AreEqual((bool)unit["noAccess"]!, visual.Disconnected, id + " no access");
                var piled = unit["drawnGarbage"]!;
                Assert.AreEqual(piled.Type == JTokenType.Null ? 0 : (int)piled, (int)visual.Garbage, id + " garbage");

                // A state whose art shows people is drawn from its people-free state (PersonArt).
                var drawn = PersonArt.UnitStateShowsAPerson(picked.State) ? PersonArt.PeopleFreeState(picked.State) : picked.State;
                var sprites = UnitPlan.SpritesOf(visual, catalog);
                Assert.AreEqual(picked.Subject + "/" + drawn + "_day", sprites.Day.IsNone ? "none" : catalog.IdOf(sprites.Day), id + " day sprite");
                Assert.AreEqual(picked.Subject + "/" + drawn + "_night", sprites.Night.IsNone ? "none" : catalog.IdOf(sprites.Night), id + " night sprite");
                Assert.AreEqual(picked.BareRoom, sprites.BareRoom, id + " bare room sprites");
            }
        }

        [Test]
        public void UndergroundUnitsUseTheUndergroundArt()
        {
            var catalog = TestCatalog.Instance;
            var buried = UnitPlan.SpritesOf(Unit("library", -2), catalog);
            Assert.IsTrue(buried.Buried);
            Assert.AreEqual("units/library/empty-underground_day", catalog.IdOf(buried.Day));
            Assert.AreEqual("units/library/empty-underground_night", catalog.IdOf(buried.Night));

            var above = UnitPlan.SpritesOf(Unit("library", 2), catalog);
            Assert.IsFalse(above.Buried);
            Assert.AreEqual("units/library/empty_day", catalog.IdOf(above.Day));

            // The subject decides, not the type: a data center borrows the medical center art and its underground copy.
            var dataCenter = UnitPlan.SpritesOf(Unit("data-center", -1), catalog);
            // Its "occupied" art shows the medical staff, so the closed copy is drawn.
            Assert.AreEqual("units/medical-center/closed-underground_day", catalog.IdOf(dataCenter.Day));

            // Art without windows has no underground copy.
            var cinema = UnitPlan.SpritesOf(Unit("cinema", -1), catalog);
            Assert.IsFalse(cinema.Buried);
            Assert.AreEqual("units/cinema/empty_day", catalog.IdOf(cinema.Day));

            Assert.AreEqual("open", UnitPlan.SpriteState("fast-food", false));
            Assert.AreEqual("busy", UnitPlan.SpriteState("fast-food", true));
            Assert.AreEqual("empty", UnitPlan.SpriteState("office", false));
            Assert.AreEqual("occupied", UnitPlan.SpriteState("office", true));
            Assert.IsFalse(UnitPlan.IsPlacedUnit("stairs"));
            Assert.IsFalse(UnitPlan.IsPlacedUnit("floor"));
        }

        [Test]
        public void ALookOfZeroIsStillALook()
        {
            // unitPlan.ts takes `unit.look ?? fixedSeed`, so a look of 0 seeds the room like any other.
            var office = Unit("office", 2);
            office.Occupied = true;
            office.Inside = true;
            office.Variant = UnitVariant.Occupied;
            Assert.AreEqual(("units/office", "occupied", false), Picked(office), "no look: the state sprite");
            office.HasInteriorSeed = true;
            Assert.AreEqual(("units/office", "empty", true), Picked(office), "a look of 0: the bare room");
        }

        static (string, string, bool) Picked(UnitVisual unit)
        {
            var picked = UnitPlan.PickSprite(unit);
            return (picked.Subject, picked.State, picked.BareRoom);
        }

        [Test]
        public void MissingSpriteGivesTheCategoryColor()
        {
            // A catalog with only the floor sprite: no unit has art in it.
            const string json = "{\"frames\":{\"structure/floor/day\":{\"frame\":{\"x\":0,\"y\":0,\"w\":12,\"h\":48}}}}";
            var catalog = AtlasCatalog.Parse(new[] { ("structure", json, 12, 48) });

            var expected = new (byte category, uint color)[]
            {
                (1, BoxInstance.Rgba(0xa0, 0xa0, 0xa0)),
                (2, BoxInstance.Rgba(0x8a, 0xa0, 0xb8)),
                (3, BoxInstance.Rgba(0xb4, 0x8a, 0xb4)),
                (4, BoxInstance.Rgba(0xd0, 0x7a, 0x5a)),
                (5, BoxInstance.Rgba(0x9b, 0xb5, 0x8a)),
                (0, BoxInstance.Rgba(0xb0, 0xb0, 0xb0)),
            };
            foreach (var (category, color) in expected)
            {
                var sprites = UnitPlan.SpritesOf(Unit("cinema", 2, category), catalog);
                Assert.IsTrue(sprites.Day.IsNone, "no art for category " + category);
                Assert.AreEqual(color.ToString("x8"), sprites.FlatColor.ToString("x8"), "category " + category);
            }

            Assert.AreEqual(BoxInstance.Rgba(0xc9, 0xa2, 0x7a), UnitPlan.CategoryColor("residential"));
            Assert.AreEqual(BoxInstance.Rgba(0x8a, 0xa0, 0xb8), UnitPlan.CategoryColor("offices"));
            Assert.AreEqual(BoxInstance.Rgba(0xb0, 0xb0, 0xb0), UnitPlan.CategoryColor("structure"));
        }
    }
}
