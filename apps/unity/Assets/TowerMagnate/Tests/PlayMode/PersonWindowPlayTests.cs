using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The person window and Personas seguidas on the running every-unit tower (paused), clicked
    /// through the Input System's test mouse or, below the batch screen, with a submit:
    /// following and unfollowing, and the limit of 20.
    /// </summary>
    public sealed class PersonWindowPlayTests
    {
        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        object? previousUpdateMode;
        /// <summary>The people every-unit follows from the start (Ana, p43): unfollowed by Load and left out of People.</summary>
        readonly List<string> startFollowed = new List<string>();

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("every-unit");
                loaded.InitialSpeed = 0;
            };
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            previousUpdateMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UiTestPanel.EventSystemUpdateMode().SetValue(null, previousUpdateMode);
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            input.TearDown();
        }

        static UiRoot Ui => UiRoot.Current!;

        RenderFrame Frame => bootstrap!.Frame!;

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            Ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            input.Set(mouse.position, new Vector2(1f, 1f));
            for (var index = 0; index < 5; index++) yield return null;
            // every-unit follows a named person; the tests start from nobody followed.
            startFollowed.Clear();
            foreach (var person in Frame.Ui.Followed.People) startFollowed.Add(person.Id);
            foreach (var id in startFollowed) yield return Command(new UnfollowPersonCommand { PersonId = id });
            yield return Until(() => Frame.Ui.Followed.People.Count == 0, "nobody followed");
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 600)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        /// <summary>Brings the window to the front, as a press on it would, so the windows opened on top of each other leave it uncovered.</summary>
        IEnumerator ClickIn(WindowKind kind, string? target, VisualElement element)
        {
            Ui.Windows.Open(kind, target);
            yield return null;
            yield return ClickElement(element);
        }

        /// <summary>
        /// A click on the element: through the test mouse when its center is on the batch screen
        /// (640 x 480, which shows only the top left of the 1280 x 720 UI), else as a submit to the
        /// focused button once the panel shows it is the one on top there.
        /// </summary>
        IEnumerator ClickElement(VisualElement element)
        {
            // The window body scrolls when the window area is short: bring the element into view first.
            var scroll = element.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null)
            {
                scroll.ScrollTo(element);
                yield return null;
                yield return null;
            }
            var center = element.worldBound.center;
            var screen = ScreenOfPanel(center);
            if (screen.x >= 0f && screen.x < Screen.width && screen.y >= 0f && screen.y < Screen.height)
            {
                input.Set(mouse.position, screen);
                yield return null;
                input.Press(mouse.leftButton);
                yield return null;
                input.Release(mouse.leftButton);
            }
            else
            {
                var picked = element.panel.Pick(center);
                Assert.IsTrue(picked != null && (picked == element || element.Contains(picked)), element.name + " is on top at " + center + ", not " + picked?.name);
                // Navigation events go to the focused element: the button takes the focus, then the submit.
                element.Focus();
                yield return null;
                using (var submit = NavigationSubmitEvent.GetPooled()) element.panel.visualTree.SendEvent(submit);
                yield return null;
                element.Blur();
            }
            yield return null;
            yield return null;
        }

        /// <summary>The first count different people of the newest frame, as "p12", without the ones followed at the start (they have names).</summary>
        List<string> People(int count)
        {
            var ids = new List<string>();
            for (var index = 0; index < Frame.PeopleCount && ids.Count < count; index++)
            {
                var id = "p" + Frame.People[index].id.ToString(CultureInfo.InvariantCulture);
                if (!ids.Contains(id) && !startFollowed.Contains(id)) ids.Add(id);
            }
            Assert.AreEqual(count, ids.Count, "every-unit has " + count + " people at once");
            return ids;
        }

        IEnumerator Command(Command command)
        {
            CommandResult? result = null;
            Ui.Commands.Submit(command, null, done => result = done);
            yield return Until(() => result != null, "the result of " + command.Type);
            Assert.IsTrue(result!.Ok, command.Type + " is accepted: " + result.Error);
        }

        bool Followed(string id) => Frame.Ui.Followed.People.Any(person => person.Id == id);

        static PersonWindowPresenter OpenPerson(string id)
        {
            var presenter = Ui.Windows.Open(WindowKind.Person, id) as PersonWindowPresenter;
            Assert.IsNotNull(presenter, "a person window opens on " + id);
            return presenter!;
        }

        [UnityTest]
        public IEnumerator FollowAndUnfollowUpdateTheFollowedWindow()
        {
            yield return Load();
            var id = People(1)[0];
            var window = OpenPerson(id);
            yield return Until(() => window.Status == SlotStatus.Live, "the person's slot is built");
            yield return null;
            Assert.IsFalse(window.FollowButton.enabledSelf, "no name: Seguir is off");
            Assert.AreEqual("Poné un nombre para seguir a esta persona.", window.FollowReason);
            Assert.IsNotNull(window.Portrait.Texture, "the portrait is baked");

            yield return Command(new RenamePersonCommand { PersonId = id, Name = "Ana" });
            yield return Until(() => window.Title == "Ana" && window.FollowButton.enabledSelf, "the name shows and Seguir turns on");
            Assert.AreEqual("Seguir", window.FollowButton.text);

            var followed = Ui.Windows.Open(WindowKind.Followed) as FollowedWindowPresenter;
            Assert.IsNotNull(followed, "Personas seguidas opens");
            yield return null;
            Assert.AreEqual("Personas seguidas (0 de 20)", followed!.Title);
            Assert.IsTrue(followed.ShowsEmpty, "the empty-list text");

            yield return ClickIn(WindowKind.Person, window.PersonId, window.FollowButton);
            yield return Until(() => Followed(id), "Seguir follows the person");
            yield return Until(() => followed.RowCount == 1, "the row shows");
            Assert.AreEqual("Personas seguidas (1 de 20)", followed.Title);
            Assert.IsFalse(followed.ShowsEmpty);
            Assert.AreEqual("Ana", followed.NameOf(id));
            yield return Until(() => window.FollowButton.text == "Dejar de seguir", "the window offers Dejar de seguir");

            yield return ClickIn(WindowKind.Followed, null, followed.StopOf(id)!);
            yield return Until(() => !Followed(id), "the x unfollows the person");
            yield return Until(() => followed.RowCount == 0, "the row goes");
            Assert.AreEqual("Personas seguidas (0 de 20)", followed.Title);
            Assert.IsTrue(followed.ShowsEmpty);
            yield return Until(() => window.FollowButton.text == "Seguir", "the window offers Seguir again");

            // Following from the window again, then the window's Dejar de seguir.
            yield return ClickIn(WindowKind.Person, window.PersonId, window.FollowButton);
            yield return Until(() => followed.RowCount == 1, "followed again");
            yield return ClickIn(WindowKind.Person, window.PersonId, window.FollowButton);
            yield return Until(() => followed.RowCount == 0 && !Followed(id), "Dejar de seguir unfollows");
        }

        [UnityTest]
        public IEnumerator FollowDisabledAtTwenty()
        {
            yield return Load();
            var ids = People(FollowedBlock.MaxPeople + 1);
            for (var index = 0; index < ids.Count; index++)
            {
                yield return Command(new RenamePersonCommand { PersonId = ids[index], Name = "Persona " + index.ToString(CultureInfo.InvariantCulture) });
            }
            for (var index = 0; index < FollowedBlock.MaxPeople; index++) yield return Command(new FollowPersonCommand { PersonId = ids[index] });
            yield return Until(() => Frame.Ui.Followed.People.Count == FollowedBlock.MaxPeople, "20 people followed");

            var last = OpenPerson(ids[FollowedBlock.MaxPeople]);
            yield return Until(() => last.Status == SlotStatus.Live, "the 21st person's slot is built");
            yield return null;
            Assert.IsFalse(last.FollowButton.enabledSelf, "Seguir is off at 20 followed");
            Assert.AreEqual("Seguir", last.FollowButton.text);
            Assert.AreEqual("Ya seguís a 20 personas.", last.FollowReason);

            var first = OpenPerson(ids[0]);
            yield return Until(() => first.Status == SlotStatus.Live, "the first person's slot is built");
            yield return null;
            Assert.IsTrue(first.FollowButton.enabledSelf, "a followed person can always be unfollowed");
            Assert.AreEqual("Dejar de seguir", first.FollowButton.text);

            var followed = Ui.Windows.Open(WindowKind.Followed) as FollowedWindowPresenter;
            yield return null;
            Assert.AreEqual("Personas seguidas (20 de 20)", followed!.Title);
            Assert.AreEqual(FollowedBlock.MaxPeople, followed.RowCount);

            // One unfollowed: the 21st can be followed.
            yield return ClickIn(WindowKind.Person, first.PersonId, first.FollowButton);
            yield return Until(() => last.FollowButton.enabledSelf, "Seguir turns on under 20");
            Assert.IsNull(last.FollowReason);
        }
    }
}
