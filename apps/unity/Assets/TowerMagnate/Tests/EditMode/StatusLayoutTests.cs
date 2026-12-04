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
    }
}
