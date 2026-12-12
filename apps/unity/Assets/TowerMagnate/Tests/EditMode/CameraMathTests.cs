using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class CameraMathTests
    {
        const float Fov = CameraMath.DefaultFovDegrees;

        [Test]
        public void ZoomStepsAreQuarters()
        {
            Assert.AreEqual(2.25f, CameraMath.StepFrom(2f, 1));
            Assert.AreEqual(1.75f, CameraMath.StepFrom(2f, -1));
            Assert.AreEqual(1f, CameraMath.StepFrom(1f, -1), "held at the first stop");
            Assert.AreEqual(4f, CameraMath.StepFrom(4f, 1), "held at the last stop");
            Assert.AreEqual(3.75f, CameraMath.StepFrom(8f, -1), "a close-up steps out from the last stop");
            Assert.AreEqual(2.5f, CameraMath.StepFrom(2.3f, 1), "from between stops, from the nearest");
        }

        [Test]
        public void DistanceAtZoomOneIs512Point7On1080()
        {
            Assert.AreEqual(512.71f, CameraMath.DistanceForZoom(1080f, 1f, Fov), 0.1f);
        }

        [Test]
        public void ZoomTwoHalvesTheDistance()
        {
            var one = CameraMath.DistanceForZoom(1080f, 1f, Fov);
            Assert.AreEqual(one / 2f, CameraMath.DistanceForZoom(1080f, 2f, Fov), 0.001f);
            Assert.AreEqual(256.36f, CameraMath.DistanceForZoom(1080f, 2f, Fov), 0.05f);
        }

        [Test]
        public void ClampKeepsTheViewInsideTheMargins()
        {
            var visible = new Vec2(100f, 60f);
            var low = CameraMath.ClampCenter(new Vec2(-1000f, -1000f), visible, 0f);
            Assert.AreEqual(-40f + 50f, low.X, 0.001f);
            Assert.AreEqual(-44f + 30f, low.Y, 0.001f);
            var high = CameraMath.ClampCenter(new Vec2(1000f, 1000f), visible, 0f);
            Assert.AreEqual(415f - 50f, high.X, 0.001f);
            Assert.AreEqual(452f - 30f, high.Y, 0.001f);
            var inside = CameraMath.ClampCenter(new Vec2(200f, 100f), visible, 0f);
            Assert.AreEqual(200f, inside.X);
            Assert.AreEqual(100f, inside.Y);
            var inset = CameraMath.ClampCenter(new Vec2(200f, -1000f), visible, 10f);
            Assert.AreEqual(-44f - 10f + 30f, inset.Y, 0.001f);
        }

        [Test]
        public void WideViewCentresTheTower()
        {
            var wide = CameraMath.ClampCenter(new Vec2(0f, 100f), new Vec2(600f, 60f), 0f);
            Assert.AreEqual(187.5f, wide.X, 0.001f);
            var tall = CameraMath.ClampCenter(new Vec2(100f, 0f), new Vec2(60f, 600f), 0f);
            Assert.AreEqual(204f, tall.Y, 0.001f);
        }

        [Test]
        public void ZoomAroundKeepsTheAnchorFixed()
        {
            var center = new Vec2(120f, 30f);
            var anchor = new Vec2(150f, 45f);
            const float from = 600f;
            const float to = 300f;
            var next = CameraMath.ZoomAround(center, anchor, from, to);
            // The anchor's offset from the centre, as a share of the view height, must not change.
            Assert.AreEqual((anchor.X - center.X) / from, (anchor.X - next.X) / to, 1e-6f);
            Assert.AreEqual((anchor.Y - center.Y) / from, (anchor.Y - next.Y) / to, 1e-6f);
            var same = CameraMath.ZoomAround(center, center, from, to);
            Assert.AreEqual(center.X, same.X, 1e-6f);
            Assert.AreEqual(center.Y, same.Y, 1e-6f);
        }

        [Test]
        public void StartShowsTwoBasementFloors()
        {
            var visible = new Vec2(240f, 135f);
            var start = CameraMath.StartCenter(visible);
            Assert.AreEqual(187.5f, start.X, 0.001f);
            Assert.AreEqual(WorldMap.FloorY(-2) - 0.5f, start.Y - visible.Y / 2f, 0.001f);
            Assert.Less(start.Y - visible.Y / 2f, WorldMap.FloorY(-2));
            Assert.Greater(start.Y - visible.Y / 2f, WorldMap.FloorY(-3));
        }

        [Test]
        public void ClipPlanes()
        {
            var (near, far) = CameraMath.ClipPlanes(386f);
            Assert.AreEqual(326f, near, 0.001f);
            Assert.AreEqual(4386f, far, 0.001f);
            Assert.AreEqual(0.3f, CameraMath.ClipPlanes(20f).near, 0.0001f);
        }
    }
}
