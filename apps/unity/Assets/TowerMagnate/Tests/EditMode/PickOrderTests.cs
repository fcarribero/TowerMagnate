using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>What the Lupa and the Topadora pick under the pointer, in the web's order.</summary>
    public sealed class PickOrderTests
    {
        static PickResult Pick(UiTestTower tower, float x, int level, bool lupa, double renderStep = 106)
        {
            var frame = tower.Frame();
            return PickOrder.Pick(new CellPoint(x, level), lupa, frame.Layout!, frame, renderStep);
        }

        /// <summary>A unit, a shaft and a car on the same cells, and a person walking in front.</summary>
        static UiTestTower Crowded() => new UiTestTower()
            .Row(2, 0, new string('f', 40))
            .Unit("u1", "office", 10, 2)
            .Shaft("s7", "standard", 12, 2, 6)
            .Car(7, 0, 12, 2, 2)
            .Car(7, 1, 12, 5, 5)
            .Person(4, 13f, 13f, 2);

        [Test]
        public void PicksThePersonBeforeTheCarBeforeTheUnit()
        {
            var lupa = Pick(Crowded(), 13.2f, 2, true);
            Assert.AreEqual((PickKind.Person, "p4"), (lupa.Kind, lupa.Id));

            var topadora = Pick(Crowded(), 13.2f, 2, false);
            Assert.AreEqual((PickKind.Car, "s7", 0), (topadora.Kind, topadora.Id, topadora.CarIndex));

            var noCar = Crowded();
            noCar.Cars.RemoveAt(0);
            Assert.AreEqual((PickKind.Unit, "u1"), (Pick(noCar, 13.2f, 2, false).Kind, Pick(noCar, 13.2f, 2, false).Id));
        }

        [Test]
        public void PicksAPersonOnlyForTheLupa()
        {
            var tower = new UiTestTower().Row(2, 0, new string('f', 40)).Person(4, 13f, 13f, 2);
            Assert.AreEqual(PickKind.Person, Pick(tower, 13f, 2, true).Kind);
            Assert.AreEqual(PickKind.Floor, Pick(tower, 13f, 2, false).Kind);
        }

        [Test]
        public void PicksAPersonWithinTheTwelveArtPixelFrameAtTheInterpolatedFeet()
        {
            var still = new UiTestTower().Person(4, 13f, 13f, 2);
            // The frame is 12 art pixels, one column, wide and its left edge is rounded to an art pixel: 12.5 to 13.5 for feet at 13.
            Assert.AreEqual(PickKind.Person, Pick(still, 12.55f, 2, true).Kind);
            Assert.AreEqual(PickKind.Person, Pick(still, 13.45f, 2, true).Kind);
            Assert.AreEqual(PickKind.None, Pick(still, 12.4f, 2, true).Kind);
            Assert.AreEqual(PickKind.None, Pick(still, 13.6f, 2, true).Kind);
            Assert.AreEqual(PickKind.None, Pick(still, 13f, 3, true).Kind);

            // Feet at 13.3 are 159.6 art pixels: the left edge rounds to 154 (12.83), the right is 166 (13.83).
            var offGrid = new UiTestTower().Person(5, 13.3f, 13.3f, 2);
            Assert.AreEqual(PickKind.None, Pick(offGrid, 12.8f, 2, true).Kind);
            Assert.AreEqual(PickKind.Person, Pick(offGrid, 12.85f, 2, true).Kind);
            Assert.AreEqual(PickKind.Person, Pick(offGrid, 13.8f, 2, true).Kind);
            Assert.AreEqual(PickKind.None, Pick(offGrid, 13.85f, 2, true).Kind);

            // Walking from 10 to 20 over the people span 100 to 106: halfway at step 103.
            var walking = new UiTestTower().Person(9, 10f, 20f, 2);
            Assert.AreEqual(PickKind.Person, Pick(walking, 15f, 2, true, 103).Kind);
            Assert.AreEqual(PickKind.None, Pick(walking, 15f, 2, true, 100).Kind);
            Assert.AreEqual(PickKind.Person, Pick(walking, 10f, 2, true, 100).Kind);
        }

        [Test]
        public void SkipsRidersAndPeopleInsideAUnit()
        {
            var tower = new UiTestTower().Person(1, 13f, 13f, 2, mode: PeopleViews.ModeRide).Person(2, 13f, 13f, 2, mode: PeopleViews.ModeInside);
            Assert.AreEqual(PickKind.None, Pick(tower, 13f, 2, true).Kind);
        }

        [Test]
        public void PicksTheNearestOfTwoOverlappingPeople()
        {
            var tower = new UiTestTower().Person(1, 13f, 13f, 2).Person(2, 13.5f, 13.5f, 2);
            Assert.AreEqual("p2", Pick(tower, 13.4f, 2, true).Id);
            Assert.AreEqual("p1", Pick(tower, 13.1f, 2, true).Id);
        }

        [Test]
        public void PicksRuinsBeforeATransport()
        {
            var tower = new UiTestTower().Row(2, 0, "ffffrrffff").Row(3, 0, "ffffffffff").Transport("t1", "stairs", 3, 2);
            var ruins = Pick(tower, 4.5f, 2, false);
            Assert.AreEqual((PickKind.Ruins, 4, 2), (ruins.Kind, ruins.X, ruins.Level));
            Assert.AreEqual((PickKind.Transport, "t1"), (Pick(tower, 3.5f, 2, false).Kind, Pick(tower, 3.5f, 2, false).Id));
        }

        [Test]
        public void PicksAShaftOnlyOnItsBaseOrTopLevel()
        {
            var tower = new UiTestTower().Row(3, 0, new string('f', 40)).Shaft("s1", "standard", 20, 1, 5);
            Assert.AreEqual((PickKind.Shaft, "s1"), (Pick(tower, 21, 1, false).Kind, Pick(tower, 21, 1, false).Id));
            Assert.AreEqual(PickKind.Shaft, Pick(tower, 23.9f, 5, false).Kind);
            Assert.AreEqual(PickKind.None, Pick(tower, 21, 3, false).Kind, "nothing in the middle, not even the floor behind");
            Assert.AreEqual(PickKind.Floor, Pick(tower, 24, 3, false).Kind);
        }

        [Test]
        public void TheLupaOpensAShaftFromAnyOfItsLevelsAndItsPitAndMachineRoom()
        {
            var tower = new UiTestTower().Shaft("s1", "standard", 20, 2, 5);
            Assert.AreEqual(PickKind.Shaft, Pick(tower, 21, 3, true).Kind);
            Assert.AreEqual(PickKind.Shaft, Pick(tower, 21, 1, true).Kind);
            Assert.AreEqual(PickKind.Shaft, Pick(tower, 21, 6, true).Kind);
            Assert.AreEqual(PickKind.None, Pick(tower, 21, 7, true).Kind);
        }

        [Test]
        public void TheLupaNamesALobbyByItsBaseLevelAndFirstColumn()
        {
            var tower = new UiTestTower().Row(1, 3, "llllll").Row(2, 3, "llllll");
            tower.MainLobbyHeight = 2;
            var lobby = Pick(tower, 6, 2, true);
            Assert.AreEqual((PickKind.Lobby, "l1x3"), (lobby.Kind, lobby.Id));
            Assert.AreEqual(PickKind.Lobby, Pick(tower, 6, 2, false).Kind);
        }

        [Test]
        public void TheLupaPicksNothingOnABareFloor()
        {
            var tower = new UiTestTower().Row(2, 0, new string('f', 40));
            Assert.AreEqual(PickKind.None, Pick(tower, 6, 2, true).Kind);
        }
    }
}
