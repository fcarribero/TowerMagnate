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
    /// The person marks on the running game: one more draw of the people buffer, in which only the
    /// followed people and the requesters show a mark. Each check renders the tower camera with the
    /// marks and without them and compares the pixels over a head.
    /// </summary>
    public sealed class PersonMarkRendererTests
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
        public IEnumerator OneDrawAndOnlyMarkedPeopleShow()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running, 120, "vertical-slice to load");
            // The morning rush: people walk and wait on the floors.
            yield return RunLine("hour 8.5");
            yield return Until(() => tower.Frame!.PeopleCount > 50, 30, "the morning crowd");
            yield return null;

            // Someone on a floor to follow, and someone else on a floor far from them and from the requesters.
            var frame = tower.Frame!;
            var followed = -1;
            var plain = -1;
            for (var index = 0; index < frame.PeopleCount && plain < 0; index++)
            {
                var record = frame.People[index];
                if (record.Mode != PeopleViews.ModeWalk && record.Mode != PeopleViews.ModeWait) continue;
                if ((record.bits & PersonRecord.RequesterBit) != 0 || VeryStressed(record)) continue;
                if (followed < 0) followed = index;
                else if (Math.Abs(record.toX - frame.People[followed].toX) > 8f && FarFromRequesters(frame, record)) plain = index;
            }
            Assert.GreaterOrEqual(followed, 0, "someone on a floor");
            Assert.GreaterOrEqual(plain, 0, "someone else on a floor");
            var followedId = frame.People[followed].id;
            var plainId = frame.People[plain].id;

            // Only a named person can be followed.
            yield return RunLine("cmd {\"type\":\"renamePerson\",\"personId\":\"p" + followedId + "\",\"name\":\"Ana\"}");
            yield return RunLine("cmd {\"type\":\"followPerson\",\"personId\":\"p" + followedId + "\"}");
            yield return Until(() => Has(tower.Frame!, followedId, PersonRecord.FollowedBit), 30, "the followed bit on p" + followedId);
            yield return null;
            yield return null;
            Assert.AreEqual(0u, Bits(tower.Frame!, plainId) & (uint)(PersonRecord.FollowedBit | PersonRecord.RequesterBit), "p" + plainId + " carries no mark");

            var marks = tower.PersonMarks;
            var people = tower.People;
            var camera = tower.TowerCamera.GetComponent<Camera>();
            tower.TowerCamera.SetZoom(4, null);
            tower.TowerCamera.Advance(CameraMath.ZoomEaseSeconds);
            var followedHead = Head(tower, followedId);
            tower.TowerCamera.CenterOn(followedHead.X, followedHead.Y);
            yield return null;

            var with = ShotRunner.Render(camera, Width, Height);
            Assert.AreEqual(1, marks.LastDrawCalls, "one draw for the marks");
            Assert.AreEqual(people.InstanceCount, marks.LastDrawnInstances, "over the whole people buffer");
            Assert.AreEqual(tower.Frame!.PeopleCount, people.InstanceCount);
            marks.enabled = false;
            var without = ShotRunner.Render(camera, Width, Height);
            marks.enabled = true;
            try
            {
                // Over the followed head: the 5 x 3 lamp mark, 3 to 6 art pixels over it.
                var changed = Changed(with, without, camera, Head(tower, followedId), out var lamp);
                Assert.Greater(changed, 0, "a mark over p" + followedId);
                Assert.Greater(lamp.r, lamp.b + 0.2f, "lamp (#f2d36b): " + lamp);
                Assert.Greater(lamp.g, lamp.b + 0.15f, "lamp (#f2d36b): " + lamp);

                // Over the other head: nothing, if it is on screen at all.
                var plainHead = Head(tower, plainId);
                var view = camera.WorldToViewportPoint(new Vector3(plainHead.X, plainHead.Y, 0f));
                if (view.x > 0.05f && view.x < 0.95f && view.y > 0.05f && view.y < 0.95f)
                {
                    Assert.AreEqual(0, Changed(with, without, camera, plainHead, out _), "no mark over p" + plainId);
                }
                tower.TowerCamera.CenterOn(plainHead.X, plainHead.Y);
                yield return null;
            }
            finally
            {
                Object.Destroy(with);
                Object.Destroy(without);
            }

            var plainWith = ShotRunner.Render(camera, Width, Height);
            marks.enabled = false;
            var plainWithout = ShotRunner.Render(camera, Width, Height);
            marks.enabled = true;
            try
            {
                Assert.AreEqual(0, Changed(plainWith, plainWithout, camera, Head(tower, plainId), out _), "no mark over p" + plainId);
            }
            finally
            {
                Object.Destroy(plainWith);
                Object.Destroy(plainWithout);
            }
        }

        static bool FarFromRequesters(RenderFrame frame, PersonRecord record)
        {
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var other = frame.People[index];
                if (((other.bits & PersonRecord.RequesterBit) != 0 || VeryStressed(other)) && Math.Abs(other.toX - record.toX) < 4f && Math.Abs(other.toY - record.toY) < 8f) return false;
            }
            return true;
        }

        /// <summary>A very stressed person carries the stress mark.</summary>
        static bool VeryStressed(PersonRecord record) => ((record.bits >> PersonRecord.StressShift) & 3u) == 2u;

        static uint Bits(RenderFrame frame, uint id)
        {
            var index = PersonPlace.IndexOf(frame.People, frame.PeopleCount, id);
            return index < 0 ? 0u : frame.People[index].bits;
        }

        static bool Has(RenderFrame frame, uint id, int bit) => (Bits(frame, id) & (uint)bit) != 0;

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

        /// <summary>
        /// The pixels that differ by more than 4/255 in the box from 1 art pixel under the head to 6
        /// over it, 3 pixels to each side. `last` is the last changed pixel of the marked render.
        /// </summary>
        static int Changed(Texture2D with, Texture2D without, Camera camera, Vec3 head, out Color last)
        {
            last = Color.clear;
            var low = camera.WorldToViewportPoint(new Vector3(head.X - 3 * WorldMap.ArtPixel, head.Y - WorldMap.ArtPixel, 0f));
            var high = camera.WorldToViewportPoint(new Vector3(head.X + 3 * WorldMap.ArtPixel, head.Y + 6 * WorldMap.ArtPixel, 0f));
            var x0 = Mathf.Clamp(Mathf.FloorToInt(low.x * Width), 0, Width - 1);
            var x1 = Mathf.Clamp(Mathf.CeilToInt(high.x * Width), 0, Width - 1);
            var y0 = Mathf.Clamp(Mathf.FloorToInt(low.y * Height), 0, Height - 1);
            var y1 = Mathf.Clamp(Mathf.CeilToInt(high.y * Height), 0, Height - 1);
            var changed = 0;
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var a = with.GetPixel(x, y);
                    var b = without.GetPixel(x, y);
                    if (Mathf.Abs(a.r - b.r) > 4f / 255f || Mathf.Abs(a.g - b.g) > 4f / 255f || Mathf.Abs(a.b - b.b) > 4f / 255f)
                    {
                        changed++;
                        last = a;
                    }
                }
            }
            return changed;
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
