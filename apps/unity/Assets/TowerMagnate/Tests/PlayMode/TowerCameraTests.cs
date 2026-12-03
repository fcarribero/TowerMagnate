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
    }
}
