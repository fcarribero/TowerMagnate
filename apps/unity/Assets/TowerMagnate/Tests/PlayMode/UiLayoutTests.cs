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
            for (var index = 0; index < 10; index++) yield return null;
            var ui = UiRoot.Current!;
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
