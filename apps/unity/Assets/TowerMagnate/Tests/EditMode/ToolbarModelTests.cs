using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of the web's toolbarModel.test.ts against the C# catalog.</summary>
    public sealed class ToolbarModelTests
    {
        /// <summary>The table of docs/design/ui.md section 5.3, as toolbarModel.test.ts has it: unit, size, price, stars.</summary>
        static readonly (string Category, (string Unit, string Size, string Price, int Stars)[] Rows)[] DesignTable =
        {
            ("structure", new[]
            {
                ("floor", "1 x 1 casilleros", "$500 por casillero", 1),
                ("lobby", "1 x 1, 2 o 3 casilleros", "$5.000 por casillero", 1),
            }),
            ("transport", new[]
            {
                ("stairs", "8 casilleros, une 2 pisos", "$5.000", 1),
                ("escalator", "8 casilleros, une 2 pisos", "$20.000", 1),
                ("standard-elevator", "Hueco de 4, hasta 30 pisos", "$280.000 con una cabina, $80.000 por cabina extra", 1),
                ("service-elevator", "Hueco de 4, hasta 30 pisos", "$150.000 con una cabina, $50.000 por cabina extra", 2),
                ("express-elevator", "Hueco de 6", "$850.000 con una cabina, $250.000 por cabina extra", 3),
            }),
            ("offices-and-housing", new[]
            {
                ("office", "9 x 1 casilleros", "$40.000", 1),
                ("condo", "16 x 1 casilleros", "$80.000", 1),
            }),
            ("hotel", new[]
            {
                ("single-room", "4 x 1 casilleros", "$20.000", 2),
                ("double-room", "6 x 1 casilleros", "$50.000", 2),
                ("suite", "10 x 1 casilleros", "$150.000", 2),
                ("housekeeping", "15 x 1 casilleros", "$50.000", 2),
            }),
            ("commerce-and-entertainment", new[]
            {
                ("fast-food", "16 x 1 casilleros", "$100.000", 1),
                ("restaurant", "24 x 1 casilleros", "$200.000", 3),
                ("retail-shop", "12 x 1 casilleros", "$100.000", 3),
                ("cinema", "31 x 2 casilleros", "$500.000", 3),
                ("party-hall", "24 x 2 casilleros", "$100.000", 3),
            }),
            ("services", new[]
            {
                ("obrador", "15 x 1 casilleros", "$80.000", 1),
                ("garden", "12 x 1 casilleros", "$60.000", 1),
                ("security", "16 x 1 casilleros", "$100.000", 2),
                ("cleaning-room", "15 x 1 casilleros", "$60.000", 2),
                ("lounge", "10 x 1 casilleros", "$80.000", 2),
                ("gym", "15 x 1 casilleros", "$150.000", 2),
                ("coworking", "12 x 1 casilleros", "$120.000", 2),
                ("terrace", "12 x 1 casilleros", "$80.000", 2),
                ("medical-center", "26 x 1 casilleros", "$500.000", 3),
                ("parking-ramp", "16 x 1 casilleros", "$50.000", 3),
                ("parking-space", "4 x 1 casilleros", "$3.000", 3),
                ("recycling-center", "25 x 2 casilleros", "$500.000", 3),
                ("library", "15 x 1 casilleros", "$150.000", 3),
                ("daycare", "16 x 1 casilleros", "$200.000", 3),
                ("spa", "10 x 1 casilleros", "$300.000", 3),
                ("viewpoint", "10 x 1 casilleros", "$250.000", 3),
                ("rooftop-pool", "16 x 1 casilleros", "$400.000", 3),
                ("subway-station", "30 x 3 casilleros", "$3.000.000", 4),
                ("data-center", "26 x 1 casilleros", "$800.000", 4),
                ("helipad", "16 x 1 casilleros", "$1.200.000", 4),
                ("cathedral", "28 x 4 casilleros", "$35.000.000", 5),
            }),
        };

        static StringTable Strings => StringTableTests.Table;

        static IEnumerable<TestCaseData> Rows() =>
            DesignTable.SelectMany(category => category.Rows.Select(row => new TestCaseData(row.Unit, row.Size, row.Price, row.Stars)));

        [Test]
        public void CategoriesFollowTheDesignOrder()
        {
            CollectionAssert.AreEqual(DesignTable.Select(entry => entry.Category).ToArray(), ToolbarModel.Categories.Select(category => category.Id).ToArray());
        }

        [Test]
        public void EachCategoryListsItsToolsInTheDesignOrder()
        {
            foreach (var (id, rows) in DesignTable)
            {
                var category = ToolbarModel.Categories.Single(entry => entry.Id == id);
                CollectionAssert.AreEqual(rows.Select(row => row.Unit).ToArray(), category.Tools.Select(tool => tool.Id).ToArray(), id);
            }
        }

        [Test]
        public void EveryCatalogUnitShowsExactlyOnce()
        {
            var shown = ToolbarModel.Categories.SelectMany(category => category.Tools).Select(tool => tool.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            var catalog = Units.UnitTypes.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(catalog, shown);
        }

        [Test]
        public void ServicesHasTwentyOneTools()
        {
            Assert.AreEqual(21, ToolbarModel.Categories.Single(category => category.Id == "services").Tools.Count);
        }

        [TestCaseSource(nameof(Rows))]
        public void ToolTextsComeFromTheCatalog(string unit, string size, string price, int stars)
        {
            var tool = ToolbarModel.Tool(unit);
            Assert.AreEqual(size, ToolbarModel.SizeText(Strings, tool), "size");
            Assert.AreEqual(price, ToolbarModel.PriceDetailText(Strings, tool), "price");
            Assert.AreEqual(stars, tool.UnlockStars, "stars");
            Assert.AreEqual("unit." + unit, tool.NameKey);
            Assert.IsTrue(Strings.Has(tool.NameKey), tool.NameKey);
        }

        [Test]
        public void TilePriceIsOneUnitOneCellOrAShaftWithItsFirstCar()
        {
            Assert.AreEqual("$40.000", ToolbarModel.PriceText(ToolbarModel.Tool("office")));
            Assert.AreEqual("$500", ToolbarModel.PriceText(ToolbarModel.Tool("floor")));
            Assert.AreEqual("$280.000", ToolbarModel.PriceText(ToolbarModel.Tool("standard-elevator")));
            Assert.AreEqual(280000, ToolbarModel.Tool("standard-elevator").Price);
        }

        [Test]
        public void SizesComeFromTheCatalog()
        {
            var cinema = ToolbarModel.Tool("cinema");
            Assert.AreEqual(31, cinema.Width);
            Assert.AreEqual(2, cinema.Height);
        }

        [Test]
        public void LockedByStars()
        {
            Assert.IsTrue(ToolbarModel.Locked(ToolbarModel.Tool("suite"), 1));
            Assert.IsFalse(ToolbarModel.Locked(ToolbarModel.Tool("suite"), 2));
            Assert.IsFalse(ToolbarModel.Locked(ToolbarModel.Tool("cathedral"), 6));
            Assert.IsTrue(ToolbarModel.Locked(ToolbarModel.Tool("cathedral"), 4));
        }

        [Test]
        public void UnlockedLeavesOutLockedTools()
        {
            var hotel = ToolbarModel.Unlocked(ToolbarModel.Category("hotel")!, 1);
            Assert.AreEqual(0, hotel.Count);
            var offices = ToolbarModel.Unlocked(ToolbarModel.Category("offices-and-housing")!, 1);
            Assert.IsTrue(offices.Any(tool => tool.Id == "office"));
            Assert.IsFalse(offices.Any(tool => tool.Id == "suite"));
            foreach (var category in ToolbarModel.Categories)
            {
                foreach (var tool in ToolbarModel.Unlocked(category, 3)) Assert.LessOrEqual(tool.UnlockStars, 3, tool.Id);
            }
            Assert.AreEqual(ToolbarModel.Category("hotel")!.Tools.Count, ToolbarModel.Unlocked(ToolbarModel.Category("hotel")!, 6).Count);
        }

        [Test]
        public void VisibleCategoriesDropEmptyOnes()
        {
            var visible = ToolbarModel.VisibleCategories(0);
            foreach (var category in visible) Assert.Greater(ToolbarModel.Unlocked(category, 0).Count, 0, category.Id);
            Assert.IsFalse(visible.Any(category => category.Id == "hotel"));
            Assert.Less(visible.Count, ToolbarModel.Categories.Count);
        }

        [Test]
        public void AllCategoriesVisibleAtSixStars()
        {
            CollectionAssert.AreEqual(
                ToolbarModel.Categories.Select(category => category.Id).ToArray(),
                ToolbarModel.VisibleCategories(6).Select(category => category.Id).ToArray());
        }

        [Test]
        public void FixedToolsAreNeverLocked()
        {
            CollectionAssert.AreEqual(new[] { ToolIds.Inspect, ToolIds.Bulldozer, ToolIds.Hand }, ToolbarModel.FixedTools.Select(tool => tool.Id).ToArray());
            foreach (var tool in ToolbarModel.FixedTools)
            {
                Assert.IsFalse(ToolbarModel.Locked(tool, 1), tool.Id);
                Assert.AreEqual("tool." + tool.Id, tool.NameKey);
                Assert.IsTrue(Strings.Has(tool.NameKey), tool.NameKey);
            }
        }

        [Test]
        public void TooltipIsNameAndPriceThenSize()
        {
            Assert.AreEqual("Oficina: $40.000\n9 x 1 casilleros", ToolbarModel.TooltipText(Strings, ToolbarModel.Tool("office")));
            Assert.AreEqual("Topadora", ToolbarModel.TooltipText(Strings, ToolbarModel.Tool(ToolIds.Bulldozer)));
        }

        [Test]
        public void ShortNamesWhenTheyExist()
        {
            Assert.AreEqual("tool.short.bulldozer", ToolbarModel.Tool(ToolIds.Bulldozer).ShortNameKey);
            Assert.AreEqual("tool.short.single-room", ToolbarModel.Tool("single-room").ShortNameKey);
            Assert.IsNull(ToolbarModel.Tool("office").ShortNameKey);
            Assert.AreEqual("Hab. simple", ToolbarModel.TileName(Strings, ToolbarModel.Tool("single-room")));
            Assert.AreEqual("Oficina", ToolbarModel.TileName(Strings, ToolbarModel.Tool("office")));
            Assert.AreEqual("Servic.", ToolbarModel.CategoryShortName(Strings, "services"));
            Assert.AreEqual("Hotel", ToolbarModel.CategoryShortName(Strings, "hotel"));
        }

        [Test]
        public void ShortNameKeysMatchTheTable()
        {
            const string prefix = "tool.short.";
            var inTable = Strings.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            var named = ToolbarModel.FixedTools.Concat(ToolbarModel.Categories.SelectMany(category => category.Tools))
                .Select(tool => tool.ShortNameKey).Where(key => key != null).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(inTable, named);
        }

        [Test]
        public void LobbyOffersOneTwoAndThreeFloors()
        {
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ToolbarModel.LobbyHeights);
        }

        [Test]
        public void EveryToolHasAnIcon()
        {
            foreach (var tool in ToolbarModel.FixedTools.Concat(ToolbarModel.Categories.SelectMany(category => category.Tools)))
            {
                Assert.IsTrue(IconPaths.All.ContainsKey(tool.Icon), tool.Id + " icon " + tool.Icon);
            }
            CollectionAssert.AreEqual(new[] { "lupa", "topa", "mano" }, ToolbarModel.FixedTools.Select(tool => tool.Icon).ToArray());
        }

        [Test]
        public void CategoryOfAUnitTool()
        {
            Assert.AreEqual("hotel", ToolbarModel.Tool("suite").Category);
            Assert.IsNull(ToolbarModel.Tool(ToolIds.Hand).Category);
            Assert.IsFalse(ToolbarModel.TryTool("no-such-tool", out _));
        }
    }
}
