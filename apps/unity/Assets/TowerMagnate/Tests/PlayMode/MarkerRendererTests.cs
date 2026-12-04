using System;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>The marker renderer on a bare camera looking at the tower front, and the ghost on the running game.</summary>
    public sealed class MarkerRendererTests
    {
        GameObject? holder;
        Camera? camera;
        MarkerRenderer? markers;
        TowerBootstrap? bootstrap;
        Action<TowerBootstrap>? previousHook;

        [SetUp]
        public void SetUp()
        {
            holder = new GameObject("MarkerTest");
            var cameraObject = new GameObject("MarkerTestCamera");
            cameraObject.transform.SetParent(holder.transform, false);
            cameraObject.transform.SetPositionAndRotation(new Vector3(10f, 2f, -60f), Quaternion.identity);
            camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 10f;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            markers = holder.AddComponent<MarkerRenderer>();
            markers.Init(camera);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
            if (bootstrap != null)
            {
                TowerBootstrap.StartupHook = previousHook;
                var ui = UiRoot.Current;
                if (ui != null) ui.ScreenSizeOverride = null;
                Object.Destroy(bootstrap.gameObject);
            }
            bootstrap = null;
            yield return null;
        }

        static MarkerQuad[] Green()
        {
            var quads = new MarkerQuad[MarkerRenderer.Capacity];
            quads[0] = new MarkerQuad(new Vec3(6f, -2f, MarkerBuilder.Z), new Vec3(14f, 6f, MarkerBuilder.Z), MarkerBuilder.Leaf, 0f);
            quads[1] = new MarkerQuad(new Vec3(6f, -2f, MarkerBuilder.Z), new Vec3(14f, 6f, MarkerBuilder.Z), MarkerBuilder.Leaf, 1f);
            return quads;
        }

        [UnityTest]
        public IEnumerator SteadyFrameUploadsNothing()
        {
            var renderer = markers!;
            var quads = Green();
            renderer.SetQuads(quads, 2);
            Assert.AreEqual(1, renderer.UploadCount);
            yield return null;

            renderer.SetQuads(quads, 2);
            renderer.SetQuads(quads, 2);
            Assert.AreEqual(1, renderer.UploadCount, "the same quads again go nowhere");

            quads[1].Color = MarkerBuilder.ClothRed;
            renderer.SetQuads(quads, 2);
            Assert.AreEqual(2, renderer.UploadCount, "a changed quad goes up");

            renderer.SetQuads(quads, 1);
            Assert.AreEqual(3, renderer.UploadCount, "so does a changed count");
            Assert.AreEqual(1, renderer.Count);
        }

        [UnityTest]
        public IEnumerator OneDrawCall()
        {
            var renderer = markers!;
            renderer.SetQuads(Green(), 2);
            yield return null;

            var shot = ShotRunner.Render(camera!, 320, 180);
            try
            {
                Assert.AreEqual(1, renderer.LastDrawCalls, "fills and outlines in one instanced draw");
                // The camera looks at x 10, y 2: the middle of the image is inside the green quad.
                var middle = shot.GetPixel(160, 90);
                Assert.Greater(middle.g, middle.r, "green: " + middle);
                Assert.Greater(middle.g, middle.b, "green: " + middle);
            }
            finally
            {
                Object.Destroy(shot);
            }

            renderer.SetQuads(Green(), 0);
            var empty = ShotRunner.Render(camera!, 320, 180);
            Object.Destroy(empty);
            Assert.AreEqual(0, renderer.LastDrawCalls, "nothing to draw, no draw");
        }

        [UnityTest]
        public IEnumerator SelectionSharesTheDrawAndUnusedToolSlotsCollapse()
        {
            var renderer = markers!;
            // A red quad left of the middle in slot 1, then only slot 0 in use: slot 1 keeps its stale quad on the GPU.
            var tool = Green();
            tool[1] = new MarkerQuad(new Vec3(-5f, -2f, MarkerBuilder.Z), new Vec3(5.5f, 6f, MarkerBuilder.Z), MarkerBuilder.ClothRed, 0f);
            renderer.SetQuads(tool, 2);
            renderer.SetQuads(tool, 1);
            var selection = new MarkerQuad[MarkerRenderer.SelectionCapacity];
            selection[0] = new MarkerQuad(new Vec3(14.5f, -2f, MarkerBuilder.Z), new Vec3(30f, 6f, MarkerBuilder.Z), MarkerBuilder.ArrowGreen, 0f);
            renderer.SetSelection(selection, 1);
            Assert.AreEqual(1, renderer.SelectionUploadCount);
            renderer.SetSelection(selection, 1);
            Assert.AreEqual(1, renderer.SelectionUploadCount, "the same selection again goes nowhere");
            yield return null;

            var shot = ShotRunner.Render(camera!, 320, 180);
            try
            {
                Assert.AreEqual(1, renderer.LastDrawCalls, "the tool's quads and the selection in one draw");
                Assert.AreEqual(MarkerRenderer.Capacity + 1, renderer.LastDrawnInstances);
                var stale = shot.GetPixel(40, 90);
                Assert.Less(stale.r, 0.1f, "the unused tool slot draws nothing: " + stale);
                var arrow = shot.GetPixel(300, 90);
                Assert.Greater(arrow.g, 0.3f, "the selection draws: " + arrow);
            }
            finally
            {
                Object.Destroy(shot);
            }

            renderer.SetQuads(tool, 0);
            renderer.SetSelection(selection, 0);
            var empty = ShotRunner.Render(camera!, 320, 180);
            Object.Destroy(empty);
            Assert.AreEqual(0, renderer.LastDrawCalls, "nothing to draw, no draw");
        }

        [UnityTest]
        public IEnumerator GhostUploadsOnlyWhenThePointerCellChanges()
        {
            previousHook = TowerBootstrap.StartupHook;
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("vertical-slice");
                loaded.InitialSpeed = 0;
            };
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(HostPhase.Running, bootstrap.Frame?.Phase, "the tower runs");
            var ui = UiRoot.Current!;
            ui.ScreenSizeOverride = new Vector2Int(1280, 720);
            yield return null;

            ui.BuildBar.ApplyShot("office", null);
            // Over the offices of level 10, on level 11: green, the office and the floor under it.
            ui.Tools.ShotPointer(104.5f, 42f);
            yield return null;
            yield return null;
            var tower = bootstrap.Markers;
            Assert.AreEqual(3, ui.Ghost.QuadCount, "a fill and an outline, and the hover cell frame");
            Assert.AreEqual(3, tower.Count);
            Assert.IsFalse(ui.Ghost.Label.ClassListContains(GhostLabelPresenter.FailedUssClassName), "a free cell is green");
            Assert.IsFalse(ui.Ghost.Label.ClassListContains(GhostLabelPresenter.HiddenUssClassName), "the cost label shows");
            Assert.AreEqual("$44.500", ui.Ghost.Label.text);
            var uploads = tower.UploadCount;
            var rebuilds = ui.Ghost.Rebuilds;

            for (var frame = 0; frame < 5; frame++) yield return null;
            ui.Tools.ShotPointer(104.9f, 43.5f);
            for (var frame = 0; frame < 3; frame++) yield return null;
            Assert.AreEqual(uploads, tower.UploadCount, "a still pointer, or one in the same cell, uploads nothing");
            Assert.AreEqual(rebuilds, ui.Ghost.Rebuilds, "and makes no quads");

            ui.Tools.ShotPointer(144.5f, 18f);
            yield return null;
            Assert.AreEqual(uploads + 1, tower.UploadCount, "a new cell uploads once");
            Assert.IsTrue(ui.Ghost.Label.ClassListContains(GhostLabelPresenter.FailedUssClassName), "an occupied cell is red");
        }
    }
}
