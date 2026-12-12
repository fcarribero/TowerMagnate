using System;
using System.Collections;
using System.Globalization;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The overlay selector and legend on the running game UI: the selector's real width against
    /// StatusLayout's fit rule, the button that is on, the legend and the host's layout.
    /// </summary>
    public sealed class OverlayPlayTests
    {
        const float Tolerance = 0.01f;

        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        RenderTexture? texture;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("every-unit");
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.TargetTexture = null;
            if (bootstrap != null) bootstrap.TowerCamera.RenderSize = null;
            DropTexture();
            if (bootstrap != null)
            {
                // The overlay is kept across towers: leave the next test a plain view.
                bootstrap.Host.SetOverlay(OverlayKind.Normal);
                Object.Destroy(bootstrap.gameObject);
            }
            bootstrap = null;
            yield return null;
        }

        void DropTexture()
        {
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            for (var index = 0; index < 600 && bootstrap!.Frame?.Phase != HostPhase.Running; index++) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
        }

        IEnumerator Resize(int width, int height)
        {
            var ui = UiRoot.Current!;
            var next = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            ui.TargetTexture = next;
            bootstrap!.TowerCamera.RenderSize = new Vector2Int(width, height);
            DropTexture();
            texture = next;
            for (var index = 0; index < 3; index++) yield return null;
        }

        static readonly int[][] Sizes =
        {
            new[] { 1280, 720 },
            new[] { 1600, 900 }, new[] { 1610, 900 }, new[] { 1620, 900 }, new[] { 1630, 900 },
            new[] { 1640, 900 }, new[] { 1650, 900 }, new[] { 1660, 900 },
            new[] { 1920, 1080 },
        };

        /// <summary>
        /// At each size: wherever the bar shows the overlay names, they and every other block fit
        /// on the bar without overlapping. The measured widths go to the log (OVERLAY-MEASURE lines).
        /// </summary>
        [UnityTest]
        public IEnumerator OverlayNamesShowOnlyWhereTheyFit()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var selector = ui.OverlaySelector;
            foreach (var size in Sizes)
            {
                yield return Resize(size[0], size[1]);
                var shown = ui.TopBar.OverlayNamesShown;
                var buttons = ui.TopBar.WindowButtonsShown;

                // The selector's width with the names and with the digits, whatever the bar shows now.
                selector.ShowNames(true);
                yield return null;
                yield return null;
                var namesWidth = selector.Block.worldBound.width;
                selector.ShowNames(false);
                yield return null;
                yield return null;
                var digitsWidth = selector.Block.worldBound.width;
                selector.ShowNames(shown);
                yield return null;
                yield return null;

                var blocks = ui.TopBar.ShownBlocks();
                var first = blocks[0].worldBound.xMin;
                // The title row's items left of the spacer: the logo, the caption and the tags.
                var weather = first;
                foreach (var block in blocks)
                {
                    if (block == ui.TopBar.OverlaySlot || block.parent == ui.TopBar.WindowGroup) continue;
                    weather = Math.Max(weather, block.worldBound.xMax);
                }
                var windows = ui.TopBar.WindowGroup.worldBound.width;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "OVERLAY-MEASURE {0}x{1} ui {2:0.##} scale {3:0.##}: base blocks {4:0.#}, names {5:0.#}, digits {6:0.#}, windows {7:0.#}, buttons {8}, names shown {9}",
                    size[0], size[1], ui.SizeUi.x, ui.Scale, weather - first, namesWidth, digitsWidth, windows, buttons, shown));

                Assert.AreEqual(shown, selector.NamesShown, size[0] + ": the selector follows the bar");
                // The bar measures its blocks: names show when the real names fit, and only then (within a pixel).
                var available = ui.SizeUi.x - 16f;
                Assert.AreEqual(weather - first, ui.TopBar.MeasuredBlocks, 0.5f, size[0] + ": the bar's measure");
                var needed = (weather - first) + StatusLayout.Gap + namesWidth;
                if (shown) Assert.LessOrEqual(needed, available + Tolerance, size[0] + ": the names fit");
                else Assert.Greater(needed, available - 1f, size[0] + ": the names would not fit");
                Assert.AreEqual(shown ? "NORMAL" : "1", selector.ButtonOf(OverlayKind.Normal).text, size[0] + " first button");
                if (buttons) Assert.IsTrue(shown, size[0] + ": the names show wherever the window buttons do");
                for (var index = 1; index < blocks.Count; index++)
                {
                    var before = blocks[index - 1].worldBound;
                    var bound = blocks[index].worldBound;
                    Assert.GreaterOrEqual(bound.xMin, before.xMax - Tolerance,
                        size[0] + ": " + blocks[index - 1].name + " and " + blocks[index].name + " do not overlap");
                    Assert.LessOrEqual(bound.xMax, ui.SizeUi.x + Tolerance, size[0] + ": " + blocks[index].name + " ends inside the title row");
                }
            }
        }

        static void SendPointer<T>(VisualElement target) where T : PointerEventBase<T>, new()
        {
            using var pointer = PointerEventBase<T>.GetPooled(new Event { type = EventType.MouseMove, mousePosition = target.worldBound.center });
            pointer.target = target;
            target.SendEvent(pointer);
        }

        /// <summary>With digits on the buttons the name shows in the tooltip after the delay; with names it never does.</summary>
        [UnityTest]
        public IEnumerator DigitButtonsShowTheNameInTheTooltip()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var price = ui.OverlaySelector.ButtonOf(OverlayKind.Price);

            // The title row has room for the names at every size the game allows; digits show only on a narrower bar.
            yield return Resize(1280, 720);
            ui.OverlaySelector.ShowNames(false);
            yield return null;
            Assert.IsFalse(ui.OverlaySelector.NamesShown, "digits");
            Assert.AreEqual("3", price.text);
            SendPointer<PointerEnterEvent>(price);
            yield return new WaitForSecondsRealtime((TooltipPresenter.DelayMs + 300) / 1000f);
            Assert.IsTrue(ui.Tooltip.Shown, "the tooltip shows after the delay");
            Assert.AreEqual("Precios", ui.Tooltip.Text);
            SendPointer<PointerLeaveEvent>(price);
            yield return null;
            Assert.IsFalse(ui.Tooltip.Shown, "leaving the button hides it");

            ui.OverlaySelector.ShowNames(true);
            yield return null;
            Assert.IsTrue(ui.OverlaySelector.NamesShown, "names");
            SendPointer<PointerEnterEvent>(price);
            yield return new WaitForSecondsRealtime((TooltipPresenter.DelayMs + 300) / 1000f);
            Assert.IsFalse(ui.Tooltip.Shown, "the names need no tooltip");
            SendPointer<PointerLeaveEvent>(price);
        }

        [UnityTest]
        public IEnumerator PickingAnOverlayLightsItsButtonShowsTheLegendAndBuildsTheLayoutOnce()
        {
            yield return Load();
            yield return Resize(1920, 1080);
            var ui = UiRoot.Current!;
            var selector = ui.OverlaySelector;
            Assert.AreEqual(OverlayKind.Normal, selector.Current);
            Assert.IsFalse(ui.OverlayLegend.Shown, "hidden in Normal");
            Assert.AreEqual(DisplayStyle.None, ui.OverlayLegend.Root.resolvedStyle.display);
            var before = bootstrap!.Frame!.LayoutVersion;

            ui.Shortcuts.Dispatch(ShortcutKeys.Map(UiKey.Digit4, true, false, false, false, false, false));
            Assert.AreEqual(OverlayKind.Hotel, selector.Current, "Shift+4 is Hotel");
            for (var index = 0; index < 300 && bootstrap.Frame!.Layout?.Overlay != OverlayKind.Hotel; index++) yield return null;
            Assert.AreEqual(OverlayKind.Hotel, bootstrap.Frame!.Layout!.Overlay);
            var hotelVersion = bootstrap.Frame.LayoutVersion;
            Assert.AreEqual(before + 1, hotelVersion, "one new layout");
            yield return null;
            yield return null;

            foreach (var kind in OverlayModel.Order)
            {
                var on = selector.ButtonOf(kind).ClassListContains(OverlaySelectorPresenter.OnUssClassName);
                Assert.AreEqual(kind == OverlayKind.Hotel, on, kind + " button");
            }
            Assert.IsTrue(ui.OverlayLegend.Shown);
            Assert.AreEqual(DisplayStyle.Flex, ui.OverlayLegend.Root.resolvedStyle.display);
            Assert.AreEqual("Hotel", ui.OverlayLegend.TitleText);
            Assert.AreEqual("Limpia", ui.OverlayLegend.LabelAt(0).text);
            Assert.AreEqual("Con plaga", ui.OverlayLegend.LabelAt(3).text);
            var box = ui.OverlayLegend.Root.worldBound;
            Assert.AreEqual(96f, box.width, 1f / UiRoot.Current!.Scale + 0.01f, "96 wide (snapped to screen pixels)");
            // 10 from the left edge and 8 above the bottom dock; the panel snaps to device pixels at scale 1.5.
            Assert.AreEqual(10f, box.xMin, Tolerance, "10 from the left edge");
            Assert.AreEqual(ui.SizeUi.y - ConsoleLayout.BottomUi - 8f, box.yMax, 0.5f, "8 above the bottom dock");

            // The overlay that is on again changes nothing.
            selector.Select(OverlayKind.Hotel);
            for (var index = 0; index < 20; index++) yield return null;
            Assert.AreEqual(hotelVersion, bootstrap.Frame!.LayoutVersion, "no new layout");

            ui.Shortcuts.Dispatch(ShortcutKeys.Map(UiKey.Numpad5, true, false, false, false, false, false));
            Assert.AreEqual(OverlayKind.Noise, selector.Current, "Shift+5 is Ruido");
            for (var index = 0; index < 300 && bootstrap.Frame!.HeatKind != HeatOverlay.Noise; index++) yield return null;
            Assert.AreEqual(HeatOverlay.Noise, bootstrap.Frame!.HeatKind, "Ruido drives the heat map");
            Assert.AreEqual("Mucho", ui.OverlayLegend.LabelAt(0).text);
            Assert.IsFalse(ui.OverlayLegend.RowShown(3), "three heat steps");

            selector.Select(OverlayKind.Normal);
            for (var index = 0; index < 300 && bootstrap.Frame!.HeatKind != HeatOverlay.Off; index++) yield return null;
            Assert.AreEqual(HeatOverlay.Off, bootstrap.Frame!.HeatKind);
            yield return null;
            Assert.AreEqual(DisplayStyle.None, ui.OverlayLegend.Root.resolvedStyle.display);
        }
    }
}
