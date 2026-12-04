using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;
using UnityEngine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The window stack (ports of the web's windowStack.test.ts) and the default places of WindowHost.</summary>
    public sealed class WindowStackTests
    {
        static readonly UiRect Origin = new UiRect(0, 0, 200, 120);
        static readonly UiRect View = new UiRect(0, 0, 800, 600);

        static List<string> Ids(WindowStack stack) => stack.Order.Select(entry => entry.Kind + ":" + entry.Target).ToList();

        static WindowStack OpenMany(WindowKind kind, params string[] targets)
        {
            var stack = new WindowStack();
            foreach (var target in targets) stack.Open(kind, target, Origin);
            return stack;
        }

        [Test]
        public void LimitsPerKind()
        {
            Assert.AreEqual(4, WindowStack.Limit(WindowKind.Unit));
            Assert.AreEqual(4, WindowStack.Limit(WindowKind.Person));
            Assert.AreEqual(2, WindowStack.Limit(WindowKind.Elevator));
            Assert.AreEqual(1, WindowStack.Limit(WindowKind.Lobby));
            Assert.AreEqual(1, WindowStack.Limit(WindowKind.Finance));
            Assert.AreEqual(1, WindowStack.Limit(WindowKind.Settings));
        }

        [Test]
        public void PutsANewWindowAtTheFront()
        {
            var stack = new WindowStack();
            stack.Open(WindowKind.Finance, null, Origin);
            stack.Open(WindowKind.Map, null, Origin);
            Assert.AreEqual(WindowKind.Map, stack.Order[stack.Order.Count - 1].Kind);
        }

        [Test]
        public void BringsAnOpenWindowToTheFrontInsteadOfOpeningItTwice()
        {
            var stack = new WindowStack();
            var finance = stack.Open(WindowKind.Finance, null, Origin);
            stack.Open(WindowKind.Map, null, Origin);
            Assert.AreSame(finance, stack.Open(WindowKind.Finance, null, Origin));
            CollectionAssert.AreEqual(new[] { "Map:", "Finance:" }, Ids(stack));
        }

        [Test]
        public void OpeningAFifthUnitWindowClosesTheOldestUnitWindow()
        {
            var stack = OpenMany(WindowKind.Unit, "1", "2", "3", "4");
            var closed = new List<WindowEntry>();
            stack.Closed += closed.Add;
            stack.Open(WindowKind.Unit, "5", Origin);
            CollectionAssert.AreEqual(new[] { "Unit:2", "Unit:3", "Unit:4", "Unit:5" }, Ids(stack));
            Assert.AreEqual(1, closed.Count);
            Assert.AreEqual("1", closed[0].Target);
        }

        [Test]
        public void ThirdElevatorWindowClosesTheOldest()
        {
            // Age counts by opening order, not by stacking order.
            var stack = OpenMany(WindowKind.Elevator, "a", "b");
            stack.Front(stack.Order[0]);
            stack.Open(WindowKind.Elevator, "c", Origin);
            CollectionAssert.AreEqual(new[] { "Elevator:b", "Elevator:c" }, Ids(stack));
        }

        [Test]
        public void LeavesWindowsOfOtherKindsAlone()
        {
            var stack = OpenMany(WindowKind.Person, "1", "2", "3", "4");
            stack.Open(WindowKind.Finance, null, Origin);
            Assert.AreEqual(5, stack.Order.Count);
        }

        [Test]
        public void InspectingAnOpenTargetBringsItToFront()
        {
            var stack = OpenMany(WindowKind.Unit, "1", "2", "3");
            var first = stack.Order[0];
            var again = stack.Open(WindowKind.Unit, "1", Origin.At(300, 300));
            Assert.AreSame(first, again);
            Assert.AreSame(first, stack.Order[stack.Order.Count - 1]);
            Assert.AreEqual(3, stack.Order.Count);
            Assert.AreEqual(Origin, again.Rect, "an open window keeps its place");
        }

        [Test]
        public void ForgetPlacesDropsEveryRememberedPlace()
        {
            var stack = new WindowStack();
            var map = stack.Open(WindowKind.Map, null, Origin);
            var unit = stack.Open(WindowKind.Unit, "1", Origin);
            stack.Close(map);
            stack.Close(unit);
            stack.ForgetPlaces();
            Assert.IsFalse(stack.Open(WindowKind.Map, null, Origin).Remembered);
            Assert.IsFalse(stack.Open(WindowKind.Unit, "1", Origin).Remembered);
        }

        [Test]
        public void ReopenedWindowComesBackWhereItWas()
        {
            var stack = new WindowStack();
            var map = stack.Open(WindowKind.Map, null, Origin);
            Assert.IsFalse(map.Remembered);
            stack.Move(map, map.Rect.At(40, 30));
            stack.Close(map);
            var reopened = stack.Open(WindowKind.Map, null, new UiRect(500, 500, 389, 300));
            Assert.IsTrue(reopened.Remembered);
            Assert.AreEqual(new UiRect(40, 30, 389, 300), reopened.Rect, "the place comes back, the size is the new one");

            // Per target: another unit does not take the place of the first.
            var unit = stack.Open(WindowKind.Unit, "1", Origin);
            stack.Move(unit, unit.Rect.At(70, 80));
            stack.Close(unit);
            Assert.IsFalse(stack.Open(WindowKind.Unit, "2", Origin).Remembered);
            Assert.AreEqual(new UiRect(70, 80, 200, 120), stack.Open(WindowKind.Unit, "1", Origin).Rect);
        }

        [Test]
        public void CloseRemovesTheWindowAndIgnoresOnesNotOpen()
        {
            var stack = new WindowStack();
            stack.Open(WindowKind.Finance, null, Origin);
            var map = stack.Open(WindowKind.Map, null, Origin);
            var closed = new List<WindowEntry>();
            stack.Closed += closed.Add;
            stack.Close(map);
            stack.Close(map);
            CollectionAssert.AreEqual(new[] { "Finance:" }, Ids(stack));
            Assert.AreEqual(1, closed.Count);
            Assert.IsNull(stack.Find(WindowKind.Map, null));
        }

        [Test]
        public void ClampKeepsAPositionThatIsAlreadyInside()
        {
            var stack = new WindowStack();
            Assert.AreEqual(Origin.At(100, 50), stack.Clamp(Origin.At(100, 50), View));
        }

        [Test]
        public void ClampKeepsTwentyFourOfTheTitleBarInsideLeftAndRight()
        {
            var stack = new WindowStack();
            Assert.AreEqual(24 - 200, stack.Clamp(Origin.At(-500, 10), View).X);
            Assert.AreEqual(800 - 24, stack.Clamp(Origin.At(5000, 10), View).X);
        }

        [Test]
        public void ClampKeepsTheTitleBarBelowTheTopAndTwelveAboveTheBottom()
        {
            var stack = new WindowStack();
            Assert.AreEqual(0, stack.Clamp(Origin.At(0, -40), View).Y);
            Assert.AreEqual(600 - 12, stack.Clamp(Origin.At(0, 900), View).Y);
        }

        [Test]
        public void ShrinkingTheAreaKeepsTwentyFourByTwelveOfTheTitleBarInside()
        {
            // The window area of a 1280 x 720 UI: y 54 to 720 - 143.
            var area = new UiRect(0, 54, 1280, 720 - 143 - 54);
            var stack = new WindowStack();
            // The bottom of the area is 54 + 523 = 577.
            var clamped = stack.Clamp(new UiRect(1300, 600, 280, 200), area);
            Assert.AreEqual(new UiRect(1280 - 24, 577 - 12, 280, 200), clamped);
            var above = stack.Clamp(new UiRect(-400, 10, 280, 200), area);
            Assert.AreEqual(new UiRect(24 - 280, 54, 280, 200), above);
        }

        [Test]
        public void ClampRoundsToWholeUiPixels()
        {
            var stack = new WindowStack();
            Assert.AreEqual(Origin.At(101, 50), stack.Clamp(Origin.At(100.5f, 49.6f), View));
        }

        [Test]
        public void ScaleChangeClampsEveryOpenWindow()
        {
            var stack = new WindowStack();
            var map = stack.Open(WindowKind.Map, null, new UiRect(1100, 400, 389, 300));
            var finance = stack.Open(WindowKind.Finance, null, new UiRect(1000, 500, 280, 300));
            var goals = stack.Open(WindowKind.Goals, null, new UiRect(8, 62, 260, 200));
            // A larger scale leaves fewer UI pixels: 1280 x 720 at 1.5 becomes 960 x 540 at 2.0.
            var area = new UiRect(0, 54, 960, 540 - 143 - 54);
            stack.ClampAll(area);
            // The bottom of the area is 54 + 343 = 397.
            Assert.AreEqual(new UiRect(960 - 24, 397 - 12, 389, 300), map.Rect);
            Assert.AreEqual(new UiRect(960 - 24, 397 - 12, 280, 300), finance.Rect);
            Assert.AreEqual(new UiRect(8, 62, 260, 200), goals.Rect, "a window inside stays");
        }

        [Test]
        public void TallWindowGetsTheAreaMinusTwentyFour()
        {
            Assert.AreEqual(400f - 24f, WindowStack.MaxBodyHeight(new UiRect(0, 54, 1280, 400)));
            Assert.AreEqual(0f, WindowStack.MaxBodyHeight(new UiRect(0, 54, 1280, 10)));
        }

        [Test]
        public void BelowCoveringKeepsThePlaceWhenNothingIsInTheWay()
        {
            var candidate = new UiRect(8, 8, 200, 100);
            Assert.AreEqual(candidate, WindowStack.BelowCovering(candidate, new[] { new UiRect(400, 8, 200, 100) }, 8));
        }

        [Test]
        public void BelowCoveringMovesBelowAWindowItWouldCover()
        {
            var candidate = new UiRect(8, 8, 200, 100);
            Assert.AreEqual(candidate.At(8, 166), WindowStack.BelowCovering(candidate, new[] { new UiRect(8, 8, 360, 150) }, 8));
        }

        [Test]
        public void BelowCoveringMovesBelowAWholeColumn()
        {
            var candidate = new UiRect(8, 8, 200, 100);
            var column = new[] { new UiRect(8, 166, 220, 80), new UiRect(8, 8, 360, 150) };
            Assert.AreEqual(254f, WindowStack.BelowCovering(candidate, column, 8).Y);
        }

        // The default places of WindowHost, for a 1280 x 720 UI.
        static readonly UiRect Area = new UiRect(0, 54, 1280, 720 - 143 - 54);

        [Test]
        public void MapAndFinanceOpenAtTheTopRight()
        {
            var map = WindowHost.DefaultRect(WindowKind.Map, Area, 389, 300, null, new UiRect[0], 0);
            Assert.AreEqual(new UiRect(1280 - 389 - 8, 62, 389, 300), map);
            var finance = WindowHost.DefaultRect(WindowKind.Finance, Area, 280, 200, null, new[] { map }, 0);
            Assert.AreEqual(new UiRect(1280 - 280 - 8, 62 + 300 + 8, 280, 200), finance, "Finanzas goes below the map");
        }

        [Test]
        public void FinanceThatDoesNotFitBelowTheMapGoesToItsLeftAt1080p()
        {
            // 1920 x 1080 at scale 1.5: the map is 270 tall and Finanzas 363, so below the map it would cover the build bar.
            var map = WindowHost.DefaultRect(WindowKind.Map, Area, 389, 270, null, new UiRect[0], 0);
            Assert.AreEqual(new UiRect(883, 62, 389, 270), map);
            var finance = WindowHost.DefaultRect(WindowKind.Finance, Area, 280, 363, null, new[] { map }, 0);
            Assert.AreEqual(new UiRect(883 - 8 - 280, 62, 280, 363), finance, "Finanzas opens to the left of the map");
            Assert.LessOrEqual(finance.Bottom, Area.Bottom, "inside the window area");
            Assert.IsFalse(finance.Overlaps(map));
        }

        [Test]
        public void FinanceThatDoesNotFitBelowTheMapGoesToItsLeftAt720p()
        {
            // 1280 x 720 at scale 1.5: a UI of 853.33 x 480, a window area 283 tall.
            var area = new UiRect(0, 54, 1280f / 1.5f, 480 - 143 - 54);
            var map = WindowHost.DefaultRect(WindowKind.Map, area, 389, 270, null, new UiRect[0], 0);
            var finance = WindowHost.DefaultRect(WindowKind.Finance, area, 280, 270, null, new[] { map }, 0);
            Assert.AreEqual(map.X - 8 - 280, finance.X, 1e-3f, "Finanzas opens to the left of the map");
            Assert.AreEqual(62f, finance.Y);
            Assert.IsFalse(finance.Overlaps(map));
        }

        [Test]
        public void FinanceMovesUpWhenThatClearsTheWindowAbove()
        {
            // A short window high up: below it Finanzas passes the bottom, moved up it still clears it.
            var area = new UiRect(0, 54, 1280, 400);
            var top = new UiRect(1280 - 280 - 8, 62, 280, 40);
            var finance = WindowHost.DefaultRect(WindowKind.Finance, area, 280, 350, null, new[] { top }, 0);
            Assert.AreEqual(new UiRect(1280 - 280 - 8, 454 - 350, 280, 350), finance, "moved up to the area's bottom");
        }

        [TestCase(WindowKind.Followed)]
        [TestCase(WindowKind.Avisos)]
        [TestCase(WindowKind.Stars)]
        [TestCase(WindowKind.Goals)]
        [TestCase(WindowKind.Forecast)]
        public void ListWindowsOpenAtTheTopLeft(WindowKind kind)
        {
            Assert.AreEqual(new UiRect(8, 62, 240, 200), WindowHost.DefaultRect(kind, Area, 240, 200, null, new UiRect[0], 0));
        }

        [TestCase(WindowKind.Settings)]
        [TestCase(WindowKind.Rename)]
        public void OtherWindowsOpenCentered(WindowKind kind)
        {
            Assert.AreEqual(new UiRect(540, 54 + (523 - 101) / 2, 200, 101), WindowHost.DefaultRect(kind, Area, 200, 101, null, new UiRect[0], 0));
        }

        [Test]
        public void InspectionWindowOpensSixteenAwayOnTheSideWithMoreRoom()
        {
            var right = WindowHost.DefaultRect(WindowKind.Unit, Area, 280, 200, new Vector2(300, 200), new UiRect[0], 0);
            Assert.AreEqual(new UiRect(316, 200, 280, 200), right);
            var left = WindowHost.DefaultRect(WindowKind.Person, Area, 200, 150, new Vector2(1000, 200), new UiRect[0], 0);
            Assert.AreEqual(new UiRect(1000 - 16 - 200, 200, 200, 150), left);
        }

        [Test]
        public void InspectionWindowStaysInsideTheArea()
        {
            var low = WindowHost.DefaultRect(WindowKind.Elevator, Area, 310, 300, new Vector2(100, 560), new UiRect[0], 0);
            Assert.AreEqual(new UiRect(116, 577 - 300, 310, 300), low);
            var high = WindowHost.DefaultRect(WindowKind.Lobby, Area, 200, 100, new Vector2(100, 10), new UiRect[0], 0);
            Assert.AreEqual(54f, high.Y);
        }

        [TestCase(0, 40, 54 + 40)]
        [TestCase(1, 52, 54 + 52)]
        [TestCase(3, 76, 54 + 76)]
        [TestCase(5, 52, 54 + 52)]
        public void InspectionWindowWithoutAPointCascadesAsOnTheWeb(int openIndex, float x, float y)
        {
            // The web's unit, person, elevator and lobby windows: (40, 40) + (openCount % 4) * 12.
            foreach (var kind in new[] { WindowKind.Unit, WindowKind.Person, WindowKind.Elevator, WindowKind.Lobby })
            {
                Assert.AreEqual(new UiRect(x, y, 280, 101), WindowHost.DefaultRect(kind, Area, 280, 101, null, new UiRect[0], openIndex), kind.ToString());
            }
        }

        [Test]
        public void CascadedWindowStillFitsInTheArea()
        {
            var small = new UiRect(0, 54, 300, 120);
            Assert.AreEqual(new UiRect(20, 54, 280, 200), WindowHost.DefaultRect(WindowKind.Unit, small, 280, 200, null, new UiRect[0], 0));
        }

        [Test]
        public void OpenIndexCountsEveryOpening()
        {
            var stack = new WindowStack();
            Assert.AreEqual(0, stack.Open(WindowKind.Unit, "a", Origin).OpenIndex);
            Assert.AreEqual(1, stack.Open(WindowKind.Map, null, Origin).OpenIndex);
            Assert.AreEqual(2, stack.Open(WindowKind.Unit, "b", Origin).OpenIndex);
        }

        [Test]
        public void AWindowClosedBeforeItWasPlacedIsNotRemembered()
        {
            // WindowHost opens a window with no height and measures it after layout; closed before that, it has no place yet.
            var stack = new WindowStack();
            var unit = stack.Open(WindowKind.Unit, "1", new UiRect(0, 0, 280, 0));
            stack.Close(unit);
            Assert.IsFalse(stack.Open(WindowKind.Unit, "1", Origin).Remembered);

            // A place remembered earlier survives a close before the next layout.
            var map = stack.Open(WindowKind.Map, null, Origin);
            stack.Move(map, map.Rect.At(40, 30));
            stack.Close(map);
            var pending = stack.Open(WindowKind.Map, null, new UiRect(0, 0, 389, 0));
            stack.Close(pending);
            var again = stack.Open(WindowKind.Map, null, Origin);
            Assert.IsTrue(again.Remembered);
            Assert.AreEqual(Origin.At(40, 30), again.Rect);
        }

        [Test]
        public void ClampFollowsAnAreaThatDoesNotStartAtZero()
        {
            var area = new UiRect(100, 54, 600, 400);
            var stack = new WindowStack();
            Assert.AreEqual(Origin.At(100 + 24 - 200, 54), stack.Clamp(Origin.At(-500, 0), area));
            Assert.AreEqual(Origin.At(700 - 24, 454 - 12), stack.Clamp(Origin.At(5000, 5000), area));
            Assert.AreEqual(Origin.At(150, 100), stack.Clamp(Origin.At(150, 100), area));
        }
    }
}
