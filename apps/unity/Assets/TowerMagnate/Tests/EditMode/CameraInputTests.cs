using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class CameraInputTests
    {
        // At zoom 2 on 1080 px one screen pixel is 1/16 unit.
        const float UnitsPerPixelAtZoomTwo = 1f / 16f;

        [Test]
        public void OneNotchScrolls100PixelsVertically()
        {
            var up = CameraInput.WheelMove(1f, 0f, false, UnitsPerPixelAtZoomTwo);
            Assert.AreEqual(0f, up.X);
            Assert.AreEqual(100f / 16f, up.Y, 1e-5f);
            var down = CameraInput.WheelMove(-1f, 0f, false, UnitsPerPixelAtZoomTwo);
            Assert.AreEqual(-100f / 16f, down.Y, 1e-5f);
        }

        [Test]
        public void ShiftWheelDownMovesTheViewRight()
        {
            var down = CameraInput.WheelMove(-1f, 0f, true, UnitsPerPixelAtZoomTwo);
            Assert.AreEqual(100f / 16f, down.X, 1e-5f);
            Assert.AreEqual(0f, down.Y);
            Assert.Less(CameraInput.WheelMove(1f, 0f, true, UnitsPerPixelAtZoomTwo).X, 0f);
        }
    }
}
