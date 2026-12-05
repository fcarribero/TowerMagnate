using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The HUD's layout at the four reference screen sizes. The panel draws into a RenderTexture of
    /// each size (UiRoot.TargetTexture), so the batch screen's own size does not matter.
    /// </summary>
    public sealed class UiLayoutTests
    {
        const float Tolerance = 0.01f;

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        RenderTexture? texture;

        // A UnityTest case from TestCaseSource must expect a null result, or NUnit refuses the IEnumerator.
        static IEnumerable<TestCaseData> Sizes()
        {
            yield return new TestCaseData(1280, 720).Returns(null);
            yield return new TestCaseData(1920, 1080).Returns(null);
            yield return new TestCaseData(2560, 1440).Returns(null);
            yield return new TestCaseData(3840, 2160).Returns(null);
        }

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null)
            {
                ui.TargetTexture = null;
                ui.ScreenSizeOverride = null;
            }
            if (bootstrap != null) bootstrap.TowerCamera.RenderSize = null;
            if (texture != null)
            {
                texture.Release();
                Object.Destroy(texture);
                texture = null;
            }
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            input.TearDown();
        }

        /// <summary>Loads the tower and draws the UI into a texture of the given size.</summary>
        IEnumerator Load(int width, int height)
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            // The values show once the tower runs; how long the load takes varies from run to run.
            for (var index = 0; index < 600 && bootstrap!.Frame?.Phase != HostPhase.Running; index++) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            var ui = UiRoot.Current;
            Assert.IsNotNull(ui, "the UI attached");
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            ui!.TargetTexture = texture;
            // The camera frames the view as a screen of the same size would, so the ruler lines up with it.
            bootstrap.TowerCamera.RenderSize = new Vector2Int(width, height);
            for (var index = 0; index < 5; index++) yield return null;
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator TopBarIsThirtyEightTallAtEachSize(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var bar = ui.TopBar.Root;
            Assert.AreEqual(8f, bar.worldBound.x, Tolerance, "x");
            Assert.AreEqual(8f, bar.worldBound.y, Tolerance, "y");
            Assert.AreEqual(38f, bar.worldBound.height, Tolerance, "height");
            Assert.AreEqual(ui.SizeUi.x - 16f, bar.worldBound.width, Tolerance, "width");
            var blocks = ui.TopBar.ShownBlocks();
            Assert.GreaterOrEqual(blocks.Count, 6, "logo, date, money, population, stars and weather show");
            foreach (var block in blocks)
            {
                // The save-failing and offline tags are centered on the bar, as the web's are.
                if (!(block is Shadowed)) continue;
                Assert.AreEqual(8f, block.worldBound.y, Tolerance, block.name + " top");
                Assert.AreEqual(38f, block.worldBound.height, Tolerance, block.name + " height");
            }
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator TopBarBlocksDoNotOverlap(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var blocks = ui.TopBar.ShownBlocks();
            Assert.GreaterOrEqual(blocks.Count, 6, "logo, date, money, population, stars and weather show");
            for (var index = 0; index < blocks.Count; index++)
            {
                var bound = blocks[index].worldBound;
                Assert.Greater(bound.width, 0f, blocks[index].name + " is laid out");
                Assert.GreaterOrEqual(bound.xMin, 8f - Tolerance, blocks[index].name + " starts inside the bar");
                Assert.LessOrEqual(bound.xMax, ui.SizeUi.x - 8f + Tolerance, blocks[index].name + " ends inside the bar");
                if (index == 0) continue;
                var before = blocks[index - 1].worldBound;
                Assert.GreaterOrEqual(bound.xMin - before.xMax, 6f - Tolerance, blocks[index - 1].name + " and " + blocks[index].name + " are 6 apart or more");
            }
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator BuildBarAreaIsHundredTallAndNewsLineTwentySeven(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var size = ui.SizeUi;
            // Layout snaps edges to screen pixels: at 1.5, 27 UI pixels are 40.5 screen pixels.
            var pixel = 1f / ui.Scale + Tolerance;
            var news = ui.BottomChrome.NewsLineSlot.worldBound;
            Assert.AreEqual(0f, news.x, pixel, "news line x");
            Assert.AreEqual(size.x, news.width, pixel, "news line width");
            Assert.AreEqual(27f, news.height, pixel, "news line height");
            Assert.AreEqual(size.y, news.yMax, pixel, "the news line sits on the bottom edge");

            var bar = ui.BottomChrome.BuildBarSlot.worldBound;
            Assert.AreEqual(8f, bar.x, pixel, "build bar x");
            Assert.AreEqual(size.x - 16f, bar.width, pixel, "build bar width");
            Assert.AreEqual(100f, bar.height, pixel, "build bar height");
            Assert.AreEqual(news.yMin - 8f, bar.yMax, pixel, "the build bar ends 8 above the news line");

            var soil = ui.BottomChrome.SoilStrip.worldBound;
            Assert.AreEqual(0f, soil.x, pixel, "soil x");
            Assert.AreEqual(size.x, soil.width, pixel, "soil width");
            Assert.AreEqual(size.y - 135f, soil.y, pixel, "soil top");
            Assert.AreEqual(108f, soil.height, pixel, "soil height");
            Assert.AreEqual(PickingMode.Position, ui.BottomChrome.SoilStrip.pickingMode, "clicks on the soil never reach the tower");
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator CameraInsetIsHundredThirtyFiveTimesScale(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            Assert.AreEqual(135f * ui.Scale, bootstrap!.TowerCamera.BottomInsetPixels, Tolerance);
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator RulerTagsSitOnTheirFloors(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var cam = bootstrap!.TowerCamera;
            // A view of the lobby, then one high up, so labels of both kinds show.
            foreach (var centerY in new[] { 8f, 300f })
            {
                cam.CenterOn(187.5f, centerY);
                yield return null;
                yield return null;
                var size = ui.SizeUi;
                var viewBottom = size.y - 135f;
                var tags = new List<(VisualElement Tag, int Level)>();
                foreach (var side in new[] { LevelRulerPresenter.Side.Left, LevelRulerPresenter.Side.Right })
                {
                    tags.Clear();
                    ui.Ruler.ShownTags(side, tags);
                    // Levels with any part in the tower view (y 0 to H - 135).
                    var expected = 0;
                    for (var level = WorldMap.LowestLevel; level <= WorldMap.HighestLevel; level++)
                    {
                        if (level == 0) continue;
                        var top = PanelY(cam, ui, WorldMap.FloorY(level) + WorldMap.FloorHeight);
                        var bottom = PanelY(cam, ui, WorldMap.FloorY(level));
                        if (bottom > 0f && top < viewBottom) expected++;
                    }
                    Assert.AreEqual(expected, tags.Count, side + " shows one tag per level in view at y " + centerY);
                    Assert.Greater(tags.Count, 5, side + " has tags");
                    foreach (var (tag, level) in tags)
                    {
                        var center = PanelY(cam, ui, WorldMap.FloorY(level) + WorldMap.FloorHeight / 2f);
                        Assert.AreEqual(center, tag.worldBound.center.y, 1f, side + " tag of level " + level);
                        if (side == LevelRulerPresenter.Side.Left) Assert.AreEqual(8f, tag.worldBound.xMin, Tolerance, "left tag x");
                        else Assert.AreEqual(size.x - 8f, tag.worldBound.xMax, Tolerance, "right tag x");
                        Assert.GreaterOrEqual(tag.worldBound.width, 20f - Tolerance, "tags are 20 wide or more");
                        var marked = level == 1 || (level > 0 && level % 15 == 0);
                        Assert.AreEqual(marked, tag.ClassListContains(LevelRulerPresenter.MarkUssClassName), "yellow mark on level " + level);
                        if (!tag.ClassListContains(LevelRulerPresenter.HoverUssClassName))
                        {
                            var expectedColor = marked ? new Color32(0xff, 0xd4, 0x00, 0xff) : new Color32(0xff, 0xff, 0xff, 0xff);
                            Assert.AreEqual(expectedColor, (Color32)tag.resolvedStyle.color, "number color on level " + level);
                            Assert.AreEqual(Color.clear.a, tag.resolvedStyle.backgroundColor.a, "no box on level " + level);
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator PointerGateSeesTheSoilAndNotTheView()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            // The start screen covers the view until the tower runs.
            for (var index = 0; index < 600 && bootstrap!.Frame?.Phase != HostPhase.Running; index++) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            yield return null;
            var ui = UiRoot.Current!;
            Assert.AreEqual(StartScreen.None, ui.StartScreen.Shown, "no start screen over the view");
            // The batch screen is 640 x 480, under the UI's minimum; the scale follows 1280 x 720 instead.
            ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return null;
            yield return null;
            Assert.IsNotNull(CameraInput.PointerBlocked, "the gate is CameraInput's PointerBlocked");

            yield return MoveTo(mouse, ui, ui.BottomChrome.SoilStrip.worldBound.center);
            Assert.IsTrue(ui.Pointer.OverUi, "over the soil strip");
            Assert.IsTrue(CameraInput.PointerBlocked!(), "the camera leaves the wheel to the UI");
            ui.Pointer.DragStartedInWorld = true;
            Assert.IsFalse(CameraInput.PointerBlocked!(), "a drag from the view keeps going");
            ui.Pointer.DragStartedInWorld = false;

            yield return MoveTo(mouse, ui, ui.BottomChrome.NewsLineSlot.worldBound.center);
            Assert.IsTrue(ui.Pointer.OverUi, "over the news line");

            yield return MoveTo(mouse, ui, new Vector2(ui.BottomChrome.SoilStrip.worldBound.center.x, ui.BottomChrome.SoilStrip.worldBound.yMin - 40f));
            Assert.IsFalse(ui.Pointer.OverUi, "the tower view");
            Assert.IsFalse(CameraInput.PointerBlocked!(), "the camera takes the wheel");
            Assert.IsNotNull(ui.Ruler.HoveredLevel, "a level is under the pointer");

            yield return MoveTo(mouse, ui, new Vector2(12f, ui.BottomChrome.SoilStrip.worldBound.yMin - 40f));
            Assert.IsFalse(ui.Pointer.OverUi, "the ruler lets the pointer through");
        }

        [UnityTest]
        public IEnumerator BuildBarFitsAt1280()
        {
            yield return Load(1280, 720);
            var ui = UiRoot.Current!;
            var bar = ui.BuildBar;
            bar.OpenCategory("services");
            yield return null;
            yield return null;

            // Layout snaps edges to screen pixels: at 1.5, 147 UI pixels are 220.5 screen pixels.
            var pixel = 1f / ui.Scale + Tolerance;
            var slot = ui.BottomChrome.BuildBarSlot.worldBound;
            var fixedTools = bar.FixedTools.worldBound;
            var tabs = bar.Tabs.worldBound;
            var row = bar.ToolRow.worldBound;
            var detail = bar.DetailBox.worldBound;
            var zoom = bar.Zoom.worldBound;
            foreach (var (name, bound) in new[] { ("fixed tools", fixedTools), ("tabs", tabs), ("tool row", row), ("detail box", detail), ("zoom", zoom) })
            {
                Assert.Greater(bound.width, 0f, name + " is laid out");
                Assert.GreaterOrEqual(bound.xMin, slot.xMin - pixel, name + " starts inside the bar");
                Assert.LessOrEqual(bound.xMax, slot.xMax + pixel, name + " ends inside the bar");
                Assert.LessOrEqual(bound.yMax, slot.yMax + pixel, name + " ends above the news line");
            }
            Assert.AreEqual(slot.yMax, row.yMax, 1f, "the tool row sits on the bar's bottom");
            Assert.GreaterOrEqual(row.yMin, slot.yMin - pixel, "the tool row and its tabs fit in 100");
            Assert.LessOrEqual(tabs.yMax, row.yMin + pixel, "the tabs sit on the tool row");
            Assert.GreaterOrEqual(tabs.yMin, slot.yMin - pixel, "the tabs start inside the bar");
            Assert.GreaterOrEqual(row.xMin - fixedTools.xMax, 6f - pixel, "the fixed tools and the tool row are 6 apart");
            Assert.GreaterOrEqual(detail.xMin - row.xMax, 6f - pixel, "the tool row and the detail box are 6 apart");
            Assert.GreaterOrEqual(zoom.xMin - detail.xMax, 6f - pixel, "the detail box and the zoom are 6 apart");
            Assert.AreEqual(147f, detail.width, pixel, "detail box width");

            var tabList = bar.TabElements;
            Assert.AreEqual(6, tabList.Count, "six tabs");
            Assert.AreEqual(row.xMin + 10f, tabList[0].worldBound.xMin, pixel, "the tabs start 10 in from the row");
            for (var index = 0; index < tabList.Count; index++)
            {
                var tab = tabList[index].worldBound;
                Assert.LessOrEqual(tab.xMax, row.xMax + pixel, "tab " + index + " ends over the row");
                if (index > 0) Assert.AreEqual(tabList[index - 1].worldBound.xMax - 2f, tab.xMin, pixel, "tab " + index + " overlaps the one before by a border");
            }

            var tiles = bar.ShownTiles();
            Assert.AreEqual(21, tiles.Count, "Servicios shows 21 tools");
            Assert.AreEqual(75f, tiles[0].worldBound.width, pixel, "tile width");
            foreach (var button in bar.ZoomButtons)
            {
                Assert.AreEqual(29f, button.worldBound.width, pixel, "zoom button width");
                Assert.AreEqual(25f, button.worldBound.height, pixel, "zoom button height");
            }
            Assert.Greater(bar.ToolRow.contentContainer.worldBound.width, bar.ToolRow.contentViewport.worldBound.width, "Servicios is wider than the row");

            // The wheel over the row scrolls it and leaves the camera alone. Pointer events need the
            // screen: the batch screen is 640 x 480, so the scale follows 1280 x 720 instead.
            ui.TargetTexture = null;
            ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            var mouse = InputSystem.AddDevice<Mouse>();
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            var previousMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            try
            {
                yield return null;
                yield return null;
                var before = bar.ToolRow.scrollOffset.x;
                var zoomBefore = bootstrap!.TowerCamera.UnitsPerPixel;
                yield return MoveTo(mouse, ui, bar.ToolRow.worldBound.center);
                Assert.IsTrue(ui.Pointer.OverUi, "the pointer is over the bar");
                input.Set(mouse.scroll, new Vector2(0f, -120f));
                yield return null;
                input.Set(mouse.scroll, Vector2.zero);
                for (var index = 0; index < 30; index++) yield return null;
                Assert.Greater(bar.ToolRow.scrollOffset.x, before, "the wheel scrolls the row");
                Assert.AreEqual(zoomBefore, bootstrap.TowerCamera.UnitsPerPixel, 1e-6f, "the camera keeps its zoom");
            }
            finally
            {
                updateMode.SetValue(null, previousMode);
            }
        }

        /// <summary>A build bar on its own panel with no frame, so it keeps the rating it starts with (1 star, a new game).</summary>
        static BuildBarPresenter FreshBuildBar(UiTestPanel panel, StringTable strings)
        {
            var slot = new VisualElement();
            slot.AddToClassList(BottomChromePresenter.BuildBarUssClassName);
            panel.Root.Add(slot);
            return new BuildBarPresenter(slot, strings, () => null, () => null, null, null);
        }

        static StringTable LoadStrings() => StringTable.Parse(Resources.Load<TextAsset>("Strings/es").text);

        [UnityTest]
        public IEnumerator FreshBuildBarShowsOnlyUnlockedTools()
        {
            var panel = new UiTestPanel(1280, 720, 1.5f);
            try
            {
                var bar = FreshBuildBar(panel, LoadStrings());
                yield return null;
                foreach (var category in ToolbarModel.Categories)
                {
                    Assert.AreEqual(ToolbarModel.Unlocked(category, 1).Count > 0, bar.TabShown(category.Id), category.Id + " tab at 1 star");
                    foreach (var tool in category.Tools)
                    {
                        Assert.AreEqual(tool.UnlockStars <= 1, bar.TileShown(tool.Id), tool.Id + " tile at 1 star");
                    }
                }
                Assert.IsFalse(bar.TabShown("hotel"), "the hotel has nothing unlocked at 1 star");
                bar.OpenCategory("hotel");
                Assert.AreNotEqual("hotel", bar.OpenCategoryId, "a hidden tab does not open");
                foreach (var tile in bar.ShownTiles())
                {
                    Assert.IsFalse(tile.ClassListContains("tm-buildbar__tile--locked"), "no tile has the locked class");
                    Assert.AreNotEqual(DisplayStyle.None, tile.GetFirstAncestorOfType<Shadowed>()!.resolvedStyle.display);
                }

                var changes = 0;
                bar.ToolChanged += _ => changes++;
                bar.Select("suite");
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool, "a locked tool is not picked");
                bar.Select("office");
                Assert.AreEqual("office", bar.CurrentTool, "an unlocked tool is picked");
                Assert.AreEqual(1, changes, "one change");
            }
            finally
            {
                panel.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator GainingAStarAddsItsTools()
        {
            var panel = new UiTestPanel(1280, 720, 1.5f);
            try
            {
                var bar = FreshBuildBar(panel, LoadStrings());
                yield return null;
                Assert.IsFalse(bar.TileShown("suite"));
                bar.SetStars(2);
                foreach (var category in ToolbarModel.Categories)
                {
                    foreach (var tool in category.Tools) Assert.AreEqual(tool.UnlockStars <= 2, bar.TileShown(tool.Id), tool.Id + " tile at 2 stars");
                    Assert.AreEqual(ToolbarModel.Unlocked(category, 2).Count > 0, bar.TabShown(category.Id), category.Id + " tab at 2 stars");
                }
                Assert.IsTrue(bar.TileShown("suite"), "the suite shows at 2 stars");
                bar.Select("suite");
                Assert.AreEqual("suite", bar.CurrentTool);
                bar.SetStars(1);
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool, "losing the star drops the tool");
                Assert.IsFalse(bar.TileShown("suite"));
            }
            finally
            {
                panel.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator LTAndHPickTheFixedToolsUnlessTheBarIsDisabled()
        {
            var panel = new UiTestPanel(1280, 720, 1.5f);
            try
            {
                var strings = LoadStrings();
                var bar = FreshBuildBar(panel, strings);
                var speed = new SpeedRowPresenter(strings, () => null, () => null, GameSpeeds.Slowest, null);
                var keys = new ShortcutMap(speed, () => false, () => false) { PickTool = bar.Select };
                keys.SetEscapeStep(EscStep.SelectLupa, () => bar.CurrentTool != ToolIds.Inspect, () => bar.BackToInspect());
                yield return null;

                keys.Dispatch(UiAction.ToolBulldozer);
                Assert.AreEqual(ToolIds.Bulldozer, bar.CurrentTool, "T picks the Topadora");
                keys.Dispatch(UiAction.ToolHand);
                Assert.AreEqual(ToolIds.Hand, bar.CurrentTool, "H picks the Manito");
                Assert.IsTrue(keys.RunEscape(), "Esc goes back to the Lupa");
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool);
                Assert.IsFalse(keys.RunEscape(), "nothing to do with the Lupa in use");
                keys.Dispatch(UiAction.ToolBulldozer);
                keys.Dispatch(UiAction.ToolInspect);
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool, "L picks the Lupa");

                bar.Enabled = false;
                keys.Dispatch(UiAction.ToolHand);
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool, "no pick while the bar is disabled");
                bar.Select("office");
                Assert.AreEqual(ToolIds.Inspect, bar.CurrentTool, "no tile pick while the bar is disabled");
                Assert.AreEqual("L", ShortcutMap.KeyLabel(ToolIds.Inspect));
                Assert.AreEqual("T", ShortcutMap.KeyLabel(ToolIds.Bulldozer));
                Assert.AreEqual("H", ShortcutMap.KeyLabel(ToolIds.Hand));
            }
            finally
            {
                panel.Dispose();
            }
        }

        IEnumerator MoveTo(Mouse mouse, UiRoot ui, Vector2 panelPoint)
        {
            input.Set(mouse.position, new Vector2(panelPoint.x * ui.Scale, Screen.height - panelPoint.y * ui.Scale));
            yield return null;
            yield return null;
        }

        /// <summary>The panel y of a world y on the tower front, from the camera's own math.</summary>
        static float PanelY(TowerCamera cam, UiRoot ui, float worldY)
        {
            var screenHeight = ui.SizeUi.y * ui.Scale;
            var screenY = (worldY - cam.Center.Y) / cam.UnitsPerPixel + screenHeight / 2f;
            return (screenHeight - screenY) / ui.Scale;
        }

        [UnityTest]
        public IEnumerator WindowButtonsAreInTheMenuAt1280AndInTheBarAt1920()
        {
            yield return Load(1280, 720);
            var ui = UiRoot.Current!;
            Assert.IsFalse(ui.TopBar.WindowButtonsShown, "no room at 853 UI pixels");
            Assert.AreEqual(DisplayStyle.None, ui.TopBar.WindowGroup.resolvedStyle.display);
            ui.Menu.Open();
            yield return null;
            foreach (var id in TopBarPresenter.WindowRowIds) Assert.IsTrue(ui.Menu.IsRowShown(id), id + " is in the Menú");
            Assert.AreEqual(DisplayStyle.Flex, ui.Menu.Root.resolvedStyle.display);
            ui.Menu.CloseIfOpen();

            var large = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                ui.TargetTexture = large;
                yield return null;
                yield return null;
                Assert.IsTrue(ui.TopBar.WindowButtonsShown, "room at 1280 UI pixels");
                Assert.AreEqual(DisplayStyle.Flex, ui.TopBar.WindowGroup.resolvedStyle.display);
                foreach (var id in TopBarPresenter.WindowRowIds) Assert.IsFalse(ui.Menu.IsRowShown(id), id + " left the Menú");
            }
            finally
            {
                ui.TargetTexture = texture;
                large.Release();
                Object.Destroy(large);
            }
        }

        [UnityTest]
        public IEnumerator MenuOpensFromTheLogoAndClosesOnAClickOutside()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            // The start screen covers the view until the tower runs.
            for (var index = 0; index < 600 && bootstrap!.Frame?.Phase != HostPhase.Running; index++) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            yield return null;
            var ui = UiRoot.Current!;
            Assert.AreEqual(StartScreen.None, ui.StartScreen.Shown, "no start screen over the view");
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            var previousMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            try
            {
                // The batch screen is 640 x 480, under the UI's minimum; the scale follows 1280 x 720 instead.
                ui.ScreenSizeOverride = new Vector2Int(1280, 720);
                yield return null;
                yield return null;

                yield return Click(mouse, ui, ui.TopBar.Logo.worldBound.center);
                Assert.IsTrue(ui.Menu.IsOpen, "a click on the logo opens the Menú");
                Assert.IsTrue(ui.TopBar.Logo.ClassListContains(TopBarPresenter.LogoOpenUssClassName), "the logo turns yellow");

                var list = ui.Menu.List.worldBound;
                yield return Click(mouse, ui, new Vector2(list.xMax + 200f, list.yMax + 100f));
                Assert.IsFalse(ui.Menu.IsOpen, "a click outside closes it");

                yield return Click(mouse, ui, ui.TopBar.Logo.worldBound.center);
                Assert.IsTrue(ui.Menu.IsOpen);
                Assert.IsTrue(ui.Menu.CloseIfOpen(), "Esc closes it");
                Assert.IsFalse(ui.Menu.CloseIfOpen(), "nothing to close the second time");
            }
            finally
            {
                updateMode.SetValue(null, previousMode);
            }
        }

        IEnumerator Click(Mouse mouse, UiRoot ui, Vector2 panelPoint)
        {
            // Input System positions start at the bottom left of the screen; panel positions at the top left.
            var screen = new Vector2(panelPoint.x * ui.Scale, Screen.height - panelPoint.y * ui.Scale);
            input.Set(mouse.position, screen);
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
            yield return null;
        }
    }
}
