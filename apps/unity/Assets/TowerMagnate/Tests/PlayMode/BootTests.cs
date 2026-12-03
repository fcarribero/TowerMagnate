using System;
using System.Collections;
using System.Collections.Generic;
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

        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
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
        [Timeout(300000)]
        [TestCaseSource(nameof(DevTowerCases))]
        public IEnumerator EachDevTowerLoadsAndRuns600StepsAtSpeedFiveWithoutErrors(string name)
        {
            // The two loads are the only lines the run may log.
            LogAssert.Expect(LogType.Log, new Regex(@"^sim: Loaded new tower \(seed 1\) at step 0$"));
            LogAssert.Expect(LogType.Log, new Regex("^sim: Loaded dev tower " + Regex.Escape(name) + " at step "));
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
            LogAssert.NoUnexpectedReceived();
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
