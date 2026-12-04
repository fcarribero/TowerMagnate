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

        static void AssertRect(MarkerQuad quad, float x0, float y0, float x1, float y1)
        {
            Assert.AreEqual(x0, quad.Min.X, 1e-4f, "min x");
            Assert.AreEqual(y0, quad.Min.Y, 1e-4f, "min y");
            Assert.AreEqual(x1, quad.Max.X, 1e-4f, "max x");
            Assert.AreEqual(y1, quad.Max.Y, 1e-4f, "max y");
            Assert.AreEqual(MarkerBuilder.Z, quad.Min.Z);
            Assert.AreEqual(MarkerBuilder.Z, quad.Max.Z);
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
            Assert.AreEqual(1f, outline.Outline, "one art pixel");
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
                Assert.AreEqual(1f, outline.Outline);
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
            Assert.AreEqual(1f, quads[0].Outline);

            Assert.AreEqual(1, MarkerBuilder.InspectHover(new CellRect(104, 2, 9, 2), quads, 1, out _));
            AssertRect(quads[1], 104f, 4f, 113f, 12f);
            Assert.AreEqual(MarkerBuilder.White, quads[1].Color);
        }
    }
}
