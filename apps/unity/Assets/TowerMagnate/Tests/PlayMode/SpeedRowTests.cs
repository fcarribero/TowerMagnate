using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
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
    /// <summary>The speed row, its keys, the skip list and the Esc chain on the running game.</summary>
    public sealed class SpeedRowTests
    {
        const float Tolerance = 0.01f;

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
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
            input.TearDown();
        }

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            // The first load of a run can take longer than the frame count of later ones; wait by real time.
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            var ui = UiRoot.Current;
            Assert.IsNotNull(ui, "the UI attached");
            // The batch screen is 640 x 480, under the UI's minimum; the scale follows 1280 x 720 instead.
            ui!.ScreenSizeOverride = new Vector2Int(1280, 720);
            for (var index = 0; index < 5; index++) yield return null;
        }

        static IEnumerator Until(Func<bool> condition, string what)
        {
            for (var index = 0; index < 300 && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        [UnityTest]
        public IEnumerator RowSitsSixUnderTheDateBlockWithButtonsFourApart()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var date = ui.TopBar.Root.Q("tm-topbar-date-block");
            Assert.IsNotNull(date);
            // In the clock card, right of the time.
            var card = date.worldBound;
            var row = ui.SpeedRow.Root.worldBound;
            var time = ui.TopBar.Root.Q("tm-topbar-time-slot").worldBound;
            Assert.GreaterOrEqual(row.x, time.xMax - Tolerance, "right of the time");
            Assert.LessOrEqual(row.xMax, card.xMax + Tolerance, "inside the clock card");
            Assert.GreaterOrEqual(row.y, card.y - Tolerance, "inside the clock card");
            Assert.LessOrEqual(row.yMax, card.yMax + Tolerance, "inside the clock card");
            VisualElement? previous = null;
            for (var speed = 0; speed <= GameSpeeds.Fastest; speed++)
            {
                var button = ui.SpeedRow.Button(speed).worldBound;
                Assert.AreEqual(16f, button.width, 1f / UiRoot.Current!.Scale + 0.01f, speed + " width");
                Assert.AreEqual(14f, button.height, 1f / UiRoot.Current!.Scale + 0.01f, speed + " height");
                if (previous != null) Assert.Greater(button.x, previous.worldBound.xMax - Tolerance, speed + " is after the one before");
                previous = ui.SpeedRow.Button(speed);
            }
            Assert.Greater(ui.SpeedRow.SkipButton.worldBound.x, previous!.worldBound.xMax - Tolerance, "the skip button follows");
            Assert.IsTrue(ui.SpeedRow.Button(0).ClassListContains(SpeedRowPresenter.ActiveUssClassName), "Pausa is lit at speed 0");

            var pick = ui.SpeedRow.Button(2).panel.Pick(ui.SpeedRow.Button(2).worldBound.center);
            Assert.IsTrue(pick == ui.SpeedRow.Button(2) || ui.SpeedRow.Button(2).Contains(pick), "the 2x button takes the click, got " + pick?.name);

            ui.SpeedRow.OpenList();
            yield return null;
            yield return null;
            Assert.IsTrue(ui.SpeedRow.ListOpen);
            Assert.AreEqual(DisplayStyle.Flex, ui.SpeedRow.List.resolvedStyle.display);
            Assert.AreEqual(ui.SpeedRow.SkipButton.worldBound.yMax + 2f, ui.SpeedRow.List.worldBound.y, 1f / ui.Scale + Tolerance, "the list hangs 2 under the skip button");
            Assert.GreaterOrEqual(ui.SpeedRow.List.worldBound.width, 110f);
        }

        [UnityTest]
        public IEnumerator KeysPickSpeedsPauseAndStopWhileATextFieldHasFocus()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return Load();
            var ui = UiRoot.Current!;
            var host = bootstrap!.Host;

            input.PressAndRelease(keyboard.digit2Key);
            yield return Until(() => host.Speed == 2, "the key 2 picks x5");
            yield return null;
            Assert.IsTrue(ui.SpeedRow.Button(2).ClassListContains(SpeedRowPresenter.ActiveUssClassName), "2x is lit");

            input.PressAndRelease(keyboard.spaceKey);
            yield return Until(() => host.Speed == 0, "Space pauses");
            input.PressAndRelease(keyboard.spaceKey);
            yield return Until(() => host.Speed == 2, "Space resumes at x5");

            input.PressAndRelease(keyboard.numpad4Key);
            yield return Until(() => host.Speed == 4, "the keypad 4 picks x50");

            var field = new TextField { name = "speed-test-field" };
            ui.Layer(UiLayer.Windows).Add(field);
            field.Focus();
            yield return null;
            Assert.IsTrue(ui.TextFieldFocused, "the text field has focus");
            Assert.IsTrue(CameraInput.KeysBlocked?.Invoke() == true, "the camera keys stop while the player types");
            input.PressAndRelease(keyboard.digit1Key);
            for (var index = 0; index < 5; index++) yield return null;
            Assert.AreEqual(4, host.Speed, "the key 1 goes to the field");
            field.Blur();
            field.RemoveFromHierarchy();
            yield return null;
            Assert.IsFalse(ui.TextFieldFocused);
        }

        [UnityTest]
        public IEnumerator SkipRunsAtX20AndAPickedSpeedEndsIt()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var host = bootstrap!.Host;
            ui.SpeedRow.Pick(2);
            yield return Until(() => host.Speed == 2, "x5");

            ui.SpeedRow.StartSkip(SkipTarget.NextMonday);
            yield return Until(() => host.Speed == SkipAhead.SkipSpeed, "the skip runs at x20");
            Assert.IsTrue(ui.SpeedRow.Skip.Running);
            yield return null;
            Assert.IsTrue(ui.SpeedRow.SkipButton.ClassListContains(SpeedRowPresenter.ActiveUssClassName), "the skip button is lit");

            ui.SpeedRow.CancelSkip();
            yield return Until(() => host.Speed == 2, "a cancelled skip goes back to x5");

            ui.SpeedRow.StartSkip(SkipTarget.NextEvent);
            yield return Until(() => host.Speed == SkipAhead.SkipSpeed, "x20 again");
            ui.SpeedRow.Pick(4);
            Assert.IsFalse(ui.SpeedRow.Skip.Running, "picking a speed ends the skip");
            yield return Until(() => host.Speed == 4, "the picked speed stays");

            ui.SpeedRow.StartSkip(SkipTarget.NextEvent);
            ui.SpeedRow.TogglePause();
            Assert.IsFalse(ui.SpeedRow.Skip.Running, "pausing ends the skip");
            yield return Until(() => host.Speed == 0, "paused");
            Assert.AreEqual(4, ui.SpeedRow.Remembered, "the old speed waits under the pause");
        }

        [UnityTest]
        public IEnumerator HostEventsPauseTheGameAndEndSkips()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var host = bootstrap!.Host;
            var row = ui.SpeedRow;
            var epoch = bootstrap.Frame!.TowerEpoch;
            var bomb = new DecisionOpenedEvent { Step = 1, EventId = "e1", Kind = "bomb", DeadlineStep = 400 };

            // The subscription UiRoot makes once the host exists.
            var field = typeof(SimHost).GetField("EventRaised", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "SimHost.EventRaised has a backing field");
            var handlers = (field!.GetValue(host) as Delegate)?.GetInvocationList() ?? Array.Empty<Delegate>();
            Assert.IsTrue(Array.Exists(handlers, handler => handler.Target == row && handler.Method.Name == nameof(SpeedRowPresenter.OnEvent)),
                "the speed row listens to SimHost.EventRaised");

            row.Pick(2);
            yield return Until(() => host.Speed == 2, "x5");
            row.OnEvent(bomb, epoch);
            yield return Until(() => host.Speed == 0, "a bomb at x5 pauses");
            Assert.AreEqual(2, row.Remembered, "Space resumes at x5");

            row.Pick(2);
            yield return Until(() => host.Speed == 2, "x5");
            row.StartSkip(SkipTarget.NextMonday);
            yield return Until(() => host.Speed == SkipAhead.SkipSpeed, "the skip runs at x20");
            row.OnEvent(bomb, epoch);
            Assert.IsFalse(row.Skip.Running, "the bomb ends the skip");
            yield return Until(() => host.Speed == 0, "a bomb during a skip pauses");
            Assert.AreEqual(2, row.Remembered, "Space resumes at x5, not x20");

            row.TogglePause();
            yield return Until(() => host.Speed == 2, "resumed at x5");
            row.StartSkip(SkipTarget.NextMonday);
            yield return Until(() => host.Speed == SkipAhead.SkipSpeed, "x20 again");
            row.OnEvent(new StarsChangedEvent { Step = 1, Stars = 3 }, epoch);
            Assert.IsFalse(row.Skip.Running, "new stars end the skip");
            yield return Until(() => host.Speed == 2, "the skip goes back to x2");
            Assert.AreEqual(2, row.Remembered);

            row.Pick(3);
            yield return Until(() => host.Speed == 3, "x5 again");
            row.StartSkip(SkipTarget.NextEvent);
            yield return Until(() => host.Speed == SkipAhead.SkipSpeed, "x20 once more");
            row.OnEvent(bomb, epoch - 1);
            row.OnEvent(new StarsChangedEvent { Step = 1, Stars = 3 }, epoch - 1);
            for (var index = 0; index < 5; index++) yield return null;
            Assert.IsTrue(row.Skip.Running, "events of an older tower do not end the skip");
            Assert.AreEqual(SkipAhead.SkipSpeed, host.Speed, "nor pause it");
            row.CancelSkip();
            yield return Until(() => host.Speed == 3, "cancelled");
        }

        static void SendPointer<T>(VisualElement target) where T : PointerEventBase<T>, new()
        {
            using var pointer = PointerEventBase<T>.GetPooled(new Event { type = EventType.MouseMove, mousePosition = target.worldBound.center });
            pointer.target = target;
            target.SendEvent(pointer);
        }

        /// <summary>The web's title attributes and the status bar's kit tooltips: the hover text shows in the tooltip box after the delay.</summary>
        [UnityTest]
        public IEnumerator HoverTextsShowInTheTooltip()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var wait = new WaitForSecondsRealtime((TooltipPresenter.DelayMs + 300) / 1000f);

            SendPointer<PointerOverEvent>(ui.SpeedRow.Button(2));
            yield return wait;
            Assert.IsTrue(ui.Tooltip.Shown, "the speed button's text shows after the delay");
            Assert.AreEqual("5x (2)", ui.Tooltip.Text);
            SendPointer<PointerOverEvent>(ui.SpeedRow.Button(4));
            yield return wait;
            Assert.AreEqual("50x (4)", ui.Tooltip.Text, "moving to another button shows its text");
            SendPointer<PointerOverEvent>(ui.SpeedRow.Button(0));
            yield return wait;
            Assert.AreEqual("Pausa (Espacio)", ui.Tooltip.Text, "the pause button names its key");
            ui.SpeedRow.StartSkip(SkipTarget.NextMonday);
            yield return Until(() => ui.SpeedRow.SkipButton.tooltip == "Dejar de avanzar: El próximo lunes", "a running skip names its target");
            ui.SpeedRow.CancelSkip();
            yield return Until(() => ui.SpeedRow.SkipButton.tooltip == "Avanzar hasta...", "the skip button's text comes back");
            SendPointer<PointerOverEvent>(ui.TopBar.Root.Q("tm-topbar-money"));
            yield return wait;
            Assert.AreEqual("Finanzas", ui.Tooltip.Text, "the money block");
            SendPointer<PointerOverEvent>(ui.TopBar.Root.Q("tm-topbar-stars"));
            yield return wait;
            StringAssert.StartsWith("Rango actual: ", ui.Tooltip.Text, "the stars block");
            Assert.AreEqual(ui.TopBar.StarsTitle(), ui.Tooltip.Text);
            SendPointer<PointerOverEvent>(ui.TopBar.Root.Q("tm-topbar-weather"));
            yield return wait;
            StringAssert.StartsWith("Clima: ", ui.Tooltip.Text, "the weather block");
            StringAssert.EndsWith(" grados", ui.Tooltip.Text);
            SendPointer<PointerLeaveEvent>(ui.Document.rootVisualElement.Q("tm-root"));
            yield return null;
            Assert.IsFalse(ui.Tooltip.Shown, "leaving the UI hides it");
        }

        [UnityTest]
        public IEnumerator OneEscClosesOneThing()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var buttons = new[] { new DialogButton("NO", () => { }), new DialogButton("GO", () => { }, true) };
            var spec = new DialogSpec("speed-test", DialogKind.Decision, "TITLE", "Body", buttons, 1, "Deadline");
            ui.Dialogs.Show(spec);
            ui.Menu.Open();
            // The Menú is drawn over the dialogs, so the first Esc closes it.
            Assert.IsTrue(ui.Shortcuts.RunEscape(), "the Menú takes the first Esc");
            Assert.IsFalse(ui.Menu.IsOpen);
            Assert.IsTrue(ui.Dialogs.IsOpen("speed-test"), "the decision stays");
            Assert.IsTrue(ui.Shortcuts.RunEscape(), "the decision takes the next Esc");
            Assert.IsTrue(ui.Dialogs.IsOpen("speed-test"), "a decision stays open");
            ui.Dialogs.Close(spec);
            Assert.IsFalse(ui.Shortcuts.RunEscape(), "nothing left to close");
        }
    }
}
