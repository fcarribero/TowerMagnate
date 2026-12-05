using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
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
    /// The unit window, the fixed unit panel and the rename window on the running every-unit tower
    /// (paused), through the Input System's test mouse and keyboard: the Lupa click, a price, a
    /// name, a demolished unit, the four unit entries shared by windows and the panel, and a title
    /// bar dragged past each edge of the window area.
    /// </summary>
    public sealed class UnitWindowPlayTests
    {
        /// <summary>Where the cell under test is put on the 640 x 480 batch screen, inside the tower view.</summary>
        const float TargetScreenY = 300f;

        const float TargetScreenX = 560f;

        // every-unit: offices at columns 0 and 9 of level 2, then condos, fast foods and hotel rooms.
        const string Office = "u1";
        const string SecondOffice = "u2";
        const string Condo = "u3";
        const string FastFood = "u5";
        const string Room = "u7";

        readonly InputTestFixture input = new InputTestFixture();
        readonly List<string> errors = new List<string>();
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
                loaded.StartSource = DevTowers.Load("every-unit");
                loaded.InitialSpeed = 0;
            };
            var updateMode = UiTestPanel.EventSystemUpdateMode();
            previousUpdateMode = updateMode.GetValue(null);
            updateMode.SetValue(null, Enum.Parse(updateMode.PropertyType, "Always"));
            errors.Clear();
            Application.logMessageReceivedThreaded += OnLog;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            UiTestPanel.EventSystemUpdateMode().SetValue(null, previousUpdateMode);
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
            input.TearDown();
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception) return;
            lock (errors) errors.Add(message);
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
            ui!.ScreenSizeOverride = new Vector2Int(1280, 720);
            input.Set(mouse.position, new Vector2(1f, 1f));
            for (var index = 0; index < 5; index++) yield return null;
        }

        static IEnumerator Until(Func<bool> condition, string what, int frames = 600)
        {
            for (var index = 0; index < frames && !condition(); index++) yield return null;
            Assert.IsTrue(condition(), what);
        }

        static UiRoot Ui => UiRoot.Current!;

        RenderFrame Frame => bootstrap!.Frame!;

        Vector2 ScreenOf(float worldX, float worldY)
        {
            var camera = bootstrap!.TowerCamera;
            var units = camera.UnitsPerPixel;
            var center = camera.Center;
            return new Vector2((worldX - center.X) / units + Screen.width / 2f, (worldY - center.Y) / units + Screen.height / 2f);
        }

        /// <summary>The screen point (origin bottom left) of a panel point (UI pixels from the top left).</summary>
        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        IEnumerator Show(int column, int level)
        {
            var camera = bootstrap!.TowerCamera;
            var y = WorldMap.FloorY(level) + WorldMap.FloorHeight / 2f;
            // The cell goes right of the middle, clear of the windows that open on the left.
            camera.CenterOn(column + 0.5f - (TargetScreenX - Screen.width / 2f) * camera.UnitsPerPixel, y - (TargetScreenY - Screen.height / 2f) * camera.UnitsPerPixel);
            yield return null;
            yield return null;
        }

        IEnumerator LupaClick(int column, int level)
        {
            yield return Show(column, level);
            var at = ScreenOf(column + 0.5f, WorldMap.FloorY(level) + WorldMap.FloorHeight / 2f);
            input.Set(mouse.position, at);
            yield return null;
            yield return null;
            Assert.IsFalse(Ui.Pointer.OverUi, "the cell (" + column + ", " + level + ") is in the tower view");
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
            yield return null;
        }

        IEnumerator ClickElement(VisualElement element)
        {
            input.Set(mouse.position, ScreenOfPanel(element.worldBound.center));
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
            yield return null;
        }

        IEnumerator PressKey(KeyControl key)
        {
            input.PressAndRelease(key);
            yield return null;
            yield return null;
        }

        static UnitWindowPresenter OpenWindow(string unitId)
        {
            var presenter = Ui.Windows.Open(WindowKind.Unit, unitId) as UnitWindowPresenter;
            Assert.IsNotNull(presenter, "a unit window opens on " + unitId);
            return presenter!;
        }

        static IEnumerator UntilLive(UnitWindowPresenter presenter) =>
            Until(() => presenter.Status == SlotStatus.Live, "the slot of " + presenter.UnitId + " is built");

        static int UnitEntries() => Ui.Windows.Stack.Order.Count(entry => entry.Kind == WindowKind.Unit);

        bool TryView(string unitId, out UnitInspection view)
        {
            view = null!;
            if (!Frame.Ui.Inspections.TryFind(InspectTarget.Unit(unitId), out InspectionSlot<UnitInspection> slot) || slot.Status != SlotStatus.Live) return false;
            view = slot.View;
            return true;
        }

        void AssertNoWatchErrors()
        {
            lock (errors)
            {
                var watch = errors.Where(message => message.IndexOf("watch", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                Assert.IsEmpty(watch, "no watch was refused: " + string.Join(" | ", watch));
            }
        }

        [UnityTest]
        public IEnumerator LupaClickOpensTheFixedPanel()
        {
            yield return Load();
            Assert.AreEqual(ToolIds.Inspect, Ui.BuildBar.CurrentTool, "the Lupa is the tool");
            yield return LupaClick(4, 2);
            var panel = Ui.FixedPanel;
            Assert.IsTrue(panel.IsOpen, "a Lupa click on the office shows the fixed panel");
            Assert.AreEqual(Office, panel.UnitId);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Unit, Office), "the panel is not a window of the stack");
            Assert.AreEqual(1, UnitEntries(), "the panel holds one unit entry");
            yield return UntilLive(panel.Presenter!);
            yield return null;
            yield return null;
            Assert.AreEqual(DisplayStyle.None, panel.Presenter!.CloseButton.resolvedStyle.display, "the panel has no close button");
            Assert.AreEqual("Oficina · Piso 2", panel.Presenter.Title);
            // Beside its unit: right of it with the gap, or left of it without room.
            var unitRight = ScreenOf(9f, 0f).x / Ui.Scale;
            var unitLeft = ScreenOf(0f, 0f).x / Ui.Scale;
            var box = panel.Presenter.Root.layout;
            Assert.IsTrue(Mathf.Abs(box.x - (unitRight + FixedUnitPanel.Gap)) <= 1f || Mathf.Abs(box.xMax - (unitLeft - FixedUnitPanel.Gap)) <= 1f || box.x <= 0.5f,
                "the panel at " + box + " is beside the unit (" + unitLeft + " to " + unitRight + ")");

            // The camera moves: the panel follows its unit.
            var before = box.x;
            bootstrap!.TowerCamera.MoveBy(-2f, 0f);
            yield return null;
            yield return null;
            yield return null;
            Assert.AreNotEqual(before, panel.Presenter.Root.layout.x, "the panel follows the camera");

            yield return PressKey(keyboard.escapeKey);
            Assert.IsFalse(panel.IsOpen, "Esc closes the panel");
            Assert.AreEqual(0, UnitEntries(), "its entry goes");

            yield return LupaClick(4, 2);
            Assert.IsTrue(panel.IsOpen, "open again");
            Ui.BuildBar.Select(ToolIds.Bulldozer);
            yield return null;
            Assert.IsFalse(panel.IsOpen, "leaving the Lupa closes the panel");
            Ui.BuildBar.BackToInspect();
            yield return null;
            AssertNoWatchErrors();
        }

        [UnityTest]
        public IEnumerator SetPriceSendsTheCommandAndTheRowUpdates()
        {
            yield return Load();
            var window = OpenWindow(Office);
            yield return UntilLive(window);
            Assert.IsTrue(TryView(Office, out var first), "the office's slot");
            var opened = UnitWindowModel.PriceControlOf(first)!.Value.Price;
            // Opening the window sends nothing: the slider's limits clamp its value without a price command.
            for (var index = 0; index < 60; index++) yield return null;
            Assert.IsTrue(TryView(Office, out var view), "the office's slot");
            var control = UnitWindowModel.PriceControlOf(view);
            Assert.AreEqual(opened, control!.Value.Price, "the price the window opened on stays");
            Assert.IsTrue(control.HasValue, "an office has a price control");
            var wanted = UnitWindowModel.ClampPrice(control!.Value.Price + 10 * control.Value.Step, control.Value.Min, control.Value.Max, control.Value.Step);
            if (wanted == control.Value.Price) wanted = UnitWindowModel.ClampPrice(control.Value.Price - 10 * control.Value.Step, control.Value.Min, control.Value.Max, control.Value.Step);
            Assert.AreNotEqual(control.Value.Price, wanted, "a different price within the limits");

            var field = window.UnitBody.Root.Q<IntegerField>("tm-unit-price-input");
            Assert.IsNotNull(field, "the price field");
            var versionBefore = window.UnitBody.Rows;
            field.value = (int)wanted;
            yield return Until(() => TryView(Office, out var after) && UnitWindowModel.PriceControlOf(after)?.Price == wanted, "the engine took the price " + wanted);
            yield return Until(() => window.UnitBody.Rows != versionBefore && window.UnitBody.Rows!.Price?.Price == wanted, "the window built its rows again with the new price");
            Assert.AreEqual((int)wanted, field.value, "the field shows the new price");
            var slider = window.UnitBody.Root.Q<Slider>("tm-unit-price-slider");
            Assert.AreEqual((float)wanted, slider.value, 0.5f, "the slider follows");
        }

        [UnityTest]
        public IEnumerator RenameSendsAndEmptyRemoves()
        {
            yield return Load();
            var window = OpenWindow(Office);
            yield return UntilLive(window);
            yield return null;
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, window.Pencil.resolvedStyle.display, "the pencil shows on a live unit");
            Assert.AreEqual("Cambiar nombre", window.Pencil.tooltip, "the pencil's hover text, as the web's title");
            Assert.AreEqual("Cerrar", window.CloseButton.tooltip, "the close button's hover text");
            yield return ClickElement(window.Pencil);
            var rename = Ui.Windows.PresenterOf(WindowKind.Rename, "unit:" + Office) as RenameWindowPresenter;
            Assert.IsNotNull(rename, "the pencil opens the rename window");
            Assert.AreEqual("CAMBIAR NOMBRE", rename!.Title);
            Assert.AreEqual("Oficina", rename.Placeholder, "the type's name is the placeholder");
            Assert.AreEqual(24, rename.Field.maxLength);
            rename.Field.value = "  Mi oficina  ";
            // The batch screen is 640 wide; the window is put where the test mouse reaches it.
            Ui.Windows.DragTo(rename, rename.Entry.Rect.At(100f, 150f));
            yield return null;
            yield return null;
            yield return ClickElement(rename.Root.Q<Button>(RenameWindowPresenter.AcceptName));
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Rename, "unit:" + Office), "Aceptar closes the window; the button is at " + rename.Root.Q<Button>(RenameWindowPresenter.AcceptName).worldBound);
            yield return Until(() => TryView(Office, out var named) && named.Name == "Mi oficina", "the engine took the trimmed name");
            yield return Until(() => window.Title == "Mi oficina", "the window's title is the name");
            Assert.AreEqual("Oficina · Piso 2", window.Subtitle, "the type and level move to the subtitle");

            yield return ClickElement(window.Pencil);
            rename = Ui.Windows.PresenterOf(WindowKind.Rename, "unit:" + Office) as RenameWindowPresenter;
            Assert.IsNotNull(rename, "open again");
            Assert.AreEqual("Mi oficina", rename!.Field.value, "the field starts with the current name");
            rename.Field.value = "";
            rename.Accept();
            yield return Until(() => TryView(Office, out var plain) && plain.Name == null, "an empty name removes the custom one");
            yield return Until(() => window.Title == "Oficina · Piso 2", "the title goes back to type and level");
            Assert.IsNull(window.Subtitle);
        }

        [UnityTest]
        public IEnumerator UpgradeButtonStaysThroughRefreshesAndItsClickBuys()
        {
            yield return Load();
            const string Security = "u15";
            var window = OpenWindow(Security);
            yield return UntilLive(window);
            Assert.IsTrue(TryView(Security, out var view) && view.Upgrades.Count > 0, "the security office has upgrades");
            var upgrade = view.Upgrades.First(candidate => candidate.NextPrice.HasValue);
            var levelBefore = upgrade.Level;
            var upgradeId = upgrade.Id;
            var button = window.UnitBody.Root.Q<Button>("tm-unit-upgrade-buy-" + upgradeId);
            Assert.IsNotNull(button, "the buy button of " + upgradeId);
            Assert.IsTrue(button.enabledSelf, "the tower can pay for it");

            // Running, the host builds the slot again about once a real second, mostly with nothing changed; the elements stay.
            bootstrap!.Host.SetSpeed(1);
            var built = window.UnitBody.Rows;
            for (var rebuild = 0; rebuild < 2; rebuild++)
            {
                var seen = window.UnitBody.Rows;
                var deadline = Time.realtimeSinceStartup + 5f;
                while (window.UnitBody.Rows == seen && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.AreNotSame(seen, window.UnitBody.Rows, "the window built its rows again within 5 s");
            }
            Assert.AreNotSame(built, window.UnitBody.Rows, "two refreshes happened");
            Assert.AreSame(button, window.UnitBody.Root.Q<Button>("tm-unit-upgrade-buy-" + upgradeId), "the same button after the refreshes");

            bootstrap!.Host.SetSpeed(0);
            Ui.Windows.DragTo(window, window.Entry.Rect.At(60f, 60f));
            yield return null;
            yield return null;
            yield return ClickElement(button);
            yield return Until(() => TryView(Security, out var after) && after.Upgrades.First(candidate => candidate.Id == upgradeId).Level == levelBefore + 1,
                "the click sent BuyUpgradeCommand and the level went up");
        }

        [UnityTest]
        public IEnumerator DemolishedUnitShowsGone()
        {
            yield return Load();
            var window = OpenWindow(SecondOffice);
            yield return UntilLive(window);
            var title = window.Title;
            CommandResult? result = null;
            Ui.Commands.Submit(new DemolishCommand { Target = new DemolishUnit { Id = SecondOffice } }, null, done => result = done);
            yield return Until(() => result != null, "the demolition came back");
            Assert.IsTrue(result!.Ok, "the office was demolished: " + result.Error);
            yield return Until(() => window.Status == SlotStatus.Gone, "the slot turns Gone");
            yield return null;
            var gone = window.UnitBody.Root.Q<Label>("tm-unit-gone");
            Assert.IsFalse(gone.ClassListContains(UnitBody.HiddenUssClassName), "the gone note shows");
            Assert.AreEqual("Ya no está en la torre.", gone.text);
            Assert.AreEqual(title, window.Title, "the title stays");
            Assert.IsFalse(window.UnitBody.Root.Q<IntegerField>("tm-unit-price-input").enabledSelf, "the controls are off");
            Assert.AreEqual(DisplayStyle.None, window.Pencil.resolvedStyle.display, "no rename for a unit that left");
            Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Unit, SecondOffice), "the window stays open");
        }

        [UnityTest]
        public IEnumerator FifthUnitWindowClosesTheOldest()
        {
            yield return Load();
            var ids = new[] { Office, SecondOffice, Condo, FastFood, Room };
            foreach (var id in ids) OpenWindow(id);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Unit, Office), "the oldest window closed");
            Assert.AreEqual(4, UnitEntries());
            foreach (var id in ids.Skip(1)) yield return UntilLive((UnitWindowPresenter)Ui.Windows.PresenterOf(WindowKind.Unit, id)!);
            AssertNoWatchErrors();
        }

        [UnityTest]
        public IEnumerator FixedPanelCountsTowardTheFourUnitEntries()
        {
            yield return Load();
            var ids = new[] { SecondOffice, Condo, FastFood, Room };
            foreach (var id in ids) OpenWindow(id);
            foreach (var id in ids) yield return UntilLive((UnitWindowPresenter)Ui.Windows.PresenterOf(WindowKind.Unit, id)!);
            yield return LupaClick(4, 2);
            Assert.IsTrue(Ui.FixedPanel.IsOpen, "the panel opens on the office");
            Assert.AreEqual(Office, Ui.FixedPanel.UnitId);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Unit, SecondOffice), "the oldest window closed");
            Assert.AreEqual(4, UnitEntries(), "three windows and the panel");
            yield return UntilLive(Ui.FixedPanel.Presenter!);
            foreach (var id in ids.Skip(1)) Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Unit, id), id + " stays open");
            AssertNoWatchErrors();
        }

        [UnityTest]
        public IEnumerator FixedPanelOnAnOpenWindowsUnitSharesItsSlot()
        {
            yield return Load();
            var window = OpenWindow(Office);
            yield return UntilLive(window);
            yield return LupaClick(4, 2);
            var panel = Ui.FixedPanel;
            Assert.IsTrue(panel.IsOpen);
            Assert.AreSame(window.Entry, panel.Entry, "the panel holds the window's entry");
            Assert.AreEqual(1, UnitEntries(), "one entry, one slot");
            yield return UntilLive(panel.Presenter!);

            window.Close();
            yield return null;
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Unit, Office), "the window closed");
            Assert.IsTrue(panel.IsOpen, "the panel stays");
            Assert.AreEqual(1, UnitEntries(), "its entry stays on the stack");
            for (var index = 0; index < 10; index++) yield return null;
            Assert.IsTrue(TryView(Office, out _), "the slot is still watched");
            Assert.AreEqual(SlotStatus.Live, panel.Presenter!.Status);

            panel.Close();
            Assert.AreEqual(0, UnitEntries(), "closing the panel lets go of the entry");
            yield return Until(() => !Frame.Ui.Inspections.TryFind(InspectTarget.Unit(Office), out InspectionSlot<UnitInspection> _), "the slot empties");
            AssertNoWatchErrors();
        }

        [UnityTest]
        public IEnumerator DraggedWindowCannotLeaveTheWindowArea()
        {
            yield return Load();
            var window = OpenWindow(Office);
            yield return UntilLive(window);
            for (var index = 0; index < 3; index++) yield return null;
            var area = Ui.Windows.Area;
            var far = new[] { new Vector2(-3000f, 0f), new Vector2(3000f, 0f), new Vector2(0f, -3000f), new Vector2(0f, 3000f) };
            var names = new[] { "left", "right", "top", "bottom" };
            for (var edge = 0; edge < far.Length; edge++)
            {
                // Each drag starts from a window put back in the middle of the screen.
                Ui.Windows.DragTo(window, window.Entry.Rect.At(120f, 120f));
                yield return null;
                yield return null;
                var title = window.TitleBar.worldBound;
                var start = new Vector2(title.xMin + 30f, title.center.y);
                input.Set(mouse.position, ScreenOfPanel(start));
                yield return null;
                input.Press(mouse.leftButton);
                yield return null;
                yield return null;
                Assert.IsTrue(Ui.Windows.Dragging, "the " + names[edge] + " drag holds the title bar at " + start + " (screen " + ScreenOfPanel(start) + ", scale " + Ui.Scale + ", screen " + Screen.width + "x" + Screen.height + ", picked " + window.Root.panel.Pick(start)?.name + ")");
                for (var step = 1; step <= 4; step++)
                {
                    input.Set(mouse.position, ScreenOfPanel(start + far[edge] * step / 4f));
                    yield return null;
                }
                input.Release(mouse.leftButton);
                yield return null;
                yield return null;
                var rect = window.Entry.Rect;
                Assert.GreaterOrEqual(rect.Right, area.X + 24f - 0.5f, names[edge] + ": 24 of the title stay in from the left (" + rect + ")");
                Assert.LessOrEqual(rect.X, area.Right - 24f + 0.5f, names[edge] + ": 24 stay in from the right");
                Assert.GreaterOrEqual(rect.Y, area.Y - 0.5f, names[edge] + ": the top stays under the area's top");
                Assert.LessOrEqual(rect.Y, area.Bottom - 12f + 0.5f, names[edge] + ": 12 of the title stay above the bottom");
                var placed = window.Root.layout;
                Assert.AreEqual(rect.X, placed.x, 1f, names[edge] + ": the window is drawn where the stack has it");
                Assert.AreEqual(rect.Y, placed.y, 1f);
            }
        }
    }
}
