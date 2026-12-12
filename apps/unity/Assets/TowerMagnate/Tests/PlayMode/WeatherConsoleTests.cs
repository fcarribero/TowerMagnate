using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class WeatherConsoleTests
    {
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
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
                loaded.InitialSpeed = 0;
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

        /// <summary>
        /// vertical-slice at speed 0: the hash, then `weather rain` through the console runner, 60
        /// frames, the hash again. The engine state is the same and the look rains.
        /// </summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ForcedLookNeverTouchesTheEngine()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 30, "vertical-slice running");
            Assert.AreEqual(0, tower.Host.Speed, "speed 0");
            Assert.AreNotEqual(WeatherLook.Rainy, tower.Frame!.Weather, "vertical-slice is not rainy at its step, so the rain comes from the console");

            string? before = null;
            tower.Host.Ask(new HashQuery(), hash => before = hash);
            yield return Until(() => before != null, 10, "the first hash");

            var runner = tower.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue("weather rain");
            yield return Until(() => finished.Count == 1, 10, "'weather rain'");
            runner.LineFinished -= Note;
            Assert.IsTrue(finished[0].ok, finished[0].message);

            for (var frame = 0; frame < 60; frame++) yield return null;

            string? after = null;
            tower.Host.Ask(new HashQuery(), hash => after = hash);
            yield return Until(() => after != null, 10, "the second hash");
            Assert.AreEqual(before, after, "the forced look leaves the engine alone");
            Assert.Greater(tower.Weather.Rain, 0f, "the look rains");
            Assert.AreNotEqual(WeatherLook.Rainy, tower.Frame!.Weather, "the frame keeps the engine's weather");
        }

        /// <summary>vertical-slice with forced rain: the rain's pace follows the game speed (WeatherLook.RainPace) and stops on a pause.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RainPaceFollowsTheGameSpeed()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 30, "vertical-slice running");
            var runner = tower.GetComponent<ConsoleRunner>();
            runner.Enqueue("weather rain");
            yield return Until(() => tower.Weather.Rain > 0f, 10, "the rain");
            Assert.AreEqual(0.0, tower.Rain.Pace, "paused");
            foreach (var speed in new[] { 1, 2, 3, 4 })
            {
                tower.Host.SetSpeed(speed);
                var want = WeatherLook.RainPace(GameClock.Multipliers[speed]);
                yield return Until(() => Math.Abs(tower.Rain.Pace - want) < 1e-9, 10, "the pace at speed " + speed);
            }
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
