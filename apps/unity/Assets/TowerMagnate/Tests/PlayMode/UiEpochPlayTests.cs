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
    /// The news line, Avisos and the new-tower reset on the running every-unit tower (paused):
    /// a new tower (Host.Replace with vertical-slice, 2 stars) closes what belongs to the old one,
    /// keeps the tower-wide windows, empties the notices and seeds Avisos from the new tower.
    /// </summary>
    public sealed class UiEpochPlayTests
    {
        const string Restaurant = "u17";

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
            yield return Until(() => Ui.Epoch.SeededEpoch == Frame.TowerEpoch, "Avisos is seeded from the first tower");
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

        /// <summary>A news event of the running tower, as the host raises it.</summary>
        void RaiseNews(string key, string? unitId = null, NoticeParams? parameters = null) =>
            Ui.OnEngineEvent(new NewsEvent { Key = key, UnitId = unitId, Step = Frame.Step, Params = parameters ?? new NoticeParams() }, Frame.TowerEpoch);

        /// <summary>A tool of the build bar that needs more than the given stars.</summary>
        static string ToolAbove(int stars) =>
            ToolbarModel.Categories.SelectMany(category => category.Tools).First(tool => tool.UnlockStars > stars).Id;

        /// <summary>Replaces the tower and waits for its frames and its seeded notices.</summary>
        IEnumerator ReplaceWith(string tower)
        {
            var epoch = bootstrap!.Host.Replace(DevTowers.Load(tower));
            yield return Until(() => Frame.TowerEpoch == epoch && Frame.Phase == HostPhase.Running, tower + " runs", 1200);
            yield return Until(() => Ui.Epoch.SeededEpoch == epoch, "Avisos is seeded from " + tower);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewEpochClosesInspectionWindowsAndEmptiesAvisos()
        {
            yield return Load();
            Assert.Greater(Ui.Notices.Items.Count, 0, "every-unit has stored notices");
            Assert.AreEqual(0, Ui.Notices.Unread, "seeded notices are not unread");

            // A unit window, the fixed panel, a placed window that is closed again (its place is kept), a tool, a dialog, a toast, a floating amount, unread news.
            var unitWindow = Ui.Windows.Open(WindowKind.Unit, Restaurant) as UnitWindowPresenter;
            Assert.IsNotNull(unitWindow);
            Ui.FixedPanel.Open("u1");
            yield return Until(() => unitWindow!.Status == SlotStatus.Live && Ui.FixedPanel.Presenter?.Status == SlotStatus.Live, "the unit slots are built");
            var placed = Ui.Windows.Open(WindowKind.Unit, "u3")!;
            yield return Until(() => placed.Entry.Rect.Height > 0f, "the second window is placed");
            Ui.Windows.Close(WindowKind.Unit, "u3");
            Assert.IsTrue(Ui.Windows.Open(WindowKind.Unit, "u3")!.Entry.Remembered, "a window opened again takes the place it was left at");
            Ui.Windows.Close(WindowKind.Unit, "u3");
            // The Topadora is never locked, so only the reset can take it away.
            Ui.BuildBar.Select(ToolIds.Bulldozer);
            Assert.AreEqual(ToolIds.Bulldozer, Ui.BuildBar.CurrentTool);
            Ui.Dialogs.Show(new DialogSpec("test-info", DialogKind.Information, "T", "B", new[] { new DialogButton("OK", () => { }) }, 0));
            Ui.Toasts.Show("toast");
            Ui.Floats.Cost(1000, new Vec3(10f, 10f, 0f));
            RaiseNews("news.fire", null, new NoticeParams { Level = 7 });
            RaiseNews("news.officeLeft", "u3");
            Assert.AreEqual(2, Ui.Notices.Unread);
            Assert.IsNotNull(Ui.News.Current(Time.realtimeSinceStartupAsDouble * 1000.0), "the news line shows a notice");

            yield return ReplaceWith("vertical-slice");

            Assert.IsFalse(Ui.Windows.IsOpen(WindowKind.Unit, Restaurant), "the unit window closed");
            Assert.IsFalse(Ui.FixedPanel.IsOpen, "the fixed panel closed");
            Assert.AreEqual(0, Ui.Dialogs.Count, "the dialogs closed");
            Assert.IsFalse(Ui.Toasts.Visible, "the toast went away");
            Assert.AreEqual(0, Ui.Floats.ActiveCount, "the floating amounts went away");
            Assert.AreEqual(ToolIds.Inspect, Ui.BuildBar.CurrentTool, "the tool is the Lupa again");
            Assert.IsNull(Ui.News.Current(Time.realtimeSinceStartupAsDouble * 1000.0), "the news line is empty");
            foreach (var slot in Frame.Ui.Inspections.Units) Assert.AreEqual(SlotStatus.Empty, slot.Status, "unit slots are empty");
            foreach (var slot in Frame.Ui.Inspections.People) Assert.AreEqual(SlotStatus.Empty, slot.Status, "person slots are empty");
            foreach (var slot in Frame.Ui.Inspections.Shafts) Assert.AreEqual(SlotStatus.Empty, slot.Status, "shaft slots are empty");
            foreach (var slot in Frame.Ui.Inspections.Lobbies) Assert.AreEqual(SlotStatus.Empty, slot.Status, "lobby slots are empty");

            // Avisos holds the new tower's stored notices, newest first, and nothing unread.
            StoredNotice[]? stored = null;
            bootstrap!.Host.Ask(new NoticesQuery(), notices => stored = notices);
            yield return Until(() => stored != null, "the notices query answers");
            var expected = stored!.Where(notice => ClientEvents.IsServerNotice(notice.Key)).Reverse().Take(NoticeStore.Kept).Select(notice => notice.Id).ToList();
            Assert.Greater(expected.Count, 0, "vertical-slice has stored notices");
            CollectionAssert.AreEqual(expected, Ui.Notices.Items.Select(notice => notice.Id).ToList(), "Avisos holds only the seeded notices");
            Assert.AreEqual(0, Ui.Notices.Unread, "nothing is unread");
            yield return null;
            Assert.AreEqual(DisplayStyle.None, Ui.TopBar.Badge.resolvedStyle.display, "the badge is hidden");

            // The old tower's window places are forgotten.
            var again = Ui.Windows.Open(WindowKind.Unit, "u3")!;
            Assert.IsFalse(again.Entry.Remembered, "a window of the new tower takes its default place");
            Ui.Windows.Close(WindowKind.Unit, "u3");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator TowerWideWindowsStayOpenAcrossEpochs()
        {
            yield return Load();
            var finance = Ui.Windows.Open(WindowKind.Finance) as FinanceWindowPresenter;
            Assert.IsNotNull(finance);
            yield return Until(() => finance!.Table.RowCount > 0, "the table fills");
            Assert.AreEqual(Frame.TowerEpoch, finance!.ShownEpoch);

            yield return ReplaceWith("vertical-slice");
            Assert.AreSame(finance, Ui.Windows.PresenterOf(WindowKind.Finance), "Finanzas stays open");
            yield return Until(() => finance.ShownEpoch == Frame.TowerEpoch, "Finanzas shows the new tower");
            Assert.AreEqual(UiFormat.Money(Frame.Money), finance.BalanceText);
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator UnreadBadgeCountsNewNotices()
        {
            yield return Load();
            Assert.AreEqual(0, Ui.Notices.Unread);
            RaiseNews("news.fire", null, new NoticeParams { Level = 7 });
            RaiseNews("news.officeLeft", "u3");
            // The client words the timed-out decision itself: the server's line is dropped.
            RaiseNews("news.decisionDefault", null, new NoticeParams { Option = "x" });
            Assert.AreEqual(2, Ui.Notices.Unread);
            Assert.AreEqual("news.officeLeft", Ui.Notices.Items[0].Key, "newest first");
            yield return null;
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, Ui.TopBar.Badge.resolvedStyle.display, "the badge shows");
            Assert.AreEqual("2", Ui.TopBar.Badge.text);

            // The news line shows the first one (an alert) in red with the alarm icon.
            Assert.AreEqual("Incendio en el piso 7.", Ui.NewsLine.Text.text);
            Assert.IsTrue(Ui.NewsLine.Root.ClassListContains(NewsLinePresenter.AlertUssClassName), "an alert");
            Assert.AreEqual(DisplayStyle.Flex, Ui.NewsLine.Icon.resolvedStyle.display, "the alarm icon shows");
            Assert.AreEqual(Ui.Strings.Upper(StringKeys.NewsTag), Ui.NewsLine.Tag.text);

            // Opening Avisos reads them; one that comes while it is open is not unread.
            var avisos = Ui.Windows.Open(WindowKind.Avisos) as AvisosWindowPresenter;
            Assert.IsNotNull(avisos, "Avisos opens");
            Assert.AreEqual(0, Ui.Notices.Unread, "opening Avisos marks them read");
            yield return null;
            yield return null;
            Assert.AreEqual(DisplayStyle.None, Ui.TopBar.Badge.resolvedStyle.display, "the badge is hidden");
            Assert.AreEqual(Ui.Notices.Items.Count, avisos!.RowCount, "a row per notice");
            Assert.AreEqual("Una oficina quedó vacía. Los inquilinos no renovaron.", avisos.TextAt(0));
            Assert.IsTrue(avisos.SeeShownAt(0), "a unit notice has Ver");
            Assert.IsFalse(avisos.SeeShownAt(1), "a notice without a unit has no Ver");
            Assert.IsTrue(avisos.AlertAt(1), "the fire's stamp is red");
            RaiseNews("news.santa");
            Assert.AreEqual(0, Ui.Notices.Unread, "nothing is unread while Avisos is open");
            yield return null;
            Assert.AreEqual(Ui.Notices.Items.Count, avisos.RowCount);

            // Ver opens the unit's window.
            avisos.SeeAt(1);
            Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Unit, "u3"), "Ver opens the unit window");

            Ui.Windows.Close(WindowKind.Avisos);
            RaiseNews("news.santa");
            Assert.AreEqual(1, Ui.Notices.Unread, "a notice after Avisos closed is unread");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator ClickOnTheNewsLineOpensAvisos()
        {
            yield return Load();
            var unit = Frame.Layout!.Units.First(candidate => candidate.Id == "u3");
            Ui.Bootstrap.TowerCamera.CenterOn(0f, 0f);
            RaiseNews("news.officeLeft", "u3");
            yield return null;
            Assert.AreEqual("Una oficina quedó vacía. Los inquilinos no renovaron.", Ui.NewsLine.Text.text);
            var glow = Ui.NewsLine.Text.resolvedStyle.textShadow;
            Assert.AreEqual(6f, glow.blurRadius, 0.01f, "the text glows 6 wide");
            Assert.AreEqual(0.6f, glow.color.a, 0.01f, "in yellow at 60%");
            yield return ClickElement(Ui.NewsLine.Button);
            Assert.IsTrue(Ui.Windows.IsOpen(WindowKind.Avisos), "a click opens Avisos");
            var center = Ui.Bootstrap.TowerCamera.Center;
            Assert.AreEqual(unit.X + unit.Width / 2f, center.X, 0.5f, "the camera centers on the notice's unit");
            CollectionAssert.IsEmpty(errors);
        }

        [UnityTest]
        public IEnumerator ToolDropsToTheLupaWhenItLocks()
        {
            yield return Load();
            var tool = ToolAbove(2);
            Ui.BuildBar.Select(tool);
            Assert.AreEqual(tool, Ui.BuildBar.CurrentTool);
            // A frame of a tower with 2 stars, in the same frame, before UiRoot refreshes the bar with the real one.
            var fewer = new RenderFrame { Phase = HostPhase.Running, TowerEpoch = Frame.TowerEpoch };
            fewer.Ui.Status.Stars = 2;
            Ui.BuildBar.Refresh(fewer);
            Assert.AreEqual(ToolIds.Inspect, Ui.BuildBar.CurrentTool, "a tool that became locked drops to the Lupa");
            yield return null;
            CollectionAssert.IsEmpty(errors);
        }

        static CellRect UnitFootprint(UnitVisual unit) => new CellRect(unit.X, unit.Level, unit.Width, unit.Height);

        [UnityTest]
        public IEnumerator IncomeFloatsOverUnitsOnScreen()
        {
            yield return Load();
            var units = Frame.Layout!.Units;
            var shown = units.First(candidate => candidate.Id == Restaurant);
            var camera = Ui.Bootstrap.TowerCamera;
            camera.SetZoom(99, null);
            camera.CenterOn(shown.X + shown.Width / 2f, WorldMap.FloorY(shown.Level));
            for (var index = 0; index < 60; index++) yield return null;
            Assert.IsTrue(Ui.Floats.OnScreen(UnitFootprint(shown)), "the restaurant is on screen");
            var far = units.FirstOrDefault(candidate => !Ui.Floats.OnScreen(UnitFootprint(candidate)));
            Assert.IsNotNull(far.Id, "a unit is off screen");
            Ui.Floats.Clear();
            Ui.OnEngineEvent(new UnitMoneyEvent { UnitId = far.Id, Amount = 500, Reason = "rent", Step = Frame.Step }, Frame.TowerEpoch);
            Assert.AreEqual(0, Ui.Floats.ActiveCount, "a unit off screen floats nothing");
            Ui.OnEngineEvent(new UnitMoneyEvent { UnitId = shown.Id, Amount = 1500, Reason = "dailyPayout", Step = Frame.Step }, Frame.TowerEpoch);
            Assert.AreEqual(1, Ui.Floats.ActiveCount, "a unit on screen floats its income");
            var label = Enumerable.Range(0, FloatingAmounts.PoolSize).Where(Ui.Floats.ActiveAt).Select(Ui.Floats.LabelAt).Single();
            Assert.AreEqual(UiFormat.SignedMoney(1500), label.text);
            // An event of an older tower floats nothing.
            Ui.OnEngineEvent(new UnitMoneyEvent { UnitId = shown.Id, Amount = 1500, Reason = "dailyPayout", Step = Frame.Step }, Frame.TowerEpoch - 1);
            Assert.AreEqual(1, Ui.Floats.ActiveCount);
            CollectionAssert.IsEmpty(errors);
        }
    }
}
