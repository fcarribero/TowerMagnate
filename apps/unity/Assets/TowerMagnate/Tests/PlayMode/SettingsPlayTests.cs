using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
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
    /// Configuración, the Menú's rows (Pausa automática, Debug) and the UI size. Every test keeps
    /// settings.json in a folder of its own through UiRoot.SettingsDirectoryOverride, and
    /// session.json and the local copies in another through TowerBootstrap.DataPathOverride, so
    /// the player's own files are never read or written. The override is cleared in the teardown.
    /// </summary>
    public sealed class SettingsPlayTests
    {
        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        object? previousUpdateMode;
        string dataPath = "";
        string settingsPath = "";

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            InputSystem.AddDevice<Mouse>();
            InputSystem.AddDevice<Keyboard>();
            var run = Guid.NewGuid().ToString("N");
            dataPath = Path.Combine(Path.GetTempPath(), "tm-settings-data-" + run);
            settingsPath = Path.Combine(Path.GetTempPath(), "tm-settings-" + run);
            Directory.CreateDirectory(dataPath);
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.DataPathOverride = dataPath;
                loaded.StartSource = DevTowers.Load("every-unit");
                loaded.InitialSpeed = 0;
            };
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            previousUpdateMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            // Last, so a SetUp that throws earlier leaves no override behind (the teardown would not run).
            UiRoot.SettingsDirectoryOverride = settingsPath;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UiRoot.SettingsDirectoryOverride = null;
            UiTestPanel.EventSystemUpdateMode().SetValue(null, previousUpdateMode);
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            input.TearDown();
            if (Directory.Exists(dataPath)) Directory.Delete(dataPath, true);
            if (Directory.Exists(settingsPath)) Directory.Delete(settingsPath, true);
        }

        static UiRoot Ui => UiRoot.Current!;

        string SettingsFile => Path.Combine(settingsPath, SettingsStore.FileName);

        IEnumerator Boot()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return Until(() => bootstrap!.Frame?.Phase == TowerMagnate.Client.Core.HostPhase.Running, "the tower runs", 1800);
            yield return Frames(3);
        }

        /// <summary>The game again, from a new scene: a new bootstrap and a new UI that read the files again.</summary>
        IEnumerator Restart()
        {
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            yield return Boot();
        }

        /// <summary>A session.json of a developer account. A local tower has no save session, so the UI must not read it.</summary>
        void WriteDeveloperSession()
        {
            File.WriteAllText(Path.Combine(dataPath, "session.json"), "{\"token\":\"t\",\"userId\":7,\"username\":\"dev\",\"developer\":true}");
        }

        /// <summary>Makes the running session a developer's, as TowerBootstrap.CurrentSession would after a start.</summary>
        static void BecomeDeveloper() => Ui.SessionDeveloper = () => true;

        static IEnumerator Until(Func<bool> condition, string what, int frames = 900)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static IEnumerator Frames(int count)
        {
            for (var index = 0; index < count; index++) yield return null;
        }

        /// <summary>A button press as the keyboard gives it: focus and submit (the batch screen is smaller than the panel).</summary>
        static IEnumerator Press(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy, button.name + " is on");
            var picked = button.panel.Pick(button.worldBound.center);
            Assert.IsTrue(picked != null && (picked == button || button.Contains(picked)), button.name + " is on top, not " + picked?.name);
            button.Focus();
            yield return null;
            using (var submit = NavigationSubmitEvent.GetPooled()) button.panel.visualTree.SendEvent(submit);
            yield return null;
            yield return null;
        }

        static IEnumerator OpenSettings(Action<SettingsWindowPresenter> found)
        {
            Ui.Menu.Open();
            yield return null;
            Ui.Menu.Click(MenuPresenter.SettingsRowId);
            yield return Frames(2);
            Assert.IsFalse(Ui.Menu.IsOpen, "the row closes the Menú");
            var window = Ui.Windows.PresenterOf(WindowKind.Settings) as SettingsWindowPresenter;
            Assert.IsNotNull(window, "Configuración opens from the Menú");
            found(window!);
        }

        static Toggle MenuToggle(string name)
        {
            var toggle = Ui.Menu.List.Q<Toggle>(name);
            Assert.IsNotNull(toggle, name + " is in the Menú");
            return toggle;
        }

        [UnityTest]
        public IEnumerator SettingsRoundTripThroughTheWindow()
        {
            var real = Path.Combine(Application.persistentDataPath, SettingsStore.FileName);
            var realBefore = File.Exists(real) ? File.GetLastWriteTimeUtc(real) : (DateTime?)null;
            yield return Boot();
            Assert.AreEqual(1.0f, Ui.SizeSetting, 1e-4f, "no file: the default size");
            Assert.IsTrue(Ui.Settings.AnimateNews);

            SettingsWindowPresenter window = null!;
            yield return OpenSettings(found => window = found);
            Assert.AreEqual(SettingsWindowPresenter.WindowWidth, 280f);
            Assert.AreEqual(1, window.UiSizeField.index, "100 % picked");
            Assert.AreEqual(0, window.NewsField.index, "Sí picked");
            window.UiSizeField.index = 3;
            window.NewsField.index = 1;
            Assert.AreEqual(1.0f, Ui.SizeSetting, 1e-4f, "nothing changes before Aceptar");
            yield return Press(window.AcceptButton);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Settings), "Aceptar closes the window");
            Assert.AreEqual(1.3f, Ui.SizeSetting, 1e-4f, "Aceptar applies the size");
            Assert.IsFalse(Ui.Settings.AnimateNews, "and the news motion");

            Assert.IsTrue(File.Exists(SettingsFile), "Aceptar saves settings.json in the override folder");
            var saved = ClientSettings.FromJson(File.ReadAllText(SettingsFile));
            Assert.AreEqual(1.3f, saved.UiSize, 1e-4f);
            Assert.IsFalse(saved.AnimateNews);

            yield return Restart();
            Assert.AreEqual(1.3f, Ui.SizeSetting, 1e-4f, "the size comes back with the UI");
            Assert.IsFalse(Ui.Settings.AnimateNews, "and the news motion");
            yield return OpenSettings(found => window = found);
            Assert.AreEqual(3, window.UiSizeField.index, "130 % shown");
            Assert.AreEqual(1, window.NewsField.index, "No shown");
            yield return Press(window.CancelButton);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Settings));

            var realAfter = File.Exists(real) ? File.GetLastWriteTimeUtc(real) : (DateTime?)null;
            Assert.AreEqual(realBefore, realAfter, "the player's own settings.json is never touched");
        }

        [UnityTest]
        public IEnumerator DebugRowOnlyForDevelopers()
        {
            WriteDeveloperSession();
            yield return Boot();
            Ui.Menu.Open();
            yield return Frames(2);
            Assert.IsNull(bootstrap!.CurrentSession, "a local tower runs without a save session");
            Assert.IsFalse(Ui.Developer, "no running session: no developer, whatever session.json says");
            Assert.IsFalse(Ui.Menu.IsRowShown(MenuPresenter.DebugRowId), "no Debug row");
            Assert.IsTrue(Ui.Menu.IsRowShown(MenuPresenter.SettingsRowId));
            Assert.IsTrue(Ui.Menu.IsRowShown(MenuPresenter.AutoPauseRowId));

            BecomeDeveloper();
            yield return Until(() => Ui.Developer, "the developer session gives the developer flag");
            Ui.Menu.Open();
            yield return null;
            Assert.IsTrue(Ui.Menu.IsRowShown(MenuPresenter.DebugRowId), "a developer has the Debug row");

            // The rows in the spec's order, with one rule, above Empezar una torre nueva.
            var shown = Ui.Menu.ShownRowIds();
            var settings = shown.IndexOf(MenuPresenter.SettingsRowId);
            Assert.AreEqual(settings + 1, shown.IndexOf(MenuPresenter.AutoPauseRowId));
            Assert.AreEqual(settings + 2, shown.IndexOf(MenuPresenter.DebugRowId));
            Assert.AreEqual(settings + 3, shown.IndexOf(StartScreenPresenter.NewTowerRowId));
            Assert.AreEqual(settings + 4, shown.IndexOf(StartScreenPresenter.LogoutRowId));
            Assert.AreEqual(shown.Count - 1, shown.IndexOf(StartScreenPresenter.LogoutRowId));
            foreach (var id in TopBarPresenter.WindowRowIds)
            {
                if (shown.Contains(id)) Assert.Less(shown.IndexOf(id), settings, id + " comes before Configuración");
            }
            foreach (var id in shown)
            {
                Assert.AreEqual(id == StartScreenPresenter.NewTowerRowId, Ui.Menu.HasRuleAbove(id), id + (id == StartScreenPresenter.NewTowerRowId ? " has" : " has no") + " rule above");
            }
        }

        [UnityTest]
        public IEnumerator InfiniteMoneyToggleShowsInfinity()
        {
            yield return Boot();
            BecomeDeveloper();
            yield return Until(() => Ui.Developer, "a developer session");
            var money = Ui.TopBar.Root.Q<DigitText>(className: "tm-topbar__money-value");
            Assert.IsNotNull(money);
            Assert.AreNotEqual("∞", money.Text);

            Ui.Menu.Open();
            Ui.Menu.Expand(MenuPresenter.DebugRowId);
            yield return null;
            Assert.IsTrue(Ui.Menu.IsExpanded(MenuPresenter.DebugRowId));
            var toggle = MenuToggle(MenuPresenter.InfiniteMoneyName);
            Assert.IsFalse(toggle.value);
            toggle.value = true;
            yield return Until(() => Ui.Bootstrap.Frame?.Ui?.Status.InfiniteMoney == true, "the host has infinite money");
            yield return Until(() => money.Text == "∞", "the money block shows ∞");
            Assert.IsTrue(Ui.Menu.IsOpen, "a checkbox keeps the Menú open");
            Assert.IsTrue(ClientSettings.FromJson(File.ReadAllText(SettingsFile)).InfiniteMoney, "kept in settings.json");

            toggle.value = false;
            yield return Until(() => money.Text != "∞", "the money comes back");
            Assert.IsFalse(ClientSettings.FromJson(File.ReadAllText(SettingsFile)).InfiniteMoney);
        }

        [UnityTest]
        public IEnumerator AutoPauseCheckboxesPersist()
        {
            yield return Boot();
            Ui.Menu.Open();
            Ui.Menu.Expand(MenuPresenter.AutoPauseRowId);
            yield return null;
            Assert.IsTrue(Ui.Menu.IsExpanded(MenuPresenter.AutoPauseRowId));
            var bomb = MenuToggle(MenuPresenter.AutoPauseBombName);
            var fire = MenuToggle(MenuPresenter.AutoPauseFireName);
            var vip = MenuToggle(MenuPresenter.AutoPauseVipName);
            Assert.IsTrue(bomb.value && fire.value && vip.value, "all on by default");
            Assert.AreEqual(Ui.Strings.Get(StringKeys.AutoPauseNote), Ui.Menu.List.Q<Label>(MenuPresenter.AutoPauseNoteName).text);

            fire.value = false;
            yield return null;
            Assert.IsFalse(Ui.SpeedRow.AutoPause.Fire, "the auto pause follows the checkbox");
            Assert.IsTrue(Ui.SpeedRow.AutoPause.Bomb);
            var saved = ClientSettings.FromJson(File.ReadAllText(SettingsFile));
            Assert.IsFalse(saved.AutoPauseFire);
            Assert.IsTrue(saved.AutoPauseBomb && saved.AutoPauseVip);

            yield return Restart();
            Assert.IsFalse(Ui.SpeedRow.AutoPause.Fire, "kept across a restart");
            Assert.IsTrue(Ui.SpeedRow.AutoPause.Bomb && Ui.SpeedRow.AutoPause.Vip);
            Assert.IsFalse(MenuToggle(MenuPresenter.AutoPauseFireName).value);
            Assert.IsTrue(MenuToggle(MenuPresenter.AutoPauseBombName).value);
        }

        [UnityTest]
        public IEnumerator UiSizeChangeRescalesAndClampsWindows()
        {
            yield return Boot();
            var before = Ui.Scale;
            Assert.AreEqual(UiScale.Compute(720, 1.0f), before, 1e-4f);
            var map = Ui.Windows.Open(WindowKind.Map)!;
            yield return Frames(2);
            var area = Ui.Windows.Area;
            Ui.Windows.DragTo(map, map.Entry.Rect.At(area.Right - WindowStack.KeepWidth, area.Y));
            Assert.AreEqual(area.Right - WindowStack.KeepWidth, map.Entry.Rect.X, 0.5f, "the map sits at the right edge");

            SettingsWindowPresenter window = null!;
            yield return OpenSettings(found => window = found);
            window.UiSizeField.index = 3;
            yield return Press(window.AcceptButton);
            yield return Frames(2);
            Assert.AreEqual(UiScale.Compute(720, 1.3f), Ui.Scale, 1e-4f, "the scale follows the size");
            Assert.Greater(Ui.Scale, before);
            Assert.AreEqual(1280f / Ui.Scale, Ui.SizeUi.x, 0.01f);
            var smaller = Ui.Windows.Area;
            Assert.LessOrEqual(map.Entry.Rect.X, smaller.Right - WindowStack.KeepWidth + 1f / Ui.Scale + 0.01f, "the map is clamped into the smaller area");

            yield return OpenSettings(found => window = found);
            window.UiSizeField.index = 0;
            yield return Press(window.AcceptButton);
            Assert.AreEqual(UiScale.Compute(720, 0.85f), Ui.Scale, 1e-4f, "85 % at 720 stays at the smallest scale");
        }

        [UnityTest]
        public IEnumerator SettingsHasNoDisplayOrResolutionRows()
        {
            yield return Boot();
            SettingsWindowPresenter window = null!;
            yield return OpenSettings(found => window = found);
            Assert.IsNull(window.Root.Q("tm-settings-display"), "no Pantalla row: the game always runs in a window");
            Assert.IsNull(window.Root.Q("tm-settings-resolution"), "no Resolución row: the window's size is the resolution");
            Assert.AreEqual(3, window.Root.Query(className: "tm-settings__row").ToList().Count, "Sincronización vertical, Tamaño de la interfaz and Animar las noticias");
            Assert.IsNotNull(window.VSyncField);
            Assert.IsNotNull(window.UiSizeField);
            Assert.IsNotNull(window.NewsField);
        }

        [UnityTest]
        public IEnumerator WindowResizeRescalesAndKeepsWindowsInside()
        {
            yield return Boot();
            var changes = 0;
            Action counted = () => changes++;
            Ui.ScaleChanged += counted;
            try
            {
                // The player drags the window bigger: the scale and the panel follow the new size.
                Ui.ScreenSizeOverride = new Vector2Int(2560, 1440);
                yield return Frames(2);
                Assert.GreaterOrEqual(changes, 1, "a resize raises ScaleChanged");
                Assert.AreEqual(UiScale.Compute(1440, 1.0f), Ui.Scale, 1e-4f);
                Assert.AreEqual(2560f / Ui.Scale, Ui.SizeUi.x, 0.01f);
                Assert.AreEqual(1440f / Ui.Scale, Ui.SizeUi.y, 0.01f);
                Assert.AreEqual(UiScale.BottomChromeUi * Ui.Scale, Ui.Bootstrap.TowerCamera.BottomInsetPixels, 1e-3f, "the camera's inset follows the scale");
                Assert.IsFalse(Ui.TooSmall);

                var map = Ui.Windows.Open(WindowKind.Map)!;
                yield return Frames(2);
                var area = Ui.Windows.Area;
                Ui.Windows.DragTo(map, map.Entry.Rect.At(area.Right - WindowStack.KeepWidth, area.Bottom - WindowStack.KeepHeight));
                Assert.AreEqual(area.Right - WindowStack.KeepWidth, map.Entry.Rect.X, 0.5f, "the map sits at the bottom right corner");

                // Then smaller again: the windows are clamped into the new area.
                changes = 0;
                Ui.ScreenSizeOverride = new Vector2Int(1366, 768);
                yield return Frames(2);
                Assert.GreaterOrEqual(changes, 1, "a resize raises ScaleChanged");
                Assert.AreEqual(UiScale.Compute(768, 1.0f), Ui.Scale, 1e-4f);
                Assert.AreEqual(1366f / Ui.Scale, Ui.SizeUi.x, 0.01f);
                var smaller = Ui.Windows.Area;
                Assert.Less(smaller.Right, area.Right, "the area shrank");
                // The clamp rounds to whole UI pixels, so allow half a pixel.
                Assert.LessOrEqual(map.Entry.Rect.X, smaller.Right - WindowStack.KeepWidth + 0.5f, "the map is clamped inside the width");
                Assert.LessOrEqual(map.Entry.Rect.Y, smaller.Bottom - WindowStack.KeepHeight + 0.5f, "and inside the height");
                Assert.GreaterOrEqual(map.Entry.Rect.Y, smaller.Y - 0.01f);

                // Below 1280 x 720 the too-small cover still shows.
                Ui.ScreenSizeOverride = new Vector2Int(1200, 700);
                yield return Frames(2);
                Assert.IsTrue(Ui.TooSmall, "a window under 1280 x 720 shows the too-small message");
                Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
                yield return Frames(2);
                Assert.IsFalse(Ui.TooSmall);
            }
            finally
            {
                Ui.ScaleChanged -= counted;
            }
        }

        [UnityTest]
        public IEnumerator EscClosesTheMenuFirst()
        {
            yield return Boot();
            Ui.Windows.Open(WindowKind.Map);
            Ui.Menu.Open();
            yield return null;
            Assert.IsTrue(Ui.Shortcuts.RunEscape());
            Assert.IsFalse(Ui.Menu.IsOpen, "the Menú closes first");
            Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Map), "the window stays");
            Assert.IsTrue(Ui.Shortcuts.RunEscape());
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Map), "then the window");
        }
    }
}
