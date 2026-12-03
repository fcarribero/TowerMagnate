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
    public sealed class PeopleRendererTests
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
                loaded.StartSource = DevTowers.Load("full-15k");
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

        [UnityTest]
        public IEnumerator Draws15kPeopleInOneCall()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 120, "full-15k to load");
            yield return RunLine("hour 12");
            yield return Until(() => tower.Frame!.PeopleCount > 10_000, 30, "a frame with the noon crowd");
            yield return null;
            yield return null;

            var people = tower.People;
            Assert.AreEqual(tower.Frame!.PeopleCount, people.UploadedPeople, "the taken frame's people are on the GPU");
            Assert.AreEqual(tower.Frame.LookCount, people.UploadedLooks, "and its looks");

            var towerCamera = tower.TowerCamera;
            towerCamera.SetZoom(2, null);
            towerCamera.Advance(CameraMath.ZoomEaseSeconds);
            towerCamera.CenterOn(250f, 20f);
            yield return null;
            var shot = ShotRunner.Render(towerCamera.GetComponent<Camera>(), 1920, 1080);
            Object.Destroy(shot);

            Assert.AreEqual(1, people.LastDrawCalls, "one draw for everyone");
            Assert.AreEqual(tower.Frame.PeopleCount, people.LastDrawnInstances);
            // An error or exception logged anywhere in the test fails it (the test framework's LogAssert default).
        }

        IEnumerator RunLine(string line)
        {
            var runner = bootstrap!.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue(line);
            yield return Until(() => finished.Count == 1, 300, "'" + line + "'");
            runner.LineFinished -= Note;
            Assert.IsTrue(finished[0].ok, line + ": " + finished[0].message);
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
