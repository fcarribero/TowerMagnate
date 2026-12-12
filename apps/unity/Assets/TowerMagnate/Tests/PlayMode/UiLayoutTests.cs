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
        public IEnumerator HeaderSpansTheTopAtEachSize(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var pixel = 1f / ui.Scale + Tolerance;
            var bar = ui.TopBar.Root.worldBound;
            Assert.AreEqual(0f, bar.x, pixel, "x");
            Assert.AreEqual(0f, bar.y, pixel, "y");
            Assert.AreEqual(ConsoleLayout.HeaderUi, bar.height, pixel, "height");
            Assert.AreEqual(ui.SizeUi.x, bar.width, pixel, "width");
            var cards = ui.TopBar.ShownCards();
            Assert.AreEqual(5, cards.Count, "money, population, occupancy, stars and clock show");
            foreach (var card in cards)
            {
                Assert.GreaterOrEqual(card.worldBound.yMin, ConsoleLayout.TitleUi - pixel, card.name + " is under the title row");
                Assert.LessOrEqual(card.worldBound.yMax, bar.yMax + pixel, card.name + " ends inside the header");
            }
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator HeaderItemsDoNotOverlap(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var pixel = 1f / ui.Scale + Tolerance;
            foreach (var (what, blocks) in new[] { ("title row", ui.TopBar.ShownBlocks()), ("cards", ui.TopBar.ShownCards()) })
            {
                Assert.GreaterOrEqual(blocks.Count, 2, what + " show");
                for (var index = 0; index < blocks.Count; index++)
                {
                    var bound = blocks[index].worldBound;
                    Assert.Greater(bound.width, 0f, blocks[index].name + " is laid out");
                    Assert.GreaterOrEqual(bound.xMin, -pixel, blocks[index].name + " starts inside the header");
                    Assert.LessOrEqual(bound.xMax, ui.SizeUi.x + pixel, blocks[index].name + " ends inside the header");
                    if (index == 0) continue;
                    var before = blocks[index - 1].worldBound;
                    Assert.GreaterOrEqual(bound.xMin, before.xMax - pixel, blocks[index - 1].name + " and " + blocks[index].name + " do not overlap");
                }
            }
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator DocksFrameTheTowerView(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            var size = ui.SizeUi;
            // Layout snaps edges to screen pixels: at 1.5, 20 UI pixels are 30 screen pixels.
            var pixel = 1f / ui.Scale + Tolerance;
            var status = ui.Docks.StatusBar.worldBound;
            Assert.AreEqual(0f, status.x, pixel, "status bar x");
            Assert.AreEqual(size.x, status.width, pixel, "status bar width");
            Assert.AreEqual(ConsoleLayout.StatusUi, status.height, pixel, "status bar height");
            Assert.AreEqual(size.y, status.yMax, pixel, "the status bar sits on the bottom edge");
            var news = ui.BottomChrome.NewsLineSlot.worldBound;
            Assert.IsTrue(news.width > 0f && news.yMin >= status.yMin - pixel && news.yMax <= status.yMax + pixel, "the news line is in the status bar");

            var bottom = ui.Docks.BottomDock.worldBound;
            Assert.AreEqual(0f, bottom.x, pixel, "bottom dock x");
            Assert.AreEqual(size.x, bottom.width, pixel, "bottom dock width");
            Assert.AreEqual(ConsoleLayout.BottomDockUi, bottom.height, pixel, "bottom dock height");
            Assert.AreEqual(status.yMin, bottom.yMax, pixel, "the bottom dock sits on the status bar");
            var bar = ui.BottomChrome.BuildBarSlot.worldBound;
            Assert.IsTrue(bar.width > 0f && bar.yMin >= bottom.yMin - pixel && bar.yMax <= bottom.yMax + pixel, "the build bar is in the bottom dock");
            Assert.AreEqual(DisplayStyle.None, ui.BottomChrome.SoilStrip.resolvedStyle.display, "no soil strip");

            Assert.AreEqual(DisplayStyle.None, ui.Docks.RightDock.resolvedStyle.display, "the side panel hides while it holds nothing");
            var area = ui.Windows.Area;
            Assert.AreEqual(0f, area.X, Tolerance, "windows start at the left edge");
            Assert.AreEqual(ConsoleLayout.HeaderUi, area.Y, Tolerance, "windows start under the header");
            Assert.AreEqual(size.y - ConsoleLayout.BottomUi, area.Y + area.Height, Tolerance, "windows end over the bottom dock");
        }

        [UnityTest]
        public IEnumerator InspectionWindowsDockInTheSidePanel()
        {
            yield return Load(1920, 1080);
            var ui = UiRoot.Current!;
            var size = ui.SizeUi;
            var pixel = 1f / ui.Scale + Tolerance;
            string? first = null;
            string? second = null;
            foreach (var unit in bootstrap!.Frame!.Layout!.Units)
            {
                if (unit.Category < 2 || unit.Category > 4) continue;
                if (first == null) first = unit.Id;
                else if (second == null) second = unit.Id;
            }
            Assert.IsNotNull(second, "the tower has two units with tenants");

            ui.Windows.Open(WindowKind.Unit, first);
            yield return null;
            yield return null;
            var docked = ui.Windows.Docked;
            Assert.IsNotNull(docked, "the unit window docks");
            Assert.IsTrue(ui.Docks.InspectorSlot.Contains(docked!.Root), "in the side panel");
            var dock = ui.Docks.RightDock.worldBound;
            Assert.AreEqual(DisplayStyle.Flex, ui.Docks.RightDock.resolvedStyle.display, "the side panel shows");
            Assert.AreEqual(size.x - ConsoleLayout.RightDockUi, dock.xMin, pixel, "side panel x");
            Assert.AreEqual(ConsoleLayout.HeaderUi, dock.yMin, pixel, "side panel top");
            Assert.AreEqual(size.y - ConsoleLayout.BottomUi, dock.yMax, pixel, "side panel bottom");
            Assert.LessOrEqual(docked.Root.worldBound.xMax, dock.xMax + pixel, "the window fits the side panel");
            Assert.AreEqual(size.x - ConsoleLayout.RightDockUi, ui.Windows.Area.Right, Tolerance, "floating windows stay left of it");

            ui.Windows.Open(WindowKind.Unit, second);
            yield return null;
            Assert.IsFalse(ui.Windows.IsOpen(WindowKind.Unit, first), "the next pick takes the side panel");
            Assert.IsTrue(ui.Windows.IsOpen(WindowKind.Unit, second));

            ui.Windows.CloseDocked();
            yield return null;
            yield return null;
            Assert.IsNull(ui.Windows.Docked);
            Assert.AreEqual(DisplayStyle.None, ui.Docks.RightDock.resolvedStyle.display, "the empty side panel hides");
            Assert.AreEqual(size.x, ui.Windows.Area.Right, Tolerance, "the tower view gets its width back");
        }

        [UnityTest]
        [TestCaseSource(nameof(Sizes))]
        public IEnumerator CameraInsetIsTheBottomDockTimesScale(int width, int height)
        {
            yield return Load(width, height);
            var ui = UiRoot.Current!;
            Assert.AreEqual(ConsoleLayout.BottomUi * ui.Scale, bootstrap!.TowerCamera.BottomInsetPixels, Tolerance);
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
                var viewBottom = size.y - ConsoleLayout.BottomUi;
                var leftEdge = 8f;
                var tags = new List<(VisualElement Tag, int Level)>();
                foreach (var side in new[] { LevelRulerPresenter.Side.Left, LevelRulerPresenter.Side.Right })
                {
                    tags.Clear();
                    ui.Ruler.ShownTags(side, tags);
                    // Levels with any part in the tower view (y 0 to H less the bottom dock).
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
                        if (side == LevelRulerPresenter.Side.Left) Assert.AreEqual(leftEdge, tag.worldBound.xMin, 1f / ui.Scale + Tolerance, "left tag x");
                        else Assert.AreEqual(size.x - 8f, tag.worldBound.xMax, 1f / ui.Scale + Tolerance, "right tag x");
                        Assert.GreaterOrEqual(tag.worldBound.width, 20f - Tolerance, "tags are 20 wide or more");
                        var marked = level == 1 || (level > 0 && level % 15 == 0);
                        Assert.AreEqual(marked, tag.ClassListContains(LevelRulerPresenter.MarkUssClassName), "yellow mark on level " + level);
                        if (!tag.ClassListContains(LevelRulerPresenter.HoverUssClassName))
                        {
                            // Amber marks, as the control-room theme gives them.
                            var expectedColor = marked ? new Color32(0xff, 0xb0, 0x20, 0xff) : new Color32(0xff, 0xff, 0xff, 0xff);
                            Assert.AreEqual(expectedColor, (Color32)tag.resolvedStyle.color, "number color on level " + level);
                            Assert.AreEqual(Color.clear.a, tag.resolvedStyle.backgroundColor.a, "no box on level " + level);
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator PointerGateSeesTheDocksAndNotTheView()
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

            var dock = ui.Docks.BottomDock.worldBound;
            yield return MoveTo(mouse, ui, new Vector2(dock.center.x, dock.yMin + 4f));
            Assert.IsTrue(ui.Pointer.OverUi, "over the bottom dock");
            Assert.IsTrue(CameraInput.PointerBlocked!(), "the camera leaves the wheel to the UI");
            ui.Pointer.DragStartedInWorld = true;
            Assert.IsFalse(CameraInput.PointerBlocked!(), "a drag from the view keeps going");
            ui.Pointer.DragStartedInWorld = false;

            yield return MoveTo(mouse, ui, ui.BottomChrome.NewsLineSlot.worldBound.center);
            Assert.IsTrue(ui.Pointer.OverUi, "over the news line");

            yield return MoveTo(mouse, ui, new Vector2(dock.center.x, dock.yMin - 40f));
            Assert.IsFalse(ui.Pointer.OverUi, "the tower view");
            Assert.IsFalse(CameraInput.PointerBlocked!(), "the camera takes the wheel");
            Assert.IsNotNull(ui.Ruler.HoveredLevel, "a level is under the pointer");

            yield return MoveTo(mouse, ui, new Vector2(12f, dock.yMin - 40f));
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

            // Layout snaps edges to screen pixels: at 1.5, one UI pixel is 1.5 screen pixels.
            var pixel = 1f / ui.Scale + Tolerance;
            var slot = ui.BottomChrome.BuildBarSlot.worldBound;
            var fixedTools = bar.FixedTools.worldBound;
            var tabs = bar.Tabs.worldBound;
            var row = bar.ToolRow.worldBound;
            var detail = bar.DetailBox.worldBound;
            // The Construcción page: the fixed tools in a column, the categories in a list, the tiles, the detail readout.
            foreach (var (name, bound) in new[] { ("fixed tools", fixedTools), ("tabs", tabs), ("tool row", row), ("detail box", detail) })
            {
                Assert.Greater(bound.width, 0f, name + " is laid out");
                Assert.GreaterOrEqual(bound.xMin, slot.xMin - pixel, name + " starts inside the page");
                Assert.LessOrEqual(bound.xMax, slot.xMax + pixel, name + " ends inside the page");
                Assert.GreaterOrEqual(bound.yMin, slot.yMin - pixel, name + " starts inside the page");
                Assert.LessOrEqual(bound.yMax, slot.yMax + pixel, name + " ends above the status bar");
            }
            Assert.LessOrEqual(fixedTools.xMax, tabs.xMin + pixel, "the categories are right of the fixed tools");
            Assert.LessOrEqual(tabs.xMax, row.xMin + pixel, "the tiles are right of the categories");
            Assert.LessOrEqual(row.xMax, detail.xMin + pixel, "the detail box is right of the tiles");

            var tabList = bar.TabElements;
            Assert.AreEqual(6, tabList.Count, "six tabs");
            for (var index = 1; index < tabList.Count; index++)
            {
                Assert.GreaterOrEqual(tabList[index].worldBound.yMin, tabList[index - 1].worldBound.yMax - pixel, "tab " + index + " is under the one before");
            }
            Assert.LessOrEqual(tabList[tabList.Count - 1].worldBound.yMax, slot.yMax + 2f * pixel, "the last tab fits");

            var tiles = bar.ShownTiles();
            Assert.AreEqual(21, tiles.Count, "Servicios shows 21 tools");
            foreach (var button in bar.ZoomButtons) Assert.Greater(button.worldBound.width, 0f, "zoom button is laid out");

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
                // On the batch screen the row is narrower than Servicios' 21 tiles.
                Assert.Greater(bar.ToolRow.contentContainer.worldBound.width, bar.ToolRow.contentViewport.worldBound.width, "Servicios is wider than the row");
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
        public IEnumerator WindowButtonsAreInTheTitleRowAt1280And1920()
        {
            yield return Load(1280, 720);
            var ui = UiRoot.Current!;
            // The title row has the width the old bar gave to the money, population and stars blocks.
            Assert.IsTrue(ui.TopBar.WindowButtonsShown, "room at 853 UI pixels");
            Assert.AreEqual(DisplayStyle.Flex, ui.TopBar.WindowGroup.resolvedStyle.display);
            foreach (var id in TopBarPresenter.WindowRowIds) Assert.IsFalse(ui.Menu.IsRowShown(id), id + " is not in the Menú");

            var large = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                ui.TargetTexture = large;
                yield return null;
                yield return null;
                Assert.IsTrue(ui.TopBar.WindowButtonsShown, "room at 1280 UI pixels");
                Assert.AreEqual(DisplayStyle.Flex, ui.TopBar.WindowGroup.resolvedStyle.display);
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
