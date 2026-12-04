using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The selection marker on the running vertical-slice tower at 08:30, paused: the front person
    /// window picks the person, the marker goes when the person is not drawn or the window closes,
    /// and the path comes only from the person's Live inspection slot.
    /// </summary>
    public sealed class SelectionMarkerPresenterTests
    {
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
                loaded.InitialSpeed = 0;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        static UiRoot Ui => UiRoot.Current!;

        RenderFrame Frame => bootstrap!.Frame!;

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            yield return Until(() => bootstrap!.Frame?.Phase == HostPhase.Running, 120, "the tower to run");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return RunLine("hour 8.5");
            yield return null;
        }

        /// <summary>Two people walking on a floor, in id order, far enough apart to tell their arrows apart.</summary>
        (string First, string Second) TwoWalkers()
        {
            var frame = Frame;
            var first = -1;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var record = frame.People[index];
                if (record.Mode != PeopleViews.ModeWalk && record.Mode != PeopleViews.ModeWait) continue;
                if (first < 0) first = index;
                else if (Math.Abs(record.toX - frame.People[first].toX) > 4f) return ("p" + frame.People[first].id, "p" + record.id);
            }
            Assert.Fail("two people on the floors");
            return ("", "");
        }

        Vec3 HeadOf(string id)
        {
            var frame = Frame;
            Assert.IsTrue(PersonPlace.TryNumber(id, out var number));
            var index = PersonPlace.IndexOf(frame.People, frame.PeopleCount, number);
            Assert.GreaterOrEqual(index, 0, id + " is drawn");
            var record = frame.People[index];
            Assert.IsTrue(PersonPlace.TryHead(record, frame.Looks![record.look], bootstrap!.RenderClock.T, bootstrap.Animation.WrappedMs, out var head));
            return head;
        }

        /// <summary>The arrow's tip x: the last quad is the body row over the tip, centred on it.</summary>
        static float ArrowX()
        {
            var selection = Ui.Selection;
            var last = selection.Quad(selection.QuadCount - 1);
            return (last.Min.X + last.Max.X) / 2f;
        }

        [UnityTest]
        public IEnumerator TheFrontPersonWindowSelectsAndClosingItHidesTheMarker()
        {
            yield return Load();
            var (first, second) = TwoWalkers();
            var markers = bootstrap!.Markers;

            Ui.Selection.Refresh();
            Assert.AreEqual(0, Ui.Selection.QuadCount, "no person window, no marker");
            Assert.AreEqual(0, markers.SelectionCount);

            Ui.Windows.Open(WindowKind.Person, first);
            Ui.Windows.Open(WindowKind.Person, second);
            yield return null;
            yield return null;
            Assert.AreEqual(second, Ui.SelectedPersonId);
            Assert.GreaterOrEqual(Ui.Selection.QuadCount, MarkerBuilder.ArrowQuads);
            Assert.AreEqual(Ui.Selection.QuadCount, markers.SelectionCount, "the quads are on the renderer");
            Assert.AreEqual(Snap(HeadOf(second).X), ArrowX(), 1e-4f, "the arrow is over the front window's person");

            // Bringing the first window to the front moves the arrow to its person.
            Ui.Windows.Open(WindowKind.Person, first);
            yield return null;
            Assert.AreEqual(first, Ui.SelectedPersonId);
            Assert.AreEqual(Snap(HeadOf(first).X), ArrowX(), 1e-4f, "the arrow follows the front window");

            // Closing it hands the selection back to the other window; closing that one too hides the marker.
            Ui.Windows.Close(WindowKind.Person, first);
            yield return null;
            Assert.AreEqual(Snap(HeadOf(second).X), ArrowX(), 1e-4f);
            Ui.Windows.Close(WindowKind.Person, second);
            yield return null;
            Assert.IsNull(Ui.SelectedPersonId);
            Assert.AreEqual(0, Ui.Selection.QuadCount, "no window, no marker");
            Assert.AreEqual(0, markers.SelectionCount, "and nothing on the renderer");
        }

        [UnityTest]
        public IEnumerator APersonNotDrawnShowsNoMarker()
        {
            yield return Load();
            var frame = Frame;
            // Someone inside with no unit holding them is not drawn (PlacePerson returns false); so is an id not in the frame.
            string? hidden = null;
            for (var index = 0; index < frame.PeopleCount && hidden == null; index++)
            {
                var record = frame.People[index];
                if (record.Mode == PeopleViews.ModeInside && ((record.span >> PersonRecord.UnitWidthShift) & 0xffu) == 0) hidden = "p" + record.id;
            }
            var absent = "p" + (frame.People[frame.PeopleCount - 1].id + 1000);
            Assert.AreEqual(-1, PersonPlace.IndexOf(frame.People, frame.PeopleCount, frame.People[frame.PeopleCount - 1].id + 1000));

            Ui.Windows.Open(WindowKind.Person, absent);
            yield return null;
            Assert.AreEqual(absent, Ui.SelectedPersonId, "the window is open and in front");
            Assert.AreEqual(0, Ui.Selection.QuadCount, "a person not in the frame shows no marker");
            Assert.AreEqual(0, bootstrap!.Markers.SelectionCount);

            if (hidden != null)
            {
                Ui.Windows.Open(WindowKind.Person, hidden);
                yield return null;
                Assert.AreEqual(hidden, Ui.SelectedPersonId);
                Assert.AreEqual(0, Ui.Selection.QuadCount, "a person inside with no unit shows no marker");
            }
            else
            {
                Debug.Log("SelectionMarkerPresenterTests: nobody inside without a unit at 08:30; the absent person covers the case");
            }
        }

        [UnityTest]
        public IEnumerator ThePathComesOnlyFromALiveSlot()
        {
            yield return Load();
            // Someone whose trip has a path of more than one cell, found by opening windows until a slot shows one.
            var frame = Frame;
            string? walker = null;
            var path = 0;
            for (var index = 0; index < frame.PeopleCount && walker == null; index++)
            {
                var record = frame.People[index];
                if (record.Mode != PeopleViews.ModeWalk) continue;
                var id = "p" + record.id;
                Ui.Windows.Open(WindowKind.Person, id);
                // Before the slot is built (Empty): the arrow alone.
                Ui.Selection.Refresh();
                Assert.AreEqual(MarkerBuilder.ArrowQuads, Ui.Selection.QuadCount, "no Live slot for " + id + " yet: the arrow, no path");
                yield return Until(() => LiveSlot(id) != null, 10, id + "'s slot");
                yield return null;
                var view = LiveSlot(id)!;
                if (view.Path.Count > 1)
                {
                    walker = id;
                    path = view.Path.Count;
                }
                else
                {
                    Assert.AreEqual(MarkerBuilder.ArrowQuads, Ui.Selection.QuadCount, id + " has no path");
                    Ui.Windows.Close(WindowKind.Person, id);
                    yield return null;
                }
                if (index > 40) break;
            }
            Assert.IsNotNull(walker, "someone walking with a planned path");
            Assert.AreEqual(MarkerBuilder.ArrowQuads + path - 1, Ui.Selection.QuadCount, "a leg for each path cell after the first, then the arrow");
            Assert.AreEqual(MarkerBuilder.PathYellow, Ui.Selection.Quad(0).Color, "the path comes first");

            // The slot states the presenter reads: only Live gives the path.
            var slot = Array.Find(Frame.Ui.Inspections.People, candidate => candidate.Target.Id == walker)!;
            var status = slot.Status;
            try
            {
                Assert.AreSame(slot.View, SelectionMarkerPresenter.ViewOf(Frame, walker!), "Live: the slot's view");
                slot.Status = SlotStatus.Gone;
                Assert.AreSame(SelectionMarkerPresenter.NoPath, SelectionMarkerPresenter.ViewOf(Frame, walker!), "Gone: no path");
                slot.Status = SlotStatus.Empty;
                Assert.AreSame(SelectionMarkerPresenter.NoPath, SelectionMarkerPresenter.ViewOf(Frame, walker!), "Empty: no path");
                Assert.AreEqual(0, SelectionMarkerPresenter.NoPath.Path.Count);
            }
            finally
            {
                slot.Status = status;
            }
        }

        PersonInspection? LiveSlot(string id)
        {
            foreach (var slot in Frame.Ui.Inspections.People)
            {
                if (slot.Status == SlotStatus.Live && slot.Target.Id == id) return slot.View;
            }
            return null;
        }

        static float Snap(float x) => (float)Math.Floor(x / WorldMap.ArtPixel + 0.5f) * WorldMap.ArtPixel;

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
