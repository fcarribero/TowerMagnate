using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class MarkerBuilderTests
    {
        static BuildInput OfficeInput(string? error)
        {
            var input = new BuildInput("office", _ => error, () => 1);
            input.Move(new CellPoint(104.5f, 11));
            return input;
        }

        static void AssertRect(MarkerQuad quad, float x0, float y0, float x1, float y1, float z = MarkerBuilder.Z)
        {
            Assert.AreEqual(x0, quad.Min.X, 1e-4f, "min x");
            Assert.AreEqual(y0, quad.Min.Y, 1e-4f, "min y");
            Assert.AreEqual(x1, quad.Max.X, 1e-4f, "max x");
            Assert.AreEqual(y1, quad.Max.Y, 1e-4f, "max y");
            Assert.AreEqual(z, quad.Min.Z);
            Assert.AreEqual(z, quad.Max.Z);
        }

        [Test]
        public void EachSlotOfAZoneInItsOwnColor()
        {
            var input = new BuildInput("office", command => ((BuildUnitCommand)command).X == 113 ? ErrorCodes.CellOccupied : null, () => 1);
            input.Press(new CellPoint(104.5f, 11));
            input.Move(new CellPoint(114f, 11));
            var quads = new MarkerQuad[8];
            var count = MarkerBuilder.Ghost(input.Preview, quads, 0, out var truncated);

            Assert.AreEqual(4, count, "a fill and an outline per slot");
            Assert.IsFalse(truncated);
            AssertRect(quads[0], 104f, 40f, 113f, 44f);
            AssertRect(quads[2], 113f, 40f, 122f, 44f);
            Assert.AreEqual(MarkerBuilder.Leaf, quads[1].Color);
            Assert.AreEqual(MarkerBuilder.ClothRed, quads[3].Color);
        }

        [Test]
        public void GreenGhostForAnOkOffice()
        {
            var input = OfficeInput(null);
            var quads = new MarkerQuad[8];
            var count = MarkerBuilder.Ghost(input.Preview, quads, 0, out var truncated);

            Assert.AreEqual(2, count, "a fill and an outline");
            Assert.IsFalse(truncated);
            // Level 11 is dense row 20: y 40 to 44. An office is 9 columns wide.
            var fill = quads[0];
            var outline = quads[1];
            AssertRect(fill, 104f, 40f, 113f, 44f);
            AssertRect(outline, 104f, 40f, 113f, 44f);
            Assert.AreEqual(0f, fill.Outline, "the fill");
            Assert.AreEqual(2f, outline.Outline, "two art pixels");
            Assert.AreEqual(MarkerBuilder.Leaf, outline.Color);
            Assert.AreEqual(MarkerBuilder.Leaf & 0x00FFFFFFu, fill.Color & 0x00FFFFFFu, "the fill is leaf too");
            Assert.Less(fill.Color >> 24, 255u, "the fill is translucent");
        }

        [Test]
        public void RedGhostForABlockedCell()
        {
            var input = OfficeInput(ErrorCodes.CellOccupied);
            var quads = new MarkerQuad[8];
            var count = MarkerBuilder.Ghost(input.Preview, quads, 0, out _);

            Assert.AreEqual(2, count);
            Assert.AreEqual(MarkerBuilder.ClothRed, quads[1].Color);
            Assert.AreEqual(MarkerBuilder.ClothRed & 0x00FFFFFFu, quads[0].Color & 0x00FFFFFFu);
        }

        [Test]
        public void NothingForAHiddenGhost()
        {
            var input = new BuildInput("office", _ => null, () => 1);
            var quads = new MarkerQuad[8];
            Assert.AreEqual(0, MarkerBuilder.Ghost(input.Preview, quads, 0, out var truncated));
            Assert.IsFalse(truncated);
        }

        [Test]
        public void StairsGhostSpansTwoLevels()
        {
            var input = new BuildInput("stairs", _ => null, () => 1);
            input.Move(new CellPoint(20f, 3));
            var quads = new MarkerQuad[8];
            var count = MarkerBuilder.Ghost(input.Preview, quads, 0, out _);

            Assert.AreEqual(2, count);
            // Level 3 is dense row 12 (y 8 to 12); the frame goes on up to the top of level 4.
            Assert.AreEqual(8f, quads[0].Min.Y, 1e-4f);
            Assert.AreEqual(16f, quads[0].Max.Y, 1e-4f);
            Assert.AreEqual(16f, quads[1].Max.Y, 1e-4f);
        }

        [Test]
        public void ShaftGhostCrossesFromTheBasementToLevelOne()
        {
            var input = new BuildInput("standard-elevator", _ => null, () => 1);
            input.Press(new CellPoint(50f, -1));
            input.Move(new CellPoint(50f, 2));
            var quads = new MarkerQuad[8];
            MarkerBuilder.Ghost(input.Preview, quads, 0, out _);

            // Level -1 is row 9 (y -4) and level 2 row 11 (top y 8): three rows, level 0 does not exist.
            Assert.AreEqual(-4f, quads[0].Min.Y, 1e-4f);
            Assert.AreEqual(8f, quads[0].Max.Y, 1e-4f);
        }

        [Test]
        public void DemolishRunOutlinesEachCell()
        {
            var preview = new DemolishPreview { Run = RunKind.Floor };
            preview.List.Add(new CellRect(10, 2, 3, 1));
            var quads = new MarkerQuad[16];
            var count = MarkerBuilder.Demolish(preview, quads, 0, out var truncated);

            Assert.AreEqual(4, count, "one fill for the run and an outline per cell");
            Assert.IsFalse(truncated);
            AssertRect(quads[0], 10f, 4f, 13f, 8f);
            Assert.AreEqual(0f, quads[0].Outline);
            for (var cell = 0; cell < 3; cell++)
            {
                var outline = quads[1 + cell];
                AssertRect(outline, 10f + cell, 4f, 11f + cell, 8f);
                Assert.AreEqual(2f, outline.Outline);
                Assert.AreEqual(MarkerBuilder.ClothRed, outline.Color);
            }
        }

        [Test]
        public void DemolishUnitIsOneFrame()
        {
            var preview = new DemolishPreview();
            preview.List.Add(new CellRect(104, 5, 9, 1));
            preview.List.Add(new CellRect(113, 5, 9, 1));
            var quads = new MarkerQuad[16];
            var count = MarkerBuilder.Demolish(preview, quads, 0, out _);

            Assert.AreEqual(4, count, "a fill and an outline for each swept unit");
            AssertRect(quads[1], 104f, 16f, 113f, 20f);
            AssertRect(quads[3], 113f, 16f, 122f, 20f);
        }

        [Test]
        public void CapacityIsNeverExceeded()
        {
            var preview = new DemolishPreview { Run = RunKind.Floor };
            preview.List.Add(new CellRect(0, 2, 600, 1));
            var quads = new MarkerQuad[512];
            var count = MarkerBuilder.Demolish(preview, quads, 0, out var truncated);

            Assert.AreEqual(512, count);
            Assert.IsTrue(truncated);
        }

        [Test]
        public void WritesAfterTheStartAndStopsAtTheEnd()
        {
            var input = OfficeInput(null);
            var quads = new MarkerQuad[3];
            var count = MarkerBuilder.Ghost(input.Preview, quads, 2, out var truncated);

            Assert.AreEqual(1, count, "only the fill fits");
            Assert.IsTrue(truncated);
            Assert.AreEqual(104f, quads[2].Min.X);
        }

        [Test]
        public void HoverAndInspectFramesAreWhiteOutlines()
        {
            var quads = new MarkerQuad[4];
            Assert.AreEqual(1, MarkerBuilder.Hover(new CellPoint(30.7f, 1), 4, quads, 0, out _));
            AssertRect(quads[0], 30f, 0f, 34f, 4f);
            Assert.AreEqual(MarkerBuilder.White, quads[0].Color);
            Assert.AreEqual(2f, quads[0].Outline);

            Assert.AreEqual(1, MarkerBuilder.InspectHover(new CellRect(104, 2, 9, 2), quads, 1, out _));
            AssertRect(quads[1], 104f, 4f, 113f, 12f);
            Assert.AreEqual(MarkerBuilder.White, quads[1].Color);
        }

        [TestCase(0.0, 0)]
        [TestCase(300.0, 2)]
        [TestCase(450.0, 3)]
        [TestCase(600.0, 2)]
        [TestCase(900.0, 0)]
        [TestCase(1350.0, 3)]
        public void SelectionArrowBobsThreePixelsOver900Ms(double timeMs, int bob)
        {
            const float pixel = WorldMap.ArtPixel;
            var head = new Vec3(20.5f, 30f, 0f);
            var quads = new MarkerQuad[16];
            var count = MarkerBuilder.Selection(new PersonInspection(), head, timeMs, quads, 0, out var truncated);

            Assert.AreEqual(MarkerBuilder.ArrowQuads, count, "no path, only the arrow");
            Assert.IsFalse(truncated);
            Assert.AreEqual(bob, MarkerBuilder.BobOffset(timeMs));
            // The tip is 3 art pixels over the head plus the bob; the arrow's lowest row is 2 pixels over the tip.
            var tip = head.Y + (MarkerBuilder.ArrowGapPixels + bob) * pixel;
            var bottom = float.MaxValue;
            var top = float.MinValue;
            for (var index = 0; index < count; index++)
            {
                bottom = System.Math.Min(bottom, quads[index].Min.Y);
                top = System.Math.Max(top, quads[index].Max.Y);
                Assert.AreEqual(0f, quads[index].Outline, "the arrow is filled pixels");
                Assert.AreEqual(MarkerBuilder.ArrowZ, quads[index].Min.Z, "in front of the person marks");
            }
            Assert.AreEqual(tip + 2 * pixel, bottom, 1e-4f);
            Assert.AreEqual(tip + 14 * pixel, top, 1e-4f, "14 pixels over the tip");
            // The lowest row, four pixels wide, centred on the head.
            AssertRect(quads[4], 20.5f - 2 * pixel, tip + 2 * pixel, 20.5f + 2 * pixel, tip + 3 * pixel, MarkerBuilder.ArrowZ);
            Assert.AreEqual(MarkerBuilder.ArrowEdge, quads[0].Color, "the dark edge first");
            Assert.AreEqual(MarkerBuilder.ArrowGreen, quads[count - 1].Color, "the green body over it");
            // The widest edge rows, 12 pixels, 6 to 8 pixels over the tip.
            AssertRect(quads[1], 20.5f - 6 * pixel, tip + 6 * pixel, 20.5f + 6 * pixel, tip + 8 * pixel, MarkerBuilder.ArrowZ);
        }

        [Test]
        public void SelectionArrowSnapsToArtPixels()
        {
            var quads = new MarkerQuad[16];
            MarkerBuilder.Selection(new PersonInspection(), new Vec3(20.54f, 30.01f, 0f), 0, quads, 0, out _);
            // x 20.54 is 246.48 art pixels: the tip goes to 246 (20.5); y 30.01 to 360 (30), the tip 3 pixels over it.
            AssertRect(quads[4], 20.5f - 2f / 12f, 30.25f + 2f / 12f, 20.5f + 2f / 12f, 30.5f, MarkerBuilder.ArrowZ);
        }

        [Test]
        public void PathFollowsTheInspectionPath()
        {
            const float half = MarkerBuilder.PathLinePixels * WorldMap.ArtPixel / 2;
            var view = new PersonInspection();
            view.Path.Add((10, 1));
            view.Path.Add((14, 1));
            view.Path.Add((14, 5));
            view.Path.Add((18, 6));
            var head = new Vec3(20.5f, 3.5f, 0f);
            var quads = new MarkerQuad[32];
            var count = MarkerBuilder.Selection(view, head, 0, quads, 3, out var truncated);

            Assert.AreEqual(3 + MarkerBuilder.ArrowQuads, count, "three legs and the arrow");
            Assert.IsFalse(truncated);
            // The first point is where the person stood when the trip was planned: the line starts at
            // the head's x instead, on the path row of that level, a quarter floor over the feet (y 1.5 on level 1).
            AssertRect(quads[3], 14.5f - half, 1.5f - half, 20.5f + half, 1.5f + half);
            // Up the shaft at column 14 to level 5 (y 17.5).
            AssertRect(quads[4], 14.5f - half, 1.5f - half, 14.5f + half, 17.5f + half);
            // A flight: a line two pixels wide from the foot to the exit on level 6.
            var flight = quads[5];
            Assert.AreEqual(-MarkerBuilder.PathLinePixels, flight.Outline, "a line, not a fill");
            AssertRect(flight, 14.5f, 17.5f, 18.5f, 21.5f);
            for (var index = 3; index < 6; index++) Assert.AreEqual(MarkerBuilder.PathYellow, quads[index].Color);
            Assert.AreEqual(230u, MarkerBuilder.PathYellow >> 24, "alpha 0.9");
            // The arrow after the path, so it is drawn over it.
            Assert.AreEqual(MarkerBuilder.ArrowEdge, quads[6].Color);
        }

        [Test]
        public void SelectionStopsAtTheEnd()
        {
            var view = new PersonInspection();
            for (var index = 0; index < PersonInspection.MaxPathCells; index++) view.Path.Add((index % 2 == 0 ? 10 : 30, 1 + index));
            var quads = new MarkerQuad[40];
            var count = MarkerBuilder.Selection(view, new Vec3(10.5f, 8f, 0f), 0, quads, 0, out var truncated);
            Assert.AreEqual(40, count);
            Assert.IsTrue(truncated);
        }
    }
}
