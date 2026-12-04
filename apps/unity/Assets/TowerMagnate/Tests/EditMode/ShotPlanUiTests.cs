using System;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The <c>ui</c> object of a shot (the spec's "Screenshots" section).</summary>
    public sealed class ShotPlanUiTests
    {
        const string SpecExample = @"{
  ""screen"": ""game"",
  ""tool"": ""office"",
  ""category"": ""offices-and-housing"",
  ""pointer"": [120.5, 12],
  ""drag"": [[100, 12], [140, 12]],
  ""open"": [""finance"", ""map"", ""unit:u12"", ""person:p77"", ""shaft:s3"", ""avisos"", ""menu"", ""settings""],
  ""overlay"": ""evaluation"",
  ""dialog"": ""fire"",
  ""notices"": [""unitRented""],
  ""size"": 1.0
}";

        static string Plan(string name, string? ui) =>
            @"{ ""shots"": [ { ""name"": """ + name + @""", ""tower"": ""vertical-slice"", ""hour"": 12, ""center"": [145, 18]"
            + (ui != null ? @", ""ui"": " + ui : "")
            + " } ] }";

        [Test]
        public void ParsesTheSpecExample()
        {
            var ui = ShotPlan.Parse(Plan("u-example", SpecExample)).Shots[0].Ui;
            Assert.IsNotNull(ui);
            Assert.AreEqual("game", ui!.Screen);
            Assert.AreEqual("office", ui.Tool);
            Assert.AreEqual("offices-and-housing", ui.Category);
            CollectionAssert.AreEqual(new[] { 120.5f, 12f }, ui.Pointer);
            Assert.AreEqual(2, ui.Drag!.Length);
            CollectionAssert.AreEqual(new[] { 100f, 12f }, ui.Drag[0]);
            CollectionAssert.AreEqual(new[] { 140f, 12f }, ui.Drag[1]);
            CollectionAssert.AreEqual(new[] { "finance", "map", "unit:u12", "person:p77", "shaft:s3", "avisos", "menu", "settings" }, ui.Open);
            Assert.AreEqual("evaluation", ui.Overlay);
            Assert.AreEqual("fire", ui.Dialog);
            CollectionAssert.AreEqual(new[] { "unitRented" }, ui.Notices);
            Assert.AreEqual(1.0f, ui.Size);
        }

        [Test]
        public void DefaultsOfAnEmptyUiObject()
        {
            var ui = ShotPlan.Parse(Plan("u-empty", "{}")).Shots[0].Ui!;
            Assert.AreEqual("game", ui.Screen);
            Assert.AreEqual("inspect", ui.Tool);
            Assert.IsNull(ui.Category);
            Assert.IsNull(ui.Pointer);
            Assert.IsNull(ui.Drag);
            Assert.IsEmpty(ui.Open);
            Assert.AreEqual("normal", ui.Overlay);
            Assert.IsNull(ui.Dialog);
            Assert.IsEmpty(ui.Notices);
            Assert.AreEqual(1.0f, ui.Size);
        }

        [Test]
        public void AShotWithoutUiHasNone()
        {
            Assert.IsNull(ShotPlan.Parse(Plan("u-none", null)).Shots[0].Ui);
        }

        [Test]
        public void UnknownScreenNamesTheShot()
        {
            var error = Assert.Throws<FormatException>(() => ShotPlan.Parse(Plan("u-bad-screen", @"{ ""screen"": ""lobby"" }")));
            StringAssert.Contains("u-bad-screen", error!.Message);
            StringAssert.Contains("lobby", error.Message);
        }

        [Test]
        public void UnknownOverlayNamesTheShot()
        {
            var error = Assert.Throws<FormatException>(() => ShotPlan.Parse(Plan("u-bad-overlay", @"{ ""overlay"": ""heat"" }")));
            StringAssert.Contains("u-bad-overlay", error!.Message);
            StringAssert.Contains("heat", error.Message);
        }

        [Test]
        public void SizeOutsideTheSettingsNamesTheShot()
        {
            var error = Assert.Throws<FormatException>(() => ShotPlan.Parse(Plan("u-bad-size", @"{ ""size"": 1.1 }")));
            StringAssert.Contains("u-bad-size", error!.Message);
            foreach (var size in UiScale.SizeSettings)
            {
                Assert.DoesNotThrow(() => ShotPlan.Parse(Plan("u-size", @"{ ""size"": " + size.ToString(System.Globalization.CultureInfo.InvariantCulture) + " }")));
            }
        }

        [Test]
        public void BadPointerOrDragNamesTheShot()
        {
            StringAssert.Contains("u-bad-pointer", Assert.Throws<FormatException>(() => ShotPlan.Parse(Plan("u-bad-pointer", @"{ ""pointer"": [1] }")))!.Message);
            StringAssert.Contains("u-bad-drag", Assert.Throws<FormatException>(() => ShotPlan.Parse(Plan("u-bad-drag", @"{ ""drag"": [[1, 2]] }")))!.Message);
        }

        [Test]
        public void ScreensAndOverlaysAreTheSpecLists()
        {
            CollectionAssert.AreEqual(
                new[] { "game", "login", "register", "connecting", "loading", "stale", "cannotPlay", "failed", "tooSmall", "gallery" },
                UiShotSpec.Screens);
            CollectionAssert.AreEqual(new[] { "normal", "evaluation", "price", "hotel", "noise", "dirt" }, UiShotSpec.Overlays);
        }
    
        [TestCase("finance", "finance", null, null)]
        [TestCase("unit:u12", "unit", "u12", null)]
        [TestCase("shaft:auto:cars", "shaft", "auto", "cars")]
        [TestCase("person:p77:a:b", "person", "p77", "a:b")]
        public void DriverSplitsOpenTokens(string token, string prefix, string? target, string? rest)
        {
            Assert.AreEqual((prefix, target, rest), UiDriver.Split(token));
        }

        [Test]
        public void DriverResolvesAutoAndPassesTheRest()
        {
            var frame = new RenderFrame { People = new[] { new PersonRecord { id = 77 } }, PeopleCount = 1 };
            var driver = new UiDriver(() => frame, _ => { }, () => { });
            var opened = new List<(string?, string?)>();
            driver.OnOpen("person", (target, rest) => opened.Add((target, rest)));
            driver.Apply(new UiShotSpec { Open = new List<string> { "person:auto:card", "person:p3", "person:auto" } });
            CollectionAssert.AreEqual(new[] { ("p77", "card"), ("p3", (string?)null), ("p77", (string?)null) }, opened);
        }

        [Test]
        public void DriverAppliesTheDefaultsWithoutHandlers()
        {
            var sizes = new List<float>();
            var resets = 0;
            var driver = new UiDriver(() => null, sizes.Add, () => resets++);
            driver.Apply(new UiShotSpec { Size = 1.15f });
            CollectionAssert.AreEqual(new[] { 1.15f }, sizes);
            Assert.AreEqual(1, resets);
        }

        [Test]
        public void DriverNamesTheFieldNothingHandles()
        {
            var driver = new UiDriver(() => null, _ => { }, () => { });
            var error = Assert.Throws<ArgumentException>(() => driver.Apply(new UiShotSpec { Screen = "login" }));
            StringAssert.Contains("screen", error!.Message);
            StringAssert.Contains("login", error.Message);
            error = Assert.Throws<ArgumentException>(() => driver.Apply(new UiShotSpec { Open = new List<string> { "finance" } }));
            StringAssert.Contains("open", error!.Message);
            StringAssert.Contains("finance", error.Message);
            error = Assert.Throws<ArgumentException>(() => driver.Apply(new UiShotSpec { Overlay = "price" }));
            StringAssert.Contains("overlay", error!.Message);
            StringAssert.Contains("price", error.Message);
        }

        [Test]
        public void DriverReplacesAHandlerRegisteredAgain()
        {
            var driver = new UiDriver(() => null, _ => { }, () => { });
            var shown = new List<string>();
            driver.OnScreen("login", () => shown.Add("first"));
            driver.OnScreen("login", () => shown.Add("second"));
            driver.Apply(new UiShotSpec { Screen = "login" });
            CollectionAssert.AreEqual(new[] { "second" }, shown);
        }

        [Test]
        public void DriverGivesThePointerToEveryListener()
        {
            var driver = new UiDriver(() => null, _ => { }, () => { });
            var heard = new List<(string, float, float)>();
            driver.OnPointer((x, y) => heard.Add(("ruler", x, y)));
            driver.OnPointer((x, y) => heard.Add(("tool", x, y)));
            driver.Apply(new UiShotSpec { Pointer = new[] { 120.5f, 158f } });
            CollectionAssert.AreEqual(new[] { ("ruler", 120.5f, 158f), ("tool", 120.5f, 158f) }, heard);
        }

        [Test]
        public void DriverRunsEveryResetBeforeTheSpec()
        {
            var driver = new UiDriver(() => null, _ => { }, () => { });
            var steps = new List<string>();
            driver.OnReset("gallery", () => steps.Add("close gallery"));
            driver.OnReset("menu", () => steps.Add("close menu"));
            driver.OnReset("menu", () => steps.Add("close menu again"));
            driver.OnOpen("menu", (_, _) => steps.Add("open menu"));
            driver.Apply(new UiShotSpec { Open = new List<string> { "menu" } });
            CollectionAssert.AreEquivalent(new[] { "close gallery", "close menu again", "open menu" }, steps);
            Assert.AreEqual("open menu", steps[steps.Count - 1]);
        }
    }
}
