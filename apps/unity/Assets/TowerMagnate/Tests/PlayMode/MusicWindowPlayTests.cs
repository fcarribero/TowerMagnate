using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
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
    /// The Música window and the Menú's sound rows on the every-unit tower: the top bar button
    /// opens and closes the window, its buttons drive the player, the Música volume is one value
    /// in the Menú, the window and settings.json, "Sonido: no" turns off the Menú sliders only,
    /// and the sound rows come first. settings.json lives in a folder of the test's own.
    /// </summary>
    public sealed class MusicWindowPlayTests
    {
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        object? previousUpdateMode;
        string dataPath = "";
        string settingsPath = "";

        [SetUp]
        public void SetUp()
        {
            var run = Guid.NewGuid().ToString("N");
            dataPath = Path.Combine(Path.GetTempPath(), "tm-music-data-" + run);
            settingsPath = Path.Combine(Path.GetTempPath(), "tm-music-settings-" + run);
            Directory.CreateDirectory(dataPath);
            Directory.CreateDirectory(settingsPath);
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
            if (Directory.Exists(dataPath)) Directory.Delete(dataPath, true);
            if (Directory.Exists(settingsPath)) Directory.Delete(settingsPath, true);
        }

        static UiRoot Ui => UiRoot.Current!;

        static MusicPlayer Music => Ui.Audio.Music;

        string SettingsFile => Path.Combine(settingsPath, SettingsStore.FileName);

        IEnumerator Boot(int width = 1920, int height = 1080)
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(width, height);
            yield return Until(() => bootstrap!.Frame?.Phase == HostPhase.Running, "the tower runs", 1800);
            yield return Frames(3);
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 900)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static IEnumerator Frames(int count)
        {
            for (var index = 0; index < count; index++) yield return null;
        }

        /// <summary>The Música button's click, as its Clickable runs it (a batch run cannot send the pointer click), after checking the button is on top.</summary>
        static IEnumerator PressMusicFace(VisualElement face)
        {
            Assert.IsTrue(face.enabledInHierarchy, face.name + " is on");
            var picked = face.panel.Pick(face.worldBound.center);
            Assert.IsTrue(picked != null && (picked == face || face.Contains(picked)), face.name + " is on top, not " + picked?.name);
            Assert.IsTrue(Ui.TopBar.PressWindowButton(WindowKind.Music), "the Música button takes the click");
            yield return Frames(2);
        }

        /// <summary>A button press as the keyboard gives it: focus and submit.</summary>
        static IEnumerator Press(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy, button.name + " is on");
            button.Focus();
            yield return null;
            using (var submit = NavigationSubmitEvent.GetPooled()) button.panel.visualTree.SendEvent(submit);
            yield return Frames(2);
        }

        static MusicWindowPresenter? Window => Ui.Windows.PresenterOf(WindowKind.Music) as MusicWindowPresenter;

        static Slider MenuSlider(string name)
        {
            var slider = Ui.Menu.List.Q<Slider>(name);
            Assert.IsNotNull(slider, "the Menú has " + name);
            return slider!;
        }

        JObject SavedFile() => JObject.Parse(File.ReadAllText(SettingsFile));

        [UnityTest]
        public IEnumerator TopBarButtonTogglesTheWindow()
        {
            yield return Boot();
            var face = Ui.TopBar.Root.Q("tm-topbar-window-music");
            Assert.IsNotNull(face, "the top bar has the Música button");
            Assert.IsTrue(face!.enabledSelf, "the Música button is on");
            Assert.AreNotEqual(DisplayStyle.None, Ui.TopBar.WindowGroup.resolvedStyle.display, "the window buttons fit at 1920 x 1080");
            Assert.IsNull(Window);

            yield return PressMusicFace(face);
            Assert.IsNotNull(Window, "the button opens Música");
            Assert.AreEqual("Música", Window!.Title);
            Assert.AreEqual(MusicWindowPresenter.WindowWidth, Window.Width);
            Assert.IsTrue(face.ClassListContains(TopBarPresenter.WindowOpenUssClassName), "the button shows the window open");
            var area = Ui.Windows.Area;
            var rect = Window.Root.worldBound;
            Assert.AreEqual(area.Right - WindowHost.CornerInset, rect.xMax, 6f, "the window sits in the top right corner");
            Assert.AreEqual(area.Y + WindowHost.CornerInset, rect.yMin, 1f);

            yield return PressMusicFace(face);
            Assert.IsNull(Window, "a second press closes it");
            Assert.IsTrue(Ui.Menu.RowElement("window.music").enabledSelf, "the Menú row of the button is on");

            Ui.Menu.Click("window.music");
            yield return Frames(2);
            Assert.IsNotNull(Window, "the Menú row opens it too");
        }

        [UnityTest]
        public IEnumerator ButtonsDriveThePlayer()
        {
            yield return Boot();
            Assert.Greater(Music.Tracks.Count, 1, "the manifest has tracks");
            Ui.Windows.Open(WindowKind.Music);
            yield return Frames(2);
            var window = Window!;
            Assert.IsTrue(Music.Playing, "the default settings play");
            Assert.AreEqual("SONANDO", window.StatusText);
            Assert.AreEqual(Ui.Strings.UpperOf(Music.Tracks[Music.Current].Title), window.TrackText);
            Assert.IsTrue(window.PlayButton.ClassListContains(MusicWindowPresenter.PressedUssClassName), "play is pressed while playing");
            Assert.IsFalse(window.StopButton.ClassListContains(MusicWindowPresenter.PressedUssClassName));

            var before = Music.Current;
            yield return Press(window.NextButton);
            Assert.AreNotEqual(before, Music.Current, "next changes the track");
            Assert.AreEqual(Ui.Strings.UpperOf(Music.Tracks[Music.Current].Title), window.TrackText, "the display shows the new track");
            Assert.IsTrue(Music.Playing, "next keeps playing");

            yield return Press(window.StopButton);
            Assert.IsFalse(Music.Playing, "stop stops");
            Assert.AreEqual("DETENIDO", window.StatusText);
            Assert.IsTrue(window.StopButton.ClassListContains(MusicWindowPresenter.PressedUssClassName), "stop is pressed while stopped");
            Assert.IsFalse(window.PlayButton.ClassListContains(MusicWindowPresenter.PressedUssClassName));
            Assert.AreEqual(false, (bool)SavedFile()["music"]!["playing"]!, "stop is saved");
            Assert.AreEqual(0f, window.TitleOffset, "a stopped title does not scroll");
            // The peaks fall 0.6 of 32 per 60th of a second: down within a real second.
            var until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var stoppedRepaints = window.Spectrum.Repaints;
            yield return Frames(5);
            Assert.AreEqual(stoppedRepaints, window.Spectrum.Repaints, "a stopped spectrum stays still once its bars are down");

            yield return Press(window.PlayButton);
            Assert.IsTrue(Music.Playing, "play plays");
            Assert.AreEqual("SONANDO", window.StatusText);
            Assert.AreEqual(true, (bool)SavedFile()["music"]!["playing"]!, "play is saved");
            yield return Frames(5);
            Assert.AreNotEqual(0f, window.TitleOffset, "a playing title scrolls");
            Assert.Greater(window.Spectrum.Repaints, stoppedRepaints + 3, "a playing spectrum repaints every frame");
        }

        [UnityTest]
        public IEnumerator VolumeSyncsBetweenMenuAndWindow()
        {
            yield return Boot();
            Ui.Windows.Open(WindowKind.Music);
            Ui.Menu.Open();
            yield return Frames(2);
            var menu = MenuSlider(MenuPresenter.MusicName);
            var window = Window!;
            Assert.AreEqual(ClientSettings.DefaultMusicVolume, (int)menu.value);
            Assert.AreEqual(ClientSettings.DefaultMusicVolume, (int)window.Volume.value);
            Assert.AreEqual(14f, window.Volume.layout.height, 1f / UiRoot.Current!.Scale + 0.01f, "the volume bar is 14 tall (snapped to screen pixels)");

            menu.value = 25;
            yield return null;
            Assert.AreEqual(25, (int)window.Volume.value, "the window follows the Menú");
            Assert.AreEqual(25, Ui.Settings.MusicVolume);
            Assert.AreEqual(25, (int)SavedFile()["music"]!["volume"]!, "settings.json has the new volume");

            window.Volume.value = 60;
            yield return null;
            Assert.AreEqual(60, (int)menu.value, "the Menú follows the window");
            Assert.AreEqual(60, (int)SavedFile()["music"]!["volume"]!);

            menu.value = 33.4f;
            yield return null;
            Assert.AreEqual(33f, menu.value, "the slider steps by 1");
            Assert.AreEqual(33, Ui.Settings.MusicVolume);
        }

        [UnityTest]
        public IEnumerator SoundOffDisablesMenuSlidersOnly()
        {
            yield return Boot();
            Ui.Windows.Open(WindowKind.Music);
            Ui.Menu.Open();
            yield return Frames(2);
            var row = Ui.Menu.List.Q<Label>(MenuPresenter.SoundName);
            Assert.IsNotNull(row);
            Assert.AreEqual("Sonido: sí", row!.text);
            var effects = MenuSlider(MenuPresenter.EffectsName);
            var music = MenuSlider(MenuPresenter.MusicName);
            Assert.IsTrue(effects.enabledSelf && music.enabledSelf);

            Ui.Menu.Click(MenuPresenter.SoundRowId);
            yield return null;
            Assert.IsTrue(Ui.Menu.IsOpen, "the sound row keeps the Menú open");
            Assert.AreEqual("Sonido: no", row.text);
            Assert.IsTrue(Ui.Settings.SoundMuted);
            Assert.AreEqual(true, (bool)SavedFile()["sound"]!["muted"]!);
            Assert.IsFalse(effects.enabledSelf, "Efectos is off with the sound");
            Assert.IsFalse(music.enabledSelf, "Música is off with the sound");
            Assert.IsTrue(Window!.Volume.enabledInHierarchy, "the window's volume stays on");

            Ui.Menu.Click(MenuPresenter.SoundRowId);
            yield return null;
            Assert.AreEqual("Sonido: sí", row.text);
            Assert.IsTrue(effects.enabledSelf && music.enabledSelf);

            effects.value = 15;
            yield return null;
            Assert.AreEqual(15, Ui.Settings.SoundVolume);
            Assert.AreEqual(15, (int)SavedFile()["sound"]!["volume"]!);
        }

        [UnityTest]
        public IEnumerator SoundRowsAreFirstInTheMenu()
        {
            yield return Boot(1280, 720);
            Ui.Menu.Open();
            yield return Frames(2);
            var shown = Ui.Menu.ShownRowIds();
            Assert.AreEqual(MenuPresenter.SoundRowId, shown[0]);
            Assert.AreEqual(MenuPresenter.EffectsRowId, shown[1]);
            Assert.AreEqual(MenuPresenter.MusicRowId, shown[2]);
            Assert.AreEqual(MenuPresenter.SoundName, Ui.Menu.List[0].name);
            Assert.AreEqual(MenuPresenter.EffectsName, Ui.Menu.List[1].name);
            Assert.AreEqual(MenuPresenter.MusicName, Ui.Menu.List[2].name);
            Assert.AreEqual("Efectos", MenuSlider(MenuPresenter.EffectsName).label);
            Assert.AreEqual("Música", MenuSlider(MenuPresenter.MusicName).label);
            foreach (var id in new[] { MenuPresenter.SoundRowId, MenuPresenter.EffectsRowId, MenuPresenter.MusicRowId, shown[3] })
            {
                Assert.IsFalse(Ui.Menu.HasRuleAbove(id), id + " has no rule above");
            }
            for (var index = 0; index < 3; index++)
            {
                var row = Ui.Menu.List[index];
                Assert.AreEqual(16f, row.layout.height, 1f / UiRoot.Current!.Scale + 0.01f, row.name + " is 16 tall, as the web's rows (label " + row.Q(className: "unity-base-field__label")?.layout + ", input " + row.Q(className: "unity-base-slider__input")?.layout + ")");
            }
            var slider = MenuSlider(MenuPresenter.MusicName);
            Assert.AreEqual(0f, slider.lowValue);
            Assert.AreEqual(100f, slider.highValue);
            Assert.IsTrue(slider.ClassListContains("tm-slider"));
        }
    }
}
