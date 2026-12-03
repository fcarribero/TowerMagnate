using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class TowerCameraTests
    {
        GameObject? holder;

        [TearDown]
        public void TearDown()
        {
            if (holder != null) Object.DestroyImmediate(holder);
            holder = null;
        }

        TowerCamera Make()
        {
            holder = new GameObject("TestCamera");
            holder.AddComponent<Camera>();
            return holder.AddComponent<TowerCamera>();
        }

        [Test]
        public void DefaultZoomIsTwo()
        {
            var cam = Make();
            Assert.AreEqual(2f, cam.Zoom, 0.001f);
            Assert.AreEqual(CameraMath.DistanceForZoom(Screen.height, 2f, cam.FovDegrees), cam.FocusDistance, 0.01f);
        }

        [Test]
        public void ZoomStepEasesOver150Ms()
        {
            var cam = Make();
            var from = cam.FocusDistance;
            var to = CameraMath.DistanceForZoom(Screen.height, 3f, cam.FovDegrees);
            cam.SetZoom(3, null);
            cam.Advance(0.075f);
            Assert.Less(cam.FocusDistance, from);
            Assert.Greater(cam.FocusDistance, to);
            cam.Advance(0.125f);
            Assert.AreEqual(to, cam.FocusDistance, 1e-3f);
        }

        [Test]
        public void RenderSizeSetsTheZoomAndTheLimits()
        {
            var cam = Make();
            cam.RenderSize = new Vector2Int(1920, 1080);
            cam.SetZoom(2, null);
            cam.Advance(CameraMath.ZoomEaseSeconds);
            Assert.AreEqual(2f, cam.Zoom, 0.001f);
            Assert.AreEqual(CameraMath.DistanceForZoom(1080f, 2f, cam.FovDegrees), cam.FocusDistance, 0.01f);
            Assert.AreEqual(1920f / 1080f, cam.GetComponent<Camera>().aspect, 1e-4f);

            // At zoom 2 a 1080-pixel image is 67.5 units tall, so the bottom limit (y = -44) holds the centre at -10.25.
            cam.CenterOn(187.5f, -30f);
            Assert.AreEqual(WorldMap.BedrockY + 1080f / 16f / 2f, cam.Center.Y, 1e-3f);
            Assert.AreEqual(120f, cam.Visible.X, 1e-3f);

            cam.RenderSize = null;
            Assert.AreEqual(CameraMath.DistanceForZoom(Screen.height, 2f, cam.FovDegrees), cam.FocusDistance, 0.01f);
        }
    }
}
