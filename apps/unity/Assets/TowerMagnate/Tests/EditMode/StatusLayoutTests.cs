using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>When the top bar's window buttons move into the Menú (statusLayout.ts) and when the overlay selector shows digits.</summary>
    public sealed class StatusLayoutTests
    {
        const float Fixed = 700f;
        const float Windows = 110f;

        // The panel width in UI pixels at scale 1.5.
        const float Width1280 = 1280f / 1.5f;
        const float Width1600 = 1600f / 1.5f;
        const float Width1920 = 1920f / 1.5f;

        [Test]
        public void KeepsTheWindowButtonsOnTheBarWhenEverythingFits()
        {
            Assert.IsTrue(StatusLayout.Fits(810f, Fixed, Windows));
            Assert.IsTrue(StatusLayout.Fits(2000f, Fixed, Windows));
        }

        [Test]
        public void MovesTheWindowButtonsIntoTheMenuWhenItDoesNot()
        {
            Assert.IsFalse(StatusLayout.Fits(809f, Fixed, Windows));
            Assert.IsFalse(StatusLayout.Fits(100f, Fixed, Windows));
        }

        [Test]
        public void ButtonsMoveIntoTheMenuAt1280()
        {
            Assert.IsFalse(StatusLayout.WindowButtonsFit(Width1280, StatusLayout.BaseBlockCount));
        }

        [Test]
        public void ButtonsFitAt1600()
        {
            Assert.IsTrue(StatusLayout.WindowButtonsFit(Width1600, StatusLayout.BaseBlockCount));
            Assert.IsTrue(StatusLayout.WindowButtonsFit(Width1920, StatusLayout.BaseBlockCount));
        }

        [Test]
        public void AnExtraBlockMovesTheButtonsAt1600()
        {
            // The save-failing or offline block takes room the buttons had.
            Assert.IsFalse(StatusLayout.WindowButtonsFit(Width1600, StatusLayout.BaseBlockCount + 1));
            Assert.IsTrue(StatusLayout.WindowButtonsFit(Width1920, StatusLayout.BaseBlockCount + 2));
        }

        [Test]
        public void OverlayNamesGiveWayAfterTheWindowButtons()
        {
            Assert.IsFalse(StatusLayout.OverlayNamesFit(Width1280));
            Assert.IsTrue(StatusLayout.OverlayNamesFit(Width1600));
            Assert.IsTrue(StatusLayout.OverlayNamesFit(Width1920));
            // Wherever the buttons fit, the names fit too: the buttons go first.
            for (var width = 800f; width <= 2000f; width += 1f)
            {
                if (StatusLayout.WindowButtonsFit(width, StatusLayout.BaseBlockCount)) Assert.IsTrue(StatusLayout.OverlayNamesFit(width), "width " + width);
            }
        }

        // Measured in Task 22 (OverlayPlayTests): the six base blocks of every-unit, the selector with its names.
        const float MeasuredBlocks = 573.3f;
        const float MeasuredNames = 259.3f;

        [Test]
        public void SelectorWidthsCoverTheMeasuredOnes()
        {
            Assert.GreaterOrEqual(StatusLayout.OverlayNamesWidth, MeasuredNames);
            Assert.Less(StatusLayout.OverlayNamesWidth - MeasuredNames, 1f, "no more than a pixel over");
            Assert.GreaterOrEqual(StatusLayout.OverlayDigitsWidth, 112.7f);
            Assert.GreaterOrEqual(StatusLayout.NominalBlocks(StatusLayout.BaseBlockCount), MeasuredBlocks);
        }

        [Test]
        public void OverlayNamesShowOnlyWhenTheyTrulyFit()
        {
            // Insets 8 + blocks + gap 6 + names 260 + inset 8: the boundary is at 855.3 UI pixels.
            var boundary = 2f * StatusLayout.Inset + MeasuredBlocks + StatusLayout.Gap + StatusLayout.OverlayNamesWidth;
            Assert.AreEqual(855.3f, boundary, 0.001f);
            Assert.IsTrue(StatusLayout.OverlayNamesFitBlocks(boundary, MeasuredBlocks));
            Assert.IsFalse(StatusLayout.OverlayNamesFitBlocks(boundary - 0.1f, MeasuredBlocks));
            // 1280 x 720 is 853.3 UI pixels: the real names need 838.6 + 16, so the digits show.
            Assert.IsFalse(StatusLayout.OverlayNamesFitBlocks(Width1280, MeasuredBlocks));
            // A wider money block (about 50 more) needs a wider screen before the names come back.
            Assert.IsFalse(StatusLayout.OverlayNamesFitBlocks(boundary + 49f, MeasuredBlocks + 50f));
            Assert.IsTrue(StatusLayout.OverlayNamesFitBlocks(boundary + 50f, MeasuredBlocks + 50f));
        }

        [Test]
        public void WindowButtonsFollowTheMeasuredBlocksAt1600To1660()
        {
            // Window widths 1600 to 1660 at scale 1.5: 1066.7 to 1106.7 UI pixels.
            for (var pixels = 1600; pixels <= 1660; pixels += 10)
            {
                var width = pixels / 1.5f;
                Assert.IsTrue(StatusLayout.WindowButtonsFitBlocks(width, MeasuredBlocks), pixels + " with the measured blocks");
                Assert.IsTrue(StatusLayout.OverlayNamesFitBlocks(width, MeasuredBlocks), pixels + " names");
            }
            // Blocks 50 wider than measured push the buttons into the Menú at 1600 but not at 1660.
            Assert.IsFalse(StatusLayout.WindowButtonsFitBlocks(Width1600, MeasuredBlocks + 50f));
            Assert.IsTrue(StatusLayout.WindowButtonsFitBlocks(1660f / 1.5f, MeasuredBlocks + 50f));
            // The boundary of the buttons: blocks + 6 + 260 + 190 + 16.
            var boundary = MeasuredBlocks + StatusLayout.Gap + StatusLayout.OverlayNamesWidth + StatusLayout.WindowsWidth + 2f * StatusLayout.Inset;
            Assert.IsTrue(StatusLayout.WindowButtonsFitBlocks(boundary, MeasuredBlocks));
            Assert.IsFalse(StatusLayout.WindowButtonsFitBlocks(boundary - 0.1f, MeasuredBlocks));
            Assert.IsTrue(StatusLayout.WindowButtonsFitBlocks(Width1920, MeasuredBlocks));
        }
    }
}
