using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The elevator window and the lobby window on the running every-unit tower (paused): its one
    /// standard shaft s65 (levels S3 to 40, four cars) and the main lobby l1x0. Buttons are pressed
    /// through the Input System's test mouse or, below the 640 x 480 batch screen, with a submit to
    /// the focused button once the panel shows it on top.
    /// </summary>
    public sealed class ElevatorWindowPlayTests
    {
        const string Shaft = "s65";
        const string Lobby = "l1x0";

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        object? previousUpdateMode;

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
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 600)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        /// <summary>
        /// A click on the element: through the test mouse when its center is on the batch screen,
        /// else as a submit to the focused button once the panel shows it is the one on top there.
        /// </summary>
        IEnumerator ClickElement(VisualElement element)
        {
            Assert.IsTrue(element.enabledInHierarchy, element.name + " is on");
            // A window taller than the window area scrolls its body, as the player would.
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
                element.Focus();
                yield return null;
                using (var submit = NavigationSubmitEvent.GetPooled()) element.panel.visualTree.SendEvent(submit);
                yield return null;
                element.Blur();
            }
            yield return null;
            yield return null;
        }

        static ElevatorWindowPresenter OpenElevator()
        {
            var presenter = Ui.Windows.Open(WindowKind.Elevator, Shaft) as ElevatorWindowPresenter;
            Assert.IsNotNull(presenter, "an elevator window opens on " + Shaft);
            return presenter!;
        }

        IEnumerator UntilLive(ElevatorWindowPresenter window)
        {
            yield return Until(() => window.Status == SlotStatus.Live, "the shaft's slot is built");
            yield return null;
            yield return null;
        }

        bool TryView(out ShaftInspection view)
        {
            view = null!;
            if (!Frame.Ui.Inspections.TryFind(InspectTarget.Shaft(Shaft), out InspectionSlot<ShaftInspection> slot) || slot.Status != SlotStatus.Live) return false;
            view = slot.View;
            return true;
        }

        int SlotVersion() => Frame.Ui.Inspections.TryFind(InspectTarget.Shaft(Shaft), out InspectionSlot<ShaftInspection> slot) ? slot.Version : -1;

        static bool Starred(ElevatorWindowPresenter window) => window.Title.EndsWith("*", StringComparison.Ordinal);

        [UnityTest]
        public IEnumerator ApplySendsConfigureShaftAndClearsTheAsterisk()
        {
            yield return Load();
            var window = OpenElevator();
            yield return UntilLive(window);
            Assert.AreEqual("Ascensor estándar · S3 a 40", window.Title);
            Assert.IsFalse(window.ApplyButton.enabledSelf, "Aplicar is off until something changes");
            var stop = window.StopToggle(40);
            Assert.IsNotNull(stop, "the shaft offers level 40");
            Assert.IsTrue(stop!.value, "40 is a stop");
            stop.value = false;
            yield return null;
            Assert.IsTrue(Starred(window), "the title has an asterisk while the draft has changes: " + window.Title);
            Assert.IsTrue(window.ApplyButton.enabledSelf, "Aplicar is on");
            Assert.IsTrue(TryView(out var before) && before.Stops.Contains(40), "nothing is sent before Aplicar");

            yield return ClickElement(window.ApplyButton);
            yield return Until(() => TryView(out var view) && !view.Stops.Contains(40), "configureShaft took 40 out of the stops");
            yield return Until(() => !Starred(window), "the asterisk goes once the saved stops are the draft's");
            Assert.IsFalse(window.Draft.Dirty);
            Assert.IsFalse(window.ApplyButton.enabledSelf, "Aplicar is off again");
            Assert.IsFalse(window.StopToggle(40)!.value, "the checkbox shows the saved stops");
        }

        [UnityTest]
        public IEnumerator DiscardRestoresTheView()
        {
            yield return Load();
            var window = OpenElevator();
            yield return UntilLive(window);
            window.SelectTab(ElevatorTab.Schedule);
            window.StopToggle(-3)!.value = false;
            window.DwellField(2).value = "50";
            yield return null;
            Assert.IsTrue(Starred(window));
            Assert.AreEqual("50", window.Draft.Schedule.Bands(window.DayType)[2].Dwell);

            // The slot is built again about once a real second; a refresh with the same saved settings keeps the edits.
            var version = SlotVersion();
            var deadline = Time.realtimeSinceStartup + 10f;
            while (SlotVersion() < version + 2 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(SlotVersion(), version + 2, "the slot refreshed twice");
            yield return null;
            Assert.IsFalse(window.StopToggle(-3)!.value, "the refresh kept the unchecked stop");
            Assert.AreEqual("50", window.DwellField(2).value, "the refresh kept the typed dwell");
            Assert.IsTrue(Starred(window), "and the asterisk");

            yield return ClickElement(window.DiscardButton);
            Assert.IsTrue(window.StopToggle(-3)!.value, "Descartar checks the saved stop again");
            Assert.AreEqual("30", window.DwellField(2).value, "Descartar puts the saved dwell back");
            Assert.IsFalse(Starred(window), "no asterisk");
            Assert.IsFalse(window.DiscardButton.enabledSelf, "Descartar is off with nothing to discard");
            Assert.IsTrue(TryView(out var view) && view.Stops.Contains(-3), "Descartar sends nothing");
        }

        [UnityTest]
        public IEnumerator TheRedFieldsFollowTheShownDayType()
        {
            yield return Load();
            var window = OpenElevator();
            yield return UntilLive(window);
            window.SelectTab(ElevatorTab.Schedule);
            window.SelectDayType(DayType.Weekend);
            window.DwellField(0).value = "25";
            yield return null;
            Assert.IsTrue(window.DwellInvalid(0), "the weekend's bad dwell is red");
            window.SelectDayType(DayType.Weekday);
            yield return null;
            Assert.AreEqual("30", window.DwellField(0).value, "the weekday's own dwell shows");
            Assert.IsFalse(window.DwellInvalid(0), "the weekday's valid dwell is not red");
            window.SelectDayType(DayType.Weekend);
            yield return null;
            Assert.IsTrue(window.DwellInvalid(0), "back on the weekend, the bad dwell is red again");
        }

        [UnityTest]
        public IEnumerator AddCarAndRemoveCar()
        {
            yield return Load();
            var window = OpenElevator();
            yield return UntilLive(window);
            window.SelectTab(ElevatorTab.Cars);
            yield return null;
            Assert.AreEqual(4, window.CarRowCount, "one row per car");
            var money = Frame.Money;

            yield return ClickElement(window.AddCarButton);
            yield return Until(() => TryView(out var view) && view.Cars.Count == 5, "Agregar cabina adds a car");
            yield return Until(() => window.CarRowCount == 5, "the Cabinas tab shows the fifth car");
            Assert.Less(Frame.Money, money, "the car was paid for");

            yield return ClickElement(window.RemoveCarButton(4));
            yield return Until(() => TryView(out var view) && view.Cars.Count == 4, "Quitar removes the car");
            yield return Until(() => window.CarRowCount == 4, "the Cabinas tab shows four cars again");
        }

        [UnityTest]
        public IEnumerator DeleteAsksFirst()
        {
            yield return Load();
            var window = OpenElevator();
            yield return UntilLive(window);
            yield return ClickElement(window.DemolishButton);
            yield return Until(() => Ui.Dialogs.Front != null, "a question opens");
            var front = Ui.Dialogs.Front!;
            Assert.AreEqual(ConfirmDialogs.DemolishShaft, front.Id);
            StringAssert.Contains("$", front.Body, "the body names the price of the shaft");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.IsTrue(Frame.Layout!.Shafts.Any(shaft => shaft.Id == Shaft), "nothing goes before the answer");

            var buttons = Ui.Layer(UiLayer.Dialogs).Query<Button>(className: DialogHost.ButtonUssClassName).ToList();
            Assert.AreEqual(2, buttons.Count, "Demoler and Cancelar");
            yield return ClickElement(buttons[1]);
            Assert.AreEqual(0, Ui.Dialogs.Count, "Cancelar closes the question");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.IsTrue(Frame.Layout!.Shafts.Any(shaft => shaft.Id == Shaft), "Cancelar keeps the shaft");

            yield return ClickElement(window.DemolishButton);
            yield return Until(() => Ui.Dialogs.Front != null, "the question opens again");
            buttons = Ui.Layer(UiLayer.Dialogs).Query<Button>(className: DialogHost.ButtonUssClassName).ToList();
            yield return ClickElement(buttons[0]);
            yield return Until(() => !Frame.Layout!.Shafts.Any(shaft => shaft.Id == Shaft), "Demoler removes the shaft");
            yield return Until(() => window.Status == SlotStatus.Gone, "the window shows the shaft is gone");
            Assert.IsFalse(window.DemolishButton.enabledInHierarchy, "a gone shaft's controls are off");
        }

        [UnityTest]
        public IEnumerator TheShotTokenPicksTheTabAndTheLupaOpensBothWindows()
        {
            yield return Load();
            Ui.Driver.Apply(new UiShotSpec { Open = { "shaft:auto:cars" } });
            var window = Ui.Windows.PresenterOf(WindowKind.Elevator, Shaft) as ElevatorWindowPresenter;
            Assert.IsNotNull(window, "shaft:auto opens the first shaft");
            Assert.AreEqual(ElevatorTab.Cars, window!.Tab);
            Ui.Windows.Close(WindowKind.Elevator, Shaft);

            // A middle level of the shaft, then a lobby cell that PickOrder gives to the lobby.
            var picked = PickOrder.Pick(new CellPoint(360.5f, 20), true, Frame.Layout!, Frame, bootstrap!.RenderClock.RenderStep);
            Assert.AreEqual(PickKind.Shaft, picked.Kind);
            var lobbyX = -1f;
            for (var column = 0; column < 370 && lobbyX < 0f; column++)
            {
                var pick = PickOrder.Pick(new CellPoint(column + 0.5f, 1), true, Frame.Layout!, Frame, bootstrap.RenderClock.RenderStep);
                if (pick.Kind == PickKind.Lobby && pick.Id == Lobby) lobbyX = column + 0.5f;
            }
            Assert.GreaterOrEqual(lobbyX, 0f, "a lobby cell has nothing in front");
            Ui.Driver.Apply(new UiShotSpec { Pointer = new[] { 360.5f, WorldMap.FloorY(20) + 1f }, Click = true });
            Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Elevator, Shaft), "the Lupa on the shaft opens its elevator window");
            Ui.Driver.Apply(new UiShotSpec { Pointer = new[] { lobbyX, WorldMap.FloorY(1) + 1f }, Click = true });
            var lobby = Ui.Windows.PresenterOf(WindowKind.Lobby, Lobby) as LobbyWindowPresenter;
            Assert.IsNotNull(lobby, "the Lupa on the lobby opens the lobby window");
            yield return Until(() => lobby!.Status == SlotStatus.Live, "the lobby's slot is built");
            Assert.AreEqual("Lobby · Piso 1", lobby!.Title);
            Assert.AreEqual("1/3", lobby.LevelText("plants"), "the plants upgrade bought once");
        }

        [UnityTest]
        public IEnumerator TheLobbyWindowBuysAnUpgrade()
        {
            yield return Load();
            var lobby = Ui.Windows.Open(WindowKind.Lobby, Lobby) as LobbyWindowPresenter;
            Assert.IsNotNull(lobby);
            yield return Until(() => lobby!.Status == SlotStatus.Live, "the lobby's slot is built");
            yield return null;
            var buy = lobby!.BuyButton("plants");
            Assert.IsNotNull(buy, "the lobby offers plants");
            var level = lobby.LevelText("plants");
            yield return ClickElement(buy!);
            yield return Until(() => lobby.LevelText("plants") != level, "the plants upgrade went up a level: " + level);
        }
    }
}
