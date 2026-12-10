using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ArtScaleTests
    {
        [Test]
        public void ScalePxRoundsHalfUp()
        {
            Assert.AreEqual(11, ArtScale.ScalePx(7), "10.5 rounds up");
            Assert.AreEqual(5, ArtScale.ScalePx(3), "4.5 rounds up");
            Assert.AreEqual(2, ArtScale.ScalePx(1), "1.5 rounds up");
            Assert.AreEqual(12, ArtScale.ScalePx(8), "a tile");
            Assert.AreEqual(48, ArtScale.ScalePx(32), "a floor");
            Assert.AreEqual(0, ArtScale.ScalePx(0));
        }
    }
}
