using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The Estrés overlay on the running game: the tower goes dark and every person is drawn as a
    /// silhouette from black to red by their stress (StressViewRenderer).
    /// </summary>
    public sealed class StressViewRendererTests
    {
        const int Width = 640;
        const int Height = 480;

        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            // The scene alone: no window covers the tower.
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

        [UnityTest]
        public IEnumerator DarkensTheTowerAndDrawsTheStressSilhouettes()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 120, "vertical-slice to load");
            yield return RunLine("hour 8.5");
            yield return Until(() => tower.Frame!.PeopleCount > 50, 30, "the morning crowd");
            yield return null;

            var frame = tower.Frame!;
            var picked = -1;
            for (var index = 0; index < frame.PeopleCount && picked < 0; index++)
            {
                var mode = frame.People[index].Mode;
                if (mode == PeopleViews.ModeWalk || mode == PeopleViews.ModeWait) picked = index;
            }
            Assert.GreaterOrEqual(picked, 0, "someone on a floor");
            var id = frame.People[picked].id;

            var camera = tower.TowerCamera.GetComponent<Camera>();
            tower.TowerCamera.SetZoom(4, null);
            tower.TowerCamera.Advance(CameraMath.ZoomEaseSeconds);
            var head = Head(tower, id);
            tower.TowerCamera.CenterOn(head.X, head.Y);
            yield return null;
            var normal = ShotRunner.Render(camera, Width, Height);
            Assert.AreEqual(0, tower.StressView.LastDrawCalls, "no stress draws in the normal view");

            tower.Host.SetOverlay(OverlayKind.Stress);
            yield return Until(() => tower.StressView.Active, 30, "the stress view");
            yield return null;
            var stressed = ShotRunner.Render(camera, Width, Height);
            try
            {
                Assert.AreEqual(2, tower.StressView.LastDrawCalls, "the dimmer and the silhouettes");
                Assert.Less(Brightness(stressed), Brightness(normal) * 0.5f, "the tower goes dark");

                // Over the person: a silhouette pixel, no green or blue, red by the stress.
                var record = PersonAt(tower.Frame!, id);
                var red = 216f / 255f * record.stress / 255f;
                head = Head(tower, id);
                var at = camera.WorldToViewportPoint(new Vector3(head.X, head.Y - 2 * WorldMap.ArtPixel, 0f));
                var found = false;
                for (var dy = -2; dy <= 2 && !found; dy++)
                {
                    for (var dx = -2; dx <= 2 && !found; dx++)
                    {
                        var pixel = stressed.GetPixel(Mathf.RoundToInt(at.x * Width) + dx, Mathf.RoundToInt(at.y * Height) + dy);
                        found = pixel.g < 0.06f && pixel.b < 0.06f && Mathf.Abs(pixel.r - red) < 0.1f;
                    }
                }
                Assert.IsTrue(found, "a silhouette of red " + red.ToString("0.00") + " over p" + id);
            }
            finally
            {
                Object.Destroy(normal);
                Object.Destroy(stressed);
                tower.Host.SetOverlay(OverlayKind.Normal);
            }
        }

        static PersonRecord PersonAt(RenderFrame frame, uint id)
        {
            var index = PersonPlace.IndexOf(frame.People, frame.PeopleCount, id);
            Assert.GreaterOrEqual(index, 0, "p" + id + " is drawn");
            return frame.People[index];
        }

        static float Brightness(Texture2D texture)
        {
            var sum = 0f;
            var pixels = texture.GetPixels();
            foreach (var pixel in pixels) sum += pixel.r + pixel.g + pixel.b;
            return sum / pixels.Length;
        }

        static Vec3 Head(TowerBootstrap tower, uint id)
        {
            var frame = tower.Frame!;
            var index = PersonPlace.IndexOf(frame.People, frame.PeopleCount, id);
            Assert.GreaterOrEqual(index, 0, "p" + id + " is drawn");
            var record = frame.People[index];
            var t = PickOrder.LerpT(frame, tower.RenderClock.RenderStep);
            Assert.IsTrue(PersonPlace.TryHead(record, frame.Looks![record.look], t, tower.Animation.WrappedMs, out var head));
            return head;
        }

        IEnumerator RunLine(string line)
        {
            var runner = bootstrap!.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue(line);
            yield return Until(() => finished.Count == 1, 120, "'" + line + "'");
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
