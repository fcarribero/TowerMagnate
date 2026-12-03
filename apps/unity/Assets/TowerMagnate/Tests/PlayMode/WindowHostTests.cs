using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>WindowHost and DialogHost on a panel of their own: places, order, drag, close, scrolling, dialog kinds.</summary>
    public sealed class WindowHostTests
    {
        UiTestPanel? panel;
        Vector2 size;
        WindowHost host = null!;

        sealed class TestWindow : WindowPresenter
        {
            readonly float width;
            readonly float bodyHeight;

            public TestWindow(WindowEntry entry, float width, float bodyHeight = 40f)
                : base(entry)
            {
                this.width = width;
                this.bodyHeight = bodyHeight;
            }

            public override float Width => width;

            public int Refreshes { get; private set; }

            public bool WasClosed { get; private set; }

            public bool Green
            {
                get => GreenTitle;
                set => GreenTitle = value;
            }

            protected override void Build(VisualElement body)
            {
                SetTitle(Entry.Kind.ToString());
                var filler = new VisualElement();
                filler.style.height = bodyHeight;
                body.Add(filler);
            }

            public void ShowSubtitle(string? subtitle) => SetTitle(Entry.Kind.ToString(), subtitle);

            public override void Refresh(RenderFrame frame) => Refreshes++;

            public override void Closed() => WasClosed = true;
        }

        [SetUp]
        public void SetUp()
        {
            // A target of the UI size, so pointer events at window positions pick the windows.
            panel = new UiTestPanel(1280, 720);
            size = new Vector2(1280, 720);
            host = new WindowHost(panel.Root, () => size);
            host.Register(WindowKind.Map, entry => new TestWindow(entry, 389));
            host.Register(WindowKind.Finance, entry => new TestWindow(entry, 280) { Green = true });
            host.Register(WindowKind.Unit, entry => new TestWindow(entry, 280));
            host.Register(WindowKind.Settings, entry => new TestWindow(entry, 280, 2000));
        }

        [TearDown]
        public void TearDown()
        {
            panel?.Dispose();
            panel = null;
        }

        static IEnumerator Frames(int count = 3)
        {
            for (var index = 0; index < count; index++) yield return null;
        }

        [Test]
        public void UnregisteredKindOpensNothing()
        {
            Assert.IsNull(host.Open(WindowKind.Goals));
            Assert.IsFalse(host.IsOpen(WindowKind.Goals));
            Assert.AreEqual(0, host.Stack.Order.Count);
        }

        [UnityTest]
        public IEnumerator OpensAtItsDefaultPlaceOnceItsSizeIsKnown()
        {
            var map = host.Open(WindowKind.Map)!;
            Assert.IsTrue(map.Root.ClassListContains(WindowHost.PlacingUssClassName), "hidden until placed");
            yield return Frames();
            Assert.IsFalse(map.Root.ClassListContains(WindowHost.PlacingUssClassName));
            Assert.AreEqual(1280 - 389 - 8, map.Entry.Rect.X);
            Assert.AreEqual(54 + 8, map.Entry.Rect.Y);
            Assert.AreEqual(389f, map.Root.layout.width, 0.01f);
            Assert.AreEqual(map.Entry.Rect.X, map.Root.layout.x, 0.01f);
            Assert.AreEqual(map.Entry.Rect.Y, map.Root.layout.y, 0.01f);

            var finance = host.Open(WindowKind.Finance)!;
            yield return Frames();
            Assert.AreEqual(1280 - 280 - 8, finance.Entry.Rect.X);
            Assert.AreEqual(map.Entry.Rect.Bottom + 8, finance.Entry.Rect.Y, "Finanzas opens below the map");
        }

        [UnityTest]
        public IEnumerator InspectionWindowOpensBesideThePoint()
        {
            var unit = host.Open(WindowKind.Unit, "u1", new Vector2(900, 200))!;
            yield return Frames();
            Assert.AreEqual(900 - 16 - 280, unit.Entry.Rect.X);
            Assert.AreEqual(200, unit.Entry.Rect.Y);
        }

        [UnityTest]
        public IEnumerator TitleBarIsTwentyTallOrTwentyEightWithASubtitle()
        {
            var map = (TestWindow)host.Open(WindowKind.Map)!;
            yield return Frames();
            Assert.AreEqual(20f, map.TitleBar.layout.height, 0.01f);
            map.ShowSubtitle("SUB");
            yield return Frames();
            Assert.AreEqual(28f, map.TitleBar.layout.height, 0.01f);
            Assert.AreEqual("SUB", ((WindowPresenter)map).Subtitle);
            var finance = host.Open(WindowKind.Finance)!;
            Assert.IsTrue(finance.Root.ClassListContains(WindowPresenter.GreenUssClassName));
            Assert.IsFalse(map.Root.ClassListContains(WindowPresenter.GreenUssClassName));
        }

        [UnityTest]
        public IEnumerator ClickingAWindowBringsItToTheFront()
        {
            var map = host.Open(WindowKind.Map)!;
            var finance = host.Open(WindowKind.Finance)!;
            yield return Frames();
            Assert.AreSame(finance, host.Front);
            Assert.AreSame(finance.Root, panel!.Root[panel.Root.childCount - 1]);

            SendPointer<PointerDownEvent>(map.Body, map.Body.worldBound.center);
            SendPointer<PointerUpEvent>(map.Body, map.Body.worldBound.center);
            Assert.AreSame(map, host.Front);
            Assert.AreSame(map.Root, panel.Root[panel.Root.childCount - 1]);
            Assert.IsTrue(map.Root.ClassListContains(WindowHost.FrontUssClassName));
            Assert.IsFalse(finance.Root.ClassListContains(WindowHost.FrontUssClassName));
        }

        [UnityTest]
        public IEnumerator DraggingTheTitleMovesTheWindowThroughTheClamp()
        {
            var map = host.Open(WindowKind.Map)!;
            yield return Frames();
            var start = map.TitleBar.worldBound.center;
            SendPointer<PointerDownEvent>(map.TitleBar, start);
            Assert.IsTrue(host.Dragging);
            SendPointer<PointerMoveEvent>(map.TitleBar, start + new Vector2(-100, 50));
            Assert.AreEqual(1280 - 389 - 8 - 100, map.Entry.Rect.X);
            Assert.AreEqual(62 + 50, map.Entry.Rect.Y);
            SendPointer<PointerMoveEvent>(map.TitleBar, start + new Vector2(5000, 5000));
            Assert.AreEqual(1280 - 24, map.Entry.Rect.X);
            Assert.AreEqual(577 - 12, map.Entry.Rect.Y);
            SendPointer<PointerUpEvent>(map.TitleBar, start + new Vector2(5000, 5000));
            Assert.IsFalse(host.Dragging);
            yield return Frames(1);
            Assert.AreEqual(1280 - 24, map.Root.layout.x, 0.01f);
        }

        [UnityTest]
        public IEnumerator CloseButtonClosesAndTheWindowComesBackWhereItWasLeft()
        {
            var map = (TestWindow)host.Open(WindowKind.Map)!;
            yield return Frames();
            host.DragTo(map, map.Entry.Rect.At(100, 200));
            yield return Frames(1);
            Click(map.CloseButton);
            Assert.IsFalse(host.IsOpen(WindowKind.Map));
            Assert.IsTrue(map.WasClosed);
            Assert.IsNull(map.Root.parent);

            var again = host.Open(WindowKind.Map)!;
            Assert.IsFalse(again.Root.ClassListContains(WindowHost.PlacingUssClassName));
            yield return Frames();
            Assert.AreEqual(100, again.Entry.Rect.X);
            Assert.AreEqual(200, again.Entry.Rect.Y);
        }

        [UnityTest]
        public IEnumerator ScaleChangeClampsEveryWindow()
        {
            var map = host.Open(WindowKind.Map)!;
            yield return Frames();
            size = new Vector2(640, 400);
            host.ClampAll();
            Assert.AreEqual(640 - 24, map.Entry.Rect.X);
            Assert.AreEqual(62, map.Entry.Rect.Y, "the top stays inside");
            yield return Frames(1);
            Assert.AreEqual(640 - 24, map.Root.layout.x, 0.01f);
        }

        [UnityTest]
        public IEnumerator TallWindowScrollsInTheAreaMinusTwentyFour()
        {
            var settings = host.Open(WindowKind.Settings)!;
            yield return Frames();
            var limit = 720 - 143 - 54 - 24;
            Assert.AreEqual(limit, settings.Scroll.layout.height, 1f, "the scroll view stops at the area height less 24");
            Assert.Greater(settings.Body.layout.height, limit);
        }

        [UnityTest]
        public IEnumerator OpenWindowsRefreshOnceAFrameUntilTheyClose()
        {
            var map = (TestWindow)host.Open(WindowKind.Map)!;
            host.Refresh(null!);
            host.Refresh(null!);
            Assert.AreEqual(2, map.Refreshes);
            Assert.IsTrue(host.CloseFront());
            host.Refresh(null!);
            Assert.AreEqual(2, map.Refreshes);
            Assert.IsFalse(host.CloseFront());
            yield return null;
        }

        [UnityTest]
        public IEnumerator InspectionWindowsWithoutAPointCascade()
        {
            var first = host.Open(WindowKind.Unit, "a")!;
            var second = host.Open(WindowKind.Unit, "b")!;
            yield return Frames();
            Assert.AreEqual(new Vector2(40, 54 + 40), new Vector2(first.Entry.Rect.X, first.Entry.Rect.Y));
            Assert.AreEqual(new Vector2(52, 54 + 52), new Vector2(second.Entry.Rect.X, second.Entry.Rect.Y));
        }

        [UnityTest]
        public IEnumerator AWindowClosedBeforeLayoutIsPlacedWhenItOpensAgain()
        {
            host.Open(WindowKind.Map);
            host.Close(WindowKind.Map);
            var map = host.Open(WindowKind.Map)!;
            Assert.IsTrue(map.Root.ClassListContains(WindowHost.PlacingUssClassName));
            yield return Frames();
            Assert.AreEqual(1280 - 389 - 8, map.Entry.Rect.X);
            Assert.AreEqual(62, map.Entry.Rect.Y);
        }

        [UnityTest]
        public IEnumerator TheLimitClosesTheOldestWindowsFrame()
        {
            var windows = new List<TestWindow>();
            foreach (var target in new[] { "1", "2", "3", "4", "5" }) windows.Add((TestWindow)host.Open(WindowKind.Unit, target)!);
            yield return Frames();
            Assert.IsTrue(windows[0].WasClosed);
            Assert.IsNull(windows[0].Root.parent);
            for (var index = 1; index < 5; index++)
            {
                Assert.IsFalse(windows[index].WasClosed);
                Assert.AreSame(panel!.Root, windows[index].Root.parent);
            }
        }

        [UnityTest]
        public IEnumerator CancelDragPutsTheWindowBack()
        {
            var map = host.Open(WindowKind.Map)!;
            yield return Frames();
            var before = map.Entry.Rect;
            var start = map.TitleBar.worldBound.center;
            SendPointer<PointerDownEvent>(map.TitleBar, start);
            SendPointer<PointerMoveEvent>(map.TitleBar, start + new Vector2(-200, 100));
            Assert.AreNotEqual(before, map.Entry.Rect);
            host.CancelDrag();
            Assert.IsFalse(host.Dragging);
            Assert.AreEqual(before, map.Entry.Rect);
        }

        [Test]
        public void FactoryThatThrowsLeavesNothingOpen()
        {
            host.Register(WindowKind.Goals, _ => throw new System.InvalidOperationException("broken"));
            Assert.Throws<System.InvalidOperationException>(() => host.Open(WindowKind.Goals));
            Assert.IsFalse(host.IsOpen(WindowKind.Goals));
            Assert.AreEqual(0, host.Stack.Order.Count);
            host.Refresh(null!);
        }

        [Test]
        public void CloseTowerBoundKeepsTheTowerWideWindows()
        {
            var a = host.Open(WindowKind.Unit, "a")!;
            var b = host.Open(WindowKind.Unit, "b")!;
            var map = host.Open(WindowKind.Map)!;
            host.CloseTowerBound();
            Assert.IsNull(a.Root.parent);
            Assert.IsNull(b.Root.parent);
            Assert.AreSame(panel!.Root, map.Root.parent);
            Assert.IsFalse(host.IsOpen(WindowKind.Unit, "a"));
            Assert.IsFalse(host.IsOpen(WindowKind.Unit, "b"));
            Assert.IsTrue(host.IsOpen(WindowKind.Map));
        }

        [Test]
        public void ToggleOpensAndCloses()
        {
            host.Toggle(WindowKind.Map);
            Assert.IsTrue(host.IsOpen(WindowKind.Map));
            host.Toggle(WindowKind.Map);
            Assert.IsFalse(host.IsOpen(WindowKind.Map));
        }

        static DialogSpec Spec(string id, DialogKind kind, List<string> log)
        {
            var buttons = kind == DialogKind.Information
                ? new[] { new DialogButton("OK", () => log.Add(id + ":ok"), true) }
                : kind == DialogKind.Decision
                    ? new[] { new DialogButton("NO", () => log.Add(id + ":no")), new DialogButton("GO", () => log.Add(id + ":go"), true) }
                    : new[] { new DialogButton("GO", () => log.Add(id + ":go"), true), new DialogButton("NO", () => log.Add(id + ":no")) };
            return new DialogSpec(id, kind, "TITLE", "Body", buttons, buttons.Length - 1, kind == DialogKind.Decision ? "Deadline" : null);
        }

        [UnityTest]
        public IEnumerator DialogKindsHaveTheirScrimCloseButtonAndEsc()
        {
            var dialogs = new DialogHost(panel!.Root);
            var log = new List<string>();
            var decision = Spec("decision", DialogKind.Decision, log);
            var confirm = Spec("confirm", DialogKind.Confirm, log);
            var information = Spec("information", DialogKind.Information, log);
            dialogs.Show(decision);
            yield return Frames();

            var decisionHolder = panel.Root.Q("tm-dialog-holder-decision");
            Assert.IsFalse(decisionHolder.ClassListContains(DialogHost.ScrimUssClassName));
            Assert.AreEqual(PickingMode.Ignore, decisionHolder.pickingMode, "the game keeps running under a decision");
            Assert.IsNull(decisionHolder.Q(DialogHost.CloseButtonName));
            Assert.IsTrue(dialogs.CloseFrontWithSafeChoice(), "Esc stops at a decision and leaves it open");
            Assert.IsTrue(dialogs.IsOpen("decision"));

            dialogs.Show(confirm);
            yield return Frames();
            var confirmHolder = panel.Root.Q("tm-dialog-holder-confirm");
            Assert.IsTrue(confirmHolder.ClassListContains(DialogHost.ScrimUssClassName));
            Assert.AreEqual(PickingMode.Position, confirmHolder.pickingMode);
            Assert.IsNull(confirmHolder.Q(DialogHost.CloseButtonName));
            var buttons = confirmHolder.Query<Button>(className: DialogHost.ButtonUssClassName).ToList();
            Assert.AreEqual(2, buttons.Count);
            Assert.AreEqual("NO", buttons[1].text, "the safe button is on the right");
            Assert.AreSame(buttons[1], panel.Root.panel.focusController.focusedElement, "the safe button has the focus");
            Assert.AreEqual(28f, buttons[0].layout.height, 0.01f);
            // Each takes an equal share; the second one also holds the 3 wide line between them, as on the web.
            Assert.AreEqual(buttons[0].layout.width + 3f, buttons[1].layout.width, 1f, "the buttons share the width");
            Assert.AreEqual(buttons[1].parent.contentRect.width, buttons[0].layout.width + buttons[1].layout.width, 0.5f);
            Assert.IsTrue(buttons[0].ClassListContains(DialogHost.DefaultButtonUssClassName));
            Assert.AreEqual(280f, confirmHolder.Q(className: DialogHost.FrameUssClassName).layout.width, 0.01f);

            Assert.IsTrue(dialogs.CloseFrontWithSafeChoice());
            CollectionAssert.AreEqual(new[] { "confirm:no" }, log);
            Assert.IsFalse(dialogs.IsOpen("confirm"));

            dialogs.Show(information);
            yield return Frames();
            var close = panel.Root.Q("tm-dialog-holder-information").Q<Button>(DialogHost.CloseButtonName);
            Assert.IsNotNull(close, "an information dialog has a close button");
            Click(close);
            CollectionAssert.AreEqual(new[] { "confirm:no", "information:ok" }, log);

            var go = decisionHolder.Query<Button>(className: DialogHost.ButtonUssClassName).Last();
            Click(go);
            CollectionAssert.AreEqual(new[] { "confirm:no", "information:ok", "decision:go" }, log);
            Assert.AreEqual(0, dialogs.Count);
        }

        [UnityTest]
        public IEnumerator EscWithADecisionInFrontDoesNothing()
        {
            var dialogs = new DialogHost(panel!.Root);
            var log = new List<string>();
            dialogs.Show(Spec("confirm", DialogKind.Confirm, log));
            dialogs.Show(Spec("decision", DialogKind.Decision, log));
            yield return Frames();
            Assert.IsTrue(dialogs.CloseFrontWithSafeChoice(), "Esc stops at the decision, as on the web");
            Assert.IsTrue(dialogs.IsOpen("confirm"), "the confirm behind is not answered");
            Assert.IsTrue(dialogs.IsOpen("decision"));
            CollectionAssert.IsEmpty(log);
        }

        [UnityTest]
        public IEnumerator DecisionFocusesItsDefaultButton()
        {
            var dialogs = new DialogHost(panel!.Root);
            dialogs.Show(Spec("decision", DialogKind.Decision, new List<string>()));
            yield return Frames();
            var buttons = panel.Root.Q("tm-dialog-holder-decision").Query<Button>(className: DialogHost.ButtonUssClassName).ToList();
            Assert.AreSame(buttons[1], panel.Root.panel.focusController.focusedElement);
            Assert.IsTrue(buttons[1].ClassListContains(DialogHost.DefaultButtonUssClassName));
        }

        [Test]
        public void DecisionDefaultMustBeTheLastButton()
        {
            var buttons = new[] { new DialogButton("A", () => { }, true), new DialogButton("B", () => { }) };
            Assert.Throws<System.ArgumentException>(() => new DialogSpec("d", DialogKind.Decision, "T", "B", buttons, 1));
        }

        [Test]
        public void CloseAllRunsNoButton()
        {
            var dialogs = new DialogHost(panel!.Root);
            var log = new List<string>();
            dialogs.Show(Spec("a", DialogKind.Confirm, log));
            dialogs.Show(Spec("b", DialogKind.Information, log));
            dialogs.CloseAll();
            Assert.AreEqual(0, dialogs.Count);
            CollectionAssert.IsEmpty(log);
        }

        static void Click(VisualElement target)
        {
            var center = target.worldBound.center;
            SendPointer<PointerDownEvent>(target, center);
            SendPointer<PointerUpEvent>(target, center);
        }

        static void SendPointer<T>(VisualElement target, Vector2 position) where T : PointerEventBase<T>, new()
        {
            var type = typeof(T) == typeof(PointerDownEvent) ? EventType.MouseDown : typeof(T) == typeof(PointerUpEvent) ? EventType.MouseUp : EventType.MouseDrag;
            var system = new Event { type = type, mousePosition = position, button = 0, clickCount = 1 };
            using (var evt = PointerEventBase<T>.GetPooled(system)) target.SendEvent(evt);
        }
    }
}
