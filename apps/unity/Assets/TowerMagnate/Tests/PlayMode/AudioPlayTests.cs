using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// The audio director on the Tower scene: the music follows the saved playing flag, a button
    /// click sounds and a tab click does not, a bomb starts its alarm, ducks the other effects and
    /// stops when it is paid, a muted alarm keeps running at gain 0, a new tower stops the alarm,
    /// and a clip that is not there is skipped with one warning. The hooks read what the director
    /// decided, not the audio device, so the tests also pass in a batch run with no device.
    /// </summary>
    public sealed class AudioPlayTests
    {
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        GameObject? loose;
        string dataPath = "";
        string settingsPath = "";
        string startTower = "every-unit";

        [SetUp]
        public void SetUp()
        {
            var run = Guid.NewGuid().ToString("N");
            dataPath = Path.Combine(Path.GetTempPath(), "tm-audio-data-" + run);
            settingsPath = Path.Combine(Path.GetTempPath(), "tm-audio-settings-" + run);
            Directory.CreateDirectory(dataPath);
            Directory.CreateDirectory(settingsPath);
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.DataPathOverride = dataPath;
                loaded.StartSource = DevTowers.Load(startTower);
                loaded.InitialSpeed = 0;
            };
            UiRoot.SettingsDirectoryOverride = settingsPath;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UiRoot.SettingsDirectoryOverride = null;
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            if (loose != null) Object.Destroy(loose);
            loose = null;
            startTower = "every-unit";
            yield return null;
            if (Directory.Exists(dataPath)) Directory.Delete(dataPath, true);
            if (Directory.Exists(settingsPath)) Directory.Delete(settingsPath, true);
        }

        static UiRoot Ui => UiRoot.Current!;

        static AudioDirector Audio => Ui.Audio;

        void SaveSettings(Action<ClientSettings> change)
        {
            var settings = new ClientSettings();
            change(settings);
            new SettingsStore(settingsPath).Save(settings);
        }

        IEnumerator Boot()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return Until(() => bootstrap!.Frame?.Phase == HostPhase.Running, "the tower runs", 1800);
            yield return Frames(3);
        }

        IEnumerator Restart()
        {
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            yield return Boot();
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

        static IEnumerator RealSeconds(float seconds)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Runs a console line and waits for it to finish.</summary>
        IEnumerator Console(string line)
        {
            var runner = bootstrap!.GetComponent<ConsoleRunner>();
            Assert.IsNotNull(runner, "the dev console runs on the bootstrap");
            var finished = new List<(string Message, bool Ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue(line);
            yield return Until(() => finished.Count > 0, "'" + line + "' finished");
            runner.LineFinished -= Note;
            Assert.IsTrue(finished[0].Ok, finished[0].Message);
        }

        /// <summary>A click event on the element as the panel dispatches it; the element's own Clickable does not see it, so nothing else happens.</summary>
        static IEnumerator Click(VisualElement element)
        {
            using (var click = ClickEvent.GetPooled())
            {
                click.target = element;
                element.panel.visualTree.SendEvent(click);
            }
            yield return Frames(2);
        }

        static VisualElement TopBarWindowFace() =>
            Ui.Layer(UiLayer.Hud).Query(className: TopBarPresenter.WindowUssClassName).ToList().First(face => face.resolvedStyle.display != DisplayStyle.None);

        [UnityTest]
        public IEnumerator MusicStartsWhenSavedAsPlaying()
        {
            SaveSettings(settings => settings.MusicPlaying = true);
            yield return Boot();
            Assert.AreEqual(12, Audio.Music.Tracks.Count, "the twelve tracks of the manifest");
            Assert.IsTrue(Audio.Music.Playing, "the music plays");
            Assert.That(Audio.Music.Current, Is.InRange(0, 11));
        }

        [UnityTest]
        public IEnumerator TestRunWithoutSettingsFileStaysSilent()
        {
            // As a shot or perf run: no settings.json, so the default "playing" does not start the music.
            UiRoot.SettingsDirectoryOverride = null;
            yield return Boot();
            Assert.AreEqual(12, Audio.Music.Tracks.Count, "the tracks are still there");
            Assert.IsFalse(Audio.Music.Playing, "no music without settings.json");
        }

        [UnityTest]
        public IEnumerator StoppedMusicStaysStoppedAfterRestart()
        {
            yield return Boot();
            Assert.IsTrue(Audio.Music.Playing, "the default plays");
            SaveSettings(settings => settings.MusicPlaying = false);
            yield return Restart();
            Assert.IsFalse(Audio.Music.Playing, "the saved stop holds");
            Assert.AreEqual(12, Audio.Music.Tracks.Count);
        }

        [UnityTest]
        public IEnumerator ButtonClickPlaysUiClick()
        {
            yield return Boot();
            var before = Audio.PlayedCount("ui-click");
            yield return Click(TopBarWindowFace());
            Assert.AreEqual(before + 1, Audio.PlayedCount("ui-click"), "a top bar window button clicks");
            var button = Ui.Layer(UiLayer.Hud).Query<Button>().ToList().First(b => b.childCount > 0 || b.text.Length > 0);
            var inner = button.childCount > 0 ? button[0] : button;
            yield return Click(inner);
            Assert.AreEqual(before + 2, Audio.PlayedCount("ui-click"), "a click inside a button clicks");
        }

        [UnityTest]
        public IEnumerator TabClickIsSilent()
        {
            yield return Boot();
            var before = Audio.PlayedCount("ui-click");
            var tab = Ui.Layer(UiLayer.Hud).Q(className: BuildBarPresenter.TabUssClassName);
            Assert.IsNotNull(tab, "the build bar has tabs");
            yield return Click(tab);
            Assert.AreEqual(before, Audio.PlayedCount("ui-click"), "a tab is silent");
            Ui.Windows.Open(WindowKind.Finance);
            yield return Frames(2);
            var close = Ui.Layer(UiLayer.Windows).Q(WindowPresenter.CloseButtonName);
            Assert.IsNotNull(close, "the window has a close button");
            yield return Click(close);
            Assert.AreEqual(before, Audio.PlayedCount("ui-click"), "a window close is silent");
        }

        [UnityTest]
        public IEnumerator ScriptedBombStartsAndStopsTheAlarmAndDucks()
        {
            startTower = "bomb-search";
            yield return Boot();
            Assert.IsFalse(Audio.LoopRunning("bomb-alarm"));
            yield return Console("event bomb");
            yield return Until(() => Audio.LoopRunning("bomb-alarm"), "the alarm starts");
            Assert.AreEqual(0.8f * 0.7f, Audio.GainOf("bomb-alarm"), 0.001f, "the alarm is not ducked");
            yield return RealSeconds(0.2f);
            var before = Audio.PlayedCount("ui-click");
            yield return Click(TopBarWindowFace());
            Assert.AreEqual(before + 1, Audio.PlayedCount("ui-click"));
            Assert.AreEqual(0.5f * 0.5f * 0.7f, Audio.GainOf("ui-click"), 0.005f, "the click is ducked to half");

            yield return Until(() => Ui.EventDialogs.ShownEventId != null, "the bomb's dialog shows");
            Ui.EventDialogs.Answer(Ui.EventDialogs.ShownEventId!, "pay");
            yield return Until(() => !Audio.LoopRunning("bomb-alarm"), "paying stops the alarm");
            yield return RealSeconds(0.4f);
            Assert.AreEqual(0.5f * 0.7f, Audio.GainOf("ui-click"), 0.005f, "the duck is gone");
        }

        [UnityTest]
        public IEnumerator MutedLoopKeepsRunningAtZeroGain()
        {
            startTower = "bomb-search";
            yield return Boot();
            Ui.Settings.SoundMuted = true;
            Audio.ApplySettings(Ui.Settings);
            yield return Console("event bomb");
            yield return Until(() => Audio.LoopRunning("bomb-alarm"), "the alarm starts while muted");
            Assert.AreEqual(0f, Audio.GainOf("bomb-alarm"), "silent while muted");
            var before = Audio.PlayedCount("ui-click");
            yield return Click(TopBarWindowFace());
            Assert.AreEqual(before, Audio.PlayedCount("ui-click"), "a muted one-shot is skipped");
            Ui.Settings.SoundMuted = false;
            Audio.ApplySettings(Ui.Settings);
            yield return null;
            Assert.IsTrue(Audio.LoopRunning("bomb-alarm"));
            Assert.AreEqual(0.8f * 0.7f, Audio.GainOf("bomb-alarm"), 0.001f, "heard when the sound comes back");
        }

        [UnityTest]
        public IEnumerator ReplacingTheTowerStopsTheAlarm()
        {
            startTower = "bomb-search";
            yield return Boot();
            yield return Console("event bomb");
            yield return Until(() => Audio.LoopRunning("bomb-alarm"), "the alarm starts");
            var epoch = bootstrap!.Host.Replace(DevTowers.Load("every-unit"));
            yield return Until(() => bootstrap!.Frame!.TowerEpoch == epoch && bootstrap!.Frame!.Phase == HostPhase.Running, "the new tower runs");
            yield return Frames(3);
            Assert.IsFalse(Audio.LoopRunning("bomb-alarm"), "the new tower has no bomb");
        }

        [UnityTest]
        public IEnumerator ALoadedTowerWithAnOpenBombDecisionRunsTheAlarmAgain()
        {
            startTower = "bomb-search";
            yield return Boot();
            yield return Console("event bomb");
            yield return Until(() => Audio.LoopRunning("bomb-alarm"), "the alarm starts");
            byte[]? saved = null;
            bootstrap!.Host.Dev(DevRequest.SaveToBytes(bytes => saved = bytes));
            yield return Until(() => saved != null, "the tower is saved");

            yield return ReplaceWith(DevTowers.Load("every-unit"));
            Assert.IsFalse(Audio.LoopRunning("bomb-alarm"), "a tower without the bomb is quiet");

            // The saved tower brings no DecisionOpenedEvent: the alarm comes back from its status block.
            var source = TowerSource.FromGzip(saved!);
            source.LocalOnly = true;
            yield return ReplaceWith(source);
            yield return Until(() => Audio.LoopRunning("bomb-alarm"), "the loaded tower's open decision runs the alarm");
            var decision = bootstrap!.Frame!.Ui.Status.Decisions.Single(d => d.Kind == "bomb");

            // The seeded decision is known, so paying it stops the alarm.
            Ui.EventDialogs.Answer(decision.Id, "pay");
            yield return Until(() => !Audio.LoopRunning("bomb-alarm"), "paying stops the seeded alarm");
        }

        IEnumerator ReplaceWith(TowerSource source)
        {
            var epoch = bootstrap!.Host.Replace(source);
            yield return Until(() => bootstrap!.Frame!.TowerEpoch == epoch && bootstrap!.Frame!.Phase == HostPhase.Running, "the new tower runs");
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator MissingClipLogsOnceAndPlaysNothing()
        {
            var warnings = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Warning) warnings.Add(message);
            }
            Application.logMessageReceived += OnLog;
            try
            {
                loose = new GameObject("AudioTest");
                // This test makes no camera; its own listener keeps Unity's "no audio listeners" warning out of the log.
                loose.AddComponent<AudioListener>();
                var director = loose.AddComponent<AudioDirector>();
                var effects = new[]
                {
                    new SfxEffect("missing-effect", 1f, false, "test.missing", null, 0, null),
                    new SfxEffect("missing-loop", 1f, true, "test.loop", "test.loop.end", 0, null),
                };
                var tracks = new[] { new MusicTrack("missing-track", "Nada", "missing-track.mp3", 10) };
                director.Configure(new ClientSettings(), effects, tracks);
                director.Trigger("test.missing");
                director.Trigger("test.loop");
                yield return Frames(2);
                director.Trigger("test.missing");
                yield return Frames(2);
                director.Music.Next();
                director.Music.Stop();
                director.Music.Play();
                yield return Frames(2);
                Assert.AreEqual(0, director.PlayedCount("missing-effect"));
                Assert.IsFalse(director.LoopRunning("missing-loop"));
                Assert.AreEqual(1, director.Music.Tracks.Count);
                Assert.AreEqual(1, warnings.Count(w => w.Contains("Sfx/missing-effect")), "one warning for the effect: " + string.Join(" | ", warnings));
                Assert.AreEqual(1, warnings.Count(w => w.Contains("Sfx/missing-loop")), "one warning for the loop");
                Assert.AreEqual(1, warnings.Count(w => w.Contains("Music/missing-track")), "one warning for the track");

                var empty = new GameObject("AudioTestEmpty");
                try
                {
                    var none = empty.AddComponent<AudioDirector>();
                    none.Configure(new ClientSettings(), Array.Empty<SfxEffect>(), Array.Empty<MusicTrack>());
                    Assert.AreEqual(0, none.Music.Tracks.Count);
                    Assert.AreEqual(-1, none.Music.Current);
                    none.Music.Play();
                    Assert.IsFalse(none.Music.Playing, "nothing to play");
                }
                finally
                {
                    Object.Destroy(empty);
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }
    }
}
