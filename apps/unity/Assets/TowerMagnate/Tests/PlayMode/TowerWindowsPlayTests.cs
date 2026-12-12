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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// Finanzas, Mapa de la torre and the unit window's weeks table on the running every-unit
    /// tower (paused): F and M open and close the windows, the loan buttons send their commands
    /// and the map paints the tower once and centers the camera where it is pressed.
    /// </summary>
    public sealed class TowerWindowsPlayTests
    {
        const string Cinema = "u21";

        readonly InputTestFixture input = new InputTestFixture();
        readonly List<string> errors = new List<string>();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;
        Mouse mouse = null!;
        object? previousUpdateMode;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.AddDevice<Keyboard>();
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

        static Vector2 ScreenOfPanel(Vector2 panel) => new Vector2(panel.x * Ui.Scale, Screen.height - panel.y * Ui.Scale);

        /// <summary>A click on an element: through the test mouse where it is on the batch screen, else a submit to the focused button.</summary>
        IEnumerator ClickElement(VisualElement element)
        {
            Assert.IsTrue(element.enabledInHierarchy, element.name + " is on");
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

        [UnityTest]
        public IEnumerator FOpensFinanzasWithTheLedgerAndTheLoan()
        {
            yield return Load();
            Ui.Shortcuts.Dispatch(UiAction.Finance);
            var finance = Ui.Windows.PresenterOf(WindowKind.Finance) as FinanceWindowPresenter;
            Assert.IsNotNull(finance, "F opens Finanzas");
            yield return Until(() => finance!.Table.RowCount > 0, "the table fills");
            Assert.AreEqual("Finanzas", finance!.Title);
            Assert.IsTrue(finance.Root.ClassListContains(WindowPresenter.GreenUssClassName), "the title bar is green");
            Assert.AreEqual(LedgerCategories.All.Length + 3, finance.Table.RowCount);
            Assert.AreEqual("Alquileres", finance.Table.TextOf("rent")!.Value.Label);
            Assert.AreEqual("Resultado", finance.Table.TextOf(FinanceTable.ResultId)!.Value.Label);
            var block = Frame.Ui.Finance;
            Assert.AreEqual(UiFormat.Money(FinanceTable.Rows(block).Last().This), finance.Table.TextOf(FinanceTable.ResultId)!.Value.This);
            StringAssert.StartsWith("Semana del lunes ", finance.WeekText);
            Assert.AreEqual(UiFormat.Money(Frame.Money), finance.BalanceText);
            StringAssert.StartsWith("PEDIR $", finance.TakeButton.text);
            StringAssert.StartsWith("DEVOLVER $", finance.RepayButton.text);

            var status = Frame.Ui.Status;
            var buttons = FinanceTable.Loan(Frame.Money, status.LoanOwed, status.LoanLimit);
            Assert.AreEqual(buttons.CanTake, finance.TakeButton.enabledSelf, "Pedir follows the engine's limit");
            Assert.AreEqual(buttons.CanRepay, finance.RepayButton.enabledSelf, "Devolver is off with nothing owed");
            Assert.IsTrue(buttons.CanTake, "every-unit has 6 stars and owes less than its limit, so it may borrow");
            var owed = status.LoanOwed;
            yield return ClickElement(finance.TakeButton);
            yield return Until(() => Frame.Ui.Status.LoanOwed > owed, "Pedir takes a loan");
            Assert.AreEqual(owed + Progress.LoanStep, Frame.Ui.Status.LoanOwed);
            yield return Until(() => finance.RepayButton.enabledSelf, "Devolver turns on");
            StringAssert.Contains(UiFormat.Money(owed + Progress.LoanStep), finance.LoanOwedText);
            yield return ClickElement(finance.RepayButton);
            yield return Until(() => Frame.Ui.Status.LoanOwed <= owed, "Devolver pays it back");
            var repayOn = owed > 0;
            yield return Until(() => finance.RepayButton.enabledSelf == repayOn, "Devolver is on only while something is owed");
            StringAssert.Contains(UiFormat.Money(owed), finance.LoanOwedText);

            Ui.Shortcuts.Dispatch(UiAction.Finance);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Finance), "F closes it again");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator MOpensTheMapThatCentersTheCamera()
        {
            yield return Load();
            Ui.Shortcuts.Dispatch(UiAction.Map);
            var map = Ui.Windows.PresenterOf(WindowKind.Map) as MapWindowPresenter;
            Assert.IsNotNull(map, "M opens the map");
            yield return Until(() => map!.PaintCount > 0, "the map paints");
            Assert.AreEqual("Mapa de la torre", map!.Title);
            Assert.IsNotNull(map.Image.Texture);
            Assert.AreEqual(FilterMode.Point, map.Image.Texture!.filterMode);

            var layout = Frame.Layout!;
            var unit = layout.Units.First(candidate => candidate.Level > 1);
            var pixel = map.Image.Pixels[TowerMapPixels.RowTop(WorldMap.LevelIndex(unit.Level)) * TowerMapPixels.Width + unit.X];
            Assert.AreEqual(TowerMapPixels.ColorOf(unit.Type), pixel.Rgb, unit.Id + " is on the map");
            // The texture's bottom row is the map's last row (soil).
            Assert.AreEqual((Color)(Color32)new Color32(0x5a, 0x3a, 0x26, 255), (Color)(Color32)map.Image.Texture.GetPixel(0, 0));

            var camera = bootstrap!.TowerCamera;
            var expected = TowerMapPixels.FrameOf(camera.Center, camera.Visible);
            Assert.AreEqual(expected.X, map.Image.Frame.X);
            Assert.Greater(map.Image.Frame.Width, 0, "the frame shows");

            // A press on a map point centers the view there.
            var row = TowerMapPixels.RowTop(WorldMap.LevelIndex(20));
            map.Image.PressAt(new Vector2(120.5f, row + 0.5f));
            yield return null;
            Assert.AreEqual(120.5f, camera.Center.X, 0.01f);
            Assert.AreEqual(20, WorldMap.LevelOfIndex((int)Math.Floor(camera.Center.Y / WorldMap.FloorHeight) + 10));
            yield return null;
            var moved = TowerMapPixels.FrameOf(camera.Center, camera.Visible);
            Assert.AreEqual(moved.X, map.Image.Frame.X, "the frame follows the camera");
            Assert.AreEqual(moved.Y, map.Image.Frame.Y);

            // Nothing in the layout changed: no second paint.
            for (var index = 0; index < 90; index++) yield return null;
            Assert.AreEqual(1, map.PaintCount, "the map paints again only for a new layout");

            Ui.Shortcuts.Dispatch(UiAction.Map);
            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Map), "M closes it again");
            CollectionAssert.IsEmpty(errors);
        }

        /// <summary>Every cell of the header and the rows stays inside its row, and each row ends before the scroll bar when it shows.</summary>
        static void AssertCellsInsideRows(FinanceWeeksTable table, Scroller scroller)
        {
            var lines = new List<VisualElement> { table[0] };
            lines.AddRange(table[1].Children());
            var scrolls = scroller.resolvedStyle.display == DisplayStyle.Flex && scroller.worldBound.width > 0f;
            foreach (var row in lines)
            {
                if (scrolls) Assert.LessOrEqual(row.worldBound.xMax, scroller.worldBound.xMin + 0.5f, row.name + " ends before the scroll bar");
                foreach (var cell in row.Children())
                {
                    var what = row.ClassListContains(FinanceWeeksTable.HeaderUssClassName) ? "the header" : row.name;
                    Assert.LessOrEqual(cell.worldBound.xMax, row.worldBound.xMax + 0.5f, "a cell of " + what + " ends at " + cell.worldBound.xMax + ", past its row at " + row.worldBound.xMax);
                }
            }
            Assert.AreEqual(table.RowCount + 1, lines.Count, "the header and every row");
        }

        [UnityTest]
        public IEnumerator FinanzasKeepsItsColumnsClearOfTheScrollBarAt720()
        {
            yield return Load();
            Ui.Shortcuts.Dispatch(UiAction.Finance);
            var finance = Ui.Windows.PresenterOf(WindowKind.Finance) as FinanceWindowPresenter;
            Assert.IsNotNull(finance, "F opens Finanzas");
            yield return Until(() => finance!.Table.RowCount > 0, "the table fills");
            // The window area at 1280 x 720 holds the whole table now; a shorter body makes it scroll.
            finance!.Scroll.style.maxHeight = 160f;
            for (var index = 0; index < 5; index++) yield return null;
            var scroller = finance.Scroll.verticalScroller;
            Assert.AreEqual(DisplayStyle.Flex, scroller.resolvedStyle.display, "a short body scrolls");
            Assert.Greater(scroller.worldBound.width, 0f, "the scroll bar is laid out");
            AssertCellsInsideRows(finance.Table, scroller);

            // The unit window of a venue holds the same table.
            var venue = Ui.Windows.Open(WindowKind.Unit, Cinema) as UnitWindowPresenter;
            Assert.IsNotNull(venue);
            yield return Until(() => venue!.Status == SlotStatus.Live && venue.UnitBody.WeeksTable.RowCount > 0, "the cinema's weeks fill");
            for (var index = 0; index < 5; index++) yield return null;
            AssertCellsInsideRows(venue!.UnitBody.WeeksTable, venue.Scroll.verticalScroller);
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator FinanzasOpenedWithTheMapStaysAboveTheBuildBarAt1080()
        {
            yield return Load();
            Ui.ScreenSizeOverride = new Vector2Int(1920, 1080);
            for (var index = 0; index < 3; index++) yield return null;
            Ui.Shortcuts.Dispatch(UiAction.Map);
            var map = Ui.Windows.PresenterOf(WindowKind.Map) as MapWindowPresenter;
            Assert.IsNotNull(map, "M opens the map");
            yield return Until(() => map!.PaintCount > 0, "the map paints");
            Ui.Shortcuts.Dispatch(UiAction.Finance);
            var finance = Ui.Windows.PresenterOf(WindowKind.Finance) as FinanceWindowPresenter;
            Assert.IsNotNull(finance, "F opens Finanzas");
            yield return Until(() => finance!.Table.RowCount > 0, "the table fills");
            for (var index = 0; index < 10; index++) yield return null;
            var area = Ui.Windows.Area;
            var mapRect = map!.Entry.Rect;
            var financeRect = finance!.Entry.Rect;
            Assert.AreEqual(finance.Root.layout.height, financeRect.Height, 0.5f, "the entry has the window's height");
            Assert.LessOrEqual(financeRect.Bottom, area.Bottom + 0.5f, "Finanzas at " + financeRect + " ends above the build bar at " + area.Bottom);
            Assert.IsFalse(financeRect.Overlaps(mapRect), "Finanzas at " + financeRect + " leaves the map at " + mapRect + " uncovered");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator TheMapTextureGoesWithTheUi()
        {
            yield return Load();
            Ui.Shortcuts.Dispatch(UiAction.Map);
            var map = Ui.Windows.PresenterOf(WindowKind.Map) as MapWindowPresenter;
            Assert.IsNotNull(map, "M opens the map");
            yield return Until(() => map!.PaintCount > 0, "the map paints");
            var texture = map!.Image.Texture;
            Assert.IsTrue(texture != null, "the map has its texture");
            // The UI goes with the map still open (a scene reload, a test that tears the tower down).
            Object.Destroy(Ui.gameObject);
            yield return null;
            yield return null;
            Assert.IsTrue(texture == null, "the map's texture is destroyed with the UI");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator AVenueWindowShowsItsWeeks()
        {
            yield return Load();
            var presenter = Ui.Windows.Open(WindowKind.Unit, Cinema) as UnitWindowPresenter;
            Assert.IsNotNull(presenter);
            yield return Until(() => presenter!.Status == SlotStatus.Live, "the cinema's slot is built");
            var body = presenter!.UnitBody;
            Assert.IsTrue(body.ShowsFinances, "a cinema shows its weeks");
            var ids = body.WeeksTable.RowIds().ToList();
            CollectionAssert.IsSubsetOf(new[] { "venues", "films", "upkeep", FinanceTable.TotalIncomeId, FinanceTable.TotalExpensesId, FinanceTable.ResultId }, ids);
            Assert.AreEqual("Comercios y entretenimiento", body.WeeksTable.TextOf("venues")!.Value.Label);
            var first = body.WeeksTable.RowOf("venues");

            // A new build of the slot keeps the row elements (the game is paused, so the test shows the slot again itself).
            Assert.IsTrue(Frame.Ui.Inspections.TryFind(InspectTarget.Unit(Cinema), out InspectionSlot<UnitInspection> slot));
            body.Show(slot.View, Frame.Money);
            Assert.AreSame(first, body.WeeksTable.RowOf("venues"), "the rows are updated in place");

            var office = Ui.Windows.Open(WindowKind.Unit, "u1") as UnitWindowPresenter;
            yield return Until(() => office!.Status == SlotStatus.Live, "the office's slot is built");
            Assert.IsFalse(office!.UnitBody.ShowsFinances, "an office has no weeks table");
            CollectionAssert.IsEmpty(errors);
        }
    }
}
