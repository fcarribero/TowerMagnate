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
    public sealed class CameraConsoleTests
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
        /// `zoom 1` through the console runner eases the camera to zoom stop 1, `goto 20 100` puts the
        /// middle of level 20 at column 100 in the middle of the view, `goto 15` moves only up or down,
        /// and `goto 0` fails because there is no level 0.
        /// </summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ZoomAndGotoMoveTheCamera()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 30, "vertical-slice running");
            var camera = tower.TowerCamera;
            Assert.AreEqual(TowerCamera.DefaultStop, camera.Zoom, 0.01f, "the camera starts at the default stop");

            var runner = tower.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            try
            {
                runner.Enqueue("zoom 1");
                yield return Until(() => finished.Count == 1, 10, "'zoom 1'");
                Assert.IsTrue(finished[0].ok, finished[0].message);
                // The ease takes 150 ms.
                yield return Until(() => Math.Abs(camera.Zoom - 1f) < 0.001f, 5, "zoom stop 1");
                // The last frames of the ease still move the view around its anchor; let it end.
                var easeOver = Time.realtimeSinceStartup + 0.3f;
                yield return Until(() => Time.realtimeSinceStartup > easeOver, 5, "the end of the ease");
                Assert.AreEqual(1f, camera.Zoom, 1e-4f, "zoom stop 1");

                runner.Enqueue("goto 20 100");
                yield return Until(() => finished.Count == 2, 10, "'goto 20 100'");
                Assert.IsTrue(finished[1].ok, finished[1].message);
                Assert.AreEqual(100.5f, camera.Center.X, 0.001f, "column 100 in the middle");
                Assert.AreEqual(WorldMap.FloorY(20) + WorldMap.FloorHeight / 2f, camera.Center.Y, 0.001f, "level 20 in the middle");
                yield return null;
                Assert.AreEqual(100.5f, camera.transform.position.x, 0.001f, "the camera moved there");

                runner.Enqueue("goto 15");
                yield return Until(() => finished.Count == 3, 10, "'goto 15'");
                Assert.IsTrue(finished[2].ok, finished[2].message);
                Assert.AreEqual(100.5f, camera.Center.X, 0.001f, "without a column the view keeps its x");
                Assert.AreEqual(WorldMap.FloorY(15) + WorldMap.FloorHeight / 2f, camera.Center.Y, 0.001f, "level 15 in the middle");

                runner.Enqueue("goto 0");
                yield return Until(() => finished.Count == 4, 10, "'goto 0'");
                Assert.IsFalse(finished[3].ok, "there is no level 0: " + finished[3].message);
                Assert.AreEqual(1f, camera.Zoom, 0.001f, "the zoom stays at 1");
            }
            finally
            {
                runner.LineFinished -= Note;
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
