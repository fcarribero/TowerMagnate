using System;
using System.Text.RegularExpressions;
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
    /// <summary>The UI hook, the panel, the scale and input reaching the panel.</summary>
    public sealed class UiAttachTests
    {
        const string ServerVariable = "TM_SERVER_URL";
        const int Frames = 10;

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        Action<TowerBootstrap>? devHook;
        TowerBootstrap? bootstrap;
        string? previousServer;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            previousHook = TowerBootstrap.StartupHook;
            previousUiHook = TowerBootstrap.UiHook;
            devHook = previousHook;
            previousServer = Environment.GetEnvironmentVariable(ServerVariable);
            Assert.IsNotNull(TowerBootstrap.UiHook, "the Ui assembly set the hook before the scene loaded");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            Environment.SetEnvironmentVariable(ServerVariable, previousServer);
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            input.TearDown();
        }

        void StartWithDevTower(string name)
        {
            var dev = devHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load(name);
            };
        }

        IEnumerator Load(int frames = Frames)
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            for (var index = 0; index < frames; index++) yield return null;
        }

        [UnityTest]
        public IEnumerator UiAttachesToADevTowerWithoutErrors()
        {
            StartWithDevTower("vertical-slice");
            yield return Load();
            var ui = UiRoot.Current;
            Assert.IsNotNull(ui);
            Assert.AreSame(bootstrap, ui!.Bootstrap);
            Assert.IsTrue(bootstrap!.UiAttached);
            Assert.AreEqual(UiRoot.SortingOrder, ui.Panel.sortingOrder);
            Assert.AreEqual(PanelScaleMode.ConstantPixelSize, ui.Panel.scaleMode);
            Assert.IsFalse(ui.Panel.clearColor);
            Assert.AreSame(ui.Panel, ui.Document.panelSettings);

            var root = ui.Document.rootVisualElement.Q("tm-root");
            Assert.IsNotNull(root);
            var names = new[] { "tm-world", "tm-hud", "tm-windows", "tm-dialogs", "tm-toasts", "tm-start" };
            var layers = (UiLayer[])Enum.GetValues(typeof(UiLayer));
            Assert.AreEqual(names.Length, layers.Length);
            for (var index = 0; index < names.Length; index++)
            {
                var layer = ui.Layer(layers[index]);
                Assert.AreEqual(names[index], layer.name);
                Assert.AreSame(root, layer.parent);
                Assert.AreEqual(index, root!.IndexOf(layer), "layer order");
                // Below 1280 x 720 (the batch screen is 640 x 480) the start layer holds the too-small message and takes the pointer.
                var takesPointer = layers[index] == UiLayer.Start && ui.TooSmall;
                Assert.AreEqual(takesPointer ? PickingMode.Position : PickingMode.Ignore, layer.pickingMode, names[index]);
            }
            Assert.IsTrue(ui.TooSmall, "the batch screen is under the minimum");
            ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            Assert.AreEqual(PickingMode.Ignore, ui.Layer(UiLayer.Start).pickingMode, "at 1280 x 720 the start layer lets the pointer through");
            ui.ScreenSizeOverride = null;

            var frames = 0;
            Action<RenderFrame> count = _ => frames++;
            ui.FrameUpdate += count;
            for (var index = 0; index < Frames; index++) yield return null;
            ui.FrameUpdate -= count;
            Assert.Greater(frames, 0, "FrameUpdate runs once the tower publishes frames");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator UiAttachesWithNoTower()
        {
            // No StartSource and a server that refuses at once: the start flow ends without a tower to play.
            Environment.SetEnvironmentVariable(ServerVariable, "http://127.0.0.1:9");
            yield return Load();
            Assert.IsNotNull(UiRoot.Current);
            Assert.AreSame(bootstrap, UiRoot.Current!.Bootstrap);
            // The start flow logs what it decided (a log line, not an error); an error or exception would fail the test.
        }

        [UnityTest]
        public IEnumerator NoUiArgumentLeavesTheHookUnused()
        {
            var args = LaunchArguments.Parse(new[] { "Unity.exe", "-tmNoUi", "-tmTower", "vertical-slice" });
            Assert.IsTrue(args.NoUi);
            TowerBootstrap.StartupHook = loaded => DevAttach.Attach(loaded, args);
            yield return Load();
            Assert.IsNull(UiRoot.Current);
            Assert.IsFalse(bootstrap!.UiAttached);
            Assert.IsNull(TowerBootstrap.UiHook);
        }

        [UnityTest]
        public IEnumerator AttachedFiresOnceWithTheRoot()
        {
            StartWithDevTower("vertical-slice");
            var seen = new List<UiRoot>();
            var currentWhenRaised = new List<UiRoot?>();
            Action<UiRoot> note = root =>
            {
                seen.Add(root);
                currentWhenRaised.Add(UiRoot.Current);
            };
            UiRoot.Attached += note;
            try
            {
                yield return Load();
            }
            finally
            {
                UiRoot.Attached -= note;
            }
            Assert.AreEqual(1, seen.Count);
            Assert.AreSame(UiRoot.Current, seen[0]);
            Assert.AreSame(seen[0], currentWhenRaised[0], "Current is set before Attached is raised");
            Assert.IsTrue(seen[0].Bootstrap.UiAttached);
        }

        [UnityTest]
        public IEnumerator ScaleFollowsTheScreenAndSetsTheInset()
        {
            StartWithDevTower("vertical-slice");
            // The host logs the load from the simulation thread, so the line is expected before the load starts.
            LogAssert.Expect(LogType.Log, new Regex("^sim: Loaded dev tower vertical-slice at step "));
            yield return Load(2);
            for (var index = 0; index < 600 && bootstrap!.Frame?.Phase != HostPhase.Running; index++) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            var ui = UiRoot.Current!;
            var camera = bootstrap!.TowerCamera;
            var changes = 0;
            Action changed = () => changes++;
            ui.ScaleChanged += changed;
            try
            {
                var root = ui.Document.rootVisualElement.Q("tm-root")!;

                ui.ScreenSizeOverride = new Vector2Int(2560, 1440);
                Assert.AreEqual(UiScale.Compute(1440, 1.0f), ui.Scale);
                var before = changes;
                ui.ScreenSizeOverride = new Vector2Int(2560, 1440);
                Assert.AreEqual(before, changes, "a refresh at the same size raises no ScaleChanged");
                Assert.AreEqual(ui.Scale, ui.Panel.scale);
                Assert.AreEqual(2560f / ui.Scale, ui.SizeUi.x, 1e-3f);
                Assert.AreEqual(1440f / ui.Scale, ui.SizeUi.y, 1e-3f);
                Assert.AreEqual(UiScale.BottomChromeUi * ui.Scale, camera.BottomInsetPixels, 1e-3f);
                Assert.AreEqual(UiScale.IsHalf(ui.Scale), root.ClassListContains("tm-half-scale"));
                Assert.IsFalse(ui.TooSmall);

                ui.ScreenSizeOverride = new Vector2Int(1920, 1080);
                var scale1080 = UiScale.Compute(1080, 1.0f);
                Assert.AreEqual(scale1080, ui.Scale);
                Assert.AreEqual(UiScale.BottomChromeUi * scale1080, camera.BottomInsetPixels, 1e-3f);
                Assert.AreEqual(UiScale.IsHalf(scale1080), root.ClassListContains("tm-half-scale"));

                ui.SizeSetting = 1.3f;
                Assert.AreEqual(UiScale.Compute(1080, 1.3f), ui.Scale);
                ui.SizeSetting = 1.0f;

                // A target texture sets the size the scale follows, and the panel clears it to transparent.
                var texture = new RenderTexture(3840, 2160, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                try
                {
                    ui.TargetTexture = texture;
                    Assert.AreEqual(UiScale.Compute(2160, 1.0f), ui.Scale);
                    Assert.AreSame(texture, ui.Panel.targetTexture);
                    Assert.IsTrue(ui.Panel.clearColor);
                    Assert.AreEqual(Color.clear, ui.Panel.colorClearValue);
                    yield return null;
                    yield return null;
                }
                finally
                {
                    ui.TargetTexture = null;
                    texture.Release();
                    Object.Destroy(texture);
                }
                Assert.IsNull(ui.Panel.targetTexture);
                Assert.IsFalse(ui.Panel.clearColor);
                Assert.AreEqual(scale1080, ui.Scale);

                ui.Hidden = true;
                Assert.AreEqual(0f, camera.BottomInsetPixels);
                Assert.AreEqual(DisplayStyle.None, root.style.display.value);
                ui.Hidden = false;
                Assert.AreEqual(UiScale.BottomChromeUi * scale1080, camera.BottomInsetPixels, 1e-3f);
                Assert.Greater(changes, 3);
            }
            finally
            {
                ui.ScaleChanged -= changed;
                ui.ScreenSizeOverride = null;
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TooSmallShowsOnlyTheMessageInTheBodyFont()
        {
            StartWithDevTower("vertical-slice");
            yield return Load(2);
            var ui = UiRoot.Current!;
            try
            {
                ui.ScreenSizeOverride = new Vector2Int(1279, 800);
                yield return null;
                yield return null;
                Assert.IsTrue(ui.TooSmall);
                var message = ui.Layer(UiLayer.Start).Q<Label>("tm-too-small");
                Assert.IsNotNull(message);
                Assert.AreEqual(ui.Strings.Get(StringKeys.WindowTooSmall), message!.text);
                Assert.AreEqual(DisplayStyle.Flex, message.resolvedStyle.display);
                Assert.AreEqual(DisplayStyle.Flex, ui.Layer(UiLayer.Start).resolvedStyle.display);
                foreach (var layer in new[] { UiLayer.World, UiLayer.Hud, UiLayer.Windows, UiLayer.Dialogs, UiLayer.Toasts })
                {
                    Assert.AreEqual(DisplayStyle.None, ui.Layer(layer).resolvedStyle.display, layer.ToString());
                }
                // -unity-font-definition: var(--font-body) resolves to the font asset url() of tokens.uss.
                var font = message.resolvedStyle.unityFontDefinition.fontAsset;
                Assert.IsNotNull(font, "the message has a font asset");
                Assert.AreEqual("SpaceGrotesk500", font!.name);
                Assert.Greater(message.layout.width, 0f, "the message is laid out");

                ui.ScreenSizeOverride = new Vector2Int(1280, 720);
                yield return null;
                Assert.IsFalse(ui.TooSmall);
                Assert.AreEqual(DisplayStyle.None, message.resolvedStyle.display);
                Assert.AreEqual(DisplayStyle.Flex, ui.Layer(UiLayer.Hud).resolvedStyle.display);
            }
            finally
            {
                ui.ScreenSizeOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ClicksReachThePanelWithoutAnEventSystem()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            StartWithDevTower("vertical-slice");
            yield return Load(2);
            var ui = UiRoot.Current!;
            // A batch run never has the focus, and the panel's event system ignores input without it.
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            var previousMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            try
            {
                // The batch screen is 640 x 480, under the UI's minimum; the scale follows 1280 x 720 instead.
                ui.ScreenSizeOverride = new Vector2Int(1280, 720);
                var clicks = 0;
                var button = new Button(() => clicks++) { name = "test-button" };
                button.style.position = Position.Absolute;
                button.style.left = 20;
                button.style.top = 20;
                button.style.width = 60;
                button.style.height = 20;
                ui.Layer(UiLayer.Hud).Add(button);
                yield return null;
                yield return null;

                var center = button.worldBound.center;
                Assert.Greater(button.worldBound.width, 0f, "the button is laid out");
                // Input System positions start at the bottom left of the screen; panel positions at the top left.
                var screen = new Vector2(center.x * ui.Scale, Screen.height - center.y * ui.Scale);
                input.Set(mouse.position, screen);
                yield return null;
                input.Press(mouse.leftButton);
                yield return null;
                input.Release(mouse.leftButton);
                yield return null;
                yield return null;
                Assert.AreEqual(1, clicks, "the click at " + screen + " (panel " + center + ") reached the button");

                foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                {
                    Assert.AreNotEqual("EventSystem", behaviour.GetType().Name, "the scene has no EventSystem");
                }
            }
            finally
            {
                updateMode.SetValue(null, previousMode);
                ui.ScreenSizeOverride = null;
            }
        }
    }
}
