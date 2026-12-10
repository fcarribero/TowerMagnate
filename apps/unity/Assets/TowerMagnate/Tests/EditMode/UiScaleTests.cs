using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The UI scale of the spec's "Scaling" section.</summary>
    public sealed class UiScaleTests
    {
        /// <summary>UiScale.BaseFactor: the drawn scale is 0.6 of the rounded one.</summary>
        const float Base = 0.6f;

        // Screen width, height, the scale at size 1.0 and the UI pixels (W x H) of the scaling table.
        [TestCase(1280, 720, 1.5f, 853, 480)]
        [TestCase(1366, 768, 1.5f, 911, 512)]
        [TestCase(1920, 1080, 1.5f, 1280, 720)]
        [TestCase(2560, 1440, 2.0f, 1280, 720)]
        [TestCase(3440, 1440, 2.0f, 1720, 720)]
        [TestCase(3840, 2160, 3.0f, 1280, 720)]
        public void ScalingTableRow(int width, int height, float scale, int uiWidth, int uiHeight)
        {
            Assert.AreEqual(scale, UiScale.Auto(height));
            Assert.AreEqual(scale * Base, UiScale.Compute(height, 1.0f), 1e-5f);
            Assert.AreEqual(uiWidth, UiScale.UiPixels(width, scale));
            Assert.AreEqual(uiHeight, UiScale.UiPixels(height, scale));
        }

        [Test]
        public void TowerViewHeightFollowsTheBottomChrome()
        {
            // The screen height less the bottom dock and the status bar, 154 UI pixels.
            Assert.AreEqual(489f, 720 - UiScale.BottomChromeUi * 1.5f, 0.5f);
            Assert.AreEqual(1132f, 1440 - UiScale.BottomChromeUi * 2.0f);
            Assert.AreEqual(1698f, 2160 - UiScale.BottomChromeUi * 3.0f);
        }

        [Test]
        public void SizeSettingSteps()
        {
            Assert.AreEqual(2.5f * Base, UiScale.Compute(2160, 0.85f), 1e-5f);
            Assert.AreEqual(1.5f * Base, UiScale.Compute(720, 0.85f), 1e-5f);
            Assert.AreEqual(4.0f * Base, UiScale.Compute(2160, 1.3f), 1e-5f);
            Assert.AreEqual(3.5f * Base, UiScale.Compute(2160, 1.15f), 1e-5f);
            CollectionAssert.AreEqual(new[] { 0.85f, 1.0f, 1.15f, 1.3f }, UiScale.SizeSettings);
        }

        // Heights where autoScale x size / 0.5 lands on a .5 midpoint, which rounds up as in JavaScript.
        // 1.0 never does (autoScale x 2 is whole); 0.85 and 1.15 do only above the 4.5 clamp.
        [TestCase(1620, 1.3f, 3.5f)]
        [TestCase(1800, 1.3f, 3.5f)]
        [TestCase(1979, 1.3f, 3.5f)]
        [TestCase(3600, 0.85f, 4.5f)]
        [TestCase(3600, 1.15f, 4.5f)]
        [TestCase(1620, 1.0f, 2.5f)]
        public void EverySizeStepRoundsHalvesUp(int height, float size, float scale)
        {
            Assert.AreEqual(scale * Base, UiScale.Compute(height, size), 1e-5f);
        }

        [Test]
        public void RoundedScaleStaysBetweenOneAndAHalfAndFourAndAHalf()
        {
            Assert.AreEqual(1.5f * Base, UiScale.Compute(480, 0.85f), 1e-5f);
            Assert.AreEqual(4.5f * Base, UiScale.Compute(4320, 1.3f), 1e-5f);
        }

        [Test]
        public void HalfScaleFlag()
        {
            Assert.IsTrue(UiScale.IsHalf(1.5f));
            Assert.IsTrue(UiScale.IsHalf(2.5f));
            Assert.IsFalse(UiScale.IsHalf(2.0f));
            Assert.IsFalse(UiScale.IsHalf(3.0f));
        }

        [Test]
        public void TooSmallBelow1280x720()
        {
            Assert.IsFalse(UiScale.TooSmall(1280, 720));
            Assert.IsTrue(UiScale.TooSmall(1279, 720));
            Assert.IsTrue(UiScale.TooSmall(1280, 719));
            Assert.IsTrue(UiScale.TooSmall(640, 480));
            Assert.IsFalse(UiScale.TooSmall(3840, 2160));
        }

        [Test]
        public void HalfwayRoundsAwayFromZero()
        {
            // 1.5 x 1620 / 1080 / 0.5 is 4.5, which rounds to 5 as JavaScript's Math.round does.
            Assert.AreEqual(2.5f, UiScale.Auto(1620));
            Assert.AreEqual(2.5f * Base, UiScale.Compute(1620, 1.0f), 1e-5f);
        }

        // The person window's portrait: floor(2 x uiScale + 0.5) screen pixels per art pixel, 2/3 of the 8 px art's 3.
        [TestCase(1.5f, 3)]
        [TestCase(2.0f, 4)]
        [TestCase(3.0f, 6)]
        public void PortraitFactorAtEachScale(float scale, int factor)
        {
            Assert.AreEqual(factor, UiScale.PortraitFactor(scale));
        }

        // The people rows: max(1, floor(8/9 x uiScale + 0.5)), 2/3 of the 8 px art's 4/3.
        [TestCase(1.5f, 1)]
        [TestCase(2.0f, 2)]
        [TestCase(3.0f, 3)]
        public void RowFactorAtEachScale(float scale, int factor)
        {
            Assert.AreEqual(factor, UiScale.RowFactor(scale));
        }
    }
}
