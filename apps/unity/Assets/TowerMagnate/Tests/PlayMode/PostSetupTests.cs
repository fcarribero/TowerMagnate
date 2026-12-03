using System;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class PostSetupTests
    {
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
                loaded.StartSource = DevTowers.Load("vertical-slice");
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

        IEnumerator Load()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
        }

        [UnityTest]
        public IEnumerator VolumeHasBloomNoTonemappingAndGaussianDof()
        {
            yield return Load();
            var post = bootstrap!.Post;
            var volume = post.Volume;
            Assert.IsTrue(volume.isGlobal, "a global volume");
            Assert.IsTrue(volume.enabled, "on");
            var profile = volume.sharedProfile;

            Assert.IsTrue(profile.TryGet<Bloom>(out var bloom), "bloom");
            Assert.IsTrue(bloom.active);
            Assert.IsTrue(bloom.threshold.overrideState && bloom.intensity.overrideState && bloom.scatter.overrideState);
            Assert.AreEqual(PostSetup.BloomThreshold, bloom.threshold.value);
            Assert.AreEqual(PostSetup.BloomIntensity, bloom.intensity.value);
            Assert.AreEqual(PostSetup.BloomScatter, bloom.scatter.value);
            Assert.IsTrue(bloom.IsActive(), "bloom renders");

            Assert.IsTrue(profile.TryGet<Tonemapping>(out var tonemapping), "tonemapping override");
            Assert.IsTrue(tonemapping.mode.overrideState);
            Assert.AreEqual(TonemappingMode.None, tonemapping.mode.value);

            Assert.IsTrue(profile.TryGet<DepthOfField>(out var dof), "depth of field");
            Assert.IsTrue(dof.mode.overrideState);
            Assert.AreEqual(DepthOfFieldMode.Gaussian, dof.mode.value);
            Assert.AreEqual(PostDofMode.Gaussian, post.Mode);
            Assert.AreEqual(PostSetup.GaussianMaxRadius, dof.gaussianMaxRadius.value);
            Assert.AreEqual(1.5f, PostSetup.GaussianMaxRadius);
            Assert.AreEqual(12f, PostSetup.GaussianStartBehind);
            Assert.AreEqual(400f, PostSetup.GaussianEndBehind);

            var camera = bootstrap.TowerCamera.GetComponent<Camera>();
            var data = camera.GetUniversalAdditionalCameraData();
            Assert.IsTrue(data.renderPostProcessing, "post processing on the camera");
            Assert.IsTrue(camera.allowHDR, "HDR");
            Assert.IsFalse(camera.allowMSAA, "no MSAA");

            post.PostProcessing = false;
            Assert.IsFalse(data.renderPostProcessing, "post off turns the camera's post processing off");
            post.PostProcessing = true;
            Assert.IsTrue(data.renderPostProcessing);
            post.Mode = PostDofMode.Bokeh;
            Assert.AreEqual(DepthOfFieldMode.Bokeh, dof.mode.value);
            post.Mode = PostDofMode.Off;
            Assert.AreEqual(DepthOfFieldMode.Off, dof.mode.value);
        }

        [UnityTest]
        public IEnumerator DofTracksTheCameraDistance()
        {
            yield return Load();
            var towerCamera = bootstrap!.TowerCamera;
            towerCamera.RenderSize = new Vector2Int(1920, 1080);
            var post = bootstrap.Post;
            Assert.IsTrue(post.Volume.sharedProfile.TryGet<DepthOfField>(out var dof));
            foreach (var zoom in new[] { 1, 3, 4 })
            {
                towerCamera.SetZoom(zoom, null);
                towerCamera.Advance(CameraMath.ZoomEaseSeconds);
                towerCamera.CenterOn(30f, 20f);
                // The volume follows the camera in LateUpdate.
                yield return null;
                var distance = towerCamera.FocusDistance;
                Assert.AreEqual(distance + 12f, dof.gaussianStart.value, 1e-3f, "zoom " + zoom + " start");
                Assert.AreEqual(distance + 400f, dof.gaussianEnd.value, 1e-3f, "zoom " + zoom + " end");
                Assert.AreEqual(distance, dof.focusDistance.value, 1e-3f, "zoom " + zoom + " bokeh focus");
            }
        }
    }
}
