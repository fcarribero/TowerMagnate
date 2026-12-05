using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class BootTests
    {
        // A UnityTest case from TestCaseSource must expect a null result, or NUnit refuses the IEnumerator.
        static IEnumerable<TestCaseData> DevTowerCases()
        {
            foreach (var name in DevTowers.Names) yield return new TestCaseData(name).Returns(null);
        }

        /// <summary>
        /// The Unity AI Assistant package (com.unity.ai.assistant) runs an MCP bridge in the editor.
        /// When an MCP client connects during a test run, the bridge checks the client's executable
        /// and can log this warning from Unity.AI.MCP.Editor.Security.ExecutableIdentityCollector.
        /// It comes from the editor tooling, not from the game, so the log checks skip it and
        /// nothing else.
        /// </summary>
        internal static bool IsAssistantBridgeLog(string message) =>
            message.StartsWith("Failed to collect Windows signature for ", StringComparison.Ordinal);

        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            // The scene alone: the UI would cover the bottom of the view and move the camera limits.
            previousUiHook = TowerBootstrap.UiHook;
            TowerBootstrap.UiHook = null;
            var devHook = previousHook;
            // The dev hook still attaches the console; the start stays a new local tower whatever the default becomes.
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                var source = TowerSource.New(1);
                source.LocalOnly = true;
                loaded.StartSource = source;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SceneBootsAndPublishesFrames()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 10, "a Running frame");
            Assert.AreEqual(1, tower.Host.Speed);
            Assert.AreEqual(1, tower.Frame!.Speed);

            var firstStep = tower.Frame.Step;
            var started = Time.realtimeSinceStartup;
            yield return Until(() => Time.realtimeSinceStartup - started >= 2, 5, "two seconds");
            var rise = tower.Frame.Step - firstStep;
            // Speed 1 is 6 steps a second: about 12 in two seconds.
            Assert.That(rise, Is.InRange(6, 20), "steps in two seconds at speed 1");
        }

        [UnityTest]
        public IEnumerator StateGoesFromLoadingToPlayingAndTheLabelFollowsIt()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            var phases = new List<ClientPhase> { tower.State.Phase };
            tower.StateChanged += state => phases.Add(state.Phase);
            if (tower.State.Phase == ClientPhase.Loading) Assert.AreEqual(TowerBootstrap.LoadingMessage, tower.LabelText, "the label says the tower loads");
            yield return Until(() => tower.State.Phase == ClientPhase.Playing, 10, "Playing");
            Assert.AreEqual(ClientPhase.Playing, phases[phases.Count - 1]);
            CollectionAssert.IsSubsetOf(phases, new[] { ClientPhase.Loading, ClientPhase.Playing }, "a local dev tower only loads, then plays");
            yield return null;
            Assert.IsNull(tower.LabelText, "no line over a running tower");
            Assert.IsFalse(tower.GetComponent<StatusLabel>().enabled);
        }

        [UnityTest]
        public IEnumerator StatusLabelStaysOffWhileTheUiIsAttached()
        {
            // A UI hook that only marks the UI as attached: the label must not draw its English line.
            TowerBootstrap.UiHook = loaded => loaded.UiAttached = true;
            yield return LoadTower();
            var tower = bootstrap!;
            var label = tower.GetComponent<StatusLabel>();
            var seen = new List<ClientPhase>();
            while (tower.State.Phase != ClientPhase.Playing)
            {
                seen.Add(tower.State.Phase);
                Assert.IsFalse(label.enabled, "the label is off in " + tower.State);
                Assert.IsNull(tower.LabelText);
                yield return null;
                if (seen.Count > 600) Assert.Fail("the tower never played");
            }
            Assert.IsFalse(label.enabled);
        }

        [UnityTest]
        [Timeout(300000)]
        [TestCaseSource(nameof(DevTowerCases))]
        public IEnumerator EachDevTowerLoadsAndRuns600StepsAtSpeedFiveWithoutErrors(string name)
        {
            // The two loads are the only lines the run may log, besides the editor's MCP bridge (IsAssistantBridgeLog).
            var newTower = new Regex(@"^sim: Loaded new tower \(seed 1\) at step 0$");
            var devTower = new Regex("^sim: Loaded dev tower " + Regex.Escape(name) + " at step ");
            LogAssert.Expect(LogType.Log, newTower);
            LogAssert.Expect(LogType.Log, devTower);
            var logged = new List<(LogType Type, string Message)>();
            void Note(string message, string stackTrace, LogType type)
            {
                lock (logged) logged.Add((type, message));
            }
            Application.logMessageReceivedThreaded += Note;
            try
            {
                yield return LoadTower();
                var tower = bootstrap!;
                yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 10, "the first tower");

                var limit = name == "full-15k" ? 120 : 30;
                var started = Time.realtimeSinceStartup;
                tower.Host.Replace(DevTowers.Load(name));
                tower.Host.SetSpeed(5);
                yield return Until(() => tower.Frame!.TowerEpoch == 1 && tower.Frame.Phase == HostPhase.Running, limit, name + " running");
                var start = tower.Frame!.Step;
                var remaining = limit - (Time.realtimeSinceStartup - started);
                yield return Until(() => tower.Frame.Step >= start + 600, remaining, name + " 600 steps on from " + start);
                Assert.AreEqual(HostPhase.Running, tower.Frame.Phase);
            }
            finally
            {
                Application.logMessageReceivedThreaded -= Note;
            }
            List<string> unexpected;
            lock (logged)
            {
                unexpected = logged
                    .Where(line => !IsAssistantBridgeLog(line.Message) && !(line.Type == LogType.Log && (newTower.IsMatch(line.Message) || devTower.IsMatch(line.Message))))
                    .Select(line => "[" + line.Type + "] " + line.Message)
                    .ToList();
            }
            CollectionAssert.IsEmpty(unexpected, "no other log lines");
        }

        [UnityTest]
        public IEnumerator CmdBuildFloorThroughTheConsoleIsAccepted()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            var runner = tower.GetComponent<ConsoleRunner>();
            Assert.IsNotNull(runner, "DevAttach adds the ConsoleRunner");
            var results = new List<CommandResult>();
            runner.CommandFinished += results.Add;

            // A new tower has no lobby, and a floor needs one under it.
            runner.Enqueue("cmd {\"type\":\"buildLobby\",\"level\":1,\"x0\":10,\"x1\":40,\"height\":1}");
            runner.Enqueue("floor 2 10 40");
            yield return Until(() => results.Count == 2, 10, "two command results");
            Assert.IsTrue(results[0].Ok, "lobby: " + results[0].Error);
            Assert.IsTrue(results[1].Ok, "floor: " + results[1].Error);
        }

        [UnityTest]
        public IEnumerator OverlayShowsOnlyWhileTheConsoleIsOpen()
        {
            yield return LoadTower();
            var overlay = bootstrap!.GetComponent<DebugOverlay>();
            var console = bootstrap.GetComponent<DevConsole>();
            Assert.IsNotNull(overlay, "DevAttach adds the overlay");
            Assert.IsNotNull(console, "DevAttach adds the console");
            if (console.HasFocus) console.Toggle();
            Assert.IsFalse(overlay.Visible, "closed console: no overlay");
            console.Toggle();
            Assert.IsTrue(overlay.Visible, "open console: the overlay shows");
            console.Toggle();
            Assert.IsFalse(overlay.Visible, "closed again: the overlay hides");
        }

        [UnityTest]
        public IEnumerator HiddenOverlayIsDisabledUnlessItLogs()
        {
            yield return LoadTower();
            var overlay = bootstrap!.GetComponent<DebugOverlay>();
            Assert.IsNotNull(overlay, "DevAttach adds the overlay");
            overlay.Visible = false;
            overlay.LogLines = false;
            Assert.IsFalse(overlay.enabled, "hidden and not logging");
            overlay.LogLines = true;
            Assert.IsTrue(overlay.enabled, "hidden but logging");
            overlay.LogLines = false;
            overlay.Visible = true;
            Assert.IsTrue(overlay.enabled, "shown");
        }

        [UnityTest]
        public IEnumerator ConsoleLineThatWaitsTooLongFails()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 10, "a Running frame");
            var runner = tower.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            runner.LineFinished += (message, ok) => finished.Add((message, ok));
            runner.LineTimeoutSeconds = 0f;

            // A year of steps cannot finish within one frame, so the line times out.
            runner.Enqueue("days 365");
            yield return Until(() => finished.Count == 1, 10, "the line to finish");
            Assert.IsFalse(finished[0].ok, finished[0].message);
            StringAssert.StartsWith("failed: timed out after 0 s", finished[0].message);
            Assert.IsFalse(runner.Busy);
        }

        [UnityTest]
        public IEnumerator ShotLineWritesAPngOfTheScreen()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 10, "a Running frame");
            var path = System.IO.Path.Combine(ShotRunner.OutputDirectory, "boot-tests-shot-line.png");
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            var runner = tower.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            runner.LineFinished += (message, ok) => finished.Add((message, ok));

            // The default play look: the tower's own weather, bloom and depth of field all on.
            runner.Enqueue("shot boot-tests-shot-line");
            yield return Until(() => finished.Count == 1, 10, "the shot line");
            Assert.IsTrue(finished[0].ok, finished[0].message);
            Assert.IsTrue(System.IO.File.Exists(path), path);
            var bytes = System.IO.File.ReadAllBytes(path);
            System.IO.File.Delete(path);
            var texture = new Texture2D(2, 2);
            Assert.IsTrue(texture.LoadImage(bytes), "a PNG");
            Assert.AreEqual(Screen.width, texture.width);
            Assert.AreEqual(Screen.height, texture.height);
            // A new tower has no structure, so a row three quarters up the screen, well above the city band
            // and the hills that depth of field blurs, is the sky: SKY_STOPS of the drawn phase at the
            // altitude where that row's ray meets the tower front, under the weather's overcast. The median
            // of nine pixels across the row leaves out a cloud or a rain streak.
            var row = texture.height * 3 / 4;
            var reds = new List<int>();
            var greens = new List<int>();
            var blues = new List<int>();
            for (var i = 1; i <= 9; i++)
            {
                Color32 pixel = texture.GetPixel(texture.width * i / 10, row);
                reds.Add(pixel.r);
                greens.Add(pixel.g);
                blues.Add(pixel.b);
            }
            Object.Destroy(texture);
            reds.Sort();
            greens.Sort();
            blues.Sort();
            var ray = tower.TowerCamera.GetComponent<Camera>().ScreenPointToRay(new Vector3(Screen.width / 2f, row + 0.5f, 0f));
            var worldY = ray.origin.y - ray.direction.y * ray.origin.z / ray.direction.z;
            var phase = TimeOfDay.PhaseAt(tower.RenderClock.RenderStep);
            var sky = SkyColors.Blend(phase, SkyColors.AltitudeAtWorldY(worldY)).Lerp(WeatherLook.OvercastColor, tower.Weather.Overcast);
            // Within 3 per channel: the gradient is mixed in the shader in floats, without the TS rounding.
            var message = "drawn (" + reds[4] + ", " + greens[4] + ", " + blues[4] + "), sky " + sky + ", overcast " + tower.Weather.Overcast;
            Assert.That(reds[4], Is.InRange(sky.R - 3, sky.R + 3), "red, " + message);
            Assert.That(greens[4], Is.InRange(sky.G - 3, sky.G + 3), "green, " + message);
            Assert.That(blues[4], Is.InRange(sky.B - 3, sky.B + 3), "blue, " + message);
        }

        IEnumerator LoadTower()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
        }

        static IEnumerator Until(Func<bool> condition, double seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out after " + seconds.ToString("0.#") + " s waiting for " + what);
                yield return null;
            }
        }
    }
}
