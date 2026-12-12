using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The tools on the running vertical-slice tower (paused) through the Input System's test mouse
    /// and keyboard: picking a tool, building by click and by drag, Esc, the refusal toast, the
    /// Topadora's question and the shortcuts while a text field has focus.
    /// </summary>
    public sealed class ToolInputPlayTests
    {
        /// <summary>Where the cell under test is put on the 640 x 480 batch screen: inside the tower view, between the top bar and the build bar.</summary>
        const float TargetScreenY = 300f;

        readonly InputTestFixture input = new InputTestFixture();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        Keyboard keyboard = null!;
        object? previousUpdateMode;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
                loaded.InitialSpeed = 0;
            };
            // A batch run never has the focus, and the panel's event system ignores input without it.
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

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap!.Frame?.Phase, "the tower runs");
            var ui = UiRoot.Current;
            Assert.IsNotNull(ui, "the UI attached");
            // The batch screen is 640 x 480, under the UI's minimum; the scale follows 1280 x 720 instead.
            ui!.ScreenSizeOverride = new Vector2Int(1280, 720);
            input.Set(mouse.position, new Vector2(1f, 1f));
            for (var index = 0; index < 5; index++) yield return null;
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 600)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        RenderFrame Frame => bootstrap!.Frame!;

        /// <summary>The screen point (origin bottom left) of a world point on the tower front, from TowerCamera's view math.</summary>
        Vector2 ScreenOf(float worldX, float worldY)
        {
            var camera = bootstrap!.TowerCamera;
            var units = camera.UnitsPerPixel;
            var center = camera.Center;
            return new Vector2((worldX - center.X) / units + Screen.width / 2f, (worldY - center.Y) / units + Screen.height / 2f);
        }

        /// <summary>The middle of a cell on the screen, with the camera moved so the cell sits in the tower view.</summary>
        IEnumerator Show(int column, int level)
        {
            var camera = bootstrap!.TowerCamera;
            var y = WorldMap.FloorY(level) + WorldMap.FloorHeight / 2f;
            camera.CenterOn(column + 0.5f, y - (TargetScreenY - Screen.height / 2f) * camera.UnitsPerPixel);
            yield return null;
            yield return null;
        }

        Vector2 CellScreen(int column, int level) => ScreenOf(column + 0.5f, WorldMap.FloorY(level) + WorldMap.FloorHeight / 2f);

        IEnumerator PointAt(int column, int level)
        {
            input.Set(mouse.position, CellScreen(column, level));
            yield return null;
            yield return null;
            Assert.IsFalse(UiRoot.Current!.Pointer.OverUi, "the cell (" + column + ", " + level + ") at " + CellScreen(column, level) + " is in the tower view");
        }

        IEnumerator ClickAt(int column, int level)
        {
            yield return PointAt(column, level);
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
        }

        IEnumerator PressKey(KeyControl key)
        {
            input.PressAndRelease(key);
            yield return null;
            yield return null;
        }

        /// <summary>The first spot from level 1 up where the check lets the command through.</summary>
        static bool TryFindSpot(RenderFrame frame, Func<int, int, Command> make, out int column, out int level)
        {
            var placement = PlacementInput.From(frame);
            for (level = 1; level < 40; level++)
            {
                for (column = 0; column < WorldMap.Columns - 12; column++)
                {
                    if (PlacementCheck.Check(make(column, level), placement) == null) return true;
                }
            }
            column = level = 0;
            return false;
        }

        [UnityTest]
        public IEnumerator PickAToolByClickAndByKey()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var tool = ToolbarModel.Categories[0].Tools[0].Id;
            ui.BuildBar.OpenCategory(ToolbarModel.Categories[0].Id);
            yield return null;
            var tile = ui.BuildBar.Root.Q("tm-buildbar-tile-" + tool);
            Assert.IsNotNull(tile, "the tile of " + tool);
            var center = tile!.worldBound.center;
            input.Set(mouse.position, new Vector2(center.x * ui.Scale, Screen.height - center.y * ui.Scale));
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
            yield return null;
            Assert.AreEqual(tool, ui.BuildBar.CurrentTool, "a click on the tile picks " + tool);
            Assert.AreEqual(tool, ui.Tools.Tool, "the tool input follows");
            Assert.IsNotNull(ui.Tools.Input, "a build tool has its state machine");

            yield return PressKey(keyboard.tKey);
            Assert.AreEqual(ToolIds.Bulldozer, ui.BuildBar.CurrentTool, "T picks the Topadora");
            Assert.IsInstanceOf<DemolishInput>(ui.Tools.Input);
            yield return PressKey(keyboard.hKey);
            Assert.AreEqual(ToolIds.Hand, ui.BuildBar.CurrentTool, "H picks the Manito");
            Assert.IsNull(ui.Tools.Input, "the Manito holds shafts, it has no command machine");
            yield return PressKey(keyboard.lKey);
            Assert.AreEqual(ToolIds.Inspect, ui.BuildBar.CurrentTool, "L picks the Lupa");
        }

        [UnityTest]
        public IEnumerator ClickingACellBuildsAnOffice()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select("office");
            Assert.AreEqual("office", ui.BuildBar.CurrentTool, "the office is unlocked on vertical-slice");
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildUnitCommand { UnitType = "office", X = x, Level = l }, out var column, out var level), "a free spot for an office");
            yield return Show(column, level);
            var before = Frame.LayoutVersion;
            var floatsBefore = ui.Floats.ActiveCount;
            yield return ClickAt(column, level);

            yield return Until(() => ui.Floats.ActiveCount > floatsBefore, "a floating cost rises");
            var shown = -1;
            for (var index = 0; index < FloatingAmounts.PoolSize; index++)
            {
                if (ui.Floats.ActiveAt(index)) shown = index;
            }
            StringAssert.StartsWith("-$", ui.Floats.LabelAt(shown).text, "a cost is -$X");
            yield return Until(() => Frame.LayoutVersion != before, "the layout changes");
            Assert.IsTrue(DemolishPlan.TryUnitAt(Frame.Layout!, column, level, out var unit), "an office stands where the click was");
            Assert.AreEqual("office", unit.Type);
            Assert.AreEqual("office", ui.BuildBar.CurrentTool, "a building tool stays selected after a placement");
            Assert.IsFalse(ui.Toasts.Visible, "no refusal");
        }

        [UnityTest]
        public IEnumerator DraggingAFloorBuildsTheRun()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select(ToolIds.Floor);
            const int Length = 4;
            // A run of new cells: the check passes and the engine charges for each.
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildFloorCommand { Level = l, X0 = x, X1 = x + Length }, out var column, out var level), "room for a floor run");
            var run = new BuildFloorCommand { Level = level, X0 = column, X1 = column + Length };
            Assert.Greater(PlacementCheck.Cost(run, PlacementInput.From(Frame)), 0, "the run has new cells");
            yield return Show(column + Length / 2, level);
            var before = Frame.LayoutVersion;

            yield return PointAt(column, level);
            input.Press(mouse.leftButton);
            yield return null;
            for (var step = 1; step <= Length; step++)
            {
                input.Set(mouse.position, CellScreen(column + step, level));
                yield return null;
            }
            Assert.IsTrue(ui.Tools.Active, "the drag is held");
            input.Release(mouse.leftButton);
            yield return null;

            yield return Until(() => Frame.LayoutVersion != before, "the layout changes");
            Assert.AreEqual(0, PlacementCheck.Cost(run, PlacementInput.From(Frame)), "every cell of the run is built");
            Assert.IsFalse(ui.Toasts.Visible, "no refusal");
        }

        [UnityTest]
        public IEnumerator DraggingAZoneBuildsEveryOfficeOnRelease()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select("office");
            const int Width = 9;
            Func<int, int, Command> office = (x, l) => new BuildUnitCommand { UnitType = "office", X = x, Level = l };
            var placement = PlacementInput.From(Frame);
            Assert.IsTrue(TryFindSpot(Frame, (x, l) =>
                PlacementCheck.Check(office(x + Width, l), placement) == null && PlacementCheck.Check(office(x + 2 * Width, l), placement) == null
                    ? office(x, l)
                    : new BuildUnitCommand { UnitType = "office", X = -100, Level = l },
                out var column, out var level), "room for three offices side by side");
            yield return Show(column + Width, level);
            var before = Frame.LayoutVersion;
            var floatsBefore = ui.Floats.ActiveCount;

            yield return PointAt(column, level);
            input.Press(mouse.leftButton);
            yield return null;
            for (var step = 1; step <= 2 * Width; step += 3)
            {
                input.Set(mouse.position, CellScreen(column + step, level));
                yield return null;
            }
            input.Set(mouse.position, CellScreen(column + 2 * Width + Width / 2, level));
            yield return null;
            yield return null;
            Assert.AreEqual(3, ui.Tools.Input is BuildInput zone ? zone.Preview.Slots.Count : 0, "the zone shows three slots");
            Assert.AreEqual(before, Frame.LayoutVersion, "nothing is built while dragging");
            input.Release(mouse.leftButton);
            yield return null;

            yield return Until(() =>
                DemolishPlan.TryUnitAt(Frame.Layout!, column + 2 * Width, level, out _) && DemolishPlan.TryUnitAt(Frame.Layout!, column, level, out _),
                "the offices stand");
            for (var k = 0; k < 3; k++)
            {
                Assert.IsTrue(DemolishPlan.TryUnitAt(Frame.Layout!, column + k * Width, level, out var unit), "office " + k + " stands");
                Assert.AreEqual("office", unit.Type);
            }
            yield return Until(() => ui.Floats.ActiveCount > floatsBefore, "a floating cost rises");
            Assert.AreEqual(floatsBefore + 1, ui.Floats.ActiveCount, "one floating cost for the whole zone");
            Assert.IsFalse(ui.Toasts.Visible, "no refusal");
        }

        [UnityTest]
        public IEnumerator EscCancelsADrag()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select(ToolIds.Floor);
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildFloorCommand { Level = l, X0 = x, X1 = x + 3 }, out var column, out var level), "room for a floor run");
            yield return Show(column + 1, level);
            var before = Frame.LayoutVersion;

            yield return PointAt(column, level);
            input.Press(mouse.leftButton);
            yield return null;
            input.Set(mouse.position, CellScreen(column + 3, level));
            yield return null;
            Assert.IsTrue(ui.Tools.Active, "the drag is held");
            Assert.AreEqual(EscStep.CancelDrag, ui.Shortcuts.NextEscape(), "Esc would drop the drag");

            yield return PressKey(keyboard.escapeKey);
            Assert.IsFalse(ui.Tools.Active, "Esc drops the drag");
            Assert.AreEqual(ToolIds.Floor, ui.BuildBar.CurrentTool, "and keeps the tool");
            input.Release(mouse.leftButton);
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "the release after Esc sends nothing");

            yield return PressKey(keyboard.escapeKey);
            Assert.AreEqual(ToolIds.Inspect, ui.BuildBar.CurrentTool, "with no drag Esc goes back to the Lupa");
        }

        [UnityTest]
        public IEnumerator RejectedCommandShowsTheErrorToast()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            // An office high in the air, with no floor under it: the engine refuses it.
            var blocked = new BuildUnitCommand { UnitType = "office", X = 200, Level = 80 };
            Assert.IsNotNull(PlacementCheck.Check(blocked, PlacementInput.From(Frame)), "the ghost would be red");
            CommandResult? result = null;
            ui.Commands.Submit(blocked, CommandAnchor.Of(blocked, Frame.Layout), r => result = r);
            yield return Until(() => result != null, "the result comes back");
            Assert.IsFalse(result!.Ok);
            Assert.IsTrue(ui.Toasts.Visible, "the toast shows");
            Assert.AreEqual(ui.Strings.Error(result.Error), ui.Toasts.Text.text, "with the Spanish error");
            Assert.AreEqual(0, ui.Floats.ActiveCount, "a refusal moves no money");
            yield return null;
            yield return null;
            Assert.AreEqual(PickingMode.Ignore, ui.Toasts.Root.pickingMode);
            Assert.Greater(ui.Toasts.Box.worldBound.width, 0f, "the toast is laid out");
            Assert.LessOrEqual(ui.Toasts.Box.worldBound.width, 480.5f, "at most 480 wide");
        }

        [UnityTest]
        public IEnumerator DemolishingAnElevatorAsksFirst()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var layout = Frame.Layout!;
            Assert.Greater(layout.Shafts.Length, 0, "vertical-slice has an elevator");
            var shaft = layout.Shafts[0];
            ui.BuildBar.Select(ToolIds.Bulldozer);
            // The top or the base, whichever the Topadora takes for the shaft itself (a car there may be the pick).
            var level = 0;
            foreach (var end in new[] { shaft.Top, shaft.Bottom })
            {
                var pick = DemolishPlan.Pick(new CellPoint(shaft.X + 0.5f, end), Frame, bootstrap!.RenderClock.RenderStep);
                if (pick.Kind == PickKind.Shaft)
                {
                    level = end;
                    break;
                }
            }
            if (level == 0) Assert.Inconclusive("cars stand on both ends of the shaft");
            yield return Show(shaft.X, level);
            var before = Frame.LayoutVersion;
            yield return ClickAt(shaft.X, level);
            yield return Until(() => ui.Dialogs.Front != null, "a question opens");
            var front = ui.Dialogs.Front!;
            Assert.AreEqual(DialogKind.Confirm, front.Kind);
            Assert.IsTrue(front.Id == ConfirmDialogs.DemolishShaft || front.Id == ConfirmDialogs.DemolishLastCar, front.Id);
            Assert.IsTrue(front.Scrim, "a confirm dims the tower");
            Assert.AreEqual(ui.Strings.Upper(StringKeys.Cancel), front.Buttons[front.SafeIndex].Label, "the safe button is Cancelar, on the right");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "nothing goes before the answer");

            yield return PressKey(keyboard.escapeKey);
            Assert.AreEqual(0, ui.Dialogs.Count, "Esc picks the safe choice");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "and the shaft stays");
            Assert.AreEqual(ToolIds.Bulldozer, ui.BuildBar.CurrentTool, "the Topadora stays");
        }

        [UnityTest]
        public IEnumerator AStartScreenOverTheTowerStopsTheToolsAndTheWheel()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select(ToolIds.Floor);
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildFloorCommand { Level = l, X0 = x, X1 = x + 3 }, out var column, out var level), "room for a floor run");
            yield return Show(column, level);
            // The cell goes to the left of the screen, beside the login window in the middle.
            var camera = bootstrap!.TowerCamera;
            camera.CenterOn(camera.Center.X + (Screen.width / 2f - 80f) * camera.UnitsPerPixel, camera.Center.Y);
            yield return null;
            yield return null;
            Assert.Less(CellScreen(column, level).x, 160f, "the cell is at the left of the screen");
            yield return PointAt(column, level);
            var inspected = 0;
            ui.Tools.Inspected += (_, _) => inspected++;

            // The server closed the session: the login window shows over the running tower.
            ui.StartScreen.Force(ClientState.Of(ClientPhase.SessionLost));
            for (var index = 0; index < 3; index++) yield return null;
            Assert.AreEqual(StartScreen.Login, ui.StartScreen.Shown);
            Assert.AreEqual(HostPhase.Running, Frame.Phase, "the tower still runs behind it");
            Assert.AreEqual(ToolIds.Inspect, ui.BuildBar.CurrentTool, "the tool goes back to the Lupa");
            Assert.AreEqual(ToolIds.Inspect, ui.Tools.Tool);
            Assert.IsTrue(ui.Pointer.OverUi, "the backdrop is under the pointer");
            Assert.AreSame(ui.StartScreen.Backdrop, ui.Document.rootVisualElement.panel.Pick(ui.Pointer.PanelPosition), "the backdrop takes the pointer beside the window");

            var before = Frame.LayoutVersion;
            input.Press(mouse.leftButton);
            yield return null;
            input.Set(mouse.position, CellScreen(column + 3, level));
            yield return null;
            input.Release(mouse.leftButton);
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "a click and a drag beside the window build nothing");
            Assert.AreEqual(0, inspected, "the Lupa opens nothing behind the window");
            Assert.IsFalse(ui.Tools.Active, "no gesture is held");

            var center = camera.Center;
            var units = camera.UnitsPerPixel;
            input.Set(mouse.scroll, new Vector2(0f, 120f));
            for (var index = 0; index < 3; index++) yield return null;
            Assert.AreEqual(center.X, camera.Center.X, 1e-4f, "the wheel does not move the hidden view");
            Assert.AreEqual(center.Y, camera.Center.Y, 1e-4f, "the wheel does not move the hidden view");
            Assert.AreEqual(units, camera.UnitsPerPixel, 1e-6f, "the wheel does not zoom the hidden view");

            ui.StartScreen.Force(null);
            for (var index = 0; index < 3; index++) yield return null;
            Assert.AreEqual(StartScreen.None, ui.StartScreen.Shown);
            Assert.IsTrue(ui.BuildBar.Enabled, "the tools are back");
        }

        [UnityTest]
        public IEnumerator BelowTheMinimumSizeTheTowerTakesNoClicksAndNoKeys()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var host = bootstrap!.Host;
            // A floor run to demolish: the Topadora removes a bare floor with no question.
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildFloorCommand { Level = l, X0 = x, X1 = x + 2 }, out var column, out var level), "room for a floor run");
            CommandResult? built = null;
            var run = new BuildFloorCommand { Level = level, X0 = column, X1 = column + 2 };
            ui.Commands.Submit(run, CommandAnchor.Of(run, Frame.Layout), r => built = r);
            yield return Until(() => built != null, "the floor is built");
            Assert.IsTrue(built!.Ok, "the floor run is built");
            yield return Until(() => DemolishPlan.Pick(new CellPoint(column + 1.5f, level), Frame, bootstrap.RenderClock.RenderStep).Kind == PickKind.Floor, "the new floor is in the frame");
            var pick = DemolishPlan.Pick(new CellPoint(column + 1.5f, level), Frame, bootstrap.RenderClock.RenderStep);
            Assert.IsNull(DemolishPlan.ConfirmationOf(pick, Frame.Layout!, null), "a bare floor asks nothing");
            ui.BuildBar.Select(ToolIds.Bulldozer);
            Assert.AreEqual(ToolIds.Bulldozer, ui.BuildBar.CurrentTool);
            yield return Show(column + 1, level);
            yield return PointAt(column + 1, level);
            var inspected = 0;
            ui.Tools.Inspected += (_, _) => inspected++;

            // A window of 1000 x 600: only the too-small message shows.
            ui.ScreenSizeOverride = new Vector2Int(1000, 600);
            for (var index = 0; index < 3; index++) yield return null;
            Assert.IsTrue(ui.TooSmall, "1000 x 600 is under the minimum");
            Assert.IsTrue(ui.Pointer.OverUi, "the message takes the pointer");

            var before = Frame.LayoutVersion;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "a click below 1280 x 720 demolishes nothing");
            Assert.AreEqual(0, ui.Dialogs.Count, "and asks nothing");
            Assert.AreEqual(0, inspected, "and opens nothing");

            var speed = host.Speed;
            yield return PressKey(keyboard.spaceKey);
            yield return PressKey(keyboard.digit3Key);
            Assert.AreEqual(speed, host.Speed, "Space and 3 do not change the speed");
            yield return PressKey(keyboard.tKey);
            yield return PressKey(keyboard.hKey);
            Assert.AreEqual(ToolIds.Inspect, ui.BuildBar.CurrentTool, "the tool went back to the Lupa and T and H pick nothing");
            Assert.AreEqual(ToolIds.Inspect, ui.Tools.Tool);
            yield return PressKey(keyboard.mKey);
            Assert.IsFalse(ui.Windows.IsOpen(WindowKind.Map), "M opens nothing");

            var camera = bootstrap.TowerCamera;
            var center = camera.Center;
            var units = camera.UnitsPerPixel;
            input.Set(mouse.scroll, new Vector2(0f, 120f));
            for (var index = 0; index < 3; index++) yield return null;
            Assert.AreEqual(center.X, camera.Center.X, 1e-4f, "the wheel does not move the hidden view");
            Assert.AreEqual(center.Y, camera.Center.Y, 1e-4f, "the wheel does not move the hidden view");
            Assert.AreEqual(units, camera.UnitsPerPixel, 1e-6f, "the wheel does not zoom the hidden view");

            // Back at 1280 x 720 the tools and keys work again.
            ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            for (var index = 0; index < 3; index++) yield return null;
            Assert.IsFalse(ui.TooSmall);
            yield return PressKey(keyboard.tKey);
            Assert.AreEqual(ToolIds.Bulldozer, ui.BuildBar.CurrentTool, "T picks the Topadora again");
        }

        [UnityTest]
        public IEnumerator GoingUnderTheMinimumSizeDropsADrag()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            ui.BuildBar.Select(ToolIds.Floor);
            Assert.IsTrue(TryFindSpot(Frame, (x, l) => new BuildFloorCommand { Level = l, X0 = x, X1 = x + 3 }, out var column, out var level), "room for a floor run");
            yield return Show(column + 1, level);
            var before = Frame.LayoutVersion;
            yield return PointAt(column, level);
            input.Press(mouse.leftButton);
            yield return null;
            input.Set(mouse.position, CellScreen(column + 3, level));
            yield return null;
            Assert.IsTrue(ui.Tools.Active, "the drag is held");

            ui.ScreenSizeOverride = new Vector2Int(1000, 600);
            for (var index = 0; index < 3; index++) yield return null;
            Assert.IsFalse(ui.Tools.Active, "the drag is dropped");
            Assert.AreEqual(ToolIds.Inspect, ui.BuildBar.CurrentTool, "the tool goes back to the Lupa");
            input.Release(mouse.leftButton);
            for (var index = 0; index < 30; index++) yield return null;
            Assert.AreEqual(before, Frame.LayoutVersion, "the release builds nothing");
        }

        [UnityTest]
        public IEnumerator TheHostAnswersTheDealsOfTheOffices()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var ids = new List<string>();
            foreach (var unit in Frame.Layout!.Units)
            {
                if (unit.Type == "office" && unit.Occupied) ids.Add(unit.Id);
            }
            Assert.Greater(ids.Count, 0, "vertical-slice has rented offices");
            IUnitDeals? answer = null;
            var answered = false;
            ui.Commands.Load(ids, deals =>
            {
                answer = deals;
                answered = true;
            });
            Assert.IsFalse(answered, "the answer comes from the simulation thread, later");
            yield return Until(() => answered, "the deals arrive");
            Assert.IsNotNull(answer);
            var rented = ids.Count(id => answer!.TryLeaseRent(id, out var rent) && rent > 0);
            Assert.Greater(rented, 0, "an occupied office has a lease with its rent");
        }

        [UnityTest]
        public IEnumerator ShortcutsDoNothingWhileATextFieldHasFocus()
        {
            yield return Load();
            var ui = UiRoot.Current!;
            var host = bootstrap!.Host;
            var field = new TextField { name = "tool-test-field" };
            ui.Layer(UiLayer.Windows).Add(field);
            field.Focus();
            yield return null;
            Assert.IsTrue(ui.TextFieldFocused, "the text field has focus");
            var tool = ui.BuildBar.CurrentTool;
            var speed = host.Speed;
            var center = bootstrap.TowerCamera.Center;

            yield return PressKey(keyboard.tKey);
            yield return PressKey(keyboard.digit3Key);
            input.Press(keyboard.wKey);
            for (var index = 0; index < 10; index++) yield return null;
            input.Release(keyboard.wKey);
            for (var index = 0; index < 5; index++) yield return null;

            Assert.AreEqual(tool, ui.BuildBar.CurrentTool, "T picks nothing");
            Assert.AreEqual(speed, host.Speed, "3 sets no speed");
            Assert.AreEqual(center.X, bootstrap.TowerCamera.Center.X, 1e-5f, "W does not move the camera");
            Assert.AreEqual(center.Y, bootstrap.TowerCamera.Center.Y, 1e-5f, "W does not move the camera");
        }
    }
}
