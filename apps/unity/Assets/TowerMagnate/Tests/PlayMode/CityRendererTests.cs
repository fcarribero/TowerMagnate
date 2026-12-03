using System;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class CityRendererTests
    {
        const int Width = 1920;
        const int Height = 1080;

        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            // The scene alone: the UI would cover the bottom of the view and move the camera limits.
            previousUiHook = TowerBootstrap.UiHook;
            TowerBootstrap.UiHook = null;
            var devHook = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("hundred-floor");
                loaded.InitialSpeed = 0;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            if (bootstrap != null)
            {
                bootstrap.TowerCamera.RenderSize = null;
                Object.Destroy(bootstrap.gameObject);
            }
            bootstrap = null;
            yield return null;
        }

        /// <summary>
        /// At zoom 1 and 3, the bottom and top of each skyline plane and of the hills, projected by the
        /// camera, are the strip's art height times the zoom apart in screen pixels (the render size's
        /// pixels, through WorldToViewportPoint, since the batch screen is not 1920 x 1080).
        /// </summary>
        [UnityTest]
        public IEnumerator StripKeepsItsArtHeightOnScreenAtEveryPlane()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            var deadline = Time.realtimeSinceStartup + 30f;
            while (tower.Frame == null || tower.Frame.Phase != HostPhase.Running)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("hundred-floor did not load");
                yield return null;
            }

            var towerCamera = tower.TowerCamera;
            var camera = towerCamera.GetComponent<Camera>();
            towerCamera.RenderSize = new Vector2Int(Width, Height);
            var city = tower.City;
            Assert.AreEqual(4, city.PlaneCount, "three skyline planes and the hills");
            foreach (var zoom in new[] { 1, 3 })
            {
                towerCamera.SetZoom(zoom, null);
                towerCamera.Advance(CameraMath.ZoomEaseSeconds);
                towerCamera.CenterOn(187.5f, 150f);
                // The city follows the camera in LateUpdate.
                yield return null;
                Assert.AreEqual(zoom, towerCamera.Zoom, 1e-3f, "zoom");
                for (var plane = 0; plane < city.PlaneCount; plane++)
                {
                    var z = city.PlaneZ(plane);
                    Assert.AreEqual(CityLayout.PlaneScale(z, towerCamera.FocusDistance), city.PlaneScale(plane), 1e-4f, "plane " + plane + " scale");
                    var (bottom, top) = city.Strip(plane);
                    var x = towerCamera.Center.X;
                    var low = camera.WorldToViewportPoint(new Vector3(x, bottom, z)).y * Height;
                    var high = camera.WorldToViewportPoint(new Vector3(x, top, z)).y * Height;
                    var expected = city.ArtHeight(plane) * zoom;
                    Assert.AreEqual(expected, high - low, 1f, "zoom " + zoom + ", plane " + plane + " at z " + z);
                }
            }
        }
    }
}
